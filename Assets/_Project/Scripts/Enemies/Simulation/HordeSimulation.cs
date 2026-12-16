using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace Toypocalypse.Enemies
{
    /// <summary>Tuning values of the horde, taken from the balance config.</summary>
    public struct HordeSettings
    {
        public int Capacity;
        public int MaxPlayers;
        public float SeparationStiffness;
        public int MaxSeparationNeighbors;
        public float SteeringSharpness;
        public float KnockbackDamping;
        public float ContactPadding;
        public float SpatialHashCellSize;
        public float MaxArmorReduction;
        public float HitFlashFade;
        public int MaxHitReportsPerTick;

        public static HordeSettings From(BalanceConfig balance)
        {
            return new HordeSettings
            {
                Capacity = balance.EnemyCapacity,
                MaxPlayers = balance.MaxPlayers,
                SeparationStiffness = balance.SeparationStiffness,
                MaxSeparationNeighbors = balance.MaxSeparationNeighbors,
                SteeringSharpness = balance.SteeringSharpness,
                KnockbackDamping = balance.KnockbackDamping,
                ContactPadding = balance.ContactPadding,
                SpatialHashCellSize = balance.SpatialHashCellSize,
                MaxArmorReduction = balance.MaxArmorReduction,
                HitFlashFade = balance.HitFlashFade,
                MaxHitReportsPerTick = balance.MaxHitReportsPerTick,
            };
        }
    }

    /// <summary>
    /// Host-side horde: all enemies in struct-of-arrays NativeArrays with a fixed capacity (no GameObject per enemy).
    /// One tick: BeginTick, Simulate (flowfield, movement, spatial hash), weapons enqueue hits, ApplyHits.
    /// </summary>
    public sealed class HordeSimulation : IDisposable
    {
        private NativeArray<EnemyTypeData> types;
        private NativeArray<float2> positions;
        private NativeArray<float2> prevPositions;
        private NativeArray<float2> velocities;
        private NativeArray<float2> knockbacks;
        private NativeArray<float> healthValues;
        private NativeArray<float> maxHealth;
        private NativeArray<float> damage;
        private NativeArray<float> speed;
        private NativeArray<float> attackTimers;
        private NativeArray<float> hitFlash;
        private NativeArray<float> wobblePhase;
        private NativeArray<byte> aliveFlags;
        private NativeArray<byte> typeIndices;
        private NativeArray<byte> tiers;
        private NativeArray<float> hitImmunityUntil;
        private NativeQueue<EnemyHit> pendingHits;
        private NativeQueue<PlayerContactHit> contactHits;
        private NativeList<EnemyDeath> deaths;
        private NativeList<ImpactEvent> hitReports;

        /// <summary>Weapons that hit the same enemy repeatedly (orbits, zones) use one of these immunity slots each.</summary>
        public const int MaxHitGroups = 32;

        private static readonly ProfilerMarker FlowFieldMarker = new ProfilerMarker("Horde.FlowField");
        private static readonly ProfilerMarker MoveMarker = new ProfilerMarker("Horde.Move");
        private static readonly ProfilerMarker HitsMarker = new ProfilerMarker("Horde.ApplyHits");

        private readonly HordeSettings settings;
        private readonly List<EnemyDefinition> typeDefinitions = new List<EnemyDefinition>();
        private readonly Dictionary<EnemyDefinition, int> typeLookup = new Dictionary<EnemyDefinition, int>();
        private readonly ObstacleMap obstacles;
        private readonly FlowField flowField;
        private readonly SpatialHash hash;
        private NativeList<int> freeSlots;
        private NativeArray<HordePlayer> players;
        private int playerCount;
        private uint nextWobble;

        public HordeSimulation(HordeSettings settings, ObstacleMap obstacles, IReadOnlyList<EnemyDefinition> enemyTypes)
        {
            if (enemyTypes.Count == 0 || enemyTypes.Count > byte.MaxValue)
            {
                throw new ArgumentException("The horde needs between 1 and 255 enemy types.", nameof(enemyTypes));
            }

            this.settings = settings;
            this.obstacles = obstacles;
            int capacity = settings.Capacity;
            Capacity = capacity;

            types = new NativeArray<EnemyTypeData>(enemyTypes.Count, Allocator.Persistent);
            for (int t = 0; t < enemyTypes.Count; t++)
            {
                EnemyDefinition definition = enemyTypes[t];
                typeDefinitions.Add(definition);
                typeLookup.Add(definition, t);
                types[t] = new EnemyTypeData
                {
                    Radius = definition.Radius,
                    Armor = definition.Armor,
                    AttackInterval = definition.AttackInterval,
                    IgnoresStructures = definition.IgnoresStructures ? (byte)1 : (byte)0,
                };
            }

            positions = new NativeArray<float2>(capacity, Allocator.Persistent);
            prevPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
            velocities = new NativeArray<float2>(capacity, Allocator.Persistent);
            knockbacks = new NativeArray<float2>(capacity, Allocator.Persistent);
            healthValues = new NativeArray<float>(capacity, Allocator.Persistent);
            maxHealth = new NativeArray<float>(capacity, Allocator.Persistent);
            damage = new NativeArray<float>(capacity, Allocator.Persistent);
            speed = new NativeArray<float>(capacity, Allocator.Persistent);
            attackTimers = new NativeArray<float>(capacity, Allocator.Persistent);
            hitFlash = new NativeArray<float>(capacity, Allocator.Persistent);
            wobblePhase = new NativeArray<float>(capacity, Allocator.Persistent);
            aliveFlags = new NativeArray<byte>(capacity, Allocator.Persistent);
            typeIndices = new NativeArray<byte>(capacity, Allocator.Persistent);
            tiers = new NativeArray<byte>(capacity, Allocator.Persistent);
            hitImmunityUntil = new NativeArray<float>(capacity * MaxHitGroups, Allocator.Persistent);

            pendingHits = new NativeQueue<EnemyHit>(Allocator.Persistent);
            contactHits = new NativeQueue<PlayerContactHit>(Allocator.Persistent);
            deaths = new NativeList<EnemyDeath>(256, Allocator.Persistent);
            hitReports = new NativeList<ImpactEvent>(settings.MaxHitReportsPerTick, Allocator.Persistent);
            DeadSlots = new NativeList<int>(256, Allocator.Persistent);

            freeSlots = new NativeList<int>(capacity, Allocator.Persistent);
            for (int i = capacity - 1; i >= 0; i--)
            {
                freeSlots.Add(i);
            }

            players = new NativeArray<HordePlayer>(settings.MaxPlayers, Allocator.Persistent);
            flowField = new FlowField(obstacles, settings.MaxPlayers);

            GridInfo grid = obstacles.Grid;
            hash = new SpatialHash(grid.Origin, new float2(grid.Width, grid.Height) * grid.CellSize, settings.SpatialHashCellSize, capacity);
        }

        public int Capacity { get; }

        public int AliveCount { get; private set; }

        public float RunTime { get; private set; }

        public IReadOnlyList<EnemyDefinition> TypeDefinitions => typeDefinitions;

        public ObstacleMap Obstacles => obstacles;

        public NativeArray<EnemyTypeData> Types => types;
        public NativeArray<float2> Positions => positions;
        public NativeArray<float2> PrevPositions => prevPositions;
        public NativeArray<float2> Velocities => velocities;
        public NativeArray<float2> Knockbacks => knockbacks;
        public NativeArray<float> Health => healthValues;
        public NativeArray<float> MaxHealth => maxHealth;
        public NativeArray<float> Damage => damage;
        public NativeArray<float> Speed => speed;
        public NativeArray<float> AttackTimers => attackTimers;
        public NativeArray<float> HitFlash => hitFlash;
        public NativeArray<float> WobblePhase => wobblePhase;
        public NativeArray<byte> Alive => aliveFlags;
        public NativeArray<byte> TypeIndex => typeIndices;
        public NativeArray<byte> Tier => tiers;

        /// <summary>Run time until which enemy e is immune to hit group g: index e * MaxHitGroups + g.</summary>
        public NativeArray<float> HitImmunityUntil => hitImmunityUntil;

        /// <summary>Weapons enqueue hits here during a tick; ApplyHits consumes them.</summary>
        public NativeQueue<EnemyHit> PendingHits => pendingHits;

        /// <summary>Melee hits on players from the last Simulate; the caller dequeues them.</summary>
        public NativeQueue<PlayerContactHit> ContactHits => contactHits;

        /// <summary>Deaths of the last ApplyHits.</summary>
        public NativeList<EnemyDeath> Deaths => deaths;

        /// <summary>Applied hits of the last ApplyHits, for damage numbers.</summary>
        public NativeList<ImpactEvent> HitReports => hitReports;

        public GridInfo HashGrid => hash.Grid;
        public NativeArray<int> HashCellStart => hash.CellStart;
        public NativeArray<int> HashEntries => hash.Entries;

        public NativeArray<HordePlayer> Players => players;
        public int PlayerCount => playerCount;

        private NativeList<int> DeadSlots { get; set; }

        public int TypeIndexOf(EnemyDefinition definition)
        {
            return definition != null && typeLookup.TryGetValue(definition, out int index) ? index : -1;
        }

        public void SetPlayer(int index, float2 position, float radius, bool alive)
        {
            players[index] = new HordePlayer { Position = position, Radius = radius, Alive = alive ? (byte)1 : (byte)0 };
            playerCount = math.max(playerCount, index + 1);
        }

        /// <summary>Spawns an enemy. Returns its slot or -1 when the horde is full.</summary>
        public int Spawn(int typeIndex, float2 position, int tier, in EnemyScaling scaling)
        {
            if (freeSlots.Length == 0 || typeIndex < 0 || typeIndex >= typeDefinitions.Count)
            {
                return -1;
            }

            int i = freeSlots[freeSlots.Length - 1];
            freeSlots.RemoveAt(freeSlots.Length - 1);

            EnemyDefinition definition = typeDefinitions[typeIndex];
            float health = definition.Health * scaling.HealthMultiplier;

            positions[i] = position;
            prevPositions[i] = position;
            velocities[i] = float2.zero;
            knockbacks[i] = float2.zero;
            healthValues[i] = health;
            maxHealth[i] = health;
            damage[i] = definition.Damage * scaling.DamageMultiplier;
            speed[i] = definition.MoveSpeed * scaling.SpeedMultiplier;
            attackTimers[i] = 0f;
            hitFlash[i] = 0f;
            wobblePhase[i] = (nextWobble++ * 2.39996f) % 6.2831853f;
            aliveFlags[i] = 1;
            typeIndices[i] = (byte)typeIndex;
            tiers[i] = (byte)math.clamp(tier, 0, byte.MaxValue);

            int baseIndex = i * MaxHitGroups;
            for (int g = 0; g < MaxHitGroups; g++)
            {
                hitImmunityUntil[baseIndex + g] = 0f;
            }

            AliveCount++;
            return i;
        }

        /// <summary>Removes an enemy without a death (recycling, cheats). Returns false if the slot was not alive.</summary>
        public bool Despawn(int index)
        {
            if (aliveFlags[index] == 0)
            {
                return false;
            }

            aliveFlags[index] = 0;
            freeSlots.Add(index);
            AliveCount--;
            return true;
        }

        /// <summary>Stores the state at tick start for interpolation and neighbor reads.</summary>
        public void BeginTick(float runTime)
        {
            RunTime = runTime;
            NativeArray<float2>.Copy(Positions, PrevPositions);
        }

        public void Simulate(float deltaTime, bool updateFlowField)
        {
            JobHandle dependency = default;
            if (updateFlowField)
            {
                using (FlowFieldMarker.Auto())
                {
                    dependency = flowField.Schedule(players, playerCount, dependency);
                    dependency.Complete();
                }
            }

            using (MoveMarker.Auto())
            {
                JobHandle move = new HordeMoveJob
                {
                    DeltaTime = deltaTime,
                    SeparationStiffness = settings.SeparationStiffness,
                    MaxNeighbors = settings.MaxSeparationNeighbors,
                    SteeringSharpness = settings.SteeringSharpness,
                    KnockbackDamping = settings.KnockbackDamping,
                    ContactPadding = settings.ContactPadding,
                    HitFlashFade = settings.HitFlashFade,
                    PrevPositions = PrevPositions,
                    Alive = Alive,
                    TypeIndex = TypeIndex,
                    Speed = Speed,
                    Damage = Damage,
                    Types = Types,
                    Positions = Positions,
                    Velocities = Velocities,
                    Knockbacks = Knockbacks,
                    AttackTimers = AttackTimers,
                    HitFlash = HitFlash,
                    HashGrid = hash.Grid,
                    HashCellStart = hash.CellStart,
                    HashEntries = hash.Entries,
                    ObstacleGrid = obstacles.Grid,
                    ObstacleCells = obstacles.Cells,
                    FlowDirection = flowField.Direction,
                    Players = players,
                    PlayerCount = playerCount,
                    ContactHits = ContactHits.AsParallelWriter(),
                }.Schedule(Capacity, 64, dependency);

                hash.ScheduleBuild(Positions, Alive, move).Complete();
            }
        }

        /// <summary>Applies all pending hits. Deaths and HitReports then hold this tick's results.</summary>
        public void ApplyHits()
        {
            using (HitsMarker.Auto())
            {
                Deaths.Clear();
                HitReports.Clear();
                DeadSlots.Clear();

                new ApplyEnemyHitsJob
                {
                    MaxArmorReduction = settings.MaxArmorReduction,
                    MaxHitReports = settings.MaxHitReportsPerTick,
                    Hits = PendingHits,
                    Types = Types,
                    TypeIndex = TypeIndex,
                    Tier = Tier,
                    Positions = Positions,
                    Alive = Alive,
                    Health = Health,
                    Knockbacks = Knockbacks,
                    HitFlash = HitFlash,
                    Deaths = Deaths,
                    DeadSlots = DeadSlots,
                    Reports = HitReports,
                }.Run();

                for (int d = 0; d < DeadSlots.Length; d++)
                {
                    freeSlots.Add(DeadSlots[d]);
                }

                AliveCount -= DeadSlots.Length;
            }
        }

        /// <summary>Nearest living enemy within maxRange, or -1. Searches the spatial hash ring by ring.</summary>
        public int FindNearest(float2 position, float maxRange)
        {
            GridInfo grid = hash.Grid;
            int2 center = grid.ClampedCellOf(position);
            int maxRing = (int)math.ceil(maxRange / grid.CellSize);
            float bestSq = maxRange * maxRange;
            int best = -1;

            for (int ring = 0; ring <= maxRing; ring++)
            {
                // Once a hit is found, one more ring can still hold something closer.
                if (best >= 0 && (ring - 1) * grid.CellSize > math.sqrt(bestSq))
                {
                    break;
                }

                for (int y = center.y - ring; y <= center.y + ring; y++)
                {
                    bool edgeRow = y == center.y - ring || y == center.y + ring;
                    int stepX = edgeRow ? 1 : math.max(1, ring * 2);
                    for (int x = center.x - ring; x <= center.x + ring; x += stepX)
                    {
                        int2 cell = new int2(x, y);
                        if (!grid.InBounds(cell))
                        {
                            continue;
                        }

                        int cellIndex = grid.Index(cell);
                        int end = hash.CellStart[cellIndex + 1];
                        for (int e = hash.CellStart[cellIndex]; e < end; e++)
                        {
                            int enemy = hash.Entries[e];
                            if (aliveFlags[enemy] == 0)
                            {
                                continue;
                            }

                            float d = math.distancesq(positions[enemy], position);
                            if (d < bestSq)
                            {
                                bestSq = d;
                                best = enemy;
                            }
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>Kills every living enemy without drops (cheats, run end).</summary>
        public void DespawnAll()
        {
            for (int i = 0; i < Capacity; i++)
            {
                Despawn(i);
            }
        }

        public void Dispose()
        {
            if (!Positions.IsCreated)
            {
                return;
            }

            types.Dispose();
            positions.Dispose();
            prevPositions.Dispose();
            velocities.Dispose();
            knockbacks.Dispose();
            healthValues.Dispose();
            maxHealth.Dispose();
            damage.Dispose();
            speed.Dispose();
            attackTimers.Dispose();
            hitFlash.Dispose();
            wobblePhase.Dispose();
            aliveFlags.Dispose();
            typeIndices.Dispose();
            tiers.Dispose();
            hitImmunityUntil.Dispose();
            pendingHits.Dispose();
            contactHits.Dispose();
            deaths.Dispose();
            hitReports.Dispose();
            DeadSlots.Dispose();
            freeSlots.Dispose();
            players.Dispose();
            flowField.Dispose();
            hash.Dispose();
        }
    }
}

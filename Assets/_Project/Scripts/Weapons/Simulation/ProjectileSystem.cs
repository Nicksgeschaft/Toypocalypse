using System;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;
using Unity.Profiling;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// Everything needed to fire one projectile. Distances in meters, speeds in m/s. Optional parts stay 0:
    /// BlastRadius above 0 makes it explode (at the first enemy, an obstacle or the end of its range) instead of
    /// hitting one enemy; TurnRate curves its path; FollowDamage is the damage on every target after the first.
    /// </summary>
    public struct ProjectileSpawn
    {
        public float2 Position;
        public float2 Velocity;
        public float Range;
        public float Damage;
        public float Radius;
        public float CritChance;
        public float CritDamage;
        public float Knockback;
        public int Pierce;
        public byte Owner;
        public byte Visual;

        /// <summary>Explosion radius in meters; 0 = no explosion.</summary>
        public float BlastRadius;

        /// <summary>Extra damage of the explosion at 0 health of an enemy, e.g. 2 = +200 % (scaled by missing health).</summary>
        public float ExecuteBonus;

        /// <summary>Most damage one explosion hit deals after the execute bonus, before crits; 0 = no cap.</summary>
        public float MaxDamage;

        /// <summary>True damage: hits and explosions ignore armor.</summary>
        public bool IgnoresArmor;

        /// <summary>Radians per second the flight direction turns; the sign picks the side.</summary>
        public float TurnRate;

        /// <summary>Damage on every target after the first; 0 or less keeps the full damage.</summary>
        public float FollowDamage;
    }

    /// <summary>
    /// Host-side projectiles in NativeArrays (no GameObjects). Moves them with swept hit tests against the
    /// horde's spatial hash; hits go to the horde's pending hit queue. Barriers and the map edge stop them,
    /// furniture (structures) does not.
    /// </summary>
    public sealed class ProjectileSystem : IDisposable
    {
        private NativeArray<float2> positions;
        private NativeArray<float2> prevPositions;
        private NativeArray<float2> velocities;
        private NativeArray<float> remaining;
        private NativeArray<float> traveled;
        private NativeArray<float> damage;
        private NativeArray<float> radius;
        private NativeArray<float> critChance;
        private NativeArray<float> critDamage;
        private NativeArray<float> knockback;
        private NativeArray<int> pierce;
        private NativeArray<int> lastHit;
        private NativeArray<byte> owner;
        private NativeArray<byte> visual;
        private NativeArray<byte> alive;
        private NativeArray<float> blastRadius;
        private NativeArray<float> executeBonus;
        private NativeArray<float> maxDamage;
        private NativeArray<byte> hitFlags;
        private NativeArray<float> turnRate;
        private NativeArray<float> followDamage;

        private static readonly ProfilerMarker SimulateMarker = new ProfilerMarker("Weapons.Projectiles");

        private NativeList<int> freeSlots;
        private NativeQueue<int> finished;
        private NativeList<ProjectileEndEvent> ended;
        private uint tickSeed = 1;

        public ProjectileSystem(int capacity)
        {
            Capacity = capacity;
            positions = new NativeArray<float2>(capacity, Allocator.Persistent);
            prevPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
            velocities = new NativeArray<float2>(capacity, Allocator.Persistent);
            remaining = new NativeArray<float>(capacity, Allocator.Persistent);
            traveled = new NativeArray<float>(capacity, Allocator.Persistent);
            damage = new NativeArray<float>(capacity, Allocator.Persistent);
            radius = new NativeArray<float>(capacity, Allocator.Persistent);
            critChance = new NativeArray<float>(capacity, Allocator.Persistent);
            critDamage = new NativeArray<float>(capacity, Allocator.Persistent);
            knockback = new NativeArray<float>(capacity, Allocator.Persistent);
            pierce = new NativeArray<int>(capacity, Allocator.Persistent);
            lastHit = new NativeArray<int>(capacity, Allocator.Persistent);
            owner = new NativeArray<byte>(capacity, Allocator.Persistent);
            visual = new NativeArray<byte>(capacity, Allocator.Persistent);
            alive = new NativeArray<byte>(capacity, Allocator.Persistent);
            blastRadius = new NativeArray<float>(capacity, Allocator.Persistent);
            executeBonus = new NativeArray<float>(capacity, Allocator.Persistent);
            maxDamage = new NativeArray<float>(capacity, Allocator.Persistent);
            hitFlags = new NativeArray<byte>(capacity, Allocator.Persistent);
            turnRate = new NativeArray<float>(capacity, Allocator.Persistent);
            followDamage = new NativeArray<float>(capacity, Allocator.Persistent);

            freeSlots = new NativeList<int>(capacity, Allocator.Persistent);
            for (int i = capacity - 1; i >= 0; i--)
            {
                freeSlots.Add(i);
            }

            finished = new NativeQueue<int>(Allocator.Persistent);
            ended = new NativeList<ProjectileEndEvent>(64, Allocator.Persistent);
        }

        public int Capacity { get; }

        public int ActiveCount { get; private set; }

        public NativeArray<float2> Positions => positions;
        public NativeArray<float2> PrevPositions => prevPositions;
        public NativeArray<float2> Velocities => velocities;
        public NativeArray<float> Remaining => remaining;

        /// <summary>Distance flown since the spawn in meters (for presentation, e.g. tracer bundles).</summary>
        public NativeArray<float> Traveled => traveled;
        public NativeArray<float> Damage => damage;
        public NativeArray<float> Radius => radius;
        public NativeArray<float> CritChance => critChance;
        public NativeArray<float> CritDamage => critDamage;
        public NativeArray<float> Knockback => knockback;
        public NativeArray<int> Pierce => pierce;
        public NativeArray<int> LastHit => lastHit;
        public NativeArray<byte> Owner => owner;
        public NativeArray<byte> Visual => visual;
        public NativeArray<byte> Alive => alive;

        /// <summary>Projectiles that ended during the last Simulate (hit, obstacle or range), for the presentation.</summary>
        public NativeList<ProjectileEndEvent> Ended => ended;

        public bool Spawn(in ProjectileSpawn spawn)
        {
            if (freeSlots.Length == 0)
            {
                return false;
            }

            int i = freeSlots[freeSlots.Length - 1];
            freeSlots.RemoveAt(freeSlots.Length - 1);

            positions[i] = spawn.Position;
            prevPositions[i] = spawn.Position;
            velocities[i] = spawn.Velocity;
            remaining[i] = spawn.Range;
            traveled[i] = 0f;
            damage[i] = spawn.Damage;
            radius[i] = spawn.Radius;
            critChance[i] = spawn.CritChance;
            critDamage[i] = spawn.CritDamage;
            knockback[i] = spawn.Knockback;
            pierce[i] = spawn.Pierce;
            lastHit[i] = -1;
            owner[i] = spawn.Owner;
            visual[i] = spawn.Visual;
            blastRadius[i] = math.max(0f, spawn.BlastRadius);
            executeBonus[i] = math.max(0f, spawn.ExecuteBonus);
            maxDamage[i] = math.max(0f, spawn.MaxDamage);
            hitFlags[i] = spawn.IgnoresArmor ? EnemyHitFlags.TrueDamage : (byte)0;
            turnRate[i] = spawn.TurnRate;
            followDamage[i] = spawn.FollowDamage;
            alive[i] = 1;
            ActiveCount++;
            return true;
        }

        /// <summary>Moves all projectiles one tick, enqueues their hits into the horde and their explosions into blasts.</summary>
        public void Simulate(float deltaTime, HordeSimulation horde, BlastSystem blasts)
        {
            using (SimulateMarker.Auto())
            {
                NativeArray<float2>.Copy(Positions, PrevPositions);
                ended.Clear();
                tickSeed = tickSeed * 747796405u + 2891336453u;

                new ProjectileMoveJob
                {
                    DeltaTime = deltaTime,
                    Seed = tickSeed,
                    Positions = Positions,
                    Velocities = Velocities,
                    Remaining = Remaining,
                    Traveled = Traveled,
                    Damage = Damage,
                    Radius = Radius,
                    CritChance = CritChance,
                    CritDamage = CritDamage,
                    Knockback = Knockback,
                    Pierce = Pierce,
                    LastHit = LastHit,
                    Alive = Alive,
                    Owner = Owner,
                    Visual = Visual,
                    BlastRadius = blastRadius,
                    ExecuteBonus = executeBonus,
                    MaxDamage = maxDamage,
                    HitFlags = hitFlags,
                    TurnRate = turnRate,
                    FollowDamage = followDamage,
                    EnemyPositions = horde.Positions,
                    EnemyAlive = horde.Alive,
                    EnemyTypeIndex = horde.TypeIndex,
                    EnemyTypes = horde.Types,
                    HashGrid = horde.HashGrid,
                    HashCellStart = horde.HashCellStart,
                    HashEntries = horde.HashEntries,
                    ObstacleGrid = horde.Obstacles.Grid,
                    ObstacleCells = horde.Obstacles.Cells,
                    Hits = horde.PendingHits.AsParallelWriter(),
                    Blasts = blasts.Pending.AsParallelWriter(),
                    Finished = finished.AsParallelWriter(),
                }.Schedule(Capacity, 64).Complete();

                while (finished.TryDequeue(out int slot))
                {
                    float2 velocity = velocities[slot];
                    float speed = math.length(velocity);
                    ended.Add(new ProjectileEndEvent
                    {
                        Position = positions[slot],
                        Direction = speed > 0f ? velocity / speed : float2.zero,
                        Speed = speed,
                        Traveled = traveled[slot],
                        Source = visual[slot],
                        Owner = owner[slot],
                        Lane = (byte)(slot & 1),
                    });
                    freeSlots.Add(slot);
                    ActiveCount--;
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (alive[i] != 0)
                {
                    alive[i] = 0;
                    freeSlots.Add(i);
                }
            }

            ActiveCount = 0;
        }

        public void Dispose()
        {
            if (!Positions.IsCreated)
            {
                return;
            }

            positions.Dispose();
            prevPositions.Dispose();
            velocities.Dispose();
            remaining.Dispose();
            traveled.Dispose();
            damage.Dispose();
            radius.Dispose();
            critChance.Dispose();
            critDamage.Dispose();
            knockback.Dispose();
            pierce.Dispose();
            lastHit.Dispose();
            owner.Dispose();
            visual.Dispose();
            alive.Dispose();
            blastRadius.Dispose();
            executeBonus.Dispose();
            maxDamage.Dispose();
            hitFlags.Dispose();
            turnRate.Dispose();
            followDamage.Dispose();
            freeSlots.Dispose();
            finished.Dispose();
            ended.Dispose();
        }
    }

    [BurstCompile]
    public struct ProjectileMoveJob : IJobParallelFor
    {
        public float DeltaTime;
        public uint Seed;

        public NativeArray<float2> Positions;
        public NativeArray<float2> Velocities;
        public NativeArray<float> Remaining;
        public NativeArray<float> Traveled;
        [ReadOnly] public NativeArray<float> Radius;
        [ReadOnly] public NativeArray<float> CritChance;
        [ReadOnly] public NativeArray<float> CritDamage;
        [ReadOnly] public NativeArray<float> Knockback;
        public NativeArray<float> Damage;
        public NativeArray<int> Pierce;
        public NativeArray<int> LastHit;
        public NativeArray<byte> Alive;
        [ReadOnly] public NativeArray<byte> Owner;
        [ReadOnly] public NativeArray<byte> Visual;
        [ReadOnly] public NativeArray<float> BlastRadius;
        [ReadOnly] public NativeArray<float> ExecuteBonus;
        [ReadOnly] public NativeArray<float> MaxDamage;
        [ReadOnly] public NativeArray<byte> HitFlags;
        [ReadOnly] public NativeArray<float> TurnRate;
        [ReadOnly] public NativeArray<float> FollowDamage;

        [ReadOnly] public NativeArray<float2> EnemyPositions;
        [ReadOnly] public NativeArray<byte> EnemyAlive;
        [ReadOnly] public NativeArray<byte> EnemyTypeIndex;
        [ReadOnly] public NativeArray<EnemyTypeData> EnemyTypes;

        public GridInfo HashGrid;
        [ReadOnly] public NativeArray<int> HashCellStart;
        [ReadOnly] public NativeArray<int> HashEntries;

        public GridInfo ObstacleGrid;
        [ReadOnly] public NativeArray<byte> ObstacleCells;

        public NativeQueue<EnemyHit>.ParallelWriter Hits;
        public NativeQueue<BlastRequest>.ParallelWriter Blasts;
        public NativeQueue<int>.ParallelWriter Finished;

        public void Execute(int i)
        {
            if (Alive[i] == 0)
            {
                return;
            }

            float2 start = Positions[i];
            float2 velocity = Velocities[i];
            float turn = TurnRate[i];
            if (turn != 0f)
            {
                // Curved flight (rockets): the direction turns, the speed stays.
                math.sincos(turn * DeltaTime, out float sin, out float cos);
                velocity = new float2(velocity.x * cos - velocity.y * sin, velocity.x * sin + velocity.y * cos);
                Velocities[i] = velocity;
            }

            float travel = math.min(math.length(velocity) * DeltaTime, Remaining[i]);
            float2 direction = math.normalizesafe(velocity);
            float radius = Radius[i];

            // Swept test in steps of at most one radius (and at most half a hash cell), so fast projectiles cannot skip enemies.
            float stepLength = math.max(0.05f, math.min(radius, HashGrid.CellSize * 0.5f));
            int steps = math.max(1, (int)math.ceil(travel / stepLength));
            var random = new Random(math.hash(new uint2(Seed, (uint)i)) | 1u);

            float2 position = start;
            for (int s = 1; s <= steps; s++)
            {
                position = start + direction * (travel * s / steps);

                if (ObstacleMap.IsBlocked(ObstacleCells, ObstacleGrid, position, CellMasks.Flyers))
                {
                    Explode(i, position, direction);
                    Finish(i, position);
                    return;
                }

                int enemy = FindHit(position, radius, LastHit[i]);
                if (enemy < 0)
                {
                    continue;
                }

                if (BlastRadius[i] > 0f)
                {
                    // Explosive projectiles damage through their blast only, the enemy they touched included.
                    Explode(i, position, direction);
                    Finish(i, position);
                    return;
                }

                float damage = CombatMath.RollCrit(ref random, Damage[i], CritChance[i], CritDamage[i], out bool crit);
                Hits.Enqueue(new EnemyHit
                {
                    Enemy = enemy,
                    Damage = damage,
                    Knockback = direction * Knockback[i],
                    Direction = direction,
                    Flags = (byte)((crit ? EnemyHitFlags.Crit : 0) | HitFlags[i]),
                    Source = Visual[i],
                    Owner = Owner[i],
                });

                LastHit[i] = enemy;
                int pierce = Pierce[i];
                if (pierce == 0)
                {
                    Finish(i, position);
                    return;
                }

                if (pierce > 0)
                {
                    Pierce[i] = pierce - 1;
                }

                if (FollowDamage[i] > 0f)
                {
                    Damage[i] = FollowDamage[i];
                }
            }

            Positions[i] = position;
            Traveled[i] += travel;
            float remaining = Remaining[i] - travel;
            Remaining[i] = remaining;
            if (remaining <= 0f)
            {
                Explode(i, position, direction);
                Finish(i, position);
            }
        }

        private void Explode(int i, float2 position, float2 direction)
        {
            if (BlastRadius[i] <= 0f)
            {
                return;
            }

            Blasts.Enqueue(new BlastRequest
            {
                Position = position,
                Direction = direction,
                Radius = BlastRadius[i],
                Damage = Damage[i],
                CritChance = CritChance[i],
                CritDamage = CritDamage[i],
                Knockback = Knockback[i],
                ExecuteBonus = ExecuteBonus[i],
                MaxDamage = MaxDamage[i],
                HitFlags = HitFlags[i],
                Owner = Owner[i],
                Visual = Visual[i],
            });
        }

        private void Finish(int i, float2 position)
        {
            Traveled[i] += math.distance(Positions[i], position);
            Positions[i] = position;
            Alive[i] = 0;
            Finished.Enqueue(i);
        }

        private int FindHit(float2 position, float radius, int ignore)
        {
            int2 center = HashGrid.ClampedCellOf(position);
            int best = -1;
            float bestSq = float.MaxValue;
            for (int y = center.y - 1; y <= center.y + 1; y++)
            {
                for (int x = center.x - 1; x <= center.x + 1; x++)
                {
                    int2 cell = new int2(x, y);
                    if (!HashGrid.InBounds(cell))
                    {
                        continue;
                    }

                    int cellIndex = HashGrid.Index(cell);
                    int end = HashCellStart[cellIndex + 1];
                    for (int e = HashCellStart[cellIndex]; e < end; e++)
                    {
                        int enemy = HashEntries[e];
                        if (enemy == ignore || EnemyAlive[enemy] == 0)
                        {
                            continue;
                        }

                        float reach = radius + EnemyTypes[EnemyTypeIndex[enemy]].Radius;
                        float d = math.distancesq(EnemyPositions[enemy], position);
                        if (d <= reach * reach && d < bestSq)
                        {
                            bestSq = d;
                            best = enemy;
                        }
                    }
                }
            }

            return best;
        }
    }
}

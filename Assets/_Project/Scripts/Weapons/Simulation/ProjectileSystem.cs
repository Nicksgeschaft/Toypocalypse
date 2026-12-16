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
    /// <summary>Everything needed to fire one projectile. Distances in meters, speeds in m/s.</summary>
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

        private static readonly ProfilerMarker SimulateMarker = new ProfilerMarker("Weapons.Projectiles");

        private NativeList<int> freeSlots;
        private NativeQueue<int> finished;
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

            freeSlots = new NativeList<int>(capacity, Allocator.Persistent);
            for (int i = capacity - 1; i >= 0; i--)
            {
                freeSlots.Add(i);
            }

            finished = new NativeQueue<int>(Allocator.Persistent);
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
            alive[i] = 1;
            ActiveCount++;
            return true;
        }

        /// <summary>Moves all projectiles one tick and enqueues their hits into the horde.</summary>
        public void Simulate(float deltaTime, HordeSimulation horde)
        {
            using (SimulateMarker.Auto())
            {
                NativeArray<float2>.Copy(Positions, PrevPositions);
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
                    Finished = finished.AsParallelWriter(),
                }.Schedule(Capacity, 64).Complete();

                while (finished.TryDequeue(out int slot))
                {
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
            freeSlots.Dispose();
            finished.Dispose();
        }
    }

    [BurstCompile]
    public struct ProjectileMoveJob : IJobParallelFor
    {
        public float DeltaTime;
        public uint Seed;

        public NativeArray<float2> Positions;
        [ReadOnly] public NativeArray<float2> Velocities;
        public NativeArray<float> Remaining;
        public NativeArray<float> Traveled;
        [ReadOnly] public NativeArray<float> Damage;
        [ReadOnly] public NativeArray<float> Radius;
        [ReadOnly] public NativeArray<float> CritChance;
        [ReadOnly] public NativeArray<float> CritDamage;
        [ReadOnly] public NativeArray<float> Knockback;
        public NativeArray<int> Pierce;
        public NativeArray<int> LastHit;
        public NativeArray<byte> Alive;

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
        public NativeQueue<int>.ParallelWriter Finished;

        public void Execute(int i)
        {
            if (Alive[i] == 0)
            {
                return;
            }

            float2 start = Positions[i];
            float2 velocity = Velocities[i];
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
                    Finish(i, position);
                    return;
                }

                int enemy = FindHit(position, radius, LastHit[i]);
                if (enemy < 0)
                {
                    continue;
                }

                float damage = CombatMath.RollCrit(ref random, Damage[i], CritChance[i], CritDamage[i], out bool crit);
                Hits.Enqueue(new EnemyHit
                {
                    Enemy = enemy,
                    Damage = damage,
                    Knockback = direction * Knockback[i],
                    Flags = crit ? EnemyHitFlags.Crit : (byte)0,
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
            }

            Positions[i] = position;
            Traveled[i] += travel;
            float remaining = Remaining[i] - travel;
            Remaining[i] = remaining;
            if (remaining <= 0f)
            {
                Finish(i, position);
            }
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

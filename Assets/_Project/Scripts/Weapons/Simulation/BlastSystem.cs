using System;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using Random = Unity.Mathematics.Random;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// One explosion waiting for this tick's resolve. Distances in meters. Damage is before armor; every enemy in
    /// the radius rolls its own crit and takes ExecuteBonus times its missing health share on top
    /// (Mega Nail: +0-200 % by missing health), capped at MaxDamage (0 = no cap) before the crit. HitFlags go onto
    /// every hit (true damage).
    /// </summary>
    public struct BlastRequest
    {
        public float2 Position;
        public float2 Direction;
        public float Radius;
        public float Damage;
        public float CritChance;
        public float CritDamage;
        public float Knockback;
        public float ExecuteBonus;
        public float MaxDamage;
        public byte HitFlags;
        public byte Owner;
        public byte Visual;
    }

    /// <summary>
    /// Host-side area damage. Projectiles (and later abilities, mines, bosses' weak points) enqueue explosions
    /// during a tick; Resolve turns each into one hit per enemy inside its radius, read from the horde's spatial
    /// hash in a Burst job, and records a BlastEvent for the presentation. Runs after the projectiles and before
    /// the horde applies its hits, so the hits land in the same tick.
    /// </summary>
    public sealed class BlastSystem : IDisposable
    {
        private static readonly ProfilerMarker ResolveMarker = new ProfilerMarker("Weapons.Blasts");

        private NativeQueue<BlastRequest> pending;
        private NativeList<BlastEvent> resolved;
        private uint tickSeed = 0x6C8E9CF5u;

        public BlastSystem()
        {
            pending = new NativeQueue<BlastRequest>(Allocator.Persistent);
            resolved = new NativeList<BlastEvent>(64, Allocator.Persistent);
        }

        /// <summary>Explosions waiting for Resolve. Jobs write through AsParallelWriter.</summary>
        public NativeQueue<BlastRequest> Pending => pending;

        /// <summary>Explosions of the last Resolve, for the presentation.</summary>
        public NativeList<BlastEvent> Resolved => resolved;

        public void Add(in BlastRequest request)
        {
            pending.Enqueue(request);
        }

        public void Resolve(HordeSimulation horde)
        {
            using (ResolveMarker.Auto())
            {
                resolved.Clear();
                if (pending.Count == 0)
                {
                    return;
                }

                tickSeed = tickSeed * 747796405u + 2891336453u;
                new ResolveBlastsJob
                {
                    Seed = tickSeed,
                    Pending = pending,
                    Resolved = resolved,
                    EnemyPositions = horde.Positions,
                    EnemyAlive = horde.Alive,
                    EnemyHealth = horde.Health,
                    EnemyMaxHealth = horde.MaxHealth,
                    EnemyTypeIndex = horde.TypeIndex,
                    EnemyTypes = horde.Types,
                    HashGrid = horde.HashGrid,
                    HashCellStart = horde.HashCellStart,
                    HashEntries = horde.HashEntries,
                    Hits = horde.PendingHits,
                }.Run();
            }
        }

        public void Clear()
        {
            pending.Clear();
            resolved.Clear();
        }

        public void Dispose()
        {
            if (!pending.IsCreated)
            {
                return;
            }

            pending.Dispose();
            resolved.Dispose();
        }

        [BurstCompile]
        private struct ResolveBlastsJob : IJob
        {
            public uint Seed;
            public NativeQueue<BlastRequest> Pending;
            public NativeList<BlastEvent> Resolved;

            [ReadOnly] public NativeArray<float2> EnemyPositions;
            [ReadOnly] public NativeArray<byte> EnemyAlive;
            [ReadOnly] public NativeArray<float> EnemyHealth;
            [ReadOnly] public NativeArray<float> EnemyMaxHealth;
            [ReadOnly] public NativeArray<byte> EnemyTypeIndex;
            [ReadOnly] public NativeArray<EnemyTypeData> EnemyTypes;

            public GridInfo HashGrid;
            [ReadOnly] public NativeArray<int> HashCellStart;
            [ReadOnly] public NativeArray<int> HashEntries;

            public NativeQueue<EnemyHit> Hits;

            public void Execute()
            {
                var random = new Random(Seed | 1u);
                while (Pending.TryDequeue(out BlastRequest blast))
                {
                    Resolved.Add(new BlastEvent
                    {
                        Position = blast.Position,
                        Radius = blast.Radius,
                        Source = blast.Visual,
                        Owner = blast.Owner,
                    });

                    // Enemies are hit when their body touches the circle, so cells one enemy radius further count too.
                    int2 low = HashGrid.ClampedCellOf(blast.Position - blast.Radius) - 1;
                    int2 high = HashGrid.ClampedCellOf(blast.Position + blast.Radius) + 1;
                    for (int y = low.y; y <= high.y; y++)
                    {
                        for (int x = low.x; x <= high.x; x++)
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
                                HitEnemy(HashEntries[e], blast, ref random);
                            }
                        }
                    }
                }
            }

            private void HitEnemy(int enemy, in BlastRequest blast, ref Random random)
            {
                if (EnemyAlive[enemy] == 0)
                {
                    return;
                }

                float2 offset = EnemyPositions[enemy] - blast.Position;
                float reach = blast.Radius + EnemyTypes[EnemyTypeIndex[enemy]].Radius;
                float distanceSq = math.lengthsq(offset);
                if (distanceSq > reach * reach)
                {
                    return;
                }

                float maxHealth = EnemyMaxHealth[enemy];
                float missing = maxHealth > 0f ? math.saturate(1f - EnemyHealth[enemy] / maxHealth) : 0f;
                float baseDamage = blast.Damage * (1f + blast.ExecuteBonus * missing);
                if (blast.MaxDamage > 0f)
                {
                    baseDamage = math.min(baseDamage, blast.MaxDamage);
                }

                float damage = CombatMath.RollCrit(ref random, baseDamage, blast.CritChance, blast.CritDamage, out bool crit);

                // Pushed away from the center; an enemy right on it is pushed along the flight direction.
                float2 away = distanceSq > 0.0001f ? offset * math.rsqrt(distanceSq) : math.normalizesafe(blast.Direction, new float2(0f, 1f));
                Hits.Enqueue(new EnemyHit
                {
                    Enemy = enemy,
                    Damage = damage,
                    Knockback = away * blast.Knockback,
                    Direction = away,
                    Flags = (byte)((crit ? EnemyHitFlags.Crit : 0) | blast.HitFlags),
                    Source = blast.Visual,
                    Owner = blast.Owner,
                });
            }
        }
    }
}

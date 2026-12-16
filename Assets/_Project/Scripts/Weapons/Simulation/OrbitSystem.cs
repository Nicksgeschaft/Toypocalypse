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
    /// <summary>A set of blades circling a player (Pinwheel and similar weapons).</summary>
    public struct OrbitGroup
    {
        public byte Active;
        public byte Owner;
        public byte HitGroup;
        public byte Visual;
        public int Count;
        public float Radius;
        public float BladeRadius;
        public float AngularSpeed;
        public float StartTime;
        public float EndTime;
        public float Damage;
        public float CritChance;
        public float CritDamage;
        public float Knockback;
        public float HitInterval;
    }

    /// <summary>
    /// Host-side orbiting blades. Each blade hits an enemy at most once per hit interval, tracked per hit group
    /// in the horde's immunity table, and knocks it away from the player.
    /// </summary>
    public sealed class OrbitSystem : IDisposable
    {
        private NativeArray<OrbitGroup> groups;

        private static readonly ProfilerMarker SimulateMarker = new ProfilerMarker("Weapons.Orbits");

        private uint tickSeed = 7;

        public OrbitSystem(int capacity)
        {
            groups = new NativeArray<OrbitGroup>(capacity, Allocator.Persistent);
        }

        public NativeArray<OrbitGroup> Groups => groups;

        /// <summary>Starts a group, or replaces the group in the given slot. Returns the slot or -1.</summary>
        public int Start(int slot, in OrbitGroup group)
        {
            if (slot < 0 || slot >= Groups.Length || groups[slot].Active == 0 || groups[slot].HitGroup != group.HitGroup)
            {
                slot = -1;
                for (int i = 0; i < Groups.Length; i++)
                {
                    if (groups[i].Active == 0)
                    {
                        slot = i;
                        break;
                    }
                }
            }

            if (slot < 0)
            {
                return -1;
            }

            OrbitGroup active = group;
            active.Active = 1;
            groups[slot] = active;
            return slot;
        }

        public void Stop(int slot)
        {
            if (slot >= 0 && slot < Groups.Length)
            {
                groups[slot] = default;
            }
        }

        public void Simulate(float runTime, HordeSimulation horde)
        {
            using (SimulateMarker.Auto())
            {
                for (int g = 0; g < Groups.Length; g++)
                {
                    if (groups[g].Active != 0 && runTime >= groups[g].EndTime)
                    {
                        groups[g] = default;
                    }
                }

                tickSeed = tickSeed * 747796405u + 2891336453u;
                new OrbitHitJob
                {
                    RunTime = runTime,
                    Seed = tickSeed,
                    Groups = Groups,
                    Players = horde.Players,
                    EnemyPositions = horde.Positions,
                    EnemyAlive = horde.Alive,
                    EnemyTypeIndex = horde.TypeIndex,
                    EnemyTypes = horde.Types,
                    HashGrid = horde.HashGrid,
                    HashCellStart = horde.HashCellStart,
                    HashEntries = horde.HashEntries,
                    Immunity = horde.HitImmunityUntil,
                    Hits = horde.PendingHits,
                }.Run();
            }
        }

        /// <summary>World position of a blade at a given run time (also used to draw it between ticks).</summary>
        public static float2 BladePosition(in OrbitGroup group, float2 center, int blade, float runTime)
        {
            float angle = group.AngularSpeed * (runTime - group.StartTime) + blade * (2f * math.PI / group.Count);
            return center + new float2(math.cos(angle), math.sin(angle)) * group.Radius;
        }

        public void Clear()
        {
            for (int g = 0; g < Groups.Length; g++)
            {
                groups[g] = default;
            }
        }

        public void Dispose()
        {
            if (Groups.IsCreated)
            {
                groups.Dispose();
            }
        }

        [BurstCompile]
        private struct OrbitHitJob : IJob
        {
            public float RunTime;
            public uint Seed;
            [ReadOnly] public NativeArray<OrbitGroup> Groups;
            [ReadOnly] public NativeArray<HordePlayer> Players;
            [ReadOnly] public NativeArray<float2> EnemyPositions;
            [ReadOnly] public NativeArray<byte> EnemyAlive;
            [ReadOnly] public NativeArray<byte> EnemyTypeIndex;
            [ReadOnly] public NativeArray<EnemyTypeData> EnemyTypes;
            public GridInfo HashGrid;
            [ReadOnly] public NativeArray<int> HashCellStart;
            [ReadOnly] public NativeArray<int> HashEntries;
            public NativeArray<float> Immunity;
            public NativeQueue<EnemyHit> Hits;

            public void Execute()
            {
                var random = new Random(math.hash(new uint2(Seed, 17u)) | 1u);

                for (int g = 0; g < Groups.Length; g++)
                {
                    OrbitGroup group = Groups[g];
                    if (group.Active == 0 || group.Count <= 0)
                    {
                        continue;
                    }

                    HordePlayer owner = Players[group.Owner];
                    if (owner.Alive == 0)
                    {
                        continue;
                    }

                    for (int b = 0; b < group.Count; b++)
                    {
                        float2 blade = BladePosition(group, owner.Position, b, RunTime);
                        HitAround(blade, owner.Position, group, ref random);
                    }
                }
            }

            private void HitAround(float2 blade, float2 center, in OrbitGroup group, ref Random random)
            {
                int2 cell = HashGrid.ClampedCellOf(blade);
                int reachCells = (int)math.ceil(group.BladeRadius / HashGrid.CellSize) + 1;
                for (int y = cell.y - reachCells; y <= cell.y + reachCells; y++)
                {
                    for (int x = cell.x - reachCells; x <= cell.x + reachCells; x++)
                    {
                        int2 c = new int2(x, y);
                        if (!HashGrid.InBounds(c))
                        {
                            continue;
                        }

                        int cellIndex = HashGrid.Index(c);
                        int end = HashCellStart[cellIndex + 1];
                        for (int e = HashCellStart[cellIndex]; e < end; e++)
                        {
                            int enemy = HashEntries[e];
                            if (EnemyAlive[enemy] == 0)
                            {
                                continue;
                            }

                            float reach = group.BladeRadius + EnemyTypes[EnemyTypeIndex[enemy]].Radius;
                            float2 enemyPosition = EnemyPositions[enemy];
                            if (math.distancesq(enemyPosition, blade) > reach * reach)
                            {
                                continue;
                            }

                            int immunityIndex = enemy * HordeSimulation.MaxHitGroups + group.HitGroup;
                            if (Immunity[immunityIndex] > RunTime)
                            {
                                continue;
                            }

                            Immunity[immunityIndex] = RunTime + group.HitInterval;
                            float damage = CombatMath.RollCrit(ref random, group.Damage, group.CritChance, group.CritDamage, out bool crit);
                            float2 push = math.normalizesafe(enemyPosition - center);
                            Hits.Enqueue(new EnemyHit
                            {
                                Enemy = enemy,
                                Damage = damage,
                                Knockback = push * group.Knockback,
                                Direction = push,
                                Flags = crit ? EnemyHitFlags.Crit : (byte)0,
                                Source = group.Visual,
                                Owner = group.Owner,
                            });
                        }
                    }
                }
            }
        }
    }
}

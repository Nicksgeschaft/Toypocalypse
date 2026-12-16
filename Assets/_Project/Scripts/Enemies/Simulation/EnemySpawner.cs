using System.Collections.Generic;
using Toypocalypse.Core;
using Unity.Mathematics;
using Unity.Profiling;

namespace Toypocalypse.Enemies
{
    /// <summary>Where enemies appear and when they are recycled, from the level definition.</summary>
    public struct SpawnArea
    {
        public float RingMin;
        public float RingMax;
        public float RecycleDistance;
    }

    /// <summary>
    /// Keeps the horde at the target count of the wave table: spawns in a ring just outside each player's view,
    /// recycles enemies far from every player. Deterministic from the run seed.
    /// </summary>
    public sealed class EnemySpawner
    {
        private const int PositionAttempts = 8;
        private const int RecycleIntervalTicks = 10;

        private static readonly ProfilerMarker SpawnMarker = new ProfilerMarker("Horde.Spawner");

        private readonly HordeSimulation horde;
        private readonly WaveTable waveTable;
        private readonly SpawnArea area;
        private readonly BalanceConfig balance;
        private readonly DifficultyDefinition difficulty;
        private readonly List<int> mixTypes = new List<int>(8);
        private readonly List<float> mixWeights = new List<float>(8);
        private Random random;

        public EnemySpawner(HordeSimulation horde, WaveTable waveTable, SpawnArea area, BalanceConfig balance, DifficultyDefinition difficulty, uint runSeed)
        {
            this.horde = horde;
            this.waveTable = waveTable;
            this.area = area;
            this.balance = balance;
            this.difficulty = difficulty;
            random = SeedUtility.CreateRandom(runSeed, SeedUtility.Streams.Spawns);
        }

        /// <summary>Target number of living enemies right now, after player count and caps.</summary>
        public int TargetCount { get; private set; }

        /// <summary>When false, only cheats spawn enemies.</summary>
        public bool Enabled { get; set; } = true;

        public void Tick(long tick, float runTime, int livingPlayers)
        {
            using (SpawnMarker.Auto())
            {
                if (tick % RecycleIntervalTicks == 0)
                {
                    Recycle();
                }

                int segmentIndex = waveTable.SegmentIndexAt(runTime);
                if (!Enabled || segmentIndex < 0 || livingPlayers == 0)
                {
                    TargetCount = 0;
                    return;
                }

                float factor = balance.PlayerCountFactor(livingPlayers);
                int target = (int)math.round(waveTable.TargetCountAt(runTime) * factor);
                TargetCount = math.min(target, math.min(balance.MaxActiveEnemies, horde.Capacity));

                int missing = TargetCount - horde.AliveCount;
                if (missing <= 0)
                {
                    return;
                }

                WaveSegment segment = waveTable.Segments[segmentIndex];
                if (!BuildMix(segment))
                {
                    return;
                }

                int spawns = math.min(missing, balance.MaxSpawnsPerTick);
                for (int s = 0; s < spawns; s++)
                {
                    int type = PickType();
                    if (!TryFindSpawnPosition(type, out float2 position))
                    {
                        continue;
                    }

                    horde.Spawn(type, position, segment.Tier, ScalingFor(segment.Tier));
                }
            }
        }

        /// <summary>Spawns count enemies of a type around a player, ignoring the target count (cheats, events).</summary>
        public int SpawnAround(int typeIndex, int count, int tier, float2 center, float ringMin, float ringMax)
        {
            int spawned = 0;
            EnemyScaling scaling = ScalingFor(tier);
            for (int s = 0; s < count; s++)
            {
                if (TryFindPositionAround(typeIndex, center, ringMin, ringMax, out float2 position)
                    && horde.Spawn(typeIndex, position, tier, scaling) >= 0)
                {
                    spawned++;
                }
            }

            return spawned;
        }

        public EnemyScaling ScalingFor(int tier)
        {
            float difficultyHealth = difficulty != null ? difficulty.EnemyHealthMultiplier : 1f;
            float difficultyDamage = difficulty != null ? difficulty.EnemyAttackDamageMultiplier : 1f;
            return new EnemyScaling
            {
                HealthMultiplier = math.pow(balance.TierHealthMultiplier, tier) * difficultyHealth,
                DamageMultiplier = math.pow(balance.TierDamageMultiplier, tier) * difficultyDamage,
                SpeedMultiplier = 1f + balance.TierSpeedBonus * tier,
            };
        }

        private void Recycle()
        {
            float limitSq = area.RecycleDistance * area.RecycleDistance;
            for (int i = 0; i < horde.Capacity; i++)
            {
                if (horde.Alive[i] == 0)
                {
                    continue;
                }

                float2 position = horde.Positions[i];
                bool near = false;
                for (int p = 0; p < horde.PlayerCount; p++)
                {
                    HordePlayer player = horde.Players[p];
                    if (player.Alive != 0 && math.distancesq(player.Position, position) <= limitSq)
                    {
                        near = true;
                        break;
                    }
                }

                if (!near)
                {
                    horde.Despawn(i);
                }
            }
        }

        private bool BuildMix(WaveSegment segment)
        {
            mixTypes.Clear();
            mixWeights.Clear();
            if (segment.Mix == null)
            {
                return false;
            }

            for (int m = 0; m < segment.Mix.Length; m++)
            {
                int type = horde.TypeIndexOf(segment.Mix[m].Enemy);
                if (type >= 0 && segment.Mix[m].Weight > 0f)
                {
                    mixTypes.Add(type);
                    mixWeights.Add(segment.Mix[m].Weight);
                }
            }

            return mixTypes.Count > 0;
        }

        private int PickType()
        {
            float total = 0f;
            for (int i = 0; i < mixWeights.Count; i++)
            {
                total += mixWeights[i];
            }

            float roll = random.NextFloat(total);
            for (int i = 0; i < mixWeights.Count; i++)
            {
                roll -= mixWeights[i];
                if (roll <= 0f)
                {
                    return mixTypes[i];
                }
            }

            return mixTypes[mixTypes.Count - 1];
        }

        private bool TryFindSpawnPosition(int type, out float2 position)
        {
            int living = 0;
            for (int p = 0; p < horde.PlayerCount; p++)
            {
                living += horde.Players[p].Alive;
            }

            if (living == 0)
            {
                position = default;
                return false;
            }

            // Pick a random living player, so groups that split up all get enemies.
            int pick = random.NextInt(living);
            for (int p = 0; p < horde.PlayerCount; p++)
            {
                if (horde.Players[p].Alive == 0)
                {
                    continue;
                }

                if (pick-- == 0)
                {
                    return TryFindPositionAround(type, horde.Players[p].Position, area.RingMin, area.RingMax, out position);
                }
            }

            position = default;
            return false;
        }

        private bool TryFindPositionAround(int type, float2 center, float ringMin, float ringMax, out float2 position)
        {
            byte mask = horde.Types[type].IgnoresStructures != 0 ? CellMasks.Flyers : CellMasks.Walkers;
            for (int attempt = 0; attempt < PositionAttempts; attempt++)
            {
                float angle = random.NextFloat(2f * math.PI);
                float distance = random.NextFloat(ringMin, ringMax);
                float2 candidate = center + new float2(math.cos(angle), math.sin(angle)) * distance;
                if (!horde.Obstacles.IsBlocked(candidate, mask) && IsAwayFromPlayers(candidate, ringMin * 0.9f))
                {
                    position = candidate;
                    return true;
                }
            }

            position = default;
            return false;
        }

        private bool IsAwayFromPlayers(float2 candidate, float minDistance)
        {
            float minSq = minDistance * minDistance;
            for (int p = 0; p < horde.PlayerCount; p++)
            {
                HordePlayer player = horde.Players[p];
                if (player.Alive != 0 && math.distancesq(player.Position, candidate) < minSq)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

using Toypocalypse.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Jobs;

namespace Toypocalypse.Enemies
{
    /// <summary>
    /// Moves every enemy one tick: chase the nearest player directly when in sight, else follow the flowfield;
    /// separation from neighbors (position correction, the crowd packs instead of stacking), knockback, sliding along obstacles, no overlap with players, melee contact hits.
    /// Reads neighbors from PrevPositions (state at tick start), writes only its own index.
    /// </summary>
    [BurstCompile]
    public struct HordeMoveJob : IJobParallelFor
    {
        public float DeltaTime;
        public float SeparationStiffness;
        public int MaxNeighbors;
        public float SteeringSharpness;
        public float KnockbackDamping;
        public float ContactPadding;
        public float HitFlashFade;

        [ReadOnly] public NativeArray<float2> PrevPositions;
        [ReadOnly] public NativeArray<byte> Alive;
        [ReadOnly] public NativeArray<byte> TypeIndex;
        [ReadOnly] public NativeArray<float> Speed;
        [ReadOnly] public NativeArray<float> Damage;
        [ReadOnly] public NativeArray<EnemyTypeData> Types;

        public NativeArray<float2> Positions;
        public NativeArray<float2> Velocities;
        public NativeArray<float2> Knockbacks;
        public NativeArray<float> AttackTimers;
        public NativeArray<float> HitFlash;

        public GridInfo HashGrid;
        [ReadOnly] public NativeArray<int> HashCellStart;
        [ReadOnly] public NativeArray<int> HashEntries;

        public GridInfo ObstacleGrid;
        [ReadOnly] public NativeArray<byte> ObstacleCells;
        [ReadOnly] public NativeArray<float2> FlowDirection;

        [ReadOnly] public NativeArray<HordePlayer> Players;
        public int PlayerCount;

        public NativeQueue<PlayerContactHit>.ParallelWriter ContactHits;

        public void Execute(int i)
        {
            if (Alive[i] == 0)
            {
                return;
            }

            EnemyTypeData type = Types[TypeIndex[i]];
            float2 position = PrevPositions[i];
            float radius = type.Radius;
            byte mask = type.IgnoresStructures != 0 ? CellMasks.Flyers : CellMasks.Walkers;

            // Nearest living player.
            int target = -1;
            float targetDistanceSq = float.MaxValue;
            for (int p = 0; p < PlayerCount; p++)
            {
                if (Players[p].Alive == 0)
                {
                    continue;
                }

                float d = math.distancesq(Players[p].Position, position);
                if (d < targetDistanceSq)
                {
                    targetDistanceSq = d;
                    target = p;
                }
            }

            float2 desired = float2.zero;
            if (target >= 0)
            {
                float2 toTarget = Players[target].Position - position;
                float2 direction;
                if (type.IgnoresStructures != 0 || ObstacleMap.HasLineOfSight(ObstacleCells, ObstacleGrid, position, Players[target].Position, mask))
                {
                    direction = math.normalizesafe(toTarget);
                }
                else
                {
                    int2 cell = ObstacleGrid.CellOf(position);
                    direction = ObstacleGrid.InBounds(cell) ? FlowDirection[ObstacleGrid.Index(cell)] : float2.zero;
                    if (math.lengthsq(direction) < 0.01f)
                    {
                        direction = math.normalizesafe(toTarget);
                    }
                }

                desired = direction * Speed[i];
            }

            // Separation: sum of overlaps with neighbors, own hash cell first so touching neighbors are never skipped.
            float2 correction = float2.zero;
            int checkedNeighbors = 0;
            int2 center = HashGrid.ClampedCellOf(position);
            AccumulateOverlap(i, position, radius, HashGrid.Index(center), ref correction, ref checkedNeighbors);
            for (int cy = center.y - 1; cy <= center.y + 1 && checkedNeighbors < MaxNeighbors; cy++)
            {
                for (int cx = center.x - 1; cx <= center.x + 1 && checkedNeighbors < MaxNeighbors; cx++)
                {
                    int2 c = new int2(cx, cy);
                    if ((cx != center.x || cy != center.y) && HashGrid.InBounds(c))
                    {
                        AccumulateOverlap(i, position, radius, HashGrid.Index(c), ref correction, ref checkedNeighbors);
                    }
                }
            }

            float2 velocity = Velocities[i];
            velocity += (desired - velocity) * math.min(1f, SteeringSharpness * DeltaTime);

            float correctionLength = math.length(correction);
            if (correctionLength > 0.0001f)
            {
                // Do not keep pressing into a crowd that pushes back; resolve part of the overlap directly.
                float2 normal = correction / correctionLength;
                float into = math.dot(velocity, normal);
                if (into < 0f)
                {
                    velocity -= into * normal;
                }

                correction = normal * math.min(correctionLength * SeparationStiffness, radius);
            }

            float2 knockback = Knockbacks[i];
            float2 step = (velocity + knockback) * DeltaTime + correction;
            knockback *= math.max(0f, 1f - KnockbackDamping * DeltaTime);

            float2 next = Slide(position, step, radius, mask);

            // Enemies never overlap players; they press against them.
            for (int p = 0; p < PlayerCount; p++)
            {
                if (Players[p].Alive == 0)
                {
                    continue;
                }

                float minDistance = radius + Players[p].Radius;
                float2 offset = next - Players[p].Position;
                float distanceSq = math.lengthsq(offset);
                if (distanceSq < minDistance * minDistance && distanceSq > 0.000001f)
                {
                    float2 pushedOut = Players[p].Position + offset / math.sqrt(distanceSq) * minDistance;
                    if (!ObstacleMap.IsBlocked(ObstacleCells, ObstacleGrid, pushedOut, mask))
                    {
                        next = pushedOut;
                    }
                }
            }

            // Melee contact.
            float timer = math.max(0f, AttackTimers[i] - DeltaTime);
            if (target >= 0 && timer <= 0f)
            {
                float reach = radius + Players[target].Radius + ContactPadding;
                if (math.distancesq(next, Players[target].Position) <= reach * reach)
                {
                    ContactHits.Enqueue(new PlayerContactHit { Player = target, Damage = Damage[i] });
                    timer = type.AttackInterval;
                }
            }

            Positions[i] = next;
            Velocities[i] = velocity;
            Knockbacks[i] = knockback;
            AttackTimers[i] = timer;
            HitFlash[i] = math.max(0f, HitFlash[i] - HitFlashFade * DeltaTime);
        }

        private void AccumulateOverlap(int self, float2 position, float radius, int cellIndex, ref float2 correction, ref int checkedNeighbors)
        {
            int end = HashCellStart[cellIndex + 1];
            for (int e = HashCellStart[cellIndex]; e < end && checkedNeighbors < MaxNeighbors; e++)
            {
                int other = HashEntries[e];
                if (other == self || Alive[other] == 0)
                {
                    continue;
                }

                checkedNeighbors++;
                float2 offset = position - PrevPositions[other];
                float minDistance = radius + Types[TypeIndex[other]].Radius;
                float distanceSq = math.lengthsq(offset);
                if (distanceSq >= minDistance * minDistance)
                {
                    continue;
                }

                float distance = math.sqrt(distanceSq);

                // Exactly stacked enemies split in a direction derived from both indices, so the pair separates.
                float2 away = distance > 0.0001f
                    ? offset / distance
                    : math.normalizesafe(new float2(math.sin((self - other) * 1.7f), math.cos((self - other) * 2.3f)), new float2(1f, 0f));

                // Each side resolves half of the overlap.
                correction += away * ((minDistance - distance) * 0.5f);
            }
        }

        private float2 Slide(float2 position, float2 step, float radius, byte mask)
        {
            float2 next = position + step;
            if (!BlockedWithRadius(next, step, radius, mask))
            {
                return next;
            }

            float2 alongX = new float2(next.x, position.y);
            if (!BlockedWithRadius(alongX, new float2(step.x, 0f), radius, mask))
            {
                return alongX;
            }

            float2 alongY = new float2(position.x, next.y);
            if (!BlockedWithRadius(alongY, new float2(0f, step.y), radius, mask))
            {
                return alongY;
            }

            return position;
        }

        private bool BlockedWithRadius(float2 position, float2 step, float radius, byte mask)
        {
            float2 probe = position + math.normalizesafe(step) * radius;
            return ObstacleMap.IsBlocked(ObstacleCells, ObstacleGrid, probe, mask);
        }
    }

    /// <summary>Applies all hits of a tick: armor, health, knockback, hit flash; records deaths and hit reports.</summary>
    [BurstCompile]
    public struct ApplyEnemyHitsJob : IJob
    {
        public float MaxArmorReduction;
        public int MaxHitReports;

        public NativeQueue<EnemyHit> Hits;
        [ReadOnly] public NativeArray<EnemyTypeData> Types;
        [ReadOnly] public NativeArray<byte> TypeIndex;
        [ReadOnly] public NativeArray<byte> Tier;
        [ReadOnly] public NativeArray<float2> Positions;

        public NativeArray<byte> Alive;
        public NativeArray<float> Health;
        public NativeArray<float2> Knockbacks;
        public NativeArray<float> HitFlash;

        public NativeList<EnemyDeath> Deaths;
        public NativeList<int> DeadSlots;
        public NativeList<ImpactEvent> Reports;

        public void Execute()
        {
            while (Hits.TryDequeue(out EnemyHit hit))
            {
                int i = hit.Enemy;
                if (i < 0 || i >= Alive.Length || Alive[i] == 0)
                {
                    continue;
                }

                float damage = (hit.Flags & EnemyHitFlags.TrueDamage) != 0
                    ? hit.Damage
                    : CombatMath.DamageAfterArmor(hit.Damage, Types[TypeIndex[i]].Armor, MaxArmorReduction);
                Health[i] -= damage;
                Knockbacks[i] += hit.Knockback;
                HitFlash[i] = 1f;

                if (Reports.Length < MaxHitReports)
                {
                    Reports.Add(new ImpactEvent
                    {
                        Position = Positions[i],
                        Direction = hit.Direction,
                        Amount = damage,
                        Source = hit.Source,
                        Owner = hit.Owner,
                        Flags = hit.Flags,
                    });
                }

                if (Health[i] <= 0f)
                {
                    Alive[i] = 0;
                    Deaths.Add(new EnemyDeath
                    {
                        Position = Positions[i],
                        Direction = hit.Direction,
                        TypeIndex = TypeIndex[i],
                        Tier = Tier[i],
                        Owner = hit.Owner,
                    });
                    DeadSlots.Add(i);
                }
            }
        }
    }
}

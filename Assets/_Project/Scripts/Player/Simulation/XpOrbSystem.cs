using System;
using Toypocalypse.Enemies;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace Toypocalypse.Player
{
    public struct OrbPickup
    {
        public int Player;
        public int Value;
    }

    /// <summary>
    /// Experience orbs on the ground (host side, NativeArrays). Orbs inside a player's pickup radius fly to that
    /// player and are collected. When full, new orbs merge into an existing one, so no experience is lost.
    /// </summary>
    public sealed class XpOrbSystem : IDisposable
    {
        private NativeArray<float2> positions;
        private NativeArray<float2> prevPositions;
        private NativeArray<float> speeds;
        private NativeArray<int> values;
        private NativeArray<sbyte> targets;
        private NativeArray<byte> alive;
        private NativeArray<float> pickupRadius;

        private static readonly ProfilerMarker SimulateMarker = new ProfilerMarker("Player.XpOrbs");

        private NativeList<int> freeSlots;
        private NativeQueue<OrbPickup> pickups;
        private NativeQueue<int> collected;
        private int mergeCursor;

        public XpOrbSystem(int capacity, int maxPlayers)
        {
            Capacity = capacity;
            positions = new NativeArray<float2>(capacity, Allocator.Persistent);
            prevPositions = new NativeArray<float2>(capacity, Allocator.Persistent);
            speeds = new NativeArray<float>(capacity, Allocator.Persistent);
            values = new NativeArray<int>(capacity, Allocator.Persistent);
            targets = new NativeArray<sbyte>(capacity, Allocator.Persistent);
            alive = new NativeArray<byte>(capacity, Allocator.Persistent);
            pickupRadius = new NativeArray<float>(maxPlayers, Allocator.Persistent);

            freeSlots = new NativeList<int>(capacity, Allocator.Persistent);
            for (int i = capacity - 1; i >= 0; i--)
            {
                freeSlots.Add(i);
            }

            pickups = new NativeQueue<OrbPickup>(Allocator.Persistent);
            collected = new NativeQueue<int>(Allocator.Persistent);
        }

        public int Capacity { get; }
        public int ActiveCount { get; private set; }

        public NativeArray<float2> Positions => positions;
        public NativeArray<float2> PrevPositions => prevPositions;
        public NativeArray<float> Speed => speeds;
        public NativeArray<int> Value => values;
        public NativeArray<sbyte> Target => targets;
        public NativeArray<byte> Alive => alive;

        /// <summary>Pickup radius per player in meters, set from the player's stats.</summary>
        public NativeArray<float> PickupRadius => pickupRadius;

        public void SetPickupRadius(int player, float radius)
        {
            pickupRadius[player] = radius;
        }

        public void Spawn(float2 position, int value)
        {
            if (value <= 0)
            {
                return;
            }

            if (freeSlots.Length == 0)
            {
                // Merge into some living orb (round robin), so the total stays correct.
                for (int n = 0; n < Capacity; n++)
                {
                    mergeCursor = (mergeCursor + 1) % Capacity;
                    if (alive[mergeCursor] != 0)
                    {
                        values[mergeCursor] += value;
                        return;
                    }
                }

                return;
            }

            int i = freeSlots[freeSlots.Length - 1];
            freeSlots.RemoveAt(freeSlots.Length - 1);
            positions[i] = position;
            prevPositions[i] = position;
            speeds[i] = 0f;
            values[i] = value;
            targets[i] = -1;
            alive[i] = 1;
            ActiveCount++;
        }

        /// <summary>Moves orbs and collects them. Pickups of this tick are handed to the callback target array.</summary>
        public void Simulate(float deltaTime, NativeArray<HordePlayer> players, int playerCount, float magnetSpeed, float collectDistance, int[] collectedPerPlayer)
        {
            using (SimulateMarker.Auto())
            {
                NativeArray<float2>.Copy(Positions, PrevPositions);

                new XpOrbJob
                {
                    DeltaTime = deltaTime,
                    MagnetSpeed = magnetSpeed,
                    CollectDistance = collectDistance,
                    Players = players,
                    PlayerCount = playerCount,
                    PickupRadius = PickupRadius,
                    Positions = Positions,
                    Speed = Speed,
                    Value = Value,
                    Target = Target,
                    Alive = Alive,
                    Pickups = pickups.AsParallelWriter(),
                    Collected = collected.AsParallelWriter(),
                }.Schedule(Capacity, 128).Complete();

                Array.Clear(collectedPerPlayer, 0, collectedPerPlayer.Length);
                while (pickups.TryDequeue(out OrbPickup pickup))
                {
                    if (pickup.Player >= 0 && pickup.Player < collectedPerPlayer.Length)
                    {
                        collectedPerPlayer[pickup.Player] += pickup.Value;
                    }
                }

                while (collected.TryDequeue(out int slot))
                {
                    freeSlots.Add(slot);
                    ActiveCount--;
                }
            }
        }

        /// <summary>Pulls every orb to the nearest player (vacuum pickup, cheats).</summary>
        public void AttractAll()
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (alive[i] != 0 && targets[i] < 0)
                {
                    targets[i] = 0;
                }
            }
        }

        public void Dispose()
        {
            if (!Positions.IsCreated)
            {
                return;
            }

            positions.Dispose();
            prevPositions.Dispose();
            speeds.Dispose();
            values.Dispose();
            targets.Dispose();
            alive.Dispose();
            pickupRadius.Dispose();
            freeSlots.Dispose();
            pickups.Dispose();
            collected.Dispose();
        }

        [BurstCompile]
        private struct XpOrbJob : IJobParallelFor
        {
            public float DeltaTime;
            public float MagnetSpeed;
            public float CollectDistance;
            [ReadOnly] public NativeArray<HordePlayer> Players;
            public int PlayerCount;
            [ReadOnly] public NativeArray<float> PickupRadius;

            public NativeArray<float2> Positions;
            public NativeArray<float> Speed;
            [ReadOnly] public NativeArray<int> Value;
            public NativeArray<sbyte> Target;
            public NativeArray<byte> Alive;

            public NativeQueue<OrbPickup>.ParallelWriter Pickups;
            public NativeQueue<int>.ParallelWriter Collected;

            public void Execute(int i)
            {
                if (Alive[i] == 0)
                {
                    return;
                }

                float2 position = Positions[i];
                int target = Target[i];

                if (target < 0 || target >= PlayerCount || Players[target].Alive == 0)
                {
                    target = -1;
                    float best = float.MaxValue;
                    for (int p = 0; p < PlayerCount; p++)
                    {
                        if (Players[p].Alive == 0)
                        {
                            continue;
                        }

                        float d = math.distancesq(Players[p].Position, position);
                        float reach = PickupRadius[p];
                        if (d <= reach * reach && d < best)
                        {
                            best = d;
                            target = p;
                        }
                    }

                    Target[i] = (sbyte)target;
                    if (target < 0)
                    {
                        return;
                    }
                }

                // Accelerate towards the player so the pull feels snappy.
                float speed = math.min(Speed[i] + MagnetSpeed * 3f * DeltaTime, MagnetSpeed);
                Speed[i] = speed;
                float2 toPlayer = Players[target].Position - position;
                float distance = math.length(toPlayer);
                float travel = speed * DeltaTime;

                if (distance <= CollectDistance + travel)
                {
                    Alive[i] = 0;
                    Pickups.Enqueue(new OrbPickup { Player = target, Value = Value[i] });
                    Collected.Enqueue(i);
                    return;
                }

                Positions[i] = position + toPlayer / distance * travel;
            }
        }
    }
}

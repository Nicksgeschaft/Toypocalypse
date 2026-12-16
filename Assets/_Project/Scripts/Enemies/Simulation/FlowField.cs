using System;
using Toypocalypse.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Toypocalypse.Enemies
{
    /// <summary>
    /// Distance field from all players outwards over the obstacle grid (multi-source breadth-first search)
    /// and its gradient as a direction per cell. Enemies without line of sight to a player follow the direction.
    /// </summary>
    public sealed class FlowField : IDisposable
    {
        public const int Unreachable = int.MaxValue;

        private readonly ObstacleMap obstacles;
        private NativeArray<int> queue;
        private NativeArray<int> sources;

        public FlowField(ObstacleMap obstacles, int maxPlayers)
        {
            this.obstacles = obstacles;
            int cells = obstacles.Grid.CellCount;
            Distance = new NativeArray<int>(cells, Allocator.Persistent);
            Direction = new NativeArray<float2>(cells, Allocator.Persistent);
            queue = new NativeArray<int>(cells, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            sources = new NativeArray<int>(maxPlayers, Allocator.Persistent);
        }

        public NativeArray<int> Distance { get; private set; }

        public NativeArray<float2> Direction { get; private set; }

        public JobHandle Schedule(NativeArray<HordePlayer> players, int playerCount, JobHandle dependency)
        {
            GridInfo grid = obstacles.Grid;
            int sourceCount = 0;
            for (int i = 0; i < playerCount; i++)
            {
                if (players[i].Alive == 0)
                {
                    continue;
                }

                int2 cell = grid.CellOf(players[i].Position);
                if (grid.InBounds(cell))
                {
                    sources[sourceCount++] = grid.Index(cell);
                }
            }

            JobHandle search = new FlowFieldSearchJob
            {
                Grid = grid,
                Cells = obstacles.Cells,
                Mask = CellMasks.Walkers,
                Sources = sources,
                SourceCount = sourceCount,
                Queue = queue,
                Distance = Distance,
            }.Schedule(dependency);

            return new FlowFieldDirectionJob
            {
                Grid = grid,
                Distance = Distance,
                Direction = Direction,
            }.Schedule(grid.CellCount, 256, search);
        }

        public void Dispose()
        {
            if (Distance.IsCreated)
            {
                Distance.Dispose();
                Direction.Dispose();
                queue.Dispose();
                sources.Dispose();
            }
        }
    }

    [BurstCompile]
    public struct FlowFieldSearchJob : IJob
    {
        public GridInfo Grid;
        [ReadOnly] public NativeArray<byte> Cells;
        public byte Mask;
        [ReadOnly] public NativeArray<int> Sources;
        public int SourceCount;
        public NativeArray<int> Queue;
        public NativeArray<int> Distance;

        public void Execute()
        {
            for (int c = 0; c < Distance.Length; c++)
            {
                Distance[c] = FlowField.Unreachable;
            }

            int head = 0;
            int tail = 0;
            for (int s = 0; s < SourceCount; s++)
            {
                int source = Sources[s];
                if (Distance[source] != 0)
                {
                    Distance[source] = 0;
                    Queue[tail++] = source;
                }
            }

            while (head < tail)
            {
                int current = Queue[head++];
                int x = current % Grid.Width;
                int y = current / Grid.Width;
                int next = Distance[current] + 1;

                Visit(x - 1, y, next, ref tail);
                Visit(x + 1, y, next, ref tail);
                Visit(x, y - 1, next, ref tail);
                Visit(x, y + 1, next, ref tail);
            }
        }

        private void Visit(int x, int y, int distance, ref int tail)
        {
            if (x < 0 || y < 0 || x >= Grid.Width || y >= Grid.Height)
            {
                return;
            }

            int index = y * Grid.Width + x;
            if ((Cells[index] & Mask) != 0 || Distance[index] <= distance)
            {
                return;
            }

            Distance[index] = distance;
            Queue[tail++] = index;
        }
    }

    [BurstCompile]
    public struct FlowFieldDirectionJob : IJobParallelFor
    {
        public GridInfo Grid;
        [ReadOnly] public NativeArray<int> Distance;
        [WriteOnly] public NativeArray<float2> Direction;

        public void Execute(int index)
        {
            int own = Distance[index];
            if (own == FlowField.Unreachable || own == 0)
            {
                Direction[index] = float2.zero;
                return;
            }

            int x = index % Grid.Width;
            int y = index / Grid.Width;
            float2 gradient = float2.zero;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= Grid.Width || ny >= Grid.Height)
                    {
                        continue;
                    }

                    int neighbor = Distance[ny * Grid.Width + nx];
                    if (neighbor == FlowField.Unreachable)
                    {
                        continue;
                    }

                    gradient += math.normalize(new float2(dx, dy)) * (own - neighbor);
                }
            }

            Direction[index] = math.normalizesafe(gradient);
        }
    }
}

using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Toypocalypse.Enemies
{
    /// <summary>
    /// Uniform grid over the level that sorts enemy indices by cell (counting sort), rebuilt every tick.
    /// Entries of cell c are Entries[CellStart[c] .. CellStart[c + 1]). Positions outside the grid go to the border cells.
    /// </summary>
    public sealed class SpatialHash : IDisposable
    {
        public SpatialHash(float2 origin, float2 size, float cellSize, int capacity)
        {
            Grid = new GridInfo
            {
                Origin = origin,
                CellSize = cellSize,
                Width = math.max(1, (int)math.ceil(size.x / cellSize)),
                Height = math.max(1, (int)math.ceil(size.y / cellSize)),
            };

            CellStart = new NativeArray<int>(Grid.CellCount + 1, Allocator.Persistent);
            Cursor = new NativeArray<int>(Grid.CellCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            Entries = new NativeArray<int>(capacity, Allocator.Persistent);
        }

        public GridInfo Grid { get; }

        public NativeArray<int> CellStart { get; private set; }

        public NativeArray<int> Entries { get; private set; }

        private NativeArray<int> Cursor { get; set; }

        public JobHandle ScheduleBuild(NativeArray<float2> positions, NativeArray<byte> alive, JobHandle dependency)
        {
            return new BuildSpatialHashJob
            {
                Grid = Grid,
                Positions = positions,
                Alive = alive,
                CellStart = CellStart,
                Cursor = Cursor,
                Entries = Entries,
            }.Schedule(dependency);
        }

        public void Dispose()
        {
            if (CellStart.IsCreated)
            {
                CellStart.Dispose();
                Cursor.Dispose();
                Entries.Dispose();
            }
        }
    }

    [BurstCompile]
    public struct BuildSpatialHashJob : IJob
    {
        public GridInfo Grid;
        [ReadOnly] public NativeArray<float2> Positions;
        [ReadOnly] public NativeArray<byte> Alive;
        public NativeArray<int> CellStart;
        public NativeArray<int> Cursor;
        public NativeArray<int> Entries;

        public void Execute()
        {
            int cellCount = Grid.CellCount;
            for (int c = 0; c <= cellCount; c++)
            {
                CellStart[c] = 0;
            }

            for (int i = 0; i < Positions.Length; i++)
            {
                if (Alive[i] != 0)
                {
                    CellStart[Grid.Index(Grid.ClampedCellOf(Positions[i])) + 1]++;
                }
            }

            for (int c = 1; c <= cellCount; c++)
            {
                CellStart[c] += CellStart[c - 1];
            }

            for (int c = 0; c < cellCount; c++)
            {
                Cursor[c] = CellStart[c];
            }

            for (int i = 0; i < Positions.Length; i++)
            {
                if (Alive[i] != 0)
                {
                    int cell = Grid.Index(Grid.ClampedCellOf(Positions[i]));
                    Entries[Cursor[cell]] = i;
                    Cursor[cell]++;
                }
            }
        }
    }
}

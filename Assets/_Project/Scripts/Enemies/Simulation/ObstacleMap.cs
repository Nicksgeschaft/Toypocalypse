using System;
using Toypocalypse.Core;
using Unity.Collections;
using Unity.Mathematics;

namespace Toypocalypse.Enemies
{
    /// <summary>The baked obstacle grid of a level as a NativeArray, readable from Burst jobs.</summary>
    public sealed class ObstacleMap : IDisposable
    {
        public ObstacleMap(ObstacleGrid grid)
        {
            if (grid == null || !grid.IsBaked)
            {
                throw new ArgumentException("The obstacle grid is missing or not baked.", nameof(grid));
            }

            Grid = new GridInfo { Origin = grid.Origin, CellSize = grid.CellSize, Width = grid.Width, Height = grid.Height };
            Cells = new NativeArray<byte>(grid.Cells, Allocator.Persistent);
        }

        public GridInfo Grid { get; }

        public NativeArray<byte> Cells { get; private set; }

        public bool IsBlocked(float2 position, byte mask)
        {
            return IsBlocked(Cells, Grid, position, mask);
        }

        public static bool IsBlocked(NativeArray<byte> cells, in GridInfo grid, float2 position, byte mask)
        {
            int2 cell = grid.CellOf(position);
            if (!grid.InBounds(cell))
            {
                return (mask & (byte)CellFlags.OutOfBounds) != 0;
            }

            return (cells[grid.Index(cell)] & mask) != 0;
        }

        /// <summary>Samples the line every half cell. True if no sample is blocked.</summary>
        public static bool HasLineOfSight(NativeArray<byte> cells, in GridInfo grid, float2 from, float2 to, byte mask)
        {
            float2 delta = to - from;
            float length = math.length(delta);
            float step = grid.CellSize * 0.5f;
            int steps = (int)math.ceil(length / step);
            for (int i = 1; i < steps; i++)
            {
                if (IsBlocked(cells, grid, from + delta * (i / (float)steps), mask))
                {
                    return false;
                }
            }

            return true;
        }

        public void Dispose()
        {
            if (Cells.IsCreated)
            {
                Cells.Dispose();
            }
        }
    }
}

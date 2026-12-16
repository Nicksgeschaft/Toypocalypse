using System;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>How a grid cell affects movement and projectiles (GDD "Gelände").</summary>
    [Flags]
    public enum CellFlags : byte
    {
        Walkable = 0,

        /// <summary>Furniture and toys: blocks walking, projectiles fly through, dashes go over.</summary>
        Structure = 1 << 0,

        /// <summary>Impassable barrier, also for projectiles and dashes.</summary>
        Barrier = 1 << 1,

        /// <summary>Outside the playable area.</summary>
        OutOfBounds = 1 << 2,
    }

    public static class CellMasks
    {
        /// <summary>Cells players and walking enemies cannot enter.</summary>
        public const byte Walkers = (byte)(CellFlags.Structure | CellFlags.Barrier | CellFlags.OutOfBounds);

        /// <summary>Cells flying enemies and projectiles cannot enter.</summary>
        public const byte Flyers = (byte)(CellFlags.Barrier | CellFlags.OutOfBounds);
    }

    /// <summary>
    /// Baked walkability grid of a level, in the XZ plane. Created by an editor tool from the level's colliders;
    /// read by the flow field, enemy movement and the host's player movement check.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/World/Obstacle Grid", fileName = "ObstacleGrid")]
    public sealed class ObstacleGrid : ScriptableObject
    {
        [SerializeField, Tooltip("World position (x, z) of the grid's lower left corner.")]
        private Vector2 origin = new Vector2(-60f, -60f);

        [SerializeField, Min(0.1f)] private float cellSize = 0.5f;
        [SerializeField, Min(1)] private int width = 240;
        [SerializeField, Min(1)] private int height = 240;

        [SerializeField, HideInInspector] private byte[] cells = Array.Empty<byte>();

        public float2 Origin => origin;
        public float CellSize => cellSize;
        public int Width => width;
        public int Height => height;
        public int CellCount => width * height;

        /// <summary>Raw cell flags, row by row (index = y * Width + x). Copy into a NativeArray for jobs.</summary>
        public byte[] Cells => cells;

        public bool IsBaked => cells != null && cells.Length == CellCount;

        public int2 WorldToCell(float2 worldXZ)
        {
            return (int2)math.floor((worldXZ - Origin) / cellSize);
        }

        public float2 CellCenter(int2 cell)
        {
            return Origin + ((float2)cell + 0.5f) * cellSize;
        }

        public bool InBounds(int2 cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
        }

        public CellFlags GetFlags(int2 cell)
        {
            if (!InBounds(cell) || !IsBaked)
            {
                return CellFlags.OutOfBounds;
            }

            return (CellFlags)cells[cell.y * width + cell.x];
        }

        public bool IsBlocked(float2 worldXZ, byte mask)
        {
            return ((byte)GetFlags(WorldToCell(worldXZ)) & mask) != 0;
        }

#if UNITY_EDITOR
        public void EditorSetData(Vector2 newOrigin, float newCellSize, int newWidth, int newHeight, byte[] newCells)
        {
            if (newCells == null || newCells.Length != newWidth * newHeight)
            {
                throw new ArgumentException("Cell array does not match the grid size.", nameof(newCells));
            }

            origin = newOrigin;
            cellSize = newCellSize;
            width = newWidth;
            height = newHeight;
            cells = newCells;
        }
#endif
    }
}

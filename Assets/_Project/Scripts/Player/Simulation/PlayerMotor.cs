using Toypocalypse.Core;
using Unity.Mathematics;

namespace Toypocalypse.Player
{
    /// <summary>Moves a circle over the obstacle grid and slides along blocked cells. Used by the owner and, from M2, by host validation.</summary>
    public static class PlayerMotor
    {
        private const int ProbeCount = 8;

        public static float2 Move(ObstacleGrid grid, float2 position, float2 delta, float radius)
        {
            float2 next = position + delta;
            if (!IsBlocked(grid, next, radius))
            {
                return next;
            }

            float2 alongX = new float2(next.x, position.y);
            if (!IsBlocked(grid, alongX, radius))
            {
                return alongX;
            }

            float2 alongY = new float2(position.x, next.y);
            return IsBlocked(grid, alongY, radius) ? position : alongY;
        }

        public static bool IsBlocked(ObstacleGrid grid, float2 position, float radius)
        {
            if (grid.IsBlocked(position, CellMasks.Walkers))
            {
                return true;
            }

            for (int i = 0; i < ProbeCount; i++)
            {
                float angle = i * (2f * math.PI / ProbeCount);
                if (grid.IsBlocked(position + new float2(math.cos(angle), math.sin(angle)) * radius, CellMasks.Walkers))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

using Unity.Mathematics;

namespace Toypocalypse.Enemies
{
    /// <summary>A player as the horde sees it: position, collision radius, alive flag.</summary>
    public struct HordePlayer
    {
        public float2 Position;
        public float Radius;
        public byte Alive;
    }

    /// <summary>Per-type values that do not change with tier or difficulty.</summary>
    public struct EnemyTypeData
    {
        public float Radius;
        public float Armor;
        public float AttackInterval;
        public byte IgnoresStructures;
    }

    /// <summary>Health, damage and speed of one spawned enemy after tier and difficulty scaling.</summary>
    public struct EnemyScaling
    {
        public float HealthMultiplier;
        public float DamageMultiplier;
        public float SpeedMultiplier;
    }

    public static class EnemyHitFlags
    {
        public const byte Crit = 1;
    }

    /// <summary>Damage for one enemy, collected from all weapons during a tick and applied at once.</summary>
    public struct EnemyHit
    {
        public int Enemy;
        public float Damage;
        public float2 Knockback;
        public byte Flags;
    }

    /// <summary>Melee hit of an enemy on a player.</summary>
    public struct PlayerContactHit
    {
        public int Player;
        public float Damage;
    }

    public struct EnemyDeath
    {
        public float2 Position;
        public byte TypeIndex;
        public byte Tier;
    }

    /// <summary>Applied damage for damage numbers and hit effects.</summary>
    public struct HitReport
    {
        public float2 Position;
        public float Amount;
        public byte Flags;
    }

    /// <summary>Value description of a uniform grid over the level (spatial hash, flowfield, obstacles).</summary>
    public struct GridInfo
    {
        public float2 Origin;
        public float CellSize;
        public int Width;
        public int Height;

        public int CellCount => Width * Height;

        public int2 CellOf(float2 position)
        {
            return (int2)math.floor((position - Origin) / CellSize);
        }

        public int2 ClampedCellOf(float2 position)
        {
            return math.clamp(CellOf(position), int2.zero, new int2(Width - 1, Height - 1));
        }

        public bool InBounds(int2 cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;
        }

        public int Index(int2 cell)
        {
            return cell.y * Width + cell.x;
        }

        public float2 CellCenter(int2 cell)
        {
            return Origin + ((float2)cell + 0.5f) * CellSize;
        }
    }
}

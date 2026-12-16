using Toypocalypse.Core;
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
        public const byte Crit = CombatFlags.Crit;
        public const byte TrueDamage = CombatFlags.TrueDamage;
    }

    /// <summary>
    /// Damage for one enemy, collected from all weapons during a tick and applied at once. Direction, Source
    /// (weapon visual index) and Owner (player index) only feed the presentation (impact effects, teammate fade).
    /// </summary>
    public struct EnemyHit
    {
        public int Enemy;
        public float Damage;
        public float2 Knockback;
        public float2 Direction;
        public byte Flags;
        public byte Source;
        public byte Owner;
    }

    /// <summary>Melee hit of an enemy on a player.</summary>
    public struct PlayerContactHit
    {
        public int Player;
        public float Damage;
    }

    /// <summary>
    /// An enemy died this tick. Direction is the push of the killing hit (presentation only); Owner is the player
    /// whose hit killed it (kill counters such as Rivet's passive), CombatSource.None if unknown.
    /// </summary>
    public struct EnemyDeath
    {
        public float2 Position;
        public float2 Direction;
        public byte TypeIndex;
        public byte Tier;
        public byte Owner;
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

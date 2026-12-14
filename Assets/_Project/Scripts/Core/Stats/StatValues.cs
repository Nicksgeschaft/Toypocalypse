using System;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Final stat values of one character, in runtime units (meters, seconds, fractions).
    /// A plain struct so it can be copied into Burst jobs.
    /// </summary>
    [Serializable]
    public struct StatValues
    {
        public float MoveSpeed;        // m/s
        public float PickupRadius;     // m
        public float CritChance;       // 0..1
        public float CritDamage;       // multiplier, 2 = 200 %
        public float MaxHealth;
        public float Armor;
        public float HealthRegen;      // health per second
        public float Damage;           // multiplier, 1 = 100 %
        public float Haste;            // ability haste points
        public float ProjectileCount;  // extra projectiles
        public float AreaSize;         // multiplier
        public float Duration;         // multiplier
        public float XpGain;           // multiplier
        public float GoldGain;         // multiplier

        public float Get(StatId stat)
        {
            switch (stat)
            {
                case StatId.MoveSpeed: return MoveSpeed;
                case StatId.PickupRadius: return PickupRadius;
                case StatId.CritChance: return CritChance;
                case StatId.CritDamage: return CritDamage;
                case StatId.MaxHealth: return MaxHealth;
                case StatId.Armor: return Armor;
                case StatId.HealthRegen: return HealthRegen;
                case StatId.Damage: return Damage;
                case StatId.Haste: return Haste;
                case StatId.ProjectileCount: return ProjectileCount;
                case StatId.AreaSize: return AreaSize;
                case StatId.Duration: return Duration;
                case StatId.XpGain: return XpGain;
                case StatId.GoldGain: return GoldGain;
                default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }

        public void Set(StatId stat, float value)
        {
            switch (stat)
            {
                case StatId.MoveSpeed: MoveSpeed = value; break;
                case StatId.PickupRadius: PickupRadius = value; break;
                case StatId.CritChance: CritChance = value; break;
                case StatId.CritDamage: CritDamage = value; break;
                case StatId.MaxHealth: MaxHealth = value; break;
                case StatId.Armor: Armor = value; break;
                case StatId.HealthRegen: HealthRegen = value; break;
                case StatId.Damage: Damage = value; break;
                case StatId.Haste: Haste = value; break;
                case StatId.ProjectileCount: ProjectileCount = value; break;
                case StatId.AreaSize: AreaSize = value; break;
                case StatId.Duration: Duration = value; break;
                case StatId.XpGain: XpGain = value; break;
                case StatId.GoldGain: GoldGain = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }
    }
}

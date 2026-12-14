namespace Toypocalypse.Core
{
    /// <summary>The 14 character stats from the GDD (section "Steuerung, Kamera, Stats").</summary>
    public enum StatId : byte
    {
        MoveSpeed = 0,
        PickupRadius = 1,
        CritChance = 2,
        CritDamage = 3,
        MaxHealth = 4,
        Armor = 5,
        HealthRegen = 6,
        Damage = 7,
        Haste = 8,
        ProjectileCount = 9,
        AreaSize = 10,
        Duration = 11,
        XpGain = 12,
        GoldGain = 13,
    }

    /// <summary>
    /// Where a modifier comes from. Percent modifiers of the same source add up;
    /// different sources multiply (GDD, "Stapel-Regeln").
    /// </summary>
    public enum StatSource : byte
    {
        RunPassive = 0,
        Meta = 1,
        Augment = 2,
        CharacterPassive = 3,
        Temporary = 4,
    }

    public enum ModifierKind : byte
    {
        /// <summary>Added to the base value, e.g. +150 max health or +8 armor.</summary>
        Flat = 0,

        /// <summary>Fraction, e.g. 0.10 for +10 %.</summary>
        Percent = 1,
    }

    public static class StatIds
    {
        public const int Count = 14;
    }

    /// <summary>One stat change. Value is a fraction for percent modifiers (0.10 = +10 %).</summary>
    [System.Serializable]
    public struct StatModifier
    {
        public StatId Stat;
        public StatSource Source;
        public ModifierKind Kind;
        public float Value;

        public StatModifier(StatId stat, StatSource source, ModifierKind kind, float value)
        {
            Stat = stat;
            Source = source;
            Kind = kind;
            Value = value;
        }
    }
}

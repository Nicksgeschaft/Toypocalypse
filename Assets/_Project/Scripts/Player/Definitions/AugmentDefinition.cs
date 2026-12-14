using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>
    /// Effects of augments that are more than stat changes. Implemented when augments are built (M4).
    /// </summary>
    public enum AugmentEffectKind : byte
    {
        None = 0,
        GoldOnKill = 1,
        HealOnGold = 2,
        HealthPackOnKill = 3,
        PeriodicVacuum = 4,
        DamageByDistance = 5,
        DamagePerArmor = 6,
        EliteBomb = 7,
        CompanionDamage = 8,
        LevelUpBurst = 9,
        RotatingStats = 10,
        OscillatingHaste = 11,
        SpeedPerLevelUp = 12,
        ProjectilesPerLevels = 13,
        DamagePerNearbyTeammate = 14,
        FasterRevive = 15,
    }

    [Serializable]
    public struct AugmentStatEntry
    {
        public StatId Stat;
        public ModifierKind Kind;

        [Tooltip("Flat value, or fraction for percent (0.40 = +40 %, -0.30 = -30 %).")]
        public float Value;
    }

    /// <summary>A run-wide bonus with an upside and a downside, chosen by team vote at a Glitch Chest.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Augment", fileName = "Augment")]
    public sealed class AugmentDefinition : ContentDefinition
    {
        [SerializeField] private AugmentStatEntry[] statChanges = new AugmentStatEntry[0];
        [SerializeField] private AugmentEffectKind effect;
        [SerializeField, Tooltip("Effect-specific values, described in the GDD.")]
        private float[] effectValues = new float[0];
        [SerializeField] private bool isCoopAugment;

        public IReadOnlyList<AugmentStatEntry> StatChanges => statChanges;
        public AugmentEffectKind Effect => effect;
        public IReadOnlyList<float> EffectValues => effectValues;
        public bool IsCoopAugment => isCoopAugment;

        public void GetModifiers(List<StatModifier> results)
        {
            results.Clear();
            for (int i = 0; i < statChanges.Length; i++)
            {
                AugmentStatEntry entry = statChanges[i];
                results.Add(new StatModifier(entry.Stat, StatSource.Augment, entry.Kind, entry.Value));
            }
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (statChanges.Length == 0 && effect == AugmentEffectKind.None)
            {
                errors.Add("Augment has neither stat changes nor an effect.");
            }
        }
    }
}

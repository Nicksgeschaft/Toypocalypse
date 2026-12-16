using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// A run passive (Stuffing, Tin Skin, Sharpener ...): one stat bonus with five levels.
    /// Passives also unlock weapon evolutions.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Passive", fileName = "Passive")]
    public sealed class PassiveDefinition : ContentDefinition
    {
        public const int MaxLevel = 5;

        [SerializeField] private StatId stat;
        [SerializeField] private ModifierKind kind = ModifierKind.Flat;

        [SerializeField, Tooltip("Total bonus at level 1..5 (not the increment). Percent values as fractions, 0.10 = +10 %.")]
        private float[] totalBonusPerLevel = new float[MaxLevel];

        [SerializeField, Tooltip("Available without unlocking (GDD column 'Start').")]
        private bool inStartPool;

        public StatId Stat => stat;
        public ModifierKind Kind => kind;
        public bool InStartPool => inStartPool;

        /// <summary>The stat modifier of this passive at <paramref name="level"/> (1..5).</summary>
        public float TotalBonusAtLevel(int level)
        {
            return totalBonusPerLevel[Mathf.Clamp(level, 1, MaxLevel) - 1];
        }

        public StatModifier ModifierAtLevel(int level)
        {
            int index = Mathf.Clamp(level, 1, MaxLevel) - 1;
            return new StatModifier(stat, StatSource.RunPassive, kind, totalBonusPerLevel[index]);
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (totalBonusPerLevel == null || totalBonusPerLevel.Length != MaxLevel)
            {
                errors.Add($"Needs exactly {MaxLevel} level values.");
                return;
            }

            for (int i = 1; i < MaxLevel; i++)
            {
                if (totalBonusPerLevel[i] < totalBonusPerLevel[i - 1])
                {
                    errors.Add($"Level {i + 1} bonus is lower than level {i}. Values are totals, not increments.");
                }
            }
        }
    }
}

using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Player
{
    public enum AbilitySlot : byte
    {
        Passive = 0,
        Ability1 = 1,
        Ultimate = 2,
    }

    /// <summary>
    /// A character's passive, ability 1 (E) or ultimate (R). Values follow the GDD:
    /// "180 (+20/Level)" means BaseDamage 180 and DamagePerLevel 20 (per player level in the run).
    /// The behavior itself is implemented per character when that character is built.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Ability", fileName = "Ability")]
    public sealed class AbilityDefinition : ContentDefinition
    {
        [SerializeField] private AbilitySlot slot;

        [SerializeField, Min(0f), Tooltip("Seconds. 0 for passives.")]
        private float cooldown;

        [SerializeField, Min(1), Tooltip("Number of charges, e.g. 2 or 3 for dash abilities.")]
        private int charges = 1;

        [SerializeField] private float baseDamage;
        [SerializeField] private float damagePerLevel;

        [SerializeField, Tooltip("Swarm units.")] private float radius;
        [SerializeField, Tooltip("Swarm units.")] private float range;
        [SerializeField, Tooltip("Seconds.")] private float duration;

        [SerializeField, Tooltip("Ability-specific values, described in the GDD row of the character.")]
        private float[] extraValues = new float[0];

        public AbilitySlot Slot => slot;
        public float Cooldown => cooldown;
        public int Charges => charges;
        public float Radius => radius;
        public float Range => range;
        public float Duration => duration;
        public IReadOnlyList<float> ExtraValues => extraValues;

        public float DamageAtLevel(int playerLevel)
        {
            return baseDamage + damagePerLevel * Mathf.Max(0, playerLevel);
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (slot != AbilitySlot.Passive && cooldown <= 0f)
            {
                errors.Add("Ability 1 and ultimate need a cooldown.");
            }
        }
    }
}

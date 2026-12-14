using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Weapons;
using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>A playable toy (Rivet, Bathy, Knuckle ...) with base values and kit.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Character", fileName = "Character")]
    public sealed class CharacterDefinition : ContentDefinition
    {
        [Header("Base values")]
        [SerializeField, Min(1f)] private float maxHealth = 1000f;
        [SerializeField, Min(0f)] private float armor;

        [Header("Kit")]
        [SerializeField] private WeaponDefinition signatureWeapon;
        [SerializeField] private AbilityDefinition passive;
        [SerializeField] private AbilityDefinition ability1;
        [SerializeField] private AbilityDefinition ultimate;

        [Header("Unlock")]
        [SerializeField, Tooltip("Playable from the start without unlocking.")]
        private bool unlockedAtStart;

        [SerializeField, Tooltip("Order in the character select screen.")]
        private int selectOrder;

        [Header("Presentation")]
        [SerializeField, Tooltip("Visual prefab of the toy, without gameplay components.")]
        private GameObject modelPrefab;

        [SerializeField, Tooltip("Collision radius in Swarm units (Swarm: 65).")]
        private float collisionRadius = 65f;

        public float MaxHealth => maxHealth;
        public float Armor => armor;
        public WeaponDefinition SignatureWeapon => signatureWeapon;
        public AbilityDefinition Passive => passive;
        public AbilityDefinition Ability1 => ability1;
        public AbilityDefinition Ultimate => ultimate;
        public bool UnlockedAtStart => unlockedAtStart;
        public int SelectOrder => selectOrder;
        public GameObject ModelPrefab => modelPrefab;
        public float CollisionRadiusMeters => Units.SwarmToMeters(collisionRadius);

        public StatValues CreateBaseStats(BalanceConfig balance)
        {
            return balance.CreateBaseStats(maxHealth, armor);
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (signatureWeapon == null)
            {
                errors.Add("Signature weapon is missing.");
            }
            else if (!signatureWeapon.IsSignature)
            {
                errors.Add($"'{signatureWeapon.name}' is not marked as a signature weapon.");
            }

            CheckSlot(passive, AbilitySlot.Passive, "Passive", errors);
            CheckSlot(ability1, AbilitySlot.Ability1, "Ability 1", errors);
            CheckSlot(ultimate, AbilitySlot.Ultimate, "Ultimate", errors);
        }

        private static void CheckSlot(AbilityDefinition ability, AbilitySlot expected, string label, List<string> errors)
        {
            if (ability != null && ability.Slot != expected)
            {
                errors.Add($"{label} '{ability.name}' is set up for slot {ability.Slot}.");
            }
        }
    }
}

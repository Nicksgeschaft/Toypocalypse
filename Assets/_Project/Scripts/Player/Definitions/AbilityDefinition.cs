using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Weapons;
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
    /// Code building block an ability is made of. The abilities of all eight characters map onto these; a new
    /// ability picks one and supplies values. New kinds are added here when a character needs one.
    /// </summary>
    public enum AbilityBehaviorKind : byte
    {
        /// <summary>No effect yet (data placeholder).</summary>
        None = 0,

        /// <summary>
        /// Fires Count projectiles into a cone around the aim, optionally after a charge-up, that explode or hit
        /// (Ear Rockets: 9 curving rockets; Mega Nail: one giant nail that explodes on the first enemy).
        /// </summary>
        Projectiles = 1,

        /// <summary>
        /// Passive: after TriggerKills kills, stat bonuses for Duration seconds that fade out, plus bonuses that
        /// grow with every trigger in the run (Fully Wound).
        /// </summary>
        KillStreakBuff = 2,
    }

    /// <summary>
    /// A character's passive, ability 1 (E) or ultimate (R). Values follow the GDD in Swarm units:
    /// "180 (+20/Level)" means BaseDamage 180 and DamagePerLevel 20 (per player level in the run).
    /// Behavior picks the code building block; abilities draw their projectiles and explosions through the same
    /// look interface as weapons.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Ability", fileName = "Ability")]
    public sealed class AbilityDefinition : ContentDefinition, IProjectileLook
    {
        /// <summary>Upper limit for projectiles per cast (budget, readability).</summary>
        public const int MaxProjectiles = 32;

        [SerializeField] private AbilitySlot slot;
        [SerializeField] private AbilityBehaviorKind behavior;

        [SerializeField, Min(0f), Tooltip("Seconds. 0 for passives.")]
        private float cooldown;

        [SerializeField, Min(1), Tooltip("Number of charges, e.g. 2 or 3 for dash abilities.")]
        private int charges = 1;

        [SerializeField] private float baseDamage;
        [SerializeField] private float damagePerLevel;

        [SerializeField, Tooltip("Explosion radius in Swarm units. 0 = projectiles hit one enemy instead.")]
        private float radius;

        [SerializeField, Tooltip("Flight distance in Swarm units.")]
        private float range;

        [SerializeField, Tooltip("Seconds (buff duration for passives).")]
        private float duration;

        [Header("Projectiles")]
        [SerializeField, Min(1)] private int count = 1;

        [SerializeField, Tooltip("The player's projectile count adds projectiles (Ear Rockets: 9 + projectile count).")]
        private bool addsProjectileCount;

        [SerializeField, Range(0f, 360f), Tooltip("Cone in degrees the projectiles are spread over.")]
        private float spread;

        [SerializeField, Tooltip("Each projectile picks a random direction inside the cone (Ear Rockets) instead of an even fan.")]
        private bool randomDirections;

        [SerializeField, Range(0f, 1f), Tooltip("Each projectile flies a random share of the range between (1 - variance) and 1.")]
        private float rangeVariance;

        [SerializeField, Min(0f), Tooltip("Swarm units per second.")]
        private float speed = 1500f;

        [SerializeField, Min(0f), Tooltip("Degrees per second a projectile's path bends at most; each picks a random side and strength.")]
        private float turnRate;

        [SerializeField, Min(0f), Tooltip("Hit radius of a projectile in Swarm units.")]
        private float projectileRadius = 40f;

        [SerializeField, Min(0f), Tooltip("Seconds between the key press and the shot (charge-up).")]
        private float castTime;

        [SerializeField, Min(0f), Tooltip("Extra explosion damage on an enemy at 0 health, scaled by its missing health (2 = up to +200 %).")]
        private float executeBonus;

        [SerializeField, Min(0f), Tooltip("Most damage one hit deals after the execute bonus, before crits. 0 = no cap.")]
        private float maxDamage;

        [SerializeField, Min(0f)] private float maxDamagePerLevel;

        [SerializeField, Tooltip("True damage: ignores enemy armor.")]
        private bool ignoresArmor;

        [SerializeField, Min(0f), Tooltip("Knockback speed in Swarm units per second.")]
        private float knockback;

        [Header("Kill streak buff (passive)")]
        [SerializeField, Min(0), Tooltip("Kills by this player that trigger the buff.")]
        private int triggerKills;

        [SerializeField, Tooltip("Killing an elite triggers the buff at once (elites come with M3).")]
        private bool triggerOnElite;

        [SerializeField, Tooltip("Bonuses while the buff runs, fading to 0 over Duration. Flat haste is ability haste points.")]
        private StatModifier[] buffModifiers = Array.Empty<StatModifier>();

        [SerializeField, Tooltip("Bonuses per trigger so far in the run (2 triggers = twice the value), fading with the buff.")]
        private StatModifier[] stackModifiers = Array.Empty<StatModifier>();

        [SerializeField, Tooltip("Ability-specific values, described in the GDD row of the character.")]
        private float[] extraValues = Array.Empty<float>();

        [Header("Presentation")]
        [SerializeField] private Mesh projectileMesh;

        [SerializeField, Tooltip("Must use an instancing shader (Toypocalypse/InstancedToy).")]
        private Material projectileMaterial;

        [SerializeField, Tooltip("Scale of the projectile mesh in meters (x width, y height, z length).")]
        private Vector3 projectileScale = new Vector3(0.2f, 0.2f, 0.5f);

        [SerializeField, Tooltip("Height above the ground in meters.")]
        private float projectileHeight = 0.7f;

        [SerializeField, Tooltip("Spawned on the owner when the charge-up starts (or when a passive triggers).")]
        private EffectDefinition castEffect;

        [SerializeField, Tooltip("Spawned in front of the owner when the projectiles leave.")]
        private EffectDefinition muzzleEffect;

        [SerializeField, Min(0f)] private float muzzleOffset = 0.5f;

        [SerializeField, Tooltip("Spawned behind every flying projectile.")]
        private EffectDefinition trailEffect;

        [SerializeField, Min(0.01f), Tooltip("Seconds between two trail spawns per projectile.")]
        private float trailInterval = 0.04f;

        [SerializeField, Tooltip("Spawned on every enemy hit by a projectile without explosion.")]
        private EffectDefinition impactEffect;

        [SerializeField, Tooltip("Spawned where a projectile explodes. Authored for a 1 m radius; scaled to the real radius.")]
        private EffectDefinition blastEffect;

        [SerializeField, Range(0f, 1f), Tooltip("Camera shake of the owner's own explosions.")]
        private float blastShake;

        public AbilitySlot Slot => slot;
        public AbilityBehaviorKind Behavior => behavior;
        public float Cooldown => cooldown;
        public int Charges => charges;
        public float Radius => radius;
        public float Range => range;
        public float Duration => duration;
        public int Count => count;
        public float Spread => spread;
        public bool RandomDirections => randomDirections;
        public float RangeVariance => rangeVariance;
        public float Speed => speed;
        public float TurnRate => turnRate;
        public float ProjectileRadius => projectileRadius;
        public float CastTime => castTime;
        public bool AddsProjectileCount => addsProjectileCount;
        public float ExecuteBonus => executeBonus;
        public bool IgnoresArmor => ignoresArmor;
        public float Knockback => knockback;
        public int TriggerKills => triggerKills;
        public bool TriggerOnElite => triggerOnElite;
        public IReadOnlyList<StatModifier> BuffModifiers => buffModifiers;
        public IReadOnlyList<StatModifier> StackModifiers => stackModifiers;
        public IReadOnlyList<float> ExtraValues => extraValues;

        public string LookName => name;
        public Mesh ProjectileMesh => projectileMesh;
        public Material ProjectileMaterial => projectileMaterial;
        public Vector3 ProjectileScale => projectileScale;
        public float ProjectileHeight => projectileHeight;
        public ProjectileBundle ProjectileBundle => default;
        public BladeTrail BladeTrail => default;
        public EffectDefinition ImpactEffect => impactEffect;
        public EffectDefinition MuzzleEffect => muzzleEffect;
        public float MuzzleOffset => muzzleOffset;
        public EffectDefinition CastEffect => castEffect;
        public EffectDefinition TrailEffect => trailEffect;
        public float TrailInterval => trailInterval;
        public EffectDefinition BlastEffect => blastEffect;
        public float BlastShake => blastShake;

        public OwnerGesture Gesture => slot == AbilitySlot.Ability1 ? OwnerGesture.Ability1
            : slot == AbilitySlot.Ultimate ? OwnerGesture.Ultimate
            : OwnerGesture.None;

        public float DamageAtLevel(int playerLevel)
        {
            return baseDamage + damagePerLevel * Mathf.Max(0, playerLevel);
        }

        /// <summary>Damage cap per hit at the player's level (before damage stats); 0 = no cap.</summary>
        public float MaxDamageAtLevel(int playerLevel)
        {
            return maxDamage > 0f ? maxDamage + maxDamagePerLevel * Mathf.Max(0, playerLevel) : 0f;
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (slot != AbilitySlot.Passive && cooldown <= 0f)
            {
                errors.Add("Ability 1 and ultimate need a cooldown.");
            }

            if (slot == AbilitySlot.Passive && behavior == AbilityBehaviorKind.Projectiles)
            {
                errors.Add("A passive cannot be cast; use a passive behavior.");
            }

            if (slot != AbilitySlot.Passive && behavior == AbilityBehaviorKind.KillStreakBuff)
            {
                errors.Add("The kill streak buff is a passive behavior.");
            }

            if (behavior == AbilityBehaviorKind.Projectiles)
            {
                if (count < 1 || count > MaxProjectiles)
                {
                    errors.Add($"Projectile count must be between 1 and {MaxProjectiles}.");
                }

                if (maxDamage > 0f && maxDamage < baseDamage)
                {
                    errors.Add("The damage cap is below the base damage.");
                }

                if (range <= 0f || speed <= 0f)
                {
                    errors.Add("Projectiles need a range and a speed.");
                }

                if (projectileMesh == null || projectileMaterial == null)
                {
                    errors.Add("Projectile mesh and material are needed to draw the projectiles.");
                }
                else if (!projectileMaterial.enableInstancing)
                {
                    errors.Add($"Material '{projectileMaterial.name}' must have GPU instancing enabled.");
                }
            }

            if (behavior == AbilityBehaviorKind.KillStreakBuff)
            {
                if (triggerKills <= 0 && !triggerOnElite)
                {
                    errors.Add("The kill streak buff needs trigger kills or the elite trigger.");
                }

                if (duration <= 0f)
                {
                    errors.Add("The kill streak buff needs a duration.");
                }
            }

            CheckEffect(castEffect, errors);
            CheckEffect(muzzleEffect, errors);
            CheckEffect(trailEffect, errors);
            CheckEffect(impactEffect, errors);
            CheckEffect(blastEffect, errors);
        }

        private static void CheckEffect(EffectDefinition effect, List<string> errors)
        {
            if (effect != null)
            {
                effect.CollectValidationErrors(errors);
            }
        }
    }
}

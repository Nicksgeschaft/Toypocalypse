using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// Code building block a weapon is made of. The 23 weapons of the GDD map onto these;
    /// a new weapon picks one and supplies values, it does not need new code.
    /// </summary>
    public enum WeaponBehaviorKind : byte
    {
        /// <summary>Several shots in the aim direction (Nail Volley).</summary>
        Volley = 0,

        /// <summary>Shots at the nearest enemy (Pea Shooter).</summary>
        TargetedShot = 1,

        /// <summary>Blades circling the player (Pinwheel).</summary>
        Orbit = 2,

        /// <summary>Damage over time in a cone (Water Pistol).</summary>
        ConeOverTime = 3,

        /// <summary>Projectiles leave damaging ground zones (Sparklers, Putty Mines).</summary>
        GroundZone = 4,

        /// <summary>Jumps between enemies (Battery Zap, Bouncy Ball).</summary>
        Chain = 5,

        /// <summary>Flies out and back (Boomerang).</summary>
        Boomerang = 6,

        /// <summary>Pierces and bounces off walls (Marble Slingshot).</summary>
        Ricochet = 7,

        /// <summary>A companion that fights on its own (Wind-up Gorilla, Wind-up Mouse).</summary>
        Companion = 8,

        /// <summary>Delayed strike on enemies or an area (Block Rain, Pull the Plug).</summary>
        DelayedStrike = 9,

        /// <summary>Damaging trail behind the player (Glitter Trail).</summary>
        Trail = 10,

        /// <summary>Permanent aura around the player (Night Light).</summary>
        Aura = 11,

        /// <summary>Line to a teammate (Tin Can Phone).</summary>
        Tether = 12,

        /// <summary>Moving object that rams through enemies (Toy Train).</summary>
        Charge = 13,

        /// <summary>Shield that bursts into a nova (Ice Pack).</summary>
        ShieldNova = 14,
    }

    /// <summary>
    /// Values of one weapon level. Distances in Swarm units as in the GDD; converted to meters at load time.
    /// Fields a behavior does not use stay 0.
    /// </summary>
    [Serializable]
    public struct WeaponLevel
    {
        [Tooltip("Seconds. 0 = permanent effect.")]
        public float Cooldown;

        [Tooltip("Damage per hit, or per second for effects over time.")]
        public float Damage;

        [Tooltip("Projectiles, blades, targets, bounces ... depending on the behavior.")]
        public int Count;

        [Tooltip("Swarm units.")]
        public float Range;

        [Tooltip("Radius or width in Swarm units.")]
        public float Area;

        [Tooltip("Seconds.")]
        public float Duration;

        [Tooltip("Swarm units per second.")]
        public float Speed;

        [Tooltip("Enemies a projectile passes through. -1 = unlimited.")]
        public int Pierce;

        [Tooltip("Behavior-specific value, e.g. bonus crit chance or scaling with armor.")]
        public float Extra;
    }

    /// <summary>A weapon or a weapon evolution, with its values for each level.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ContentDefinition
    {
        public const int MaxLevel = 5;

        [SerializeField] private WeaponBehaviorKind behavior;

        [SerializeField, Tooltip("A character's signature weapon; never offered to other characters.")]
        private bool isSignature;

        [SerializeField, Tooltip("This asset is the evolved form of another weapon and has exactly one level.")]
        private bool isEvolution;

        [SerializeField, Tooltip("Works fully only with teammates (Tin Can Phone, Relay Baton, Picnic Blanket).")]
        private bool isCoopWeapon;

        [SerializeField, Tooltip("Available without unlocking.")]
        private bool inStartPool;

        [SerializeField, Tooltip("Follows the aim direction instead of auto-targeting (signature weapons).")]
        private bool followsAim;

        [SerializeField] private WeaponLevel[] levels = new WeaponLevel[MaxLevel];

        [Header("Evolution")]
        [SerializeField] private WeaponDefinition evolution;
        [SerializeField] private PassiveDefinition evolutionPassive;

        public WeaponBehaviorKind Behavior => behavior;
        public bool IsSignature => isSignature;
        public bool IsEvolution => isEvolution;
        public bool IsCoopWeapon => isCoopWeapon;
        public bool InStartPool => inStartPool;
        public bool FollowsAim => followsAim;
        public WeaponDefinition Evolution => evolution;
        public PassiveDefinition EvolutionPassive => evolutionPassive;

        /// <summary>Number of levels: 5 for a weapon, 1 for an evolution.</summary>
        public int LevelCount => levels?.Length ?? 0;

        /// <summary>Values at <paramref name="level"/> (1-based, clamped to the available levels).</summary>
        public WeaponLevel GetLevel(int level)
        {
            int index = Mathf.Clamp(level, 1, LevelCount) - 1;
            return levels[index];
        }

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            int expected = isEvolution ? 1 : MaxLevel;
            if (LevelCount != expected)
            {
                errors.Add(isEvolution
                    ? "An evolution needs exactly 1 level."
                    : $"A weapon needs exactly {MaxLevel} levels.");
            }

            if (isEvolution)
            {
                if (evolution != null || evolutionPassive != null)
                {
                    errors.Add("An evolution cannot evolve again.");
                }
            }
            else if ((evolution == null) != (evolutionPassive == null))
            {
                errors.Add("Evolution and evolution passive must both be set or both be empty.");
            }
            else if (evolution != null && !evolution.IsEvolution)
            {
                errors.Add($"'{evolution.name}' is linked as evolution but is not marked as one.");
            }

            for (int i = 0; i < LevelCount; i++)
            {
                if (levels[i].Cooldown < 0f || levels[i].Damage < 0f)
                {
                    errors.Add($"Level {i + 1} has a negative cooldown or damage.");
                }
            }
        }
    }
}

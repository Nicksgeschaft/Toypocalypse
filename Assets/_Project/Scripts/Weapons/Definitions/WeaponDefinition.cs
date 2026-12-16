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

        [Tooltip("Damage on every target after the first, as a share of Damage. Used with PierceDamageFlat; both 0 = full damage on every target.")]
        public float PierceDamageShare;

        [Tooltip("Flat damage added to PierceDamageShare on every target after the first.")]
        public float PierceDamageFlat;

        [Tooltip("Seconds between shots of a volley, or between hits on the same enemy for orbits and zones.")]
        public float Interval;

        [Tooltip("Degrees between projectiles fired together.")]
        public float Spread;

        [Tooltip("Knockback speed in Swarm units per second.")]
        public float Knockback;

        [Tooltip("Behavior-specific value, e.g. bonus crit chance or scaling with armor.")]
        public float Extra;
    }

    /// <summary>
    /// How one projectile is drawn: as a bundle of several tracers, e.g. a cluster of nails. Purely visual; the
    /// projectile still hits once with its own radius. Count 0 or 1 draws a single mesh.
    /// </summary>
    [Serializable]
    public struct ProjectileBundle
    {
        [Tooltip("Tracers drawn per projectile. 0 or 1 = one mesh.")]
        public int Count;

        [Tooltip("Distance in meters between the two lanes the tracers alternate on. 0 = one lane.")]
        public float LaneOffset;

        [Tooltip("Distance in meters between tracers along the flight direction.")]
        public float Spacing;

        [Tooltip("Fixed irregularity in meters, so the bundle does not look like a grid.")]
        public float Jitter;

        [Tooltip("Colors the tracers cycle through (multiplied with the material color). Empty = white.")]
        public Color[] Tints;

        /// <summary>Tracers actually drawn (at least 1).</summary>
        public int DrawCount => Count > 1 ? Count : 1;

        /// <summary>Largest sideways distance of a tracer center from the flight line, in meters.</summary>
        public float SideExtent => DrawCount > 1 ? LaneOffset * 0.5f + Jitter : 0f;
    }

    /// <summary>
    /// Afterimages behind orbiting blades, drawn with an effect material so the spin reads as a motion smear.
    /// Purely visual. Count 0 = off.
    /// </summary>
    [Serializable]
    public struct BladeTrail
    {
        [Tooltip("Afterimages per blade. 0 = no trail.")]
        public int Count;

        [Tooltip("Seconds between afterimages along the blade's path.")]
        public float TimeStep;

        [Tooltip("Opacity of the first afterimage; the others fade towards 0.")]
        [Range(0f, 1f)]
        public float Alpha;

        [Tooltip("Effect material (Toypocalypse/InstancedEffect, usually additive) for the afterimages.")]
        public Material Material;
    }

    /// <summary>A weapon or a weapon evolution, with its values for each level.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ContentDefinition, IProjectileLook
    {
        public const int MaxLevel = 5;

        /// <summary>Upper limit for ProjectileBundle.Count: the particle budget per weapon (GDD: readability).</summary>
        public const int MaxBundleCount = 6;

        /// <summary>Upper limit for BladeTrail.Count (draw cost per blade).</summary>
        public const int MaxTrailCount = 6;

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

        [Header("Presentation")]
        [SerializeField, Tooltip("Mesh of projectiles, blades and similar parts. Drawn instanced.")]
        private Mesh projectileMesh;

        [SerializeField, Tooltip("Must use an instancing shader (Toypocalypse/InstancedToy).")]
        private Material projectileMaterial;

        [SerializeField, Tooltip("Scale of the projectile mesh in meters (x width, y height, z length).")]
        private Vector3 projectileScale = new Vector3(0.12f, 0.12f, 0.5f);

        [SerializeField, Tooltip("Height above the ground in meters.")]
        private float projectileHeight = 0.6f;

        [SerializeField, Tooltip("Draws each projectile as a bundle of tracers. Visual only.")]
        private ProjectileBundle projectileBundle;

        [SerializeField, Tooltip("Afterimages behind orbiting blades. Visual only.")]
        private BladeTrail bladeTrail;

        [Header("Effects")]
        [SerializeField, Tooltip("Spawned where this weapon hits an enemy.")]
        private EffectDefinition impactEffect;

        [SerializeField, Tooltip("Spawned in front of the owner when a volley fires.")]
        private EffectDefinition muzzleEffect;

        [SerializeField, Min(0f), Tooltip("Meters in front of the owner where the muzzle effect appears.")]
        private float muzzleOffset = 0.45f;

        [SerializeField, Tooltip("Spawned behind every flying projectile.")]
        private EffectDefinition trailEffect;

        [SerializeField, Min(0.01f), Tooltip("Seconds between two trail spawns per projectile.")]
        private float trailInterval = 0.05f;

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
        public Mesh ProjectileMesh => projectileMesh;
        public Material ProjectileMaterial => projectileMaterial;
        public Vector3 ProjectileScale => projectileScale;
        public float ProjectileHeight => projectileHeight;
        public ProjectileBundle ProjectileBundle => projectileBundle;
        public BladeTrail BladeTrail => bladeTrail;
        public EffectDefinition ImpactEffect => impactEffect;
        public EffectDefinition MuzzleEffect => muzzleEffect;
        public float MuzzleOffset => muzzleOffset;
        public EffectDefinition TrailEffect => trailEffect;
        public float TrailInterval => trailInterval;

        // Weapons do not charge up or explode yet; the members exist for the shared look interface.
        public string LookName => name;
        public EffectDefinition CastEffect => null;
        public EffectDefinition BlastEffect => null;
        public float BlastShake => 0f;

        /// <summary>Signature weapons (and their evolutions) are held by the character; others fire on their own.</summary>
        public OwnerGesture Gesture => isSignature ? OwnerGesture.Attack : OwnerGesture.None;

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
            else if (evolution != null && evolutionPassive == null)
            {
                // A passive without the evolved weapon is allowed: the legend and tooltips show the recipe
                // before the evolved weapon's data exists.
                errors.Add("An evolution needs an evolution passive.");
            }
            else if (evolution != null && !evolution.IsEvolution)
            {
                errors.Add($"'{evolution.name}' is linked as evolution but is not marked as one.");
            }

            if (projectileMesh == null || projectileMaterial == null)
            {
                errors.Add("Projectile mesh and material are needed to draw the weapon.");
            }
            else if (!projectileMaterial.enableInstancing)
            {
                errors.Add($"Material '{projectileMaterial.name}' must have GPU instancing enabled.");
            }

            for (int i = 0; i < LevelCount; i++)
            {
                if (levels[i].Cooldown < 0f || levels[i].Damage < 0f)
                {
                    errors.Add($"Level {i + 1} has a negative cooldown or damage.");
                }

                if (levels[i].PierceDamageShare < 0f || levels[i].PierceDamageFlat < 0f)
                {
                    errors.Add($"Level {i + 1} has negative pierce damage.");
                }
            }

            ProjectileBundle bundle = projectileBundle;
            if (bundle.Count < 0 || bundle.Count > MaxBundleCount)
            {
                errors.Add($"Projectile bundle count must be between 0 and {MaxBundleCount}.");
            }

            if (bundle.LaneOffset < 0f || bundle.Spacing < 0f || bundle.Jitter < 0f)
            {
                errors.Add("Projectile bundle distances cannot be negative.");
            }

            if (bundle.DrawCount > 1)
            {
                // Tracers must stay inside the hit width, or players see nails pass through enemies they do not hit.
                float sideReach = bundle.SideExtent + projectileScale.x * 0.5f;
                for (int i = 0; i < LevelCount; i++)
                {
                    float hitRadius = Units.SwarmToMeters(levels[i].Area);
                    if (sideReach > hitRadius)
                    {
                        errors.Add($"Level {i + 1}: the projectile bundle is {sideReach:0.00} m wide to each side, more than the hit radius of {hitRadius:0.00} m.");
                        break;
                    }
                }
            }

            BladeTrail trail = bladeTrail;
            if (trail.Count < 0 || trail.Count > MaxTrailCount)
            {
                errors.Add($"Blade trail count must be between 0 and {MaxTrailCount}.");
            }
            else if (trail.Count > 0)
            {
                if (trail.TimeStep <= 0f)
                {
                    errors.Add("Blade trail time step must be above 0.");
                }

                if (trail.Material == null || !trail.Material.enableInstancing)
                {
                    errors.Add("Blade trail needs a material with GPU instancing enabled.");
                }
            }

            if (impactEffect != null)
            {
                impactEffect.CollectValidationErrors(errors);
            }

            if (muzzleEffect != null)
            {
                muzzleEffect.CollectValidationErrors(errors);
            }

            if (trailEffect != null)
            {
                trailEffect.CollectValidationErrors(errors);
            }
        }
    }
}

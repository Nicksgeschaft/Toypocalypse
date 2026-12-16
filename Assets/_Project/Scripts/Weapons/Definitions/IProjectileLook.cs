using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// What the owner's body does when a source fires: the toy model plays the matching animation. Derived from
    /// data that exists anyway (signature weapon, ability slot), so new content needs no extra field.
    /// </summary>
    public enum OwnerGesture : byte
    {
        None = 0,

        /// <summary>The character's own weapon fires (recoil).</summary>
        Attack = 1,

        /// <summary>Ability 1 goes off.</summary>
        Ability1 = 2,

        /// <summary>The ultimate goes off.</summary>
        Ultimate = 3,
    }

    /// <summary>
    /// How the projectiles, blades and explosions of one source look: a weapon or a character ability. The
    /// renderers and the combat presentation only see this, so abilities reuse the whole weapon presentation
    /// (instanced projectiles, tracer bundles, impact and muzzle effects) without code of their own.
    /// </summary>
    public interface IProjectileLook
    {
        /// <summary>Name for logs and validation messages.</summary>
        string LookName { get; }

        /// <summary>Animation the owner plays when this source fires.</summary>
        OwnerGesture Gesture { get; }

        Mesh ProjectileMesh { get; }

        /// <summary>Must use an instancing shader (Toypocalypse/InstancedToy).</summary>
        Material ProjectileMaterial { get; }

        /// <summary>Scale of the projectile mesh in meters (x width, y height, z length).</summary>
        Vector3 ProjectileScale { get; }

        /// <summary>Height above the ground in meters.</summary>
        float ProjectileHeight { get; }

        ProjectileBundle ProjectileBundle { get; }

        BladeTrail BladeTrail { get; }

        /// <summary>Spawned where a hit lands on an enemy. May be null.</summary>
        EffectDefinition ImpactEffect { get; }

        /// <summary>Spawned in front of the owner when a volley or an ability fires. May be null.</summary>
        EffectDefinition MuzzleEffect { get; }

        /// <summary>Meters in front of the owner where the muzzle effect appears.</summary>
        float MuzzleOffset { get; }

        /// <summary>Spawned on the owner when an ability starts charging up. May be null.</summary>
        EffectDefinition CastEffect { get; }

        /// <summary>Spawned behind every flying projectile (smoke, sparks). May be null.</summary>
        EffectDefinition TrailEffect { get; }

        /// <summary>Seconds between two trail spawns per projectile.</summary>
        float TrailInterval { get; }

        /// <summary>Spawned where a projectile explodes, scaled to the blast radius. May be null.</summary>
        EffectDefinition BlastEffect { get; }

        /// <summary>Camera shake (trauma 0..1) of the local player's own explosions.</summary>
        float BlastShake { get; }
    }
}

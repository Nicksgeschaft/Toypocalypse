using System;
using Unity.Collections;
using Unity.Mathematics;

namespace Toypocalypse.Core
{
    /// <summary>Flag bits of combat events.</summary>
    public static class CombatFlags
    {
        public const byte Crit = 1;

        /// <summary>True damage: the hit ignores armor (Mega Nail).</summary>
        public const byte TrueDamage = 2;
    }

    /// <summary>Source and owner values that mean "nobody" (e.g. a kill without a known weapon).</summary>
    public static class CombatSource
    {
        public const byte None = byte.MaxValue;
    }

    /// <summary>A hit on an enemy that dealt damage. Source is the weapon visual index, Owner the player index.</summary>
    public struct ImpactEvent
    {
        public float2 Position;
        public float2 Direction;
        public float Amount;
        public byte Source;
        public byte Owner;
        public byte Flags;
    }

    /// <summary>An enemy died. Direction is the push of the killing hit (may be zero).</summary>
    public struct KillEvent
    {
        public float2 Position;
        public float2 Direction;
        public byte EnemyType;
        public byte Tier;
    }

    /// <summary>
    /// A weapon fired (one event per volley, not per projectile). Also used for ability casts: a cast starting
    /// (charge-up) goes to Casts, the release to Shots.
    /// </summary>
    public struct ShotEvent
    {
        public float2 Position;
        public float2 Direction;
        public byte Source;
        public byte Owner;
    }

    /// <summary>A projectile ended (hit, obstacle or range). Lets the presentation finish its tracers.</summary>
    public struct ProjectileEndEvent
    {
        public float2 Position;
        public float2 Direction;
        public float Speed;
        public float Traveled;
        public byte Source;
        public byte Owner;
        public byte Lane;
    }

    /// <summary>An explosion that dealt area damage. Radius in meters; Source is the visual index of what exploded.</summary>
    public struct BlastEvent
    {
        public float2 Position;
        public float Radius;
        public byte Source;
        public byte Owner;
    }

    /// <summary>
    /// What happened in combat since the presentation last looked. On the host the simulation appends after every
    /// tick; on clients (M2) the network events fill the same lists. The presentation reads everything once per
    /// frame and then clears it, so host and client share one presentation path. No allocations after creation.
    /// </summary>
    public sealed class CombatEventStream : IDisposable
    {
        private NativeList<ImpactEvent> impacts;
        private NativeList<KillEvent> kills;
        private NativeList<ShotEvent> shots;
        private NativeList<ProjectileEndEvent> projectileEnds;
        private NativeList<ShotEvent> casts;
        private NativeList<BlastEvent> blasts;

        public CombatEventStream(int initialCapacity)
        {
            impacts = new NativeList<ImpactEvent>(initialCapacity, Allocator.Persistent);
            kills = new NativeList<KillEvent>(initialCapacity, Allocator.Persistent);
            shots = new NativeList<ShotEvent>(initialCapacity, Allocator.Persistent);
            projectileEnds = new NativeList<ProjectileEndEvent>(initialCapacity, Allocator.Persistent);
            casts = new NativeList<ShotEvent>(16, Allocator.Persistent);
            blasts = new NativeList<BlastEvent>(64, Allocator.Persistent);
        }

        public NativeList<ImpactEvent> Impacts => impacts;
        public NativeList<KillEvent> Kills => kills;
        public NativeList<ShotEvent> Shots => shots;
        public NativeList<ProjectileEndEvent> ProjectileEnds => projectileEnds;

        /// <summary>Abilities that started charging up (or a character passive that triggered).</summary>
        public NativeList<ShotEvent> Casts => casts;
        public NativeList<BlastEvent> Blasts => blasts;

        public void Clear()
        {
            impacts.Clear();
            kills.Clear();
            shots.Clear();
            projectileEnds.Clear();
            casts.Clear();
            blasts.Clear();
        }

        public void Dispose()
        {
            if (!impacts.IsCreated)
            {
                return;
            }

            impacts.Dispose();
            kills.Dispose();
            shots.Dispose();
            projectileEnds.Dispose();
            casts.Dispose();
            blasts.Dispose();
        }
    }
}

using Toypocalypse.Core;
using Unity.Mathematics;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// Volley (Nail Volley and similar): after each cooldown fires a burst of Count volleys, Interval seconds
    /// apart. The direction is fixed when the burst starts, so its shots fly as one line; the next burst aims
    /// anew. Each volley is one shot; projectile count adds volleys to the burst. Aim-following weapons shoot where
    /// the player aims (or at the nearest enemy with auto-aim); others shoot at the nearest enemy in range.
    /// </summary>
    public sealed class VolleyBehavior : IWeaponBehavior
    {
        public void Tick(WeaponInstance weapon, in WeaponOwner owner, WeaponWorld world)
        {
            WeaponLevel values = weapon.Values;
            float range = Units.SwarmToMeters(values.Range);

            // The cooldown runs from the start of a burst, also while it is still firing.
            weapon.Cooldown -= world.DeltaTime;
            if (weapon.PendingShots > 0)
            {
                weapon.ShotTimer -= world.DeltaTime;
                if (weapon.ShotTimer <= 0f)
                {
                    FireVolley(weapon, values, owner, world, weapon.BurstDirection, range);
                    weapon.PendingShots--;
                    weapon.ShotTimer += values.Interval;
                }

                return;
            }

            if (weapon.Cooldown > 0f)
            {
                return;
            }

            if (!TryGetDirection(weapon, owner, world, range, out float2 burstDirection))
            {
                // Nothing to shoot at: stay ready.
                weapon.Cooldown = 0f;
                return;
            }

            // Start the burst: the first volley leaves at once, the rest follow every Interval seconds.
            weapon.BurstDirection = burstDirection;
            weapon.Cooldown = CombatMath.Cooldown(values.Cooldown, owner.Stats.Haste);
            FireVolley(weapon, values, owner, world, burstDirection, range);
            weapon.PendingShots = math.max(1, values.Count) + (int)math.max(0f, owner.Stats.ProjectileCount) - 1;
            weapon.ShotTimer = values.Interval;
        }

        public void Remove(WeaponInstance weapon, WeaponWorld world)
        {
        }

        private static bool TryGetDirection(WeaponInstance weapon, in WeaponOwner owner, WeaponWorld world, float range, out float2 direction)
        {
            bool manual = weapon.Definition.FollowsAim && !owner.AutoAim;
            if (manual)
            {
                direction = math.normalizesafe(owner.AimDirection, new float2(0f, 1f));
                return true;
            }

            int target = world.Horde.FindNearest(owner.Position, range);
            if (target >= 0)
            {
                direction = math.normalizesafe(world.Horde.Positions[target] - owner.Position, new float2(0f, 1f));
                return true;
            }

            direction = default;
            return false;
        }

        private static void FireVolley(WeaponInstance weapon, in WeaponLevel values, in WeaponOwner owner, WeaponWorld world, float2 direction, float range)
        {
            StatValues stats = owner.Stats;
            float speed = Units.SwarmToMeters(values.Speed);
            float radius = Units.SwarmToMeters(values.Area) * stats.AreaSize;

            // Piercing nails (Rapid Nailer: 8 + 40 %) deal reduced damage to every target after the first.
            bool reducedFollow = values.PierceDamageShare > 0f || values.PierceDamageFlat > 0f;
            float followDamage = reducedFollow
                ? CombatMath.OutgoingDamage(values.PierceDamageFlat + values.PierceDamageShare * values.Damage, stats.Damage)
                : 0f;

            if (world.Events != null)
            {
                world.Events.Shots.Add(new ShotEvent
                {
                    Position = owner.Position,
                    Direction = direction,
                    Source = weapon.Visual,
                    Owner = (byte)owner.PlayerIndex,
                });
            }

            world.Projectiles.Spawn(new ProjectileSpawn
            {
                Position = owner.Position + direction * radius,
                Velocity = direction * speed,
                Range = range,
                Damage = CombatMath.OutgoingDamage(values.Damage, stats.Damage),
                Radius = radius,
                CritChance = stats.CritChance,
                CritDamage = stats.CritDamage,
                Knockback = Units.SwarmToMeters(values.Knockback),
                Pierce = values.Pierce,
                Owner = (byte)owner.PlayerIndex,
                Visual = weapon.Visual,
                FollowDamage = followDamage,
            });
        }
    }

    /// <summary>
    /// Orbit (Pinwheel and similar): every cooldown, Count + projectile count blades circle the player for
    /// Duration seconds at Range distance. A new cast replaces the running blades.
    /// </summary>
    public sealed class OrbitBehavior : IWeaponBehavior
    {
        public void Tick(WeaponInstance weapon, in WeaponOwner owner, WeaponWorld world)
        {
            weapon.Cooldown -= world.DeltaTime;
            if (weapon.Cooldown > 0f)
            {
                return;
            }

            WeaponLevel values = weapon.Values;
            StatValues stats = owner.Stats;
            float duration = values.Duration * stats.Duration;

            var group = new OrbitGroup
            {
                Owner = (byte)owner.PlayerIndex,
                HitGroup = (byte)weapon.HitGroup,
                Visual = weapon.Visual,
                Count = values.Count + (int)math.max(0f, stats.ProjectileCount),
                Radius = Units.SwarmToMeters(values.Range) * stats.AreaSize,
                BladeRadius = Units.SwarmToMeters(values.Area) * stats.AreaSize,
                AngularSpeed = math.radians(values.Speed),
                StartTime = world.RunTime,
                EndTime = world.RunTime + duration,
                Damage = CombatMath.OutgoingDamage(values.Damage, stats.Damage),
                CritChance = stats.CritChance,
                CritDamage = stats.CritDamage,
                Knockback = Units.SwarmToMeters(values.Knockback),
                HitInterval = values.Interval,
            };

            weapon.OrbitSlot = world.Orbits.Start(weapon.OrbitSlot, group);
            weapon.Cooldown = CombatMath.Cooldown(values.Cooldown, stats.Haste);
        }

        public void Remove(WeaponInstance weapon, WeaponWorld world)
        {
            world.Orbits.Stop(weapon.OrbitSlot);
            weapon.OrbitSlot = -1;
        }
    }
}

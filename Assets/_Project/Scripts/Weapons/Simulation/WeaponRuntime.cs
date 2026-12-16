using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Weapons
{
    /// <summary>A weapon a player owns in this run, with its level and firing state.</summary>
    public sealed class WeaponInstance
    {
        public WeaponInstance(WeaponDefinition definition, int hitGroup, byte visual, int level = 1)
        {
            Definition = definition;
            Level = level;
            HitGroup = hitGroup;
            Visual = visual;
        }

        public WeaponDefinition Definition { get; }
        public int Level { get; set; }
        public int HitGroup { get; }
        public byte Visual { get; }

        public float Cooldown { get; set; }
        public int PendingShots { get; set; }
        public float ShotTimer { get; set; }

        /// <summary>Direction of the running burst, fixed when it starts; all its shots fly this way.</summary>
        public float2 BurstDirection { get; set; }
        public int OrbitSlot { get; set; } = -1;

        public WeaponLevel Values => Definition.GetLevel(Level);
    }

    public sealed class PassiveInstance
    {
        public PassiveInstance(PassiveDefinition definition)
        {
            Definition = definition;
            Level = 1;
        }

        public PassiveDefinition Definition { get; }
        public int Level { get; set; }
    }

    /// <summary>The player a weapon fires for, as of this tick.</summary>
    public struct WeaponOwner
    {
        public int PlayerIndex;
        public float2 Position;
        public float2 AimDirection;
        public bool AutoAim;
        public StatValues Stats;
    }

    /// <summary>The host-side systems weapons and abilities act on.</summary>
    public sealed class WeaponWorld
    {
        public WeaponWorld(HordeSimulation horde, ProjectileSystem projectiles, OrbitSystem orbits, BlastSystem blasts)
        {
            Horde = horde;
            Projectiles = projectiles;
            Orbits = orbits;
            Blasts = blasts;
        }

        public HordeSimulation Horde { get; }
        public ProjectileSystem Projectiles { get; }
        public OrbitSystem Orbits { get; }
        public BlastSystem Blasts { get; }

        /// <summary>Where weapons report shots for the presentation (muzzle flashes). May be null.</summary>
        public CombatEventStream Events { get; set; }
        public float RunTime { get; set; }
        public float DeltaTime { get; set; }
    }

    /// <summary>One reusable weapon behavior (volley, orbit, cone ...). Weapons differ only in their data.</summary>
    public interface IWeaponBehavior
    {
        void Tick(WeaponInstance weapon, in WeaponOwner owner, WeaponWorld world);

        void Remove(WeaponInstance weapon, WeaponWorld world);
    }

    public sealed class WeaponBehaviorRegistry
    {
        private readonly IWeaponBehavior[] behaviors = new IWeaponBehavior[32];
        private readonly HashSet<WeaponBehaviorKind> reportedMissing = new HashSet<WeaponBehaviorKind>();

        public static WeaponBehaviorRegistry CreateDefault()
        {
            var registry = new WeaponBehaviorRegistry();
            registry.Register(WeaponBehaviorKind.Volley, new VolleyBehavior());
            registry.Register(WeaponBehaviorKind.Orbit, new OrbitBehavior());
            return registry;
        }

        public void Register(WeaponBehaviorKind kind, IWeaponBehavior behavior)
        {
            behaviors[(int)kind] = behavior;
        }

        public bool IsSupported(WeaponBehaviorKind kind)
        {
            return behaviors[(int)kind] != null;
        }

        public IWeaponBehavior Get(WeaponBehaviorKind kind)
        {
            IWeaponBehavior behavior = behaviors[(int)kind];
            if (behavior == null && reportedMissing.Add(kind))
            {
                Debug.LogWarning($"Weapons: behavior '{kind}' is not implemented yet; weapons using it do nothing.");
            }

            return behavior;
        }
    }

    /// <summary>
    /// Maps weapons and abilities to a small visual index used by the instanced renderers and the combat events.
    /// Indices are handed out in order of first use and never change during a run.
    /// </summary>
    public sealed class WeaponVisuals
    {
        /// <summary>Most different looks one run can show; CombatSource.None (255) stays free.</summary>
        public const int MaxLooks = 255;

        private readonly List<IProjectileLook> looks = new List<IProjectileLook>();
        private readonly Dictionary<IProjectileLook, byte> lookup = new Dictionary<IProjectileLook, byte>();

        public IReadOnlyList<IProjectileLook> Looks => looks;

        public byte IndexOf(IProjectileLook look)
        {
            if (lookup.TryGetValue(look, out byte index))
            {
                return index;
            }

            if (looks.Count >= MaxLooks)
            {
                Debug.LogError($"WeaponVisuals: more than {MaxLooks} looks; '{look.LookName}' shares the last one.");
                return (byte)(MaxLooks - 1);
            }

            index = (byte)looks.Count;
            looks.Add(look);
            lookup.Add(look, index);
            return index;
        }
    }

    /// <summary>Weapon and passive slots of one player.</summary>
    public sealed class Loadout
    {
        private readonly List<WeaponInstance> weapons = new List<WeaponInstance>(8);
        private readonly List<PassiveInstance> passives = new List<PassiveInstance>(8);
        private readonly WeaponVisuals visuals;
        private readonly int playerIndex;

        public Loadout(int playerIndex, int weaponSlots, int passiveSlots, WeaponVisuals visuals)
        {
            this.playerIndex = playerIndex;
            WeaponSlots = weaponSlots;
            PassiveSlots = passiveSlots;
            this.visuals = visuals;
        }

        public int WeaponSlots { get; }
        public int PassiveSlots { get; set; }
        public IReadOnlyList<WeaponInstance> Weapons => weapons;
        public IReadOnlyList<PassiveInstance> Passives => passives;
        public bool HasFreeWeaponSlot => weapons.Count < WeaponSlots;
        public bool HasFreePassiveSlot => passives.Count < PassiveSlots;

        public WeaponInstance Find(WeaponDefinition definition)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i].Definition == definition)
                {
                    return weapons[i];
                }
            }

            return null;
        }

        public PassiveInstance Find(PassiveDefinition definition)
        {
            for (int i = 0; i < passives.Count; i++)
            {
                if (passives[i].Definition == definition)
                {
                    return passives[i];
                }
            }

            return null;
        }

        /// <summary>Adds the weapon at level 1 or raises its level. Returns null if no slot is free or it is maxed.</summary>
        public WeaponInstance AddOrUpgrade(WeaponDefinition definition)
        {
            WeaponInstance owned = Find(definition);
            if (owned != null)
            {
                if (owned.Level >= definition.LevelCount)
                {
                    return null;
                }

                owned.Level++;
                return owned;
            }

            if (!HasFreeWeaponSlot)
            {
                return null;
            }

            int hitGroup = playerIndex * WeaponSlots + weapons.Count;
            if (hitGroup >= HordeSimulation.MaxHitGroups)
            {
                Debug.LogError($"Loadout: hit group {hitGroup} exceeds {HordeSimulation.MaxHitGroups}. Raise MaxHitGroups.");
                return null;
            }

            var instance = new WeaponInstance(definition, hitGroup, visuals.IndexOf(definition));
            weapons.Add(instance);
            return instance;
        }

        /// <summary>True when the weapon is at its last level, has an evolution and its evolution passive is owned.</summary>
        public bool CanEvolve(WeaponInstance weapon)
        {
            WeaponDefinition definition = weapon.Definition;
            return !definition.IsEvolution && definition.Evolution != null && definition.EvolutionPassive != null
                && weapon.Level >= definition.LevelCount && Find(definition.EvolutionPassive) != null;
        }

        /// <summary>
        /// Replaces the weapon at <paramref name="slot"/> with its evolution for good (GDD). The slot, its hit group
        /// and the running cooldown stay. Returns the new instance; the caller removes the old one's running
        /// effects first (orbits). Null if the weapon cannot evolve.
        /// </summary>
        public WeaponInstance Evolve(int slot)
        {
            if (slot < 0 || slot >= weapons.Count || !CanEvolve(weapons[slot]))
            {
                return null;
            }

            WeaponInstance old = weapons[slot];
            WeaponDefinition evolved = old.Definition.Evolution;
            var instance = new WeaponInstance(evolved, old.HitGroup, visuals.IndexOf(evolved), evolved.LevelCount)
            {
                Cooldown = old.Cooldown,
            };
            weapons[slot] = instance;
            return instance;
        }

        /// <summary>Adds the passive at level 1 or raises its level. Returns null if no slot is free or it is maxed.</summary>
        public PassiveInstance AddOrUpgrade(PassiveDefinition definition)
        {
            PassiveInstance owned = Find(definition);
            if (owned != null)
            {
                if (owned.Level >= PassiveDefinition.MaxLevel)
                {
                    return null;
                }

                owned.Level++;
                return owned;
            }

            if (!HasFreePassiveSlot)
            {
                return null;
            }

            var instance = new PassiveInstance(definition);
            passives.Add(instance);
            return instance;
        }
    }

    /// <summary>Ticks every weapon of a loadout with its behavior.</summary>
    public sealed class WeaponSystem
    {
        private readonly WeaponBehaviorRegistry registry;

        public WeaponSystem(WeaponBehaviorRegistry registry)
        {
            this.registry = registry;
        }

        public WeaponBehaviorRegistry Registry => registry;

        public void Tick(Loadout loadout, in WeaponOwner owner, WeaponWorld world)
        {
            IReadOnlyList<WeaponInstance> weapons = loadout.Weapons;
            for (int i = 0; i < weapons.Count; i++)
            {
                registry.Get(weapons[i].Definition.Behavior)?.Tick(weapons[i], owner, world);
            }
        }

        public void RemoveAll(Loadout loadout, WeaponWorld world)
        {
            IReadOnlyList<WeaponInstance> weapons = loadout.Weapons;
            for (int i = 0; i < weapons.Count; i++)
            {
                registry.Get(weapons[i].Definition.Behavior)?.Remove(weapons[i], world);
            }
        }
    }
}

using Toypocalypse.Core;
using Toypocalypse.Weapons;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace Toypocalypse.Player
{
    /// <summary>Runtime state of one ability slot of one player (host only).</summary>
    public sealed class AbilityState
    {
        public AbilityState(AbilityDefinition definition, byte visual)
        {
            Definition = definition;
            Visual = visual;
            Charges = definition != null ? math.max(1, definition.Charges) : 0;
            CastRemaining = -1f;
        }

        public AbilityDefinition Definition { get; }
        public byte Visual { get; }

        /// <summary>Charges ready to use.</summary>
        public int Charges { get; set; }

        /// <summary>Base seconds until the next charge; runs faster with ability haste (GDD cooldown formula).</summary>
        public float CooldownRemaining { get; set; }

        /// <summary>Seconds of the charge-up still to go; below 0 while not charging.</summary>
        public float CastRemaining { get; set; }

        /// <summary>Direction fixed when the cast started.</summary>
        public float2 CastDirection { get; set; }

        /// <summary>The player pressed the key since the last tick.</summary>
        public bool Requested { get; set; }

        /// <summary>Aim sent with the key press; zero = use the replicated aim.</summary>
        public float2 RequestedAim { get; set; }

        public bool IsCasting => CastRemaining >= 0f;

        /// <summary>0 = ready, 1 = just used; what the HUD darkens.</summary>
        public float CooldownFraction
        {
            get
            {
                if (Definition == null || Charges > 0 || Definition.Cooldown <= 0f)
                {
                    return 0f;
                }

                return math.saturate(CooldownRemaining / Definition.Cooldown);
            }
        }
    }

    /// <summary>The passive, ability 1 and ultimate of one player in a run, plus the kill streak of the passive.</summary>
    public sealed class PlayerAbilities
    {
        public const int SlotCount = 3;

        private readonly AbilityState[] slots = new AbilityState[SlotCount];

        public PlayerAbilities(CharacterDefinition character, WeaponVisuals visuals, uint seed)
        {
            slots[(int)AbilitySlot.Passive] = Create(character != null ? character.Passive : null, visuals);
            slots[(int)AbilitySlot.Ability1] = Create(character != null ? character.Ability1 : null, visuals);
            slots[(int)AbilitySlot.Ultimate] = Create(character != null ? character.Ultimate : null, visuals);
            Random = new Random(seed | 1u);
        }

        public AbilityState this[AbilitySlot slot] => slots[(int)slot];

        /// <summary>Kills counted towards the next passive trigger.</summary>
        public int StreakKills { get; set; }

        /// <summary>Passive triggers so far in this run.</summary>
        public int StreakTriggers { get; set; }

        /// <summary>Seconds the passive buff still runs; 0 or less while off.</summary>
        public float BuffRemaining { get; set; }

        /// <summary>Fade step of the buff whose modifiers are in the stat block; -1 = none applied.</summary>
        public int AppliedBuffStep { get; set; } = -1;

        public Random Random;

        /// <summary>0..1 share of the passive buff left (HUD glow).</summary>
        public float BuffFraction
        {
            get
            {
                AbilityDefinition passive = this[AbilitySlot.Passive].Definition;
                return passive != null && passive.Duration > 0f ? math.saturate(BuffRemaining / passive.Duration) : 0f;
            }
        }

        private static AbilityState Create(AbilityDefinition definition, WeaponVisuals visuals)
        {
            byte visual = definition != null ? visuals.IndexOf(definition) : CombatSource.None;
            return new AbilityState(definition, visual);
        }
    }

    /// <summary>The player an ability acts for, as of this tick.</summary>
    public struct AbilityOwner
    {
        public int PlayerIndex;
        public float2 Position;
        public float2 AimDirection;

        /// <summary>Player level in the run (team level): unlocks and damage per level.</summary>
        public int Level;
        public StatValues Stats;
    }

    /// <summary>Unlock levels and the fade resolution of buffs, from the balance config.</summary>
    public struct AbilitySettings
    {
        public int Ability1UnlockLevel;
        public int UltimateUnlockLevel;

        /// <summary>A fading buff updates the stats in this many steps (fewer replicated stat changes).</summary>
        public int BuffFadeSteps;
    }

    /// <summary>
    /// Host-side abilities of all players: key presses queue a request, the tick checks unlock level, charges and
    /// cooldown, runs the charge-up and fires; the passive counts its owner's kills and fades its buff out.
    /// Behaviors come from data (AbilityBehaviorKind); projectiles and explosions go through the weapon systems,
    /// so co-op, budgets and presentation work as for weapons. Clients only send the key press (RPC).
    /// </summary>
    public sealed class AbilitySystem
    {
        private readonly AbilitySettings settings;

        public AbilitySystem(AbilitySettings settings)
        {
            this.settings = settings;
            this.settings.BuffFadeSteps = math.max(1, settings.BuffFadeSteps);
        }

        public bool IsUnlocked(AbilitySlot slot, int level)
        {
            switch (slot)
            {
                case AbilitySlot.Ability1: return level >= settings.Ability1UnlockLevel;
                case AbilitySlot.Ultimate: return level >= settings.UltimateUnlockLevel;
                default: return true;
            }
        }

        /// <summary>Remembers a key press and its aim; the next tick decides whether it fires.</summary>
        public void Request(PlayerAbilities abilities, AbilitySlot slot, float2 aim)
        {
            if (slot == AbilitySlot.Passive)
            {
                return;
            }

            AbilityState state = abilities[slot];
            if (state.Definition != null)
            {
                state.Requested = true;
                state.RequestedAim = math.all(math.isfinite(aim)) ? aim : float2.zero;
            }
        }

        public void Tick(PlayerAbilities abilities, in AbilityOwner owner, StatBlock stats, WeaponWorld world)
        {
            float dt = world.DeltaTime;
            TickCast(abilities, AbilitySlot.Ability1, owner, world, dt);
            TickCast(abilities, AbilitySlot.Ultimate, owner, world, dt);
            TickBuff(abilities, stats, dt);
        }

        /// <summary>Counts a kill of this player for the passive; elite kills trigger it at once if the data says so.</summary>
        public void OnKill(PlayerAbilities abilities, bool elite, int playerIndex, float2 position, WeaponWorld world)
        {
            AbilityState passive = abilities[AbilitySlot.Passive];
            AbilityDefinition definition = passive.Definition;
            if (definition == null || definition.Behavior != AbilityBehaviorKind.KillStreakBuff)
            {
                return;
            }

            bool trigger = elite && definition.TriggerOnElite;
            if (definition.TriggerKills > 0)
            {
                abilities.StreakKills++;
                if (abilities.StreakKills >= definition.TriggerKills)
                {
                    trigger = true;
                }
            }

            if (!trigger)
            {
                return;
            }

            abilities.StreakKills = 0;
            abilities.StreakTriggers++;
            abilities.BuffRemaining = definition.Duration;
            abilities.AppliedBuffStep = -1;
            world.Events?.Casts.Add(new ShotEvent
            {
                Position = position,
                Direction = float2.zero,
                Source = passive.Visual,
                Owner = (byte)playerIndex,
            });
        }

        /// <summary>Stops a running charge-up and drops queued presses (death).</summary>
        public void Interrupt(PlayerAbilities abilities)
        {
            for (int s = (int)AbilitySlot.Ability1; s <= (int)AbilitySlot.Ultimate; s++)
            {
                AbilityState state = abilities[(AbilitySlot)s];
                state.CastRemaining = -1f;
                state.Requested = false;
            }
        }

        /// <summary>Makes every ability ready at once (cheat).</summary>
        public void ResetCooldowns(PlayerAbilities abilities)
        {
            for (int s = (int)AbilitySlot.Ability1; s <= (int)AbilitySlot.Ultimate; s++)
            {
                AbilityState state = abilities[(AbilitySlot)s];
                if (state.Definition != null)
                {
                    state.Charges = math.max(1, state.Definition.Charges);
                    state.CooldownRemaining = 0f;
                }
            }
        }

        private void TickCast(PlayerAbilities abilities, AbilitySlot slot, in AbilityOwner owner, WeaponWorld world, float dt)
        {
            AbilityState state = abilities[slot];
            AbilityDefinition definition = state.Definition;
            if (definition == null)
            {
                return;
            }

            // Charges refill one cooldown after another; haste speeds up the running cooldown at once.
            int maxCharges = math.max(1, definition.Charges);
            if (state.Charges < maxCharges)
            {
                float rate = (100f + math.max(owner.Stats.Haste, CombatMath.MinHaste)) / 100f;
                state.CooldownRemaining -= dt * rate;
                if (state.CooldownRemaining <= 0f)
                {
                    state.Charges++;
                    state.CooldownRemaining = state.Charges < maxCharges ? state.CooldownRemaining + definition.Cooldown : 0f;
                }
            }

            if (state.IsCasting)
            {
                state.CastRemaining -= dt;
                if (state.CastRemaining < 0f)
                {
                    state.CastRemaining = -1f;
                    Fire(abilities, state, owner, world);
                }
            }

            bool requested = state.Requested;
            state.Requested = false;
            if (!requested || state.IsCasting || state.Charges <= 0 || !IsUnlocked(slot, owner.Level)
                || definition.Behavior == AbilityBehaviorKind.None)
            {
                return;
            }

            if (state.Charges == maxCharges)
            {
                state.CooldownRemaining = definition.Cooldown;
            }

            state.Charges--;
            float2 aim = math.lengthsq(state.RequestedAim) > 0.0001f ? state.RequestedAim : owner.AimDirection;
            state.CastDirection = math.normalizesafe(aim, new float2(0f, 1f));
            if (definition.CastTime > 0f)
            {
                state.CastRemaining = definition.CastTime;
                world.Events?.Casts.Add(new ShotEvent
                {
                    Position = owner.Position,
                    Direction = state.CastDirection,
                    Source = state.Visual,
                    Owner = (byte)owner.PlayerIndex,
                });
                return;
            }

            Fire(abilities, state, owner, world);
        }

        private static void Fire(PlayerAbilities abilities, AbilityState state, in AbilityOwner owner, WeaponWorld world)
        {
            AbilityDefinition definition = state.Definition;
            if (definition.Behavior != AbilityBehaviorKind.Projectiles)
            {
                return;
            }

            StatValues stats = owner.Stats;
            float2 aim = state.CastDirection;
            float baseAngle = math.atan2(aim.y, aim.x);
            float cone = math.radians(definition.Spread);
            int extra = definition.AddsProjectileCount ? (int)math.max(0f, stats.ProjectileCount) : 0;
            int count = math.clamp(definition.Count + extra, 1, AbilityDefinition.MaxProjectiles);
            float speed = Units.SwarmToMeters(definition.Speed);
            float range = Units.SwarmToMeters(definition.Range);
            float hitRadius = Units.SwarmToMeters(definition.ProjectileRadius);
            float blastRadius = Units.SwarmToMeters(definition.Radius) * stats.AreaSize;
            float damage = CombatMath.OutgoingDamage(definition.DamageAtLevel(owner.Level), stats.Damage);
            float maxDamage = CombatMath.OutgoingDamage(definition.MaxDamageAtLevel(owner.Level), stats.Damage);
            float maxTurn = math.radians(definition.TurnRate);
            ref Random random = ref abilities.Random;

            world.Events?.Shots.Add(new ShotEvent
            {
                Position = owner.Position,
                Direction = aim,
                Source = state.Visual,
                Owner = (byte)owner.PlayerIndex,
            });

            for (int k = 0; k < count; k++)
            {
                float angle;
                if (definition.RandomDirections)
                {
                    angle = baseAngle + random.NextFloat(-0.5f, 0.5f) * cone;
                }
                else
                {
                    angle = count > 1 ? baseAngle - cone * 0.5f + cone * k / (count - 1) : baseAngle;
                }

                math.sincos(angle, out float sin, out float cos);
                float2 direction = new float2(cos, sin);
                float flight = range * (1f - definition.RangeVariance * random.NextFloat());
                float turn = 0f;
                if (maxTurn > 0f)
                {
                    turn = maxTurn * random.NextFloat(0.35f, 1f) * (random.NextBool() ? 1f : -1f);
                }

                world.Projectiles.Spawn(new ProjectileSpawn
                {
                    Position = owner.Position + direction * hitRadius,
                    Velocity = direction * speed,
                    Range = flight,
                    Damage = damage,
                    Radius = hitRadius,
                    CritChance = stats.CritChance,
                    CritDamage = stats.CritDamage,
                    Knockback = Units.SwarmToMeters(definition.Knockback),
                    Pierce = 0,
                    Owner = (byte)owner.PlayerIndex,
                    Visual = state.Visual,
                    BlastRadius = blastRadius,
                    ExecuteBonus = definition.ExecuteBonus,
                    MaxDamage = maxDamage,
                    IgnoresArmor = definition.IgnoresArmor,
                    TurnRate = turn,
                });
            }
        }

        /// <summary>
        /// Fades the passive buff out in BuffFadeSteps steps: the stat modifiers are replaced only when the step
        /// changes, so the stats (and the replicated move speed) change a few times per buff, not every tick.
        /// </summary>
        private void TickBuff(PlayerAbilities abilities, StatBlock stats, float dt)
        {
            AbilityDefinition definition = abilities[AbilitySlot.Passive].Definition;
            if (definition == null || definition.Behavior != AbilityBehaviorKind.KillStreakBuff)
            {
                return;
            }

            if (abilities.BuffRemaining > 0f)
            {
                abilities.BuffRemaining = math.max(0f, abilities.BuffRemaining - dt);
            }

            int steps = settings.BuffFadeSteps;
            int step = (int)math.ceil(abilities.BuffFraction * steps);
            if (step == abilities.AppliedBuffStep)
            {
                return;
            }

            abilities.AppliedBuffStep = step;
            uint key = definition.Id.Value;
            stats.RemoveAll(key);
            if (step <= 0)
            {
                return;
            }

            float fade = (float)step / steps;
            for (int m = 0; m < definition.BuffModifiers.Count; m++)
            {
                StatModifier modifier = definition.BuffModifiers[m];
                modifier.Value *= fade;
                stats.Add(key, modifier);
            }

            for (int m = 0; m < definition.StackModifiers.Count; m++)
            {
                StatModifier modifier = definition.StackModifiers[m];
                modifier.Value *= fade * abilities.StreakTriggers;
                stats.Add(key, modifier);
            }
        }
    }
}

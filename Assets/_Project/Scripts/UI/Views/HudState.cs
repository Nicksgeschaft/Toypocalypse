using System.Collections.Generic;
using UnityEngine;

namespace Toypocalypse.UI
{
    /// <summary>One weapon or passive in the HUD.</summary>
    public struct HudSlot
    {
        public string Name;
        public string Description;
        public Sprite Icon;
        public int Level;
        public int MaxLevel;
        public bool IsSignature;

        /// <summary>Extra tooltip line, e.g. what the weapon evolves with. Empty for none.</summary>
        public string Detail;

        /// <summary>True when the condition in Detail is met (shown highlighted).</summary>
        public bool DetailMet;
    }

    /// <summary>The character's passive, ability 1 or ultimate in the HUD.</summary>
    public struct HudAbility
    {
        /// <summary>False when the character has no ability in this slot yet.</summary>
        public bool Exists;
        public string Name;
        public string Description;
        public Sprite Icon;

        /// <summary>Player level that unlocks it; 0 or 1 means always available.</summary>
        public int UnlockLevel;

        // Live values, refreshed every frame from the replicated ability status.

        /// <summary>Cooldown left, 0 = ready, 1 = just used.</summary>
        public float Cooldown;

        /// <summary>True while it charges up before firing.</summary>
        public bool Charging;

        /// <summary>Running effect left (passive buff), 0 = off.</summary>
        public float Active;

        /// <summary>Number shown in the corner (kills towards the passive), below 0 = none.</summary>
        public int Counter;
    }

    /// <summary>One line of the stats overlay, already formatted.</summary>
    public struct HudStatRow
    {
        public string Label;
        public string Value;
    }

    /// <summary>One line of the evolution legend: weapon + passive = evolution.</summary>
    public struct HudEvolutionRow
    {
        public string Weapon;
        public Sprite WeaponIcon;
        public string Passive;
        public Sprite PassiveIcon;

        /// <summary>Name of the evolved weapon; empty while it has no data yet.</summary>
        public string Evolution;
        public bool OwnsWeapon;
        public bool OwnsPassive;

        /// <summary>Weapon at max level and passive owned: the evolution can be offered.</summary>
        public bool Ready;
    }

    /// <summary>Name, level and health above one player.</summary>
    public struct HudNameplate
    {
        public bool Visible;
        public Vector3 WorldPosition;
        public string Name;
        public int Level;
        public float HealthFraction;
    }

    /// <summary>Fixed texts of the HUD, from data.</summary>
    public struct HudTexts
    {
        public string StatsTitle;
        public string EvolutionsTitle;
        public string OverlayHint;

        /// <summary>Format with {0}: level, e.g. "Level {0}".</summary>
        public string LevelFormat;

        /// <summary>Format with {0}: player level.</summary>
        public string UnlocksAtLevelFormat;
        public string NotAvailableText;
    }

    /// <summary>
    /// What the HUD, the stats overlay and the nameplates show. The run fills it every frame; slot and
    /// evolution lists change only with SlotsVersion, stat rows only with StatsVersion. In co-op, clients
    /// fill the same state from replicated data, so the views stay the same.
    /// </summary>
    public sealed class HudState
    {
        public const int AbilityCount = 3;

        public float RunTime;
        public float RunDuration;
        public int Level;
        public float XpFraction;
        public float Health;
        public float MaxHealth;
        public int Kills;
        public int Gold;
        public bool AutoAim;
        public bool AutoWalk;

        /// <summary>Seconds left to pick a level-up card; below 0 while no level-up is open.</summary>
        public float LevelUpRemaining = -1f;

        /// <summary>True while the scoreboard button is held.</summary>
        public bool OverlayOpen;

        public string CharacterName;
        public Sprite Portrait;
        public int WeaponSlots;
        public int PassiveSlots;
        public readonly List<HudSlot> Weapons = new List<HudSlot>(8);
        public readonly List<HudSlot> Passives = new List<HudSlot>(8);
        public readonly HudAbility[] Abilities = new HudAbility[AbilityCount];
        public readonly List<HudEvolutionRow> Evolutions = new List<HudEvolutionRow>(16);
        public int SlotsVersion;

        public readonly List<HudStatRow> Stats = new List<HudStatRow>(16);
        public int StatsVersion;

        public readonly List<HudNameplate> Nameplates = new List<HudNameplate>(4);
    }
}

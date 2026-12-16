using Toypocalypse.Core;
using Toypocalypse.UI;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>Look of shared run elements that do not belong to one content definition.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Config/Run Presentation", fileName = "RunPresentation")]
    public sealed class RunPresentationConfig : ScriptableObject
    {
        [Header("Experience orbs")]
        [SerializeField] private Mesh orbMesh;
        [SerializeField, Tooltip("Must use an instancing shader (Toypocalypse/InstancedToy).")] private Material orbMaterial;
        [SerializeField, Tooltip("Small, medium, large orbs.")]
        private Color[] orbColors = { new Color(0.35f, 0.85f, 1f), new Color(0.45f, 1f, 0.45f), new Color(1f, 0.5f, 1f) };
        [SerializeField, Min(0.01f)] private float orbScale = 0.22f;
        [SerializeField, Min(0f)] private float orbHeight = 0.3f;

        [Header("Enemies")]
        [SerializeField, Tooltip("Tint of higher enemy tiers.")] private Color tierTint = new Color(1f, 0.35f, 0.35f);

        [Header("Fallback level-up cards (when nothing can be upgraded)")]
        [SerializeField] private string healCardTitle = "Patch Up";
        [SerializeField, TextArea] private string healCardDescription = "Heal 25% of your max health.";
        [SerializeField] private string goldCardTitle = "Pocket Money";
        [SerializeField, TextArea] private string goldCardDescription = "Gain 25 gold.";
        [SerializeField] private string newCardLabel = "New!";
        [SerializeField] private string levelCardLabel = "Level {0}";

        [Header("Damage numbers")]
        [SerializeField, Min(0)] private int damageNumberPool = 48;
        [SerializeField, Min(0), Tooltip("At most this many new numbers per tick; crits always show.")] private int damageNumbersPerTick = 6;
        [SerializeField] private Color damageColor = new Color(1f, 1f, 1f);
        [SerializeField] private Color critColor = new Color(1f, 0.8f, 0.2f);
        [SerializeField, Min(1f)] private float damageFontSize = 18f;
        [SerializeField, Min(1f)] private float critFontSize = 26f;
        [SerializeField, Min(0.1f)] private float damageNumberLifetime = 0.7f;
        [SerializeField] private float damageNumberRise = 1.5f;
        [SerializeField, Tooltip("Height above the enemy in meters.")] private float damageNumberHeight = 1.2f;

        public Mesh OrbMesh => orbMesh;
        public Material OrbMaterial => orbMaterial;
        public Color[] OrbColors => orbColors;
        public float OrbScale => orbScale;
        public float OrbHeight => orbHeight;
        public Color TierTint => tierTint;
        public string HealCardTitle => healCardTitle;
        public string HealCardDescription => healCardDescription;
        public string GoldCardTitle => goldCardTitle;
        public string GoldCardDescription => goldCardDescription;
        public string NewCardLabel => newCardLabel;
        public string LevelCardLabel => levelCardLabel;
        public int DamageNumberPool => damageNumberPool;
        public int DamageNumbersPerTick => damageNumbersPerTick;
        public Color DamageColor => damageColor;
        public Color CritColor => critColor;
        public float DamageFontSize => damageFontSize;
        public float CritFontSize => critFontSize;
        public float DamageNumberLifetime => damageNumberLifetime;
        public float DamageNumberRise => damageNumberRise;
        public float DamageNumberHeight => damageNumberHeight;

        [Header("HUD texts")]
        [SerializeField, Tooltip("Rows of the stats overlay (Tab), in this order.")]
        private StatLabel[] statLabels = DefaultStatLabels();
        [SerializeField] private string statsTitle = "Stats";
        [SerializeField] private string evolutionsTitle = "Evolutions";
        [SerializeField] private string overlayHint = "Hold [Tab]";
        [SerializeField, Tooltip("{0}: max weapon level, {1}: passive name.")]
        private string evolvesWithFormat = "Evolves at level {0} with {1}";
        [SerializeField, Tooltip("{0}: name of the evolved weapon.")]
        private string evolvesIntoFormat = "Becomes {0}";
        [SerializeField, Tooltip("{0}: weapon, {1}: the passive it needs to evolve.")]
        private string evolutionBlockedFormat = "Takes your last passive slot: {0} can no longer evolve (needs {1}).";
        [SerializeField, Tooltip("{0}: player level.")]
        private string unlocksAtLevelFormat = "Unlocks at level {0}";
        [SerializeField, Tooltip("Shown for an empty ability slot.")]
        private string notAvailableText = "Not available yet";

        [Header("Nameplates")]
        [SerializeField, Min(0f), Tooltip("Meters above the player's feet.")]
        private float nameplateHeight = 2.6f;

        public StatLabel[] StatLabels => statLabels;
        public string StatsTitle => statsTitle;
        public string EvolutionsTitle => evolutionsTitle;
        public string OverlayHint => overlayHint;
        public string EvolvesWithFormat => evolvesWithFormat;
        public string EvolvesIntoFormat => evolvesIntoFormat;
        public string EvolutionBlockedFormat => evolutionBlockedFormat;
        public string UnlocksAtLevelFormat => unlocksAtLevelFormat;
        public string NotAvailableText => notAvailableText;
        public float NameplateHeight => nameplateHeight;

        private static StatLabel[] DefaultStatLabels()
        {
            return new[]
            {
                new StatLabel { Stat = StatId.Damage, Label = "Damage", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.Haste, Label = "Ability Haste", Format = StatDisplayFormat.Number },
                new StatLabel { Stat = StatId.CritChance, Label = "Crit Chance", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.CritDamage, Label = "Crit Damage", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.ProjectileCount, Label = "Projectiles", Format = StatDisplayFormat.SignedNumber },
                new StatLabel { Stat = StatId.AreaSize, Label = "Area Size", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.Duration, Label = "Duration", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.MaxHealth, Label = "Max Health", Format = StatDisplayFormat.Number },
                new StatLabel { Stat = StatId.Armor, Label = "Armor", Format = StatDisplayFormat.Number },
                new StatLabel { Stat = StatId.HealthRegen, Label = "Health Regen", Format = StatDisplayFormat.Number },
                new StatLabel { Stat = StatId.MoveSpeed, Label = "Move Speed", Format = StatDisplayFormat.SwarmUnits },
                new StatLabel { Stat = StatId.PickupRadius, Label = "Pickup Radius", Format = StatDisplayFormat.SwarmUnits },
                new StatLabel { Stat = StatId.XpGain, Label = "EXP Gain", Format = StatDisplayFormat.Percent },
                new StatLabel { Stat = StatId.GoldGain, Label = "Gold Gain", Format = StatDisplayFormat.Percent },
            };
        }

#if UNITY_EDITOR
        public void EditorSetOrb(Mesh mesh, Material material)
        {
            orbMesh = mesh;
            orbMaterial = material;
        }
#endif
    }
}

using System;
using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Global balancing and simulation values. Defaults are the start values from the GDD;
    /// tune them in the asset, never in code.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Config/Balance Config", fileName = "BalanceConfig")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Header("Simulation rates (Hz)")]
        [SerializeField, Min(1)] private int simulationTickRate = 30;
        [SerializeField, Min(1)] private int flowFieldRate = 10;
        [SerializeField, Min(1)] private int snapshotRate = 15;

        [Header("Simulation capacities")]
        [SerializeField, Min(64), Tooltip("Enemy slots of the horde simulation.")]
        private int enemyCapacity = 2048;
        [SerializeField, Min(64)] private int projectileCapacity = 4096;
        [SerializeField, Min(64)] private int xpOrbCapacity = 2048;
        [SerializeField, Min(1), Tooltip("Spawns per simulation tick at most, so refills spread over a few ticks.")]
        private int maxSpawnsPerTick = 30;
        [SerializeField, Range(1, 4)] private int maxPlayers = 4;

        [Header("Horde movement")]
        [SerializeField, Range(0f, 1f), Tooltip("Share of the overlap with neighbors that is resolved per tick. Higher = stiffer crowd.")]
        private float separationStiffness = 0.5f;
        [SerializeField, Min(1), Tooltip("Neighbors checked per enemy for separation.")]
        private int maxSeparationNeighbors = 24;
        [SerializeField, Min(0.1f), Tooltip("How fast enemies turn towards their desired velocity.")]
        private float steeringSharpness = 8f;
        [SerializeField, Min(0.1f), Tooltip("How fast knockback fades.")]
        private float knockbackDamping = 6f;
        [SerializeField, Min(0f), Tooltip("Meters. Closer than this, enemies chase the player directly instead of following the flowfield.")]
        private float directChaseDistance = 2.5f;
        [SerializeField, Min(0f), Tooltip("Meters added to the contact distance for melee hits.")]
        private float contactPadding = 0.1f;
        [SerializeField, Min(0.25f), Tooltip("Cell size of the enemy spatial hash in meters.")]
        private float spatialHashCellSize = 1f;
        [SerializeField, Min(0.1f), Tooltip("How fast the white hit flash of an enemy fades, in full flashes per second.")]
        private float hitFlashFade = 8f;
        [SerializeField, Min(16), Tooltip("Hits per tick reported back for damage numbers and effects. More hits still count, they are just not shown.")]
        private int maxHitReportsPerTick = 256;

        [Header("Camera")]
        [SerializeField, Range(10f, 89f), Tooltip("Degrees from the ground (GDD: about 55).")]
        private float cameraPitch = 55f;
        [SerializeField, Min(1f), Tooltip("Meters of ground visible across the screen width (GDD: about 22).")]
        private float cameraViewWidth = 22f;
        [SerializeField, Range(10f, 90f)] private float cameraFieldOfView = 35f;
        [SerializeField, Min(0.1f)] private float cameraFollowSharpness = 12f;

        [Header("Run")]
        [SerializeField, Min(1f), Tooltip("Seconds until the boss appears (15:00).")]
        private float runDuration = 900f;
        [SerializeField, Min(1f), Tooltip("Seconds between waves.")]
        private float waveInterval = 45f;
        [SerializeField, Min(1f), Tooltip("Seconds after the boss appears until it enrages.")]
        private float bossEnrageDelay = 300f;

        [Header("Player base stats (runtime units)")]
        [SerializeField] private float baseMoveSpeed = 3.5f;
        [SerializeField] private float basePickupRadius = 1f;
        [SerializeField, Range(0f, 1f)] private float baseCritChance = 0.05f;
        [SerializeField] private float baseCritDamage = 2f;
        [SerializeField, Range(0f, 1f), Tooltip("Maximum damage reduction from armor.")]
        private float maxArmorReduction = 0.75f;

        [Header("Level-up")]
        [SerializeField, Min(1)] private int maxLevel = 99;
        [SerializeField, Min(1)] private int cardsPerLevelUp = 3;
        [SerializeField, Min(1f)] private float levelUpChoiceTime = 30f;
        [SerializeField, Min(0f), Tooltip("Seconds over which the run speeds back up to full speed after a level-up. 0 resumes at once.")]
        private float levelUpResumeTime = 1f;
        [SerializeField, Min(0)] private int goldPerLevelUp = 10;
        [SerializeField, Min(1)] private int weaponSlots = 5;
        [SerializeField, Min(1)] private int startPassiveSlots = 3;
        [SerializeField, Min(1)] private int maxPassiveSlots = 6;
        [SerializeField, Min(1)] private int ability1UnlockLevel = 3;
        [SerializeField, Min(1)] private int ultimateUnlockLevel = 6;
        [SerializeField, Min(1), Tooltip("Steps in which a fading ability buff (Fully Wound) lowers the stats; fewer steps = fewer replicated stat changes.")]
        private int abilityBuffFadeSteps = 20;

        [Header("Experience curve: a + b(L-1) + c(L-1)^2")]
        [SerializeField] private float xpCurveA = 10f;
        [SerializeField] private float xpCurveB = 6f;
        [SerializeField] private float xpCurveC = 0.15f;

        [Header("Scaling by player count (index 0 = 1 player)")]
        [SerializeField, Tooltip("Multiplies target enemy count and the XP needed per level.")]
        private float[] playerCountFactors = { 1f, 1.6f, 2.2f, 2.8f };
        [SerializeField, Min(1)] private int maxActiveEnemies = 1000;

        [Header("Enemy tiers and elites")]
        [SerializeField] private float tierHealthMultiplier = 1.6f;
        [SerializeField] private float tierDamageMultiplier = 1.25f;
        [SerializeField] private float tierSpeedBonus = 0.05f;
        [SerializeField] private float eliteHealthMultiplier = 20f;
        [SerializeField] private float eliteDamageMultiplier = 2f;

        [Header("Experience orbs")]
        [SerializeField, Tooltip("XP of a normal enemy per tier (index = tier).")]
        private int[] normalXpByTier = { 1, 2, 3 };
        [SerializeField] private int eliteXp = 25;
        [SerializeField] private int miniBossXp = 150;
        [SerializeField, Min(0.1f), Tooltip("m/s of orbs flying to the player once inside the pickup radius.")]
        private float orbMagnetSpeed = 14f;
        [SerializeField, Min(0.05f), Tooltip("Meters. Orbs this close are collected.")]
        private float orbCollectDistance = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Fallback card when nothing can be upgraded: heal this fraction of max health.")]
        private float levelUpHealFraction = 0.25f;
        [SerializeField, Min(0), Tooltip("Fallback card when nothing can be upgraded: gold.")]
        private int levelUpFallbackGold = 25;

        [Header("Death and revive")]
        [SerializeField] private float reviveTime = 10f;
        [SerializeField] private float reviveInvulnerability = 4f;
        [SerializeField, Range(0f, 1f)] private float reviveHealthFraction = 0.5f;
        [SerializeField] private float respawnBase = 15f;
        [SerializeField] private float respawnPerDeath = 9f;
        [SerializeField] private float respawnMax = 60f;
        [SerializeField, Tooltip("Seconds the host may be gone before the run is lost.")]
        private float hostReconnectWindow = 60f;
        [SerializeField, Tooltip("Seconds a disconnected client keeps its character.")]
        private float clientReconnectWindow = 120f;

        public int SimulationTickRate => simulationTickRate;
        public int FlowFieldRate => flowFieldRate;
        public int SnapshotRate => snapshotRate;

        public int EnemyCapacity => enemyCapacity;
        public int ProjectileCapacity => projectileCapacity;
        public int XpOrbCapacity => xpOrbCapacity;
        public int MaxSpawnsPerTick => maxSpawnsPerTick;
        public int MaxPlayers => maxPlayers;

        public float SeparationStiffness => separationStiffness;
        public int MaxSeparationNeighbors => maxSeparationNeighbors;
        public float SteeringSharpness => steeringSharpness;
        public float KnockbackDamping => knockbackDamping;
        public float DirectChaseDistance => directChaseDistance;
        public float ContactPadding => contactPadding;
        public float SpatialHashCellSize => spatialHashCellSize;
        public float HitFlashFade => hitFlashFade;
        public int MaxHitReportsPerTick => maxHitReportsPerTick;

        public float CameraPitch => cameraPitch;
        public float CameraViewWidth => cameraViewWidth;
        public float CameraFieldOfView => cameraFieldOfView;
        public float CameraFollowSharpness => cameraFollowSharpness;

        public float RunDuration => runDuration;
        public float WaveInterval => waveInterval;
        public float BossEnrageDelay => bossEnrageDelay;

        public float MaxArmorReduction => maxArmorReduction;

        public int MaxLevel => maxLevel;
        public int CardsPerLevelUp => cardsPerLevelUp;
        public float LevelUpChoiceTime => levelUpChoiceTime;
        public float LevelUpResumeTime => levelUpResumeTime;
        public int GoldPerLevelUp => goldPerLevelUp;
        public int WeaponSlots => weaponSlots;
        public int StartPassiveSlots => startPassiveSlots;
        public int MaxPassiveSlots => maxPassiveSlots;
        public int Ability1UnlockLevel => ability1UnlockLevel;
        public int UltimateUnlockLevel => ultimateUnlockLevel;
        public int AbilityBuffFadeSteps => abilityBuffFadeSteps;

        public int MaxActiveEnemies => maxActiveEnemies;

        public float TierHealthMultiplier => tierHealthMultiplier;
        public float TierDamageMultiplier => tierDamageMultiplier;
        public float TierSpeedBonus => tierSpeedBonus;
        public float EliteHealthMultiplier => eliteHealthMultiplier;
        public float EliteDamageMultiplier => eliteDamageMultiplier;

        public int EliteXp => eliteXp;
        public int MiniBossXp => miniBossXp;
        public float OrbMagnetSpeed => orbMagnetSpeed;
        public float OrbCollectDistance => orbCollectDistance;
        public float LevelUpHealFraction => levelUpHealFraction;
        public int LevelUpFallbackGold => levelUpFallbackGold;

        public float ReviveTime => reviveTime;
        public float ReviveInvulnerability => reviveInvulnerability;
        public float ReviveHealthFraction => reviveHealthFraction;
        public float HostReconnectWindow => hostReconnectWindow;
        public float ClientReconnectWindow => clientReconnectWindow;

        /// <summary>
        /// Base stats every character shares; character definitions add max health and armor.
        /// Multipliers start at 1, flat extras at 0 (GDD stat table).
        /// </summary>
        public StatValues CreateBaseStats(float maxHealth, float armor)
        {
            return new StatValues
            {
                MoveSpeed = baseMoveSpeed,
                PickupRadius = basePickupRadius,
                CritChance = baseCritChance,
                CritDamage = baseCritDamage,
                MaxHealth = maxHealth,
                Armor = armor,
                HealthRegen = 0f,
                Damage = 1f,
                Haste = 0f,
                ProjectileCount = 0f,
                AreaSize = 1f,
                Duration = 1f,
                XpGain = 1f,
                GoldGain = 1f,
            };
        }

        /// <summary>Scaling factor for 1–4 players (enemy count and XP per level).</summary>
        public float PlayerCountFactor(int playerCount)
        {
            if (playerCountFactors == null || playerCountFactors.Length == 0)
            {
                return 1f;
            }

            int index = Mathf.Clamp(playerCount, 1, playerCountFactors.Length) - 1;
            return playerCountFactors[index];
        }

        /// <summary>XP needed to go from <paramref name="level"/> to the next level, scaled by player count.</summary>
        public float XpToNextLevel(int level, int playerCount)
        {
            float l = Math.Max(0, level - 1);
            float xp = xpCurveA + xpCurveB * l + xpCurveC * l * l;
            return xp * PlayerCountFactor(playerCount);
        }

        public int NormalXpForTier(int tier)
        {
            if (normalXpByTier == null || normalXpByTier.Length == 0)
            {
                return 1;
            }

            return normalXpByTier[Mathf.Clamp(tier, 0, normalXpByTier.Length - 1)];
        }

        public float RespawnTime(int deathCount)
        {
            return Mathf.Min(respawnBase + respawnPerDeath * Math.Max(0, deathCount - 1), respawnMax);
        }
    }
}

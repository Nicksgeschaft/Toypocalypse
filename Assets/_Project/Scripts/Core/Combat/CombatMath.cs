using Unity.Mathematics;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Combat formulas from the GDD (League formulas, as Swarm runs on the League engine).
    /// Pure static functions without state, callable from Burst jobs.
    /// </summary>
    public static class CombatMath
    {
        /// <summary>Lowest haste value the formula accepts; keeps the cooldown finite for negative haste.</summary>
        public const float MinHaste = -90f;

        /// <summary>
        /// Damage multiplier after armor: 100 / (100 + armor), reduction capped at <paramref name="maxReduction"/>
        /// (0.75 in the GDD). Negative armor increases damage as in League: 2 - 100 / (100 - armor).
        /// </summary>
        public static float ArmorMultiplier(float armor, float maxReduction)
        {
            if (armor < 0f)
            {
                return 2f - 100f / (100f - armor);
            }

            float multiplier = 100f / (100f + armor);
            return math.max(multiplier, 1f - maxReduction);
        }

        public static float DamageAfterArmor(float damage, float armor, float maxReduction)
        {
            return damage * ArmorMultiplier(armor, maxReduction);
        }

        /// <summary>
        /// Cooldown = base * 100 / (100 + haste). 100 haste halves the cooldown.
        /// Negative haste (e.g. from augments) lengthens it; haste below <see cref="MinHaste"/> is clamped.
        /// </summary>
        public static float Cooldown(float baseCooldown, float haste)
        {
            return baseCooldown * 100f / (100f + math.max(haste, MinHaste));
        }

        /// <summary>
        /// Rolls a critical hit. Crit chance above 100 % always crits.
        /// Returns the damage after the roll and whether it was a crit.
        /// </summary>
        public static float RollCrit(ref Random random, float damage, float critChance, float critDamage, out bool isCrit)
        {
            isCrit = critChance > 0f && random.NextFloat() < critChance;
            return isCrit ? damage * critDamage : damage;
        }

        /// <summary>Outgoing damage of a hit before armor: base damage times the attacker's damage multiplier.</summary>
        public static float OutgoingDamage(float baseDamage, float damageMultiplier)
        {
            return baseDamage * damageMultiplier;
        }
    }
}

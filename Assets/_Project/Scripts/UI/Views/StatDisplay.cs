using System;
using System.Globalization;
using Toypocalypse.Core;

namespace Toypocalypse.UI
{
    /// <summary>How a stat value is written in the stats overlay.</summary>
    public enum StatDisplayFormat : byte
    {
        /// <summary>Plain number, e.g. armor 24.</summary>
        Number = 0,

        /// <summary>Number with sign, e.g. extra projectiles +2.</summary>
        SignedNumber = 1,

        /// <summary>Fraction or multiplier as percent, e.g. 0.05 → 5 %, 1.2 → 120 %.</summary>
        Percent = 2,

        /// <summary>Meters converted to Swarm units, e.g. move speed 3.5 m/s → 350.</summary>
        SwarmUnits = 3,
    }

    /// <summary>One row of the stats overlay: which stat, its English label, how to write it.</summary>
    [Serializable]
    public struct StatLabel
    {
        public StatId Stat;
        public string Label;
        public StatDisplayFormat Format;
    }

    public static class StatFormatter
    {
        /// <summary>Allocates a string; call it when the stats change, not every frame.</summary>
        public static string Format(float value, StatDisplayFormat format)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            switch (format)
            {
                case StatDisplayFormat.SignedNumber:
                    return value.ToString("+0.#;-0.#;0", culture);
                case StatDisplayFormat.Percent:
                    return (value * 100f).ToString("0.#", culture) + " %";
                case StatDisplayFormat.SwarmUnits:
                    return Units.MetersToSwarm(value).ToString("0", culture);
                default:
                    return value.ToString("0.#", culture);
            }
        }
    }
}

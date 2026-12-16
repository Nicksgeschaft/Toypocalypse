using System;
using Unity.Mathematics;
using Unity.Netcode;

namespace Toypocalypse.Player
{
    /// <summary>
    /// What every machine needs to show a player's abilities in the HUD, written by the host and replicated as one
    /// small value. Fractions are quantized to <see cref="Steps"/> steps, so it changes a few times per second at
    /// most while a cooldown runs instead of every tick.
    /// </summary>
    public struct AbilityStatus : INetworkSerializeByMemcpy, IEquatable<AbilityStatus>
    {
        public const int Steps = 63;

        /// <summary>Cooldown left of ability 1 and the ultimate: 0 = ready, Steps = just used.</summary>
        public byte Ability1Cooldown;
        public byte UltimateCooldown;

        /// <summary>Charges ready.</summary>
        public byte Ability1Charges;
        public byte UltimateCharges;

        /// <summary>Slot that is charging up (1 = ability 1, 2 = ultimate), 0 = none.</summary>
        public byte Charging;

        /// <summary>Passive buff left: 0 = off, Steps = just triggered.</summary>
        public byte BuffRemaining;

        /// <summary>Passive triggers so far in the run.</summary>
        public byte BuffStacks;

        /// <summary>Kills counted towards the next passive trigger.</summary>
        public ushort StreakKills;

        public static byte Quantize(float fraction)
        {
            return (byte)math.clamp((int)math.ceil(math.saturate(fraction) * Steps), 0, Steps);
        }

        public static float Fraction(byte value)
        {
            return value / (float)Steps;
        }

        public bool Equals(AbilityStatus other)
        {
            return Ability1Cooldown == other.Ability1Cooldown
                && UltimateCooldown == other.UltimateCooldown
                && Ability1Charges == other.Ability1Charges
                && UltimateCharges == other.UltimateCharges
                && Charging == other.Charging
                && BuffRemaining == other.BuffRemaining
                && BuffStacks == other.BuffStacks
                && StreakKills == other.StreakKills;
        }

        public override bool Equals(object obj)
        {
            return obj is AbilityStatus other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Ability1Cooldown | (UltimateCooldown << 6) | (Charging << 12) | (BuffRemaining << 14) | (StreakKills << 20);
        }
    }
}

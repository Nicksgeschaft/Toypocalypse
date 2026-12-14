using Unity.Mathematics;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Deterministic seeds. A run has one seed; every system derives its own stream from it,
    /// so spawn waves and other shared randomness can be reproduced on all machines
    /// without sending the results over the network.
    /// </summary>
    public static class SeedUtility
    {
        /// <summary>Well-known stream numbers. Add new systems at the end, never reorder.</summary>
        public static class Streams
        {
            public const uint Spawns = 1;
            public const uint LevelUpOffers = 2;
            public const uint Loot = 3;
            public const uint Combat = 4;
            public const uint Events = 5;
        }

        /// <summary>Derives an independent, non-zero seed for a stream (and optional index) from the run seed.</summary>
        public static uint Derive(uint runSeed, uint stream, uint index = 0)
        {
            uint hash = math.hash(new uint3(runSeed, stream, index));
            return hash == 0u ? 0x9E3779B9u : hash;
        }

        /// <summary>Creates a Unity.Mathematics random generator for a stream.</summary>
        public static Random CreateRandom(uint runSeed, uint stream, uint index = 0)
        {
            return new Random(Derive(runSeed, stream, index));
        }
    }
}

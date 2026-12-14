namespace Toypocalypse.Core
{
    /// <summary>
    /// Unit conversion. Content data is authored in Swarm units as in the GDD and the League wiki;
    /// the runtime works in meters. 100 Swarm units = 1 m.
    /// </summary>
    public static class Units
    {
        public const float SwarmUnitsPerMeter = 100f;

        public static float SwarmToMeters(float swarmUnits) => swarmUnits / SwarmUnitsPerMeter;

        public static float MetersToSwarm(float meters) => meters * SwarmUnitsPerMeter;
    }
}

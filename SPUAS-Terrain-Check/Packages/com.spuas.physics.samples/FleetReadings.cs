using System;
using System.Numerics;
using Spuas.PhysicsApi;

namespace Spuas.PhysicsSamples
{
    // Read-only overlay for externally simulated positions. No dynamics feedback.
    public sealed class FleetReadings
    {
        readonly IBattery battery;
        readonly Vector3[] positions;
        readonly float[] percent;
        readonly Configuration config = new Configuration(1, 0, 10);
        public FleetReadings(int count, IBattery battery)
        {
            if (count < 2) throw new ArgumentOutOfRangeException(nameof(count));
            if (battery == null || battery.ApiVersion != Simulation.Version)
                throw new NotSupportedException("Incompatible battery");
            this.battery = battery;
            positions = new Vector3[count];
            percent = new float[count];
        }
        public float Percent(int i) => percent[i];
        public void Set(int i, Vector3 position, float elapsedS)
        {
            if (!(elapsedS >= 0) || float.IsInfinity(elapsedS))
                throw new ArgumentOutOfRangeException(nameof(elapsedS));
            // Evaluate from t=0 to avoid frame-rate dependence and cumulative float drift.
            float wh = battery.RemainingWh(config, config.CapacityWh, 36 + 6*i, elapsedS);
            if (!(wh >= 0 && wh <= config.CapacityWh)) throw new InvalidOperationException("Invalid energy");
            percent[i] = 100 * wh / config.CapacityWh;
            positions[i] = position;
        }
        // Call only after all positions for the same sample have arrived.
        public float NearestM(int i)
        {
            float best = float.PositiveInfinity;
            for (int j = 0; j < positions.Length; j++)
                if (j != i) best = Math.Min(best, Vector3.DistanceSquared(positions[i], positions[j]));
            return (float)Math.Sqrt(best);
        }
    }
}

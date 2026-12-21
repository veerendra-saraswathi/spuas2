using System;
using System.IO;

namespace Spuas.Sensors
{
    public sealed class AccelerometerTrial : AxisTrial
    {
        public AccelerometerTrial(float x, float y, float z, float noise)
            : base(x, y, z, noise, false) {}
    }

    public sealed class GyroscopeTrial : AxisTrial
    {
        public GyroscopeTrial(float x, float y, float z, float noise)
            : base(x, y, z, noise, true) {}
    }

    // Synthetic fixtures only. No connection to vehicle state or commands.
    public abstract class AxisTrial
    {
        public const int Hz = 25, Last = 12 * Hz;
        public const float Gravity = 9.80665f;
        public readonly float[,] Reference = new float[3, Last+1];
        public readonly float[,] Reading = new float[3, Last+1];
        readonly float[] bias;
        readonly float sigma;

        readonly bool angular;
        protected AxisTrial(float x, float y, float z, float noise, bool angular)
        {
            this.angular = angular;
            bias = new[] { x, y, z };
            foreach (float offset in bias)
                if (!float.IsFinite(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            if (!float.IsFinite(noise) || noise < 0) throw new ArgumentOutOfRangeException(nameof(noise));
            sigma = noise;
            var random = new Random(angular ? 9271 : 1847);
            for (int i = 0; i <= Last; i++)
            for (int axis = 0; axis < 3; axis++)
            {
                // Gyro fixture turns forward and back. Rate is zero at rest on all axes.
                double t = i / (double)Hz - (2 + 3 * axis);
                float pulse = t > 0 && t < 2 ? (float)(2 * Math.Sin(Math.PI * t)) : 0;
                float reference = angular ? pulse * 15 : (axis == 1 ? Gravity : 0) + pulse;
                double gaussian = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
                                  Math.Cos(2 * Math.PI * random.NextDouble());
                Reference[axis,i] = reference;
                Reading[axis,i] = reference + bias[axis] + (float)(sigma * gaussian);
            }
        }

        public (double mean, double rms) Metrics(int axis, int end)
        {
            if (axis < 0 || axis > 2) throw new ArgumentOutOfRangeException(nameof(axis));
            if (end < 0 || end > Last) throw new ArgumentOutOfRangeException(nameof(end));
            double sum = 0, squares = 0;
            for (int i = 0; i <= end; i++)
            {
                double e = Reading[axis,i] - Reference[axis,i];
                sum += e;
                squares += e * e;
            }
            return (sum / (end+1), Math.Sqrt(squares / (end+1)));
        }

        public void Export(TextWriter writer, int end)
        {
            if (end < 0 || end > Last) throw new ArgumentOutOfRangeException(nameof(end));
            string u = angular ? "deg_s" : "m_s2";
            writer.WriteLine($"time_s,axis,reference_{u},reading_{u},error_{u},bias_{u},noise_sd_{u}");
            for (int i = 0; i <= end; i++)
            for (int a = 0; a < 3; a++)
            {
                float r = Reference[a,i], m = Reading[a,i];
                writer.WriteLine(FormattableString.Invariant($"{i/(double)Hz:F2},{"XYZ"[a]},{r:R},{m:R},{m-r:R},{bias[a]:R},{sigma:R}"));
            }
        }
    }
}

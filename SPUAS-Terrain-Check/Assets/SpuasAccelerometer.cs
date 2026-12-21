using System;
using System.IO;

namespace Spuas.Sensors
{
    // Fixed, upright laboratory fixture. No connection to vehicle state or commands.
    public sealed class AccelerometerTrial
    {
        public const int Hz = 25, Last = 12 * Hz;
        public const float Gravity = 9.80665f;
        public readonly float[,] Reference = new float[3, Last+1];
        public readonly float[,] Reading = new float[3, Last+1];
        readonly float[] bias;
        readonly float sigma;

        public AccelerometerTrial(float x, float y, float z, float noise)
        {
            bias = new[] { x, y, z };
            foreach (float offset in bias)
                if (!float.IsFinite(offset)) throw new ArgumentOutOfRangeException(nameof(offset));
            if (!float.IsFinite(noise) || noise < 0) throw new ArgumentOutOfRangeException(nameof(noise));
            sigma = noise;
            var random = new Random(1847);
            for (int i = 0; i <= Last; i++)
            for (int axis = 0; axis < 3; axis++)
            {
                // A two-second, single-axis sine pulse. Y reads +g at rest.
                double t = i / (double)Hz - (2 + 3 * axis);
                float pulse = t > 0 && t < 2 ? (float)(2 * Math.Sin(Math.PI * t)) : 0;
                float reference = (axis == 1 ? Gravity : 0) + pulse;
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
            writer.WriteLine("time_s,axis,reference_m_s2,reading_m_s2,error_m_s2,bias_m_s2,noise_sd_m_s2");
            for (int i = 0; i <= end; i++)
            for (int a = 0; a < 3; a++)
            {
                float r = Reference[a,i], m = Reading[a,i];
                writer.WriteLine(FormattableString.Invariant($"{i/(double)Hz:F2},{"XYZ"[a]},{r:R},{m:R},{m-r:R},{bias[a]:R},{sigma:R}"));
            }
        }
    }
}

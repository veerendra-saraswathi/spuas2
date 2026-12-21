using System;
using System.IO;
using Spuas.PhysicsApi;

namespace Spuas.Sensors
{
    // Read-only test instrument. One repeatable noise value per 100 ms interval.
    public sealed class SyntheticAltimeter : ISensor
    {
        public const int Hz = 10;
        public string ApiVersion => "1.0.0";
        public readonly float Bias, Sigma;
        public SyntheticAltimeter(float bias, float sigma)
        {
            if (!float.IsFinite(bias)) throw new ArgumentOutOfRangeException(nameof(bias));
            if (!float.IsFinite(sigma) || sigma < 0) throw new ArgumentOutOfRangeException(nameof(sigma));
            Bias = bias;
            Sigma = sigma;
        }
        public float AltitudeM(State state, double timeS)
        {
            if (!(timeS >= 0 && timeS < int.MaxValue / Hz))
                throw new ArgumentOutOfRangeException(nameof(timeS));
            float height = state.PositionM.Y;
            if (!float.IsFinite(height)) throw new ArgumentException("Invalid reference height");
            int tick = (int)Math.Floor(timeS * Hz + 1e-8);
            var random = new Random(unchecked(739 + tick * 104729));
            double z = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
                       Math.Cos(2 * Math.PI * random.NextDouble());
            return height + Bias + (float)(Sigma * z);
        }
    }

    public sealed class AltimeterTrial
    {
        public const int Last = 20 * SyntheticAltimeter.Hz;
        public readonly float[] Reference = new float[Last + 1], Reading = new float[Last + 1];
        public readonly SyntheticAltimeter Sensor;
        public readonly bool Gap;
        public AltimeterTrial(float bias, float sigma, bool gap)
        {
            Sensor = new SyntheticAltimeter(bias, sigma);
            Gap = gap;
            for (int i = 0; i <= Last; i++)
            {
                double t = i / (double)SyntheticAltimeter.Hz;
                // Vertical test stand rises 10 m, holds, and returns.
                Reference[i] = (float)Math.Max(0, Math.Min(10, Math.Min(t - 2, 18 - t) * 2));
                var state = new State { PositionM = System.Numerics.Vector3.UnitY * Reference[i] };
                Reading[i] = gap && t >= 9 && t < 11 ? float.NaN : Sensor.AltitudeM(state, t);
            }
        }
        public (int valid, double mean, double rms) Metrics(int end)
        {
            if (end < 0 || end > Last) throw new ArgumentOutOfRangeException(nameof(end));
            int n = 0;
            double sum = 0, squares = 0;
            for (int i = 0; i <= end; i++)
            {
                if (float.IsNaN(Reading[i])) continue;
                double error = Reading[i] - Reference[i];
                sum += error;
                squares += error * error;
                n++;
            }
            return (n, sum / n, Math.Sqrt(squares / n));
        }
        public void Export(TextWriter output, int end)
        {
            if (end < 0 || end > Last) throw new ArgumentOutOfRangeException(nameof(end));
            output.WriteLine("time_s,reference_m,reading_m,error_m,valid,bias_m,noise_sd_m");
            for (int i = 0; i <= end; i++)
            {
                string sample = float.IsNaN(Reading[i]) ? ",,0" :
                    FormattableString.Invariant($"{Reading[i]:R},{Reading[i]-Reference[i]:R},1");
                output.WriteLine(FormattableString.Invariant($"{i/(double)SyntheticAltimeter.Hz:F1},{Reference[i]:R},{sample},{Sensor.Bias:R},{Sensor.Sigma:R}"));
            }
        }
    }
}

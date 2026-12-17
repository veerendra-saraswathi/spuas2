using System;

namespace Spuas.PhysicsSamples
{
    // One short, fixed-duration recording per vehicle. Reuse storage on restart.
    public sealed class PlotHistory
    {
        readonly float[,] values;
        public int Count { get; private set; }
        public PlotHistory(int capacity) { values = new float[capacity, 5]; }
        public void Clear() => Count = 0;
        public void Append(float time, float altitude, float speed, float battery, float distance)
        {
            if (Count >= values.GetLength(0) || !(time >= 0 && time <= 30) ||
                (Count > 0 && time <= values[Count-1,0]))
                throw new InvalidOperationException("Invalid plot sample sequence");
            values[Count,0] = time;
            values[Count,1] = altitude;
            values[Count,2] = speed;
            values[Count,3] = battery;
            values[Count,4] = distance;
            Count++;
        }
        public int Column(int i, int width) => (int)Math.Round(values[i,0] / 30.0 * (width-1));
        public int Row(int i, int metric, int height, float min, float max)
        {
            double f = (values[i,metric+1]-min)/(max-min);
            return (int)Math.Round(Math.Max(0, Math.Min(1, f)) * (height-1));
        }
    }
}

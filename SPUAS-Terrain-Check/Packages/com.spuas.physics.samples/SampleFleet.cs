using System;
using System.Numerics;
using Spuas.PhysicsApi;

namespace Spuas.PhysicsSamples
{
    // Deterministic test load. Each vehicle owns a clock and independent model instances.
    public sealed class SampleFleet
    {
        public const float StepSeconds = 0.02f;
        public const float CapacityWh = 10f;
        readonly Simulation[] models;
        readonly Result[] readings;
        readonly Command[] inputs;
        public int Count => models.Length;
        public int Steps { get; private set; }
        public double TimeS => models[0].TimeS;
        public Result this[int index] => readings[index];

        public SampleFleet(int count)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            models = new Simulation[count];
            readings = new Result[count];
            inputs = new Command[count];
            for (int i = 0; i < count; i++)
            {
                models[i] = new Simulation(new Configuration(1, 0.1f, CapacityWh),
                    new BasicAerodynamics(), new ConstantLoad(), new IdealAltimeter());
                var state = new State { PositionM = new Vector3(5*(i%4), 20, 5*(i/4)),
                    Orientation = Quaternion.Identity, EnergyWh = CapacityWh };
                readings[i] = new Result { Next = state, AltitudeM = state.PositionM.Y };
                inputs[i] = new Command { AppliedForceN = Vector3.UnitY * (9.80665f + 0.1f*(i%4)),
                    LoadW = 36 + 6*i };
            }
        }

        public void Initialize(int index,Vector3 position,float percent)
        {
            if(Steps!=0) throw new InvalidOperationException("Reset before changing initial conditions.");
            if(!(percent>=0 && percent<=100) || !float.IsFinite(position.LengthSquared()))
                throw new ArgumentException("Invalid initial conditions");
            var state=readings[index].Next;
            state.PositionM=position;
            state.EnergyWh=CapacityWh*(percent/100f);
            readings[index]=new Result { Next=state,AltitudeM=position.Y };
        }

        public void Step()
        {
            for (int i = 0; i < Count; i++)
                readings[i] = models[i].Step(readings[i].Next, inputs[i], StepSeconds);
            Steps++;
        }
    }
}

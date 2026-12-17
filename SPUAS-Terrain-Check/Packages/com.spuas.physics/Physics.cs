using System;
using System.Numerics;

namespace Spuas.PhysicsApi
{
    public readonly struct Configuration
    {
        public readonly float MassKg, DragAreaM2, CapacityWh;
        public Configuration(float massKg, float dragAreaM2, float capacityWh)
        { MassKg = massKg; DragAreaM2 = dragAreaM2; CapacityWh = capacityWh; }
    }

    public struct State
    {
        public Vector3 PositionM, VelocityMps;
        public Quaternion Orientation;
        public float EnergyWh;
    }

    public struct Command
    {
        public Vector3 AppliedForceN, AppliedTorqueNm;
        public float LoadW;
    }

    public struct Result
    {
        public State Next;
        public Vector3 NetForceN, NetTorqueNm;
        public float AltitudeM;
    }

    public interface IPlugin { string ApiVersion { get; } }
    public interface IDynamics : IPlugin
    {
        Result Update(Configuration config, State state, Command control, double timeS, float dtS);
    }
    public interface IBattery : IPlugin
    {
        float RemainingWh(Configuration config, float energyWh, float loadW, float dtS);
    }
    public interface ISensor : IPlugin
    {
        float AltitudeM(State state, double timeS);
    }

    public sealed class Simulation
    {
        public const string Version = "1.0.0";
        readonly Configuration config;
        readonly IDynamics dynamics;
        readonly IBattery battery;
        readonly ISensor sensor;
        public double TimeS { get; private set; }

        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 v) => Finite(v.X) && Finite(v.Y) && Finite(v.Z);
        static bool Valid(State s, float capacity) =>
            Finite(s.PositionM) && Finite(s.VelocityMps) &&
            Math.Abs(s.Orientation.LengthSquared() - 1f) < 0.0001f &&
            s.EnergyWh >= 0 && s.EnergyWh <= capacity;

        public Simulation(Configuration configuration, IDynamics model, IBattery power, ISensor altimeter)
        {
            foreach (var plugin in new IPlugin[] { model, power, altimeter })
                if (plugin == null || plugin.ApiVersion != Version)
                    throw new NotSupportedException("Expected physics API " + Version);
            config = configuration;
            if (!Finite(config.MassKg) || config.MassKg <= 0 ||
                !Finite(config.DragAreaM2) || config.DragAreaM2 < 0 ||
                !Finite(config.CapacityWh) || config.CapacityWh <= 0)
                throw new ArgumentOutOfRangeException(nameof(configuration));
            dynamics = model;
            battery = power;
            sensor = altimeter;
        }

        public Result Step(State state, Command control, float dtS)
        {
            if (!Finite(dtS) || dtS <= 0 || TimeS + dtS <= TimeS)
                throw new ArgumentOutOfRangeException(nameof(dtS));
            if (!Valid(state, config.CapacityWh))
                throw new ArgumentException("Invalid state", nameof(state));
            if (!Finite(control.AppliedForceN) || !Finite(control.AppliedTorqueNm) ||
                !Finite(control.LoadW) || control.LoadW < 0)
                throw new ArgumentException("Invalid command", nameof(control));

            var result = dynamics.Update(config, state, control, TimeS, dtS);
            result.Next.EnergyWh = battery.RemainingWh(config, state.EnergyWh, control.LoadW, dtS);
            if (!Valid(result.Next, state.EnergyWh) || !Finite(result.NetForceN) || !Finite(result.NetTorqueNm))
                throw new InvalidOperationException("Invalid model output");
            result.AltitudeM = sensor.AltitudeM(result.Next, TimeS + dtS);
            if (!Finite(result.AltitudeM)) throw new InvalidOperationException("Invalid sensor output");
            TimeS += dtS;
            return result;
        }
    }
}

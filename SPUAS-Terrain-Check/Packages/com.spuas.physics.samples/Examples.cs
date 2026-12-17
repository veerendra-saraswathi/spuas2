using System;
using System.Numerics;
using Spuas.PhysicsApi;

namespace Spuas.PhysicsSamples
{
    public sealed class BasicAerodynamics : IDynamics
    {
        public string ApiVersion => "1.0.0";
        public Result Update(Configuration config, State state, Command control, double timeS, float dtS)
        {
            if (control.AppliedTorqueNm != Vector3.Zero)
                throw new NotSupportedException("Point mass has no rotational dynamics");
            var velocity = state.VelocityMps;
            var drag = -0.5f * 1.225f * config.DragAreaM2 * velocity.Length() * velocity;
            var force = control.AppliedForceN + drag - Vector3.UnitY * (9.80665f * config.MassKg);
            state.VelocityMps += force / config.MassKg * dtS;
            state.PositionM += state.VelocityMps * dtS;
            return new Result { Next = state, NetForceN = force, NetTorqueNm = Vector3.Zero };
        }
    }

    public sealed class ConstantLoad : IBattery
    {
        public string ApiVersion => "1.0.0";
        public float RemainingWh(Configuration config, float energyWh, float loadW, float dtS)
            => (float)Math.Max(0, energyWh - (double)loadW * dtS / 3600);
    }

    public sealed class IdealAltimeter : ISensor
    {
        public string ApiVersion => "1.0.0";
        public float AltitudeM(State state, double timeS) => state.PositionM.Y;
    }
}

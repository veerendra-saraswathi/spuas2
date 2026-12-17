using System;
using System.Numerics;
using Spuas.PhysicsApi;
using Spuas.PhysicsSamples;
using UnityEditor;

public static class SpuasPhysicsCheck
{
    [MenuItem("Tools/SPUAS/Physics lab/Validate physics packages")]
    public static void Run()
    {
        var simulation = new Simulation(new Configuration(1, 0.1f, 10),
            new BasicAerodynamics(), new ConstantLoad(), new IdealAltimeter());
        var state = new State { Orientation = Quaternion.Identity, EnergyWh = 10,
            PositionM = Vector3.UnitY * 20 };
        var command = new Command { AppliedForceN = Vector3.UnitY * 9.80665f, LoadW = 36 };
        for (int i = 0; i < 100; i++)
        {
            var result = simulation.Step(state, command, 0.01f);
            if (result.AltitudeM != 20) throw new InvalidOperationException("Unexpected altitude");
            state = result.Next;
        }
        if (Math.Abs(state.EnergyWh - 9.99) > 0.0001 || Math.Abs(simulation.TimeS - 1) > 0.00001)
            throw new InvalidOperationException("Unexpected energy or clock");
        UnityEngine.Debug.Log("SPUAS physics " + Simulation.Version + " | PASS | 100 steps | 20 m | 9.99 Wh");
    }
}

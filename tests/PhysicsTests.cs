using System;
using System.Numerics;
using Spuas.PhysicsApi;
using Spuas.Sensors;
using Spuas.PhysicsSamples;

class PhysicsTests
{
    sealed class Fault : ISensor
    {
        public string ApiVersion { get; set; }
        public float AltitudeM(State state, double timeS) => float.NaN;
    }
    static int count;
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
        count++;
    }
    static void Reject<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, label); return; }
        throw new Exception(label);
    }
    static Simulation Create(ISensor sensor, float mass = 1) =>
        new Simulation(new Configuration(mass, 1, 10), new BasicAerodynamics(), new ConstantLoad(), sensor);
    static void Main()
    {
        var gyro = new GyroscopeTrial(0,0,0,0);
        for(int axis=0;axis<3;axis++){
            int tick=(2+3*axis)*25;
            Check(gyro.Reading[axis,0]==0 && gyro.Reading[axis,300]==0 && gyro.Metrics(axis,300).rms==0, "gyro zero "+axis);
            Check(gyro.Reference[axis,tick+12]>29.9 && gyro.Reference[axis,tick+38]<-29.9 &&
                gyro.Reference[(axis+1)%3,tick+12]==0, "gyro direction and isolation "+axis);
        }
        var gyroBias=new GyroscopeTrial(1,-.5f,0,0);
        Check(Math.Abs(gyroBias.Metrics(1,300).mean+.5)<1e-6 && gyroBias.Metrics(0,300).rms>.99,"gyro signed bias");
        var gyroNoise=new GyroscopeTrial(0,0,0,.35f);
        Check(gyroNoise.Metrics(2,300).rms>.1 && gyroNoise.Reading[2,99]==new GyroscopeTrial(0,0,0,.35f).Reading[2,99],"gyro noise replay");
        var gyroCsv=new System.IO.StringWriter();
        gyro.Export(gyroCsv,25);
        Check(gyroCsv.ToString().Contains("reference_deg_s") && gyroCsv.ToString().Trim().Split('\n').Length==79,"gyro units and partial export");
        Reject<ArgumentOutOfRangeException>(()=>new GyroscopeTrial(0,0,0,float.NaN),"gyro invalid noise");
        var accel = new AccelerometerTrial(0,0,0,0);
        Check(accel.Reference[0,0]==0 && accel.Reference[1,0]==9.80665f && accel.Reference[2,0]==0, "upright rest");
        for(int axis=0;axis<3;axis++){
            int begin=(2+3*axis)*25;
            float rest=axis==1 ? 9.80665f : 0;
            Check(accel.Reference[axis,begin+12]>rest+1.99 && accel.Reference[axis,begin+38]<rest-1.99 &&
                accel.Reference[axis,begin+50]==rest && accel.Metrics(axis,300).rms==0, "axis pulse "+axis);
        }
        var shifted=new AccelerometerTrial(.25f,-.125f,0,0);
        Check(Math.Abs(shifted.Metrics(1,300).mean+.125)<1e-6 && shifted.Metrics(2,300).rms==0, "independent offsets");
        var first=new AccelerometerTrial(0,0,0,.1f);
        var second=new AccelerometerTrial(0,0,0,.1f);
        Check(first.Reading[2,40]==second.Reading[2,40] && first.Reading[2,40]!=first.Reading[0,40], "repeatable axis noise");
        Reject<ArgumentOutOfRangeException>(()=>new AccelerometerTrial(0,0,0,-1), "invalid accelerometer noise");
        Reject<ArgumentOutOfRangeException>(()=>accel.Metrics(0,301), "accelerometer cursor limit");
        var output=new System.IO.StringWriter();
        accel.Export(output,300);
        Check(output.ToString().Trim().Split('\n').Length==904 && output.ToString().Trim().EndsWith("12.00,Z,0,0,0,0,0"), "903 axis records");
        var clean = new Spuas.Sensors.AltimeterTrial(0, 0, false);
        Check(clean.Metrics(200).rms == 0 && clean.Metrics(200).valid == 201, "ideal reference trace");
        Check(clean.Reference[0]==0 && clean.Reference[100]==10 && clean.Reference[200]==0, "test stand profile");
        var offset = new Spuas.Sensors.AltimeterTrial(-.5f, 0, true);
        var stats = offset.Metrics(200);
        Check(stats.valid == 181 && Math.Abs(stats.mean+.5)<1e-6 && Math.Abs(stats.rms-.5)<1e-6, "exclude missing readings");
        Check(float.IsNaN(offset.Reading[90]) && !float.IsNaN(offset.Reading[110]), "gap boundaries");
        var noisy = new Spuas.Sensors.AltimeterTrial(0, .25f, false);
        var replay = new Spuas.Sensors.AltimeterTrial(0, .25f, false);
        Check(noisy.Reading[50]==replay.Reading[50] && noisy.Metrics(200).rms > .1, "repeatable noise");
        var csv = new System.IO.StringWriter();
        offset.Export(csv,90);
        Check(csv.ToString().Trim().EndsWith("9.0,10,,,0,-0.5,0"), "missing values exported as empty fields");
        Reject<ArgumentOutOfRangeException>(()=>new Spuas.Sensors.SyntheticAltimeter(0,-1), "negative noise");
        Check(Create(offset.Sensor).Step(new State{Orientation=Quaternion.Identity}, default,.1f).AltitudeM < -.5, "sensor API integration");
        var alt = new IdealAltimeter();
        Reject<NotSupportedException>(() => Create(new Fault { ApiVersion = "1.0.1" }), "reject incompatible patch");
        Reject<NotSupportedException>(() => Create(null), "missing sensor");
        Reject<ArgumentOutOfRangeException>(() => Create(alt, 0), "zero mass");
        var sim = Create(alt);
        var s = new State { EnergyWh = 10, Orientation = Quaternion.Identity, PositionM = Vector3.UnitY * 20 };
        var c = new Command { AppliedForceN = Vector3.UnitY * 9.80665f, LoadW = 36 };
        var r = sim.Step(s, c, 1);
        Check(r.AltitudeM == 20 && r.Next.VelocityMps == Vector3.Zero, "balanced forces");
        Check(Math.Abs(r.Next.EnergyWh - 9.99) < 0.00001, "watt hours");
        Check(sim.TimeS == 1 && s.EnergyWh == 10, "clock and input isolation");
        Check(sim.Step(s, c, 1100).Next.EnergyWh == 0, "battery floor");
        s.VelocityMps = Vector3.UnitX * 2;
        r = sim.Step(s, c, 0.1f);
        Check(Math.Abs(r.NetForceN.X + 2.45f) < 0.0001, "quadratic drag");
        Check(Math.Abs(r.Next.PositionM.X - 0.1755f) < 0.0001, "position integration");
        r = sim.Step(s, default, 0.1f);
        Check(Math.Abs(r.AltitudeM - 19.9019335f) < 0.00001, "post-step altimeter");
        Reject<ArgumentOutOfRangeException>(() => sim.Step(s, c, 0), "zero time");
        Reject<ArgumentOutOfRangeException>(() => sim.Step(s, c, float.NaN), "invalid time");
        Reject<ArgumentException>(() => sim.Step(default, c, 1), "invalid orientation");
        Reject<ArgumentException>(() => sim.Step(s, new Command { LoadW = -1 }, 1), "negative load");
        Reject<NotSupportedException>(() => sim.Step(s, new Command { AppliedTorqueNm = Vector3.One }, 1), "unsupported torque");
        var bad = Create(new Fault { ApiVersion = Simulation.Version });
        Reject<InvalidOperationException>(() => bad.Step(s, c, 1), "invalid sensor");
        Check(bad.TimeS == 0, "failed step preserves clock");
        Reject<ArgumentOutOfRangeException>(() => new SampleFleet(0), "empty fleet");
        foreach (int size in new[] { 4, 8, 16 })
        {
            var fleet = new SampleFleet(size);
            for (int step = 0; step < 1500; step++) fleet.Step();
            Check(fleet.Count == size && fleet.Steps == 1500 && Math.Abs(fleet.TimeS - 30) < 0.00001, $"clock for {size}");
            Check(fleet[0].AltitudeM == 20 && fleet[3].AltitudeM > 20, $"independent motion for {size}");
            bool valid = true;
            for (int i = 0; i < size; i++)
            {
                var result = fleet[i];
                valid &= result.AltitudeM == result.Next.PositionM.Y &&
                    Math.Abs(result.Next.EnergyWh - (10 - (36 + 6*i)/120.0)) < 0.001;
            }
            Check(valid, $"sensor and energy for {size}");
            fleet = new SampleFleet(size);
            Check(fleet.TimeS == 0 && fleet[size-1].Next.EnergyWh == 10, $"reset for {size}");
        }
        var overlay = new FleetReadings(4, new ConstantLoad());
        overlay.Set(0, Vector3.Zero, 30);
        overlay.Set(1, new Vector3(3,4,0), 30);
        overlay.Set(2, Vector3.UnitX * 12, 30);
        overlay.Set(3, Vector3.UnitX * 13, 30);
        Check(overlay.NearestM(0) == 5 && overlay.NearestM(3) == 1, "nearest displayed distance in 3D");
        Check(Math.Abs(overlay.Percent(0)-97) < 0.001 && Math.Abs(overlay.Percent(3)-95.5) < 0.001, "30 s estimated loads");
        overlay.Set(0, Vector3.Zero, 30);
        Check(Math.Abs(overlay.Percent(0)-97) < 0.001, "repeated frame");
        overlay.Set(1, Vector3.Zero, 0);
        Check(overlay.NearestM(0) == 0 && overlay.Percent(1) == 100, "restart and coincident positions");
        Reject<ArgumentOutOfRangeException>(() => overlay.Set(0, Vector3.Zero, float.NaN), "bad telemetry clock");
        var plot = new PlotHistory(1476);
        for (int i=0; i<1476; i++) plot.Append((25+i)/50f, 125, 10, 97, 85);
        Check(plot.Count == 1476 && plot.Column(1475, 241) == 240, "full plot time axis");
        Check(plot.Row(0,0,51,0,250)==25 && plot.Row(0,1,51,0,25)==20, "motion plot scales");
        Check(plot.Row(0,2,51,95,100)==20 && plot.Row(0,3,51,84,86)==25, "battery and distance scales");
        plot.Clear();
        plot.Append(0.5f, -1, 40, 100, 85);
        Check(plot.Count==1 && plot.Row(0,0,51,0,250)==0 && plot.Row(0,1,51,0,25)==50, "reset and bounds");
        Reject<InvalidOperationException>(() => plot.Append(0.5f,0,0,0,0), "duplicate timestamp");
        var export = new FleetExport(1);
        void Add(int id, double time) => export.Add(id,time,1,2,3,0,0,0,1,0,0,0,0,100,1,2,2,2);
        Reject<System.IO.InvalidDataException>(() => Add(1,0.5), "reject unordered vehicle");
        Add(0,0.5);
        Reject<System.IO.InvalidDataException>(() => Add(1,0.52), "reject mixed timestamps");
        Reject<System.IO.InvalidDataException>(() => Add(1,double.NaN), "reject nonfinite clock");
        Reject<System.IO.InvalidDataException>(() => export.Save(""), "reject incomplete export");
        for(int i=1;i<4;i++) Add(i,0.5);
        var temp = System.IO.Directory.CreateTempSubdirectory();
        try {
            var dir = export.Save(temp.FullName);
            Check(System.IO.File.ReadAllLines(System.IO.Path.Combine(dir,"telemetry.csv")).Length==5, "CSV header plus four samples");
            using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(dir,"telemetry.json")));
            Check(doc.RootElement.GetProperty("samples").GetArrayLength()==4, "valid JSON fleet");
            Check(export.Save(temp.FullName)!=dir, "preserve earlier runs");
        } finally { temp.Delete(true); }
        MissionTests.Run(Check);
        ScenarioTests.Run(Check);
        Console.WriteLine(count + " checks passed");
    }
}

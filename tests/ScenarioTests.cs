using System;
using System.Numerics;
using Spuas.Scenarios;

static class ScenarioTests
{
    public static void Run(Action<bool,string> check)
    {
        var gridFile="SPUAS-Terrain-Check/Assets/Editor/Luxembourg.asc.txt";
        var lines=System.IO.File.ReadAllLines(gridFile);
        var data=new System.Collections.Generic.List<double>();
        for(int row=6;row<lines.Length;row++)
            foreach(var token in lines[row].Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                double v=double.Parse(token,System.Globalization.CultureInfo.InvariantCulture);
                data.Add(v==-32768?double.NaN:v);
            }
        var fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(gridFile)));
        var demo=new Layout(fingerprint,data.ToArray()).Decode(System.IO.File.ReadAllText("scenarios/luxembourg-demo.csv"));
        Vector3 Cell(int cell)=>Layout.CellPosition(cell,95,90,1.0/120,49.44166666666666,data[cell]);
        var waypoints=Spuas.Import.Mission.Load("examples/luxembourg-review.txt");
        Spuas.Import.RoutePreview Route(Spuas.Import.Waypoint[] items,double? home=null)=>
            new Spuas.Import.RoutePreview(items,95,90,5.741666666666666,49.44166666666666,1.0/120,data.ToArray(),home);
        var route=Route(waypoints);
        check(route.Duration==15 && route.At(-1)==route.Positions[0] && route.At(17)==route.Positions[3],"preview time bounds");
        check(Vector3.Distance(route.At(0),Cell(2118)+Vector3.UnitY*120)<.01f,"route absolute altitude");
        check(Vector3.Distance(route.At(5),Cell(4012)+Vector3.UnitY*125)<.01f,"route terrain reference");
        check(Vector3.Distance(route.At(10),Cell(6502)+Vector3.UnitY*180)<.01f,"route third point");
        check(Vector3.Distance(route.At(15),Cell(4615)+Vector3.UnitY*159)<.01f,"route fourth point");
        check(Vector3.Distance(route.At(2.5f),(route.At(0)+route.At(5))/2)<.01f,"preview interpolation");
        var relative=Spuas.Import.Mission.Load("examples/preview-mission.txt");
        Reject<FormatException>(()=>Route(relative),"home required");
        check(Route(relative,300).At(5).Y==320,"explicit home MSL");
        Reject<FormatException>(()=>new Spuas.Import.RoutePreview(waypoints,1,1,0,0,1,new double[1]),"outside terrain");
        Reject<FormatException>(()=>new Spuas.Import.RoutePreview(waypoints,1,1,5,49,2,new[]{double.NaN}),"missing terrain");
        ScenarioFlight NewFlight()=>new ScenarioFlight(demo,Cell,95,90,1.0/120,49.44166666666666,5.741666666666666);
        double[] latitudes={50.00416666667,49.8375,49.7875,49.62083333333};
        double[] longitudes={5.97916666667,5.92916666667,6.20416666667,6.09583333333};
        int[] altitudes={440,440,381,352};
        using(var flight=NewFlight()){
            bool rejected=false;
            try{flight.Feed(0).Accept("0,440,0,0,0,0,0,0,44,-93,0,0");}
            catch(FormatException){rejected=true;}
            check(rejected,"reject incorrect simulator location");
            for(int i=0;i<4;i++){
                flight.Feed(i).Accept(FormattableString.Invariant($"0,{altitudes[i]},0,0,0,0,0,0,{latitudes[i]},{longitudes[i]},0,0"));
                if(i<3)flight.Feed(i).Accept(FormattableString.Invariant($"0.02,441,3,4,6,7,8,9,{latitudes[i]+.00001},{longitudes[i]+.00001},.1,0"));
            }
            flight.Poll();
            check(flight.Available==1&&!flight.Step(),"slowest stream gates playback");
            flight.Feed(3).Accept("0.02,355,5,0,0,1,2,3,49.62083333,6.09583333,.2,1");
            flight.Poll();
            var origin=flight.Position(0);
            check(flight.Step()&&flight.Position(3).Y==355,"absolute altitude per vehicle");
            check(Vector3.Distance(flight.Position(0)-origin,new Vector3(.7175f,1,1.11195f))<.003f,"geographic displacement");
            check(flight.EstimatedPercent(0)==99&&flight.EstimatedPercent(3)==73,"vehicle energy estimates");
            check(flight.Euler(3)==new Vector3(-2,3,-1)&&flight.Climb(3)==5,"Unity attitude and climb");
            check(flight.Contact(3)&&!flight.Contact(0),"contact per vehicle");
            var sample=flight.Log.Read(1,0);
            check(Math.Abs(sample.Speed-Math.Sqrt(61))<.001 && sample.Climb==3 && sample.AboveCell==demo[0].Height+1,"speed and height");
            check(sample.Charge==99 && sample.Nearest>0 && sample.Peer!=0,"nearest and charge");
            var csv=new System.IO.StringWriter();
            flight.Log.Export(csv);
            var linesOut=csv.ToString().Trim().Split('\n');
            check(linesOut.Length==9 && linesOut[8].StartsWith("0.02,D4,") &&
                linesOut[8].Split(',').Length==17,"synchronized export");
            flight.Reset();
            csv.GetStringBuilder().Clear();
            flight.Log.Export(csv);
            check(csv.ToString().Trim().Split('\n').Length==5,"rewound export excludes future frames");
            check(!flight.Contact(3),"contact rewinds");
            check(flight.Frame==0&&flight.Position(0)==origin&&flight.Position(3).Y==352,"rewind all tracks");
        }
        if(Environment.GetEnvironmentVariable("SPUAS_LIVE_TEST")=="1"){
            using var live=NewFlight();
            live.Start(System.IO.Path.GetFullPath(".venv-jsb/bin/python"));
            while(!live.Complete){live.Poll();System.Threading.Thread.Sleep(20);}
            for(int i=0;i<4;i++)
                check(Math.Abs(live.Latitude(i)-latitudes[i])<1e-7&&Math.Abs(live.Longitude(i)-longitudes[i])<1e-7&&
                    Math.Abs(live.Position(i).Y-altitudes[i])<.01,"live geodetic start D"+(i+1));
            float peak=0;
            while(live.Step())peak=Math.Max(peak,live.Position(3).Y-352);
            check(live.EstimatedPercent(3)>0&&live.EstimatedPercent(3)<75,"live energy draw");
            check(live.Ended&&live.Available==1476&&peak>0.1f,"four live JSBSim streams completed and moved");
        }
        var profiles=demo.Decode(System.IO.File.ReadAllText("scenarios/luxembourg-profiles.csv"));
        check(demo[0].Profile==FlightProfile.Climb,"legacy default climb");
        check(profiles.Count==4 && profiles[0].Profile==FlightProfile.Takeoff &&
            profiles[1].Profile==FlightProfile.Hover && profiles[2].Profile==FlightProfile.Climb &&
            profiles[3].Profile==FlightProfile.Land,"load four profiles");
        check(profiles.Decode(profiles.Encode()).Encode()==profiles.Encode(),"profile round trip");
        if(Environment.GetEnvironmentVariable("SPUAS_LIVE_TEST")=="1"){
            using var run=new ScenarioFlight(profiles,Cell,95,90,1.0/120,49.44166666666666,5.741666666666666);
            run.Start(System.IO.Path.GetFullPath(".venv-jsb/bin/python"));
            while(!run.Complete){run.Poll();System.Threading.Thread.Sleep(20);}
            while(run.Step()){}
            var textLog=new System.IO.StringWriter();
            run.Log.Export(textLog);
            var records=textLog.ToString().Trim().Split('\n');
            check(run.Ended&&records.Length==5905,"four profiles, 5904 rows");
            check(records[5904].StartsWith("29.50,D4,Land,"),"last profile exported");
            for(int i=0;i<4;i++){
                var final=run.Log.Read(run.Frame,i);
                check(final.Charge<=profiles[i].Percent && final.Nearest>0 && final.Speed>=0,"profile telemetry D"+(i+1));
                Console.WriteLine($"D{i+1} final height {final.AboveCell:F2} m, charge {final.Charge:F2}%, contact {run.Contact(i)}");
            }
        }
        var initial=demo.Preview(Cell);
        var expected=new[]{new Vector3(-11359.935f,440,20849.063f),new Vector3(-14947.283f,440,2316.563f),
            new Vector3(4783.131f,381,-3243.188f),new Vector3(-2989.457f,352,-21775.688f)};
        check(initial.Count==4,"demo vehicle count");
        for(int i=0;i<4;i++){
            check(Vector3.Distance(initial[i].Next.PositionM,expected[i])<.01f,$"D{i+1} local coordinates and altitude");
            check(initial[i].Next.EnergyWh==(i==3?7.5f:10f),$"D{i+1} initial energy");
        }
        for(int i=0;i<100;i++)initial.Step();
        check(initial[3].AltitudeM>352 && initial[3].Next.EnergyWh<7.5f,"D4 advances");
        var reset=demo.Preview(Cell);
        check(reset.Steps==0 && reset[3].AltitudeM==352 && reset[3].Next.EnergyWh==7.5f,"demo reset");
        var layout=new Layout("abc",new[]{320.0,double.NaN,345.0,390.0});
        void Reject<T>(Action act,string label) where T:Exception{
            try{act();}catch(T){check(true,label);return;}
            throw new Exception(label);
        }
        layout.Put(0,new Layout.Entry(0,20.25f,70));
        layout.Put(1,new Layout.Entry(2,30,80));
        string text=layout.Encode();
        var copy=layout.Decode(text);
        check(copy.Count==2 && copy.Encode()==text,"layout round trip");
        Reject<ArgumentException>(()=>copy.Put(0,new Layout.Entry(2,50,100)),"occupied cell");
        Reject<ArgumentException>(()=>copy.Put(0,new Layout.Entry(1,50,100)),"missing elevation");
        Reject<ArgumentException>(()=>copy.Put(0,new Layout.Entry(4,50,100)),"outside grid");
        Reject<ArgumentException>(()=>copy.Put(0,new Layout.Entry(0,float.NaN,100)),"invalid height");
        Reject<ArgumentException>(()=>copy.Put(0,new Layout.Entry(0,20,101)),"charge range");
        Reject<FormatException>(()=>copy.Decode(text.Replace("abc","other")),"terrain mismatch");
        Reject<FormatException>(()=>copy.Decode(text.Replace("SPUAS-SCENARIO,2,","SPUAS-SCENARIO,3,")),"unknown layout version");
        Reject<FormatException>(()=>copy.Decode(text+"bad"),"malformed layout");
        Reject<ArgumentException>(()=>copy.Decode(text+"0,5,5,Climb"),"duplicate serialized cell");
        check(copy.Encode()==text,"failed edits preserve layout");
        var fleet=copy.Preview(i=>new Vector3(i,320,0));
        check(fleet[0].AltitudeM==340.25f && fleet[1].Next.PositionM.X==2,"preview positions");
        check(fleet[0].Next.EnergyWh==7 && fleet[1].Next.EnergyWh==8,"initial battery");
        fleet.Step();
        check(fleet[0].Next.EnergyWh<7 && copy.Encode()==text,"preview isolation");
        Reject<InvalidOperationException>(()=>fleet.Initialize(0,Vector3.Zero,100),"initialization after start");
        copy.Put(0,new Layout.Entry(3,0,0));
        copy.Remove(1);
        check(copy.Count==1 && copy[0].Cell==3 && layout.Count==2,"move and remove");
    }
}

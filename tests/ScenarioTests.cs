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
        using(var flight=new ScenarioFlight(demo,Cell)){
            for(int i=0;i<4;i++){
                flight.Feed(i).Accept("0.5,1,0,0,0,0,0,0");
                if(i<3)flight.Feed(i).Accept("0.52,2,3,4,6,7,8,9");
            }
            flight.Poll();
            check(flight.Available==1&&!flight.Step(),"slowest stream gates playback");
            flight.Feed(3).Accept("0.52,4,5,0,0,1,2,3");
            flight.Poll();
            var origin=flight.Position(0);
            check(flight.Step()&&flight.Position(3).Y==355,"relative altitude per vehicle");
            check(Vector3.Distance(flight.Position(0)-origin,new Vector3(.06f,1,.04f))<.003f,"east and north integration");
            check(flight.Euler(3)==new Vector3(-2,3,-1)&&flight.Climb(3)==5,"Unity attitude and climb");
            flight.Reset();
            check(flight.Frame==0&&flight.Position(0)==origin&&flight.Position(3).Y==352,"rewind all tracks");
        }
        if(Environment.GetEnvironmentVariable("SPUAS_LIVE_TEST")=="1"){
            using var live=new ScenarioFlight(demo,Cell);
            live.Start(System.IO.Path.GetFullPath(".venv-jsb/bin/python"));
            while(!live.Complete){live.Poll();System.Threading.Thread.Sleep(20);}
            float peak=0;
            while(live.Step())peak=Math.Max(peak,live.Position(3).Y-352);
            check(live.Ended&&live.Available==1476&&peak>0.1f,"four live JSBSim streams completed and moved");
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
        Reject<FormatException>(()=>copy.Decode(text.Replace(",1,",",2,")),"unknown layout version");
        Reject<FormatException>(()=>copy.Decode(text+"bad"),"malformed layout");
        Reject<ArgumentException>(()=>copy.Decode(text+"0,5,5"),"duplicate serialized cell");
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

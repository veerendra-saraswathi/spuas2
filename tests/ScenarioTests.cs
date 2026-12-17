using System;
using System.Numerics;
using Spuas.Scenarios;

static class ScenarioTests
{
    public static void Run(Action<bool,string> check)
    {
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

using System;
using System.Numerics;
using Spuas.Lab;

namespace Spuas.Scenarios
{
    // Project reported geodetic positions onto the same local grid as the builder.
    public sealed class ScenarioFlight : IDisposable
    {
        public const int Limit=4;
        readonly F450Stream[] feeds;
        readonly Vector3[] starts;
        readonly double[] lat,lon;
        readonly float[] charge;
        readonly double eastScale;
        public FlightLog Log {get;}
        public int Frame {get;private set;}
        public int Available {get;private set;}
        public bool Complete {get;private set;}
        public bool Ended=>Frame==F450Stream.Count-1;
        public float Seconds=>Frame*.02f;
        public ScenarioFlight(Layout layout,Func<int,Vector3> ground,int width,int height,double step,double south,double west)
        {
            if(layout.Count<1||layout.Count>Limit)throw new ArgumentException("Choose one to four vehicles");
            Log=new FlightLog(this,layout);
            feeds=new F450Stream[layout.Count];
            starts=new Vector3[feeds.Length];
            lat=new double[feeds.Length];lon=new double[feeds.Length];charge=new float[feeds.Length];
            eastScale=111195*Math.Cos((south+height*step/2)*Math.PI/180);
            for(int i=0;i<feeds.Length;i++){
                var entry=layout[i];
                var cell=entry.Cell;
                var surface=ground(cell);
                starts[i]=surface+Vector3.UnitY*entry.Height;
                lat[i]=south+(height-cell/width-.5)*step;
                lon[i]=west+(cell%width+.5)*step;
                charge[i]=entry.Percent;
                feeds[i]=new F450Stream(lat[i],lon[i],surface.Y,starts[i].Y,entry.Profile);
            }
        }
        public void Start(string python){
            try{foreach(var feed in feeds)feed.Start(python);}
            catch{Dispose();throw;}
        }
        internal F450Stream Feed(int i)=>feeds[i];
        public void Poll(){
            if(Complete)return;
            int ready=F450Stream.Count;
            bool done=true;
            foreach(var f in feeds){
                f.Poll();
                ready=Math.Min(ready,f.Received);
                done&=f.Complete;
            }
            Available=ready;
            if(done){Complete=true;Dispose();}
        }
        public void Reset()=>Frame=0;
        public bool Step(){
            if(Frame+1>=Available)return false;
            Frame++;
            return true;
        }
        public double Latitude(int i)=>Available==0?lat[i]:feeds[i].Latitude[Frame];
        public double Longitude(int i)=>Available==0?lon[i]:feeds[i].Longitude[Frame];
        public float EstimatedPercent(int i)=>Available==0?charge[i]:
            ChargeAt(i,Frame);
        internal float ChargeAt(int i,int frame)=>Math.Max(0,charge[i]-100*feeds[i].UsedWh[frame]/Spuas.PhysicsSamples.SampleFleet.CapacityWh);
        public Vector3 Position(int i){
            if(Available==0)return starts[i];
            return PositionAt(i,Frame);
        }
        internal Vector3 PositionAt(int i,int frame){
            double delta=Math.IEEERemainder(feeds[i].Longitude[frame]-lon[i],360);
            return new Vector3(starts[i].X+(float)(delta*eastScale),feeds[i].Values[frame*8+1],
                starts[i].Z+(float)((feeds[i].Latitude[frame]-lat[i])*111195));
        }
        public Vector3 Euler(int i){
            if(Available==0)return Vector3.Zero;
            var a=feeds[i].Values;
            int k=Frame*8;
            return new Vector3(-a[k+6],a[k+7],-a[k+5]);
        }
        public bool Contact(int i)=>Available>0&&feeds[i].Contact[Frame];
        public float Climb(int i)=>Available==0?0:feeds[i].Values[Frame*8+2];
        public void Dispose(){foreach(var feed in feeds)feed.Dispose();}
    }
}

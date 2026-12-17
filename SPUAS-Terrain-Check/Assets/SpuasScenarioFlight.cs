using System;
using System.Numerics;
using Spuas.Lab;

namespace Spuas.Scenarios
{
    // Independent stock runs share a playback clock. The first valid pose
    // defines the local origin for each saved placement.
    public sealed class ScenarioFlight : IDisposable
    {
        public const int Limit=4;
        readonly F450Stream[] feeds;
        readonly Vector3[] starts;
        readonly Vector3[] drift;
        public int Frame {get;private set;}
        public int Available {get;private set;}
        public bool Complete {get;private set;}
        public bool Ended=>Frame==F450Stream.Count-1;
        public float Seconds=>Frame*.02f;
        public ScenarioFlight(Layout layout,Func<int,Vector3> ground)
        {
            if(layout.Count<1||layout.Count>Limit)throw new ArgumentException("Choose one to four vehicles");
            feeds=new F450Stream[layout.Count];
            starts=new Vector3[feeds.Length];
            drift=new Vector3[feeds.Length];
            for(int i=0;i<feeds.Length;i++){
                feeds[i]=new F450Stream();
                starts[i]=ground(layout[i].Cell)+Vector3.UnitY*layout[i].Height;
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
        public void Reset(){Frame=0;Array.Clear(drift,0,drift.Length);}
        public bool Step(){
            if(Frame+1>=Available)return false;
            Frame++;
            for(int i=0;i<feeds.Length;i++){
                var a=feeds[i].Values;
                int k=Frame*8;
                drift[i].X+=(a[k+4]+a[k-4])*.01f;
                drift[i].Z+=(a[k+3]+a[k-5])*.01f;
                drift[i].Y=a[k+1]-a[1];
            }
            return true;
        }
        public Vector3 Position(int i)=>starts[i]+drift[i];
        public Vector3 Euler(int i){
            if(Available==0)return Vector3.Zero;
            var a=feeds[i].Values;
            int k=Frame*8;
            return new Vector3(-a[k+6],a[k+7],-a[k+5]);
        }
        public float Climb(int i)=>Available==0?0:feeds[i].Values[Frame*8+2];
        public void Dispose(){foreach(var feed in feeds)feed.Dispose();}
    }
}

using System;
using System.IO;
using System.Numerics;
using Spuas.Lab;

namespace Spuas.Scenarios
{
    // Only index synchronized frames. Seeking the preview never changes the underlying samples.
    public sealed class FlightLog
    {
        public readonly struct Sample
        {
            public readonly float AboveCell, Speed, Climb, Charge, Nearest;
            public readonly int Peer;
            internal Sample(float height,float speed,float climb,float charge,float nearest,int peer)
            {
                AboveCell=height;Speed=speed;Climb=climb;Charge=charge;Nearest=nearest;Peer=peer;
            }
        }

        readonly ScenarioFlight flight;
        readonly Layout layout;
        readonly Sample[,] rows;
        readonly Vector3[] positions;
        int cached;
        public int Count=>positions.Length;
        public FlightLog(ScenarioFlight flight,Layout layout)
        {
            this.flight=flight;this.layout=layout;
            positions=new Vector3[layout.Count];
            rows=new Sample[F450Stream.Count,layout.Count];
        }

        public Sample Read(int frame,int vehicle)
        {
            if(frame<0||frame>=flight.Available)throw new ArgumentOutOfRangeException(nameof(frame));
            while(cached<=frame){
                int k=cached*8;
                for(int i=0;i<Count;i++)positions[i]=flight.PositionAt(i,cached);
                for(int i=0;i<Count;i++){
                    int peer=-1;
                    float nearest=float.NaN;
                    for(int j=0;j<Count;j++){
                        if(i==j)continue;
                        float distance=Vector3.Distance(positions[i],positions[j]);
                        if(peer<0||distance<nearest){peer=j;nearest=distance;}
                    }
                    var feed=flight.Feed(i);
                    var v=feed.Values;
                    var speed=new Vector3(v[k+3],v[k+4],v[k+2]).Length();
                    rows[cached,i]=new Sample(v[k+1]-v[1]+layout[i].Height,speed,v[k+2],
                        flight.ChargeAt(i,cached),nearest,peer);
                }
                cached++;
            }
            return rows[frame,vehicle];
        }

        public void Export(TextWriter output)
        {
            if(flight.Available==0)throw new InvalidOperationException("No common frames");
            output.WriteLine("time_s,vehicle,profile,lat_deg,lon_deg,elevation_m,height_above_start_cell_m,speed_3d_m_s,climb_m_s,charge_pct,used_wh,nearest_vehicle,nearest_m,roll_deg,pitch_deg,heading_deg,gear_contact");
            for(int f=0;f<=flight.Frame;f++){
                for(int i=0;i<Count;i++){
                    var s=Read(f,i);
                    var b=flight.Feed(i);
                    var v=b.Values;
                    int k=f*8;
                    string pair=s.Peer<0?",":FormattableString.Invariant($"D{s.Peer+1},{s.Nearest:R}");
                    output.WriteLine(FormattableString.Invariant($"{f*.02:F2},D{i+1},{layout[i].Profile},{b.Latitude[f]:R},{b.Longitude[f]:R},{v[k+1]:R},{s.AboveCell:R},{s.Speed:R},{s.Climb:R},{s.Charge:R},{b.UsedWh[f]:R},{pair},{v[k+5]:R},{v[k+6]:R},{v[k+7]:R},{(b.Contact[f]?1:0)}"));
                }
            }
        }
    }
}

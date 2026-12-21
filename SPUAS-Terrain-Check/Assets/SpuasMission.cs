using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Spuas.Import
{
    public sealed class Waypoint
    {
        public readonly int Index, Frame;
        public readonly bool Current, AutoContinue;
        public readonly double P1, P2, P3, P4, Latitude, Longitude, Altitude;
        public string Reference => Frame == 0 ? "MSL" : Frame == 3 ? "Home" : "Terrain";

        internal Waypoint(string[] fields, int index)
        {
            if (fields.Length != 12) throw new FormatException("Expected 12 tab-separated fields");
            int Integer(int col)
            {
                if (!int.TryParse(fields[col], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                    throw new FormatException($"Invalid integer in column {col+1}");
                return value;
            }
            bool Flag(int col)
            {
                int value = Integer(col);
                if (value > 1) throw new FormatException($"Expected 0 or 1 in column {col+1}");
                return value == 1;
            }
            double Number(int col)
            {
                if (!double.TryParse(fields[col], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    || double.IsNaN(value) || double.IsInfinity(value))
                    throw new FormatException($"Expected a finite number in column {col+1}");
                return value;
            }
            Index = Integer(0);
            if (Index != index) throw new FormatException($"Expected index {index}");
            Current = Flag(1);
            Frame = Integer(2);
            if (Frame != 0 && Frame != 3 && Frame != 10)
                throw new FormatException($"Unsupported frame {Frame}. Supported frames are 0, 3 and 10");
            int command = Integer(3);
            if (command != 16) throw new FormatException($"Unsupported command {command}. Only waypoint 16 is supported");
            P1 = Number(4); P2 = Number(5); P3 = Number(6); P4 = Number(7);
            Latitude = Number(8); Longitude = Number(9); Altitude = Number(10);
            if (Math.Abs(Latitude)>90 || Math.Abs(Longitude)>180)
                throw new FormatException("Coordinates outside latitude or longitude range");
            AutoContinue = Flag(11);
        }
    }

    public static class Mission
    {
        public static Waypoint[] Load(string path)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 4*1024*1024) throw new InvalidDataException("Preview limit is 4 MiB");
            using var reader = new StreamReader(stream, new UTF8Encoding(false,true), true);
            return Parse(reader);
        }

        public static Waypoint[] Parse(TextReader reader)
        {
            if (reader.ReadLine()?.TrimStart('\uFEFF').Trim() != "QGC WPL 110")
                throw new FormatException("Line 1 requires QGC WPL 110");
            var points = new List<Waypoint>();
            int line = 1;
            bool current = false;
            string row;
            while ((row=reader.ReadLine()) != null)
            {
                line++;
                if (string.IsNullOrWhiteSpace(row)) continue;
                try
                {
                    var point = new Waypoint(row.Split('\t'), points.Count);
                    if (point.Current && current) throw new FormatException("Multiple current waypoints");
                    current |= point.Current;
                    points.Add(point);
                }
                catch (FormatException e) { throw new FormatException($"Line {line}: {e.Message}",e); }
            }
            if (points.Count == 0) throw new FormatException("No waypoints found");
            return points.ToArray();
        }
    }
}

namespace Spuas.Import
{
    // Presentation time only. No flight controller, terrain clearance or speed model.
    public sealed class RoutePreview
    {
        public const int SecondsPerLeg=5;
        public readonly System.Numerics.Vector3[] Positions;
        public float Duration=>(Positions.Length-1)*SecondsPerLeg;

        public RoutePreview(Waypoint[] points,int width,int height,double west,double south,
            double step,double[] elevations,double? homeMsl=null)
        {
            if(points.Length==0 || points.Length>2048)
                throw new FormatException("3D preview supports 1 to 2048 points.");
            Positions=new System.Numerics.Vector3[points.Length];
            double east=111195*Math.Cos((south+height*step/2)*Math.PI/180);
            foreach(var w in points){
                double x=(w.Longitude-west)/step,z=(w.Latitude-south)/step;
                if(x<0||x>=width||z<0||z>=height)
                    throw new FormatException($"Waypoint {w.Index} is outside the Luxembourg grid.");
                double ground=elevations[(height-1-(int)z)*width+(int)x];
                if(double.IsNaN(ground)||double.IsInfinity(ground))throw new FormatException($"Waypoint {w.Index} has no terrain data.");
                double reference=w.Frame==0?0:w.Frame==10?ground:
                    homeMsl??throw new FormatException("Set home elevation in metres MSL for home-relative points.");
                double altitude=reference+w.Altitude;
                if(!(altitude>=-1000 && altitude<=30000))
                    throw new FormatException($"Waypoint {w.Index} is outside the preview altitude range.");
                Positions[w.Index]=new System.Numerics.Vector3((float)((x-width*.5)*step*east),
                    (float)altitude,(float)((z-height*.5)*step*111195));
            }
        }

        public System.Numerics.Vector3 At(float seconds)
        {
            float progress=Math.Max(0,Math.Min(Duration,seconds))/SecondsPerLeg;
            int i=(int)progress;
            return System.Numerics.Vector3.Lerp(Positions[i],Positions[Math.Min(i+1,Positions.Length-1)],progress-i);
        }
    }
}

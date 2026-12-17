using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Numerics;
using Spuas.PhysicsSamples;

namespace Spuas.Scenarios
{
    public sealed class Layout
    {
        public readonly struct Entry
        {
            public readonly int Cell;
            public readonly float Height, Percent;
            public Entry(int cell,float height,float percent) { Cell=cell; Height=height; Percent=percent; }
        }

        readonly List<Entry> entries=new List<Entry>();
        readonly double[] elevations;
        readonly string terrain;
        public int Count => entries.Count;
        public Entry this[int i] => entries[i];
        public Layout(string fingerprint,double[] grid) { terrain=fingerprint; elevations=grid; }
        public int Find(int cell) => entries.FindIndex(e=>e.Cell==cell);
        public void Put(int index,Entry e)
        {
            if(index<0 || index>Count || index>=256) throw new ArgumentException("Preview supports up to 256 objects.");
            if(e.Cell<0 || e.Cell>=elevations.Length || !double.IsFinite(elevations[e.Cell]))
                throw new ArgumentException("Select a cell with elevation data.");
            int occupied=Find(e.Cell);
            if(occupied>=0 && occupied!=index) throw new ArgumentException("This cell is occupied.");
            if(!(e.Height>=0 && e.Height<=1000 && e.Percent>=0 && e.Percent<=100))
                throw new ArgumentException("Use a height of 0–1000 m and charge of 0–100%.");
            if(index==Count)entries.Add(e); else entries[index]=e;
        }
        public void Remove(int index) => entries.RemoveAt(index);
        public static Vector3 CellPosition(int cell,int width,int height,double degrees,double south,double elevation)
        {
            double metres=degrees*111195;
            double latitude=south+height*degrees/2;
            return new Vector3((float)((cell%width+.5-width*.5)*metres*Math.Cos(latitude*Math.PI/180)),
                (float)elevation,(float)((height*.5-cell/width-.5)*metres));
        }
        public SampleFleet Preview(Func<int,Vector3> ground)
        {
            var fleet=new SampleFleet(Count);
            for(int i=0;i<Count;i++){
                var e=entries[i];
                fleet.Initialize(i,ground(e.Cell)+Vector3.UnitY*e.Height,e.Percent);
            }
            return fleet;
        }
        public string Encode()
        {
            var output=new StringWriter(CultureInfo.InvariantCulture);
            output.WriteLine("SPUAS-SCENARIO,1,"+terrain);
            output.WriteLine("cell,height_m,charge_pct");
            foreach(var e in entries)output.WriteLine("{0},{1:G9},{2:G9}",e.Cell,e.Height,e.Percent);
            return output.ToString();
        }
        public Layout Decode(string text)
        {
            using var input=new StringReader(text);
            if(input.ReadLine()!="SPUAS-SCENARIO,1,"+terrain || input.ReadLine()!="cell,height_m,charge_pct")
                throw new FormatException("Scenario version, terrain or header mismatch.");
            var candidate=new Layout(terrain,elevations);
            string line;
            while((line=input.ReadLine())!=null){
                var f=line.Split(',');
                if(f.Length!=3 || !int.TryParse(f[0],NumberStyles.None,CultureInfo.InvariantCulture,out var cell)
                    || !float.TryParse(f[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var height)
                    || !float.TryParse(f[2],NumberStyles.Float,CultureInfo.InvariantCulture,out var percent))
                    throw new FormatException($"Invalid scenario row {candidate.Count+3}.");
                candidate.Put(candidate.Count,new Entry(cell,height,percent));
            }
            return candidate;
        }
    }
}

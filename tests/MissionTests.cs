using System;
using System.IO;
using Spuas.Import;

static class MissionTests
{
    public static void Run(Action<bool,string> check)
    {
        string path="examples/preview-mission.txt";
        var demo=Mission.Load(path);
        check(demo.Length==4 && demo[0].Current && demo[3].AutoContinue,"mission file and flags");
        check(demo[0].Reference=="MSL" && demo[1].Reference=="Home" && demo[1].Altitude==20,"altitude references");
        check(demo[0].Latitude==49.82083333 && demo[0].Longitude==6.1125,"coordinate order");
        const string header="QGC WPL 110\r\n";
        const string row="0\t1\t10\t16\t1\t2\t3\t4\t-45.5\t120.25\t-5\t0";
        Waypoint[] Read(string s)=>Mission.Parse(new StringReader(s));
        var first=Read("\uFEFF"+header+row+"\r\n")[0];
        check(first.Reference=="Terrain" && first.P4==4 && !first.AutoContinue,"BOM, CRLF, parameters and terrain frame");
        void Bad(string text,string expected)
        {
            try { Read(text); }
            catch(FormatException e) {check(e.Message.Contains(expected),"mission rejection "+expected);return;}
            throw new Exception("Accepted invalid mission: "+expected);
        }
        Bad("QGC WPL 120\n"+row,"Line 1");
        Bad(header,"No waypoints");
        Bad(header+row.Replace('\t',' '),"12 tab-separated");
        Bad(header+row+"\n"+row,"Expected index 1");
        Bad(header+row+"\n1"+row.Substring(1),"Multiple current");
        Bad(header+row.Replace("10","2"),"Unsupported frame");
        Bad(header+row.Replace("16","22"),"Unsupported command");
        Bad(header+row.Replace("-45.5","91"),"Coordinates");
        Bad(header+row.Replace("120.25","-181"),"Coordinates");
        Bad(header+row.Replace("-45.5","NaN"),"finite number");
        Bad(header+row.Replace("-45.5","1,25"),"finite number");
        Bad(header+row.Substring(0,row.Length-1)+"2","column 12");
    }
}

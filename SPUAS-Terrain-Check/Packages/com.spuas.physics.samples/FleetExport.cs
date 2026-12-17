using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Security.Cryptography;

namespace Spuas.PhysicsSamples
{
    public sealed class FleetExport
    {
        const string Header = "time_s,vehicle,x_m,y_m,z_m,qx,qy,qz,qw,v_east_mps,v_up_mps,v_north_mps,speed_mps,battery_est_pct,nearest_view_m,agl_m,map_clearance_m,altimeter_local_m";
        static readonly string[] Keys = Header.Split(',');
        readonly double[,] rows;
        public int Count { get; private set; }
        public FleetExport(int samples) { rows = new double[checked(samples*4), Keys.Length]; }

        public void Add(int drone, double t, double x, double y, double z,
            double qx, double qy, double qz, double qw, double east, double up, double north,
            double speed, double battery, double nearest, double agl, double clearance, double altitude)
        {
            int r = Count;
            if (r >= rows.GetLength(0) || drone != r%4 || !(t >= 0) ||
                (r>0 && (drone==0 ? t<=rows[r-1,0] : t!=rows[r-1,0])))
                throw new InvalidDataException("Unexpected fleet sample order");
            rows[r,0]=t; rows[r,1]=drone+1;
            rows[r,2]=x; rows[r,3]=y; rows[r,4]=z;
            rows[r,5]=qx; rows[r,6]=qy; rows[r,7]=qz; rows[r,8]=qw;
            rows[r,9]=east; rows[r,10]=up; rows[r,11]=north; rows[r,12]=speed;
            rows[r,13]=battery; rows[r,14]=nearest; rows[r,15]=agl; rows[r,16]=clearance; rows[r,17]=altitude;
            for (int k=0;k<Keys.Length;k++)
                if (double.IsNaN(rows[r,k]) || double.IsInfinity(rows[r,k]))
                    throw new InvalidDataException("Invalid " + Keys[k]);
            Count++;
        }

        public string Digest()
        {
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            for(int r=0;r<Count;r++)
                for(int k=0;k<Keys.Length;k++) writer.Write(rows[r,k]);
            writer.Flush();
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-","").ToLowerInvariant();
        }

        public string Save(string parent)
        {
            if (Count==0 || Count!=rows.GetLength(0)) throw new InvalidDataException("Incomplete fleet");
            string target=Path.Combine(parent,"fleet-"+Guid.NewGuid().ToString("N"));
            string stage=target+".partial";
            Directory.CreateDirectory(stage);
            try
            {
                using (var csv=new StreamWriter(Path.Combine(stage,"telemetry.csv"),false,new UTF8Encoding(false)))
                using (var json=new StreamWriter(Path.Combine(stage,"telemetry.json"),false,new UTF8Encoding(false)))
                {
                    csv.WriteLine(Header);
                    json.WriteLine("{\"schema\":\"spuas.fleet.v1\",\"samples\":[");
                    for(int r=0;r<Count;r++){
                        if(r>0) json.WriteLine(",");
                        json.Write("{");
                        for(int k=0;k<Keys.Length;k++){
                            string v=rows[r,k].ToString("G17",CultureInfo.InvariantCulture);
                            if(k>0){csv.Write(",");json.Write(",");}
                            csv.Write(v);
                            json.Write("\""+Keys[k]+"\":"+v);
                        }
                        csv.WriteLine();
                        json.Write("}");
                    }
                    json.WriteLine("]}");
                }
                Directory.Move(stage,target);
                return target;
            }
            catch { if(Directory.Exists(stage)) Directory.Delete(stage,true); throw; }
        }
    }
}

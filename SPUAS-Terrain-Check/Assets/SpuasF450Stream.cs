using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
using System;
namespace Spuas.Lab
{
    public sealed class F450Stream : IDisposable
    {
        public const int Count=1476;
        public readonly float[] Values=new float[Count*8];
        internal readonly double[] Latitude,Longitude;
        internal readonly float[] UsedWh;
        internal readonly bool[] Contact;
        readonly string arguments="";
        readonly double lat,lon,elevation;
        bool Geographic=>Latitude!=null;
        public F450Stream(){}
        internal F450Stream(double latitude,double longitude,double terrain,double altitude,Spuas.Scenarios.FlightProfile profile){
            lat=latitude;lon=longitude;elevation=altitude;
            Latitude=new double[Count];Longitude=new double[Count];UsedWh=new float[Count];Contact=new bool[Count];
            arguments=FormattableString.Invariant($" {latitude:R} {longitude:R} {terrain:R} {altitude:R} {profile}");
        }
        public int Received {get;private set;}
        public bool Complete {get;private set;}
        readonly ConcurrentQueue<string> queue=new ConcurrentQueue<string>();
        Process process;
        volatile bool eof;
        volatile string detail="";
        readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
        public void Start(string python)
        {
            if(!File.Exists(python))throw new FileNotFoundException("Missing JSBSim environment: "+python);
            var p=new Process();
            p.StartInfo=new System.Diagnostics.ProcessStartInfo(python,"-I -u -"+arguments){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
                RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()};
            p.OutputDataReceived+=(sender,e)=>{if(e.Data==null)eof=true;else queue.Enqueue(e.Data);};
            p.ErrorDataReceived+=(sender,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))detail=e.Data;};
            if(!p.Start())throw new IOException("Unable to start Python");
            process=p; watch.Start();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            using(var input=p.StandardInput)input.Write(Header+(Geographic?Placed:Stock));
        }
        public void Accept(string line)
        {
            var parts=line.Split(',');
            if(parts.Length!=(Geographic?12:8)||Received>=Count)throw new FormatException("Unexpected frame size or count");
            int k=Received*8;
            for(int j=0;j<8;j++){
                float v=float.Parse(parts[j],NumberStyles.Float,CultureInfo.InvariantCulture);
                if(float.IsNaN(v)||float.IsInfinity(v))throw new FormatException("Nonfinite telemetry");
                Values[k+j]=v;
            }
            if(Math.Abs(Values[k]-((Geographic?0:.5)+.02*Received))>.0001)
                throw new FormatException("Missing or out-of-order frame "+Received);
            if(Geographic){
                double Read(int i)=>double.Parse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture);
                double y=Read(8),x=Read(9),wh=Read(10);
                if(!(Math.Abs(y)<=90&&Math.Abs(x)<=180&&wh>=0&&wh<=float.MaxValue)
                    ||(Received>0&&(float)wh<UsedWh[Received-1]))
                    throw new FormatException("Invalid geographic telemetry or energy");
                if(Received==0&&(Math.Abs(y-lat)>1e-7||Math.Abs(x-lon)>1e-7||
                    Math.Abs(Values[k+1]-elevation)>.01||wh!=0))
                    throw new FormatException("JSBSim start differs from layout");
                if(parts[11]!="0"&&parts[11]!="1")throw new FormatException("Invalid gear contact");
                Contact[Received]=parts[11]=="1";
                Latitude[Received]=y;Longitude[Received]=x;UsedWh[Received]=(float)wh;
            }
            Received++;
        }
        public void Poll()
        {
            if(Complete)return;
            while(queue.TryDequeue(out var line)){Accept(line);watch.Restart();}
            if(eof && process.HasExited && queue.IsEmpty)
            {
                if(process.ExitCode!=0||Received!=Count)
                    throw new IOException($"Python exit {process.ExitCode}, {Received}/{Count} samples. "+detail);
                Complete=true;
            }
            else if(watch.Elapsed.TotalSeconds>15)throw new TimeoutException("No telemetry for 15 seconds. "+detail);
        }
        public void Dispose()
        {
            var p=process; process=null;
            if(p==null)return;
            try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}
            finally{p.Dispose();}
        }
        const string Header=@"import os, sys, math, time, tempfile
from pathlib import Path
# Keep JSBSim's native console messages out of the telemetry channel.
pipe=os.fdopen(os.dup(1),'w',buffering=1)
os.dup2(2,1)
os.environ['JSBSIM_DEBUG']='0'
import jsbsim
if jsbsim.__version__!='1.3.1':
    raise RuntimeError('Expected JSBSim 1.3.1')
with tempfile.TemporaryDirectory(prefix='spuas4c-') as folder:
    sim=jsbsim.FGFDMExec(None)
    sim.set_debug_level(0)
    sim.set_output_path(folder)
";
        const string Placed=@"    lat,lon,ground,altitude=map(float,sys.argv[1:5])
    profile=sys.argv[5]
    if not sim.load_model('F450'): raise RuntimeError('F450 model missing')
    sim.disable_output()
    sim.set_dt(.002)
    sim['ic/terrain-elevation-ft']=ground/.3048
    sim['ic/h-sl-ft']=altitude/.3048
    sim['ic/lat-geod-deg']=lat
    sim['ic/long-gc-deg']=lon
    sim['ic/psi-true-deg']=90
    if not sim.run_ic(): raise RuntimeError('Geographic initialization failed')
    sim['fcs/ScasEngage']=1
    landed=False
    # Simulation-only vertical profiles, referenced to the starting terrain cell.
    def command():
        if profile=='Climb': return .49
        t=sim.get_sim_time()
        height=sim['position/h-sl-meters']-ground
        target=altitude-ground
        if profile=='Takeoff': target=min(10,t*2)
        if profile=='Land': target=max(-.4,target-t*2)
        climb=-sim['velocities/v-down-fps']*.3048
        return max(0,min(.65,.413+.055*(target-height)-.06*climb))
    engines=['propulsion/engine'+suffix+'/power-hp' for suffix in ('','[1]','[2]','[3]')]
    used=0
    start=time.monotonic()
    for frame in range(1476):
        if frame:
            time.sleep(max(0,start+frame*.02-time.monotonic()))
            for _ in range(10):
                if profile=='Land' and sim['gear/wow']: landed=True
                sim['fcs/throttle-cmd-norm']=0 if landed else command()
                if not sim.run(): raise RuntimeError('F450 stopped early')
                for key in engines:
                    hp=sim[key]
                    if not math.isfinite(hp): raise ValueError('Invalid motor power')
                    used+=max(0,hp)*745.699872*.002/3600
        row=[sim.get_sim_time(),sim['position/h-sl-meters'],-sim['velocities/v-down-fps']*.3048,
             sim['velocities/v-north-fps']*.3048,sim['velocities/v-east-fps']*.3048]
        row.extend(math.degrees(sim['attitude/'+key+'-rad']) for key in ('phi','theta','psi'))
        row.extend([sim['position/lat-geod-deg'],sim['position/long-gc-deg'],used,int(sim['gear/wow'])])
        print(','.join(map(str,row)),file=pipe,flush=True)
    del sim
";
        const string Stock=@"    scenario=Path(jsbsim.get_default_root_dir())/'scripts/Test_F450_Launch.xml'
    if not sim.load_script(str(scenario)): raise RuntimeError('F450 scenario missing')
    sim.disable_output()
    if not sim.run_ic(): raise RuntimeError('Initial conditions failed')
    start=time.monotonic()
    for n in range(1,15001):
        if n%10==1:
            time.sleep(max(0,start+(n+9)*.002-time.monotonic()))
        if not sim.run() and n<15000: raise RuntimeError('Simulation stopped early')
        if n<250 or n%10: continue
        t=sim.get_sim_time()
        row=[t,sim['position/h-agl-ft']*.3048,-sim['velocities/v-down-fps']*.3048,
             sim['velocities/v-north-fps']*.3048,sim['velocities/v-east-fps']*.3048]
        row.extend(math.degrees(sim['attitude/'+key+'-rad']) for key in ('phi','theta','psi'))
        if not all(map(math.isfinite,row)) or abs(t-n*.002)>1e-6:
            raise ValueError('Invalid sample')
        print(','.join(map(str,row)),file=pipe,flush=True)
    del sim
";
    }
}

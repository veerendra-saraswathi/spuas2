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
            p.StartInfo=new System.Diagnostics.ProcessStartInfo(python,"-I -u -"){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
                RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()};
            p.OutputDataReceived+=(sender,e)=>{if(e.Data==null)eof=true;else queue.Enqueue(e.Data);};
            p.ErrorDataReceived+=(sender,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))detail=e.Data;};
            if(!p.Start())throw new IOException("Unable to start Python");
            process=p; watch.Start();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            using(var input=p.StandardInput)input.Write(Script);
        }
        public void Accept(string line)
        {
            var parts=line.Split(',');
            if(parts.Length!=8||Received>=Count)throw new FormatException("Unexpected frame size or count");
            int k=Received*8;
            for(int j=0;j<8;j++){
                float v=float.Parse(parts[j],NumberStyles.Float,CultureInfo.InvariantCulture);
                if(float.IsNaN(v)||float.IsInfinity(v))throw new FormatException("Nonfinite telemetry");
                Values[k+j]=v;
            }
            if(Math.Abs(Values[k]-(.5+.02*Received))>.0001)
                throw new FormatException("Missing or out-of-order frame "+Received);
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
        const string Script=@"import os, sys, math, time, tempfile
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
    scenario=Path(jsbsim.get_default_root_dir())/'scripts/Test_F450_Launch.xml'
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

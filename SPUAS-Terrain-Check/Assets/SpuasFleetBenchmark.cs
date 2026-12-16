using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4f. Mac benchmark using the existing P4d terrain grid.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif


namespace Spuas.Lab
{
    public sealed class SpuasFleetBenchmark : MonoBehaviour
    {
        const int Layer=30;
        const string Key="Spuas.P4f.launch";
        FleetSweep fleet;
        readonly Transform[] craft=new Transform[16];
        readonly Transform[][] rotors=new Transform[16][];
        readonly LineRenderer[] tracks=new LineRenderer[16],vertical=new LineRenderer[16];
        readonly Color[] colors=new Color[16];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();
        readonly string[] summary={"Waiting","Waiting","Waiting"};
        readonly System.Collections.Generic.List<double> intervals=new System.Collections.Generic.List<double>();
        string grid,python,file,status="Preparing";
        int stage,n,frames,rendered,lastFrame;
        double lastRender,nextReport,unityCpu0,unityCpu,peakRss;
        bool active,cancelled,measuring;
        float nextStart;
        Scene lab;
        Process editor;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Benchmark 4-8-16")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4f | Stop Play Mode before starting the lab."); return; }
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged-=Changed;
            EditorApplication.playModeStateChanged+=Changed;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Key);
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false)) return;
            SessionState.EraseBool(Key);
            var scene=SceneManager.CreateScene("SPUAS P4f "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS fleet");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasFleetBenchmark>();
        }
#endif
        GameObject Node(string label,Transform parent,Vector3 p)
        {
            var go=new GameObject(label);
            SceneManager.MoveGameObjectToScene(go,lab);
            go.layer=Layer;
            go.transform.SetParent(parent,false);
            go.transform.localPosition=p;
            return go;
        }
        Material Paint(string hex)
        {
            var shader=Shader.Find("Unlit/Color") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader) throw new InvalidOperationException("No unlit shader available");
            var mat=new Material(shader);
            ColorUtility.TryParseHtmlString("#"+hex,out Color c);
            mat.color=c; materials.Add(mat); return mat;
        }
        Transform Part(Transform parent,Vector3 p,Vector3 size,Material mat,PrimitiveType type=PrimitiveType.Cube)
        {
            var go=GameObject.CreatePrimitive(type);
            go.GetComponent<Collider>().enabled=false;
            SceneManager.MoveGameObjectToScene(go,lab);
            go.layer=Layer; go.transform.SetParent(parent,false);
            go.transform.localPosition=p; go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=mat;
            return go.transform;
        }

        void MakeCraft(int j)
        {
            var blades=rotors[j]=new Transform[4];
            var drone=craft[j]=Node("UAV 0"+(j+1),transform,Vector3.zero).transform;
            var dark=Paint("294559"); var light=Paint("DBF1FC"); var cyan=Paint(j==0?"3CDAD0":"FFB556"); var gold=Paint("FFFFFF");cyan.color=colors[j];
            Part(drone,Vector3.zero,new Vector3(.47f,.24f,.63f),dark);
            Part(drone,Vector3.up*.13f,new Vector3(.43f,.08f,.58f),cyan);
            Part(drone,new Vector3(0,0,.32f),new Vector3(.24f,.065f,.025f),gold);
            int k=0;
            for(int x=-1;x<=1;x+=2)
            {
                Part(drone,new Vector3(x*.19f,-.15f,0),new Vector3(.05f,.10f,.5f),light);
                for(int z=-1;z<=1;z+=2)
                {
                    var hub=new Vector3(x*.51f,0,z*.51f);
                    Part(drone,hub*.5f,new Vector3(.075f,.07f,hub.magnitude),light).localRotation=Quaternion.LookRotation(hub);
                    Part(drone,hub,new Vector3(.14f,.09f,.14f),dark,PrimitiveType.Cylinder);
                    blades[k++]=Part(drone,hub+Vector3.up*.11f,new Vector3(.72f,.02f,.062f),z>0?cyan:light);
                }
            }

            tracks[j]=Line(colors[j]);vertical[j]=Line(colors[j]);
        }
        void Start()
        {
            lab=gameObject.scene;
            try{
                grid=Path.Combine(Application.dataPath,"Editor","Luxembourg.asc.txt");
                terrain=new LuxembourgDrift(grid);
                BuildMap();
                cam=Node("Terrain camera",transform,Vector3.zero).AddComponent<Camera>();
                cam.clearFlags=CameraClearFlags.SolidColor;cam.depth=100;
                cam.backgroundColor=new Color(.24f,.4f,.53f);
                cam.cullingMask=1<<Layer;cam.farClipPlane=10000;cam.nearClipPlane=.1f;


                cam.orthographic=true;cam.orthographicSize=362;
                cam.transform.rotation=Quaternion.Euler(34,12,0);
                cam.transform.position=new Vector3(-60,94,-41)-cam.transform.forward*850-cam.transform.right*90;
                for(int j=0;j<16;j++){
                    colors[j]=Color.HSVToRGB((.48f+j*.618034f)%1,.70f,1);
                    MakeCraft(j); craft[j].localScale=Vector3.one*13;
                    tracks[j].widthMultiplier=2;vertical[j].widthMultiplier=.85f;
                    craft[j].gameObject.SetActive(false);
                }
                editor=Process.GetCurrentProcess();
                Camera.onPostRender+=Capture;
                var home=Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                python=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                var local=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                if(File.Exists(local))python=local;
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs"));
                Directory.CreateDirectory(dir);
                file=Path.Combine(dir,"p4f-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".csv");
                File.WriteAllText(file,"event,workers,matched_steps,total_samples,startup_s,wall_s,rtf,peak_lead_samples,jsb_cpu_pct,jsb_peak_rss_mib,editor_cpu_pct,editor_peak_rss_mib,updates_s,camera_fps,camera_p95_ms,width,height\n");
                Debug.Log("SPUAS P4f | CSV "+file);
                Begin();
            }catch(Exception e){Fail(e);}
        }
        LuxembourgDrift terrain;
        Camera cam;
        Texture2D photo;
        Mesh mesh;
        LineRenderer Line(Color tint)
        {
            var r=Node("Flight path",transform,Vector3.zero).AddComponent<LineRenderer>();
            var mat=Paint("FFFFFF");mat.color=tint;r.sharedMaterial=mat;
            r.useWorldSpace=true;r.positionCount=0;r.numCapVertices=4;return r;
        }
        void BuildMap()
        {
            string file=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","imagery","Luxembourg","Luxembourg-Terra-2022-07-19.png"));
            photo=new Texture2D(2,2,TextureFormat.RGBA32,true);
            if(!photo.LoadImage(File.ReadAllBytes(file))||photo.width!=760||photo.height!=720)
                throw new FormatException("Expected 760 x 720 Luxembourg Terra imagery");
            photo.wrapMode=TextureWrapMode.Clamp;
            var points=new Vector3[81];var uv=new Vector2[81];var tris=new int[384];
            int k=0;
            for(int i=0;i<81;i++){
                int r=i/9,c=i%9;
                points[i]=new Vector3((float)((c-4)*LuxembourgDrift.EastStep),(float)(terrain.height[i]-terrain.height[40]),(float)((4-r)*LuxembourgDrift.NorthStep));
                uv[i]=new Vector2((43.5f+c)/95f,1-(40.5f+r)/90f);
                if(r==8||c==8)continue;
                tris[k++]=i;tris[k++]=i+1;tris[k++]=i+9;
                tris[k++]=i+1;tris[k++]=i+10;tris[k++]=i+9;
            }
            mesh=new Mesh{name="Luxembourg 9 x 9"};
            mesh.vertices=points;mesh.uv=uv;mesh.triangles=tris;mesh.RecalculateNormals();mesh.RecalculateBounds();
            var map=Node("Luxembourg • Terra",transform,Vector3.zero);
            map.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mat=new Material(Shader.Find("Unlit/Texture"));mat.mainTexture=photo;
            materials.Add(mat);map.AddComponent<MeshRenderer>().sharedMaterial=mat;
            Debug.Log("SPUAS P4f | Terrain loaded | 81 vertices | Terra 760x720 | local origin 49.820833 N 6.137500 E");
        }

        void AddPoint(int j,int i)
        {
            var r=tracks[j];
            if(r.positionCount<=i)r.positionCount=i+1;
            r.SetPosition(i,new Vector3((float)(fleet.x[j]+fleet.tracks[j].east),(float)(fleet.baseY[j]+fleet.feeds[j].Values[i*8+1]),(float)(fleet.z[j]+fleet.tracks[j].north)));
        }
        void Display(int j)
        {
            int i=fleet.Matched-1;
            var a=fleet.feeds[j].Values;
            var c=craft[j];
            c.gameObject.SetActive(true);
            c.position=tracks[j].GetPosition(i);
            c.rotation=Quaternion.Euler(-a[i*8+6],a[i*8+7],-a[i*8+5]);
            float angle=a[i*8]*610%360;
            for(int k=0;k<4;k++)rotors[j][k].localRotation=Quaternion.Euler(0,(k==0||k==3?angle:-angle)+k*45,0);
            vertical[j].positionCount=2;
            vertical[j].SetPosition(0,c.position);
            vertical[j].SetPosition(1,c.position-Vector3.up*(float)(c.position.y+terrain.height[40]-terrain.Elevation(c.position.x,c.position.z)));
        }

        void Begin(){
            n=4<<stage;
            frames=rendered=0;lastFrame=-1;lastRender=0;nextReport=5;
            peakRss=unityCpu=unityCpu0=-1;intervals.Clear();
            measuring=false;status="Starting";summary[stage]=status;
            for(int j=0;j<16;j++){
                craft[j].gameObject.SetActive(false);
                tracks[j].positionCount=vertical[j].positionCount=0;
            }
            fleet=new FleetSweep(n,grid,python);active=true;
            Debug.Log($"SPUAS P4f | Waiting for {n} workers");
        }
        void Capture(Camera c){
            if(!active||!measuring||c!=cam||lastFrame==Time.frameCount)return;
            lastFrame=Time.frameCount;rendered++;
            double now=fleet.Elapsed;
            if(lastRender>0)intervals.Add(1000*(now-lastRender));
            lastRender=now;
        }
        void ResourcesNow(){
            try{
                editor.Refresh();
                var rss=editor.WorkingSet64;
                if(rss>0)peakRss=Math.Max(peakRss,rss/1048576d);
            }catch(Exception){peakRss=-1;}
            try{
                var cpu=editor.TotalProcessorTime.TotalSeconds;
                if(unityCpu0<0)unityCpu0=cpu;
                if(cpu>unityCpu0)unityCpu=100*(cpu-unityCpu0)/Math.Max(.001,fleet.Elapsed);
            }catch(Exception){unityCpu=-1;}
        }
        string F(double v)=>v<0?"":v.ToString("F3",CultureInfo.InvariantCulture);
        void Report(string ev){
            int total=0;foreach(var f in fleet.feeds)total+=f.Received;
            double sec=Math.Max(.001,fleet.Elapsed),p95=-1;
            if(intervals.Count>0){
                var sorted=intervals.ToArray();Array.Sort(sorted);
                p95=sorted[(int)Math.Ceiling(sorted.Length*.95)-1];
            }
            var row=string.Join(",",ev,n,fleet.Matched,total,F(fleet.Startup),F(sec),
                F(ev=="complete"?30/sec:-1),fleet.Lead,F(fleet.CPU),F(fleet.PeakRss),
                F(unityCpu),F(peakRss),F(frames/sec),F(rendered==0?-1:rendered/sec),F(p95),cam.pixelWidth,cam.pixelHeight);
            File.AppendAllText(file,row+Environment.NewLine);
            Debug.Log("SPUAS P4f | "+row);
        }
        void Update(){
            if(cancelled||stage>=3)return;
            try{
                if(!active){if(Time.realtimeSinceStartup>=nextStart)Begin();return;}
                int before=fleet.Matched;
                fleet.Poll(AddPoint);
                if(!fleet.Running)return;
                if(!measuring){
                    measuring=true;status="Running";ResourcesNow();
                    Debug.Log($"SPUAS P4f | {n} workers ready | startup {fleet.Startup:F2} s");
                }
                frames++;
                if(before!=fleet.Matched)for(int j=0;j<n;j++)Display(j);
                if(frames%20==0||fleet.Done)ResourcesNow();
                if(fleet.Done){
                    measuring=false;
                    for(int j=0;j<n;j++)
                        if(fleet.tracks[j].count!=1476||Math.Abs(fleet.tracks[j].travel-152.311)>.01)
                            throw new InvalidDataException("Unexpected stock trajectory "+j);
                    Report("complete");
                    summary[stage]=string.Format("{0:F2}s    {1}    {2:F0} MiB",fleet.Elapsed,rendered>0?(rendered/fleet.Elapsed).ToString("F1")+" fps":"n/a",fleet.PeakRss);
                    active=false;fleet.Dispose();stage++;
                    nextStart=Time.realtimeSinceStartup+2;
                    status=stage==3?"Complete":"Next stage";
                    if(stage==3)Debug.Log("SPUAS P4f | Telemetry PASS | 3 stages | 41328 samples");
                }else if(fleet.Elapsed>=nextReport){Report("progress");nextReport=fleet.Elapsed+5;}
            }catch(Exception e){Fail(e);}
        }
        void Stop(string reason){
            cancelled=true;status=reason;
            if(active){
                active=false;
                try{Report(reason);}catch(Exception e){Debug.LogWarning(e.Message);}
                finally{fleet.Dispose();}
            }
        }
        void Fail(Exception e){Stop("error");Debug.LogError("SPUAS P4f | "+e.Message);}
        void OnDisable(){Camera.onPostRender-=Capture;if(active)Stop("disabled");}
        void OnDestroy(){
            fleet?.Dispose();editor?.Dispose();
            if(mesh)Destroy(mesh);if(photo)Destroy(photo);
            foreach(var m in materials)if(m)Destroy(m);
        }
        void OnGUI(){
            var old=GUI.matrix;var color=GUI.color;
            float sc=Mathf.Max(.01f,Mathf.Min(Screen.width/1100f,Screen.height/640f));
            GUI.matrix=Matrix4x4.Scale(new Vector3(sc,sc,1));
            var label=new GUIStyle(GUI.skin.label){fontSize=16};label.normal.textColor=Color.white;
            void Txt(float y,string t)=>GUI.Label(new Rect(30,y,330,26),t,label);
            GUI.color=new Color(.04f,.08f,.14f,.97f);
            GUI.DrawTexture(new Rect(14,14,336,554),Texture2D.whiteTexture);GUI.color=Color.white;
            Txt(28,"SPUAS2    /    Fleet benchmark");
            Txt(64,$"{n} aircraft     •     {status}");
            if(fleet!=null){
                Txt(100,$"Matched     {fleet.Matched} / 1476");
                Txt(130,$"Peak lead   {fleet.Lead} samples");
                Txt(160,$"JSBSim CPU   {fleet.CPU:F1}%");
                Txt(190,$"Workers peak RSS   {fleet.PeakRss:F1} MiB");
                Txt(220,rendered>0?$"Camera   {rendered/Math.Max(.001,fleet.Elapsed):F1} fps":"Camera   waiting for frames");
            }
            GUI.color=new Color(.33f,.92f,.83f);
            Txt(269,"Fleet     Wall time / camera / workers");
            GUI.color=Color.white;
            for(int i=0;i<3;i++)Txt(307+i*34,$"{4<<i,2}         {summary[i]}");
            Txt(418,"CPU 100% = one logical core");
            Txt(447,"Identical F450 runs • local offsets");
            Txt(476,"NASA Terra   /   Luxembourg");
            if(!cancelled&&stage<3&&GUI.Button(new Rect(28,514,298,36),"Stop benchmark"))Stop("cancelled");
            GUI.matrix=old;GUI.color=color;
        }
    }
}
namespace Spuas.Lab
{
    public sealed class P4fFeed : IDisposable
    {
        public const int Count=1476;
        public readonly float[] Values=new float[Count*8];
        public bool Ready;
        public double Cpu,Rss;
        public void Go(){process.StandardInput.WriteLine("GO");process.StandardInput.Flush();}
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
            p.StartInfo=new System.Diagnostics.ProcessStartInfo(python,"-I -u -c \"import base64;exec(base64.b64decode(input()))\""){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
                RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()};
            p.OutputDataReceived+=(sender,e)=>{if(e.Data==null)eof=true;else queue.Enqueue(e.Data);};
            p.ErrorDataReceived+=(sender,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))detail=e.Data;};
            if(!p.Start())throw new IOException("Unable to start Python");
            process=p; watch.Start();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            p.StandardInput.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Script)));
            p.StandardInput.Flush();
        }
        public void Accept(string line)
        {
            if(line=="READY"){ Ready=true;return; }
            var parts=line.Split(',');
            if(parts.Length!=10||Received>=Count)throw new FormatException("Unexpected frame size or count");
            int k=Received*8;
            for(int j=0;j<8;j++){
                float v=float.Parse(parts[j],NumberStyles.Float,CultureInfo.InvariantCulture);
                if(float.IsNaN(v)||float.IsInfinity(v))throw new FormatException("Nonfinite telemetry");
                Values[k+j]=v;
            }
            if(Math.Abs(Values[k]-(.5+.02*Received))>.0001)
                throw new FormatException("Missing or out-of-order frame "+Received);
            Cpu=double.Parse(parts[8],CultureInfo.InvariantCulture);
            Rss=double.Parse(parts[9],CultureInfo.InvariantCulture);
            if(!(Cpu>=0&&Rss>0))throw new FormatException("Invalid resource sample");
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
            else if(watch.Elapsed.TotalSeconds>45)throw new TimeoutException("No telemetry for 45 seconds. "+detail);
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
    import ctypes
    libc=ctypes.CDLL('/usr/lib/libSystem.B.dylib')
    task=ctypes.c_uint.in_dll(libc,'mach_task_self_').value
    buf=(ctypes.c_uint64*32)()
    def rss():
        count=ctypes.c_uint(64)
        if libc.task_info(task,20,buf,ctypes.byref(count))!=0: raise RuntimeError('task_info failed')
        return buf[1]/1048576
    print('READY',file=pipe,flush=True)
    if input()!='GO': raise RuntimeError('No start signal')
    cpu0=time.process_time()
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
        row.extend([time.process_time()-cpu0,rss()])
        print(','.join(map(str,row)),file=pipe,flush=True)
    del sim
";
    }
}
namespace Spuas.Lab {
 public sealed class FleetSweep : IDisposable {
    public readonly P4fFeed[] feeds;
    public readonly LuxembourgDrift[] tracks;
    public readonly double[] x,z,baseY;
    public int Matched,Lead;
    public double PeakRss,CpuSeconds,Startup,First;
    public bool Done,Running;
    public readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
    public FleetSweep(int count,string grid,string python){
        feeds=new P4fFeed[count]; tracks=new LuxembourgDrift[count];
        x=new double[count];z=new double[count];baseY=new double[count];
        clock.Start();
        try{
            for(int j=0;j<count;j++){
                tracks[j]=new LuxembourgDrift(grid);
                x[j]=(j%4-1.5)*85;z[j]=(j/4-(count/4-1)*.5)*75;
                baseY[j]=tracks[j].Elevation(x[j],z[j])-tracks[j].height[40];
                feeds[j]=new P4fFeed(); feeds[j].Start(python);
            }
        }catch{Dispose();throw;}
    }
    public void Poll(Action<int,int> draw){
        if(Done)return;
        int low=P4fFeed.Count,high=0;bool ready=true,finished=true;
        double sum=0;CpuSeconds=0;
        foreach(var f in feeds){
            f.Poll(); ready&=f.Ready;finished&=f.Complete;
            low=Math.Min(low,f.Received);high=Math.Max(high,f.Received);
            sum+=f.Rss;CpuSeconds+=f.Cpu;
        }
        if(!Running){
            if(!ready)return;
            Startup=clock.Elapsed.TotalSeconds;clock.Restart();
            foreach(var f in feeds)f.Go();
            Running=true;return;
        }
        if(low>0 && Matched==0)First=clock.Elapsed.TotalSeconds;
        PeakRss=Math.Max(PeakRss,sum);
        Lead=Math.Max(Lead,high-low);
        while(Matched<low){
            int i=Matched;
            for(int j=0;j<feeds.Length;j++){
                if(Math.Abs(feeds[j].Values[i*8]-feeds[0].Values[i*8])>.00001)throw new FormatException("Stream mismatch");
                tracks[j].Push(feeds[j].Values,i);draw?.Invoke(j,i);
            }
            Matched++;
        }
        if(finished&&Matched==P4fFeed.Count){clock.Stop();Done=true;}
    }
    public double Elapsed=>clock.Elapsed.TotalSeconds;
    public double CPU=>100*CpuSeconds/Math.Max(.001,Elapsed);
    public void Dispose(){foreach(var f in feeds)f?.Dispose();}
 }
}

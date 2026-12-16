
using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4c. Read-only telemetry from a local JSBSim subprocess.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    public sealed class SpuasF450Live : MonoBehaviour
    {
        const string Key="Spuas.P4c.launch";
        const int Layer=30;
        const int Count=1476;
        F450Stream stream;
        float[] samples=>stream.Values;
        string status="Starting JSBSim";
        bool stopped;
        float V(int i,int field)=>samples[i*8+field];
        int frame;


        Transform drone;
        readonly Transform[] blades=new Transform[4];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();


        float angle;
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Live JSBSim F450")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4c | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P4c "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS F450");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasF450Live>();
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
        void Start()
        {
            lab=gameObject.scene;
            drone=Node("Attitude preview",transform,Vector3.zero).transform;
            var dark=Paint("294559"); var light=Paint("DBF1FC"); var cyan=Paint("3CDAD0"); var gold=Paint("FFB556");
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
            var cam=Node("Fixed observer",transform,new Vector3(0,2.7f,-4.6f)).AddComponent<Camera>();
            cam.transform.LookAt(new Vector3(-.65f,0,0));
            cam.clearFlags=CameraClearFlags.SolidColor; cam.depth=100;
            cam.backgroundColor=new Color(.04f,.085f,.14f); cam.cullingMask=1<<Layer;
            cam.orthographic=true; cam.orthographicSize=Mathf.Max(1.8f,3.25f/cam.aspect);
            Launch();
        }
        void Launch()
        {
            StopStream();
            stream=new F450Stream();
            status="Starting JSBSim"; stopped=false; frame=0;
            drone.gameObject.SetActive(false);
            try
            {
                var home=Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                var local=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                if(System.IO.File.Exists(local))path=local;
                stream.Start(path);
                Debug.Log("SPUAS P4c | JSBSim 1.3.1 process started | stock F450 | 500 Hz / 50 Hz");
            }
            catch(Exception e){Fail(e);}
        }
        void Fail(Exception e)
        {
            status="Error • see Console"; StopStream();
            Debug.LogError("SPUAS P4c | "+e.Message);
        }
        void StopStream(){stopped=true;stream?.Dispose();}
        void OnDisable(){StopStream();}
        void Update()
        {
            if(stream==null||stopped)return;
            try {
                int previous=stream.Received;
                stream.Poll();
                if(previous!=stream.Received){
                    frame=stream.Received-1;
                    if(previous==0){
                        drone.gameObject.SetActive(true);
                        Debug.Log("SPUAS P4c | First frame received at simulation time 0.50 s");
                    }
                    status="LIVE";
                    drone.rotation=Quaternion.Euler(-V(frame,6),V(frame,7),-V(frame,5));
                    angle=(V(frame,0)*610)%360;
                    for(int i=0;i<4;i++)blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+i*45,0);
                    if(previous<=475 && frame>=475)
                        Debug.Log($"SPUAS P4c | 2–10 s climb {V(475,1)-V(75,1):F3} m");
                }
                if(stream.Complete){
                    status="Complete";
                    Debug.Log($"SPUAS P4c | Stream PASS | {stream.Received}/{Count} | AGL {V(frame,1):F3} m | up {V(frame,2):F3} m/s");
                    StopStream();
                }
            }
            catch(Exception e){Fail(e);}
        }
        void OnGUI()
        {
            if(stream==null)return;
            var old=GUI.matrix; var color=GUI.color;
            float sc=Mathf.Min(Screen.width/920f,Screen.height/540f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(sc,sc,1));
            float w=Screen.width/sc,h=Screen.height/sc;
            var label=new GUIStyle(GUI.skin.label){fontSize=16}; label.normal.textColor=Color.white;
            var title=new GUIStyle(label){fontSize=21,fontStyle=FontStyle.Bold};
            void Txt(float x,float y,string str)=>GUI.Label(new Rect(x,y,530,28),str,label);
            void Box(float x,float y,float width,float height,Color c){
                GUI.color=c;GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);GUI.color=Color.white;
            }
            var panel=new Color(.065f,.135f,.205f);
            var mint=new Color(.23f,.86f,.79f);
            var amber=new Color(1,.73f,.32f);
            Box(14,14,282,355,panel);
            GUI.Label(new Rect(30,24,250,32),"F450   /   JSBSim",title);
            float t=V(frame,0);
            Txt(30,62,$"{status}    {t:F2} / 30.00 s");
            Txt(30,96,$"Altitude AGL       {V(frame,1):F2} m");
            Txt(30,126,$"Climb rate           {V(frame,2):F2} m/s");
            Txt(30,156,$"Ground speed    {Mathf.Sqrt(V(frame,3)*V(frame,3)+V(frame,4)*V(frame,4)):F2} m/s");
            Txt(30,199,$"Roll                     {V(frame,5):F2}°");
            Txt(30,229,$"Pitch                   {V(frame,6):F2}°");
            Txt(30,259,$"Heading             {V(frame,7):F2}°");
            GUI.color=amber;
            if(frame>=475)Txt(30,300,$"2–10 s    /    {V(475,1)-V(75,1):+0.00;-0.00;0.00} m");
            Txt(30,329,$"{stream.Received} / {Count} samples");
            GUI.color=Color.white;
            Txt(316,20,"Attitude only    /    Gold marks the nose");
            Txt(316,46,"Fixed position    •    Illustrative propeller speed");
            Box(14,h-159,w-28,145,panel);
            Txt(30,h-154,"Altitude AGL    /    0–200 m");
            float span=w-68;
            for(int i=0;i<stream.Received;i+=4)Box(34+span*i/(Count-1),h-82-V(i,1)*.22f,span*4/Count+1,2,mint);
            Box(34+span*frame/(Count-1),h-127,2,50,amber);
            Txt(30,h-60,"Local JSBSim    /    500 Hz simulation    •    50 Hz telemetry");
            if(GUI.Button(new Rect(w-300,h-62,118,34),"New run")) Launch();
            if(!stopped && GUI.Button(new Rect(w-170,h-62,120,34),"Stop stream")){StopStream(); status="Stopped";}
            GUI.matrix=old; GUI.color=color;
        }
        void OnDestroy(){StopStream(); foreach(var m in materials)if(m)Destroy(m);}
    }
}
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

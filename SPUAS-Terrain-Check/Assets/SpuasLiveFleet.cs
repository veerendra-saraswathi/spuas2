
using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4e. Read-only telemetry from two local JSBSim subprocesses.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    // Two independent simulator processes use the same stock input. Offsets affect display only.
    public sealed class FleetSession : IDisposable
    {
        public readonly F450Stream[] feeds={new F450Stream(),new F450Stream()};
        public readonly LuxembourgDrift[] tracks=new LuxembourgDrift[2];
        public readonly double[] east0={-65,65},height0=new double[2],clearance=new double[2];
        public int Pairs {get;private set;}
        public int MaxLead {get;private set;}
        public bool Complete=>feeds[0].Complete && feeds[1].Complete && Pairs==F450Stream.Count;
        public FleetSession(string grid){
            for(int j=0;j<2;j++){
                tracks[j]=new LuxembourgDrift(grid);
                height0[j]=tracks[j].Elevation(east0[j],0)-tracks[j].height[40];
            }
        }
        public void Start(string python){
            try { foreach(var f in feeds)f.Start(python); }
            catch { Dispose();throw; }
        }
        public double East(int j)=>east0[j]+tracks[j].east;
        public double Up(int j)=>height0[j]+feeds[j].Values[(Pairs-1)*8+1];
        public void Poll(Action<int,int> point){
            foreach(var f in feeds)f.Poll();
            Consume(point);
        }
        public void Consume(Action<int,int> point){
            MaxLead=Math.Max(MaxLead,Math.Abs(feeds[0].Received-feeds[1].Received));
            int end=Math.Min(feeds[0].Received,feeds[1].Received);
            while(Pairs<end){
                int i=Pairs;
                if(Math.Abs(feeds[0].Values[i*8]-feeds[1].Values[i*8])>1e-5)
                    throw new FormatException("Different simulator timestamps at "+i);
                for(int j=0;j<2;j++)tracks[j].Push(feeds[j].Values,i);
                Pairs++;
                for(int j=0;j<2;j++){
                    var tr=tracks[j];
                    clearance[j]=Up(j)+tr.height[40]-tr.Elevation(East(j),tr.north);
                    point(j,i);
                }
            }
        }
        public void Dispose(){try{feeds[0].Dispose();}finally{feeds[1].Dispose();}}
    }
    public sealed class SpuasLiveFleet : MonoBehaviour
    {
        const string Key="Spuas.P4e.launch";
        const int Layer=30;
        const int Count=1476;

        FleetSession fleet;
        string status="Starting";
        bool stopped=true;
        readonly Transform[] craft=new Transform[2];
        readonly Transform[][] rotors={new Transform[4],new Transform[4]};
        readonly LineRenderer[] tracks=new LineRenderer[2],vertical=new LineRenderer[2];
        readonly Color[] colors={new Color(.16f,1,.91f),new Color(1,.69f,.15f)};
        readonly string[] views={"Overview","Follow 01","Follow 02","Top down"};
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();
        string grid;
        int mode,frames;
        float meanFps,peakMB,unityMB;
        readonly System.Diagnostics.Stopwatch timer=new System.Diagnostics.Stopwatch();
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Live two-drone fleet")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4e | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P4e "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS fleet");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasLiveFleet>();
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
            var blades=rotors[j];
            var drone=craft[j]=Node("UAV 0"+(j+1),transform,Vector3.zero).transform;
            var dark=Paint("294559"); var light=Paint("DBF1FC"); var cyan=Paint(j==0?"3CDAD0":"FFB556"); var gold=Paint("FFFFFF");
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

                MakeCraft(0);MakeCraft(1);
                Launch();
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
            Debug.Log("SPUAS P4e | Terrain loaded | 81 vertices | Terra 760x720 | local origin 49.820833 N 6.137500 E");
        }

        void AddPoint(int j,int i)
        {
            var r=tracks[j];
            if(r.positionCount<=i)r.positionCount=i+1;
            r.SetPosition(i,new Vector3((float)fleet.East(j),(float)fleet.Up(j),(float)fleet.tracks[j].north));
        }
        void Display(int j)
        {
            int i=fleet.Pairs-1;
            var a=fleet.feeds[j].Values;
            var c=craft[j];
            c.gameObject.SetActive(true);
            c.position=tracks[j].GetPosition(i);
            c.rotation=Quaternion.Euler(-a[i*8+6],a[i*8+7],-a[i*8+5]);
            float angle=a[i*8]*610%360;
            for(int k=0;k<4;k++)rotors[j][k].localRotation=Quaternion.Euler(0,(k==0||k==3?angle:-angle)+k*45,0);
            vertical[j].positionCount=2;
            vertical[j].SetPosition(0,c.position);
            vertical[j].SetPosition(1,c.position-Vector3.up*(float)fleet.clearance[j]);
        }
        void View()
        {
            bool follow=mode==1||mode==2, overhead=mode==3;
            cam.orthographic=!follow;
            cam.fieldOfView=48;
            cam.orthographicSize=(overhead?163:270)*Mathf.Max(1,1.65f/cam.aspect);
            var rot=cam.transform;
            rot.rotation=Quaternion.Euler(overhead?90:follow?38:28,follow?24:overhead?0:26,0);
            var focus=follow?craft[mode-1].position:new Vector3(-60,overhead?0:93,-41);
            rot.position=focus-rot.forward*(follow?6:750)-rot.right*(follow?1.2f:cam.orthographicSize*.29f*cam.aspect)-rot.up*(follow?.20f:cam.orthographicSize*.02f);
            for(int j=0;j<2;j++){
                craft[j].localScale=Vector3.one*(follow?1:overhead?11:17);
                tracks[j].widthMultiplier=follow?.05f:1.8f;
                vertical[j].widthMultiplier=follow?.035f:1f;
            }
        }
        int nextReport;
        string reportPath;
        bool warned;
        void Snapshot(string reason)
        {
            if(fleet==null)return;
            string row=FormattableString.Invariant($"{DateTime.UtcNow:O},{reason},{timer.Elapsed.TotalSeconds:F3},{frames},{fleet.feeds[0].Received},{fleet.feeds[1].Received},{fleet.Pairs},{fleet.MaxLead},{meanFps:F2},{peakMB:F2}");
            Debug.Log("SPUAS P4e | "+reason+" | frames "+frames+" | received "+fleet.feeds[0].Received+" / "+fleet.feeds[1].Received+" | paired "+fleet.Pairs);
            if(reportPath==null)return;
            try{File.AppendAllText(reportPath,row+Environment.NewLine);}
            catch(Exception e){reportPath=null;Debug.LogWarning("SPUAS P4e | Progress file unavailable: "+e.Message);}
        }
#if UNITY_EDITOR
        void PauseEvent(PauseState state)
        {
            if(!stopped)Snapshot(state==PauseState.Paused?"paused":"resumed");
        }
        void Watch()
        {
            if(stopped||warned||timer.Elapsed.TotalSeconds<4||fleet.Pairs>0)return;
            warned=true;
            Snapshot(EditorApplication.isPaused?"waiting_paused":frames==0?"waiting_for_update":"waiting_for_data");
        }
#endif
        void Launch()
        {
            if(!stopped)Snapshot("restarted");
            StopBoth();
            try{
                fleet=new FleetSession(grid);
                frames=0;meanFps=peakMB=unityMB=0;
                for(int j=0;j<2;j++){
                    craft[j].gameObject.SetActive(false);
                    craft[j].position=Vector3.zero;
                    tracks[j].positionCount=vertical[j].positionCount=0;
                }
                View();
                var home=Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                var local=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                if(System.IO.File.Exists(local))path=local;
                status="Starting both";
                fleet.Start(path);
                timer.Restart();stopped=false;warned=false;nextReport=250;
                reportPath=null;
                try{
                    string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs"));
                    Directory.CreateDirectory(dir);
                    var file=Path.Combine(dir,"fleet-"+Guid.NewGuid().ToString("N")+".csv");
                    File.WriteAllText(file,"utc,event,elapsed_s,unity_updates,received_01,received_02,pairs,peak_lead,avg_fps,peak_unity_mib"+Environment.NewLine);
                    reportPath=file;
                    Debug.Log("SPUAS P4e | Progress file "+file);
                } catch(Exception e){Debug.LogWarning("SPUAS P4e | Cannot create progress file: "+e.Message);}
#if UNITY_EDITOR
                EditorApplication.pauseStateChanged+=PauseEvent;
                EditorApplication.update+=Watch;
#endif
                Snapshot("started");
                Debug.Log("SPUAS P4e | Two JSBSim processes started | identical stock F450 runs | local east offsets -65 and +65 m");
            }catch(Exception e){Fail(e);}
        }
        void Fail(Exception e){Snapshot("error");status="Error • see Console";StopBoth();Debug.LogError("SPUAS P4e | "+e.Message);}
        void StopBoth(){
#if UNITY_EDITOR
            EditorApplication.pauseStateChanged-=PauseEvent;
            EditorApplication.update-=Watch;
#endif
            stopped=true;timer.Stop();fleet?.Dispose();
        }
        void OnDisable(){if(!stopped)Snapshot("disabled");StopBoth();}
        void Update()
        {
            if(stopped)return;
            try{
                if(frames==0)Snapshot("update_entered");
                int before=fleet.Pairs;
                fleet.Poll(AddPoint);
                frames++;
                if(frames%15==1 || fleet.Complete){
                    unityMB=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576f;
                    peakMB=Mathf.Max(peakMB,unityMB);
                    meanFps=frames/(float)Math.Max(.001,timer.Elapsed.TotalSeconds);
                }
                if(fleet.Pairs>before){
                    if(before==0)Debug.Log("SPUAS P4e | First matched pair at 0.50 s");
                    status="LIVE";
                    Display(0);Display(1);View();
                }
                if(fleet.Pairs>=nextReport){
                    Snapshot("progress");
                    nextReport=(fleet.Pairs/250+1)*250;
                }
                if(fleet.Complete){
                    Snapshot("complete");
                    StopBoth(); status="Complete";
                    for(int j=0;j<2;j++)
                        Debug.Log($"SPUAS P4e | UAV 0{j+1} | {fleet.feeds[j].Received} samples | east {fleet.East(j):F3} m | north {fleet.tracks[j].north:F3} m | path {fleet.tracks[j].travel:F3} m | clearance {fleet.clearance[j]:F3} m");
                    Debug.Log($"SPUAS P4e | Stream PASS | {fleet.Pairs}/{Count} pairs | peak lead {fleet.MaxLead} samples | elapsed {timer.Elapsed.TotalSeconds:F2} s | Unity mean {meanFps:F1} FPS | sampled peak Unity allocations {peakMB:F0} MiB");
                }
            }catch(Exception e){Fail(e);}
        }
        void OnGUI()
        {
            if(fleet==null){GUI.Label(new Rect(20,20,500,40),status);return;}
            var old=GUI.matrix;var color=GUI.color;
            float sc=Mathf.Min(Screen.width/1024f,Screen.height/625f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(sc,sc,1));
            float w=Screen.width/sc,h=Screen.height/sc;
            var label=new GUIStyle(GUI.skin.label){fontSize=16};label.normal.textColor=Color.white;
            void Txt(float x,float y,string str)=>GUI.Label(new Rect(x,y,630,28),str,label);
            void Box(float x,float y,float width,float height,Color c){
                GUI.color=c;GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);GUI.color=Color.white;
            }
            var panel=new Color(.046f,.103f,.16f,.96f);
            Box(14,14,296,78,panel);
            Txt(29,25,"SPUAS2    /    LUXEMBOURG");
            Txt(29,55,$"{status}    •    {fleet.Pairs} / {Count} pairs");
            int index=(fleet.Pairs-1)*8;
            for(int j=0;j<2;j++){
                float y=102+j*188;
                Box(14,y,296,178,panel);Box(14,y,4,178,colors[j]);
                var f=fleet.feeds[j];
                GUI.color=colors[j];Txt(30,y+8,$"UAV 0{j+1}     /     {f.Received} received");GUI.color=Color.white;
                if(index<0){Txt(30,y+44,"Waiting for both streams");continue;}
                var a=f.Values;
                Txt(30,y+39,$"JSBSim AGL     {a[index+1]:F1} m");
                Txt(30,y+65,$"Map clearance  {fleet.clearance[j]:F1} m");
                Txt(30,y+91,$"Climb rate         {a[index+2]:F2} m/s");
                Txt(30,y+117,$"E {fleet.East(j):F1} m    N {fleet.tracks[j].north:F1} m");
                Txt(30,y+143,$"Track length      {fleet.tracks[j].travel:F1} m");
            }
            Box(322,14,548,82,panel);
            Txt(334,22,"NASA Terra   •   Twin stock runs   •   Map offsets only");
            int choice=GUI.Toolbar(new Rect(333,51,525,34),mode,views);
            if(choice!=mode){mode=choice;View();}
            if(index>=0 && (mode==0||mode==3)){
                for(int j=0;j<2;j++){
                    var v=cam.WorldToScreenPoint(craft[j].position);
                    float x=v.x/sc+14,y=h-v.y/sc-13;
                    Box(x,y,72,26,panel);GUI.color=colors[j];Txt(x+6,y+1,"UAV 0"+(j+1));GUI.color=Color.white;
                }
            }
            Box(14,h-120,w-28,106,panel);
            float t=index<0?0:fleet.feeds[0].Values[index];
            Txt(29,h-108,$"Sim time   {t:F2} / 30 s     •     Mean {meanFps:F1} FPS     •     Peak sample lead   {fleet.MaxLead}");
            Txt(29,h-79,$"Unity allocations   {unityMB:F0} MiB    /    sampled peak {peakMB:F0} MiB");
            Txt(29,h-50,mode==0||mode==3?"Aircraft enlarged for visibility    •    Terrain is visual only":"Detail view    •    Terrain is visual only");
            if(GUI.Button(new Rect(w-290,h-88,124,38),"New run"))Launch();
            if(!stopped&&GUI.Button(new Rect(w-156,h-88,124,38),"Stop both")){Snapshot("user_stop");StopBoth();status="Stopped";}
            GUI.color=color;GUI.matrix=old;
        }
        void OnDestroy(){StopBoth();if(mesh)Destroy(mesh);if(photo)Destroy(photo);foreach(var m in materials)if(m)Destroy(m);}
    }
}

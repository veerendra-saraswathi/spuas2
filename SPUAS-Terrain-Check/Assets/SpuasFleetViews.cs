
using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4i. Read-only telemetry from a local JSBSim subprocess.
using System;
using UnityEngine;
using Spuas.PhysicsSamples;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{
    public sealed class SpuasFleetViews : MonoBehaviour
    {
        const string Key="Spuas.P4i.launch";
        const int Layer=30;
        const int Count=1476;
        FleetSweep fleet;
        FleetExport capture;
        readonly IdealAltimeter altimeter = new IdealAltimeter();
        static Quaternion Attitude(float[] raw,int k) => Quaternion.Euler(-raw[k+6],raw[k+7],-raw[k+5]);
        readonly FleetReadings readings = new FleetReadings(4, new ConstantLoad());
        string status="Starting";
        bool stopped;
        int frame;
        readonly Transform[] drones=new Transform[4];
        readonly Transform[,] blades=new Transform[4,4];
        readonly LineRenderer[] trails=new LineRenderer[4];
        readonly double[] clearance=new double[4], ground=new double[4];
        readonly Color[] colors={new Color(.25f,1,.89f),new Color(1,.79f,.25f),new Color(.55f,.82f,1),new Color(1,.57f,.65f)};
        float V(int j,int field)=>fleet.feeds[j].Values[frame*8+field];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();


        float angle;
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Fleet views (4 drones)")]
        static void Run() => Begin(false);
        [MenuItem("Tools/SPUAS/Physics lab/Profile fleet twice")]
        static void Profile() => Begin(true);
        static void Begin(bool profile)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4i | Stop Play Mode before starting the lab."); return; }
            SessionState.SetBool(Key+".profile",profile);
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
            var scene=SceneManager.CreateScene("SPUAS P4i "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS F450");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasFleetViews>().profileRuns=SessionState.GetBool(Key+".profile",false)?2:0;
            SessionState.EraseBool(Key+".profile");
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
            for(int j=0;j<4;j++){
            var drone=drones[j]=Node(names[j+1],transform,Vector3.zero).transform;
            trails[j]=Line(colors[j]); trails[j].widthMultiplier=.13f;
            var dark=Paint("294559"); var light=Paint("DBF1FC"); var cyan=Paint("3CDAD0"); var gold=Paint("FFB556");
            cyan.color=colors[j];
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
                    blades[j,k++]=Part(drone,hub+Vector3.up*.11f,new Vector3(.72f,.02f,.062f),z>0?cyan:light);
                }
            }
            }
            try{
                BuildMap();
                surface.sharedMesh=levels[0];
                for(int i=0;i<5;i++){
                    var cam=cameras[i]=Node(names[i],transform,Vector3.zero).AddComponent<Camera>();
                    cam.clearFlags=CameraClearFlags.SolidColor;
                    cam.depth=100+i;
                    // The five unlit views need neither HDR buffers nor occlusion queries.
                    cam.allowHDR=false;cam.useOcclusionCulling=false;
                    cam.backgroundColor=new Color(.24f,.4f,.53f);
                    cam.cullingMask=1<<Layer; cam.farClipPlane=25000; cam.nearClipPlane=.1f;
                    cam.orthographic=i==0; cam.fieldOfView=48;
                    cam.transform.rotation=Quaternion.Euler(i==0?90:38,i==0?0:24,0);
                }
                Camera.onPostRender+=Rendered;
                Launch();
            }catch(Exception e){Fail(e);}
        }
        readonly Camera[] cameras=new Camera[5];
        readonly string[] names={"Fleet","D1","D2","D3","D4"};
        int main, width, height, lastFrame=-1, seen, sets;
        double started, fps;
        int profileRuns;
        double restartAfter;
        readonly System.Collections.Generic.List<double> frameTimes=new System.Collections.Generic.List<double>(16384);
        double pollSeconds, plotSeconds;
        bool resized, lostFocus;
        string startUtc;
        int gcStart;
        void ReportTiming(double elapsed){
            if(frameTimes.Count==0)return;
            var ms=new double[frameTimes.Count];
            for(int i=0;i<ms.Length;i++)ms[i]=1000*(frameTimes[i]-(i==0?0:frameTimes[i-1]));
            Array.Sort(ms);
            double P(double f)=>ms[(int)Math.Ceiling(f*ms.Length)-1];
            int slow=Array.FindAll(ms,v=>v>1000.0/60).Length;
            Debug.Log(FormattableString.Invariant($"SPUAS timing | {startUtc} | {SystemInfo.graphicsDeviceName} | {QualitySettings.names[QualitySettings.GetQualityLevel()]} | vsync {QualitySettings.vSyncCount} | target {Application.targetFrameRate} | lostFocus {lostFocus} | resized {resized} | frames {ms.Length} | ms p50 {P(.5):F3} p95 {P(.95):F3} p99 {P(.99):F3} max {P(1):F3} | overBudget {slow} | pollPct {100*pollSeconds/elapsed:F3} | plotPct {100*plotSeconds/elapsed:F3} | gen0 {GC.CollectionCount(0)-gcStart}"));
        }
        bool finishing;
        void Rendered(Camera cam){
            if(stopped || fleet==null || fleet.Matched==0)return;
            int i=Array.IndexOf(cameras,cam);
            if(i<0)return;
            if(lastFrame!=Time.frameCount){lastFrame=Time.frameCount;seen=0;}
            int bit=1<<i;
            if((seen&bit)!=0)return;
            seen|=bit;
            if(seen==31){
                sets++;
                frameTimes.Add(Time.realtimeSinceStartupAsDouble-started);
                lostFocus |= !Application.isFocused;
                if(finishing)Finish();
            }
        }
        Texture2D photo;
        GloGrid grid;
        readonly Mesh[] levels=new Mesh[1];
        MeshFilter surface;
        Texture2D relief;
        Material mapPaint;
        bool shade=true;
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
            grid=new GloGrid(Path.Combine(Application.dataPath,"LuxembourgGLO30.xyz"));
            const int N=GloGrid.Side;
            var pixels=new Color32[N*N];
            for(int r=0;r<N;r++)for(int c=0;c<N;c++){
                int i=r*N+c;
                float slopeX=(grid.h[i+(c<240?1:0)]-grid.h[i-(c>0?1:0)])/(float)(GloGrid.DX*(c==0||c==240?1:2));
                float slopeZ=(grid.h[i-(r>0?N:0)]-grid.h[i+(r<240?N:0)])/(float)(GloGrid.DZ*(r==0||r==240?1:2));
                var normal=new Vector3(-slopeX,1,-slopeZ).normalized;
                float light=Vector3.Dot(normal,new Vector3(-.6f,.57f,.56f).normalized);
                var rgb=photo.GetPixelBilinear((43.5f+c/30f)/95f,1-(40.5f+r/30f)/90f);
                var tint=Color.Lerp(new Color(.12f,.34f,.29f),new Color(.76f,.78f,.52f),Mathf.InverseLerp(185,400,grid.h[i]));
                Color col=Color.Lerp(tint,rgb,.43f)*Mathf.Clamp(.35f+light*1.26f,.3f,1.6f);
                col.a=1;pixels[(240-r)*N+c]=col;
            }
            relief=new Texture2D(N,N,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            relief.SetPixels32(pixels);relief.Apply(true,true);
            for(int l=0;l<1;l++){
                int step=grid.stride[l],size=240/step+1;
                var points=new Vector3[size*size];var uv=new Vector2[points.Length];
                for(int i=0;i<points.Length;i++){
                    int r=i/size*step,c=i%size*step;
                    points[i]=new Vector3((float)((c-120)*GloGrid.DX),grid.h[r*N+c]-grid.h[GloGrid.Mid],(float)((120-r)*GloGrid.DZ));
                    uv[i]=new Vector2((c+.5f)/N,1-(r+.5f)/N);
                }
                var m=levels[l]=new Mesh{name="GLO-30 level "+l};
                m.vertices=points;m.uv=uv;m.triangles=grid.Triangles(l);m.RecalculateBounds();
            }
            var map=Node("Luxembourg • Copernicus",transform,Vector3.zero);
            surface=map.AddComponent<MeshFilter>();
            mapPaint=new Material(Shader.Find("Unlit/Texture"));
            materials.Add(mapPaint);map.AddComponent<MeshRenderer>().sharedMaterial=mapPaint;
            PaintSurface();
            Debug.Log($"SPUAS P4i | Loaded {grid.h.Length} XYZ points | start elevation {grid.h[GloGrid.Mid]:F2} m");
        }
        void PaintSurface(){
            mapPaint.mainTexture=shade?relief:photo;
            // UV at .5/241 maps to the centre of source column 43 and row 40.
            mapPaint.mainTextureScale=shade?Vector2.one:new Vector2(241f/2850,241f/2700);
            mapPaint.mainTextureOffset=shade?Vector2.zero:new Vector2(1304.5f/2850,1244.5f/2700);
        }
        const int PW=241, PH=51;
        readonly PlotHistory[] history={new PlotHistory(Count),new PlotHistory(Count),new PlotHistory(Count),new PlotHistory(Count)};
        readonly float[] low={0,0,95,84},high={250,25,100,86};
        readonly string[] titles={"AGL  0–250 m","Speed  0–25 m/s","Est. battery  95–100%","Nearest (view)  84–86 m"};
        readonly Color32[] pixels=new Color32[PW*PH*4];
        Texture2D plots;
        int plotted=-1, samplesDrawn;
        GUIStyle label, small;
        static float Speed(float[] data,int k){
            float up=data[k+2],north=data[k+3],east=data[k+4];
            return Mathf.Sqrt(up*up+north*north+east*east);
        }
        void RefreshPlots(int j){
            var log=history[j];
            if(plotted==j && (log.Count==samplesDrawn || (log.Count-samplesDrawn<5 && log.Count!=Count && !stopped)))return;
            if(!plots)plots=new Texture2D(PW,PH*4,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            Array.Clear(pixels,0,pixels.Length);
            Color32 tint=colors[j];
            for(int m=0;m<4;m++){
                int last=0;
                for(int i=0;i<log.Count;i++){
                    int x=log.Column(i,PW), row=log.Row(i,m,PH,low[m],high[m]);
                    if(i==0)last=row;
                    for(int y=Math.Max(0,Math.Min(last,row)-1);y<=Math.Min(PH-1,Math.Max(last,row)+1);y++)
                        pixels[(m*PH+y)*PW+x]=tint;
                    last=row;
                }
            }
            plots.SetPixels32(pixels);plots.Apply(false,false);
            plotted=j;samplesDrawn=log.Count;
        }
        void Place(int j,int i){
            var track=fleet.tracks[j];
            double x=fleet.x[j]+track.east,z=fleet.z[j]+track.north;
            var data=fleet.feeds[j].Values;
            double y=ground[j]+data[i*8+1];
            clearance[j]=y-grid.Height(x,z);
            Vector3 p=new Vector3((float)x,(float)(y-grid.h[GloGrid.Mid]),(float)z);
            readings.Set(j, new System.Numerics.Vector3(p.x,p.y,p.z), data[i*8]);
            drones[j].position=p;
            // Poll delivers all four positions in order before advancing to the next timestamp.
            if(j==3)for(int n=0;n<4;n++){
                var raw=fleet.feeds[n].Values;
                int k=i*8;
                var pos=drones[n].position;
                var q=Attitude(raw,k);
                float speed=Speed(raw,k), battery=readings.Percent(n), nearest=readings.NearestM(n);
                var state=new Spuas.PhysicsApi.State { PositionM=new System.Numerics.Vector3(pos.x,pos.y,pos.z) };
                capture.Add(n,raw[k],pos.x,pos.y,pos.z,q.x,q.y,q.z,q.w,raw[k+4],raw[k+2],raw[k+3],
                    speed,battery,nearest,raw[k+1],clearance[n],altimeter.AltitudeM(state,raw[k]));
                history[n].Append(raw[k],raw[k+1],speed,battery,nearest);
            }
            trails[j].positionCount=i+1;
            trails[j].SetPosition(i,p);
        }
        void View(){
            width=Screen.width;height=Screen.height;
            for(int i=0;i<5;i++){
                var c=cameras[i];
                int slot=i==main?0:i==0?main:i;
                c.rect=slot==0?new Rect(0,.16f,.5f,.84f):
                    new Rect(.5f+((slot-1)%2)*.25f,slot<=2?.58f:.16f,.25f,.42f);
                c.aspect=Mathf.Max(1,c.pixelWidth)/(float)Mathf.Max(1,c.pixelHeight);
                c.orthographicSize=Mathf.Max(130,240/c.aspect);
                var target=i==0?new Vector3(-60,0,-41):drones[i-1].position;
                c.transform.position=target-c.transform.forward*(i==0?9500:6);
            }
        }
        double deadline;
        void Finish(){
            double wallSeconds=sets>0 && seen==31 ? frameTimes[sets-1] : Time.realtimeSinceStartupAsDouble-started;
            if(wallSeconds>0)ReportTiming(wallSeconds);
            fps=wallSeconds>0 ? sets/wallSeconds : 0;
            bool pass=wallSeconds>0 && sets>0 && fleet.Done && fleet.Matched==Count && seen==31;
            for(int j=0;j<4;j++){
                pass &= fleet.tracks[j].count==Count && fleet.feeds[j].Received==Count;
                Debug.Log(FormattableString.Invariant($"SPUAS telemetry | D{j+1} | estimated battery {readings.Percent(j):F2}% | nearest displayed {readings.NearestM(j):F2} m"));
                Debug.Log($"SPUAS P4i | D{j+1} | {fleet.feeds[j].Received} samples | map clearance {clearance[j]:F3} m");
            }
            if(!pass)profileRuns=0;
            status=pass?"Complete":"Check Console";
            Debug.Log(FormattableString.Invariant($"SPUAS P4i | {(pass?"PASS":"INCOMPLETE")} | {4*fleet.Matched}/5904 samples | {sets} five-camera frames | {fps:F1} FPS | {width}x{height} | startup {fleet.Startup:F2} s | peak worker RSS sum {fleet.PeakRss:F1} MiB | max lead {fleet.Lead} samples | wall {wallSeconds:F9} s"));
            StopStream();
            if(pass){
                try{
                    string digest=capture.Digest();
                    string path=capture.Save(Path.Combine(Application.dataPath,"..","Logs","Telemetry"));
                    Debug.Log($"SPUAS export | {capture.Count} rows | {digest} | {Path.GetFullPath(path)}");
                    status="Saved";
#if UNITY_EDITOR
                    if(profileRuns>0){
                        if(--profileRuns==0) EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();
                        else restartAfter=Time.realtimeSinceStartupAsDouble+2;
                    }
#endif
                }catch(Exception e){
                    profileRuns=0;status="Export failed";
                    Debug.LogError("SPUAS export failed | "+e);
                }
            }
        }
        void Launch(){
            StopStream(); fleet=null;
            frameTimes.Clear();
            pollSeconds=plotSeconds=restartAfter=0;
            resized=lostFocus=false;
            capture=new FleetExport(Count);
            foreach(var log in history)log.Clear();
            plotted=-1;
            frame=sets=seen=0;fps=0;lastFrame=-1;finishing=false;
            status="Starting";stopped=false;
            try{
                var python=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                for(int j=0;j<4;j++){
                    drones[j].gameObject.SetActive(false);trails[j].positionCount=0;
                    drones[j].position=Vector3.zero;
                }
                View();
                fleet=new FleetSweep(4,Path.Combine(Application.dataPath,"Editor","Luxembourg.asc.txt"),python);
                for(int j=0;j<4;j++)ground[j]=grid.Height(fleet.x[j],fleet.z[j]);
                Debug.Log("SPUAS P4i | Four stock F450 simulations with visual offsets | five cameras");
            }catch(Exception e){Fail(e);}
        }
        void Fail(Exception e)
        {
            profileRuns=0;status="Error • see Console"; StopStream();
            Debug.LogError("SPUAS P4i | "+e.ToString());
        }
        void StopStream(){stopped=true;fleet?.Dispose();}
        void OnDisable(){Camera.onPostRender-=Rendered; StopStream();}
        void Update()
        {
            if(fleet==null)return;
            if(restartAfter>0 && Time.realtimeSinceStartupAsDouble>=restartAfter){Launch();return;}
            if(width!=Screen.width||height!=Screen.height){resized|=fleet.Matched>0;View();}
            if(stopped)return;
            if(finishing){if(Time.realtimeSinceStartupAsDouble>deadline)Finish();return;}
            try {
                int previous=fleet.Matched;
                double beforePoll=Time.realtimeSinceStartupAsDouble;
                fleet.Poll(Place);
                if(previous>0)pollSeconds+=Time.realtimeSinceStartupAsDouble-beforePoll;
                if(previous!=fleet.Matched){
                    frame=fleet.Matched-1;
                    if(previous==0){
                        startUtc=DateTime.UtcNow.ToString("o");
                        gcStart=GC.CollectionCount(0);
                        started=Time.realtimeSinceStartupAsDouble;
                    }
                    status="LIVE";
                    for(int j=0;j<4;j++){
                        var drone=drones[j];
                        if(previous==0)drone.gameObject.SetActive(true);
                        drone.rotation=Attitude(fleet.feeds[j].Values,frame*8);
                        angle=(V(j,0)*610)%360;
                        for(int k=0;k<4;k++)blades[j,k].localRotation=Quaternion.Euler(0,(k==0||k==3?angle:-angle)+k*45,0);
                    }
                    View();
                }
                if(fleet.Done){
                    finishing=true;seen=0; deadline=Time.realtimeSinceStartupAsDouble+3;
                    status="Checking views";
                }
            }
            catch(Exception e){Fail(e);}
        }
        void OnGUI(){
            if(fleet==null){GUI.Label(new Rect(20,20,500,40),status);return;}
            var old=GUI.matrix;var color=GUI.color;
            float sc=Mathf.Min(Screen.width/1080f,Screen.height/600f);
            if(sc<=0)return;
            GUI.matrix=Matrix4x4.Scale(new Vector3(sc,sc,1));
            float w=Screen.width/sc,h=Screen.height/sc,y=.84f*h;
            var ink=new Color(.035f,.085f,.14f);
            var mint=new Color(.28f,.96f,.84f);
            if(label==null){
                label=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};
                label.normal.textColor=Color.white;
                small=new GUIStyle(label){fontSize=12};
            }
            void Box(float x,float top,float a,float b,Color tint){
                GUI.color=tint;GUI.DrawTexture(new Rect(x,top,a,b),Texture2D.whiteTexture);GUI.color=Color.white;
            }
            void Txt(float x,float top,string msg)=>GUI.Label(new Rect(x,top,620,26),msg,label);
            if(Event.current.type==EventType.Repaint){
            Box(w*.5f-1,0,2,y,ink);Box(w*.75f-1,0,2,y,ink);Box(w*.5f,y/2-1,w*.5f,2,ink);
            for(int i=0;i<5;i++){
                var c=cameras[i];var r=c.rect;
                float x=r.x*w+8,t=(1-r.yMax)*h+8;
                string caption="Fleet   /   North up";
                if(i>0){
                    int j=i-1;
                    caption=fleet.Matched==0?names[i]+"   Waiting":$"{names[i]}   AGL {V(j,1):F1}   Map {clearance[j]:F1} m";
                }
                Box(x,t,244,28,ink);Box(x,t,4,28,i==0?mint:colors[i-1]);Txt(x+9,t,caption);
                if(i>0 && fleet.Matched>0){
                    int j=i-1;
                    float speed=Speed(fleet.feeds[j].Values,frame*8);
                    float bottom=(1-r.y)*h-61-(main==i?126:0);
                    Box(x,bottom,244,54,ink);
                    Box(x,bottom,4,54,colors[j]);
                    Txt(x+9,bottom+1,$"Est. {readings.Percent(j):F2}%   {speed:F1} m/s");
                    Txt(x+9,bottom+25,$"Nearest (view) {readings.NearestM(j):F1} m");
                    continue;
                }
                if(fleet.Matched==0)continue;
                for(int j=0;j<4;j++){
                    var p=c.WorldToViewportPoint(drones[j].position);
                    float u=(r.x+p.x*r.width)*w,v=(1-r.y-p.y*r.height)*h;
                    Box(u-16,v-12,32,25,ink);Box(u-16,v+12,32,3,colors[j]);Txt(u-12,v-13,names[j+1]);
                }
            }
            if(fleet.Matched>0){
                int selected=Math.Max(0,main-1);
                double beforePlot=Time.realtimeSinceStartupAsDouble;
                RefreshPlots(selected);
                if(!stopped)plotSeconds+=Time.realtimeSinceStartupAsDouble-beforePlot;
                float span=w*.5f-16,top=y-125,cell=span*.5f;
                Box(8,top,span,120,ink);
                Box(8,top,4,120,colors[selected]);
                GUI.Label(new Rect(18,top,span-20,21),$"D{selected+1}    /    Simulation time    0–30 s",small);
                for(int m=0;m<4;m++){
                    float x=18+(m%2)*cell,t=top+19+(m/2)*49;
                    GUI.Label(new Rect(x,t,cell-16,19),titles[m],small);
                    var area=new Rect(x,t+19,cell-18,26);
                    Box(x,t+19,area.width,26,new Color(.08f,.16f,.23f));
                    Box(x,t+32,area.width,1,new Color(.2f,.3f,.37f));
                    GUI.DrawTextureWithTexCoords(area,plots,new Rect(0,(m*PH+.5f)/(4*PH),1,(PH-1f)/(4*PH)));
                }
            }
            Box(0,y,w,h-y,ink);Box(0,y,w*fleet.Matched/Count,3,mint);
            Txt(14,y+10,$"{status}    {V(0,0):F2} s    {4*fleet.Matched}/5904 samples    {sets} frames    {(fps>0?fps.ToString("F1")+" FPS":"")}");
            Txt(14,y+48,"Four stock F450 runs   /   Local offsets   /   Visual terrain only");
            }
            bool enabledBefore=GUI.enabled;
            GUI.enabled=enabledBefore && profileRuns==0;
            int next=GUI.Toolbar(new Rect(w-420,y+10,408,31),main,names);
            if(next!=main){main=next;View();}
            if(GUI.Button(new Rect(w-420,y+48,132,31),shade?"Show Terra":"Show relief")){shade=!shade;PaintSurface();}
            if(GUI.Button(new Rect(w-282,y+48,132,31),"New run"))Launch();
            GUI.enabled=enabledBefore;
            if(!stopped && GUI.Button(new Rect(w-144,y+48,132,31),"Stop")){profileRuns=0;StopStream();status="Stopped";}
            GUI.matrix=old;GUI.color=color;
        }
        void OnDestroy(){StopStream(); if(plots)Destroy(plots); foreach(var m in levels)if(m)Destroy(m);if(relief)Destroy(relief); if(photo)Destroy(photo); foreach(var m in materials)if(m)Destroy(m);}
    }
}

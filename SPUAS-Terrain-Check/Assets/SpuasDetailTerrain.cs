
using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4g. Read-only telemetry from a local JSBSim subprocess.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    // XYZ input: longitude, latitude, surface elevation in metres, north to south.
    // produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved.
    public sealed class GloGrid
    {
        public const int Side=241,Mid=29040;
        public const double DX=599.5/30,DZ=926.9/30;
        public readonly float[] h=new float[Side*Side];
        public readonly int[] stride={1,2,4,8};
        public GloGrid(string file){
            int i=0;
            foreach(var line in File.ReadLines(file)){
                var parts=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length!=3||i>=h.Length)throw new FormatException("Invalid XYZ row count or columns");
                double num(int j)=>double.Parse(parts[j],CultureInfo.InvariantCulture);
                double lon=num(0),lat=num(1),z=num(2);
                if(!(Math.Abs(lon-(6+(375+i%Side)/3600d))<1e-8 &&
                     Math.Abs(lat-(50-(525+i/Side)/3600d))<1e-8 && z>0 && z<1000))
                    throw new FormatException("Unexpected XYZ location or height at row "+(i+1));
                h[i++]=(float)z;
            }
            if(i!=h.Length)throw new FormatException("Incomplete XYZ terrain");
        }
        public static int Select(double radius,int previous){
            // Hysteresis avoids repeated switching near a boundary.
            if(previous<0)return radius<420?0:radius<900?1:radius<1800?2:3;
            int v=previous;
            while(v<3 && radius>(v==0?450:v==1?950:1900))v++;
            while(v>0 && radius<(v==1?390:v==2?850:1700))v--;
            return v;
        }
        public static double Tour(double time){
            return 210*Math.Pow(15,.5+.5*Math.Cos(2*Math.PI*time/29.5));
        }
        public double Height(double east,double north,int level=0){
            int step=stride[level],last=240/step;
            double x=(120+east/DX)/step,y=(120-north/DZ)/step;
            if(!(x>=-1e-8&&x<=last+1e-8&&y>=-1e-8&&y<=last+1e-8))throw new ArgumentOutOfRangeException("Terrain bounds");
            int c=Math.Min(last-1,(int)x),r=Math.Min(last-1,(int)y),i=(r*Side+c)*step;
            double u=x-c,v=y-r;
            return u+v<=1?h[i]*(1-u-v)+h[i+step]*u+h[i+Side*step]*v:
                h[i+(Side+1)*step]*(u+v-1)+h[i+step]*(1-v)+h[i+Side*step]*(1-u);
        }
        public int[] Triangles(int level){
            int cells=240/stride[level],n=cells+1,k=0;
            var a=new int[6*cells*cells];
            for(int r=0;r<cells;r++)for(int c=0;c<cells;c++){
                int i=r*n+c;
                a[k++]=i;a[k++]=i+1;a[k++]=i+n;
                a[k++]=i+1;a[k++]=i+1+n;a[k++]=i+n;
            }
            return a;
        }
    }
    public sealed class SpuasDetailTerrain : MonoBehaviour
    {
        const string Key="Spuas.P4g.launch";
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
        [MenuItem("Tools/SPUAS/Physics lab/Luxembourg terrain LOD")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4g | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P4g "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS F450");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasDetailTerrain>();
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
            try{
                terrain=new LuxembourgDrift(Path.Combine(Application.dataPath,"Editor","Luxembourg.asc.txt"));
                BuildMap();
                cam=Node("Terrain camera",transform,Vector3.zero).AddComponent<Camera>();
                cam.clearFlags=CameraClearFlags.SolidColor;cam.depth=100;
                cam.backgroundColor=new Color(.24f,.4f,.53f);
                cam.cullingMask=1<<Layer;cam.farClipPlane=25000;cam.nearClipPlane=.1f;
                trail=Line(mintColor);
                line=Line(new Color(1,.77f,.24f));
                Launch();
            }catch(Exception e){Fail(e);}
        }
        static readonly Color mintColor=new Color(.22f,1,.9f);
        LuxembourgDrift terrain;
        Camera cam;
        Texture2D photo;
        GloGrid grid;
        readonly Mesh[] levels=new Mesh[4];
        MeshFilter surface;
        Texture2D relief;
        Material mapPaint;
        int level=-1, mask, changes;
        double clearance;
        float radius=3150;
        bool shade=true;
        readonly string[] modes={"Zoom tour","Manual","Follow","Top down"};
        LineRenderer trail,line;
        int mode;
        Vector3[] path=new Vector3[Count];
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
            for(int l=0;l<4;l++){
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
            Debug.Log($"SPUAS P4g | Loaded {grid.h.Length} XYZ points | start elevation {grid.h[GloGrid.Mid]:F2} m");
        }
        void PaintSurface(){
            mapPaint.mainTexture=shade?relief:photo;
            // UV at .5/241 maps to the centre of source column 43 and row 40.
            mapPaint.mainTextureScale=shade?Vector2.one:new Vector2(241f/2850,241f/2700);
            mapPaint.mainTextureOffset=shade?Vector2.zero:new Vector2(1304.5f/2850,1244.5f/2700);
        }
        void Place(int first)
        {
            trail.positionCount=stream.Received;
            for(int i=first;i<stream.Received;i++){
                terrain.Push(samples,i);
                path[i]=new Vector3((float)terrain.east,V(i,1),(float)terrain.north);
                trail.SetPosition(i,path[i]);
            }
            drone.position=path[frame];
            clearance=grid.h[GloGrid.Mid]+V(frame,1)-grid.Height(terrain.east,terrain.north);
            line.positionCount=2;
            line.SetPosition(0,drone.position);
            line.SetPosition(1,drone.position-Vector3.up*(float)clearance);
            View();
        }
        void View()
        {
            bool follow=mode==2, overhead=mode==3;
            if(mode==0){
                double elapsed=stream!=null && stream.Received>frame ? Math.Max(0,V(frame,0)-.5) : 0;
                radius=(float)GloGrid.Tour(elapsed);
            }
            int next=GloGrid.Select(follow?6:radius,level);
            if(next!=level){
                if(level>=0)changes++;
                level=next;mask|=1<<level;surface.sharedMesh=levels[level];
                Debug.Log($"SPUAS P4g | LOD {level} | {levels[level].vertexCount} vertices | {levels[level].GetIndexCount(0)/3} triangles");
            }
            cam.orthographic=!follow;
            cam.fieldOfView=48;
            cam.orthographicSize=radius*Mathf.Max(1,1.55f/cam.aspect);
            cam.transform.rotation=Quaternion.Euler(overhead?90:follow?38:38,follow?24:overhead?0:20,0);
            var target=follow?drone.position:overhead?new Vector3(-60,0,-41):new Vector3(-60,80,-41);
            var rotation=cam.transform;
            float shift=follow?1.18f:cam.orthographicSize*.29f*cam.aspect;
            rotation.position=target-rotation.forward*(follow?6:9500)-rotation.right*shift-rotation.up*(follow?.25f:cam.orthographicSize*.10f);
            drone.localScale=Vector3.one*(follow?1:radius*.067f);
            trail.widthMultiplier=follow?.05f:radius*.007f;
            line.widthMultiplier=follow?.035f:radius*.004f;
        }
        void Launch()
        {
            StopStream();
            frame=0;level=-1;changes=mask=0;clearance=0;
            terrain.Reset(); trail.positionCount=line.positionCount=0;
            stream=new F450Stream();
            status="Starting JSBSim"; stopped=false;
            drone.gameObject.SetActive(false);
            try
            {
                drone.position=Vector3.zero;
                View();
                var home=Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                var local=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","..",".venv-jsb","bin","python"));
                if(System.IO.File.Exists(local))path=local;
                stream.Start(path);
                Debug.Log("SPUAS P4g | JSBSim 1.3.1 process started | stock F450 | 500 Hz / 50 Hz");
            }
            catch(Exception e){Fail(e);}
        }
        void Fail(Exception e)
        {
            status="Error • see Console"; StopStream();
            Debug.LogError("SPUAS P4g | "+e.ToString());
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
                        Debug.Log("SPUAS P4g | First frame received at simulation time 0.50 s");
                    }
                    Place(previous);
                    status="LIVE";
                    drone.rotation=Quaternion.Euler(-V(frame,6),V(frame,7),-V(frame,5));
                    angle=(V(frame,0)*610)%360;
                    for(int i=0;i<4;i++)blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+i*45,0);
                    if(previous<=475 && frame>=475)
                        Debug.Log($"SPUAS P4g | 2–10 s climb {V(475,1)-V(75,1):F3} m");
                }
                if(stream.Complete){
                    status="Complete";
                    Debug.Log($"SPUAS P4g | LOD {(mask==15?"PASS":"partial")} | mask {mask} | changes {changes} | final full-grid clearance {clearance:F3} m");
                    Debug.Log($"SPUAS P4g | Terrain frames {terrain.count} | east {terrain.east:F3} m | north {terrain.north:F3} m | horizontal path {terrain.travel:F3} m | clearance {clearance:F3} m");
                    Debug.Log($"SPUAS P4g | Stream PASS | {stream.Received}/{Count} | AGL {V(frame,1):F3} m | up {V(frame,2):F3} m/s");
                    StopStream();
                }
            }
            catch(Exception e){Fail(e);}
        }
        void OnGUI()
        {
            if(stream==null||level<0){GUI.Label(new Rect(20,20,500,40),status);return;}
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
            Txt(30,96,$"JSBSim AGL       {V(frame,1):F2} m");
            Txt(30,126,$"Climb rate           {V(frame,2):F2} m/s");
            Txt(30,156,$"Ground speed    {Mathf.Sqrt(V(frame,3)*V(frame,3)+V(frame,4)*V(frame,4)):F2} m/s");
            Txt(30,199,$"East     {terrain.east:F1} m     North    {terrain.north:F1} m");
            Txt(30,229,$"Ground track       {terrain.travel:F1} m");
            Txt(30,259,$"Map clearance     {clearance:F1} m");
            GUI.color=amber;
            Txt(30,300,$"{stream.Received} / {Count} samples");
            Txt(30,329,mode==2?"Follow camera":"Aircraft enlarged for visibility");
            GUI.color=Color.white;
            Box(310,14,595,117,panel);
            Txt(322,18,$"GLO-30   /   LOD {level}    •    {levels[level].vertexCount} vertices    •    {changes} changes");
            int next=GUI.Toolbar(new Rect(322,49,435,32),mode,modes);
            if(next!=mode){mode=next;View();}
            if(GUI.Button(new Rect(766,49,124,32),shade?"Show Terra":"Show relief")){
                shade=!shade; PaintSurface();
            }
            if(mode==1||mode==3){
                float zoom=GUI.HorizontalSlider(new Rect(322,99,374,22),radius,200,3150);
                if(Math.Abs(zoom-radius)>.1f){radius=zoom;View();}
                Txt(710,90,$"View ±{radius:F0} m");
            }else Txt(322,90,"Copernicus DSM    /    NASA Terra 2022    •    Local placement");
            Box(14,h-159,w-28,145,panel);
            Txt(30,h-154,"Altitude AGL    /    0–200 m");
            float span=w-68;
            for(int i=0;i<stream.Received;i+=4)Box(34+span*i/(Count-1),h-82-V(i,1)*.22f,span*4/Count+1,2,mint);
            Box(34+span*frame/(Count-1),h-127,2,50,amber);
            Txt(30,h-60,"Local placement    •    Terrain does not affect the simulation");
            if(GUI.Button(new Rect(w-300,h-62,118,34),"New run")) Launch();
            if(!stopped && GUI.Button(new Rect(w-170,h-62,120,34),"Stop stream")){StopStream(); status="Stopped";}
            GUI.matrix=old; GUI.color=color;
        }
        void OnDestroy(){StopStream(); foreach(var m in levels)if(m)Destroy(m);if(relief)Destroy(relief); if(photo)Destroy(photo); foreach(var m in materials)if(m)Destroy(m);}
    }
}

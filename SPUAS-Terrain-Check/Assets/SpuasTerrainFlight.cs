
using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4d. Read-only telemetry from a local JSBSim subprocess.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    // North-up geographic grid around 49.820833 N, 6.1375 E. Local metric approximation.
    public sealed class LuxembourgDrift
    {
        public const int Side=9;
        public const double EastStep=599.5, NorthStep=926.9;
        public readonly double[] height=new double[81];
        public double east,north,travel,clearance,ground;
        public int count;
        public LuxembourgDrift(string path)
        {
            var lines=File.ReadAllLines(path);
            var keys=new[]{"ncols","nrows","xllcorner","yllcorner","cellsize","nodata_value"};
            var values=new[]{95d,90d,5.741666666666666,49.44166666666666,1d/120,-32768d};
            for(int j=0;j<6;j++){
                var h=lines[j].Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(h[0].ToLowerInvariant()!=keys[j] || !(Math.Abs(double.Parse(h[1],CultureInfo.InvariantCulture)-values[j])<1e-7))
                    throw new FormatException("Unexpected Luxembourg grid: "+keys[j]);
            }
            for(int r=0;r<9;r++){
                var cells=lines[6+40+r].Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                for(int c=0;c<9;c++){
                    double z=double.Parse(cells[43+c],CultureInfo.InvariantCulture);
                    if(!(z>0 && z<1000))throw new FormatException("Invalid height in terrain patch");
                    height[r*9+c]=z;
                }
            }
            Reset();
        }
        public void Reset(){east=north=travel=clearance=0;ground=height[40];count=0;}
        public double Elevation(double e,double n)
        {
            double x=4+e/EastStep, y=4-n/NorthStep;
            if(!(x>=0&&x<=8&&y>=0&&y<=8))throw new InvalidOperationException("Outside the Luxembourg terrain patch");
            int col=Math.Min(7,(int)x),row=Math.Min(7,(int)y),k=row*9+col;
            double u=x-col,v=y-row;
            return u+v<=1 ? height[k]*(1-u-v)+height[k+1]*u+height[k+9]*v :
                height[k+10]*(u+v-1)+height[k+1]*(1-v)+height[k+9]*(1-u);
        }
        public void Push(float[] data,int i)
        {
            if(i!=count)throw new InvalidOperationException("Nonsequential terrain update");
            int j=i*8;
            if(i>0){
                double dt=(double)data[j]-data[j-8];
                if(!(Math.Abs(dt-.02)<.0001))throw new FormatException("Invalid telemetry interval");
                double de=.5*dt*(data[j+4]+data[j-4]),dn=.5*dt*(data[j+3]+data[j-5]);
                east+=de;north+=dn;travel+=Math.Sqrt(de*de+dn*dn);
            }
            ground=Elevation(east,north);
            clearance=height[40]+data[j+1]-ground;
            if(double.IsNaN(clearance)||double.IsInfinity(clearance))throw new FormatException("Invalid clearance");
            count++;
        }
    }
    public sealed class SpuasTerrainFlight : MonoBehaviour
    {
        const string Key="Spuas.P4d.launch";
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
        [MenuItem("Tools/SPUAS/Physics lab/Live F450 over Luxembourg")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4d | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P4d "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS F450");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasTerrainFlight>();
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
                cam.cullingMask=1<<Layer;cam.farClipPlane=10000;cam.nearClipPlane=.1f;
                trail=Line(mintColor);
                line=Line(new Color(1,.77f,.24f));
                Launch();
            }catch(Exception e){Fail(e);}
        }
        static readonly Color mintColor=new Color(.22f,1,.9f);
        LuxembourgDrift terrain;
        Camera cam;
        Texture2D photo;
        Mesh mesh;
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
            Debug.Log("SPUAS P4d | Terrain loaded | 81 vertices | Terra 760x720 | local origin 49.820833 N 6.137500 E");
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
            line.positionCount=2;
            line.SetPosition(0,drone.position);
            line.SetPosition(1,drone.position-Vector3.up*(float)terrain.clearance);
            View();
        }
        void View()
        {
            bool follow=mode==1, overhead=mode==2;
            cam.orthographic=!follow;
            cam.fieldOfView=48;
            float size=overhead?125:265;
            cam.orthographicSize=size*Mathf.Max(1,1.55f/cam.aspect);
            cam.transform.rotation=Quaternion.Euler(overhead?90:follow?38:28,follow?24:overhead?0:26,0);
            var target=follow?drone.position:overhead?new Vector3(-60,0,-41):new Vector3(-60,93,-41);
            var rotation=cam.transform;
            float distance=follow?6:750;
            float shift=follow?1.18f:cam.orthographicSize*.29f*cam.aspect;
            rotation.position=target-rotation.forward*distance-rotation.right*shift-rotation.up*(follow?.25f:cam.orthographicSize*.10f);
            drone.localScale=Vector3.one*(follow?1:overhead?12:18);
            trail.widthMultiplier=follow?.05f:1.6f;
            line.widthMultiplier=follow?.035f:1.1f;
        }
        void Launch()
        {
            StopStream();
            terrain.Reset(); trail.positionCount=line.positionCount=0;
            drone.position=Vector3.zero; View();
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
                Debug.Log("SPUAS P4d | JSBSim 1.3.1 process started | stock F450 | 500 Hz / 50 Hz");
            }
            catch(Exception e){Fail(e);}
        }
        void Fail(Exception e)
        {
            status="Error • see Console"; StopStream();
            Debug.LogError("SPUAS P4d | "+e.Message);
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
                        Debug.Log("SPUAS P4d | First frame received at simulation time 0.50 s");
                    }
                    Place(previous);
                    status="LIVE";
                    drone.rotation=Quaternion.Euler(-V(frame,6),V(frame,7),-V(frame,5));
                    angle=(V(frame,0)*610)%360;
                    for(int i=0;i<4;i++)blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+i*45,0);
                    if(previous<=475 && frame>=475)
                        Debug.Log($"SPUAS P4d | 2–10 s climb {V(475,1)-V(75,1):F3} m");
                }
                if(stream.Complete){
                    status="Complete";
                    Debug.Log($"SPUAS P4d | Terrain frames {terrain.count} | east {terrain.east:F3} m | north {terrain.north:F3} m | horizontal path {terrain.travel:F3} m | clearance {terrain.clearance:F3} m");
                    Debug.Log($"SPUAS P4d | Stream PASS | {stream.Received}/{Count} | AGL {V(frame,1):F3} m | up {V(frame,2):F3} m/s");
                    StopStream();
                }
            }
            catch(Exception e){Fail(e);}
        }
        void OnGUI()
        {
            if(stream==null){GUI.Label(new Rect(20,20,500,40),status);return;}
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
            Txt(30,259,$"Map clearance     {terrain.clearance:F1} m");
            GUI.color=amber;
            Txt(30,300,$"{stream.Received} / {Count} samples");
            Txt(30,329,mode==1?"Detail view":"Aircraft enlarged for visibility");
            GUI.color=Color.white;
            Box(310,14,459,89,panel);
            Txt(322,20,"Luxembourg    /    Local track    •    NASA Terra 2022");
            int next=GUI.Toolbar(new Rect(322,54,432,34),mode,new[]{"Overview","Follow","Top down"});
            if(next!=mode){mode=next;View();}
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
        void OnDestroy(){StopStream(); if(mesh)Destroy(mesh); if(photo)Destroy(photo); foreach(var m in materials)if(m)Destroy(m);}
    }
}


using System.IO;
using System.Globalization;
using System.Collections.Concurrent;
using Process=System.Diagnostics.Process;
// SPUAS P4h. Read-only telemetry from a local JSBSim subprocess.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{
    public sealed class SpuasMultiView : MonoBehaviour
    {
        const string Key="Spuas.P4h.launch";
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
        [MenuItem("Tools/SPUAS/Physics lab/Live multi-camera")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P4h | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P4h "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.None));
            var host=new GameObject("SPUAS F450");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasMultiView>();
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
                surface.sharedMesh=levels[0];
                for(int i=0;i<3;i++){
                    var cam=cameras[i]=Node(names[i],transform,Vector3.zero).AddComponent<Camera>();
                    cam.clearFlags=CameraClearFlags.SolidColor;
                    cam.depth=100+i;
                    cam.backgroundColor=new Color(.24f,.4f,.53f);
                    cam.cullingMask=1<<Layer; cam.farClipPlane=25000; cam.nearClipPlane=.1f;
                    cam.orthographic=i!=0; cam.fieldOfView=48;
                    cam.transform.rotation=Quaternion.Euler(i==2?90:38,i==0?24:i==1?20:0,0);
                }
                Camera.onPostRender+=Rendered;
                trail=Line(mintColor);
                line=Line(new Color(1,.77f,.24f));
                Launch();
            }catch(Exception e){Fail(e);}
        }
        static readonly Color mintColor=new Color(.22f,1,.9f);
        LuxembourgDrift terrain;
        readonly Camera[] cameras=new Camera[3];
        readonly string[] names={"Follow","Overview","North up"};
        int main, width, height, lastFrame=-1, seen, triples;
        double started, fps;
        bool finishing;
        void Rendered(Camera cam){
            if(stopped || stream==null || stream.Received==0)return;
            int i=Array.IndexOf(cameras,cam);
            if(i<0)return;
            if(lastFrame!=Time.frameCount){lastFrame=Time.frameCount;seen=0;}
            int bit=1<<i;
            if((seen&bit)!=0)return;
            seen|=bit;
            if(seen==7){
                triples++;
                if(finishing)Finish();
            }
        }
        Texture2D photo;
        GloGrid grid;
        readonly Mesh[] levels=new Mesh[1];
        MeshFilter surface;
        Texture2D relief;
        Material mapPaint;
        double clearance;
        bool shade=true;
        LineRenderer trail,line;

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
            Debug.Log($"SPUAS P4h | Loaded {grid.h.Length} XYZ points | start elevation {grid.h[GloGrid.Mid]:F2} m");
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
            width=Screen.width; height=Screen.height;
            for(int i=0;i<3;i++){
                var c=cameras[i];
                int slot=(i-main+3)%3;
                c.rect=slot==0?new Rect(0,.14f,.64f,.86f):new Rect(.64f,slot==1?.57f:.14f,.36f,.43f);
                c.aspect=Mathf.Max(1,c.pixelWidth)/(float)Mathf.Max(1,c.pixelHeight);
                c.orthographicSize=(i==1?190:120)*Mathf.Max(1,1/c.aspect);
                var target=i==0?drone.position:new Vector3(-60,i==1?90:0,-41);
                c.transform.position=target-c.transform.forward*(i==0?6:9500);
            }
            trail.widthMultiplier=.08f; line.widthMultiplier=.045f;
        }
        double deadline;
        void Finish(){
            fps=triples/Math.Max(.001,Time.realtimeSinceStartupAsDouble-started);
            bool pass=triples>0 && stream.Received==Count && terrain.count==Count && seen==7;
            status=pass?"Complete":"Check Console";
            Debug.Log($"SPUAS P4h | {(pass?"PASS":"INCOMPLETE")} | {stream.Received}/{Count} samples | {triples} three-camera frames | {fps:F1} FPS | {width}x{height} | map clearance {clearance:F3} m");
            StopStream();
        }
        void Launch()
        {
            StopStream();
            frame=0;triples=seen=0;fps=0;lastFrame=-1;finishing=false;clearance=0;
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
                Debug.Log("SPUAS P4h | JSBSim 1.3.1 process started | stock F450 | 500 Hz / 50 Hz");
            }
            catch(Exception e){Fail(e);}
        }
        void Fail(Exception e)
        {
            status="Error • see Console"; StopStream();
            Debug.LogError("SPUAS P4h | "+e.ToString());
        }
        void StopStream(){stopped=true;stream?.Dispose();}
        void OnDisable(){Camera.onPostRender-=Rendered; StopStream();}
        void Update()
        {
            if(stream==null)return;
            if(width!=Screen.width||height!=Screen.height)View();
            if(stopped)return;
            if(finishing){if(Time.realtimeSinceStartupAsDouble>deadline)Finish();return;}
            try {
                int previous=stream.Received;
                stream.Poll();
                if(previous!=stream.Received){
                    frame=stream.Received-1;
                    if(previous==0){
                        started=Time.realtimeSinceStartupAsDouble; drone.gameObject.SetActive(true);
                        Debug.Log("SPUAS P4h | First frame received at simulation time 0.50 s");
                    }
                    Place(previous);
                    status="LIVE";
                    drone.rotation=Quaternion.Euler(-V(frame,6),V(frame,7),-V(frame,5));
                    angle=(V(frame,0)*610)%360;
                    for(int i=0;i<4;i++)blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+i*45,0);
                    if(previous<=475 && frame>=475)
                        Debug.Log($"SPUAS P4h | 2–10 s climb {V(475,1)-V(75,1):F3} m");
                }
                if(stream.Complete){
                    finishing=true;seen=0; deadline=Time.realtimeSinceStartupAsDouble+3;
                    status="Checking views";
                }
            }
            catch(Exception e){Fail(e);}
        }
        void OnGUI(){
            if(stream==null){GUI.Label(new Rect(20,20,500,40),status);return;}
            var old=GUI.matrix;var color=GUI.color;
            float sc=Mathf.Min(Screen.width/960f,Screen.height/560f);
            if(sc<=0)return;
            GUI.matrix=Matrix4x4.Scale(new Vector3(sc,sc,1));
            float w=Screen.width/sc,h=Screen.height/sc,y=.86f*h;
            var ink=new Color(.035f,.085f,.14f);
            var mint=new Color(.28f,.96f,.84f);
            var style=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};
            style.normal.textColor=Color.white;
            void Box(float x,float top,float a,float b,Color tint){
                GUI.color=tint;GUI.DrawTexture(new Rect(x,top,a,b),Texture2D.whiteTexture);GUI.color=Color.white;
            }
            void Txt(float x,float top,string msg)=>GUI.Label(new Rect(x,top,620,26),msg,style);
            Box(w*.64f-1,0,2,y,ink); Box(w*.64f,h*.43f-1,w*.36f,2,ink);
            for(int i=0;i<3;i++){
                var c=cameras[i];var r=c.rect;
                float x=r.x*w+10,t=(1-r.yMax)*h+10;
                Box(x,t,128,29,ink); Box(x,t,4,29,mint);
                Txt(x+10,t+1,names[i]);
                if(i==0||stream.Received==0)continue;
                var p=c.WorldToViewportPoint(drone.position);
                float u=(r.x+p.x*r.width)*w,v=(1-r.y-p.y*r.height)*h;
                Box(u-9,v-2,18,5,ink);Box(u-2,v-9,5,18,ink);
                Box(u-8,v-1,17,3,mint);Box(u-1,v-8,3,17,mint);
            }
            Box(0,y,w,h-y,ink);Box(0,y,w*stream.Received/Count,3,mint);
            Txt(14,y+7,$"F450    {status}     {V(frame,0):F2} s     {stream.Received}/{Count}     AGL {V(frame,1):F1} m     Map {clearance:F1} m");
            Txt(14,y+39,$"{triples} three-view frames   {(fps>0?fps.ToString("F1")+" FPS":"")}   •   Visual terrain only");
            int next=GUI.Toolbar(new Rect(w-352,y+8,340,28),main,names);
            if(next!=main){main=next;View();}
            if(GUI.Button(new Rect(w-352,y+41,110,27),shade?"Show Terra":"Show relief")){shade=!shade;PaintSurface();}
            if(GUI.Button(new Rect(w-235,y+41,106,27),"New run")) Launch();
            if(!stopped && GUI.Button(new Rect(w-122,y+41,110,27),"Stop")){StopStream();status="Stopped";}
            GUI.matrix=old;GUI.color=color;
        }
        void OnDestroy(){StopStream(); foreach(var m in levels)if(m)Destroy(m);if(relief)Destroy(relief); if(photo)Destroy(photo); foreach(var m in materials)if(m)Destroy(m);}
    }
}

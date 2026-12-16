// P3 | Idealized free drift at constant height. Requires SpuasPhysicsLab.cs.
// Wind direction is the direction of motion, measured from world +Z toward +X.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    public sealed class WindTrial
    {
        public const int Cases=5, Length=300;
        public const float Dt=.01f, Mass=1.5f, Inertia=.2f;
        // Illustrative air density (kg/m³) and effective drag area (m²).
        const float K=.5f*1.225f*.12f;
        public static readonly Vector3 Origin=new Vector3(0,1.55f,0);
        public static readonly string[] Names={"Still air","Steady wind","Reverse wind","One-second gust","Synthetic turbulence"};
        readonly IFlightModel model;
        readonly Vector3 along,across;
        public readonly float Speed,Heading;
        public readonly string[] results=new string[Cases];
        public readonly float[] errors=new float[Cases];
        public readonly Vector3[] measured=new Vector3[Length+1], expected=new Vector3[Length+1];
        public int Steps {get;private set;}
        public int Passed {get;private set;}
        public bool Done=>Steps>=Cases*Length;
        public int Current=>Math.Max(0,Steps-1)/Length;
        public int Index=>Steps-Current*Length;
        public Vector3 Wind {get;private set;}
        public float Drag {get;private set;}
        Vector3 referenceVelocity;
        float speedError;
        bool ok;
        public WindTrial(IFlightModel flight,float speed,float degrees)
        {
            model=flight; Speed=speed; Heading=degrees;
            float a=degrees*Mathf.Deg2Rad;
            along=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            across=new Vector3(along.z,0,-along.x);
            model.Reset(Origin,Quaternion.identity);
        }
        Vector3 Air(int i,int n)
        {
            if(i==0)return Vector3.zero;
            if(i==1)return Speed*along;
            if(i==2)return -Speed*along;
            if(i==3)return n>=100 && n<200 ? Speed*along : Vector3.zero;
            // Deterministic multi-frequency perturbations, not a meteorological spectrum.
            float t=n*Dt;
            return Speed*((.75f+.22f*Mathf.Sin(5*t)+.12f*Mathf.Sin(13*t))*along+
                 (.48f*Mathf.Sin(3*t)+.19f*Mathf.Cos(11*t))*across);
        }
        public void Advance()
        {
            if(Done)return;
            int i=Steps/Length,n=Steps%Length;
            if(n==0)
            {
                model.Reset(Origin,Quaternion.identity);
                referenceVelocity=Vector3.zero; speedError=0; ok=true;
                measured[0]=expected[0]=Vector3.zero;
            }
            Wind=Air(i,n);
            var before=model.State;
            Vector3 relative=Wind-before.velocity;
            Vector3 force=K*relative.magnitude*relative;
            Drag=force.magnitude;
            var supported=force+Vector3.up*(Mass*9.81f);
            model.Step(Quaternion.Inverse(before.attitude)*supported,Vector3.zero,Dt);
            // Independent closed-form quadratic-drag solution for each constant wind interval.
            Vector3 d=Wind-referenceVelocity;
            double x=(double)K/Mass*d.magnitude*Dt;
            float f=x<1e-9?1f:(float)(Math.Log(1+x)/x);
            expected[n+1]=expected[n]+Dt*(Wind-d*f);
            referenceVelocity=Wind-d/(float)(1+x);
            var after=model.State;
            measured[n+1]=after.position-Origin;
            float dx=(measured[n+1]-expected[n+1]).magnitude;
            float dv=(after.velocity-referenceVelocity).magnitude;
            errors[i]=Mathf.Max(errors[i],dx); speedError=Mathf.Max(speedError,dv);
            ok &= dx<.05f && dv<.025f && Mathf.Abs(measured[n+1].y)<.01f;
            Steps++;
            if(n+1!=Length)return;
            if(i==0)ok &= measured[Length].magnitude<.001f;
            if(i==1 || i==2)ok &= Vector3.Dot(measured[Length],along)*(i==1?1:-1)>.1f;
            if(i==3)ok &= measured[100].magnitude<.001f && measured[Length].magnitude>measured[200].magnitude;
            if(i==4)ok &= Mathf.Abs(Vector3.Dot(measured[150],across))>.01f;
            if(ok)Passed++;
            results[i]=ok?"PASS":"FAIL";
            Debug.Log($"SPUAS P3 | {Names[i]} | {results[i]} | drift {measured[Length].magnitude:F3} m | reference {expected[Length].magnitude:F3} m | max errors {errors[i]:F4} m, {speedError:F4} m/s");
            if(Done)Debug.Log($"SPUAS P3 | {(Passed==Cases?"PASS":"FAIL")} | {Passed}/{Cases} checks | {Steps} steps | 100 Hz | {Speed:F1} m/s toward {Heading:F0} deg");
        }
    }
    public sealed class SpuasWindLab : MonoBehaviour
    {
        const string Key="Spuas.P3.launch";
        const int Layer=30;
        WindTrial test;
        IFlightModel model;
        Transform drone;
        readonly Transform[] blades=new Transform[4];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();
        bool paused;
        double pending;
        float angle, speed=4, heading=90;
        Transform arrow;
        Camera cam;
        readonly Transform[] trail=new Transform[61];
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Run wind test")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P3 | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P3 "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var host=new GameObject("SPUAS wind test");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasWindLab>();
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
            var vehicle=Node("Free test body",transform,WindTrial.Origin);
            drone=vehicle.transform;
            vehicle.AddComponent<BoxCollider>().size=new Vector3(.9f,.4f,.9f);
            var rb=vehicle.AddComponent<Rigidbody>();
            rb.mass=WindTrial.Mass; rb.useGravity=true;
            rb.linearDamping=rb.angularDamping=rb.sleepThreshold=0;
            rb.constraints=RigidbodyConstraints.None;
            rb.inertiaTensorRotation=Quaternion.identity;
            rb.inertiaTensor=Vector3.one*WindTrial.Inertia;
            model=new PhysXFlightModel(lab.GetPhysicsScene(),rb);
            var pad=Node("Visual reference",transform,new Vector3(0,-.1f,0));
            var dark=Paint("172636"); var panel=Paint("284458"); var light=Paint("DBF1FC");
            var cyan=Paint("3CDAD0"); var gold=Paint("FFB556"); var grid=Paint("3B5C70");
            Part(pad.transform,Vector3.zero,new Vector3(20,.2f,20),panel);
            for(int i=-10;i<=10;i++)
            {
                Part(transform,new Vector3(i,.002f,0),new Vector3(.012f,.003f,20),grid);
                Part(transform,new Vector3(0,.002f,i),new Vector3(20,.003f,.012f),grid);
            }
            Part(transform,new Vector3(0,.006f,0),new Vector3(2.6f,.003f,2.6f),gold,PrimitiveType.Cylinder);
            Part(transform,new Vector3(0,.013f,0),new Vector3(2.49f,.003f,2.49f),dark,PrimitiveType.Cylinder);
            for(int i=-1;i<=1;i++)
                Part(transform,new Vector3(.32f*i,.02f,0),new Vector3(i==0?.64f:.09f,.004f,i==0?.09f:1),light);
            Part(drone,Vector3.zero,new Vector3(.47f,.24f,.63f),dark);
            Part(drone,Vector3.up*.13f,new Vector3(.43f,.08f,.58f),cyan);
            Part(drone,new Vector3(0,0,-.32f),new Vector3(.24f,.065f,.025f),gold);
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
            for(int j=0;j<trail.Length;j++)
                trail[j]=Part(transform,Vector3.zero,new Vector3(.06f,.025f,.06f),cyan);
            arrow=Node("Air velocity",transform,Vector3.zero).transform;
            Part(arrow,new Vector3(0,0,.5f),new Vector3(.04f,.025f,1),gold);
            for(int j=-1;j<=1;j+=2)
                Part(arrow,new Vector3(j*.085f,0,.88f),new Vector3(.04f,.025f,.31f),gold).localRotation=Quaternion.Euler(0,-j*35,0);
            cam=Node("Wind camera",transform,new Vector3(0,12,0)).AddComponent<Camera>();
            cam.transform.rotation=Quaternion.Euler(90,0,0);
            cam.orthographic=true;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.037f,.081f,.13f);
            cam.depth=100; cam.cullingMask=1<<Layer; cam.fieldOfView=34;
            Physics.SyncTransforms();
            Restart();
        }
        void Restart()
        {
            test=new WindTrial(model,speed,heading);
            RefreshView();
            paused=false; pending=0; angle=0;
            Debug.Log("SPUAS P3 | Started wind test | 100 Hz | isolated PhysX scene");
        }
        void Update()
        {
            if(test==null || paused || test.Done) return;
            pending+=Math.Min(.25,Time.unscaledDeltaTime);
            while(pending>=WindTrial.Dt && !test.Done)
            {
                test.Advance();
                pending-=WindTrial.Dt;
                angle=(angle+6f)%360;
            }
            RefreshView();
            for(int i=0;i<4;i++) blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+45*i,0);

        }
        void RefreshView()
        {
            var offset=test.measured[test.Index];
            float extent=Mathf.Max(3.1f,offset.magnitude*.65f+1.65f);
            cam.orthographicSize=extent*Mathf.Max(1,1.6f/cam.aspect);
            cam.transform.position=new Vector3(offset.x*.5f-.32f*extent*cam.aspect,12,offset.z*.5f);
            for(int j=0;j<trail.Length;j++)
            {
                bool active=j*5<=test.Index;
                trail[j].gameObject.SetActive(active);
                if(active)trail[j].position=test.measured[j*5]+Vector3.up*.08f;
            }
            arrow.gameObject.SetActive(test.Wind.sqrMagnitude>.001f);
            if(arrow.gameObject.activeSelf)
            {
                arrow.position=WindTrial.Origin+offset+Vector3.up*.4f;
                arrow.rotation=Quaternion.LookRotation(test.Wind);
                arrow.localScale=Vector3.one*(.75f+.12f*test.Wind.magnitude);
            }
        }
        void OnGUI()
        {
            if(test==null)return;
            float scale=Mathf.Max(.01f,Mathf.Min(Screen.width/960f,Screen.height/565f));
            var old=GUI.matrix; var enabled=GUI.enabled; var bg=GUI.color;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            var label=new GUIStyle(GUI.skin.label){fontSize=15};
            var title=new GUIStyle(label){fontSize=21,fontStyle=FontStyle.Bold};
            GUI.color=new Color(.035f,.075f,.12f,.97f);
            GUI.DrawTexture(new Rect(12,12,304,537),Texture2D.whiteTexture);
            GUI.color=Color.white;
            void Text(float y,string value) => GUI.Label(new Rect(26,y,284,25),value,label);
            GUI.Label(new Rect(26,21,280,31),"P3   /   Wind and drag",title);
            Text(55,$"{test.Steps*.01f:F2} / 15 s     •     {test.Passed} of 5 passed");
            for(int i=0;i<WindTrial.Cases;i++)
            {
                string state=test.results[i]??(i==test.Current?"RUN":"—");
                GUI.color=state=="PASS"?new Color(.26f,.9f,.8f):state=="FAIL"?new Color(1,.47f,.4f):state=="RUN"?new Color(1,.76f,.35f):Color.white;
                Text(87+24*i,WindTrial.Names[i]);
                GUI.Label(new Rect(246,87+24*i,60,26),state,label);
            }
            GUI.color=Color.white;
            Text(218,$"Air speed   {test.Wind.magnitude:F2} m/s     Drag   {test.Drag:F2} N");
            Text(242,$"Drift   {test.measured[test.Index].magnitude:F3} m     Expected   {test.expected[test.Index].magnitude:F3} m");
            Text(266,$"Max error this case   {100*test.errors[test.Current]:F2} cm");
            Text(296,$"Active   {test.Speed:F1} m/s toward {test.Heading:F0}°");
            Text(328,$"Next run   /   Speed   {speed:F1} m/s");
            speed=Mathf.Round(GUI.HorizontalSlider(new Rect(28,356,260,20),speed,2,6)*10)/10;
            Text(380,$"Direction   {heading:F0}°    (0° up, 90° right)");
            heading=Mathf.Round(GUI.HorizontalSlider(new Rect(28,409,260,20),heading,0,360));
            GUI.enabled=enabled && !test.Done;
            if(GUI.Button(new Rect(26,436,102,32),paused?"Resume":"Pause")) paused=!paused;
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(138,436,157,32),"Apply and restart")) Restart();
            GUI.color=new Color(1,.76f,.35f); Text(477,"Gold arrow   /   air velocity");
            GUI.color=new Color(.26f,.9f,.8f); Text(502,"Cyan trail   /   measured drift");
            GUI.color=bg; GUI.matrix=old;
        }
        void OnDestroy() { foreach(var mat in materials) if(mat) Destroy(mat); }
    }
}

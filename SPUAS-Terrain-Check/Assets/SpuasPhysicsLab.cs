// SPUAS2 | P1 vertical flight bench. Install under Assets, outside Editor.
// The simulation interface and PhysX implementation have no editor dependencies.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{
    public readonly struct FlightState
    {
        public readonly Vector3 position, velocity, angularVelocity;
        public readonly Quaternion attitude;
        public FlightState(Rigidbody body)
        {
            position=body.position; velocity=body.linearVelocity;
            attitude=body.rotation; angularVelocity=body.angularVelocity;
        }
    }

    // SI units, Unity axes (+Y up). Force and torque are in vehicle coordinates.
    public interface IFlightModel
    {
        FlightState State { get; }
        void Reset(Vector3 position, Quaternion attitude);
        void Step(Vector3 forceN, Vector3 momentNm, float seconds);
    }

    public sealed class PhysXFlightModel : IFlightModel
    {
        readonly PhysicsScene world;
        readonly Rigidbody body;
        public PhysXFlightModel(PhysicsScene scene, Rigidbody vehicle)
        {
            if(!scene.IsValid() || scene.Equals(Physics.defaultPhysicsScene) ||
                !scene.Equals(vehicle.gameObject.scene.GetPhysicsScene()))
                throw new ArgumentException("An isolated 3D physics scene is required.");
            world=scene; body=vehicle;
        }
        public FlightState State => new FlightState(body);
        public void Reset(Vector3 position, Quaternion attitude)
        {
            body.position=position; body.rotation=attitude;
            body.linearVelocity=Vector3.zero; body.angularVelocity=Vector3.zero;
            body.WakeUp();
        }
        public void Step(Vector3 forceN, Vector3 momentNm, float seconds)
        {
            body.AddRelativeForce(forceN,ForceMode.Force);
            body.AddRelativeTorque(momentNm,ForceMode.Force);
            world.Simulate(seconds);
        }
    }

    // A scripted vertical test only. No aerodynamic or motor calibration.
    public sealed class VerticalTest
    {
        public const float Dt=.01f, Half=.20f, Mass=1.5f, Height=3f;
        public const int Count=1600;
        public int Tick { get; private set; }
        public float TimeS => Tick*Dt;
        public float Lift { get; private set; }
        public float Clearance => model.State.position.y-Half;
        public float Speed => model.State.velocity.y;
        public float Peak { get; private set; }
        public float HoverError { get; private set; }
        public float DropSpeed { get; private set; }
        public int StableSteps { get; private set; }
        public bool Done => Tick>=Count;
        public bool Passed => Done && DropSpeed < -.8f && DropSpeed > -1.2f &&
            Peak>=2.9f && Peak<3.3f && HoverError<.10f && StableSteps>=100 && !invalid;
        public string Phase => Done ? (Passed?"PASS":"FAIL") :
            Tick<120?"Gravity check":Tick<550?"Takeoff":Tick<900?"Hover":Tick<1400?"Descent":"Pad check";
        public string Report => $"{Phase} | {Tick} steps | drop {DropSpeed:F2} m/s | peak {Peak:F2} m | hover error {HoverError:F3} m | stable {StableSteps} steps";
        readonly IFlightModel model;
        bool invalid;
        public VerticalTest(IFlightModel flight)
        {
            model=flight;
            model.Reset(Vector3.up*(Half+.5f),Quaternion.identity);
        }
        public void Advance()
        {
            if(Done) return;
            float h=Clearance, v=Speed;
            float target=Tick<900 ? Height : Mathf.Max(0,Height-(Tick-900)*.0075f);
            Lift=Tick<120 || Tick>=1400 ? 0 :
                Mass*Mathf.Clamp(9.81f+6f*(target-h)-4.8f*v,0,16);
            model.Step(Vector3.up*Lift,Vector3.zero,Dt);
            Tick++;
            float y=Clearance;
            if(float.IsNaN(y) || float.IsInfinity(y) || y<-.06f || y>5) invalid=true;
            if(Tick==10) DropSpeed=Speed;
            if(Tick==110 && (Mathf.Abs(y)>.035f || Mathf.Abs(Speed)>.1f)) invalid=true;
            Peak=Mathf.Max(Peak,y);
            if(Tick>=650 && Tick<=900) HoverError=Mathf.Max(HoverError,Mathf.Abs(y-Height));
            StableSteps=Tick>1400 && Mathf.Abs(y)<.03f && Mathf.Abs(Speed)<.05f ? StableSteps+1 : 0;
        }
    }

    public sealed class SpuasPhysicsLab : MonoBehaviour
    {
        const string Key="Spuas.P1.launch";
        const int Layer=30;
        VerticalTest test;
        IFlightModel model;
        Transform drone;
        readonly Transform[] blades=new Transform[4];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();
        bool paused;
        double pending;
        float angle;
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Run vertical test")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P1 | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P1 "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var host=new GameObject("SPUAS vertical test");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasPhysicsLab>();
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
            var pad=Node("Level pad",transform,new Vector3(0,-.1f,0));
            pad.AddComponent<BoxCollider>().size=new Vector3(10,.2f,10);
            var vehicle=Node("Test vehicle",transform,Vector3.up*.7f);
            drone=vehicle.transform;
            vehicle.AddComponent<BoxCollider>().size=new Vector3(.9f,.4f,.9f);
            var rb=vehicle.AddComponent<Rigidbody>();
            rb.mass=VerticalTest.Mass; rb.useGravity=true; rb.linearDamping=0;
            rb.constraints=RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
            model=new PhysXFlightModel(lab.GetPhysicsScene(),rb);
            var dark=Paint("172636"); var panel=Paint("284458"); var light=Paint("DBF1FC");
            var cyan=Paint("3CDAD0"); var gold=Paint("FFB556"); var grid=Paint("3B5C70");
            Part(pad.transform,Vector3.zero,new Vector3(10,.2f,10),panel);
            for(int i=-5;i<=5;i++)
            {
                Part(transform,new Vector3(i,.002f,0),new Vector3(.012f,.003f,10),grid);
                Part(transform,new Vector3(0,.002f,i),new Vector3(10,.003f,.012f),grid);
            }
            Part(transform,new Vector3(0,.006f,0),new Vector3(2.6f,.003f,2.6f),gold,PrimitiveType.Cylinder);
            Part(transform,new Vector3(0,.013f,0),new Vector3(2.49f,.003f,2.49f),dark,PrimitiveType.Cylinder);
            for(int i=-1;i<=1;i++)
                Part(transform,new Vector3(.32f*i,.02f,0),new Vector3(i==0?.64f:.09f,.004f,i==0?.09f:1),light);
            Part(transform,new Vector3(1.7f,2,0),new Vector3(.025f,4,.025f),grid);
            for(int i=0;i<=16;i++)
                Part(transform,new Vector3(1.7f,i*.25f,0),new Vector3(i%4==0?.32f:.12f,.024f,.03f),i==12?cyan:light);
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
            var cam=Node("Lab camera",transform,new Vector3(3.4f,3.65f,-8.5f)).AddComponent<Camera>();
            cam.transform.LookAt(new Vector3(-.65f,1.65f,0));
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.037f,.081f,.13f);
            cam.depth=100; cam.cullingMask=1<<Layer; cam.fieldOfView=35;
            Physics.SyncTransforms();
            Restart();
        }
        void Restart()
        {
            test=new VerticalTest(model);
            paused=false; pending=0; angle=0;
            Debug.Log("SPUAS P1 | Started vertical test | 100 Hz | isolated PhysX scene");
        }
        void Update()
        {
            if(test==null || paused || test.Done) return;
            pending+=Math.Min(.25,Time.unscaledDeltaTime);
            while(pending>=VerticalTest.Dt && !test.Done)
            {
                test.Advance();
                pending-=VerticalTest.Dt;
                angle=(angle+Mathf.Sqrt(test.Lift)*3f)%360;
            }
            for(int i=0;i<4;i++) blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+45*i,0);
            if(test.Done) Debug.Log("SPUAS P1 | "+test.Report);
        }
        void OnGUI()
        {
            if(test==null) return;
            float s=Mathf.Min(Screen.width/800f,Screen.height/450f);
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            var title=new GUIStyle(GUI.skin.label){fontSize=21,fontStyle=FontStyle.Bold};
            var body=new GUIStyle(GUI.skin.label){fontSize=15};
            GUI.Box(new Rect(16,16,248,259),"");
            GUI.Label(new Rect(30,28,225,25),"SPUAS2   /   PHYSX   •   P1",body);
            GUI.Label(new Rect(30,57,225,32),test.Phase,title);
            GUI.Label(new Rect(30,98,230,115),$"Time           {test.TimeS:F2} / 16 s\nClearance   {test.Clearance:F2} m\nVertical       {test.Speed:F2} m/s\nLift              {test.Lift:F2} N\nPeak           {test.Peak:F2} m",body);
            GUI.enabled=!test.Done;
            if(GUI.Button(new Rect(30,226,100,32),paused?"Resume":"Pause")) paused=!paused;
            GUI.enabled=true;
            if(GUI.Button(new Rect(140,226,106,32),"Restart")) Restart();
            GUI.Label(new Rect(20,Screen.height/s-38,770,30),test.Done?test.Report:"Vertical axis only    /    1.5 kg    /    3 m hover    /    100 Hz    /    Stop Play Mode to exit",body);
            GUI.matrix=old;
        }
        void OnDestroy() { foreach(var mat in materials) if(mat) Destroy(mat); }
    }
}

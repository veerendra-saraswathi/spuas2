// SPUAS2 P2 | Free rigid-body response test. Requires SpuasPhysicsLab.cs.
// Lab inputs are prescribed forces and moments, not a rotor or autopilot model.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Spuas.Lab
{

    public sealed class AxisTrial
    {
        public const float Dt=.01f, Mass=1.5f, Inertia=.2f;
        public const int Length=200, Cases=7;
        public static readonly Vector3 Origin=new Vector3(0,1.55f,0);
        public static readonly string[] Names={"X   Lateral","Y   Vertical","Z   Longitudinal",
            "Pitch   X","Yaw   Y","Roll   Z","Combined   XYZ"};
        static readonly Vector3[] Axis={Vector3.right,Vector3.up,Vector3.forward};
        readonly IFlightModel model;
        public readonly string[] results=new string[Cases];
        public int Steps {get;private set;}
        public int Passed {get;private set;}
        public bool Done=>Steps==Cases*Length;
        public int Current=>Math.Min(Steps/Length,Cases-1);
        public FlightState State=>model.State;
        float posError, angleError, speedError, rateError;
        bool ok;
        public AxisTrial(IFlightModel flight)
        {
            model=flight;
            model.Reset(Origin,Quaternion.identity);
        }
        // Each 0.5 s quarter alternates acceleration, braking, reversal and braking.
        // The reference path is the exact continuous solution for constant acceleration.
        public void Advance()
        {
            if(Done)return;
            int i=Current,n=Steps%Length;
            if(n==0)
            {
                posError=angleError=speedError=rateError=0; ok=true;
                model.Reset(Origin,Quaternion.identity);
            }
            Vector3 dir=i==6?new Vector3(1,1,1).normalized:i<3?Axis[i]:Vector3.zero;
            Vector3 spin=i==6?new Vector3(1,-1,1).normalized:i>=3?Axis[i-3]:Vector3.zero;
            float sign=n<50||n>=150?1:-1;
            var q=State.attitude;
            // Gravity remains active. A lab support force balances standard gravity.
            var force=Quaternion.Inverse(q)*(Mass*(9.81f*Vector3.up+4f*sign*dir));
            model.Step(force,Inertia*sign*(120f*Mathf.Deg2Rad)*spin,Dt);
            Steps++;
            var state=State;
            float t=(n+1)*Dt, u=t<=1?t:2-t;
            float fraction=u<=.5f?2*u*u:1-2*(1-u)*(1-u);
            float slope=4*Mathf.Min(u,1-u)*(t<=1?1:-1);
            var target=spin.sqrMagnitude==0?Quaternion.identity:Quaternion.AngleAxis(30*fraction,spin);
            float dx=(state.position-Origin-dir*fraction).magnitude;
            float da=Quaternion.Angle(state.attitude,target);
            float dv=(state.velocity-dir*slope).magnitude;
            float dw=(state.angularVelocity-spin*(30*Mathf.Deg2Rad*slope)).magnitude;
            ok &= dx<.025f && da<1f && dv<.04f && dw<.04f;
            posError=Mathf.Max(posError,dx); angleError=Mathf.Max(angleError,da);
            speedError=Mathf.Max(speedError,dv); rateError=Mathf.Max(rateError,dw);
            if(n!=Length-1)return;
            if(ok)Passed++;
            results[i]=ok?"PASS":"FAIL";
            Debug.Log($"SPUAS P2 | {Names[i]} | {results[i]} | max errors {posError:F4} m, {angleError:F3} deg, {speedError:F4} m/s, {rateError:F4} rad/s");
            if(Done)Debug.Log($"SPUAS P2 | {(Passed==Cases?"PASS":"FAIL")} | {Passed}/{Cases} checks | {Steps} steps | 100 Hz");
        }
    }

    public sealed class SpuasSixAxisLab : MonoBehaviour
    {
        const string Key="Spuas.P2.launch";
        const int Layer=30;
        AxisTrial test;
        IFlightModel model;
        Transform drone;
        readonly Transform[] blades=new Transform[4];
        readonly System.Collections.Generic.List<Material> materials=new System.Collections.Generic.List<Material>();
        bool paused;
        double pending;
        float angle;
        Scene lab;
#if UNITY_EDITOR
        [MenuItem("Tools/SPUAS/Physics lab/Run six-axis test")]
        static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("SPUAS P2 | Stop Play Mode before starting the lab."); return; }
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
            var scene=SceneManager.CreateScene("SPUAS P2 "+Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var host=new GameObject("SPUAS six-axis test");
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<SpuasSixAxisLab>();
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
            var vehicle=Node("Free test body",transform,AxisTrial.Origin);
            drone=vehicle.transform;
            vehicle.AddComponent<BoxCollider>().size=new Vector3(.9f,.4f,.9f);
            var rb=vehicle.AddComponent<Rigidbody>();
            rb.mass=AxisTrial.Mass; rb.useGravity=true;
            rb.linearDamping=rb.angularDamping=rb.sleepThreshold=0;
            rb.constraints=RigidbodyConstraints.None;
            rb.inertiaTensorRotation=Quaternion.identity;
            rb.inertiaTensor=Vector3.one*AxisTrial.Inertia;
            model=new PhysXFlightModel(lab.GetPhysicsScene(),rb);
            var pad=Node("Visual reference",transform,new Vector3(0,-.1f,0));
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
            var cam=Node("Lab camera",transform,new Vector3(3.5f,4.2f,-6.7f)).AddComponent<Camera>();
            cam.transform.LookAt(new Vector3(-.8f,1.45f,0));
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.037f,.081f,.13f);
            cam.depth=100; cam.cullingMask=1<<Layer; cam.fieldOfView=34;
            Physics.SyncTransforms();
            Restart();
        }
        void Restart()
        {
            test=new AxisTrial(model);
            paused=false; pending=0; angle=0;
            Debug.Log("SPUAS P2 | Started six-axis test | 100 Hz | isolated PhysX scene");
        }
        void Update()
        {
            if(test==null || paused || test.Done) return;
            pending+=Math.Min(.25,Time.unscaledDeltaTime);
            while(pending>=AxisTrial.Dt && !test.Done)
            {
                test.Advance();
                pending-=AxisTrial.Dt;
                angle=(angle+6f)%360;
            }
            for(int i=0;i<4;i++) blades[i].localRotation=Quaternion.Euler(0,(i==0||i==3?angle:-angle)+45*i,0);

        }
        void OnGUI()
        {
            if(test==null)return;
            float s=Mathf.Max(.01f,Mathf.Min(Screen.width/840f,Screen.height/480f));
            var old=GUI.matrix; var enabled=GUI.enabled;
            GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            var label=new GUIStyle(GUI.skin.label){fontSize=15};
            var heading=new GUIStyle(label){fontSize=20,fontStyle=FontStyle.Bold};
            var bg=GUI.color;
            GUI.color=new Color(.04f,.09f,.14f,.96f);
            GUI.DrawTexture(new Rect(14,14,245,373),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Label(new Rect(28,24,220,30),"SPUAS2    /    P2",heading);
            GUI.Label(new Rect(28,56,220,27),$"PhysX     {test.Steps*.01f:F2} / 14 s",label);
            for(int i=0;i<AxisTrial.Cases;i++)
            {
                string state=test.results[i]??(i==test.Current?"RUN":"—");
                float y=95+29*i;
                GUI.color=state=="PASS"?new Color(.26f,.9f,.8f):state=="FAIL"?new Color(1,.47f,.4f):state=="RUN"?new Color(1,.76f,.35f):Color.white;
                GUI.Label(new Rect(28,y,165,26),AxisTrial.Names[i],label);
                GUI.Label(new Rect(196,y,60,26),state,label);
            }
            GUI.color=Color.white;
            GUI.Label(new Rect(28,302,220,25),$"{test.Passed} / 7 passed    •    {test.Steps} steps",label);
            GUI.enabled=!test.Done;
            if(GUI.Button(new Rect(28,340,100,30),paused?"Resume":"Pause")) paused=!paused;
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(140,340,100,30),"Restart")) Restart();
            var p=test.State.position-AxisTrial.Origin;
            GUI.Label(new Rect(20,Screen.height/s-43,810,32),
                $"Offset (m)   X {p.x:F2}   Y {p.y:F2}   Z {p.z:F2}      •      Rotation {Quaternion.Angle(Quaternion.identity,test.State.attitude):F1}°      •      Lab forces, gravity balanced",label);
            GUI.color=bg; GUI.matrix=old;
        }
        void OnDestroy() { foreach(var mat in materials) if(mat) Destroy(mat); }
    }
}

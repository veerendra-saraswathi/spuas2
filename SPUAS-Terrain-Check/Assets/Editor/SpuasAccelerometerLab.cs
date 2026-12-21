using UnityEngine;
using UnityEditor;
using Spuas.Sensors;
using Trial = Spuas.Sensors.AccelerometerTrial;

public sealed class SpuasAccelerometerLab : EditorWindow
{
    Vector3 bias=new Vector3(.12f,-.08f,.05f);
    float noise=.06f;
    int frame=Trial.Last;
    bool running;
    double start;
    Trial trial;
    readonly Vector3[] points=new Vector3[Trial.Last+1];
    static readonly Color Blue=new Color(.25f,.84f,1), Amber=new Color(1,.69f,.22f);

    [MenuItem("Tools/SPUAS/Sensor lab/Accelerometer")]
    static void Open(){
        var w=GetWindow<SpuasAccelerometerLab>("Accelerometer");
        w.minSize=new Vector2(530,510);
    }
    void OnEnable(){running=false;Build();}
    void Build()=>trial=new Trial(bias.x,bias.y,bias.z,noise);
    void Update(){
        if(!running)return;
        int next=Mathf.Clamp((int)((EditorApplication.timeSinceStartup-start)*Trial.Hz),0,Trial.Last);
        if(next!=frame){frame=next;Repaint();}
        if(frame==Trial.Last)running=false;
    }
    void OnGUI(){
        GUILayout.Space(6);
        GUILayout.Label("Accelerometer   /   Upright test stand   /   25 Hz",EditorStyles.boldLabel);
        GUILayout.Label("Specific force in m/s². At rest Y reads +9.81. Each axis moves in turn.",EditorStyles.miniLabel);
        EditorGUI.BeginChangeCheck();
        using(new EditorGUILayout.HorizontalScope()){
            GUILayout.Label("Bias",GUILayout.Width(44));
            for(int a=0;a<3;a++){
                GUILayout.Label("XYZ"[a].ToString(),GUILayout.Width(14));
                float value=EditorGUILayout.FloatField(bias[a],GUILayout.MinWidth(50));
                if(float.IsFinite(value))bias[a]=Mathf.Clamp(value,-1,1);
            }
        }
        noise=EditorGUILayout.Slider("Noise SD (m/s²)",noise,0,.5f);
        if(EditorGUI.EndChangeCheck()){
            if(!float.IsFinite(noise))noise=0;
            Build();
        }
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button(running?"Pause":frame==Trial.Last?"Replay":"Play")){
                if(frame==Trial.Last)frame=0;
                running=!running;
                start=EditorApplication.timeSinceStartup-frame/(double)Trial.Hz;
            }
            if(GUILayout.Button("Reset")){running=false;frame=0;}
            if(GUILayout.Button("Ideal")){bias=Vector3.zero;noise=0;Build();}
            if(GUILayout.Button("Example")){bias=new Vector3(.12f,-.08f,.05f);noise=.06f;Build();}
            if(GUILayout.Button("Export CSV")){
                running=false;
                string path=EditorUtility.SaveFilePanel("Export through current sample","","accelerometer.csv","csv");
                if(!string.IsNullOrEmpty(path)){
                    try{using var writer=new System.IO.StreamWriter(path);trial.Export(writer,frame);}
                    catch(System.Exception ex){ShowNotification(new GUIContent(ex.Message));}
                }
            }
        }
        int next=EditorGUILayout.IntSlider("Sample",frame,0,Trial.Last);
        if(next!=frame){running=false;frame=next;}
        GUILayout.Label($"{frame/(float)Trial.Hz:F2} s    ·    {frame+1} samples per axis    ·    Blue reference    /    Amber reading",EditorStyles.boldLabel);
        Rect area=GUILayoutUtility.GetRect(300,290,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
        if(Event.current.type==EventType.Repaint)
            for(int axis=0;axis<3;axis++)Chart(new Rect(area.x,area.y+axis*area.height/3,area.width,area.height/3-3),axis);
        GUILayout.Label("Errors and CSV cover the trace through the cursor. Bias range ±1 m/s².",EditorStyles.miniLabel);
    }
    void Chart(Rect r,int a){
        EditorGUI.DrawRect(r,new Color(.04f,.08f,.13f));
        var metrics=trial.Metrics(a,frame);
        GUI.Label(new Rect(r.x+8,r.y+2,r.width-10,20),
            $"{"XYZ"[a]}     Ref  {trial.Reference[a,frame]:F2}     Read  {trial.Reading[a,frame]:F2}     Mean error  {metrics.mean:F3}     RMSE  {metrics.rms:F3}",EditorStyles.whiteMiniLabel);
        Rect p=new Rect(r.x+48,r.y+26,r.width-72,r.height-48);
        float centre=a==1?Trial.Gravity:0;
        float X(int i)=>p.x+p.width*i/Trial.Last;
        float Y(float v)=>p.center.y-(v-centre)*p.height/10;
        Color old=Handles.color;
        Handles.color=new Color(1,1,1,.18f);
        for(int k=-4;k<=4;k+=4){
            float y=Y(centre+k);
            GUI.Label(new Rect(r.x+4,y-9,43,18),$"{centre+k:F2}",EditorStyles.whiteMiniLabel);
            Handles.DrawLine(new Vector3(p.x,y),new Vector3(p.xMax,y));
        }
        for(int t=0;t<=12;t+=3){
            float x=X(t*Trial.Hz);
            Handles.DrawLine(new Vector3(x,p.y),new Vector3(x,p.yMax));
            GUI.Label(new Rect(x-9,p.yMax,36,18),t+" s",EditorStyles.whiteMiniLabel);
        }
        void Trace(float[,] data,Color ink,float width){
            Handles.color=ink;
            for(int i=0;i<=frame;i++)points[i]=new Vector3(X(i),Y(data[a,i]));
            if(frame>0)Handles.DrawAAPolyLine(width,frame+1,points);
            EditorGUI.DrawRect(new Rect(X(frame)-2,Y(data[a,frame])-2,4,4),ink);
        }
        Trace(trial.Reference,Blue,3);
        Trace(trial.Reading,Amber,1.5f);
        Handles.color=old;
        EditorGUI.DrawRect(new Rect(X(frame),p.y,1,p.height),Color.white);
    }
}

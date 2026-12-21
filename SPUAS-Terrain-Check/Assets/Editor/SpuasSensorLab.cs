using UnityEngine;
using UnityEditor;
using Spuas.Sensors;

public sealed class SpuasSensorLab : EditorWindow
{
    float bias=.3f, noise=.15f;
    bool gap=true, playing;
    int frame=AltimeterTrial.Last;
    double start;
    AltimeterTrial trial;
    static readonly Color Truth=new Color(.22f,.84f,1), Measured=new Color(1,.68f,.21f);

    [MenuItem("Tools/SPUAS/Sensor lab/Altimeter")]
    static void Open(){
        var w=GetWindow<SpuasSensorLab>("Altimeter");
        w.minSize=new Vector2(500,390);
    }
    void OnEnable(){playing=false;Build();}
    void Build(){trial=new AltimeterTrial(bias,noise,gap);}
    void Update(){
        if(!playing)return;
        int next=Mathf.Clamp((int)((EditorApplication.timeSinceStartup-start)*SyntheticAltimeter.Hz),0,AltimeterTrial.Last);
        if(next!=frame){frame=next;Repaint();}
        if(frame==AltimeterTrial.Last)playing=false;
    }
    void OnGUI(){
        GUILayout.Space(8);
        GUILayout.Label("Synthetic altimeter   /   10 Hz",EditorStyles.boldLabel);
        GUILayout.Label("Height relative to the test stand base. Adjusting settings regenerates the trace.",EditorStyles.wordWrappedMiniLabel);
        EditorGUI.BeginChangeCheck();
        bias=EditorGUILayout.Slider("Bias (m)",bias,-2,2);
        noise=EditorGUILayout.Slider("Noise SD (m)",noise,0,1);
        gap=EditorGUILayout.ToggleLeft("Drop readings from 9 to 11 seconds",gap);
        if(EditorGUI.EndChangeCheck())Build();
        using(new EditorGUILayout.HorizontalScope()){
            if(GUILayout.Button(playing?"Pause":frame==AltimeterTrial.Last?"Replay":"Play")){
                if(frame==AltimeterTrial.Last)frame=0;
                playing=!playing;
                start=EditorApplication.timeSinceStartup-frame/(double)SyntheticAltimeter.Hz;
            }
            if(GUILayout.Button("Reset")){playing=false;frame=0;}
            if(GUILayout.Button("Ideal")){bias=noise=0;gap=false;Build();}
            if(GUILayout.Button("Example")){bias=.3f;noise=.15f;gap=true;Build();}
            if(GUILayout.Button("Export CSV")){
                string path=EditorUtility.SaveFilePanel("Export through current sample","","altimeter.csv","csv");
                if(path.Length>0){
                    try{using var writer=new System.IO.StreamWriter(path);trial.Export(writer,frame);}
                    catch(System.Exception ex){ShowNotification(new GUIContent(ex.Message));}
                }
            }
        }
        int next=EditorGUILayout.IntSlider("Sample",frame,0,AltimeterTrial.Last);
        if(next!=frame){playing=false;frame=next;}
        string reading=float.IsNaN(trial.Reading[frame])?"Missing":$"{trial.Reading[frame]:F2} m";
        GUILayout.Label($"{frame/(float)SyntheticAltimeter.Hz:F1} s     Reference  {trial.Reference[frame]:F2} m     Reading  {reading}",EditorStyles.boldLabel);
        var rect=GUILayoutUtility.GetRect(200,120,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
        if(Event.current.type==EventType.Repaint)Graph(rect);
        var m=trial.Metrics(frame);
        GUILayout.Label($"Valid  {m.valid}/{frame+1}      Mean error  {m.mean:F3} m      RMSE  {m.rms:F3} m",EditorStyles.boldLabel);
        GUILayout.Label("Statistics and export cover samples through the cursor. Missing readings are excluded from errors.",EditorStyles.wordWrappedMiniLabel);
        GUILayout.Space(6);
    }
    void Graph(Rect r){
        EditorGUI.DrawRect(r,new Color(.04f,.08f,.13f));
        var p=new Rect(r.x+45,r.y+32,r.width-70,r.height-58);
        float X(int i)=>p.x+p.width*i/AltimeterTrial.Last;
        float Y(float h)=>p.yMax-p.height*(h+6)/22;
        var old=Handles.color;
        var text=new GUIStyle(EditorStyles.whiteMiniLabel);
        void Label(float x,float y,string s,Color c){
            text.normal.textColor=c;GUI.Label(new Rect(x,y,120,18),s,text);
        }
        Label(p.x,r.y+5,"Reference",Truth);Label(p.x+105,r.y+5,"Reading",Measured);
        if(gap){
            EditorGUI.DrawRect(new Rect(X(90),p.y,X(110)-X(90),p.height),new Color(1,.4f,.2f,.14f));
            Label(X(90),r.y+5,"Gap",Color.white);
        }
        Handles.color=new Color(1,1,1,.18f);
        for(int h=-5;h<=15;h+=5){
            Handles.DrawLine(new Vector3(p.x,Y(h)),new Vector3(p.xMax,Y(h)));
            Label(r.x+5,Y(h)-8,h+" m",Color.white);
        }
        for(int i=0;i<=200;i+=50)Label(X(i)-9,p.yMax+3,(i/10)+" s",Color.white);
        void Trace(float[] values,Color c,float width){
            Handles.color=c;
            for(int i=1;i<=frame;i++){
                if(float.IsNaN(values[i-1])||float.IsNaN(values[i]))continue;
                Handles.DrawLine(new Vector3(X(i-1),Y(values[i-1])),new Vector3(X(i),Y(values[i])),width);
            }
        }
        Trace(trial.Reference,Truth,3);
        Trace(trial.Reading,Measured,1.5f);
        Handles.color=old;
        EditorGUI.DrawRect(new Rect(X(frame),p.y,1,p.height),Color.white);
    }
}

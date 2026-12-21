using UnityEngine;
using UnityEditor;
using Spuas.Scenarios;

internal sealed class SpuasTelemetryPanel
{
    static readonly Color[] Ink={new Color(.23f,.85f,1),new Color(1,.74f,.29f),
        new Color(.45f,.94f,.64f),new Color(.88f,.64f,1)};
    static readonly string[] Labels={"Height above start cell · m","3D speed · m/s","Climb · m/s","Est. charge · %","Nearest drone · m"};
    readonly Vector3[] points=new Vector3[Spuas.Lab.F450Stream.Count];
    static float Value(FlightLog.Sample s,int metric)=>metric switch {
        0=>s.AboveCell,1=>s.Speed,2=>s.Climb,3=>s.Charge,_=>s.Nearest
    };
    public int Draw(Rect r,ScenarioFlight flight,Layout layout,int selected)
    {
        var log=flight.Log;
        EditorGUI.DrawRect(r,new Color(.065f,.10f,.145f));
        if(flight.Available==0){
            GUI.Label(r,"Waiting for all streams…",EditorStyles.centeredGreyMiniLabel);
            return selected;
        }
        var old=GUI.contentColor;
        GUI.contentColor=Color.white;
        float col=(r.width-120)/5;
        void Cell(int j,int row,string text){
            GUI.Label(new Rect(r.x+120+j*col,r.y+6+row*20,col,19),text,EditorStyles.whiteMiniLabel);
        }
        Cell(0,0,"Height m");Cell(1,0,"3D m/s");Cell(2,0,"Up m/s");Cell(3,0,"Est. %");Cell(4,0,"Near km");
        for(int i=0;i<log.Count;i++){
            var line=new Rect(r.x+6,r.y+26+20*i,r.width-12,20);
            if(i==selected)EditorGUI.DrawRect(line,new Color(.16f,.23f,.31f));
            EditorGUI.DrawRect(new Rect(line.x+3,line.y+4,4,12),Ink[i]);
            GUI.Label(new Rect(line.x+12,line.y,104,20),$"D{i+1}   {layout[i].Profile}",EditorStyles.whiteMiniLabel);
            var s=log.Read(flight.Frame,i);
            for(int j=0;j<4;j++)Cell(j,i+1,Value(s,j).ToString("F2"));
            Cell(4,i+1,s.Peer<0?"—":$"{s.Nearest/1000:F2}");
            if(GUI.Button(line,GUIContent.none,GUIStyle.none))selected=i;
        }
        float top=r.y+34+log.Count*20, h=(r.yMax-top-23)/5;
        for(int m=0;m<5;m++){
            float y=top+h*m;
            GUI.Label(new Rect(r.x+9,y,r.width-20,18),Labels[m],EditorStyles.whiteMiniLabel);
            if(m==4 && log.Count==1){
                GUI.Label(new Rect(r.x+10,y+19,250,20),"Requires two vehicles",EditorStyles.whiteMiniLabel);
                continue;
            }
            var plot=new Rect(r.x+66,y+20,r.width-79,h-25);
            if(Event.current.type==EventType.Repaint)Plot(plot,flight,m,selected);
        }
        GUI.Label(new Rect(r.x+65,r.yMax-22,70,20),"0 s",EditorStyles.whiteMiniLabel);
        GUI.Label(new Rect(r.xMax-62,r.yMax-22,60,20),$"{flight.Seconds:F2} s",EditorStyles.whiteMiniLabel);
        GUI.contentColor=old;
        return selected;
    }
    void Plot(Rect p,ScenarioFlight flight,int metric,int selected)
    {
        var log=flight.Log;
        int end=flight.Frame;
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        for(int i=0;i<log.Count;i++)
            for(int f=0;f<=end;f++){
                float n=Value(log.Read(f,i),metric);
                low=Mathf.Min(low,n);high=Mathf.Max(high,n);
            }
        if(high-low<.1f){low-=.05f;high+=.05f;}
        EditorGUI.DrawRect(p,new Color(.095f,.145f,.20f));
        string Tick(float x)=>x.ToString(Mathf.Abs(x)>=1000?"F0":"F2");
        GUI.Label(new Rect(p.x-57,p.y-4,56,18),Tick(high),EditorStyles.whiteMiniLabel);
        GUI.Label(new Rect(p.x-57,p.yMax-14,56,18),Tick(low),EditorStyles.whiteMiniLabel);
        var saved=Handles.color;
        for(int k=1;k<=log.Count;k++){
            int i=(Mathf.Max(0,selected)+k)%log.Count;
            for(int f=0;f<=end;f++){
                float value=Value(log.Read(f,i),metric);
                points[f]=new Vector3(p.x+p.width*f/Mathf.Max(1,end),p.yMax-p.height*(value-low)/(high-low),0);
            }
            Handles.color=Ink[i];
            if(end>0)Handles.DrawAAPolyLine(i==selected?3f:1.6f,end+1,points);
            EditorGUI.DrawRect(new Rect(points[end].x-2,points[end].y-2,4,4),Ink[i]);
        }
        Handles.color=saved;
    }
}

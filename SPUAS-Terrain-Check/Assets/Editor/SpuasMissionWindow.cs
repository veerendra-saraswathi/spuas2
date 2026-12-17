using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Spuas.Import;

public sealed class SpuasMissionWindow : EditorWindow
{
    Waypoint[] points;
    string source, error;
    Vector2 scroll;
    int selected;
    static string Demo => Path.GetFullPath(Path.Combine(Application.dataPath,"../../examples/preview-mission.txt"));

    [MenuItem("Tools/SPUAS/Mission import preview")]
    public static void Open()
    {
        var win=GetWindow<SpuasMissionWindow>("Mission preview");
        win.minSize=new Vector2(620,400);
        if(win.points==null) win.Read(Demo);
        win.Show();
    }

    void Read(string path)
    {
        if(string.IsNullOrEmpty(path))return;
        points=null; error=null; selected=0; scroll=Vector2.zero;
        source=Path.GetFileName(path);
        try {
            points=Mission.Load(path);
            Debug.Log($"SPUAS WPL | {source} | {points.Length} waypoints | preview only");
        }
        catch(Exception e) when(e is IOException || e is FormatException || e is ArgumentException || e is UnauthorizedAccessException)
        { error=e.Message; }
        Repaint();
    }

    void OnGUI()
    {
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)){
            if(GUILayout.Button("Open mission…",EditorStyles.toolbarButton))
                Read(EditorUtility.OpenFilePanel("Open QGC WPL 110",Path.GetDirectoryName(Demo),""));
            if(GUILayout.Button("Load example",EditorStyles.toolbarButton))Read(Demo);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Read-only   /   QGC WPL 110",EditorStyles.miniLabel);
        }
        GUILayout.Label(source??"Choose a file",EditorStyles.boldLabel);
        if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Error);
        if(points==null)return;
        GUILayout.Label($"{points.Length} waypoints    /    North up    /    Local schematic",EditorStyles.miniLabel);
        Rect map=GUILayoutUtility.GetRect(100,150,GUILayout.ExpandWidth(true));
        if(Event.current.type==EventType.Repaint)DrawMap(map);
        var p=points[selected];
        GUILayout.Label($"#{selected}    Current {(p.Current?"yes":"no")}    Auto-continue {(p.AutoContinue?"yes":"no")}    Parameters  {p.P1:G}  /  {p.P2:G}  /  {p.P3:G}  /  {p.P4:G}",EditorStyles.wordWrappedLabel);
        Row("Index","Latitude","Longitude","Height (m)","Reference");
        scroll=EditorGUILayout.BeginScrollView(scroll);
        foreach(var w in points){
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Toggle(w.Index==selected,w.Index.ToString(),"Button",GUILayout.Width(65))) selected=w.Index;
                Cells(w.Latitude.ToString("F7"),w.Longitude.ToString("F7"),w.Altitude.ToString("F2"),w.Reference);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    static void Row(string id,string lat,string lon,string alt,string reference)
    {
        using(new EditorGUILayout.HorizontalScope()){
            GUILayout.Label(id,EditorStyles.boldLabel,GUILayout.Width(65));
            Cells(lat,lon,alt,reference);
        }
    }
    static void Cells(string lat,string lon,string alt,string reference)
    {
        GUILayout.Label(lat,GUILayout.Width(130)); GUILayout.Label(lon,GUILayout.Width(130));
        GUILayout.Label(alt,GUILayout.Width(120)); GUILayout.Label(reference,GUILayout.Width(100));
    }
    void DrawMap(Rect r)
    {
        EditorGUI.DrawRect(r,new Color(.04f,.09f,.14f));
        double west=180,east=-180,south=90,north=-90;
        foreach(var w in points){
            west=Math.Min(west,w.Longitude);east=Math.Max(east,w.Longitude);
            north=Math.Max(north,w.Latitude);south=Math.Min(south,w.Latitude);
        }
        if(east-west>180){GUI.Label(r,"Longitude span exceeds local preview range. See table below.");return;}
        double factor=Math.Cos((north+south)*Math.PI/360);
        double scale=Math.Min((r.width-48)/Math.Max(1e-9,(east-west)*factor),(r.height-48)/Math.Max(1e-9,north-south));
        Vector2 Point(Waypoint w)=>r.center+new Vector2((float)((w.Longitude-(east+west)/2)*factor*scale),(float)(((north+south)/2-w.Latitude)*scale));
        Handles.BeginGUI();
        var old=Handles.color;
        Handles.color=new Color(.3f,.85f,.8f);
        for(int i=1;i<points.Length;i++) Handles.DrawLine(Point(points[i-1]),Point(points[i]));
        foreach(var w in points){
            var pos=Point(w);
            EditorGUI.DrawRect(new Rect(pos.x-4,pos.y-4,8,8),w.Index==selected?Color.yellow:Color.cyan);
            if(points.Length<=30)GUI.Label(new Rect(pos.x+5,pos.y-18,35,20),w.Index.ToString(),EditorStyles.whiteLabel);
        }
        Handles.color=old;
        Handles.EndGUI();
    }
}

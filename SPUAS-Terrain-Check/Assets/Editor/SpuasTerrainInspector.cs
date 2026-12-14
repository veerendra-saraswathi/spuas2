using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpuasTerrainInspector : EditorWindow
{
    const string ScenePath = "Assets/LuxembourgTerrain-ImportCheck.unity";
    const string ModelPath = "Assets/LuxembourgTerrain.obj";
    const int Side = 9;
    Transform rootTransform;
    Vector3[] points;
    Vector3 marker;
    string coordinates, height, message;
    [MenuItem("Tools/SPUAS/Inspect terrain")]
    static void Open()
    {
        var w = GetWindow<SpuasTerrainInspector>("Inspect terrain");
        w.minSize = new Vector2(325,185);
        w.Load();
    }
    void OnEnable() => SceneView.duringSceneGui += Draw;
    void OnDisable()
    {
        SceneView.duringSceneGui -= Draw;
        SceneView.RepaintAll();
    }
    bool Ready => rootTransform && rootTransform.gameObject.scene == SceneManager.GetActiveScene()
        && !EditorApplication.isPlayingOrWillChangePlaymode;
    void Load()
    {
        rootTransform = null;
        try { ReadMesh(); Centre(); }
        catch(Exception e) { message = e.Message; Debug.LogWarning("SPUAS inspector | " + message); }
        Repaint();
    }
    void ReadMesh()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) throw new InvalidOperationException("Open LuxembourgTerrain-ImportCheck first.");
        var root = Array.Find(scene.GetRootGameObjects(), obj => obj.name == "LuxembourgTerrain");
        if (!root) throw new InvalidOperationException("LuxembourgTerrain is missing.");
        var modelTransform = root.transform;
        var vertices = new List<Vector3>();
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            if (!mesh || AssetDatabase.GetAssetPath(mesh) != ModelPath) continue;
            foreach (var vertex in mesh.vertices)
                vertices.Add(modelTransform.InverseTransformPoint(filter.transform.TransformPoint(vertex)));
        }
        var grid = new List<Vector3>();
        foreach (var line in File.ReadLines(Path.Combine(Application.dataPath, "LuxembourgTerrain.obj")))
        {
            if (!line.StartsWith("v ", StringComparison.Ordinal)) continue;
            var fields = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            grid.Add(new Vector3(float.Parse(fields[1], CultureInfo.InvariantCulture),
                                 float.Parse(fields[2], CultureInfo.InvariantCulture),
                                 float.Parse(fields[3], CultureInfo.InvariantCulture)));
        }
        if (grid.Count != Side*Side) throw new InvalidOperationException("Expected the Luxembourg 9 x 9 mesh.");
        // Determine the OBJ importer's signed horizontal axes against all source vertices.
        Vector3[] matched = null;
        foreach (int sx in new[] {1,-1})
        foreach (int sz in new[] {1,-1})
        {
            var candidate = new Vector3[grid.Count];
            bool valid = true;
            for (int i=0; i<grid.Count; i++)
            {
                var p = grid[i];
                var target = new Vector3(sx*p.x,p.y,sz*p.z);
                int j = vertices.FindIndex(v => (v-target).sqrMagnitude < 0.0004f);
                if (j < 0) { valid = false; break; }
                candidate[i] = vertices[j];
            }
            if (valid) { matched = candidate; break; }
        }
        if (matched == null) throw new InvalidOperationException("Imported terrain differs from the source mesh.");
        points = matched;
        rootTransform = modelTransform;
    }
    void Centre() => ShowPoint(40,40,40,0,0);
    void ShowPoint(int a,int b,int c,double u,double v)
    {
        double w = 1-u-v;
        double row = (a/Side)*w+(b/Side)*u+(c/Side)*v;
        double col = (a%Side)*w+(b%Side)*u+(c%Side)*v;
        marker = points[a]*(float)w+points[b]*(float)u+points[c]*(float)v;
        // Interpolate the original GeoTIFF pixel centres on the same triangles as the track.
        double lat = 49.85416666666667-row/120.0, lon = 6.104166666666667+col/120.0;
        coordinates = FormattableString.Invariant($"{lat:F6}, {lon:F6}");
        height = FormattableString.Invariant($"{marker.y:F1} m");
        message = null;
        Debug.Log($"SPUAS terrain point | {coordinates} | {height}");
        Repaint();
        SceneView.RepaintAll();
    }
    void Pick(Ray ray)
    {
        float nearest = float.PositiveInfinity, u=0, v=0;
        int a=-1,b=0,c=0;
        void Test(int i,int j,int k)
        {
            Vector3 edge1 = points[j]-points[i], edge2 = points[k]-points[i];
            Vector3 p = Vector3.Cross(ray.direction,edge2);
            float det = Vector3.Dot(edge1,p);
            if (Math.Abs(det)<0.00001f) return;
            Vector3 delta = ray.origin-points[i];
            float x = Vector3.Dot(delta,p)/det;
            Vector3 q = Vector3.Cross(delta,edge1);
            float y = Vector3.Dot(ray.direction,q)/det;
            if (x < -0.00001f || y < -0.00001f || x+y > 1.00001f) return;
            float t = Vector3.Dot(edge2,q)/det;
            if (t<0 || t>=nearest) return;
            nearest=t; a=i; b=j; c=k; u=x; v=y;
        }
        for(int row=0;row<Side-1;row++)
        for(int col=0;col<Side-1;col++)
        {
            int i=row*Side+col;
            Test(i,i+1,i+Side);
            Test(i+Side+1,i+Side,i+1);
        }
        if(a>=0) ShowPoint(a,b,c,u,v);
        else { message="Outside mesh. Previous point retained."; Repaint(); }
    }
    void Draw(SceneView view)
    {
        if(!Ready) return;
        Event e = Event.current;
        if(e.shift && !e.alt && e.type==EventType.MouseDown && e.button==0 && GUIUtility.hotControl==0)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var inv = rootTransform.worldToLocalMatrix;
            Pick(new Ray(inv.MultiplyPoint3x4(ray.origin),inv.MultiplyVector(ray.direction)));
            e.Use();
        }
        if(e.type!=EventType.Repaint) return;
        Vector3 at=rootTransform.TransformPoint(marker);
        float size=HandleUtility.GetHandleSize(at);
        var previous=Handles.zTest;
        try
        {
            Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
            using(new Handles.DrawingScope(Color.black))
                Handles.DrawSolidDisc(at,view.camera.transform.forward,size*0.095f);
            using(new Handles.DrawingScope(new Color(1f,0.34f,0.2f)))
                Handles.DrawSolidDisc(at,view.camera.transform.forward,size*0.065f);
            Handles.Label(at+view.camera.transform.up*size*0.38f,height,EditorStyles.helpBox);
        }
        finally { Handles.zTest=previous; }
    }
    void OnGUI()
    {
        if(!Ready)
        {
            EditorGUILayout.HelpBox(message ?? "Open LuxembourgTerrain-ImportCheck in Edit mode.", MessageType.Info);
            if(GUILayout.Button("Load mesh")) Load();
            return;
        }
        EditorGUILayout.LabelField("Luxembourg  /  Ground elevation",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Shift-click the mesh in Scene view to inspect a point.",MessageType.Info);
        EditorGUILayout.LabelField("Latitude, longitude",coordinates);
        EditorGUILayout.LabelField("Mesh elevation",height);
        EditorGUILayout.LabelField("Approximate WGS84 location • interpolated terrain",EditorStyles.miniLabel);
        if(message!=null) EditorGUILayout.LabelField(message,EditorStyles.wordWrappedLabel);
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Centre sample")) Centre();
            if(GUILayout.Button("Copy coordinates")) EditorGUIUtility.systemCopyBuffer=coordinates;
        }
    }
}

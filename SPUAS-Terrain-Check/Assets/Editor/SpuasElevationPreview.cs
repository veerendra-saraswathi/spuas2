using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpuasElevationPreview : EditorWindow
{
    const string SceneFile = "Assets/LuxembourgTerrain-ImportCheck.unity";
    const string Model = "Assets/LuxembourgTerrain.obj";
    static readonly Color[] Stops = {
        new Color32(33,125,83,255), new Color32(246,209,88,255),
        new Color32(158,91,48,255), new Color32(255,255,255,255)
    };
    sealed class Part
    {
        public MeshFilter filter;
        public Mesh original, copy;
        public float[] metres;
    }
    readonly List<Part> parts = new List<Part>();
    Material paint;
    Texture2D ramp;
    Transform terrain;
    Bounds bounds;
    float low, high;
    bool visible = true;
    string error;

    [MenuItem("Tools/SPUAS/Terrain elevation")]
    static void Open()
    {
        var w = GetWindow<SpuasElevationPreview>("Terrain elevation");
        w.minSize = new Vector2(300, 204);
        w.Load(true);
    }

    void OnEnable()
    {
        SceneView.duringSceneGui += Draw;
        EditorApplication.playModeStateChanged += ModeChanged;
    }
    void ModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Clear();
    }
    void OnDisable()
    {
        SceneView.duringSceneGui -= Draw;
        EditorApplication.playModeStateChanged -= ModeChanged;
        Clear();
    }
    void Clear()
    {
        foreach (var p in parts) if (p.copy) DestroyImmediate(p.copy);
        parts.Clear();
        if (paint) DestroyImmediate(paint);
        if (ramp) DestroyImmediate(ramp);
        terrain = null;
        SceneView.RepaintAll();
    }
    static Color Shade(float t)
    {
        float x = Mathf.Clamp01(t) * 3f;
        int i = Mathf.Min(2, Mathf.FloorToInt(x));
        return Color.Lerp(Stops[i], Stops[i+1], x-i);
    }
    void Load(bool frame)
    {
        Clear();
        error = null;
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode and click Load elevation.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != SceneFile)
                throw new InvalidOperationException("Open LuxembourgTerrain-ImportCheck and click Load elevation.");
            var root = Array.Find(scene.GetRootGameObjects(), o => o.name == "LuxembourgTerrain");
            if (!root) throw new InvalidOperationException("LuxembourgTerrain is missing.");
            terrain = root.transform;
            low = float.PositiveInfinity;
            high = float.NegativeInfinity;
            int count = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = filter.sharedMesh;
                if (!src || AssetDatabase.GetAssetPath(src) != Model) continue;
                var vertices = src.vertices;
                if (vertices.Length == 0) continue;
                var p = new Part {filter=filter, original=src, metres=new float[vertices.Length]};
                parts.Add(p);
                for (int i=0; i<vertices.Length; i++)
                {
                    Vector3 world = filter.transform.TransformPoint(vertices[i]);
                    float y = terrain.InverseTransformPoint(world).y;
                    p.metres[i] = y;
                    low = Mathf.Min(low,y);
                    high = Mathf.Max(high,y);
                    if (count++ == 0) bounds = new Bounds(world,Vector3.zero);
                    else bounds.Encapsulate(world);
                }
                p.copy = Instantiate(src);
                p.copy.hideFlags = HideFlags.HideAndDontSave;
            }
            if (count == 0) throw new InvalidOperationException("No Luxembourg mesh found in this scene.");
            Shader shader = Shader.Find("Unlit/Transparent");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Unlit/Transparent shader unavailable.");
            const int width = 256;
            ramp = new Texture2D(width,1,TextureFormat.RGBA32,false) {
                hideFlags=HideFlags.HideAndDontSave, wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            };
            for(int i=0;i<width;i++) ramp.SetPixel(i,0,Shade(i/(width-1f)));
            ramp.Apply(false,true);
            paint = new Material(shader) {hideFlags=HideFlags.HideAndDontSave, mainTexture=ramp};
            foreach(var p in parts)
            {
                var uv = new Vector2[p.metres.Length];
                for(int i=0;i<uv.Length;i++)
                    uv[i] = new Vector2((0.5f+255f*Mathf.InverseLerp(low,high,p.metres[i]))/width,0.5f);
                p.copy.uv = uv;
            }
            visible = true;
            if (frame) Frame();
            Debug.Log($"SPUAS elevation ready | {low:0.##}–{high:0.##} m | {parts.Count} mesh parts");
        }
        catch(Exception e)
        {
            Clear();
            error = e.Message;
            Debug.LogWarning("SPUAS elevation | " + error);
        }
        Repaint();
        SceneView.RepaintAll();
    }
    void Frame()
    {
        var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
        view.rotation = Quaternion.Euler(90,0,0);
        view.orthographic = true;
        view.Frame(bounds,true);
        view.Repaint();
    }
    bool Ready() => terrain && paint && terrain.gameObject.scene == SceneManager.GetActiveScene()
        && !EditorApplication.isPlayingOrWillChangePlaymode;
    void Draw(SceneView view)
    {
        if (!visible || Event.current.type != EventType.Repaint || !Ready()) return;
        if (!paint.SetPass(0)) return;
        foreach(var p in parts)
        {
            if (!p.filter || !p.copy || p.filter.sharedMesh != p.original ||
                !p.filter.gameObject.activeInHierarchy) continue;
            // Lift the preview slightly to avoid depth flicker on the original surface.
            Matrix4x4 matrix = Matrix4x4.Translate(Vector3.up * 0.25f) * p.filter.transform.localToWorldMatrix;
            for (int i=0;i<p.copy.subMeshCount;i++) Graphics.DrawMeshNow(p.copy,matrix,i);
        }
    }
    void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Luxembourg  /  Terrain elevation", EditorStyles.boldLabel);
        if (!Ready())
        {
            EditorGUILayout.HelpBox(error ?? "Open the import-check scene in Edit mode.",MessageType.Info);
            if(GUILayout.Button("Load elevation")) Load(true);
            return;
        }
        EditorGUILayout.LabelField("Mesh height in metres",EditorStyles.miniLabel);
        Rect r = GUILayoutUtility.GetRect(1,22,GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint) GUI.DrawTexture(r,ramp);
        for(int i=0;i<4;i++)
        {
            float t=i/3f;
            Rect row=EditorGUILayout.GetControlRect(false,18);
            EditorGUI.DrawRect(new Rect(row.x+3,row.y+3,12,12),Stops[i]);
            GUI.Label(new Rect(row.x+24,row.y,row.width-24,18),
                $"{Mathf.Lerp(low,high,t):0.#} m");
        }
        EditorGUI.BeginChangeCheck();
        visible = EditorGUILayout.ToggleLeft("Show elevation in Scene view",visible);
        if(EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        if(GUILayout.Button("Frame terrain")) Frame();
    }
}

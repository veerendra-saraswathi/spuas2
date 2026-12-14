using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class TerrainImportProbe
{
    [Serializable] private class Request
    {
        public string id, model;
        public int triangles;
        public float width, depth, bottom, top;
    }

    private const string RequestFile = "terrain-check-request.json";
    private static double nextPoll;
    static TerrainImportProbe() { EditorApplication.update += Poll; }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        nextPoll = EditorApplication.timeSinceStartup + 1;
        if (!File.Exists(RequestFile)) return;
        var r = JsonUtility.FromJson<Request>(File.ReadAllText(RequestFile));
        if (r == null || string.IsNullOrEmpty(r.id) || SessionState.GetString("TerrainProbeId", "") == r.id) return;
        SessionState.SetString("TerrainProbeId", r.id);
        string result;
        try { result = Check(r); }
        catch (Exception ex) { result = "FAIL " + ex.Message; }
        File.WriteAllText("Logs/terrain-check-" + r.id + ".txt", result + Environment.NewLine);
        Debug.Log("SPUAS " + result);
    }

    private static string Check(Request r)
    {
        string assetPath = "Assets/" + r.model;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (!model) throw new IOException("Could not load " + assetPath);
        string scenePath = "Assets/" + Path.GetFileNameWithoutExtension(r.model) + "-ImportCheck.unity";
        bool fresh = !File.Exists(scenePath);
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        if (!scene.isLoaded) scene = fresh
            ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive)
            : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        GameObject obj = null;
        if (fresh) obj = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        else foreach (var root in scene.GetRootGameObjects())
            if (PrefabUtility.GetCorrespondingObjectFromSource(root) == model) { obj = root; break; }
        if (!obj) throw new IOException("Missing terrain in " + scenePath);
        var renderers = obj.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) throw new IOException("No mesh renderers");
        var b = renderers[0].bounds;
        foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
        long count = 0;
        foreach (var filter in obj.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            for (int i=0; i<mesh.subMeshCount; i++)
                if (mesh.GetTopology(i)==MeshTopology.Triangles) count += (long)mesh.GetIndexCount(i)/3;
        }
        if (fresh && !EditorSceneManager.SaveScene(scene,scenePath)) throw new IOException("Could not save scene");
        Selection.activeGameObject = obj;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        string report = $"scene={scenePath} triangles={count} width={b.size.x:F3} depth={b.size.z:F3} minY={b.min.y:F3} maxY={b.max.y:F3} m";
        bool ok = count==r.triangles && Mathf.Abs(b.size.x-r.width)<=0.05f &&
            Mathf.Abs(b.size.z-r.depth)<=0.05f && Mathf.Abs(b.min.y-r.bottom)<=0.05f && Mathf.Abs(b.max.y-r.top)<=0.05f;
        return (ok ? "PASS " : "FAIL ") + report;
    }
}

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TerrainFrameBaseline : MonoBehaviour
{
    const string Marker = "Library/run-terrain-baseline";
    const string ScenePath = "Assets/LuxembourgTerrain-ImportCheck.unity";
    const double WarmupSeconds = 3, SampleSeconds = 15;
    readonly List<double> intervals = new List<double>();
    double start, previous, sampleStart;
    Camera view;
    int firstWidth, firstHeight;
    bool mixedSize, lostFocus;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (!File.Exists(Marker)) return;
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded || SceneManager.sceneCount != 1)
        {
            Debug.LogError("Open only LuxembourgTerrain-ImportCheck.unity, then enter Play again.");
            EditorApplication.isPlaying = false;
            return;
        }
        var renderers = FindObjectsByType<MeshRenderer>();
        if (renderers.Length == 0 || Camera.allCamerasCount != 0)
        {
            Debug.LogError("Expected the imported terrain scene with meshes and no active camera.");
            EditorApplication.isPlaying = false;
            return;
        }
        File.Delete(Marker);
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var go = new GameObject("Terrain baseline camera");
        var camera = go.AddComponent<Camera>();
        float radius = Mathf.Max(1f, bounds.extents.magnitude);
        camera.orthographic = true;
        camera.orthographicSize = radius * 1.1f / Mathf.Min(1f,camera.aspect);
        camera.nearClipPlane = radius * 0.1f;
        camera.farClipPlane = radius * 5f;
        go.transform.position = bounds.center + new Vector3(0,1,-1).normalized * radius * 3f;
        go.transform.LookAt(bounds.center);
        var light = new GameObject("Terrain baseline light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50,-30,0);
        var test = go.AddComponent<TerrainFrameBaseline>();
        test.view = camera;
        test.start = Time.realtimeSinceStartupAsDouble;
    }

    [Serializable]
    class Report
    {
        public string utc, unity, graphics, graphicsApi, scene, quality;
        public int width, height, samples, vsync, targetFps;
        public bool changedResolution, lostEditorFocus;
        public double meanFps, p50FrameMs, p95FrameMs, p99FrameMs, sampleSeconds;
    }

    double Percentile(double fraction)
    {
        return intervals[(int)Math.Ceiling(fraction * intervals.Count)-1];
    }

    void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (now-start < WarmupSeconds) return;
        if (previous == 0)
        {
            firstWidth = view.pixelWidth; firstHeight = view.pixelHeight;
            sampleStart = previous = now;
            return;
        }
        lostFocus |= !Application.isFocused;
        mixedSize |= view.pixelWidth != firstWidth || view.pixelHeight != firstHeight;
        intervals.Add((now-previous)*1000);
        previous = now;
        if (now-sampleStart < SampleSeconds || intervals.Count<2) return;
        enabled = false;
        intervals.Sort();
        double seconds = 0;
        foreach (double dt in intervals) seconds += dt/1000;
        var r = new Report {
            utc=DateTime.UtcNow.ToString("o"), unity=Application.unityVersion,
            graphics=SystemInfo.graphicsDeviceName, graphicsApi=SystemInfo.graphicsDeviceType.ToString(),
            quality=QualitySettings.names[QualitySettings.GetQualityLevel()], scene=ScenePath,
            width=firstWidth, height=firstHeight, changedResolution=mixedSize, lostEditorFocus=lostFocus,
            samples=intervals.Count, sampleSeconds=seconds, vsync=QualitySettings.vSyncCount,
            targetFps=Application.targetFrameRate, meanFps=intervals.Count/seconds,
            p50FrameMs=Percentile(0.5), p95FrameMs=Percentile(0.95), p99FrameMs=Percentile(0.99)
        };
        string path = "Logs/terrain-fps-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".json";
        File.WriteAllText(path,JsonUtility.ToJson(r,true));
        Debug.Log("Terrain baseline saved to "+path);
        EditorApplication.isPlaying=false;
    }
}
#endif

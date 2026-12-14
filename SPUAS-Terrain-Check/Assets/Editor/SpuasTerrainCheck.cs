using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SpuasTerrainCheck
{
    const string ModelPath = "Assets/LuxembourgTerrain.obj";
    const string ScenePath = "Assets/TerrainCheck.unity";

    [MenuItem("Tools/SPUAS/Place and check terrain")]
    public static void Run()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new InvalidOperationException("Unity could not load " + ModelPath);
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool fresh = !File.Exists(ScenePath);
        if (!scene.isLoaded)
            scene = fresh ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive)
                          : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        GameObject terrain = null;
        if (fresh)
            terrain = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        else
            foreach (var root in scene.GetRootGameObjects())
                if (PrefabUtility.GetCorrespondingObjectFromSource(root) == model)
                {
                    terrain = root;
                    break;
                }
        if (terrain == null) throw new InvalidOperationException("Existing TerrainCheck scene lacks the terrain prefab; inspect it manually.");
        var renderers = terrain.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) throw new InvalidOperationException("No mesh renderer found.");
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        long triangles = 0;
        foreach (var filter in terrain.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetTopology(i) == MeshTopology.Triangles)
                    triangles += (long)mesh.GetIndexCount(i) / 3;
        }
        if (fresh && !EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save " + ScenePath);
        if (!Application.isBatchMode)
        {
            Selection.activeGameObject = terrain;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        }
        string result = $"scene={ScenePath} triangles={triangles} height={bounds.size.y:F3} m";
        if (triangles != 128 || Mathf.Abs(bounds.size.y - 151f) > 0.05f)
            throw new InvalidOperationException("Terrain dimensions need inspection: " + result);
        Debug.Log("SPUAS PASS " + result);
    }
}

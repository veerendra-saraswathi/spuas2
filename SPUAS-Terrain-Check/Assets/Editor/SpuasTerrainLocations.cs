using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
#endif

public sealed class SpuasTerrainLocation
{
    public readonly string Name, Source, Crs, ScenePath, ModelName;
    public readonly string[] Aliases;

    public SpuasTerrainLocation(string name, string source, string crs, string scenePath,
        string modelName, params string[] aliases)
    {
        Name = name; Source = source; Crs = crs; ScenePath = scenePath;
        ModelName = modelName; Aliases = aliases;
    }

    public bool HasDataset { get { return !string.IsNullOrEmpty(ScenePath); } }
}

public static class SpuasLocationCatalog
{
    static readonly SpuasTerrainLocation[] Places = {
        new SpuasTerrainLocation("Luxembourg", "terra project, Luxembourg elevation sample (elev.tif)",
            "Source EPSG:4326; mesh EPSG:32632", "Assets/LuxembourgTerrain-ImportCheck.unity",
            "LuxembourgTerrain", "Luxembourg terrain", "Luxemburg"),
        new SpuasTerrainLocation("Margalla Hills", "Elevation dataset pending",
            "CRS pending dataset selection", null, null, "Margalla", "Margalla Hills National Park")
    };

    public static List<SpuasTerrainLocation> Search(string query)
    {
        string text = (query ?? "").Trim();
        var matches = new List<SpuasTerrainLocation>();
        foreach (var place in Places)
        {
            if (place.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                Array.Exists(place.Aliases, alias => alias.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0))
                matches.Add(place);
        }
        return matches;
    }
}

#if UNITY_EDITOR
public sealed class SpuasTerrainLocations : EditorWindow
{
    string query = "";
    string message = "";
    Vector2 scroll;

    [MenuItem("Tools/SPUAS/Terrain locations")]
    public static void ShowPicker() { GetWindow<SpuasTerrainLocations>("Terrain locations"); }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Search terrain locations", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        query = EditorGUILayout.TextField("Place or alias", query);
        if (EditorGUI.EndChangeCheck()) message = "";
        var matches = SpuasLocationCatalog.Search(query);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (matches.Count == 0) EditorGUILayout.LabelField("No matching location.");
        foreach (var place in matches)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(place.Name, EditorStyles.boldLabel);
            var asset = place.HasDataset ? AssetDatabase.LoadAssetAtPath<SceneAsset>(place.ScenePath) : null;
            EditorGUILayout.LabelField(!place.HasDataset ? "Data pending" :
                asset ? "Imported scene available" : "Imported scene missing");
            EditorGUILayout.LabelField(place.Source, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(place.Crs, EditorStyles.wordWrappedLabel);
            if (asset && GUILayout.Button("Open and frame terrain")) Open(place);
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
    }

    void Open(SpuasTerrainLocation place)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { message = "Exit Play mode to open terrain."; return; }
        var scene = SceneManager.GetSceneByPath(place.ScenePath);
        if (!scene.isLoaded)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(place.ScenePath, OpenSceneMode.Single);
        }
        SceneManager.SetActiveScene(scene);
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != place.ModelName) continue;
            Selection.activeGameObject = root;
            var view = GetWindow<SceneView>();
            view.FrameSelected();
            message = "Opened " + place.Name;
            return;
        }
        message = "Scene opened. Expected terrain object was missing: " + place.ModelName;
    }
}
#endif

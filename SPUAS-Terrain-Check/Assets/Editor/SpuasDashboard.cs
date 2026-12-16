using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpuasDashboard : EditorWindow
{
    SpuasMapPanel map;
    SpuasRecordingPanel recording;
    int layout;
    string message;
    bool warning;
    const string SceneFile="Assets/LuxembourgTerrain-ImportCheck.unity";
    [MenuItem("Tools/SPUAS/Dashboard")]
    static void Open()
    {
        var window=GetWindow<SpuasDashboard>("SPUAS Dashboard");
        window.minSize=new Vector2(390,440);
        window.Show();
    }
    void OnEnable()
    {
        map=new SpuasMapPanel(Repaint);
        recording=new SpuasRecordingPanel(Repaint);
        recording.Connect();
    }
    void OnDisable()
    {
        EditorApplication.delayCall-=LoadDemo;
        recording?.Disconnect(); recording=null;
        map?.Dispose(); map=null;
    }
    void LoadDemo()
    {
        if(!this || map==null || recording==null) return;
        warning=true;
        try
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {
                message="Stop Unity Play mode, then click Load local demo again.";
                return;
            }
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"..",".."));
            string csv=Path.Combine(root,"examples","luxembourg-30m-test.csv");
            string image=Path.Combine(root,"imagery","Luxembourg","Luxembourg-Terra-2022-07-19.png");
            if(!File.Exists(csv)) { message="Missing file: "+csv; return; }
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneFile))
                throw new FileNotFoundException("Missing scene: "+SceneFile);
            var target=SceneManager.GetSceneByPath(SceneFile);
            if(!target.IsValid() || !target.isLoaded)
                target=EditorSceneManager.OpenScene(SceneFile,OpenSceneMode.Additive);
            if(!target.IsValid() || !target.isLoaded)
                throw new InvalidOperationException("Could not open the Luxembourg scene.");
            if(SceneManager.GetActiveScene()!=target && !SceneManager.SetActiveScene(target))
                throw new InvalidOperationException("Cannot activate Luxembourg. Check the Hierarchy.");
            recording.LoadLocal(csv);
            layout=position.width>=820 ? 0 : 2;
            map.LoadLocal(image);
            warning=false;
            message=File.Exists(image) ? "Loaded Luxembourg and Terra imagery. Playback is ready at 30×." :
                "Loaded Luxembourg with demo elevation bands. Optional Terra PNG was absent.";
            Debug.Log("SPUAS dashboard | "+message);
        }
        catch(Exception e){ message=e.Message; Debug.LogWarning("SPUAS dashboard | "+message); }
        finally { Repaint(); }
    }
    void OnGUI()
    {
        if(map==null || recording==null) return;
        bool wide=position.width>=820;
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("SPUAS2",EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("Load local demo",EditorStyles.toolbarButton))
                {
                    EditorApplication.delayCall-=LoadDemo;
                    EditorApplication.delayCall+=LoadDemo;
                }
            }
            if(GUILayout.Button("Validate CSV",EditorStyles.toolbarButton))
            {
                EditorApplication.delayCall+=()=>EditorApplication.ExecuteMenuItem("Tools/SPUAS/Validate demo export");
            }
        }
        int active=wide?layout:Math.Max(1,layout);
        if(wide) layout=active=GUILayout.Toolbar(active,new[]{"Side by side","Terrain","Recording"});
        else
        {
            int next=GUILayout.Toolbar(active-1,new[]{"Terrain","Recording"})+1;
            if(next!=active) layout=active=next;
        }
        if(EditorApplication.isPlayingOrWillChangePlaymode)
            EditorGUILayout.HelpBox("Stop Unity Play mode first. Use Play recording inside this dashboard.", MessageType.Warning);
        else if(SceneManager.GetActiveScene().path!=SceneFile && !warning)
            EditorGUILayout.HelpBox("Load local demo will activate Luxembourg and keep other scenes open.",MessageType.Info);
        else if(!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,warning?MessageType.Warning:MessageType.Info);
        EditorGUILayout.LabelField(recording.Caption,EditorStyles.miniBoldLabel);
        float h=Mathf.Max(300,position.height-105);
        if(active==1) map.Panel(h);
        else if(active==2) recording.Panel();
        else
        {
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox,GUILayout.Width(position.width*0.53f)))
                {
                    EditorGUILayout.LabelField("TERRAIN   /   Raster explorer",EditorStyles.boldLabel);
                    map.Panel(h);
                }
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox,GUILayout.ExpandWidth(true)))
                {
                    EditorGUILayout.LabelField("RECORDING   /   Scene view",EditorStyles.boldLabel);
                    recording.Panel();
                }
            }
        }
    }
}

using UnityEditor;
using UnityEngine;
using Spuas.PhysicsSamples;

public sealed class SpuasFleetPreview : EditorWindow
{
    static readonly int[] Sizes = {4, 8, 16};
    static readonly string[] Labels = {"4 vehicles", "8 vehicles", "16 vehicles"};
    SampleFleet fleet;
    int selection;
    bool running;
    double last, accumulated;
    Vector2 scroll;

    [MenuItem("Tools/SPUAS/Physics lab/Plug-in fleet preview")]
    public static void Open()
    {
        var window = GetWindow<SpuasFleetPreview>("SPUAS fleet");
        window.minSize = new Vector2(500, 310);
        window.Show();
    }

    void OnEnable() => ResetFleet();
    void ResetFleet()
    {
        running = false;
        accumulated = 0;
        fleet = new SampleFleet(Sizes[selection]);
        scroll = Vector2.zero;
    }

    void Update()
    {
        if (!running) return;
        double now = EditorApplication.timeSinceStartup;
        accumulated += System.Math.Min(0.25, now - last);
        last = now;
        while (accumulated >= SampleFleet.StepSeconds)
        {
            fleet.Step();
            accumulated -= SampleFleet.StepSeconds;
        }
        Repaint();
    }

    void OnGUI()
    {
        GUILayout.Label("Physics plug-ins  /  Fleet preview", EditorStyles.boldLabel);
        int next = GUILayout.Toolbar(selection, Labels);
        if (next != selection) { selection = next; ResetFleet(); }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(running ? "Pause" : "Start"))
            {
                running = !running;
                last = EditorApplication.timeSinceStartup;
            }
            using (new EditorGUI.DisabledScope(running))
                if (GUILayout.Button("Step 20 ms")) fleet.Step();
            if (GUILayout.Button("Reset")) ResetFleet();
        }
        GUILayout.Label($"{fleet.TimeS:F2} s    |    {fleet.Steps} steps    |    {(running ? "Running" : "Paused")}");
        GUILayout.Label("Point masses with fixed loads. Height is relative to the local origin.", EditorStyles.wordWrappedMiniLabel);
        Row("Vehicle", "Altitude", "Speed", "Energy", "Battery");
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < fleet.Count; i++)
        {
            var r = fleet[i];
            Row($"D{i+1}", $"{r.AltitudeM:F2} m", $"{r.Next.VelocityMps.Length():F2} m/s",
                $"{r.Next.EnergyWh:F4} Wh", $"{100*r.Next.EnergyWh/SampleFleet.CapacityWh:F2}%");
        }
        EditorGUILayout.EndScrollView();
    }
    static void Row(string id, string altitude, string speed, string energy, string battery)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(id, GUILayout.Width(65));
            GUILayout.Label(altitude, GUILayout.Width(100));
            GUILayout.Label(speed, GUILayout.Width(100));
            GUILayout.Label(energy, GUILayout.Width(110));
            GUILayout.Label(battery, GUILayout.Width(75));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpuasTrackPreview : EditorWindow
{
    [MenuItem("Tools/SPUAS/Luxembourg track preview")]
    static void Open() => GetWindow<SpuasTrackPreview>("Track preview");

    SpuasRecordingPanel panel;
    void OnEnable() { panel=new SpuasRecordingPanel(Repaint); panel.Connect(); }
    void OnDisable() { panel?.Disconnect(); panel=null; }
    void OnGUI() => panel?.Panel();
}

internal sealed class SpuasRecordingPanel
{
    readonly Action Repaint;
    internal SpuasRecordingPanel(Action refresh) { Repaint=refresh; }
    internal void LoadLocal(string path)
    {
        if(chase && Ready) FrameFleet();
        running=false; vehicles=null;
        Load(File.ReadAllText(path),Path.GetFileName(path),path);
        ChangeRate(3,EditorApplication.timeSinceStartup);
        SceneView.RepaintAll();
    }
    internal string Caption => vehicles!=null ? $"Fleet replay   /   {clock:0.0} s" : samples==null || !terrain || terrain.gameObject.scene!=SceneManager.GetActiveScene()
        ? "No active recording" : $"{recordingSource}   /   {samples[index].time:0.##} s   /   {(samples[index].fixedGps ? "GPS fix" : "GPS gap")}";

    // Pixel-centre georeference of the 9 x 9 Luxembourg OBJ, in row-major order.
    const double West = 6.104166666666667, North = 49.85416666666667, Step = 1.0 / 120.0;
    const int Side = 9;
    const string Demo = "time_s,altitude_m,battery_pct,latitude_deg,longitude_deg\n" +
        "0,20,100,49.82083333,6.1125\n60,20,99,49.82083333,6.12083333\n" +
        "120,20,98,49.82083333,6.12916667\n180,20,97,,\n" +
        "240,20,96,49.82083333,6.14583333\n300,20,95,49.82083333,6.15416667";
    struct Sample
    {
        public double time;
        public float altitude;
        public double? battery, groundSpeed;
        public double latitude, longitude, distance;
        public int vertex, horizontal, vertical;
        public float u, v;
        public bool fixedGps;
    }

    static double Number(string text, int line)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
            double.IsNaN(value) || double.IsInfinity(value))
            throw new FormatException("Invalid numeric field on line " + line);
        return value;
    }

    static double GridCoordinate(double value, int line)
    {
        // Allow rounding of coordinates exported to eight decimal places.
        if (value < -0.000001 || value > Side - 1 + 0.000001)
            throw new FormatException("GPS fix outside the Luxembourg terrain on line " + line);
        return Math.Abs(value - Math.Round(value)) < 0.000001 ? Math.Round(value) : value;
    }

    // Same spherical Earth radius and horizontal distance as the browser replay.
    static double GroundDistance(Sample a, Sample b)
    {
        const double radians = Math.PI / 180;
        double lat = Math.Sin((b.latitude - a.latitude) * radians / 2);
        double lon = Math.Sin((b.longitude - a.longitude) * radians / 2);
        double h = lat * lat + Math.Cos(a.latitude * radians) * Math.Cos(b.latitude * radians) * lon * lon;
        return 2 * 6371008.8 * Math.Asin(Math.Sqrt(Math.Min(1, h)));
    }

    static Sample[] Parse(string csv)
    {
        using var reader = new StringReader(csv.Trim());
        string[] header = reader.ReadLine()?.TrimStart('\uFEFF').Split(',') ?? Array.Empty<string>();
        var columns = new Dictionary<string,int>();
        for (int i = 0; i < header.Length; i++) columns.Add(header[i].Trim(), i);
        foreach (string key in new[] {"time_s","altitude_m","latitude_deg","longitude_deg"})
            if (!columns.ContainsKey(key)) throw new FormatException("Missing column: " + key);
        var result = new List<Sample>();
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            int n = result.Count + 2;
            var fields = line.Split(',');
            if (fields.Length != header.Length) throw new FormatException("Wrong field count on line " + n);
            string Field(string key) => fields[columns[key]].Trim();
            var sample = new Sample { time = Number(Field("time_s"), n), altitude = (float)Number(Field("altitude_m"), n) };
            if (sample.time < 0 || (result.Count > 0 && sample.time <= result[result.Count-1].time))
                throw new FormatException("Expected increasing nonnegative times on line " + n);
            if (float.IsInfinity(sample.altitude)) throw new FormatException("Altitude out of range on line " + n);
            if (columns.ContainsKey("battery_pct") && Field("battery_pct").Length > 0)
            {
                double battery = Number(Field("battery_pct"), n);
                if (battery < 0 || battery > 100)
                    throw new FormatException("Battery must be between 0 and 100 on line " + n);
                sample.battery = battery;
            }
            string lat = Field("latitude_deg"), lon = Field("longitude_deg");
            if ((lat.Length == 0) != (lon.Length == 0)) throw new FormatException("Incomplete GPS pair on line " + n);
            if (lat.Length > 0)
            {
                sample.longitude = Number(lon, n);
                sample.latitude = Number(lat, n);
                double x = GridCoordinate((sample.longitude - West) / Step, n);
                double y = GridCoordinate((North - sample.latitude) / Step, n);
                int col = Math.Min((int)x, Side-2), row = Math.Min((int)y, Side-2);
                double u = x-col, v = y-row;
                bool upper = u+v <= 1;
                // Match the two triangle faces in each cell of the source mesh.
                sample.vertex = upper ? row*Side+col : (row+1)*Side+col+1;
                int direction = upper ? 1 : -1;
                sample.horizontal = sample.vertex+direction;
                sample.vertical = sample.vertex+direction*Side;
                sample.u = (float)(upper ? u : 1-u);
                sample.v = (float)(upper ? v : 1-v);
                sample.fixedGps = true;
            }
            if (result.Count > 0)
            {
                var prev = result[result.Count - 1];
                sample.distance = prev.distance;
                if (sample.fixedGps && prev.fixedGps)
                {
                    double metres = GroundDistance(prev, sample);
                    sample.distance += metres;
                    double speed = metres / (sample.time - prev.time);
                    if (!double.IsInfinity(speed)) sample.groundSpeed = speed;
                }
            }
            result.Add(sample);
        }
        if (result.Count == 0) throw new FormatException("The recording contains no samples.");
        return result.ToArray();
    }

    const string ScenePath = "Assets/LuxembourgTerrain-ImportCheck.unity";
    const string ModelPath = "Assets/LuxembourgTerrain.obj";
    static readonly int[] Rates = { 1, 5, 10, 30, 60 };
    static readonly string[] RateLabels = Array.ConvertAll(Rates, rate => rate + "×");
    int rateIndex = Rates.Length - 1;
    string runRate, completedRate;
    int completedStart = -1;
    string reportMessage;
    string recordingPath;
    int index, playbackStart;
    string recordingSource;
    bool playing;
    double playhead, lastTick;
    Vector3?[] anchors;
    Transform terrain;
    Sample[] samples;
    string status = "Open the Luxembourg import scene, then load its anchors.";

    internal void Connect()
    {
        SceneView.duringSceneGui += Draw;
        EditorApplication.update += Tick;
    }

    internal void Disconnect()
    {
        running=false;
        playing = false;
        EditorApplication.update -= Tick;
        SceneView.duringSceneGui -= Draw;
        SceneView.RepaintAll();
    }

    int Nearest(double fraction)
    {
        int lo = 0, hi = samples.Length - 1;
        if (fraction <= 0) return 0;
        if (fraction >= 1) return hi;
        double time = samples[0].time + fraction * (samples[hi].time - samples[0].time);
        while (lo + 1 < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (samples[mid].time <= time) lo = mid;
            else hi = mid;
        }
        return time - samples[lo].time <= samples[hi].time - time ? lo : hi;
    }

    void Seek(int target)
    {
        playing = false;
        runRate = null;
        playbackStart = index = target;
        playhead = samples[target].time;
    }

    void Advance(double now)
    {
        playhead += (now - lastTick) * Rates[rateIndex];
        lastTick = now;
        while (index + 1 < samples.Length && samples[index + 1].time <= playhead)
            index++;
        if (index == samples.Length - 1)
        {
            int count = index - playbackStart + 1;
            int gaps = 0;
            for (int i = playbackStart; i <= index; i++)
                if (!samples[i].fixedGps) gaps++;
            completedStart = playbackStart;
            completedRate = runRate;
            Debug.Log($"SPUAS playback complete | {recordingSource} | samples {playbackStart}–{index} | " +
                $"{samples[playbackStart].time}–{samples[index].time} s | {count-gaps} fixes | {gaps} missing GPS | {completedRate} | {samples[index].distance - samples[playbackStart].distance:F2} m");
            Seek(index);
        }
    }

    void TogglePlayback(double now)
    {
        if (playing)
        {
            Advance(now);
            playing = false;
            return;
        }
        if (index == samples.Length - 1) Seek(0);
        runRate ??= RateLabels[rateIndex];
        lastTick = now;
        playing = true;
    }

    void ChangeRate(int next, double now)
    {
        if (next == rateIndex) return;
        if (playing) Advance(now);
        rateIndex = next;
        if (runRate != null) runRate = "mixed";
    }

    void Tick()
    {
        if(vehicles!=null) { FleetTick(); return; }
        if (!playing) return;
        if (!terrain || terrain.gameObject.scene != SceneManager.GetActiveScene() ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            playing = false;
            Repaint();
            return;
        }
        int previous = index;
        Advance(EditorApplication.timeSinceStartup);
        if (previous == index) return;
        Repaint();
        SceneView.RepaintAll();
    }

    void Load(string csv, string source, string path = null)
    {
        var parsed = Parse(csv);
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
        var resolved = new Vector3?[parsed.Length];
        int fixes = 0;
        for (int i=0; i<parsed.Length; i++)
        {
            var s = parsed[i];
            if (!s.fixedGps) continue;
            var origin = matched[s.vertex];
            resolved[i] = origin + (matched[s.horizontal]-origin)*s.u + (matched[s.vertical]-origin)*s.v;
            fixes++;
        }
        int selected = 0;
        float low = parsed[0].altitude, high = low;
        foreach (var point in parsed)
        {
            low = Math.Min(low, point.altitude);
            high = Math.Max(high, point.altitude);
        }
        var end = parsed[parsed.Length-1];
        durationText = (end.time - parsed[0].time).ToString("0.###") + " s";
        distanceText = end.distance.ToString("0.000") + " m";
        altitudeText = $"{low:0.##} – {high:0.##} m";
        gpsText = $"{fixes} fixes / {parsed.Length - fixes} missing";
        terrain = modelTransform;
        samples = parsed;
        recordingSource = source;
        recordingPath = path;
        completedStart = -1;
        completedRate = null;
        reportMessage = null;
        Seek(selected);
        anchors = resolved;
        status = source + " · " + fixes + " GPS fixes in " + samples.Length + " samples.";

    }

    Vector2 scroll;
    [SerializeField] int chartHeight = 90;
    string durationText, distanceText, altitudeText, gpsText;

    void Scrub(Rect area)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive, area);
        Event e = Event.current;
        EditorGUIUtility.AddCursorRect(area, MouseCursor.SlideArrow);
        EventType kind = e.GetTypeForControl(id);
        if (kind == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            GUIUtility.hotControl = id;
        if (GUIUtility.hotControl != id) return;
        if (kind == EventType.MouseUp || kind == EventType.Ignore)
        {
            GUIUtility.hotControl = 0;
            if (kind == EventType.MouseUp) e.Use();
            return;
        }
        if (kind != EventType.MouseDown && kind != EventType.MouseDrag) return;
        Seek(Nearest((e.mousePosition.x - area.x - 6) / Math.Max(1.0, area.width - 12)));
        e.Use();
        Repaint();
        SceneView.RepaintAll();
    }

    void Timeline()
    {
        EditorGUILayout.LabelField("Timeline", $"{samples[index].time:0.###} s", EditorStyles.boldLabel);
        Rect r = GUILayoutUtility.GetRect(1f, 26f, GUILayout.ExpandWidth(true));
        Scrub(r);
        if (Event.current.type != EventType.Repaint) return;
        EditorGUI.DrawRect(r, new Color(0.07f, 0.10f, 0.13f));
        double start = samples[0].time, span = samples[samples.Length-1].time - start;
        float X(int i) => span == 0 ? r.center.x :
            r.x + 6 + (r.width - 12) * (float)((samples[i].time - start) / span);
        EditorGUI.DrawRect(new Rect(r.x+6,r.center.y-1,r.width-12,2),Color.gray);
        for (int i=0; i<samples.Length; i++)
        {
            bool fix = samples[i].fixedGps;
            float h = fix ? 8 : 16;
            EditorGUI.DrawRect(new Rect(X(i)-2,r.center.y-h/2,4,h),
                fix ? Color.cyan : new Color(1f,0.62f,0.15f));
        }
        EditorGUI.DrawRect(new Rect(X(index)-1,r.y,2,r.height),Color.white);
    }

    void WriteReport(TextWriter writer)
    {
        writer.WriteLine("source,sample,time_s,gps_status,altitude_agl_m,battery_pct,ground_speed_m_s,cumulative_distance_m,last_completed_run,playback_rate");
        string name = recordingSource.Replace("\"", "\"\"");
        string trimmed = name.TrimStart();
        if (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0) name = "'" + name;
        for (int i = 0; i < samples.Length; i++)
        {
            var sample = samples[i];
            string gps = !sample.fixedGps ? "missing" :
                i == 0 || !samples[i-1].fixedGps ? "segment_start" : "fix";
            bool covered = completedStart >= 0 && i >= completedStart;
            string run = completedStart < 0 ? "no_completed_run" : covered ? "included" : "outside_run";
            string rate = covered ? completedRate : "";
            writer.WriteLine(FormattableString.Invariant(
                $"\"{name}\",{i},{sample.time:R},{gps},{sample.altitude:R},{sample.battery:R},{sample.groundSpeed:F4},{sample.distance:F3},{run},{rate}"));
        }
    }

    void ExportReport()
    {
        string path = EditorUtility.SaveFilePanel("Export validation report", "",
            Path.GetFileNameWithoutExtension(recordingSource) + "-validation", "csv");
        if (string.IsNullOrEmpty(path)) return;
        if (string.Equals(path, recordingPath, StringComparison.OrdinalIgnoreCase))
        {
            reportMessage = "Choose a different filename to protect the source CSV.";
            return;
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new StreamWriter(temp)) WriteReport(writer);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            reportMessage = "Saved " + Path.GetFileName(path);
        }
        catch (Exception e) { reportMessage = "Export failed: " + e.Message; }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    void DrawPlot(string label, string unit, Func<int, double?> Value, Color color)
    {
        double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
        for (int i = 0; i < samples.Length; i++)
        {
            double? value = Value(i);
            if (!value.HasValue) continue;
            minimum = Math.Min(minimum, value.Value);
            maximum = Math.Max(maximum, value.Value);
        }
        string current = Value(index) is double reading ? reading.ToString("0.##") + unit : "Unavailable";
        EditorGUILayout.LabelField(label, current, EditorStyles.boldLabel);
        if (double.IsInfinity(minimum)) return;
        Rect area = GUILayoutUtility.GetRect(1f, chartHeight, GUILayout.ExpandWidth(true));
        Scrub(area);
        if (Event.current.type != EventType.Repaint) return;
        EditorGUI.DrawRect(area, new Color(0.07f, 0.10f, 0.13f));
        double duration = samples[samples.Length - 1].time - samples[0].time;
        float X(int i) => duration == 0 ? area.center.x :
            area.x + 6 + (area.width - 12) * (float)((samples[i].time - samples[0].time) / duration);
        float Y(double v) => maximum - minimum < 0.01 ? area.center.y :
            area.yMax - 7 - (area.height - 14) * (float)((v - minimum) / (maximum - minimum));
        EditorGUI.DrawRect(new Rect(X(index)-0.5f, area.y, 1, area.height), Color.white);
        using (new Handles.DrawingScope(color))
        {
            Vector3? previous = null;
            for (int i = 0; i < samples.Length; i++)
            {
                double? readingAtTime = Value(i);
                if (!readingAtTime.HasValue) { previous = null; continue; }
                var point = new Vector3(X(i), Y(readingAtTime.Value), 0);
                if (previous.HasValue) Handles.DrawAAPolyLine(2f, previous.Value, point);
                float size = i == index ? 7f : 3f;
                EditorGUI.DrawRect(new Rect(point.x-size/2, point.y-size/2, size, size), color);
                previous = point;
            }
        }
    }

    internal void Panel()
    {
        using (var panel = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = panel.scrollPosition;
            if(vehicles!=null) { FleetControls(); return; }
            if(GUILayout.Button("Two-drone replay")) { StartFleet(); return; }
            if(fleetError!=null) EditorGUILayout.HelpBox(fleetError,MessageType.Warning);
            DrawControls();
        }
    }

    void DrawControls()
    {
        if (GUILayout.Button("Load terrain anchors"))
        {
            try { Load(Demo, "Built-in demo"); } catch (Exception e) { status = e.Message; }
            SceneView.RepaintAll();
        }
        if (GUILayout.Button("Load recording CSV"))
        {
            string path = EditorUtility.OpenFilePanel("Load Luxembourg recording (altitude in metres AGL)", "", "csv");
            if (!string.IsNullOrEmpty(path))
            {
                try { Load(File.ReadAllText(path), Path.GetFileName(path), path); }
                catch (Exception e) { status = "CSV load failed: " + e.Message; }
                SceneView.RepaintAll();
            }
        }
        EditorGUILayout.HelpBox(status, MessageType.Info);
        if (anchors == null || !terrain || terrain.gameObject.scene != SceneManager.GetActiveScene()) return;
        int first = Array.FindIndex(anchors, a => a.HasValue);
        if (first >= 0 && GUILayout.Button("Frame track"))
        {
            var bounds = new Bounds(terrain.TransformPoint(anchors[first].Value), Vector3.zero);
            for (int i = first; i < anchors.Length; i++)
            {
                if (!anchors[i].HasValue) continue;
                var ground = terrain.TransformPoint(anchors[i].Value);
                bounds.Encapsulate(ground);
                bounds.Encapsulate(ground + Vector3.up * samples[i].altitude);
            }
            var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
            view.Focus();
            view.rotation = Quaternion.Euler(90f, 0f, 0f);
            view.orthographic = true;
            view.Frame(bounds, true);
            view.Repaint();
        }
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Recording summary", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Duration", durationText);
            EditorGUILayout.LabelField("GPS samples", gpsText);
            EditorGUILayout.LabelField("Recorded distance", distanceText);
            EditorGUILayout.LabelField("Altitude range", altitudeText);
        }
        int nextRate = EditorGUILayout.Popup("Playback speed", rateIndex, RateLabels);
        ChangeRate(nextRate, EditorApplication.timeSinceStartup);
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            EditorGUILayout.HelpBox("Stop Unity Play mode to use recording playback.", MessageType.Info);
        using (new EditorGUI.DisabledScope(samples.Length < 2 || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(playing ? "Pause recording" : "Play recording (" + RateLabels[rateIndex] + ")"))
            {
                TogglePlayback(EditorApplication.timeSinceStartup);
                SceneView.RepaintAll();
            }
        }
        Timeline();
        EditorGUILayout.LabelField("Drag to seek and pause. Amber marks missing GPS.", EditorStyles.wordWrappedMiniLabel);
        int selected = EditorGUILayout.IntSlider("Sample", index, 0, samples.Length - 1);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(index == 0))
                if (GUILayout.Button("Previous")) selected = index - 1;
            if (GUILayout.Button("Reset"))
            {
                Seek(0);
                selected = 0;
                SceneView.RepaintAll();
            }
            using (new EditorGUI.DisabledScope(index == samples.Length - 1))
                if (GUILayout.Button("Next")) selected = index + 1;
        }
        if (selected != index)
        {
            Seek(selected);
            SceneView.RepaintAll();
        }
        EditorGUILayout.LabelField(samples[index].time + " s", samples[index].fixedGps ? "GPS fix" : "GPS gap");
        EditorGUILayout.LabelField("Distance from GPS", samples[index].distance.ToString("F2") + " m");
        chartHeight = EditorGUILayout.IntSlider("Chart height", chartHeight, 48, 220);
        DrawPlot("Ground speed", " m/s", i => samples[i].groundSpeed, new Color(1f, 0.76f, 0.32f));
        DrawPlot("Altitude above ground", " m", i => samples[i].altitude, new Color(0.24f, 0.84f, 1f));
        DrawPlot("Battery", "%", i => samples[i].battery, new Color(0.53f, 0.91f, 0.54f));
        if (completedStart >= 0)
            EditorGUILayout.LabelField($"Last completed replay   {completedRate}   ·   samples {completedStart}–{samples.Length-1}");
        if (GUILayout.Button("Export validation CSV")) ExportReport();
        if (!string.IsNullOrEmpty(reportMessage)) EditorGUILayout.HelpBox(reportMessage, MessageType.Info);
        EditorGUILayout.LabelField($"Time range   {samples[0].time}–{samples[samples.Length-1].time} s");
    }

    void Draw(SceneView view)
    {
        if(vehicles!=null) { DrawFleet(); return; }
        if (anchors == null || !terrain || terrain.gameObject.scene != SceneManager.GetActiveScene()) return;
        using (new Handles.DrawingScope(Color.cyan))
        {
            Vector3? previous = null;
            for (int i = 0; i < anchors.Length; i++)
            {
                if (!anchors[i].HasValue) { previous = null; continue; }
                var ground = terrain.TransformPoint(anchors[i].Value);
                var point = ground + Vector3.up * samples[i].altitude;
                if (previous.HasValue) Handles.DrawAAPolyLine(3f, previous.Value, point);
                if (i == index)
                {
                    Handles.DrawLine(ground, point);
                    Handles.SphereHandleCap(0, point, Quaternion.identity,
                        HandleUtility.GetHandleSize(point) * 0.10f, EventType.Repaint);
                    Handles.Label(point, "   " + samples[i].time + " s   " + samples[i].altitude + " m AGL");
                }
                previous = point;
            }
        }
    }

    // Each vehicle uses the existing parser and mesh resolver without subscribing
    // to its own editor callbacks. All positioning uses one recording clock.
    SpuasRecordingPanel[] vehicles;
    int focus;
    double clock, stamp, painted;
    bool running;
    string fleetError;
    const string Second = @"time_s,altitude_m,battery_pct,latitude_deg,longitude_deg
0,45,92,49.8375,6.1625
50,48,91,49.8375,6.15416667
100,50,90,49.8375,6.14583333
150,48,89,49.8375,6.1375
200,45,88,49.8375,6.12916667
250,42,87,49.8375,6.12083333
300,40,86,49.8375,6.1125";
    double End => Math.Max(vehicles[0].samples[^1].time, vehicles[1].samples[^1].time);
    bool Ready => vehicles != null && vehicles[0].terrain &&
        vehicles[0].terrain.gameObject.scene == SceneManager.GetActiveScene() &&
        !EditorApplication.isPlayingOrWillChangePlaymode;
    void StartFleet()
    {
        try
        {
            var a = new SpuasRecordingPanel(Repaint);
            var b = new SpuasRecordingPanel(Repaint);
            a.Load(File.ReadAllText(Path.Combine(Application.dataPath,"..","..","examples","luxembourg-30m-test.csv")), "UAV 01");
            b.Load(Second, "UAV 02");
            playing = running = false;
            vehicles = new[]{a,b};
            fleetError = null;
            focus = 0;
            clock = 0;
            rateIndex = 3;
            VerifyTracks();
            FrameFleet();
        }
        catch(Exception ex) { vehicles = null; fleetError = ex.Message; }
    }
    void FrameFleet()
    {
        chase=null;
        Bounds? box = null;
        foreach(var v in vehicles)
            for(int i=0;i<v.samples.Length;i++)
                if(v.anchors[i].HasValue)
                {
                    var p=v.Point(i);
                    var bounds=box ?? new Bounds(p,Vector3.zero);
                    bounds.Encapsulate(p);
                    box=bounds;
                }
        if(!box.HasValue) return;
        var view=SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        view.rotation=Quaternion.Euler(90,0,0);
        view.orthographic=true;
        view.Frame(box.Value,true);
        SceneView.RepaintAll();
    }
    Vector3 Point(int i) => terrain.TransformPoint(anchors[i].Value)+Vector3.up*samples[i].altitude;
    int At(double t)
    {
        if(t<samples[0].time || t>samples[^1].time) return -1;
        int i=0;
        while(i+1<samples.Length && samples[i+1].time<=t) i++;
        return i;
    }
    Vector3? Position(double t)
    {
        int i=At(t);
        if(i<0 || !anchors[i].HasValue) return null;
        // Hold the latest fix until an explicit gap. Never bridge a missing sample.
        if(i+1==samples.Length || !anchors[i+1].HasValue) return Point(i);
        float f=(float)((t-samples[i].time)/(samples[i+1].time-samples[i].time));
        return Vector3.Lerp(Point(i),Point(i+1),f);
    }
    void FleetTick()
    {
        if(!running) return;
        if(!Ready) { running=false; Repaint(); SceneView.RepaintAll(); return; }
        double now=EditorApplication.timeSinceStartup;
        if(now-painted<1.0/30) return;
        clock=Math.Min(End,clock+(now-stamp)*Rates[rateIndex]);
        stamp=painted=now;
        UpdateChase();
        if(clock>=End)
        {
            running=false;
            Debug.Log($"SPUAS fleet | Playback reached {clock:0.#} s | {RateLabels[rateIndex]}");
        }
        Repaint();
        SceneView.RepaintAll();
    }
    void FleetControls()
    {
        EditorGUILayout.LabelField("Two-drone replay   /   Luxembourg",EditorStyles.boldLabel);
        if(GUILayout.Button("Return to single recording"))
        {
            if(chase && Ready) FrameFleet();
            running=false; vehicles=null; SceneView.RepaintAll(); return;
        }
        if(!Ready) { EditorGUILayout.HelpBox("Activate the Luxembourg import scene in Edit mode.",MessageType.Info); return; }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button(running?"Pause":"Play both"))
            {
                if(clock>=End) clock=0;
                stamp=EditorApplication.timeSinceStartup;
                running=!running;
            }
            if(GUILayout.Button("Reset")) { running=false; clock=0; UpdateChase(); SceneView.RepaintAll(); }
            if(GUILayout.Button("Frame both")) FrameFleet();
        }
        rateIndex=EditorGUILayout.Popup("Speed",rateIndex,RateLabels);
        EditorGUI.BeginChangeCheck();
        float next=EditorGUILayout.Slider("Time (s)",(float)clock,0,(float)End);
        if(EditorGUI.EndChangeCheck()) { clock=next; running=false; UpdateChase(); SceneView.RepaintAll(); }
        int chosen=GUILayout.Toolbar(focus,new[]{"UAV 01  /  Cyan","UAV 02  /  Amber"});
        if(chosen!=focus) { focus=chosen; UpdateChase(); SceneView.RepaintAll(); }
        CameraControls();
        foreach(var v in vehicles)
        {
            int i=v.At(clock);
            if(i<0) { EditorGUILayout.LabelField(v.recordingSource+"   Outside recording"); continue; }
            var s=v.samples[i];
            string state=!s.fixedGps?"GPS gap":i+1<v.samples.Length && !v.samples[i+1].fixedGps && clock>s.time?"Last fix held":"GPS fix";
            EditorGUILayout.LabelField($"{v.recordingSource}   {state}   •   {s.altitude:0.#} m AGL   •   {s.battery:0.#}%");
        }
        var active=vehicles[focus];
        int k=active.At(clock);
        if(k>=0)
        {
            var s=active.samples[k];
            EditorGUILayout.LabelField($"{active.recordingSource}   /   Last sample at {s.time:0.#} s",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(s.fixedGps?$"{s.latitude:F6}, {s.longitude:F6}":"Position unavailable");
            EditorGUILayout.LabelField($"Recorded distance   {s.distance:F1} m");
        }
        EditorGUILayout.HelpBox("UAV 02 is synthetic. Models interpolate between consecutive fixes. Telemetry shows the latest sample.",MessageType.Info);
    }
    void DrawFleet()
    {
        if(!Ready || Event.current.type!=EventType.Repaint) return;
        for(int j=0;j<2;j++)
        {
            var v=vehicles[j];
            using(new Handles.DrawingScope(j==0?Color.cyan:new Color(1f,.68f,.15f)))
            {
                for(int i=1;i<v.samples.Length;i++)
                    if(v.anchors[i-1].HasValue && v.anchors[i].HasValue)
                        Handles.DrawAAPolyLine(j==focus?4f:2f,v.Point(i-1),v.Point(i));
                var p=v.Position(clock);
                if(!p.HasValue) continue;
                bool close=chase && SceneView.currentDrawingSceneView==chase;
                float size=close?1f:Mathf.Max(1f,HandleUtility.GetHandleSize(p.Value)*(j==focus?.31f:.23f));
                Quad(p.Value,v.Course(clock),size,Handles.color,clock);
                Handles.Label(p.Value+Vector3.up*size*.7f,"    "+v.recordingSource);
            }
        }
    }

    SceneView chase;
    string checkResult;
    bool checkOk;
    float zoom=8f;
    Quaternion Course(double t)
    {
        int i=At(t);
        if(i<0 || !anchors[i].HasValue) return Quaternion.identity;
        int a=i,b=i;
        if(i+1<anchors.Length && anchors[i+1].HasValue) b++;
        else if(i>0 && anchors[i-1].HasValue) a--;
        var d=Point(b)-Point(a);
        d.y=0;
        return d.sqrMagnitude<.001f ? Quaternion.identity : Quaternion.LookRotation(d);
    }
    void UpdateChase()
    {
        if(!chase || !Ready) return;
        var v=vehicles[focus];
        var p=v.Position(clock);
        if(!p.HasValue) return;
        chase.orthographic=false;
        chase.LookAtDirect(p.Value,v.Course(clock)*Quaternion.Euler(24,24,0),zoom);
        chase.Repaint();
    }
    void VerifyTracks()
    {
        var a=vehicles[0];
        var b=vehicles[1];
        checkOk=false;
        checkResult="Unexpected demo duration";
        if(End==300)
        {
            for(int t=0;t<=300;t++)
            {
                var p=a.Position(t);
                var q=b.Position(t);
                bool visible=t<180 || t>=240;
                if(p.HasValue!=visible || !q.HasValue ||
                    (t>0 && (q.Value-b.Position(t-1).Value).sqrMagnitude<.001f) ||
                    (t>120 && t<180 && (p.Value-a.Position(120).Value).sqrMagnitude>.001f))
                {
                    checkResult=$"Track check failed at {t} s";
                    Debug.LogWarning("SPUAS fleet | "+checkResult);
                    return;
                }
            }
            checkOk=true;
            checkResult="PASS   301 timestamps • UAV 01 gap 180–240 s • UAV 02 continuous";
        }
        Debug.Log("SPUAS fleet | "+checkResult);
    }
    void CameraControls()
    {
        bool follow=chase!=null;
        if(GUILayout.Button(follow?"Stop following and frame both":"Follow selected UAV"))
        {
            if(follow) FrameFleet();
            else
            {
                chase=SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
                UpdateChase();
            }
        }
        if(chase)
        {
            EditorGUI.BeginChangeCheck();
            zoom=EditorGUILayout.Slider("View size",zoom,3f,40f);
            if(EditorGUI.EndChangeCheck()) UpdateChase();
            if(!vehicles[focus].Position(clock).HasValue)
                EditorGUILayout.HelpBox("GPS unavailable. Camera holds until the next fix.",MessageType.Warning);
        }
        EditorGUILayout.HelpBox(checkResult,checkOk?MessageType.Info:MessageType.Warning);
    }
    // The model is enlarged for readability in the map overview.
    static void Quad(Vector3 point,Quaternion yaw,float scale,Color tint,double seconds)
    {
        Color carbon=new Color(.13f,.18f,.23f);
        using(new Handles.DrawingScope(tint,Matrix4x4.TRS(point,yaw,Vector3.one*scale)))
        {
            void Body(Vector3 p,Vector3 dimensions,Color c)
            {
                using(new Handles.DrawingScope(c,Handles.matrix*Matrix4x4.TRS(p,Quaternion.identity,dimensions)))
                    Handles.CubeHandleCap(0,Vector3.zero,Quaternion.identity,1,EventType.Repaint);
            }
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                Vector3 hub=new Vector3(.68f*x,.04f,.62f*z);
                var mid=hub*.5f;
                using(new Handles.DrawingScope(carbon,Handles.matrix*Matrix4x4.TRS(mid,Quaternion.LookRotation(hub),new Vector3(.1f,.085f,hub.magnitude))))
                    Handles.CubeHandleCap(0,Vector3.zero,Quaternion.identity,1,EventType.Repaint);
                Body(hub,new Vector3(.17f,.18f,.17f),z>0?tint:carbon);
                var rotor=hub+Vector3.up*.12f;
                using(new Handles.DrawingScope(new Color(tint.r,tint.g,tint.b,.19f)))
                    Handles.DrawSolidDisc(rotor,Vector3.up,.41f);
                Handles.DrawWireDisc(rotor,Vector3.up,.41f);
                float phase=(float)(seconds*95%360)*x*z+45*x;
                using(new Handles.DrawingScope(Color.white,Handles.matrix*Matrix4x4.TRS(rotor,Quaternion.Euler(0,phase,0),new Vector3(.79f,.025f,.055f))))
                    Handles.CubeHandleCap(0,Vector3.zero,Quaternion.identity,1,EventType.Repaint);
            }
            Body(Vector3.zero,new Vector3(.44f,.28f,.87f),carbon);
            Body(new Vector3(0,.16f,0),new Vector3(.4f,.11f,.7f),tint);
            Body(new Vector3(0,.01f,.45f),new Vector3(.28f,.09f,.04f),Color.white);
            for(int side=-1;side<=1;side+=2)
            {
                Body(new Vector3(side*.21f,-.21f,0),new Vector3(.045f,.25f,.08f),carbon);
                Body(new Vector3(side*.21f,-.33f,0),new Vector3(.055f,.05f,.62f),carbon);
            }
        }
    }
}

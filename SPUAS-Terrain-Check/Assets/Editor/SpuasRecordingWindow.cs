using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Spuas.Review
{
    public sealed class SpuasRecordingWindow : EditorWindow
    {
        const string Header = "elapsed_s,object_id,x,y,z,qx,qy,qz,qw";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        class Frame
        {
            public double time;
            public Vector3[] positions;
            public Quaternion[] rotations;
        }

        [NonSerialized] List<Frame> frames = new List<Frame>();
        Transform[] targets;
        bool recording, playing;
        int index;
        double begin;
        string message = "In Play mode select scene objects in the Hierarchy, then click Record.";
        Bounds bounds;

        [MenuItem("Tools/SPUAS/Recording and replay")]
        static void ShowWindow() { GetWindow<SpuasRecordingWindow>("SPUAS Replay"); }

        void OnDisable() { Stop(); }

        void Stop()
        {
            recording = playing = false;
            targets = null;
        }

        void Record()
        {
            var selection = Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);
            if (selection.Length == 0 || Array.Exists(selection, t => !t.gameObject.scene.IsValid()))
            {
                message = "Select one or more scene objects.";
                return;
            }
            if (!ConfirmReplace()) return;
            Stop();
            targets = selection;
            frames.Clear();
            index = 0;
            begin = Time.timeAsDouble;
            recording = true;
            message = "Recording world transforms at up to 10 samples per simulation second.";
            Capture(0);
        }

        bool ConfirmReplace()
        {
            return frames.Count == 0 || EditorUtility.DisplayDialog("Replace recording?",
                "Export first if you want to keep the current recording.", "Replace", "Cancel");
        }

        void Capture(double time)
        {
            var f = new Frame { time = time, positions = new Vector3[targets.Length],
                                rotations = new Quaternion[targets.Length] };
            for (int i = 0; i < targets.Length; i++)
            {
                f.positions[i] = targets[i].position;
                f.rotations[i] = targets[i].rotation;
                if (frames.Count == 0 && i == 0) bounds = new Bounds(f.positions[i], Vector3.zero);
                bounds.Encapsulate(f.positions[i]);
            }
            frames.Add(f);
            index = frames.Count - 1;
            Repaint();
        }

        void Update()
        {
            if (recording)
            {
                if (!EditorApplication.isPlaying || Array.Exists(targets, t => t == null))
                {
                    Stop();
                    message = "Capture ended. Export the available frames.";
                    Repaint();
                    return;
                }
                double t = Time.timeAsDouble - begin;
                if (t >= frames[index].time + 0.1) Capture(t);
            }
            if (playing)
            {
                double t = EditorApplication.timeSinceStartup - begin;
                while (index + 1 < frames.Count && frames[index + 1].time <= t) index++;
                if (index == frames.Count - 1) playing = false;
                Repaint();
            }
        }

        void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export recording", "",
                "spuas-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", Inv), "csv");
            if (path.Length == 0) return;
            using (var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(false)))
            {
                writer.WriteLine(Header);
                foreach (var f in frames)
                    for (int i = 0; i < f.positions.Length; i++)
                    {
                        Vector3 p = f.positions[i];
                        Quaternion q = f.rotations[i];
                        writer.WriteLine(string.Format(Inv,
                            "{0:R},{1},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R}",
                            f.time, i + 1, p.x, p.y, p.z, q.x, q.y, q.z, q.w));
                    }
            }
            message = "Exported " + Path.GetFileName(path);
        }

        static float Number(string s)
        {
            float n = float.Parse(s, NumberStyles.Float, Inv);
            if (float.IsNaN(n) || float.IsInfinity(n)) throw new FormatException("Invalid value");
            return n;
        }

        void Load()
        {
            string path = EditorUtility.OpenFilePanel("Open SPUAS recording", "", "csv");
            if (path.Length == 0 || !ConfirmReplace()) return;
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2 || lines[0] != Header) throw new FormatException("Expected SPUAS CSV");
            var data = new List<Frame>();
            var box = new Bounds();
            int row = 1;
            while (row < lines.Length)
            {
                var pos = new List<Vector3>();
                var rot = new List<Quaternion>();
                double t = double.Parse(lines[row].Split(',')[0], NumberStyles.Float, Inv);
                if (double.IsInfinity(t) || double.IsNaN(t) || t < 0 ||
                    (data.Count > 0 && t <= data[data.Count - 1].time))
                    throw new FormatException("Invalid elapsed time");
                while (row < lines.Length)
                {
                    string[] a = lines[row].Split(',');
                    if (a.Length != 9) throw new FormatException("Expected nine fields");
                    if (double.Parse(a[0], NumberStyles.Float, Inv) != t) break;
                    if (int.Parse(a[1], Inv) != pos.Count + 1) throw new FormatException("Invalid object order");
                    var p = new Vector3(Number(a[2]), Number(a[3]), Number(a[4]));
                    var q = new Quaternion(Number(a[5]), Number(a[6]), Number(a[7]), Number(a[8]));
                    if (Mathf.Abs(Quaternion.Dot(q,q) - 1f) > 0.002f) throw new FormatException("Invalid rotation");
                    if (row == 1) box = new Bounds(p, Vector3.zero);
                    box.Encapsulate(p);
                    pos.Add(p);
                    rot.Add(q);
                    row++;
                }
                if (data.Count > 0 && pos.Count != data[0].positions.Length)
                    throw new FormatException("Object count changed");
                data.Add(new Frame { time=t, positions=pos.ToArray(), rotations=rot.ToArray() });
            }
            Stop();
            frames = data;
            bounds = box;
            index = 0;
            message = Path.GetFileName(path);
        }

        void OnGUI()
        {
            GUILayout.Label("Scene recording", EditorStyles.boldLabel);
            GUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(recording || !EditorApplication.isPlaying))
                if (GUILayout.Button("Record")) Record();
            using (new EditorGUI.DisabledScope(!recording))
                if (GUILayout.Button("Stop")) { Stop(); message = "Stopped. Export before leaving Play mode."; }
            using (new EditorGUI.DisabledScope(recording))
            {
                if (GUILayout.Button("Open CSV")) TryFile(Load);
                using (new EditorGUI.DisabledScope(frames.Count == 0))
                    if (GUILayout.Button("Export CSV")) TryFile(Export);
            }
            GUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(message, MessageType.Info);
            if (frames.Count == 0) return;
            using (new EditorGUI.DisabledScope(recording))
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(playing ? "Pause" : "Play"))
                {
                    playing = !playing;
                    if (playing && index == frames.Count - 1) index = 0;
                    begin = EditorApplication.timeSinceStartup - frames[index].time;
                }
                if (GUILayout.Button("Step")) { playing=false; index=Math.Min(index+1, frames.Count-1); }
                if (GUILayout.Button("Reset")) { playing=false; index=0; }
                GUILayout.EndHorizontal();
                if (frames.Count > 1)
                {
                    int next = EditorGUILayout.IntSlider(index, 0, frames.Count-1);
                    if (next != index) { playing=false; index=next; }
                }
            }
            Frame f = frames[index];
            GUILayout.Label($"Frame {index+1}/{frames.Count}   {f.time:F2} s   Objects {f.positions.Length}");
            GUILayout.Label("Top view   X right / Z up   •   Unity world units");
            Rect area = GUILayoutUtility.GetRect(100, 200, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area, new Color(0.05f,0.10f,0.14f));
            float scale = Mathf.Min((area.width-32)/Mathf.Max(1,bounds.size.x),
                                    (area.height-32)/Mathf.Max(1,bounds.size.z));
            for (int i=0; i<f.positions.Length; i++)
            {
                Vector3 d = f.positions[i]-bounds.center;
                Vector2 v = area.center + new Vector2(d.x,-d.z)*scale;
                EditorGUI.DrawRect(new Rect(v.x-4,v.y-4,8,8), Color.cyan);
                GUI.Label(new Rect(v.x+5,v.y-10,40,20), (i+1).ToString(), EditorStyles.whiteLabel);
            }
            GUILayout.Label("Object 1   XYZ " + f.positions[0].ToString("F2"));
        }

        void TryFile(Action operation)
        {
            try { operation(); }
            catch (Exception e) { message = "File error: " + e.Message; }
        }
    }
}

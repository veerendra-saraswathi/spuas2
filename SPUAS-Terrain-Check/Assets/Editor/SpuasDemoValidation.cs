using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SpuasDemoValidation
{
    const string Title = "SPUAS demo validation";
    const string Header = "source,sample,time_s,gps_status,altitude_agl_m,battery_pct,ground_speed_m_s,cumulative_distance_m,last_completed_run,playback_rate";
    // Reference values for examples/luxembourg-30m-test.csv, independent of preview state.
    static readonly string[] Expected = {
        "0,0,segment_start,20,100,,0.000,included",
        "1,60,fix,20,99,9.9640,597.840,included",
        "2,120,fix,20,98,9.9640,1195.681,included",
        "3,180,missing,20,97,,1195.681,included",
        "4,240,segment_start,30,96,,1195.681,included",
        "5,300,fix,20,95,9.9640,1793.522,included"
    };

    [MenuItem("Tools/SPUAS/Validate demo export")]
    static void SelectReport()
    {
        string file = EditorUtility.OpenFilePanel(Title, Directory.GetParent(Application.dataPath).FullName, "csv");
        if (string.IsNullOrEmpty(file)) return;
        string message;
        try
        {
            message = Check(File.ReadAllLines(file));
            Debug.Log(Title + " | " + message);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is FormatException)
        {
            message = "FAIL — " + error.Message;
            Debug.LogWarning(Title + " | " + message);
        }
        EditorUtility.DisplayDialog(Title, message, "OK");
    }

    public static string Check(string[] lines)
    {
        if (lines.Length == 0 || lines[0] != Header)
            throw new FormatException("Select the validation CSV exported by Track preview.");
        if (lines.Length != 7)
            throw new FormatException("Expected 6 samples. Found " + (lines.Length - 1) + ".");
        string[] fields = Header.Split(',');
        string rate = null;
        for (int i = 0; i < Expected.Length; i++)
        {
            string[] row = lines[i + 1].Split(',');
            if (row.Length != fields.Length || row[0] != "\"luxembourg-30m-test.csv\"")
                throw new FormatException("Expected an unedited Unity export for luxembourg-30m-test.csv at sample " + i + ".");
            string[] expected = Expected[i].Split(',');
            for (int j = 0; j < expected.Length; j++)
                if (row[j + 1] != expected[j])
                    throw new FormatException("Sample " + i + ", " + fields[j + 1] +
                        " expected [" + expected[j] + "], found [" + row[j + 1] + "].");
            if (i == 0) rate = row[9];
            if (row[9] != rate || Array.IndexOf(new[] {"1×","5×","10×","30×","60×"}, rate) < 0)
                throw new FormatException("Reset and complete the demo at one playback speed before exporting.");
        }
        return "PASS — " + rate + " | 6 samples | 5 fixes | GPS gap at 180 s | 1793.522 m";
    }
}

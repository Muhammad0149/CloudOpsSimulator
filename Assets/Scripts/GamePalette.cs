using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The colours that carry a meaning: good / warning / bad and one per request type. Each exists twice,
/// as the normal colour and as one that stays distinct with red-green or blue-yellow colour blindness.
/// Colour is never the only sign: request types also have shapes and states are written out.
/// </summary>
public static class GamePalette
{
    private class Entry
    {
        public readonly Color[] Colors = new Color[2];
        public readonly string[] Hex = new string[2];

        public Entry(string normal, string friendly)
        {
            Hex[0] = normal;
            Hex[1] = friendly;
            for (int i = 0; i < 2; i++) ColorUtility.TryParseHtmlString(Hex[i], out Colors[i]);
        }
    }

    private static readonly Entry[] Status =
    {
        new Entry("#10B981", "#5AA9F5"),
        new Entry("#F59E0B", "#F0E442"),
        new Entry("#EF4444", "#D55E00")
    };

    // In the order of RequestType.
    private static readonly Dictionary<RequestType, Entry> Traffic = new Dictionary<RequestType, Entry>
    {
        { RequestType.Static,    new Entry("#4ADE80", "#12A67C") },
        { RequestType.Read,      new Entry("#618CFF", "#3D63F5") },
        { RequestType.Write,     new Entry("#FF9933", "#F0A030") },
        { RequestType.Upload,    new Entry("#FAD926", "#FFF480") },
        { RequestType.Search,    new Entry("#2ED9D9", "#B4E8FF") },
        { RequestType.Malicious, new Entry("#F23838", "#C43C00") },
        { RequestType.Inference, new Entry("#ED4DF2", "#D873D8") }
    };

    private static int _set; // 0 normal, 1 colour-blind friendly

    public static Color Good => Status[0].Colors[_set];
    public static Color Warn => Status[1].Colors[_set];
    public static Color Bad => Status[2].Colors[_set];
    public static string GoodHex => Status[0].Hex[_set];
    public static string WarnHex => Status[1].Hex[_set];
    public static string BadHex => Status[2].Hex[_set];

    public static Color GetTraffic(RequestType type) => Traffic.TryGetValue(type, out Entry e) ? e.Colors[_set] : Color.white;
    public static string GetTrafficHex(RequestType type) => Traffic.TryGetValue(type, out Entry e) ? e.Hex[_set] : "#FFFFFF";

    /// <summary>Switches the palette and repaints everything that is already on the screen.</summary>
    public static void Use(bool friendly)
    {
        int set = friendly ? 1 : 0;
        if (set == _set) return;
        int old = _set;
        _set = set;
        if (Application.isPlaying) Repaint(old, set);
    }

    private static void Repaint(int from, int to)
    {
        var entries = new List<Entry>(Status);
        entries.AddRange(Traffic.Values);
        var hex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Entry e in entries) hex[e.Hex[from]] = e.Hex[to];

        foreach (Graphic g in UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include))
            foreach (Entry e in entries)
            {
                Color c = g.color, old = e.Colors[from];
                if (Mathf.Abs(c.r - old.r) + Mathf.Abs(c.g - old.g) + Mathf.Abs(c.b - old.b) > 0.01f) continue;
                Color now = e.Colors[to];
                g.color = new Color(now.r, now.g, now.b, c.a);
                break;
            }

        foreach (TMP_Text t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            if (t.text != null && t.text.IndexOf('#') >= 0)
                t.text = Regex.Replace(t.text, "#[0-9A-Fa-f]{6}", m => hex.TryGetValue(m.Value, out string now) ? now : m.Value);
    }
}

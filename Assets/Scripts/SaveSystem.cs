using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Reads and writes save files: one autosave and a few manual slots for each of Survival and Sandbox.
/// Files are JSON in the "Saves" folder under <see cref="Application.persistentDataPath"/>.
/// </summary>
public static class SaveSystem
{
    public const int AutoSlot = 0;
    public const int ManualSlots = 3; // slots 1..ManualSlots

    private static string _folder;
    public static string Folder => _folder ??= Path.Combine(Application.persistentDataPath, "Saves");

    private static string PathFor(GameMode mode, int slot) =>
        Path.Combine(Folder, $"{mode.ToString().ToLowerInvariant()}_{(slot == AutoSlot ? "auto" : slot.ToString(CultureInfo.InvariantCulture))}.json");

    /// <summary>Campaign levels last a few minutes and keep their stars, so only the open-ended modes have saves.</summary>
    public static bool Supports(GameMode mode) => mode == GameMode.Survival || mode == GameMode.Sandbox;

    public static bool Exists(GameMode mode, int slot) => File.Exists(PathFor(mode, slot));

    public static bool HasAny(GameMode mode)
    {
        for (int slot = AutoSlot; slot <= ManualSlots; slot++) if (Exists(mode, slot)) return true;
        return false;
    }

    public static bool Write(SaveGame save, int slot)
    {
        string path = PathFor(save.Mode, slot);
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            // Written next to the old file first, so a crash half-way can't destroy the last good save.
            File.WriteAllText(temp, JsonUtility.ToJson(save));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            Debug.Log($"[SAVE] Wrote {path}");
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[SAVE] Could not write {path}: {e.Message}");
            return false;
        }
    }

    /// <summary>Loads a slot. Returns null when it is empty (problem is null) or unusable (problem says why).</summary>
    public static SaveGame Read(GameMode mode, int slot, out string problem)
    {
        problem = null;
        string path = PathFor(mode, slot);
        if (!File.Exists(path)) return null;

        try
        {
            SaveGame save = JsonUtility.FromJson<SaveGame>(File.ReadAllText(path));
            if (save == null || save.Version < 1 || save.Mode != mode) problem = "This file is damaged and can't be loaded.";
            else if (save.Version > SaveGame.CurrentVersion) problem = "This file was made by a newer version of the game.";
            if (problem == null) return save;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            problem = e is ArgumentException ? "This file is damaged and can't be loaded." : "This file can't be opened.";
            Debug.LogWarning($"[SAVE] Could not read {path}: {e.Message}");
        }
        return null;
    }

    public static bool Delete(GameMode mode, int slot)
    {
        string path = PathFor(mode, slot);
        try
        {
            File.Delete(path); // no error when it doesn't exist
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning($"[SAVE] Could not delete {path}: {e.Message}");
            return false;
        }
    }

    /// <summary>One line describing a save, e.g. "Wave 5 · 04:12 · $1,240 · 14 nodes".</summary>
    public static string Describe(SaveGame save)
    {
        int s = Mathf.FloorToInt(save.Telemetry.SessionTime);
        string text = save.Wave.TrafficStarted ? $"Wave {save.Wave.Wave}" : "Preparation";
        text += $"  ·  {s / 60:00}:{s % 60:00}";
        if (save.Mode != GameMode.Sandbox) text += $"  ·  {(save.Telemetry.Budget < 0f ? "-" : "")}${Mathf.Abs(save.Telemetry.Budget):N0}";
        return $"{text}  ·  {save.Nodes.Count} node{(save.Nodes.Count == 1 ? "" : "s")}";
    }

    public static string DescribeDate(SaveGame save) =>
        DateTime.TryParse(save.SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime utc)
            ? utc.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture)
            : "";
}

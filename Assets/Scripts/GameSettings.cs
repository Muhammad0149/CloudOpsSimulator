using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Display, audio and accessibility settings. Values are stored in PlayerPrefs and applied when the game starts.
/// Unity itself remembers the resolution and full-screen mode.
///
/// Audio: MasterVolume already applies to every sound. When music and effects are added, multiply
/// each AudioSource's volume by <see cref="MusicVolume"/> or <see cref="EffectsVolume"/> and
/// update it on <see cref="Changed"/>.
/// </summary>
public static class GameSettings
{
    public const float MinBrightness = 0.5f;
    public const float MaxBrightness = 1.5f;

    private const string BrightnessKey = "Settings_Brightness";
    private const string VSyncKey = "Settings_VSync";
    private const string MasterKey = "Settings_MasterVolume";
    private const string MusicKey = "Settings_MusicVolume";
    private const string EffectsKey = "Settings_EffectsVolume";
    private const string SizeKey = "Settings_InterfaceSize";
    private const string ColorBlindKey = "Settings_ColorBlindColors";
    private const string ReduceMotionKey = "Settings_ReduceMotion";

    /// <summary>Raised after any value changed.</summary>
    public static event Action Changed;

    // ─── Values ──────────────────────────────────────

    /// <summary>1 is the original picture; applies to the whole screen including menus.</summary>
    public static float Brightness
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 1f), MinBrightness, MaxBrightness);
        set => Store(BrightnessKey, Mathf.Clamp(value, MinBrightness, MaxBrightness));
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
        set => Store(VSyncKey, value);
    }

    public static float MasterVolume
    {
        get => Volume(MasterKey);
        set => Store(MasterKey, Mathf.Clamp01(value));
    }

    public static float MusicVolume
    {
        get => Volume(MusicKey);
        set => Store(MusicKey, Mathf.Clamp01(value));
    }

    public static float EffectsVolume
    {
        get => Volume(EffectsKey);
        set => Store(EffectsKey, Mathf.Clamp01(value));
    }

    // ─── Accessibility ───────────────────────────────

    /// <summary>1 is the normal size of menus and the HUD. <see cref="InterfaceScale"/> limits it to what fits.</summary>
    public static float InterfaceSize
    {
        get => _interfaceSize;
        set => Store(SizeKey, Mathf.Clamp(value, 0.85f, 1.15f));
    }

    /// <summary>Colours that stay distinct with the common kinds of colour blindness.</summary>
    public static bool ColorBlindColors
    {
        get => PlayerPrefs.GetInt(ColorBlindKey, 0) == 1;
        set => Store(ColorBlindKey, value);
    }

    /// <summary>Stops everything that blinks, pulses, spins or bursts. Moving requests stay: they are the game.</summary>
    public static bool ReduceMotion
    {
        get => _reduceMotion;
        set => Store(ReduceMotionKey, value);
    }

    /// <summary>The clock for pulsing and spinning effects; it stands still when motion is reduced.</summary>
    public static float MotionTime => _reduceMotion ? 0f : Time.unscaledTime;

    private static float _interfaceSize = 1f; // read every frame, so kept here as well
    private static bool _reduceMotion;

    private static float Volume(string key) => Mathf.Clamp01(PlayerPrefs.GetFloat(key, 1f));

    private static void Store(string key, float value)
    {
        PlayerPrefs.SetFloat(key, value);
        Apply();
    }

    private static void Store(string key, bool value)
    {
        PlayerPrefs.SetInt(key, value ? 1 : 0);
        Apply();
    }

    // ─── Applying ────────────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        AudioListener.volume = MasterVolume;
        ScreenBrightness.Set(Brightness);
        _interfaceSize = Mathf.Clamp(PlayerPrefs.GetFloat(SizeKey, 1f), 0.85f, 1.15f);
        _reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1;
        GamePalette.Use(ColorBlindColors);
        Changed?.Invoke();
    }

    /// <summary>Writes the values to disk (call when the settings screen closes).</summary>
    public static void Save() => PlayerPrefs.Save();

    public static void ResetAudio()
    {
        PlayerPrefs.DeleteKey(MasterKey);
        PlayerPrefs.DeleteKey(MusicKey);
        PlayerPrefs.DeleteKey(EffectsKey);
        Apply();
    }

    public static void ResetPicture()
    {
        PlayerPrefs.DeleteKey(BrightnessKey);
        PlayerPrefs.DeleteKey(VSyncKey);
        Apply();
    }

    public static void ResetAccessibility()
    {
        PlayerPrefs.DeleteKey(SizeKey);
        PlayerPrefs.DeleteKey(ColorBlindKey);
        PlayerPrefs.DeleteKey(ReduceMotionKey);
        Apply();
    }

    // ─── Display ─────────────────────────────────────

    public static Vector2Int DesktopSize => new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
    public static Vector2Int CurrentSize => new Vector2Int(Screen.width, Screen.height);

    /// <summary>Sizes to offer, smallest first. Windows must be smaller than the desktop to fit on it.</summary>
    public static List<Vector2Int> GetResolutions(bool fullscreen)
    {
        Vector2Int desktop = DesktopSize;
        var sizes = new List<Vector2Int>();
        void Add(int w, int h)
        {
            var size = new Vector2Int(w, h);
            bool fits = fullscreen ? w <= desktop.x && h <= desktop.y : w < desktop.x && h < desktop.y;
            if (w >= 1024 && h >= 600 && fits && !sizes.Contains(size)) sizes.Add(size);
        }

        foreach (Resolution r in Screen.resolutions) Add(r.width, r.height);
        if (fullscreen) Add(desktop.x, desktop.y);
        else
        {
            Add(1280, 720);
            Add(1600, 900);
            Add(1920, 1080);
            Add(2560, 1440);
        }

        // The size in use, e.g. a window that was resized by hand.
        if (Screen.fullScreen == fullscreen && !sizes.Contains(CurrentSize)) sizes.Add(CurrentSize);
        if (sizes.Count == 0) sizes.Add(CurrentSize);
        sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return sizes;
    }

    public static void SetDisplay(Vector2Int size, bool fullscreen)
    {
        Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        Debug.Log($"[SETTINGS] Display set to {size.x}x{size.y}, {(fullscreen ? "full screen" : "windowed")}.");
    }
}

/// <summary>
/// Brightens or darkens the finished picture with full-screen layers on top of everything.
/// Post-processing would only reach the 3D world, not the interface.
/// </summary>
public static class ScreenBrightness
{
    private static GameObject _root;
    private static readonly Material[] _layers = new Material[2];

    public static void Set(float brightness)
    {
        bool neutral = Mathf.Approximately(brightness, 1f);
        if (_root == null)
        {
            if (neutral || !Create()) return;
        }
        _root.SetActive(!neutral);

        // Blending happens in linear light, so the slider value is converted first.
        // One layer can at most double the light; the second takes over the rest.
        float gain = Mathf.Pow(brightness, 2.2f);
        float first = Mathf.Min(gain, 2f);
        _layers[0].SetFloat("_Gain", first * 0.5f);
        _layers[1].SetFloat("_Gain", gain / first * 0.5f);
    }

    private static bool Create()
    {
        Shader shader = Resources.Load<Shader>("ScreenBrightness");
        if (shader == null)
        {
            Debug.LogWarning("[SETTINGS] ScreenBrightness shader is missing; brightness has no effect.");
            return false;
        }

        _root = new GameObject("ScreenBrightness", typeof(Canvas));
        UnityEngine.Object.DontDestroyOnLoad(_root);
        Canvas canvas = _root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue; // no GraphicRaycaster, so clicks pass through

        for (int i = 0; i < _layers.Length; i++)
        {
            _layers[i] = new Material(shader) { name = "ScreenBrightness" + i };
            Image image = UIFactory.CreatePanel(_root.transform, "Layer" + i, Color.white, false, false);
            image.material = _layers[i];
            UIFactory.Fill(image.rectTransform);
        }
        return true;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// The settings screen: display, audio, controls and accessibility. The main menu and the pause menu both show
/// it inside their own window and pass Escape on through <see cref="HandleEscape"/>.
/// </summary>
public class SettingsView : MonoBehaviour
{
    public enum Tab { Display, Audio, Controls, Accessibility }

    private const float ContentHeight = 612f;
    private const float KeepSeconds = 12f;

    private static readonly Color Selected = UIFactory.ButtonSelected;
    private static readonly Color Neutral = new Color(0.12f, 0.16f, 0.26f);
    private static readonly Color Positive = UIFactory.ButtonPrimary;
    private static readonly Color RowColor = new Color(0.05f, 0.075f, 0.135f, 0.9f);

    private RectTransform _content;
    private readonly List<Button> _tabs = new List<Button>();
    private Button _reset;
    private Tab _tab = Tab.Display;

    // Display
    private bool _pendingFullscreen;
    private List<Vector2Int> _sizes = new List<Vector2Int>();
    private int _sizeIndex;
    private TextMeshProUGUI _sizeText;
    private Button _fullBtn, _windowBtn, _apply;
    private ConfirmDialog _keepDialog;
    private float _keepUntil;
    private Vector2Int _previousSize;
    private bool _previousFullscreen;

    // Controls
    private readonly Dictionary<GameAction, Button> _keyButtons = new Dictionary<GameAction, Button>();
    private GameAction? _listening;
    private int _listenFrame;
    private TextMeshProUGUI _keyStatus;

    // ─── Construction ────────────────────────────────

    /// <summary>Fills a window (a vertical layout) with the settings screen.</summary>
    public static SettingsView Create(RectTransform card, Action onClose)
    {
        SettingsView view = card.gameObject.AddComponent<SettingsView>();
        view.Build(card, onClose);
        return view;
    }

    private void Build(RectTransform card, Action onClose)
    {
        UIFactory.CreateText(card, "Title", "<b>SETTINGS</b>", 30f, TextAlignmentOptions.Center);

        RectTransform tabs = UIFactory.CreateRow(card, "Tabs", 48f, 10f);
        foreach (Tab tab in Enum.GetValues(typeof(Tab)))
        {
            Tab t = tab;
            Button b = UIFactory.CreateButton(tabs, "Tab_" + tab, tab.ToString().ToUpperInvariant(), Neutral, () => Show(t), 17f);
            UIFactory.EqualColumn(b);
            _tabs.Add(b);
        }

        _content = UIFactory.CreateRect("Content", card);
        _content.gameObject.AddComponent<LayoutElement>().preferredHeight = ContentHeight;

        RectTransform footer = UIFactory.CreateRow(card, "Footer", 48f, 12f);
        _reset = UIFactory.CreateButton(footer, "Reset", "RESET", Neutral, AskReset, 16f);
        Button done = UIFactory.CreateButton(footer, "Done", "DONE", Positive, () => onClose?.Invoke(), 17f);
        UIFactory.EqualColumn(_reset);
        UIFactory.EqualColumn(done);
        Show(_tab);
    }

    private void OnEnable()
    {
        if (_content != null) Show(_tab); // the window may have changed since last time
    }

    private void OnDisable()
    {
        _listening = null;
        if (_keepDialog != null) RevertDisplay();
        GameSettings.Save();
    }

    public void Show(Tab tab)
    {
        _tab = tab;
        _listening = null;
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].image.color = i == (int)tab ? Selected : Neutral;
        UIFactory.Clear(_content);
        _keyButtons.Clear();
        UIFactory.GetLabel(_reset).text = $"<b>RESET {tab.ToString().ToUpperInvariant()}</b>";

        switch (tab)
        {
            case Tab.Display: BuildDisplay(); break;
            case Tab.Audio: BuildAudio(); break;
            case Tab.Controls: BuildControls(); break;
            case Tab.Accessibility: BuildAccessibility(); break;
        }
    }

    private void AskReset()
    {
        // Sliders are quickly set again, a whole keyboard layout is not.
        if (_tab != Tab.Controls)
        {
            ResetTab();
            return;
        }
        ConfirmDialog.Show(this, "Reset all keys?", "Every key goes back to its default. The keys you changed are lost.", "RESET KEYS", ResetTab);
    }

    private void ResetTab()
    {
        switch (_tab)
        {
            case Tab.Display: GameSettings.ResetPicture(); break;
            case Tab.Audio: GameSettings.ResetAudio(); break;
            case Tab.Controls: GameKeys.ResetAll(); break;
            case Tab.Accessibility: GameSettings.ResetAccessibility(); break;
        }
        Show(_tab);
        if (_tab == Tab.Display)
        {
            // Full screen at the desktop's size is only prepared; APPLY switches to it.
            _pendingFullscreen = true;
            LoadSizes(GameSettings.DesktopSize);
        }
        else if (_tab == Tab.Controls) SetKeyStatus("All keys are back to their defaults.", UIFactory.HexGood);
    }

    /// <summary>Escape first cancels what is going on inside. Returns false when the screen may close.</summary>
    public bool HandleEscape()
    {
        if (ConfirmDialog.IsOpen)
        {
            ConfirmDialog.Current.Cancel();
            return true;
        }
        if (_listening.HasValue)
        {
            StopListening("Nothing changed.", UIFactory.HexMuted);
            return true;
        }
        return false;
    }

    // ─── Rows ────────────────────────────────────────

    private RectTransform StartColumn(float spacing)
    {
        VerticalLayoutGroup v = UIFactory.CreateColumn(_content, "Rows", spacing);
        UIFactory.Fill((RectTransform)v.transform);
        return (RectTransform)v.transform;
    }

    /// <summary>A setting with its name and explanation on the left. Returns the area for the control.</summary>
    private static RectTransform AddRow(Transform parent, string name, string hint)
    {
        Image row = UIFactory.CreatePanel(parent, "Row_" + name, RowColor, true, false);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 78f;
        TextMeshProUGUI label = UIFactory.CreateText(row.transform, "Label",
            $"<b>{name}</b>\n<size=78%><color={UIFactory.HexMuted}>{hint}</color></size>", 19f);
        label.lineSpacing = 6f;
        UIFactory.Fill(label.rectTransform, 22f, 0f, 500f, 0f);

        RectTransform control = UIFactory.CreateRect("Control", row.transform);
        UIFactory.Place(control, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(460f, 46f));
        HorizontalLayoutGroup h = control.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        return control;
    }

    private static Button AddChoice(Transform row, string label, bool selected, UnityEngine.Events.UnityAction onClick)
    {
        Button b = UIFactory.CreateButton(row, "Choice_" + label, label, selected ? Selected : Neutral, onClick, 16f);
        UIFactory.EqualColumn(b);
        return b;
    }

    /// <summary>Buttons of which exactly one is selected.</summary>
    private static void AddChoices(Transform row, string[] labels, int selected, Action<int> onChosen)
    {
        var buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            buttons[i] = AddChoice(row, labels[i], i == selected, () =>
            {
                for (int k = 0; k < buttons.Length; k++) buttons[k].image.color = k == index ? Selected : Neutral;
                onChosen(index);
            });
        }
    }

    private static void AddSlider(Transform parent, string name, string hint, float min, float max, float value, Action<float> onChanged)
    {
        RectTransform row = AddRow(parent, name, hint);
        TextMeshProUGUI percent = null;
        Slider slider = UIFactory.CreateSlider(row, "Slider_" + name, min * 20f, max * 20f, value * 20f, v =>
        {
            float result = Mathf.Round(v) / 20f; // steps of 5%
            percent.text = $"<b>{Mathf.RoundToInt(result * 100f)}%</b>";
            onChanged(result);
        });
        slider.wholeNumbers = true;
        slider.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        percent = UIFactory.CreateText(row, "Value", $"<b>{Mathf.RoundToInt(value * 100f)}%</b>", 18f, TextAlignmentOptions.MidlineRight);
        percent.gameObject.AddComponent<LayoutElement>().preferredWidth = 72f;
    }

    private static void AddNote(Transform parent, string text)
    {
        TextMeshProUGUI note = UIFactory.CreateText(parent, "Note", text, 16f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        note.margin = new Vector4(22f, 6f, 22f, 0f);
    }

    // ─── Display ─────────────────────────────────────

    private void BuildDisplay()
    {
        _pendingFullscreen = Screen.fullScreen;
        RectTransform rows = StartColumn(12f);

        RectTransform mode = AddRow(rows, "Display mode", "Fill the whole screen or play in a window.");
        _fullBtn = AddChoice(mode, "FULL SCREEN", false, () => SetPendingMode(true));
        _windowBtn = AddChoice(mode, "WINDOWED", false, () => SetPendingMode(false));

        RectTransform size = AddRow(rows, "Resolution", "Lower values run faster, higher ones look sharper.");
        UIFactory.CreateButton(size, "Smaller", "‹", Neutral, () => StepSize(-1), 26f).gameObject.AddComponent<LayoutElement>().preferredWidth = 48f;
        Image box = UIFactory.CreatePanel(size, "SizeBox", UIFactory.PanelInset, true, false);
        box.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        _sizeText = UIFactory.CreateText(box.transform, "Size", "", 18f, TextAlignmentOptions.Center);
        UIFactory.Fill(_sizeText.rectTransform);
        UIFactory.CreateButton(size, "Larger", "›", Neutral, () => StepSize(1), 26f).gameObject.AddComponent<LayoutElement>().preferredWidth = 48f;
        _apply = UIFactory.CreateButton(size, "Apply", "APPLY", Positive, ApplyDisplay, 16f);
        _apply.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;

        RectTransform vsync = AddRow(rows, "V-Sync", "Prevents tearing and keeps the graphics card cooler.");
        AddChoices(vsync, new[] { "ON", "OFF" }, GameSettings.VSync ? 0 : 1, i => GameSettings.VSync = i == 0);

        AddSlider(rows, "Brightness", "Changes the whole picture, menus included.",
            GameSettings.MinBrightness, GameSettings.MaxBrightness, GameSettings.Brightness, v => GameSettings.Brightness = v);

        if (Application.isEditor)
            AddNote(rows, $"<color={UIFactory.HexWarn}>In the Unity Editor the display mode and resolution can't be changed.</color> Build the game to try them.");

        LoadSizes(GameSettings.CurrentSize);
    }

    private void SetPendingMode(bool fullscreen)
    {
        if (_pendingFullscreen == fullscreen) return;
        _pendingFullscreen = fullscreen;
        LoadSizes(fullscreen ? GameSettings.DesktopSize : GameSettings.CurrentSize);
    }

    /// <summary>Lists the sizes for the chosen mode and selects the wanted one, or the next smaller.</summary>
    private void LoadSizes(Vector2Int wanted)
    {
        _sizes = GameSettings.GetResolutions(_pendingFullscreen);
        _sizeIndex = 0;
        for (int i = 0; i < _sizes.Count; i++)
            if (_sizes[i].x <= wanted.x && _sizes[i].y <= wanted.y) _sizeIndex = i;
        RefreshDisplay();
    }

    private void StepSize(int step)
    {
        _sizeIndex = Mathf.Clamp(_sizeIndex + step, 0, _sizes.Count - 1);
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        if (_sizeText == null) return;
        Vector2Int size = _sizes[_sizeIndex];
        _sizeText.text = $"<b>{size.x} × {size.y}</b>";
        _fullBtn.image.color = _pendingFullscreen ? Selected : Neutral;
        _windowBtn.image.color = _pendingFullscreen ? Neutral : Selected;
        _apply.interactable = !Application.isEditor && (_pendingFullscreen != Screen.fullScreen || size != GameSettings.CurrentSize);
    }

    private void ApplyDisplay()
    {
        _previousSize = GameSettings.CurrentSize;
        _previousFullscreen = Screen.fullScreen;
        GameSettings.SetDisplay(_sizes[_sizeIndex], _pendingFullscreen);
        ShowKeepDialog();
    }

    /// <summary>Undoes the change by itself, in case the new setting can't be seen or used.</summary>
    private void ShowKeepDialog()
    {
        _keepDialog = ConfirmDialog.Show(this, "Keep this display setting?", "", "KEEP", CloseKeepDialog, "CHANGE BACK", RevertDisplay, false);
        _keepUntil = Time.unscaledTime + KeepSeconds;
    }

    private void CloseKeepDialog()
    {
        _keepDialog = null;
        if (_tab == Tab.Display) LoadSizes(GameSettings.CurrentSize);
    }

    private void RevertDisplay()
    {
        GameSettings.SetDisplay(_previousSize, _previousFullscreen);
        _pendingFullscreen = _previousFullscreen;
        ConfirmDialog.Close(); // still open when the time ran out
        _keepDialog = null;
        if (_tab == Tab.Display) LoadSizes(_previousSize);
    }

    // ─── Audio ───────────────────────────────────────

    private void BuildAudio()
    {
        RectTransform rows = StartColumn(12f);
        AddSlider(rows, "Master volume", "Everything you hear.", 0f, 1f, GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
        AddSlider(rows, "Music", "Background music.", 0f, 1f, GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
        AddSlider(rows, "Sound effects", "Alerts, clicks and events.", 0f, 1f, GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v);
        AddNote(rows, $"<color={UIFactory.HexWarn}>The game has no sound yet.</color> Your choices are saved and will apply once it does.");
    }

    // ─── Controls ────────────────────────────────────

    private void BuildControls()
    {
        _keyStatus = UIFactory.CreateText(_content, "Status", "", 17f, TextAlignmentOptions.Center);
        UIFactory.Place(_keyStatus.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 28f));
        SetKeyStatus("Click a key to change it.", UIFactory.HexMuted);

        RectTransform left = KeyColumn("Left", 0f), right = KeyColumn("Right", 0.5f);
        KeyHeader(left, "CAMERA");
        for (GameAction a = GameAction.PanUp; a <= GameAction.FitView; a++) KeyRow(left, a);
        KeyHeader(left, "GAME");
        for (GameAction a = GameAction.Pause; a <= GameAction.Help; a++) KeyRow(left, a);
        KeyHeader(right, "PLACE A SERVICE");
        for (GameAction a = GameAction.Build0; a <= GameAction.Build16; a++) KeyRow(right, a);

        TextMeshProUGUI fixedKeys = UIFactory.CreateText(left, "Fixed",
            $"<color={UIFactory.HexMuted}>Fixed: the mouse, Esc, Enter, and the arrow keys in menus.</color>", 15f);
        fixedKeys.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
    }

    private RectTransform KeyColumn(string name, float anchor)
    {
        VerticalLayoutGroup v = UIFactory.CreateColumn(_content, name, 3f);
        RectTransform rt = (RectTransform)v.transform;
        rt.anchorMin = new Vector2(anchor, 0f);
        rt.anchorMax = new Vector2(anchor + 0.5f, 1f);
        rt.offsetMin = new Vector2(anchor > 0f ? 10f : 0f, 0f);
        rt.offsetMax = new Vector2(anchor > 0f ? 0f : -10f, -34f);
        return rt;
    }

    private static void KeyHeader(Transform column, string text)
    {
        TextMeshProUGUI t = UIFactory.CreateText(column, "Header", $"<color={UIFactory.HexAccent}><b>{text}</b></color>", 15f, TextAlignmentOptions.BottomLeft);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
    }

    private void KeyRow(Transform column, GameAction action)
    {
        Image row = UIFactory.CreatePanel(column, "Key_" + action, RowColor, true, false);
        row.sprite = UIFactory.RoundedSmallSprite;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 29f;
        TextMeshProUGUI label = UIFactory.CreateText(row.transform, "Label", GameKeys.GetName(action), 16f);
        UIFactory.Fill(label.rectTransform, 14f, 0f, 150f, 0f);

        Button b = UIFactory.CreateButton(row.transform, "Rebind_" + action, GameKeys.Label(action), Neutral, () => Listen(action), 15f);
        b.image.sprite = UIFactory.RoundedSmallSprite;
        UIFactory.Place((RectTransform)b.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-3f, 0f), new Vector2(136f, -5f));
        _keyButtons[action] = b;
    }

    private void Listen(GameAction action)
    {
        RefreshKeys();
        _listenFrame = Time.frameCount;
        _listening = action;
        _keyButtons[action].image.color = Selected;
        UIFactory.GetLabel(_keyButtons[action]).text = "<b>Press a key</b>";
        SetKeyStatus($"Press the new key for <b>{GameKeys.GetName(action)}</b>, or Esc to cancel.", UIFactory.HexWarn);
    }

    private void StopListening(string message, string hex)
    {
        _listening = null;
        RefreshKeys();
        SetKeyStatus(message, hex);
    }

    private void RefreshKeys()
    {
        foreach (var pair in _keyButtons)
        {
            pair.Value.image.color = Neutral;
            UIFactory.GetLabel(pair.Value).text = $"<b>{GameKeys.Label(pair.Key)}</b>";
        }
    }

    private void SetKeyStatus(string text, string hex)
    {
        if (_keyStatus != null) _keyStatus.text = $"<color={hex}>{text}</color>";
    }

    /// <summary>Assigns the key the player pressed while listening.</summary>
    private void Assign(Key key)
    {
        GameAction action = _listening.Value;
        if (!GameKeys.Rebind(action, key, out GameAction? swapped))
        {
            SetKeyStatus("That key is reserved. Press another one, or Esc to cancel.", UIFactory.HexBad);
            return;
        }
        string message = $"<b>{GameKeys.GetName(action)}</b> is now {GameKeys.Label(action)}.";
        if (swapped.HasValue) message += $" <b>{GameKeys.GetName(swapped.Value)}</b> took over {GameKeys.Label(swapped.Value)}.";
        StopListening(message, UIFactory.HexGood);
    }

    // ─── Accessibility ───────────────────────────────

    private static readonly float[] InterfaceSizes = { 0.85f, 1f, 1.15f };

    private void BuildAccessibility()
    {
        RectTransform rows = StartColumn(12f);

        int size = 1;
        for (int i = 0; i < InterfaceSizes.Length; i++)
            if (Mathf.Abs(GameSettings.InterfaceSize - InterfaceSizes[i]) < 0.05f) size = i;
        TextMeshProUGUI limit = null;
        void ShowLimit() => limit.text = InterfaceScale.Effective < GameSettings.InterfaceSize - 0.01f
            ? $"<color={UIFactory.HexWarn}>This window has room for {Mathf.RoundToInt(InterfaceScale.Effective * 100f)}% at most.</color> A higher resolution allows more."
            : "";
        AddChoices(AddRow(rows, "Interface size", "Text, buttons and panels, in menus and in the game."),
            new[] { "SMALL", "NORMAL", "LARGE" }, size, i => { GameSettings.InterfaceSize = InterfaceSizes[i]; ShowLimit(); });

        AddChoices(AddRow(rows, "Colour-blind friendly colours", "Blue, yellow and dark orange instead of green, amber and red."),
            new[] { "ON", "OFF" }, GameSettings.ColorBlindColors ? 0 : 1, i => GameSettings.ColorBlindColors = i == 0);

        AddChoices(AddRow(rows, "Reduce motion", "No blinking, pulsing, sparks or fades. Requests still move."),
            new[] { "ON", "OFF" }, GameSettings.ReduceMotion ? 0 : 1, i => GameSettings.ReduceMotion = i == 0);

        // Shows the effect of the settings above right away.
        Image preview = UIFactory.CreatePanel(rows, "Preview", UIFactory.PanelInset, true, false);
        preview.gameObject.AddComponent<LayoutElement>().preferredHeight = 110f;
        var sb = new System.Text.StringBuilder($"<color={UIFactory.HexMuted}>Preview</color>     ");
        sb.Append($"<color={UIFactory.HexGood}><b>● Healthy</b></color>     <color={UIFactory.HexWarn}><b>▲ Busy</b></color>     <color={UIFactory.HexBad}><b>× Overloaded</b></color>\n");
        foreach (RequestType t in RequestTypeInfo.All)
            sb.Append($"{RequestTypeInfo.GetTag(t)} {(t == RequestType.Malicious ? "Attack" : t.ToString())}     ");
        TextMeshProUGUI sample = UIFactory.CreateText(preview.transform, "Text", sb.ToString().TrimEnd(), 18f, TextAlignmentOptions.Center);
        sample.lineSpacing = 24f;
        UIFactory.Fill(sample.rectTransform, 22f, 0f, 22f, 0f);

        limit = UIFactory.CreateText(rows, "Limit", "", 16f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        limit.margin = new Vector4(22f, 6f, 22f, 0f);
        limit.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
        ShowLimit();
    }

    // ─── Per frame ───────────────────────────────────

    private void Update()
    {
        if (_keepDialog != null)
        {
            float left = _keepUntil - Time.unscaledTime;
            _keepDialog.Body.text = $"Changing back in {Mathf.Max(0, Mathf.CeilToInt(left))} seconds.";
            if (left <= 0f) RevertDisplay();
        }

        if (_listening.HasValue)
        {
            MenuNavigator.Suspend(); // arrows and Enter belong to the question now
            if (Time.frameCount == _listenFrame) return; // the Enter that chose this row is not the new key
            Key key = GameKeys.ReadPressedKey();
            if (key != Key.None && key != Key.Escape) Assign(key); // Escape arrives through HandleEscape
        }
    }
}

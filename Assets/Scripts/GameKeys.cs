using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>Everything a key can do. The Build entries follow the dock order.</summary>
public enum GameAction
{
    PanUp, PanDown, PanLeft, PanRight, Modifier, FitView,
    Pause, SpeedUp, SpeedDown, Repair, Isolate, Sell, Undo, Report, Metrics, Help,
    Build0, Build1, Build2, Build3, Build4, Build5, Build6, Build7, Build8,
    Build9, Build10, Build11, Build12, Build13, Build14, Build15, Build16
}

/// <summary>
/// The player's key bindings. All gameplay code asks this class instead of reading keys
/// directly, and every key shown on screen comes from <see cref="Label"/>, so a changed
/// binding shows up everywhere. Changes are stored in PlayerPrefs.
/// Escape, Enter, Ctrl and Alt are reserved and can't be assigned.
/// </summary>
public static class GameKeys
{
    private class Binding
    {
        public string Name;
        public Key Default;
        public Key Current;
        public Key Alternate; // also works, unless the player gave that key another job
    }

    public const int ActionCount = (int)GameAction.Build16 + 1;

    /// <summary>Raised after any binding changed, so labels can refresh.</summary>
    public static event Action Changed;

    private static Binding[] _bindings;

    private static readonly Key[] BuildDefaults =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9,
        Key.Digit0, Key.Y, Key.U, Key.I, Key.O, Key.P, Key.J, Key.K
    };

    private static Binding[] Bindings
    {
        get
        {
            if (_bindings == null) Load();
            return _bindings;
        }
    }

    private static string PrefKey(int action) => "Key_" + (GameAction)action;

    private static void Load()
    {
        _bindings = new Binding[ActionCount];
        Set(GameAction.PanUp, "Move camera up", Key.W, Key.UpArrow);
        Set(GameAction.PanDown, "Move camera down", Key.S, Key.DownArrow);
        Set(GameAction.PanLeft, "Move camera left", Key.A, Key.LeftArrow);
        Set(GameAction.PanRight, "Move camera right", Key.D, Key.RightArrow);
        Set(GameAction.Modifier, "Hold: faster camera, place several", Key.LeftShift, Key.RightShift);
        Set(GameAction.FitView, "Show the whole network", Key.F);
        Set(GameAction.Pause, "Pause / resume", Key.Space);
        Set(GameAction.SpeedUp, "Faster", Key.Equals, Key.NumpadPlus);
        Set(GameAction.SpeedDown, "Slower", Key.Minus, Key.NumpadMinus);
        Set(GameAction.Repair, "Repair selected", Key.R);
        Set(GameAction.Isolate, "Isolate / reconnect selected", Key.Q);
        Set(GameAction.Sell, "Sell selected", Key.Delete, Key.Backspace);
        Set(GameAction.Undo, "Undo (with Ctrl)", Key.Z);
        Set(GameAction.Report, "Incident report", Key.L);
        Set(GameAction.Metrics, "Finances & metrics", Key.M);
        Set(GameAction.Help, "Guide", Key.H, Key.F1);
        for (int i = 0; i < BuildDefaults.Length; i++)
            Set(Build(i), NodePlacementManager.GetServiceName(i), BuildDefaults[i]);

        var chosen = new bool[ActionCount];
        for (int i = 0; i < ActionCount; i++)
        {
            string stored = PlayerPrefs.GetString(PrefKey(i), "");
            if (!Enum.TryParse(stored, out Key key) || IsReserved(key)) continue;
            _bindings[i].Current = key;
            chosen[i] = true;
        }

        // The player gave this key another job before the action existed: the action takes a free one.
        for (int i = 0; i < ActionCount; i++)
        {
            int owner = FindOwner(_bindings[i].Current, (GameAction)i);
            if (chosen[i] || owner < 0 || !chosen[owner]) continue;
            for (Key key = Key.A; key <= Key.Z; key++)
            {
                if (key == GetDefault(GameAction.Undo) || FindOwner(key, (GameAction)i) >= 0) continue;
                _bindings[i].Current = key;
                break;
            }
        }

        // A hand-edited or half-written set could give one key two jobs: start clean instead.
        for (int i = 0; i < ActionCount; i++)
        {
            if (FindOwner(_bindings[i].Current, (GameAction)i) < 0) continue;
            Debug.LogWarning("[KEYS] Stored key bindings conflict; using the defaults.");
            foreach (Binding b in _bindings) b.Current = b.Default;
            break;
        }
    }

    private static Key GetDefault(GameAction action) => _bindings[(int)action].Default;

    private static void Set(GameAction action, string name, Key key, Key alternate = Key.None) =>
        _bindings[(int)action] = new Binding { Name = name, Default = key, Current = key, Alternate = alternate };

    // ─── Queries ─────────────────────────────────────

    /// <summary>The action that places the service with this dock index.</summary>
    public static GameAction Build(int serviceIndex) => GameAction.Build0 + serviceIndex;

    public static string GetName(GameAction action) => Bindings[(int)action].Name;
    public static Key GetKey(GameAction action) => Bindings[(int)action].Current;

    /// <summary>True in the frame the action's key goes down.</summary>
    public static bool Down(GameAction action) => Check(action, true);

    /// <summary>True for as long as the action's key is held.</summary>
    public static bool Held(GameAction action) => Check(action, false);

    public static bool CtrlHeld
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
        }
    }

    private static bool Check(GameAction action, bool thisFrame)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        Binding b = Bindings[(int)action];
        if (IsPressed(kb, b.Current, thisFrame)) return true;
        return b.Alternate != Key.None && IsPressed(kb, b.Alternate, thisFrame) && FindOwner(b.Alternate, action) < 0;
    }

    private static bool IsPressed(Keyboard kb, Key key, bool thisFrame)
    {
        if (key == Key.None) return false;
        KeyControl control = kb[key];
        return thisFrame ? control.wasPressedThisFrame : control.isPressed;
    }

    /// <summary>Another action that uses the key, or -1. Undo needs Ctrl, so it never clashes.</summary>
    private static int FindOwner(Key key, GameAction except)
    {
        if (except == GameAction.Undo) return -1;
        for (int i = 0; i < _bindings.Length; i++)
            if (i != (int)except && i != (int)GameAction.Undo && _bindings[i].Current == key) return i;
        return -1;
    }

    // ─── Rebinding ───────────────────────────────────

    public static bool IsReserved(Key key)
    {
        switch (key)
        {
            case Key.None:
            case Key.Escape:
            case Key.Enter:
            case Key.NumpadEnter:
            case Key.LeftCtrl:
            case Key.RightCtrl:
            case Key.LeftAlt:
            case Key.RightAlt:
            case Key.LeftMeta:
            case Key.RightMeta:
            case Key.ContextMenu:
            case Key.PrintScreen:
            case Key.CapsLock:
            case Key.NumLock:
            case Key.ScrollLock:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Gives an action a new key. If another action had it, the two swap keys, so nothing is
    /// ever left without one; that action is returned in <paramref name="swapped"/>.
    /// </summary>
    public static bool Rebind(GameAction action, Key key, out GameAction? swapped)
    {
        swapped = null;
        if (IsReserved(key)) return false;
        Binding b = Bindings[(int)action];
        if (b.Current == key) return true;

        int owner = FindOwner(key, action);
        if (owner >= 0)
        {
            _bindings[owner].Current = b.Current;
            swapped = (GameAction)owner;
            Store(owner);
        }
        b.Current = key;
        Store((int)action);
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    public static void ResetAll()
    {
        for (int i = 0; i < Bindings.Length; i++)
        {
            _bindings[i].Current = _bindings[i].Default;
            Store(i);
        }
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private static void Store(int action)
    {
        Binding b = _bindings[action];
        if (b.Current == b.Default) PlayerPrefs.DeleteKey(PrefKey(action));
        else PlayerPrefs.SetString(PrefKey(action), b.Current.ToString());
    }

    /// <summary>The key pressed in this frame, or Key.None.</summary>
    public static Key ReadPressedKey()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return Key.None;
        foreach (KeyControl control in kb.allKeys)
            if (control != null && control.wasPressedThisFrame) return control.keyCode;
        return Key.None;
    }

    // ─── Labels ──────────────────────────────────────

    /// <summary>Short name of the action's key, as printed on the player's keyboard.</summary>
    public static string Label(GameAction action)
    {
        string key = KeyName(GetKey(action));
        return action == GameAction.Undo ? "Ctrl+" + key : key;
    }

    /// <summary>The four camera keys together, e.g. "WASD".</summary>
    public static string PanLabel
    {
        get
        {
            string[] k = { Label(GameAction.PanUp), Label(GameAction.PanLeft), Label(GameAction.PanDown), Label(GameAction.PanRight) };
            bool single = Array.TrueForAll(k, s => s.Length == 1);
            return string.Join(single ? "" : " / ", k);
        }
    }

    public static string KeyName(Key key)
    {
        if (key >= Key.Digit1 && key <= Key.Digit9) return ((int)(key - Key.Digit1) + 1).ToString();
        if (key >= Key.Numpad0 && key <= Key.Numpad9) return "Num " + (int)(key - Key.Numpad0);
        switch (key)
        {
            case Key.None: return "–";
            case Key.Digit0: return "0";
            case Key.Space: return "Space";
            case Key.LeftShift: return "Shift";
            case Key.RightShift: return "Right Shift";
            case Key.Delete: return "Del";
            case Key.Backspace: return "Backspace";
            case Key.Tab: return "Tab";
            case Key.Equals: return "+"; // shares the key with "=" and means "faster" here
            case Key.UpArrow: return "Up";
            case Key.DownArrow: return "Down";
            case Key.LeftArrow: return "Left";
            case Key.RightArrow: return "Right";
            case Key.PageUp: return "PgUp";
            case Key.PageDown: return "PgDn";
            case Key.Insert: return "Ins";
            case Key.NumpadPlus: return "Num +";
            case Key.NumpadMinus: return "Num -";
            case Key.NumpadMultiply: return "Num *";
            case Key.NumpadDivide: return "Num /";
            case Key.NumpadPeriod: return "Num .";
        }
        // Letters and punctuation depend on the keyboard layout (QWERTY, AZERTY, ...).
        string shown = Keyboard.current != null ? Keyboard.current[key].displayName : null;
        if (string.IsNullOrWhiteSpace(shown)) shown = key.ToString();
        return shown.Length == 1 ? shown.ToUpperInvariant() : shown;
    }

    /// <summary>Replaces [[ActionName]] in a text with that action's current key.</summary>
    public static string Format(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("[[")) return text;
        return Regex.Replace(text, @"\[\[(\w+)\]\]", m =>
            Enum.TryParse(m.Groups[1].Value, out GameAction action) ? Label(action) : m.Value);
    }
}

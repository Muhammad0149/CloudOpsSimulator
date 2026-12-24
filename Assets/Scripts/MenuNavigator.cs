using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

/// <summary>Marks the button that keyboard navigation starts on when its window opens.</summary>
public class DefaultFocus : MonoBehaviour { }

/// <summary>
/// Lets every menu be used without a mouse: the arrow keys or Tab move a clearly visible frame, Enter
/// presses the framed button and Left / Right change a slider. Shows the keys in the bottom right corner.
/// Works on whatever window is in front, so new windows need no extra code.
/// </summary>
public class MenuNavigator : MonoBehaviour
{
    /// <summary>Returns the window in front (null: no menu is open) and what Escape does in it.</summary>
    public delegate Transform ScopeProvider(out string escape);

    private const float RepeatDelay = 0.4f;
    private const float RepeatInterval = 0.07f;
    private const float FrameMargin = 5f;

    /// <summary>The frame in which Enter last pressed a button; other Enter shortcuts must skip it.</summary>
    public static int LastPressFrame { get; private set; } = -1;

    private static int _suspendedFrame = -10;

    private ScopeProvider _getScope;
    private Canvas _canvas;
    private Image _frame;
    private TextMeshProUGUI _hint;
    private Transform _scope;
    private Selectable _focus;
    private bool _visible;
    private float _nextRepeat;
    private readonly Dictionary<Transform, string> _lastFocus = new Dictionary<Transform, string>();

    /// <summary>The button the keyboard would press, or null while the mouse is in use.</summary>
    public Selectable Focus => _visible ? _focus : null;

    public static MenuNavigator Create(Canvas canvas, ScopeProvider getScope)
    {
        MenuNavigator nav = canvas.gameObject.AddComponent<MenuNavigator>();
        nav._canvas = canvas;
        nav._getScope = getScope;

        nav._frame = UIFactory.CreatePanel(canvas.transform, "KeyboardFocus", Color.white, true, false);
        nav._frame.sprite = UIFactory.RoundedFrameSprite;
        nav._frame.gameObject.SetActive(false);

        nav._hint = UIFactory.CreateText(canvas.transform, "KeyboardHint", "", 15f, TextAlignmentOptions.BottomRight, UIFactory.TextMuted);
        nav._hint.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(nav._hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 6f), new Vector2(460f, 20f));
        return nav;
    }

    /// <summary>Keeps the keyboard away from the menus, e.g. while a new key is being chosen. Call every frame.</summary>
    public static void Suspend() => _suspendedFrame = Time.frameCount;

    private void Update()
    {
        string escape = null;
        Transform scope = SceneLoader.IsLoading ? null : _getScope(out escape);
        if (scope != _scope) EnterScope(scope, escape);

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.leftButton.wasPressedThisFrame)) _visible = false;

        Keyboard kb = Keyboard.current;
        if (_visible && _scope != null && !HasFocus) Appear(Options()); // a new window, or its buttons were rebuilt
        if (kb == null || _scope == null || Time.frameCount - _suspendedFrame <= 1) return;

        if (kb.tabKey.wasPressedThisFrame) Step(kb.shiftKey.isPressed ? -1 : 1);
        else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Press();
        else if (Repeats(kb.upArrowKey)) Move(Vector2.up);
        else if (Repeats(kb.downArrowKey)) Move(Vector2.down);
        else if (Repeats(kb.leftArrowKey)) Move(Vector2.left);
        else if (Repeats(kb.rightArrowKey)) Move(Vector2.right);
    }

    private bool Repeats(KeyControl key)
    {
        if (key.wasPressedThisFrame)
        {
            _nextRepeat = Time.unscaledTime + RepeatDelay;
            return true;
        }
        if (!key.isPressed || Time.unscaledTime < _nextRepeat) return false;
        _nextRepeat = Time.unscaledTime + RepeatInterval;
        return true;
    }

    // ─── Moving ──────────────────────────────────────

    private void EnterScope(Transform scope, string escape)
    {
        _scope = scope;
        _focus = null; // found again by name, or the window's default
        string Key(string key, string what) => $"<color={UIFactory.HexText}><b>{key}</b></color> {what}";
        _hint.text = scope == null ? "" : $"{Key("Arrow keys", "move")}     {Key("Enter", "select")}" + (escape != null ? $"     {Key("Esc", escape)}" : "");
        _hint.transform.SetAsLastSibling();
    }

    private List<Selectable> Options()
    {
        var list = new List<Selectable>();
        foreach (Selectable s in _scope.GetComponentsInChildren<Selectable>())
            if (s.isActiveAndEnabled && s.IsInteractable()) list.Add(s);
        return list;
    }

    private bool HasFocus => _focus != null && _focus.isActiveAndEnabled && _focus.IsInteractable() && _focus.transform.IsChildOf(_scope);

    /// <summary>Makes sure something is framed. Returns true when the frame only just appeared.</summary>
    private bool Appear(List<Selectable> options)
    {
        bool had = HasFocus;
        if (!had)
        {
            _focus = null;
            _lastFocus.TryGetValue(_scope, out string last);
            foreach (Selectable s in options)
            {
                if (s.name == last) { SetFocus(s); break; } // windows rebuild their buttons
                if (_focus == null || s.GetComponent<DefaultFocus>() != null) _focus = s;
            }
            if (_focus != null) SetFocus(_focus);
        }
        bool appeared = !_visible;
        _visible = _focus != null;
        return appeared || !had;
    }

    private void SetFocus(Selectable s)
    {
        _focus = s;
        _lastFocus[_scope] = s.name;
    }

    private void Step(int step)
    {
        List<Selectable> options = Options();
        if (options.Count == 0 || Appear(options)) return;
        SetFocus(options[(options.IndexOf(_focus) + step + options.Count) % options.Count]);
    }

    private void Move(Vector2 direction)
    {
        List<Selectable> options = Options();
        if (options.Count == 0 || Appear(options)) return;

        if (_focus is Slider slider && direction.y == 0f)
        {
            float step = slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) * 0.05f;
            slider.value += direction.x * step;
            return;
        }

        // The nearest one in that direction; being off to the side counts much more than distance.
        Rect from = ScreenRect(_focus);
        bool vertical = direction.x == 0f;
        Selectable best = null;
        float bestScore = float.MaxValue;
        foreach (Selectable s in options)
        {
            if (s == _focus) continue;
            Rect to = ScreenRect(s);
            Vector2 offset = to.center - from.center;
            if (Vector2.Dot(offset, direction) <= 1f) continue;
            float gapX = Mathf.Max(0f, to.xMin - from.xMax, from.xMin - to.xMax);
            float gapY = Mathf.Max(0f, to.yMin - from.yMax, from.yMin - to.yMax);
            if ((vertical ? gapY : gapX) <= 0f && (vertical ? gapX : gapY) > 0f) continue; // beside it, not beyond it
            float score = vertical ? gapY + 3f * gapX + 0.1f * Mathf.Abs(offset.x) : gapX + 3f * gapY + 0.1f * Mathf.Abs(offset.y);
            if (score >= bestScore) continue;
            bestScore = score;
            best = s;
        }
        if (best != null) SetFocus(best);
    }

    private void Press()
    {
        // The first key only shows where the keyboard is, so nothing is pressed by surprise.
        if (Appear(Options()) || _focus == null) return;
        LastPressFrame = Time.frameCount;
        if (_focus is Button button) ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
    }

    // ─── Drawing ─────────────────────────────────────

    private static readonly Vector3[] Corners = new Vector3[4];

    private static Rect ScreenRect(Component c)
    {
        ((RectTransform)c.transform).GetWorldCorners(Corners);
        return new Rect(Corners[0], Corners[2] - Corners[0]);
    }

    private void LateUpdate()
    {
        // A clicked button stays selected, and Space or Enter would press it a second time.
        EventSystem es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<TMP_InputField>() == null)
            es.SetSelectedGameObject(null);

        bool show = _visible && _scope != null && HasFocus;
        if (_frame.gameObject.activeSelf != show) _frame.gameObject.SetActive(show);
        if (!show) return;

        Rect r = ScreenRect(_focus);
        RectTransform rt = _frame.rectTransform;
        rt.position = r.center;
        rt.sizeDelta = r.size / _canvas.transform.lossyScale.x + Vector2.one * (2f * FrameMargin);
        rt.SetAsLastSibling();
    }
}

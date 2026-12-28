using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public enum HudStatType { Budget, RPS, Goodput, Reputation, Drops, Breaches }

public enum AlertType { Info, Success, Warning, Danger }

[System.Serializable]
public class HudStatEntry
{
    public string Label = "Stat";
    public HudStatType Type;
}

/// <summary>
/// Builds and drives the in-game HUD: top status bar, phase/wave card, campaign
/// objectives, traffic sparkline + legend, alert toasts, node inspector and the
/// build dock. Modal screens (pause, help, briefing, game over, victory) live in
/// HUDManager.Overlays.cs. Everything is created procedurally on Start.
/// </summary>
public partial class HUDManager : MonoBehaviour
{
    [Header("Setup")]
    public RectTransform HudContainer;
    public TMP_Text StatTextTemplate;

    [Header("Layout")]
    public float Spacing = 20f;

    [Header("Optional Elements")]
    public TMP_Text TitleText;
    public RectTransform QuickbarContainer;
    public TMP_Text ControlsHintText;

    [Header("Stats To Display (add/reorder freely)")]
    public List<HudStatEntry> Stats = new List<HudStatEntry>
    {
        new HudStatEntry { Label = "BUDGET", Type = HudStatType.Budget },
        new HudStatEntry { Label = "TRAFFIC", Type = HudStatType.RPS },
        new HudStatEntry { Label = "GOODPUT", Type = HudStatType.Goodput },
        new HudStatEntry { Label = "REPUTATION", Type = HudStatType.Reputation },
        new HudStatEntry { Label = "DROPS", Type = HudStatType.Drops },
        new HudStatEntry { Label = "BREACHES", Type = HudStatType.Breaches },
    };

    public static HUDManager Instance { get; private set; }

    /// <summary>The screen-space canvas the HUD is built on (for menus and popups).</summary>
    public Canvas OverlayCanvas { get; private set; }

    private const float TopBarHeight = 60f;
    private const float DockHeight = 118f;

    // ─── Top bar ─────────────────────────────────────
    private readonly List<TextMeshProUGUI> _statTexts = new List<TextMeshProUGUI>();
    private GameObject _topRightGroup;
    private TextMeshProUGUI _brandText;
    private string _brandLine;
    private const float SavedNoticeSeconds = 4f;
    private TextMeshProUGUI _speedText;
    private TextMeshProUGUI _pauseBtnText;

    // ─── Phase / Wave card ───────────────────────────
    private GameObject _phaseCard;
    private TextMeshProUGUI _phaseTitle;
    private TextMeshProUGUI _phaseSub;
    private Image _phaseBarFill;
    private Button _startNowBtn;

    // ─── Objectives ──────────────────────────────────
    private GameObject _objectiveCard;
    private TextMeshProUGUI _objectiveText;

    // ─── Traffic card ────────────────────────────────
    private GameObject _trafficCard;
    private TextMeshProUGUI _trafficHeader;
    private Image[] _sparkBars;
    private TextMeshProUGUI[] _attackCounts; // per AttackType; null in levels without attacks
    private const int SparkBarCount = 60;
    private const float SparkHeight = 44f;

    // ─── Alerts ──────────────────────────────────────
    private RectTransform _alertStack;
    private class Toast
    {
        public GameObject Obj;
        public CanvasGroup Group;
        public TextMeshProUGUI Text;
        public string Message;
        public int Count;
        public float Life;
    }
    private readonly List<Toast> _toasts = new List<Toast>();
    private const int MaxToasts = 4;
    private const float ToastLife = 3.6f;

    // ─── Inspector ───────────────────────────────────
    private GameObject _inspectorPanel;
    private TextMeshProUGUI _inspTitle;
    private TextMeshProUGUI _inspDesc;
    private Image _inspQueueFill;
    private TextMeshProUGUI _inspQueueText;
    private TextMeshProUGUI _inspStats;
    private Button _inspUpgradeBtn;
    private Button _inspDisconnectBtn;
    private Button _inspSellBtn;
    private BaseNode _inspectedNode;

    // ─── Dock ────────────────────────────────────────
    private GameObject _dockRoot;
    private ScrollRect _dockScroll;
    private class DockSlot
    {
        public int Index;
        public Image Background;
        public Button Button;
        public TextMeshProUGUI Text;
        public Image Accent;
        public bool Allowed;
        public float Cost;
        public bool LastAffordable = true;
    }
    private readonly List<DockSlot> _dockSlots = new List<DockSlot>();
    private int _activeDockIndex = -1;
    private TextMeshProUGUI _coachText;
    private float _slowTimer;
    private TextMeshProUGUI _keysText;
    private readonly List<(TextMeshProUGUI, System.Func<string>)> _menuKeyHints = new List<(TextMeshProUGUI, System.Func<string>)>();

    private static readonly Color SlotColor = new Color(0.065f, 0.095f, 0.165f, 0.95f);
    private static readonly Color SlotActiveColor = new Color(0.10f, 0.30f, 0.52f, 1f);
    private static readonly Color SlotLockedColor = new Color(0.03f, 0.04f, 0.07f, 0.75f);

    // ─────────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────────

    private void Awake()
    {
        Instance = this;
        OverlayCanvas = GetComponentInParent<Canvas>();
        if (OverlayCanvas != null) OverlayCanvas = OverlayCanvas.rootCanvas;
        if (OverlayCanvas != null) InterfaceScale.Attach(OverlayCanvas);
    }

    private void Start()
    {
        // uGUI needs an EventSystem with the Input System module to receive clicks.
        if (EventSystem.current == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            Debug.Log("[HUD] Created runtime EventSystem with InputSystemUIInputModule.");
        }

        if (OverlayCanvas == null)
        {
            Debug.LogWarning("[HUD] HUDManager must be placed on (or under) a screen-space Canvas.");
            return;
        }

        if (StatTextTemplate != null) StatTextTemplate.gameObject.SetActive(false);

        Transform root = OverlayCanvas.transform;
        CreateTopBar();
        CreatePhaseCard(root);
        CreateObjectiveCard(root);
        CreateIncidentCard(root);
        CreateSandboxCard(root);
        CreateTrafficCard(root);
        CreateWarningCard(root);
        CreateAlertStack(root);
        CreateNodeInspector(root);
        CreateBuildDock(root);
        CreateOverlays(root);
        MenuNavigator.Create(OverlayCanvas, FrontWindow);

        // Keep the tooltip above everything else.
        if (TooltipManager.Instance != null && TooltipManager.Instance.TooltipPanel != null)
            TooltipManager.Instance.TooltipPanel.transform.SetAsLastSibling();

        SetupEnvironment();
        GameKeys.Changed += RefreshKeyHints;
        ShowIntroIfNeeded();
    }

    private void OnDestroy()
    {
        GameKeys.Changed -= RefreshKeyHints;
    }

    private void Update()
    {
        UpdateToasts();
        HandleHotkeys();

        if (NetworkTelemetry.Instance == null) return;

        UpdateTopBar();
        UpdatePhaseCard();
        UpdateObjectiveCard();
        UpdateIncidentCard();
        UpdateTrafficCard();
        UpdateWarningCard();

        if (_inspectedNode != null && _inspectorPanel != null && _inspectorPanel.activeSelf)
            UpdateNodeInspector();
        else if (_inspectorPanel != null && _inspectorPanel.activeSelf && _inspectedNode == null)
            HideNodeInspector();

        _slowTimer -= Time.unscaledDeltaTime;
        if (_slowTimer <= 0f)
        {
            _slowTimer = 0.25f;
            RefreshDockAffordability();
            UpdateCoachHint();
        }
    }

    private void LateUpdate()
    {
        FitDockSlots();
    }

    // ─────────────────────────────────────────────────
    //  Top Bar
    // ─────────────────────────────────────────────────

    private void CreateTopBar()
    {
        RectTransform bar = HudContainer;
        if (bar == null)
        {
            Image barImg = UIFactory.CreatePanel(OverlayCanvas.transform, "HeaderPanel", UIFactory.Panel, false);
            bar = barImg.rectTransform;
        }

        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(0f, TopBarHeight);

        if (bar.TryGetComponent<Image>(out var bg))
        {
            bg.sprite = null;
            bg.color = new Color(0.025f, 0.038f, 0.072f, 0.94f);
        }

        // Accent hairline under the bar
        Image line = UIFactory.CreatePanel(bar, "AccentLine", new Color(0.22f, 0.74f, 0.97f, 0.35f), false, false);
        UIFactory.Place(line.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));

        // Brand + mode badge
        string mode = "SURVIVAL";
        string modeHex = UIFactory.HexAccent;
        CampaignManager cm = CampaignManager.Instance;
        if (cm != null && cm.IsCampaign) { mode = $"CAMPAIGN · LEVEL {cm.CurrentLevel.LevelNumber}"; modeHex = UIFactory.HexGood; }
        else if (cm != null && cm.CurrentMode == GameMode.Sandbox) { mode = "SANDBOX"; modeHex = "#C084FC"; }

        TextMeshProUGUI brand = UIFactory.CreateText(bar, "Brand",
            "",
            19f, TextAlignmentOptions.MidlineLeft);
        _brandText = brand;
        _brandLine = $"<color=#E2E8F0><b>CLOUD</b></color><color={UIFactory.HexAccent}><b>OPS</b></color>\n<size=11><color={modeHex}>● {mode}</color>";
        brand.lineSpacing = -8f;
        brand.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(brand.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(260f, 0f));

        // Stat chips (centered row)
        RectTransform row = UIFactory.CreateRect("StatRow", bar);
        UIFactory.Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), new Vector2(1000f, 0f));
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 34f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        _statTexts.Clear();
        foreach (var stat in Stats)
        {
            TextMeshProUGUI t = UIFactory.CreateText(row, $"Stat_{stat.Type}", "", 19f, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.lineSpacing = -6f;
            _statTexts.Add(t);
        }

        // Right group: help, menu, speed
        RectTransform right = UIFactory.CreateRect("TopRight", bar);
        _topRightGroup = right.gameObject;
        UIFactory.Place(right, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(372f, -16f));
        HorizontalLayoutGroup rh = right.gameObject.AddComponent<HorizontalLayoutGroup>();
        rh.spacing = 6f;
        rh.childAlignment = TextAnchor.MiddleRight;
        rh.childControlWidth = true;
        rh.childControlHeight = true;
        rh.childForceExpandWidth = false;
        rh.childForceExpandHeight = true;

        Color btnColor = new Color(0.08f, 0.13f, 0.23f, 1f);
        AddTooltip(AddFixedButton(right, "«", btnColor, 34f, () => NetworkTelemetry.Instance?.CycleSpeedDown(), 15f), () => KeyTip("Slower", GameAction.SpeedDown));
        Button pause = AddFixedButton(right, "||", btnColor, 40f, () => NetworkTelemetry.Instance?.TogglePause(), 15f);
        _pauseBtnText = UIFactory.GetLabel(pause);
        AddTooltip(pause, () => KeyTip("Pause or continue", GameAction.Pause));

        Image speedBg = UIFactory.CreatePanel(right, "SpeedReadout", UIFactory.PanelInset, true, false);
        speedBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 74f;
        _speedText = UIFactory.CreateText(speedBg.transform, "Speed", "1x", 15f, TextAlignmentOptions.Center);
        UIFactory.Fill(_speedText.rectTransform);

        AddTooltip(AddFixedButton(right, "»", btnColor, 34f, () => NetworkTelemetry.Instance?.CycleSpeedUp(), 15f), () => KeyTip("Faster", GameAction.SpeedUp));

        RectTransform spacer = UIFactory.CreateRect("Spacer", right);
        spacer.gameObject.AddComponent<LayoutElement>().preferredWidth = 8f;

        AddTooltip(AddFixedButton(right, "$", new Color(0.10f, 0.20f, 0.32f, 1f), 36f, ToggleMetrics, 15f), () => KeyTip("Finances & metrics", GameAction.Metrics));
        AddTooltip(AddFixedButton(right, "?", new Color(0.10f, 0.20f, 0.32f, 1f), 36f, () => ToggleHelp(), 15f), () => KeyTip("Guide", GameAction.Help));
        AddTooltip(AddFixedButton(right, "MENU", new Color(0.13f, 0.16f, 0.26f, 1f), 74f, () => TogglePauseMenu(), 13f), () => KeyTip("Pause menu", "Esc"));
    }

    private static string KeyTip(string what, GameAction action) => KeyTip(what, GameKeys.Label(action));
    private static string KeyTip(string what, string key) => $"<b>{what}</b>  <color={UIFactory.HexDim}>[{key}]</color>";

    /// <summary>Shows a text next to the mouse while it is over the element.</summary>
    private static EventTrigger AddTooltip(Component target, System.Func<string> text)
    {
        EventTrigger trigger = target.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => TooltipManager.Instance?.SetExternalTooltip(text()));
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => TooltipManager.Instance?.SetExternalTooltip(null));
        trigger.triggers.Add(enter);
        trigger.triggers.Add(exit);
        return trigger;
    }

    private Button AddFixedButton(Transform parent, string label, Color color, float width, UnityEngine.Events.UnityAction onClick, float fontSize)
    {
        Button b = UIFactory.CreateButton(parent, $"Btn_{label}", label, color, onClick, fontSize);
        b.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
        return b;
    }

    private void UpdateTopBar()
    {
        // The mode under the name; right after an autosave also that the game is saved.
        bool saved = SaveManager.Instance != null && Time.unscaledTime - SaveManager.Instance.LastAutosaveAt < SavedNoticeSeconds;
        string brand = saved ? $"{_brandLine}   <color={UIFactory.HexText}>Autosaved</color></size>" : _brandLine + "</size>";
        if (_brandText != null && _brandText.text != brand) _brandText.text = brand;

        NetworkTelemetry t = NetworkTelemetry.Instance;
        for (int i = 0; i < Stats.Count && i < _statTexts.Count; i++)
        {
            _statTexts[i].text = FormatStat(Stats[i], t);
        }

        if (_speedText != null)
        {
            if (t.IsPaused)
            {
                _speedText.text = $"<color={UIFactory.HexWarn}><b>PAUSED</b></color>";
                if (_pauseBtnText != null) _pauseBtnText.text = "<b>►</b>";
            }
            else
            {
                float speed = t.CurrentSpeedMultiplier;
                string hex = speed > 1f ? UIFactory.HexAccent : speed < 1f ? UIFactory.HexMuted : UIFactory.HexGood;
                _speedText.text = $"<color={hex}><b>{speed:0.#}x</b></color>";
                if (_pauseBtnText != null) _pauseBtnText.text = "<b>||</b>";
            }
        }
    }

    private static string Chip(string label, string value, string hex, string sub = null)
    {
        string subStr = string.IsNullOrEmpty(sub) ? "" : $" {sub}";
        return $"<size=11><color={UIFactory.HexDim}>{label.ToUpper()}</color></size>\n<color={hex}><b>{value}</b></color>{subStr}";
    }

    private string FormatStat(HudStatEntry stat, NetworkTelemetry t)
    {
        switch (stat.Type)
        {
            case HudStatType.Budget:
                {
                    if (t.HasUnlimitedMoney) return Chip(stat.Label, "∞", UIFactory.HexGood);
                    string hex = t.Budget >= 200f ? UIFactory.HexGood : t.Budget >= 0f ? UIFactory.HexWarn : UIFactory.HexBad;
                    float net = t.NetIncomePerMinute;
                    string netHex = net >= 0f ? UIFactory.HexGood : UIFactory.HexBad;
                    string sign = net >= 0f ? "+" : "-";
                    return Chip(stat.Label, $"${t.Budget:N0}", hex, $"<size=12><color={netHex}>{sign}${Mathf.Abs(net):N0}/m</color></size>");
                }
            case HudStatType.RPS:
                return Chip(stat.Label, $"{t.CurrentRPS:F0}", UIFactory.HexAccent, $"<size=12><color={UIFactory.HexDim}>req/s</color></size>");
            case HudStatType.Goodput:
                {
                    float target = CampaignManager.Instance != null && CampaignManager.Instance.IsCampaign
                        ? CampaignManager.Instance.CurrentLevel.TargetGoodputPercentage : 80f;
                    string hex = t.GoodputPercentage >= target ? UIFactory.HexGood
                               : t.GoodputPercentage >= target - 20f ? UIFactory.HexWarn : UIFactory.HexBad;
                    return Chip(stat.Label, $"{t.GoodputPercentage:F1}%", hex);
                }
            case HudStatType.Reputation:
                {
                    string hex = t.Reputation >= 70f ? "#22D3EE" : t.Reputation >= 35f ? UIFactory.HexWarn : UIFactory.HexBad;
                    return Chip(stat.Label, $"{t.Reputation:F0}%", hex);
                }
            case HudStatType.Drops:
                {
                    string hex = t.TotalRequestsDropped > 0 ? "#FB923C" : UIFactory.HexDim;
                    string sub = t.TotalRequestsThrottled > 0 ? $"<size=12><color={UIFactory.HexDim}>+{t.TotalRequestsThrottled} 429</color></size>" : null;
                    return Chip(stat.Label, $"{t.TotalRequestsDropped:N0}", hex, sub);
                }
            case HudStatType.Breaches:
                {
                    string hex = t.TotalBreaches > 0 ? UIFactory.HexBad : UIFactory.HexDim;
                    string sub = t.TotalBlocked > 0 ? $"<size=12><color={UIFactory.HexGood}>{t.TotalBlocked} blocked</color></size>" : null;
                    return Chip(stat.Label, $"{t.TotalBreaches}", hex, sub);
                }
            default:
                return Chip(stat.Label, "?", UIFactory.HexMuted);
        }
    }

    // ─────────────────────────────────────────────────
    //  Phase / Wave Card
    // ─────────────────────────────────────────────────

    private void CreatePhaseCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "PhaseCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        _phaseCard = card.gameObject;
        UIFactory.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -TopBarHeight - 12f), new Vector2(380f, 76f));

        _phaseTitle = UIFactory.CreateText(card.transform, "Title", "", 17f, TextAlignmentOptions.TopLeft);
        UIFactory.Place(_phaseTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -9f), new Vector2(-28f, 24f));

        _phaseSub = UIFactory.CreateText(card.transform, "Sub", "", 13f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        UIFactory.Place(_phaseSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -33f), new Vector2(-28f, 20f));

        Image barBg = UIFactory.CreatePanel(card.transform, "BarBg", UIFactory.PanelInset, true, false);
        UIFactory.Place(barBg.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(-28f, 7f));
        barBg.sprite = UIFactory.RoundedSmallSprite;

        _phaseBarFill = UIFactory.CreatePanel(barBg.transform, "Fill", UIFactory.Accent, true, false);
        _phaseBarFill.sprite = UIFactory.RoundedSmallSprite;
        RectTransform frt = _phaseBarFill.rectTransform;
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = new Vector2(0f, 1f);
        frt.pivot = new Vector2(0f, 0.5f);
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;

        _startNowBtn = UIFactory.CreateButton(card.transform, "StartNow", "START ►", UIFactory.ButtonPrimary,
            () => WaveManager.Instance?.StartTrafficNow(), 13f);
        UIFactory.Place((RectTransform)_startNowBtn.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(96f, 30f));
    }

    private void SetPhaseBar(float fill, Color color)
    {
        if (_phaseBarFill == null) return;
        RectTransform rt = _phaseBarFill.rectTransform;
        rt.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
        _phaseBarFill.color = color;
        _phaseBarFill.enabled = fill > 0.001f;
    }

    private void UpdatePhaseCard()
    {
        if (_phaseCard == null) return;
        WaveManager wm = WaveManager.Instance;
        CampaignManager cm = CampaignManager.Instance;

        if (wm == null)
        {
            _phaseCard.SetActive(false);
            return;
        }

        bool prep = wm.IsGracePeriod;
        _startNowBtn.gameObject.SetActive(prep);

        if (prep && wm.HoldPreparation)
        {
            _phaseTitle.text = $"<color={UIFactory.HexGold}><b>GUIDED SETUP</b></color>";
            _phaseSub.text = "Timer paused during the tutorial";
            SetPhaseBar(1f - wm.GraceTimeRemaining / Mathf.Max(0.01f, wm.GracePeriodSeconds), UIFactory.Gold);
            return;
        }

        if (prep)
        {
            float remaining = wm.GraceTimeRemaining;
            _phaseTitle.text = $"<color={UIFactory.HexWarn}><b>PREPARATION</b></color>";
            _phaseSub.text = $"Build your network — traffic in <color={UIFactory.HexText}><b>{remaining:F0}s</b></color>";
            SetPhaseBar(1f - remaining / Mathf.Max(0.01f, wm.GracePeriodSeconds), UIFactory.Amber);
            return;
        }

        if (cm != null && cm.CurrentMode == GameMode.Sandbox)
        {
            _phaseTitle.text = "<color=#C084FC><b>SANDBOX</b></color>";
            SandboxRules rules = SandboxRules.Current;
            string rate = $"<color={UIFactory.HexText}>{rules.GetRate(wm.DifficultyMultiplier):0.#} req/s</color> per generator";
            _phaseSub.text = rules.GrowthPerWave > 0f
                ? $"{rate} · grows in <color={UIFactory.HexText}>{Mathf.Max(0f, wm.WaveDurationSeconds - wm.WaveTimer):F0}s</color>"
                : $"{rate} · steady";
            SetPhaseBar(rules.GrowthPerWave > 0f ? wm.WaveProgress : 0f, UIFactory.Violet);
            return;
        }

        if (cm != null && cm.IsCampaign)
        {
            CampaignLevel lvl = cm.CurrentLevel;
            int min = Mathf.FloorToInt(cm.LevelElapsedTime / 60f), sec = Mathf.FloorToInt(cm.LevelElapsedTime % 60f);
            _phaseTitle.text = $"<color={UIFactory.HexGood}><b>LIVE TRAFFIC</b></color>  <color={UIFactory.HexDim}><size=80%>{min:00}:{sec:00}</size></color>";
            _phaseSub.text = $"{lvl.RequestsPerSecond:0.#} req/s per generator · {(lvl.RequiredIncidents > 0 ? "expect incidents" : "fixed profile")}";
            float progress = lvl.TargetSuccessfulRequests > 0 ? (float)cm.SuccessfulRequests / lvl.TargetSuccessfulRequests : 0f;
            SetPhaseBar(progress, UIFactory.Emerald);
            return;
        }

        // Survival waves
        string diffHex = wm.DifficultyMultiplier < 1.75f ? UIFactory.HexGood : wm.DifficultyMultiplier < 2.5f ? UIFactory.HexWarn : UIFactory.HexBad;
        float toNext = Mathf.Max(0f, wm.WaveDurationSeconds - wm.WaveTimer);
        _phaseTitle.text = $"<color={UIFactory.HexText}><b>WAVE {wm.CurrentWave}</b></color>  <color={diffHex}><size=80%>x{wm.DifficultyMultiplier:F2} traffic</size></color>";
        _phaseSub.text = $"Attacks {wm.CurrentMaliciousWeight * 100f:F0}% · next wave in <color={UIFactory.HexText}>{toNext:F0}s</color>";
        SetPhaseBar(wm.WaveProgress, UIFactory.Accent);
    }

    // ─────────────────────────────────────────────────
    //  Campaign Objectives
    // ─────────────────────────────────────────────────

    private void CreateObjectiveCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "ObjectiveCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        _objectiveCard = card.gameObject;
        UIFactory.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -TopBarHeight - 98f), new Vector2(380f, 10f));

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 10, 12);
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        ContentSizeFitter fit = card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _objectiveText = UIFactory.CreateText(card.transform, "Text", "", 14f, TextAlignmentOptions.TopLeft);
        _objectiveText.lineSpacing = 8f;

        _objectiveCard.SetActive(CampaignManager.Instance != null && CampaignManager.Instance.IsCampaign);
    }

    private static string ObjectiveLine(bool met, string label, string value, bool failed = false)
    {
        string icon = failed ? $"<color={UIFactory.HexBad}>×</color>" : met ? $"<color={UIFactory.HexGood}>√</color>" : $"<color={UIFactory.HexDim}>○</color>";
        string hex = failed ? UIFactory.HexBad : met ? UIFactory.HexGood : UIFactory.HexText;
        return $"\n{icon}  <color={UIFactory.HexMuted}>{label}</color>  <color={hex}><b>{value}</b></color>";
    }

    private void UpdateObjectiveCard()
    {
        if (_objectiveCard == null) return;
        CampaignManager cm = CampaignManager.Instance;
        if (cm == null || !cm.IsCampaign || IsEndScreenShown)
        {
            if (_objectiveCard.activeSelf) _objectiveCard.SetActive(false);
            return;
        }
        if (!_objectiveCard.activeSelf) _objectiveCard.SetActive(true);

        CampaignLevel lvl = cm.CurrentLevel;
        NetworkTelemetry t = NetworkTelemetry.Instance;
        float goodput = t != null ? t.GoodputPercentage : 100f;

        var sb = new System.Text.StringBuilder(512);
        sb.Append($"<color={UIFactory.HexAccent}><b>MISSION</b></color>  <color={UIFactory.HexText}>{lvl.LevelTitle}</color>");
        sb.Append(ObjectiveLine(cm.SuccessfulRequests >= lvl.TargetSuccessfulRequests, "Serve requests", $"{cm.SuccessfulRequests} / {lvl.TargetSuccessfulRequests}"));
        if (lvl.TargetBlockedAttacks > 0)
            sb.Append(ObjectiveLine(cm.BlockedAttacks >= lvl.TargetBlockedAttacks, "Block attacks", $"{cm.BlockedAttacks} / {lvl.TargetBlockedAttacks}"));
        sb.Append(ObjectiveLine(goodput >= lvl.TargetGoodputPercentage, "Goodput", $"{goodput:F1}% ≥ {lvl.TargetGoodputPercentage:F0}%"));
        if (lvl.RequiredIncidents > 0)
            sb.Append(ObjectiveLine(cm.IncidentsHandled >= lvl.RequiredIncidents, "Incidents survived", $"{cm.IncidentsHandled} / {lvl.RequiredIncidents}"));
        if (lvl.TargetBudget > 0f && t != null)
            sb.Append(ObjectiveLine(t.Budget >= lvl.TargetBudget, "Budget", $"${t.Budget:N0} / ${lvl.TargetBudget:N0}"));
        bool breachOk = cm.Breaches <= lvl.MaxAllowedBreaches;
        if (lvl.HasAttacks) sb.Append(ObjectiveLine(breachOk, "Breaches", $"{cm.Breaches} / {lvl.MaxAllowedBreaches} max", !breachOk));
        if (lvl.TimeLimitSeconds > 0f)
        {
            float remaining = Mathf.Max(0f, lvl.TimeLimitSeconds - cm.LevelElapsedTime);
            sb.Append(ObjectiveLine(true, "Time left", $"{remaining:F0}s", remaining < 15f));
        }
        _objectiveText.text = sb.ToString();
    }

    // ─────────────────────────────────────────────────
    //  Traffic Sparkline + Legend
    // ─────────────────────────────────────────────────

    private void CreateTrafficCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "TrafficCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        _trafficCard = card.gameObject;
        const float width = 300f;
        UIFactory.Place(card.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -TopBarHeight - 12f), new Vector2(width, 176f));

        _trafficHeader = UIFactory.CreateText(card.transform, "Header", "", 12.5f, TextAlignmentOptions.MidlineLeft, UIFactory.TextMuted);
        UIFactory.Place(_trafficHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(-24f, 20f));

        RectTransform spark = UIFactory.CreateRect("Spark", card.transform);
        UIFactory.Place(spark, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -28f), new Vector2(-24f, SparkHeight));
        Image sparkBg = spark.gameObject.AddComponent<Image>();
        sparkBg.color = UIFactory.PanelInset;
        sparkBg.raycastTarget = false;

        _sparkBars = new Image[SparkBarCount];
        float barW = (width - 24f) / SparkBarCount;
        for (int i = 0; i < SparkBarCount; i++)
        {
            Image bar = UIFactory.CreatePanel(spark, $"Bar_{i}", UIFactory.Accent, false, false);
            RectTransform brt = bar.rectTransform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.zero;
            brt.pivot = Vector2.zero;
            brt.anchoredPosition = new Vector2(i * barW, 0f);
            brt.sizeDelta = new Vector2(Mathf.Max(1f, barW - 1f), 1f);
            _sparkBars[i] = bar;
        }

        // Legend: request type colors (packets on the cables use these)
        RectTransform legend = UIFactory.CreateRect("Legend", card.transform);
        UIFactory.Place(legend, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -80f), new Vector2(-24f, 90f));
        GridLayoutGroup grid = legend.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2((width - 24f) / 2f, 20f);
        grid.spacing = Vector2.zero;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;

        // Same shapes + colours as the packets on the cables. Attacks have a list of their own.
        int entries = 0;
        foreach (RequestType type in RequestTypeInfo.All)
        {
            if (type == RequestType.Malicious) continue;
            entries++;
            AddLegendItem(legend, type.ToString(), UIFactory.GetPacketSprite(type), RequestTypeInfo.GetColor(type)).text =
                $"{type}  <color={UIFactory.HexDim}><size=85%>${RequestTypeInfo.GetReward(type):0.00}</size></color>";
        }

        float bottom = 80f + Mathf.CeilToInt(entries / 2f) * 20f;
        CampaignManager cm = CampaignManager.Instance;
        if (cm == null || !cm.IsCampaign || cm.CurrentLevel.HasAttacks) bottom = CreateAttackList(card.transform, bottom, grid.cellSize);
        card.rectTransform.sizeDelta = new Vector2(width, bottom + 10f);
    }

    private static TextMeshProUGUI AddLegendItem(Transform legend, string name, Sprite shape, Color color)
    {
        RectTransform item = UIFactory.CreateRect($"Legend_{name}", legend);
        Image icon = UIFactory.CreatePanel(item, "Icon", color, false, false);
        icon.sprite = shape;
        icon.preserveAspect = true;
        RectTransform irt = icon.rectTransform;
        irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
        irt.pivot = new Vector2(0f, 0.5f);
        irt.sizeDelta = new Vector2(12f, 12f);
        irt.anchoredPosition = new Vector2(1f, 0f);
        TextMeshProUGUI txt = UIFactory.CreateText(item, "Label", "", 12.5f, TextAlignmentOptions.MidlineLeft, UIFactory.TextMuted);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(txt.rectTransform, 18f, 0f, 0f, 0f);
        return txt;
    }

    /// <summary>Every attack type with how many were blocked and how many got in. Returns its lower edge.</summary>
    private float CreateAttackList(Transform card, float top, Vector2 cellSize)
    {
        TextMeshProUGUI title = UIFactory.CreateText(card, "AttackHeader",
            $"<b>ATTACKS</b> · <color={UIFactory.HexGood}>blocked</color> / <color={UIFactory.HexBad}>got in</color>", 12.5f, TextAlignmentOptions.MidlineLeft, UIFactory.TextMuted);
        UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -top - 4f), new Vector2(-24f, 20f));

        RectTransform list = UIFactory.CreateRect("Attacks", card);
        float height = Mathf.CeilToInt(AttackTypeInfo.Count / 2f) * cellSize.y;
        UIFactory.Place(list, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -top - 24f), new Vector2(-24f, height));
        GridLayoutGroup grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = cellSize;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;

        _attackCounts = new TextMeshProUGUI[AttackTypeInfo.Count];
        foreach (AttackType type in AttackTypeInfo.All)
            _attackCounts[(int)type] = AddLegendItem(list, "Attack_" + type, UIFactory.GetAttackSprite(type), RequestTypeInfo.GetColor(RequestType.Malicious));
        return top + 24f + height;
    }

    private void UpdateTrafficCard()
    {
        NetworkTelemetry t = NetworkTelemetry.Instance;
        if (_sparkBars == null || t == null) return;

        if (_attackCounts != null)
        {
            foreach (AttackType type in AttackTypeInfo.All)
            {
                int blocked = t.AttacksBlocked[(int)type], gotIn = t.AttacksBreached[(int)type];
                _attackCounts[(int)type].text = $"{type}  <size=90%><color={(blocked > 0 ? UIFactory.HexGood : UIFactory.HexDim)}>{blocked}</color> / <color={(gotIn > 0 ? UIFactory.HexBad : UIFactory.HexDim)}>{gotIn}</color></size>";
            }
        }

        float[] history = t.RpsHistory;
        int latest = t.RpsHistoryIndex;
        float max = 1f;
        for (int i = 0; i < history.Length; i++) max = Mathf.Max(max, history[i]);

        for (int i = 0; i < SparkBarCount && i < history.Length; i++)
        {
            int idx = (latest + 1 + i) % history.Length;
            float h = Mathf.Max(1f, history[idx] / max * (SparkHeight - 2f));
            RectTransform brt = _sparkBars[i].rectTransform;
            brt.sizeDelta = new Vector2(brt.sizeDelta.x, h);
            float recency = (float)i / SparkBarCount;
            _sparkBars[i].color = Color.Lerp(new Color(0.15f, 0.40f, 0.60f, 0.35f), new Color(0.22f, 0.82f, 1f, 0.95f), recency);
        }

        _trafficHeader.text = $"<b>INGRESS</b> · last 60s   <color={UIFactory.HexText}>{t.CurrentRPS:F0}</color> now   <color={UIFactory.HexDim}>peak {t.PeakRPS:F0}</color>";
    }

    // ─────────────────────────────────────────────────
    //  Alerts (stacked toasts)
    // ─────────────────────────────────────────────────

    private void CreateAlertStack(Transform root)
    {
        _alertStack = UIFactory.CreateRect("AlertStack", root);
        UIFactory.Place(_alertStack, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TopBarHeight - 12f), new Vector2(620f, 200f));
        VerticalLayoutGroup vlg = _alertStack.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
    }

    /// <summary>Shows a toast notification. Repeated messages are merged (×N).</summary>
    public void ShowAlert(string message, AlertType type = AlertType.Warning)
    {
        SoundManager.PlayAlert(type);
        ShowToast(message, type);
    }

    /// <summary>Says why something the player just tried doesn't work.</summary>
    public void ShowError(string message, AlertType type = AlertType.Warning)
    {
        SoundManager.Play(Sound.UiError);
        ShowToast(message, type);
    }

    private void ShowToast(string message, AlertType type)
    {
        if (_alertStack == null || string.IsNullOrEmpty(message)) return;

        foreach (var existing in _toasts)
        {
            if (existing.Message == message && existing.Obj != null)
            {
                existing.Count++;
                existing.Life = ToastLife;
                existing.Text.text = FormatToast(message, type, existing.Count);
                return;
            }
        }

        if (_toasts.Count >= MaxToasts)
        {
            Destroy(_toasts[0].Obj);
            _toasts.RemoveAt(0);
        }

        Color bg = type switch
        {
            AlertType.Danger => new Color(0.22f, 0.05f, 0.07f, 0.96f),
            AlertType.Warning => new Color(0.20f, 0.13f, 0.03f, 0.96f),
            AlertType.Success => new Color(0.03f, 0.17f, 0.11f, 0.96f),
            _ => new Color(0.04f, 0.10f, 0.19f, 0.96f)
        };
        Color stripe = type switch
        {
            AlertType.Danger => UIFactory.Rose,
            AlertType.Warning => UIFactory.Amber,
            AlertType.Success => UIFactory.Emerald,
            _ => UIFactory.Accent
        };

        Image panel = UIFactory.CreatePanel(_alertStack, "Toast", bg, true, false);
        panel.rectTransform.sizeDelta = new Vector2(600f, 38f);
        // Fixed to its content height: without this the stack stretches toasts to fill 200px.
        LayoutElement tle = panel.gameObject.AddComponent<LayoutElement>();
        tle.flexibleHeight = 0f;
        tle.minHeight = 38f;
        UIFactory.AddOutline(panel, new Color(stripe.r, stripe.g, stripe.b, 0.5f));
        HorizontalLayoutGroup h = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 16, 9, 9);
        h.childControlHeight = true;
        h.childControlWidth = true;
        h.childForceExpandWidth = true;
        CanvasGroup cg = panel.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;

        TextMeshProUGUI txt = UIFactory.CreateText(panel.transform, "Text", FormatToast(message, type, 1), 15f, TextAlignmentOptions.Center);

        _toasts.Add(new Toast { Obj = panel.gameObject, Group = cg, Text = txt, Message = message, Count = 1, Life = ToastLife });
    }

    private static string FormatToast(string message, AlertType type, int count)
    {
        string hex = type switch
        {
            AlertType.Danger => "#FCA5A5",
            AlertType.Warning => "#FCD34D",
            AlertType.Success => "#6EE7B7",
            _ => "#BAE6FD"
        };
        string countStr = count > 1 ? $"  <color={UIFactory.HexMuted}>×{count}</color>" : "";
        return $"<color={hex}><b>{message}</b></color>{countStr}";
    }

    private void UpdateToasts()
    {
        for (int i = _toasts.Count - 1; i >= 0; i--)
        {
            Toast t = _toasts[i];
            if (t.Obj == null) { _toasts.RemoveAt(i); continue; }
            t.Life -= Time.unscaledDeltaTime;
            t.Group.alpha = Mathf.Clamp01(t.Life / 0.4f);
            if (t.Life <= 0f)
            {
                Destroy(t.Obj);
                _toasts.RemoveAt(i);
            }
        }
    }

    // ─────────────────────────────────────────────────
    //  Node Inspector
    // ─────────────────────────────────────────────────

    private void CreateNodeInspector(Transform root)
    {
        Image panel = UIFactory.CreatePanel(root, "NodeInspector", UIFactory.Panel);
        UIFactory.AddOutline(panel, new Color(0.22f, 0.74f, 0.97f, 0.45f));
        _inspectorPanel = panel.gameObject;
        UIFactory.Place(panel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, DockHeight + 56f), new Vector2(360f, 10f));

        VerticalLayoutGroup vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 12, 14);
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header with close button
        RectTransform header = UIFactory.CreateRect("Header", panel.transform);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
        _inspTitle = UIFactory.CreateText(header, "Title", "", 18f, TextAlignmentOptions.MidlineLeft);
        _inspTitle.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(_inspTitle.rectTransform, 0f, 0f, 34f, 0f);
        Button close = UIFactory.CreateButton(header, "Close", "×", new Color(0.12f, 0.16f, 0.26f, 1f),
            () => NodePlacementManager.Instance?.ClearSelection(), 18f);
        UIFactory.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(28f, 28f));

        _inspDesc = UIFactory.CreateText(panel.transform, "Desc", "", 13f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);

        // Queue bar
        RectTransform queueRow = UIFactory.CreateRect("QueueRow", panel.transform);
        queueRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;
        _inspQueueText = UIFactory.CreateText(queueRow, "QueueLabel", "", 13f, TextAlignmentOptions.MidlineLeft);
        UIFactory.Place(_inspQueueText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(118f, 0f));
        Image qBg = UIFactory.CreatePanel(queueRow, "QueueBg", UIFactory.PanelInset, true, false);
        qBg.sprite = UIFactory.RoundedSmallSprite;
        UIFactory.Fill(qBg.rectTransform, 122f, 6f, 0f, 6f);
        _inspQueueFill = UIFactory.CreatePanel(qBg.transform, "Fill", UIFactory.Emerald, true, false);
        _inspQueueFill.sprite = UIFactory.RoundedSmallSprite;
        RectTransform qf = _inspQueueFill.rectTransform;
        qf.anchorMin = Vector2.zero;
        qf.anchorMax = new Vector2(0f, 1f);
        qf.offsetMin = Vector2.zero;
        qf.offsetMax = Vector2.zero;

        _inspStats = UIFactory.CreateText(panel.transform, "Stats", "", 13.5f, TextAlignmentOptions.TopLeft);
        _inspStats.lineSpacing = 6f;

        CreateInspectorRepairButton(panel.transform);

        // Buttons
        RectTransform btnRow = UIFactory.CreateRect("Buttons", panel.transform);
        btnRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        HorizontalLayoutGroup bh = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        bh.spacing = 6f;
        bh.childControlWidth = true;
        bh.childControlHeight = true;
        bh.childForceExpandWidth = true;
        bh.childForceExpandHeight = true;

        _inspUpgradeBtn = UIFactory.CreateButton(btnRow, "Upgrade", "UPGRADE", UIFactory.ButtonSelected,
            () => NodePlacementManager.Instance?.UpgradeSelectedNode(), 12f);
        _inspDisconnectBtn = UIFactory.CreateButton(btnRow, "Disconnect", "UNWIRE", new Color(0.16f, 0.20f, 0.30f, 1f),
            () => NodePlacementManager.Instance?.DisconnectSelectedNode(), 12f);
        _inspSellBtn = UIFactory.CreateButton(btnRow, "Sell", "SELL", new Color(0.42f, 0.10f, 0.14f, 1f),
            () => NodePlacementManager.Instance?.SellSelectedNode(), 12f);

        _inspectorPanel.SetActive(false);
    }

    public void ShowNodeInspector(BaseNode node)
    {
        if (node != null && IsEndScreenShown) return;
        _inspectedNode = node;
        if (_inspectorPanel == null) return;
        _inspectorPanel.SetActive(node != null);
        UpdateNodeInspector();
    }

    public void UpdateNodeInspector()
    {
        if (_inspectorPanel == null || !_inspectorPanel.activeSelf) return;
        BaseNode n = _inspectedNode;
        if (n == null)
        {
            HideNodeInspector();
            return;
        }

        string tier = n.PurchaseCost > 0 ? $"  <color={UIFactory.HexGold}><size=75%>TIER {n.Tier}</size></color>" : "";
        _inspTitle.text = $"<color={UIFactory.Hex(n.NodeColor)}><b>{n.NodeName}</b></color>{tier}";
        _inspDesc.text = $"<color={UIFactory.HexDim}><size=85%>{n.Category.ToString().ToUpper()}</size></color>  {n.Description}";

        bool isGen = n is TrafficGeneratorNode;
        _inspQueueText.transform.parent.gameObject.SetActive(!isGen);
        if (!isGen)
        {
            Color load = UIFactory.LoadColor(n.QueueFill);
            _inspQueueText.text = $"<color={UIFactory.HexMuted}>Queue</color> <b>{n.CurrentQueueCount}/{n.MaxQueueCapacity}</b>";
            _inspQueueFill.rectTransform.anchorMax = new Vector2(n.QueueFill, 1f);
            _inspQueueFill.color = load;
            _inspQueueFill.enabled = n.QueueFill > 0.001f;
        }

        var sb = new System.Text.StringBuilder(512);
        string m = UIFactory.HexMuted;
        if (isGen)
        {
            var gen = (TrafficGeneratorNode)n;
            sb.Append($"<color={m}>Emitting</color> <b>{gen.RequestsPerSecond:F1} req/s</b>");
            sb.Append($"   <color={m}>Attacks</color> <b>{gen.MaliciousChance * 100f:F0}%</b>");
        }
        else
        {
            sb.Append($"<color={m}>Throughput</color> <b>{n.EffectiveProcessingRate:F1}/s</b>");
            if (n.PurchaseCost > 0) sb.Append($"   <color={m}>Upkeep</color> <b>${n.GetCurrentUpkeepPerMinute():F0}/min</b>");
            sb.Append($"\n<color={m}>Served</color> <color={UIFactory.HexGood}><b>{n.TotalCompleted:N0}</b></color>");
            sb.Append($"   <color={m}>Routed</color> <b>{n.TotalForwarded:N0}</b>");
            sb.Append($"   <color={m}>Dropped</color> <color={(n.TotalDropped > 0 ? "#FB923C" : UIFactory.HexDim)}><b>{n.TotalDropped:N0}</b></color>");
            if (n.TotalBlocked > 0 || n.Category == NodeCategory.Security)
                sb.Append($"\n<color={m}>Blocked</color> <color={UIFactory.HexGood}><b>{n.TotalBlocked:N0}</b></color>");
            if (n.TotalBreaches > 0)
                sb.Append($"   <color={m}>Breaches</color> <color={UIFactory.HexBad}><b>{n.TotalBreaches}</b></color>");
        }

        EarlyWarning warning = EarlyWarnings.Instance != null ? EarlyWarnings.Instance.Find(n) : null;
        if (warning != null)
            sb.Append($"\n<color={(warning.IsHappening ? UIFactory.HexBad : UIFactory.HexWarn)}><b>{char.ToUpper(warning.Message[0])}{warning.Message.Substring(1)}.</b></color> {warning.Advice}.");

        string health = n.GetHealthText();
        if (!string.IsNullOrEmpty(health)) sb.Append($"\n{health}");

        // What is flowing through it right now
        string mix = n.GetTrafficMixText(false);
        sb.Append(string.IsNullOrEmpty(mix)
            ? $"\n<color={m}>Traffic</color> <color={UIFactory.HexDim}>none in the last few seconds</color>"
            : $"\n<color={m}>Traffic</color> {mix}");

        // Outputs
        if (n.IsTerminal)
        {
            sb.Append($"\n<color={m}>Outputs</color> <color={UIFactory.HexDim}>terminal — completes requests</color>");
        }
        else if (n.ValidOutputCount == 0)
        {
            sb.Append($"\n<color={UIFactory.HexWarn}>No outputs. Click another node (or drag) to wire it.</color>");
        }
        else
        {
            sb.Append($"\n<color={m}>Outputs</color> ");
            int shown = 0;
            foreach (var o in n.OutputNodes)
            {
                if (o == null) continue;
                if (shown > 0) sb.Append(", ");
                if (shown >= 4) { sb.Append($"+{n.ValidOutputCount - shown} more"); break; }
                sb.Append($"<color={UIFactory.Hex(o.NodeColor)}>{o.NodeName}</color>");
                if (CableLink.IsLinkDown(n, o)) sb.Append($" <color={UIFactory.HexBad}>(cut)</color>");
                else if (o.IsFailed) sb.Append($" <color={UIFactory.HexBad}>(offline)</color>");
                else if (o.IsIsolated) sb.Append($" <color={UIFactory.HexAccent}>(isolated)</color>");
                shown++;
            }
        }

        if (n.TryGetComponent<CircuitBreaker>(out var cb))
        {
            string hex = cb.State == BreakerState.Closed ? UIFactory.HexGood : cb.State == BreakerState.HalfOpen ? UIFactory.HexWarn : UIFactory.HexBad;
            sb.Append($"\n<color={m}>Circuit breaker</color> <color={hex}><b>{cb.State.ToString().ToUpper()}</b></color> <color={UIFactory.HexDim}>(trips {cb.TripCount})</color>");
        }
        if (n.TryGetComponent<AutoScaler>(out var scaler) && !scaler.IsReplica)
        {
            string status = scaler.AutoScalingEnabled
                ? $"<color={UIFactory.HexAccent}><b>ON</b></color> <color={UIFactory.HexDim}>{scaler.ActiveReplicaCount}/{scaler.MaxReplicas} instances</color>"
                : $"<color={UIFactory.HexDim}>OFF</color>";
            sb.Append($"\n<color={m}>Auto-scaling</color> {status}");
        }
        _inspStats.text = sb.ToString();

        UpdateInspectorRepairButton(n);

        // Buttons
        bool owned = n.PurchaseCost > 0;
        _inspUpgradeBtn.gameObject.SetActive(owned);
        if (owned)
        {
            TextMeshProUGUI ul = UIFactory.GetLabel(_inspUpgradeBtn);
            if (n.CanUpgrade)
            {
                bool afford = !n.IsFailed && (NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget >= n.UpgradeCost);
                _inspUpgradeBtn.interactable = afford;
                ul.text = $"<b>UPGRADE</b> <size=85%>${n.UpgradeCost:N0}</size>";
            }
            else
            {
                _inspUpgradeBtn.interactable = false;
                ul.text = "<b>MAX TIER</b>";
            }
        }

        _inspDisconnectBtn.gameObject.SetActive(n.ValidOutputCount > 0);
        UIFactory.GetLabel(_inspSellBtn).text = n.SellRefund > 0f ? $"<b>SELL</b> <size=85%>+${n.SellRefund:N0}</size>" : "<b>REMOVE</b>";
    }

    public void HideNodeInspector()
    {
        _inspectedNode = null;
        if (_inspectorPanel != null) _inspectorPanel.SetActive(false);
    }

    /// <summary>Called after placement, wiring, selling or undo.</summary>
    public void NotifyTopologyChanged()
    {
        UpdateNodeInspector();
        _slowTimer = 0f;
    }

    // ─────────────────────────────────────────────────
    //  Build Dock
    // ─────────────────────────────────────────────────

    private void CreateBuildDock(Transform root)
    {
        RectTransform dockRoot = UIFactory.CreateRect("BuildDock", root);
        _dockRoot = dockRoot.gameObject;
        UIFactory.Place(dockRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, DockHeight + 44f));

        // Header row: coach hint (left) + key hints (right)
        _coachText = UIFactory.CreateText(dockRoot, "Coach", "", 15f, TextAlignmentOptions.MidlineLeft);
        _coachText.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(_coachText.rectTransform, new Vector2(0f, 1f), new Vector2(0.6f, 1f), new Vector2(0f, 1f), new Vector2(24f, 0f), new Vector2(0f, 36f));

        _keysText = UIFactory.CreateText(dockRoot, "Keys", "", 14f, TextAlignmentOptions.MidlineRight, UIFactory.TextDim);
        _keysText.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(_keysText.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, 0f), new Vector2(0f, 36f));
        RefreshKeyHints();

        // Dock panel
        Image dock = UIFactory.CreatePanel(dockRoot, "Dock", new Color(0.025f, 0.038f, 0.072f, 0.95f));
        UIFactory.AddOutline(dock, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        // Spans the screen with small margins; FitDockSlots() sizes the slots so all of them fit.
        // Only on very narrow windows do they fall back to scrolling with the arrow buttons.
        UIFactory.Place(dock.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-2f * DockSideMargin, DockHeight));
        _dockPanel = dock.rectTransform;

        Button left = UIFactory.CreateButton(dock.transform, "ScrollLeft", "‹", new Color(0.07f, 0.12f, 0.21f, 1f), () => ScrollDock(-0.25f), 24f);
        UIFactory.Place((RectTransform)left.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(28f, DockHeight - 16f));
        Button right = UIFactory.CreateButton(dock.transform, "ScrollRight", "›", new Color(0.07f, 0.12f, 0.21f, 1f), () => ScrollDock(0.25f), 24f);
        UIFactory.Place((RectTransform)right.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(28f, DockHeight - 16f));
        _dockLeftBtn = left.gameObject;
        _dockRightBtn = right.gameObject;

        RectTransform viewport = UIFactory.CreateRect("Viewport", dock.transform);
        UIFactory.Fill(viewport, 42f, 8f, 42f, 8f);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image vpHit = viewport.gameObject.AddComponent<Image>();
        vpHit.color = new Color(0f, 0f, 0f, 0f); // makes the empty viewport receive scroll events

        _dockScroll = viewport.gameObject.AddComponent<ScrollRect>();
        _dockScroll.horizontal = true;
        _dockScroll.vertical = false;
        _dockScroll.movementType = ScrollRect.MovementType.Clamped;
        _dockScroll.scrollSensitivity = 30f;
        _dockScroll.inertia = true;

        RectTransform content = UIFactory.CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.sizeDelta = Vector2.zero;
        HorizontalLayoutGroup hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.padding = new RectOffset(2, 2, 0, 0);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;
        ContentSizeFitter csf = content.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        _dockScroll.viewport = viewport;
        _dockScroll.content = content;

        _dockSlots.Clear();
        for (int i = 0; i < ServiceCatalog.All.Length; i++)
        {
            CreateDockSlot(content, i);
        }
        RefreshDockAffordability();
    }

    private void CreateDockSlot(Transform content, int index)
    {
        ServiceInfo info = ServiceCatalog.All[index];
        string hex = info.Hex;
        bool allowed = CampaignManager.Instance == null || CampaignManager.Instance.IsNodeAllowed(index);
        float cost = NodePlacementManager.Instance != null ? NodePlacementManager.Instance.GetCostForIndex(index) : 0f;
        ColorUtility.TryParseHtmlString(hex, out Color accent);

        Image bg = UIFactory.CreatePanel(content, $"Slot_{index}", allowed ? SlotColor : SlotLockedColor);
        bg.rectTransform.sizeDelta = new Vector2(SlotMaxWidth, 0f);
        Button btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.5f, 1.5f, 1.6f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.8f);
        cb.colorMultiplier = 1.6f;
        btn.colors = cb;
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        btn.interactable = allowed;
        int slotIndex = index;
        btn.onClick.AddListener(() => NodePlacementManager.Instance?.SelectNodeToPlace(slotIndex));

        Image accentBar = UIFactory.CreatePanel(bg.transform, "Accent", allowed ? accent : new Color(0.2f, 0.25f, 0.35f, 0.6f), false, false);
        UIFactory.Place(accentBar.rectTransform, new Vector2(0.15f, 1f), new Vector2(0.85f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(0f, 3f));

        TextMeshProUGUI txt = UIFactory.CreateText(bg.transform, "Label", "", 13f, TextAlignmentOptions.Center);
        txt.lineSpacing = 4f;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.enableAutoSizing = true; // long names ("Load Balancer") shrink a little in narrow slots
        txt.fontSizeMin = 10f;
        txt.fontSizeMax = 13f;
        UIFactory.Fill(txt.rectTransform, 4f, 4f, 4f, 8f);

        // Hover tooltip with the service description
        string price = allowed ? $"<color={UIFactory.HexGold}>{(cost > 0 ? $"${cost:N0}" : "Free")}</color>" : $"<color={UIFactory.HexBad}>Locked in this level</color>";
        string BuildTip() =>
            $"<color={hex}><b>{info.Name}</b></color>  <color={UIFactory.HexDim}>[{GameKeys.Label(GameKeys.Build(slotIndex))}]</color>\n" +
            $"<size=90%><color={UIFactory.HexMuted}>{info.What}</color></size>\n{price}";

        EventTrigger trigger = AddTooltip(bg, BuildTip);

        // EventTrigger swallows scroll events; forward them to the dock.
        var scroll = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
        scroll.callback.AddListener(data => _dockScroll?.OnScroll((PointerEventData)data));
        trigger.triggers.Add(scroll);

        _dockSlots.Add(new DockSlot { Index = index, Background = bg, Button = btn, Text = txt, Accent = accentBar, Allowed = allowed, Cost = cost });
    }

    /// <summary>Updates every permanent key label; called when the player changes a key.</summary>
    private void RefreshKeyHints()
    {
        if (_keysText != null)
        {
            string dot = $"  <color={UIFactory.HexDim}>·</color>  ";
            string Hint(string key, string what) => $"<color={UIFactory.HexText}>{key}</color> {what}";
            _keysText.text = string.Join(dot,
                Hint(GameKeys.PanLabel, "move"), Hint("Wheel", "zoom"), Hint(GameKeys.Label(GameAction.FitView), "fit"),
                Hint(GameKeys.Label(GameAction.Pause), "pause"), Hint(GameKeys.Label(GameAction.Help), "guide"));
        }
        foreach (var (text, key) in _menuKeyHints) text.text = key();
        RefreshDockAffordability();
        UpdateNodeInspector();
        UpdateCoachHint();
    }

    private void ScrollDock(float delta)
    {
        if (_dockScroll == null) return;
        _dockScroll.horizontalNormalizedPosition = Mathf.Clamp01(_dockScroll.horizontalNormalizedPosition + delta);
    }

    private void RefreshDockAffordability()
    {
        float budget = NetworkTelemetry.Instance != null ? NetworkTelemetry.Instance.Budget : float.MaxValue;
        foreach (var s in _dockSlots)
        {
            ServiceInfo info = ServiceCatalog.All[s.Index];
            string name = info.ShortName, hex = info.Hex, icon = info.Tag, key = GameKeys.Label(GameKeys.Build(s.Index));
            if (!s.Allowed)
            {
                s.Text.text = $"<color=#475569><size=115%><b>{icon}</b></size></color>\n<color=#64748B><b>{name}</b></color>\n<size=85%><color={UIFactory.HexBad}>LOCKED</color></size>";
                continue;
            }

            bool affordable = budget >= s.Cost;
            string costStr = s.Cost > 0 ? $"${s.Cost:N0}" : "FREE";
            string costHex = affordable ? (s.Cost > 0 ? UIFactory.HexGold : UIFactory.HexGood) : UIFactory.HexBad;
            string nameHex = affordable ? "#F1F5F9" : "#94A3B8";
            s.Text.text = $"<color={hex}><size=115%><b>{icon}</b></size></color>\n<color={nameHex}><b>{name}</b></color>\n<size=85%><color={UIFactory.HexDim}>{key}</color>  <color={costHex}>{costStr}</color></size>";

            if (affordable != s.LastAffordable)
            {
                s.LastAffordable = affordable;
                if (s.Index != _activeDockIndex) s.Background.color = affordable ? SlotColor : new Color(0.05f, 0.06f, 0.10f, 0.9f);
            }
        }
    }

    /// <summary>The preparation-phase START button (for tutorial highlighting).</summary>
    public RectTransform StartButtonRect => _startNowBtn != null ? (RectTransform)_startNowBtn.transform : null;

    /// <summary>The dock slot for a service index, or null.</summary>
    public RectTransform GetDockSlotRect(int index)
    {
        foreach (var s in _dockSlots)
            if (s.Index == index && s.Background != null) return s.Background.rectTransform;
        return null;
    }

    /// <summary>Scrolls the build dock so a service slot is fully visible.</summary>
    public void ScrollDockTo(int index)
    {
        if (_dockScroll == null || !_dockScroll.horizontal || index < 0 || _dockSlots.Count <= 1) return;
        Canvas.ForceUpdateCanvases();
        RectTransform content = _dockScroll.content;
        RectTransform viewport = _dockScroll.viewport;
        float contentW = content.rect.width, viewW = viewport.rect.width;
        if (contentW <= viewW) return;
        float slotX = index * (_dockSlotWidth + DockSlotSpacing);
        float current = _dockScroll.horizontalNormalizedPosition * (contentW - viewW);
        if (slotX < current || slotX + _dockSlotWidth > current + viewW)
        {
            _dockScroll.StopMovement();
            _dockScroll.horizontalNormalizedPosition = Mathf.Clamp01((slotX - viewW / 2f + _dockSlotWidth / 2f) / (contentW - viewW));
        }
    }

    // ─── Dock sizing ─────────────────────────────────

    private const float DockSideMargin = 16f;
    private const float DockSlotSpacing = 6f;
    private const float SlotMaxWidth = 112f;
    private const float SlotMinWidth = 80f;
    private RectTransform _dockPanel;
    private GameObject _dockLeftBtn, _dockRightBtn;
    private float _dockFittedForWidth = -1f;
    private float _dockSlotWidth = SlotMaxWidth;

    /// <summary>
    /// Sizes the dock slots so the whole catalogue fits on screen (centred, no clipping).
    /// Re-runs only when the dock width changes (window resize).
    /// </summary>
    private void FitDockSlots()
    {
        if (_dockPanel == null || _dockScroll == null || _dockSlots.Count == 0) return;
        float panelW = _dockPanel.rect.width;
        if (panelW <= 0f || Mathf.Abs(panelW - _dockFittedForWidth) < 0.5f) return;
        _dockFittedForWidth = panelW;

        int n = _dockSlots.Count;
        const float inset = 10f;
        float available = panelW - 2f * inset - 4f; // content padding
        float width = (available - DockSlotSpacing * (n - 1)) / n;
        bool fits = width >= SlotMinWidth;
        _dockSlotWidth = fits ? Mathf.Min(width, SlotMaxWidth) : SlotMinWidth;

        foreach (var s in _dockSlots)
            s.Background.rectTransform.sizeDelta = new Vector2(_dockSlotWidth, s.Background.rectTransform.sizeDelta.y);

        RectTransform viewport = _dockScroll.viewport;
        RectTransform content = _dockScroll.content;
        HorizontalLayoutGroup hlg = content.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null) hlg.spacing = DockSlotSpacing;

        if (_dockLeftBtn != null) _dockLeftBtn.SetActive(!fits);
        if (_dockRightBtn != null) _dockRightBtn.SetActive(!fits);
        float side = fits ? inset : 42f;
        UIFactory.Fill(viewport, side, 8f, side, 8f);

        _dockScroll.horizontal = !fits;
        _dockScroll.StopMovement();
        if (fits)
        {
            // Centre the row inside the dock.
            content.anchorMin = new Vector2(0.5f, 0f);
            content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
        }
        content.anchoredPosition = Vector2.zero;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    /// <summary>Highlights the armed dock slot. Pass -1 to reset.</summary>
    public void SetActiveDockSlot(int activeIndex)
    {
        _activeDockIndex = activeIndex;
        foreach (var s in _dockSlots)
        {
            if (!s.Allowed) continue;
            bool active = s.Index == activeIndex;
            s.Background.color = active ? SlotActiveColor : (s.LastAffordable ? SlotColor : new Color(0.05f, 0.06f, 0.10f, 0.9f));
            s.Background.transform.localScale = active ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
        }

        // Keep the armed slot visible inside the scroll view.
        ScrollDockTo(activeIndex);
        _slowTimer = 0f;
    }

    /// <summary>Context-sensitive one-line guidance above the dock.</summary>
    private void UpdateCoachHint()
    {
        if (_coachText == null) return;
        NodePlacementManager npm = NodePlacementManager.Instance;
        string a = UIFactory.HexAccent;

        if (TutorialManager.Instance != null && TutorialManager.Instance.IsActive)
        {
            _coachText.text = ""; // the tutorial card gives the instructions
            return;
        }

        if (npm != null && npm.ArmedIndex >= 0)
        {
            _coachText.text = $"<color={a}><b>Placing {npm.GetNodeNameByIndex(npm.ArmedIndex)}</b></color>  <color={UIFactory.HexMuted}>Click the grid · {GameKeys.Label(GameAction.Modifier)}+Click to place several · Right-click / Esc to cancel</color>";
            return;
        }
        if (npm != null && npm.SelectedNode != null)
        {
            _coachText.text = $"<color={a}><b>{npm.SelectedNode.NodeName} selected</b></color>  <color={UIFactory.HexMuted}>Click another node to wire it · {GameKeys.Label(GameAction.Sell)} to sell · Esc to deselect</color>";
            return;
        }

        if (IncidentManager.Instance != null)
        {
            foreach (var inc in IncidentManager.Instance.Open)
            {
                if (inc.IsTrafficEvent || inc.IsBeingFixed) continue;
                string steps = IncidentManager.OffersIsolation(inc)
                    ? $"press <b>{GameKeys.Label(GameAction.Isolate)}</b> to isolate it and <b>{GameKeys.Label(GameAction.Repair)}</b> to clean it."
                    : $"press <b>{GameKeys.Label(GameAction.Repair)}</b> to fix it.";
                _coachText.text = $"<color={(inc.IsActive ? UIFactory.HexBad : UIFactory.HexWarn)}><b>{IncidentManager.GetTitle(inc.Type)}</b></color>  <color={UIFactory.HexText}>Click it in the list (left) to jump there, then {steps}</color>";
                return;
            }
        }

        bool hasGen = false, genWired = false, hasOther = false;
        foreach (var n in BaseNode.AllNodes)
        {
            if (n == null) continue;
            if (n is TrafficGeneratorNode) { hasGen = true; if (n.ValidOutputCount > 0) genWired = true; }
            else hasOther = true;
        }

        if (!hasGen)
            _coachText.text = $"<color={UIFactory.HexWarn}><b>Step 1</b></color>  <color={UIFactory.HexText}>Place a <b>Traffic Generator</b> (key {GameKeys.Label(GameAction.Build0)}, free) — it's where requests come from.</color>";
        else if (!hasOther)
            _coachText.text = $"<color={UIFactory.HexWarn}><b>Step 2</b></color>  <color={UIFactory.HexText}>Deploy services that can serve requests, e.g. <b>Compute</b> + <b>Storage</b>.</color>";
        else if (!genWired)
            _coachText.text = $"<color={UIFactory.HexWarn}><b>Step 3</b></color>  <color={UIFactory.HexText}>Wire it up: <b>drag</b> from the generator onto a service (or click one, then the other).</color>";
        else if (WaveManager.Instance != null && WaveManager.Instance.IsGracePeriod)
            _coachText.text = $"<color={UIFactory.HexGood}><b>Ready?</b></color>  <color={UIFactory.HexText}>Press <b>START</b> (top-left) to open the floodgates, or keep building.</color>";
        else
            _coachText.text = $"<color={UIFactory.HexDim}>Hover a node for details · Right-click for actions · {GameKeys.Label(GameAction.Undo)} to undo recent changes</color>";
    }

    // ─────────────────────────────────────────────────
    //  Environment
    // ─────────────────────────────────────────────────

    /// <summary>Dark "datacenter at night" atmosphere: clear color, fog, ambient.</summary>
    private void SetupEnvironment()
    {
        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.012f, 0.024f, 0.055f, 1f);
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.08f, 1f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.14f, 0.20f, 1f);
    }
}

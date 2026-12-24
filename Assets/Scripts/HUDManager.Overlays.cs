using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Modal screens for the HUD: pause menu, help / how-to-play, campaign briefing,
/// game over and victory. Opening a modal pauses the simulation and blocks world
/// input; closing the last one restores the previous speed.
/// </summary>
public partial class HUDManager
{
    private GameObject _pauseModal;
    private GameObject _helpModal;
    private GameObject _briefingModal;
    private GameObject _gameOverModal;
    private GameObject _victoryModal;

    private bool _helpOpenedFromPause;
    private bool _resumeOnClose;
    private int _modalChangedFrame = -1;

    private TextMeshProUGUI _gameOverTitle;
    private TextMeshProUGUI _gameOverReason;
    private TextMeshProUGUI _gameOverStats;
    private Button _gameOverRetryBtn;

    private TextMeshProUGUI _victoryTitle;
    private TextMeshProUGUI _victoryRating;
    private TextMeshProUGUI _victoryStats;
    private Image[] _victoryStars;
    private Button _victoryNextBtn;

    private const string SeenHelpKey = "CloudOps_SeenHelp";

    /// <summary>True while any modal screen is visible.</summary>
    public bool IsModalOpen =>
        IsActive(_pauseModal) || IsActive(_helpModal) || IsActive(_briefingModal) || IsActive(_reportModal) || IsActive(_savesModal) || IsEndScreenShown;

    public bool IsEndScreenShown => IsActive(_gameOverModal) || IsActive(_victoryModal);

    /// <summary>World input (placement, camera, hover, undo) should be ignored.</summary>
    public bool IsInputBlocked =>
        IsModalOpen || (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver);

    private static bool IsActive(GameObject go) => go != null && go.activeSelf;

    // ─────────────────────────────────────────────────
    //  Construction helpers
    // ─────────────────────────────────────────────────

    private void CreateOverlays(Transform root)
    {
        CreatePauseModal(root);
        CreateHelpModal(root);
        CreateBriefingModal(root);
        CreateGameOverModal(root);
        CreateVictoryModal(root);
        CreateReportModal(root);
        CreateSavesModal(root);
    }

    /// <summary>Full-screen dimmed backdrop with a centered, auto-height card.</summary>
    private RectTransform CreateModal(Transform root, string name, float width, out GameObject modalRoot, Color? accent = null)
    {
        Image backdrop = UIFactory.CreatePanel(root, name, UIFactory.Backdrop, false, true);
        UIFactory.Fill(backdrop.rectTransform);
        modalRoot = backdrop.gameObject;

        Image glow = UIFactory.CreatePanel(backdrop.transform, "Glow", new Color(0.22f, 0.74f, 0.97f, 0.07f), false, false);
        glow.sprite = UIFactory.SoftGlowSprite;
        UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width * 2.2f, width * 1.6f));

        Image card = UIFactory.CreatePanel(backdrop.transform, "Card", UIFactory.Panel);
        UIFactory.AddOutline(card, accent ?? new Color(0.22f, 0.74f, 0.97f, 0.5f), 1.5f);
        RectTransform crt = card.rectTransform;
        UIFactory.Place(crt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 100f));

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(36, 36, 30, 30);
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        ContentSizeFitter fit = card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        modalRoot.SetActive(false);
        return crt;
    }

    private TextMeshProUGUI ModalText(Transform card, string name, string text, float size, TextAlignmentOptions align = TextAlignmentOptions.Center, Color? color = null)
    {
        return UIFactory.CreateText(card, name, text, size, align, color);
    }

    private RectTransform ModalButtonRow(Transform card, float height = 46f)
    {
        RectTransform row = UIFactory.CreateRect("Buttons", card);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        return row;
    }

    private void Spacer(Transform card, float height)
    {
        RectTransform s = UIFactory.CreateRect("Spacer", card);
        s.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
    }

    private void Divider(Transform card)
    {
        Image d = UIFactory.CreatePanel(card, "Divider", new Color(0.16f, 0.24f, 0.38f, 0.8f), false, false);
        d.gameObject.AddComponent<LayoutElement>().preferredHeight = 1f;
    }

    // ─────────────────────────────────────────────────
    //  Open / close bookkeeping
    // ─────────────────────────────────────────────────

    private void OpenModal(GameObject modal)
    {
        if (modal == null) return;
        bool wasAnyOpen = IsModalOpen;
        modal.SetActive(true);
        modal.transform.SetAsLastSibling();
        if (TooltipManager.Instance != null && TooltipManager.Instance.TooltipPanel != null)
            TooltipManager.Instance.TooltipPanel.transform.SetAsLastSibling();
        _modalChangedFrame = Time.frameCount;

        NodePlacementManager.Instance?.CancelAll();
        TooltipManager.Instance?.SetExternalTooltip(null);

        if (!wasAnyOpen && NetworkTelemetry.Instance != null && !NetworkTelemetry.Instance.IsGameOver)
        {
            _resumeOnClose = !NetworkTelemetry.Instance.IsPaused;
            NetworkTelemetry.Instance.SetPaused(true);
        }
    }

    private void CloseModal(GameObject modal)
    {
        if (modal == null || !modal.activeSelf) return;
        modal.SetActive(false);
        _modalChangedFrame = Time.frameCount;

        if (!IsModalOpen && _resumeOnClose && NetworkTelemetry.Instance != null)
        {
            _resumeOnClose = false;
            NetworkTelemetry.Instance.SetPaused(false);
        }
    }

    private void HandleHotkeys()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || _modalChangedFrame == Time.frameCount) return;

        // The report can sit on top of an end screen, so it is handled first.
        if (IsActive(_reportModal))
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) CloseReport();
            return;
        }
        if (IsActive(_savesModal))
        {
            if (kb.escapeKey.wasPressedThisFrame) CloseSaves();
            return;
        }
        if (IsEndScreenShown) return;

        if (kb.lKey.wasPressedThisFrame)
        {
            ToggleReport();
            return;
        }

        if (kb.hKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame)
        {
            if (!IsActive(_briefingModal)) ToggleHelp();
            return;
        }

        if (kb.escapeKey.wasPressedThisFrame && IsModalOpen)
        {
            if (IsActive(_helpModal)) CloseHelp();
            else if (IsActive(_briefingModal)) BeginMission(_briefingTutorialDefault);
            else if (IsActive(_pauseModal)) CloseModal(_pauseModal);
        }
    }

    public void TogglePauseMenu()
    {
        if (IsEndScreenShown || _modalChangedFrame == Time.frameCount) return;
        if (IsActive(_pauseModal)) CloseModal(_pauseModal);
        else if (!IsModalOpen) OpenModal(_pauseModal);
    }

    public void ToggleHelp()
    {
        if (IsEndScreenShown) return;
        if (IsActive(_helpModal))
        {
            CloseHelp();
            return;
        }
        _helpOpenedFromPause = IsActive(_pauseModal);
        if (_helpOpenedFromPause) _pauseModal.SetActive(false);
        OpenModal(_helpModal);
    }

    private void CloseHelp()
    {
        PlayerPrefs.SetInt(SeenHelpKey, 1);
        if (_helpOpenedFromPause)
        {
            _helpModal.SetActive(false);
            _pauseModal.SetActive(true);
            _pauseModal.transform.SetAsLastSibling();
            _modalChangedFrame = Time.frameCount;
        }
        else
        {
            CloseModal(_helpModal);
        }
        _helpOpenedFromPause = false;
    }

    private void ShowIntroIfNeeded()
    {
        if (SaveManager.IsLoading) return;
        if (CampaignManager.Instance != null && CampaignManager.Instance.IsCampaign)
        {
            OpenModal(_briefingModal);
        }
        else if (PlayerPrefs.GetInt(SeenHelpKey, 0) == 0)
        {
            OpenModal(_helpModal);
        }
    }

    /// <summary>Closes the inspector and cancels placement/selection before an end screen.</summary>
    private void ClearWorldInteraction()
    {
        NodePlacementManager.Instance?.CancelAll();
        HideNodeInspector();
        TooltipManager.Instance?.HideTooltip();
    }

    private void SetGameplayHudVisible(bool visible)
    {
        if (HudContainer != null) HudContainer.gameObject.SetActive(visible);
        if (_dockRoot != null) _dockRoot.SetActive(visible);
        if (_phaseCard != null) _phaseCard.SetActive(visible);
        if (_trafficCard != null) _trafficCard.SetActive(visible);
        if (_incidentCard != null && !visible) _incidentCard.SetActive(false); // UpdateIncidentCard shows it
        if (_alertStack != null) _alertStack.gameObject.SetActive(visible);
        if (!visible)
        {
            if (_objectiveCard != null) _objectiveCard.SetActive(false);
            HideNodeInspector();
        }
    }

    private static void RestartScene()
    {
        SaveManager.Instance?.Autosave();
        Time.timeScale = 1f;
        if (CampaignManager.Instance != null) CampaignManager.Instance.RestartCurrentLevel();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private static void GoToMainMenu()
    {
        SaveManager.Instance?.Autosave();
        Time.timeScale = 1f;
        if (CampaignManager.Instance != null) CampaignManager.Instance.ReturnToMainMenu();
        else SceneManager.LoadScene(CampaignManager.MenuSceneName);
    }

    // ─────────────────────────────────────────────────
    //  Pause Menu
    // ─────────────────────────────────────────────────

    private void CreatePauseModal(Transform root)
    {
        RectTransform card = CreateModal(root, "PauseMenu", 420f, out _pauseModal);

        ModalText(card, "Title", $"<b>PAUSED</b>", 30f);
        ModalText(card, "Sub", "The simulation is frozen. Take your time.", 14f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        Spacer(card, 6f);

        AddMenuButton(card, "RESUME", new Color(0.05f, 0.42f, 0.28f, 1f), () => CloseModal(_pauseModal));
        AddMenuButton(card, "HOW TO PLAY", new Color(0.08f, 0.22f, 0.40f, 1f), () => ToggleHelp());
        CampaignManager cmp = CampaignManager.Instance;
        if (cmp == null || !cmp.IsCampaign || cmp.CurrentLevel.EnableIncidents)
            AddMenuButton(card, "INCIDENT REPORT", new Color(0.08f, 0.22f, 0.40f, 1f), ToggleReport);
        if (SaveSystem.Supports(CurrentMode))
            AddMenuButton(card, "SAVE / LOAD", new Color(0.08f, 0.22f, 0.40f, 1f), OpenSaves);
        AddMenuButton(card, "RESTART", new Color(0.16f, 0.20f, 0.30f, 1f), RestartScene);
        AddMenuButton(card, "MAIN MENU", new Color(0.30f, 0.10f, 0.14f, 1f), GoToMainMenu);

        ModalText(card, "Hint", "Esc to resume", 12f, TextAlignmentOptions.Center, UIFactory.TextDim);
    }

    private void AddMenuButton(Transform card, string label, Color color, UnityEngine.Events.UnityAction action)
    {
        Button b = UIFactory.CreateButton(card, label, label, color, action, 16f);
        b.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
    }

    // ─────────────────────────────────────────────────
    //  Help / How to play
    // ─────────────────────────────────────────────────

    private void CreateHelpModal(Transform root)
    {
        RectTransform card = CreateModal(root, "HelpOverlay", 1040f, out _helpModal);

        ModalText(card, "Title", $"<b>HOW TO PLAY</b>", 28f);
        ModalText(card, "Sub",
            "Design a cloud architecture that serves incoming requests before their deadlines, keeps attackers out and stays profitable.",
            15f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        Divider(card);

        RectTransform cols = UIFactory.CreateRect("Columns", card);
        HorizontalLayoutGroup h = cols.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 36f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = false;

        string k = UIFactory.HexAccent;
        string m = UIFactory.HexMuted;
        string controls =
            $"<color={k}><b>CONTROLS</b></color>\n" +
            $"<color={m}>1–0, Y–K or dock</color>   Arm a service, click grid to place\n" +
            $"<color={m}>Shift + Click</color>   Place several of the same\n" +
            $"<color={m}>Click node → node</color>   Wire output (or drag)\n" +
            $"<color={m}>Right-click node</color>   Upgrade / unwire / sell\n" +
            $"<color={m}>R</color>   Repair selected node or its cut cable\n" +
            $"<color={m}>L</color>   Incident report\n" +
            $"<color={m}>Del</color>   Sell selected node\n" +
            $"<color={m}>Ctrl + Z</color>   Undo (full refund within 10s)\n" +
            $"<color={m}>WASD / Wheel / F</color>   Pan / zoom / fit view\n" +
            $"<color={m}>Space,  + / −</color>   Pause, change speed\n" +
            $"<color={m}>Esc</color>   Cancel / pause menu";

        var sb = new System.Text.StringBuilder();
        sb.Append($"<color={k}><b>REQUESTS & WHERE THEY GO</b></color>\n");
        foreach (RequestType t in RequestTypeInfo.All)
        {
            string hint = RequestTypeInfo.GetDestinationHint(t);
            string reward = t == RequestType.Malicious ? "" : $" <color={UIFactory.HexDim}>${RequestTypeInfo.GetReward(t):0.00}</color>";
            sb.Append($"{RequestTypeInfo.GetTag(t)} <b>{t}</b>{reward}  <color={m}>{hint}</color>\n");
        }

        TextMeshProUGUI left = UIFactory.CreateText(cols, "Controls", controls, 14.5f, TextAlignmentOptions.TopLeft);
        left.lineSpacing = 12f;
        TextMeshProUGUI right = UIFactory.CreateText(cols, "Requests", sb.ToString().TrimEnd(), 14.5f, TextAlignmentOptions.TopLeft);
        right.lineSpacing = 12f;
        UIFactory.EqualColumn(left);
        UIFactory.EqualColumn(right);

        Divider(card);
        string g = UIFactory.HexGood;
        ModalText(card, "Rules",
            $"<color={k}><b>THE RULES</b></color>\n" +
            $"Every request has a deadline — if it waits too long in a queue it is <color=#FB923C>dropped</color>. " +
            $"Attacks that reach a server cause a <color={UIFactory.HexBad}>breach</color> (-$25, -5 reputation). " +
            $"Each node costs <color={UIFactory.HexWarn}>upkeep</color> every minute; served requests earn <color={g}>revenue</color>. " +
            $"You lose if the budget falls below -$1,000 or reputation hits 0%. Cables glow amber → red as the target fills up.\n" +
            $"In Survival, overloaded nodes <color={UIFactory.HexWarn}>wear out</color> and things break: cables, servers, traffic. " +
            $"A <color={UIFactory.HexWarn}>!</color> badge is a warning — fix it in time and it never happens. A second route keeps traffic flowing when one fails.",
            14f, TextAlignmentOptions.TopLeft, UIFactory.TextPrimary).lineSpacing = 8f;

        RectTransform row = ModalButtonRow(card);
        Button close = UIFactory.CreateButton(row, "Close", "GOT IT", new Color(0.05f, 0.42f, 0.28f, 1f), () => CloseHelp(), 16f);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;
        h = row.GetComponent<HorizontalLayoutGroup>();
        h.childForceExpandWidth = false;
    }

    // ─────────────────────────────────────────────────
    //  Campaign Briefing
    // ─────────────────────────────────────────────────

    private void CreateBriefingModal(Transform root)
    {
        CampaignManager cm = CampaignManager.Instance;
        if (cm == null || !cm.IsCampaign) return;
        CampaignLevel lvl = cm.CurrentLevel;

        RectTransform card = CreateModal(root, "Briefing", 720f, out _briefingModal, new Color(0.06f, 0.73f, 0.51f, 0.55f));

        ModalText(card, "Kicker", $"<color={UIFactory.HexGood}><b>MISSION BRIEFING · LEVEL {lvl.LevelNumber}</b></color>", 13f);
        ModalText(card, "Title", $"<b>{lvl.LevelTitle}</b>", 30f);
        ModalText(card, "Desc", lvl.Description, 15.5f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        Divider(card);

        string m = UIFactory.HexMuted;
        var sb = new System.Text.StringBuilder();
        sb.Append($"<color={UIFactory.HexAccent}><b>OBJECTIVES</b></color>\n");
        sb.Append($"<color={m}>•</color> Serve <b>{lvl.TargetSuccessfulRequests}</b> requests\n");
        if (lvl.TargetBlockedAttacks > 0) sb.Append($"<color={m}>•</color> Block <b>{lvl.TargetBlockedAttacks}</b> attacks\n");
        sb.Append($"<color={m}>•</color> Keep goodput at or above <b>{lvl.TargetGoodputPercentage:F0}%</b>\n");
        if (lvl.RequiredIncidents > 0) sb.Append($"<color={m}>•</color> Survive <b>{lvl.RequiredIncidents}</b> incidents\n");
        if (lvl.TargetBudget > 0) sb.Append($"<color={m}>•</color> Hold at least <b>${lvl.TargetBudget:N0}</b>\n");
        if (lvl.HasAttacks) sb.Append($"<color={m}>•</color> No more than <b>{lvl.MaxAllowedBreaches}</b> breach{(lvl.MaxAllowedBreaches == 1 ? "" : "es")}\n");
        if (lvl.TimeLimitSeconds > 0) sb.Append($"<color={m}>•</color> Finish within <b>{lvl.TimeLimitSeconds:F0}s</b>\n");
        sb.Append($"\n<color={UIFactory.HexAccent}><b>RESOURCES</b></color>\n");
        sb.Append($"<color={m}>Budget</color> <b>${lvl.StartingBudget:N0}</b>    <color={m}>Traffic</color> <b>{lvl.RequestsPerSecond:0.#} req/s</b>");
        if (lvl.MaliciousChance > 0f) sb.Append($"    <color={UIFactory.HexBad}>Attacks present</color>");

        if (lvl.AllowedNodeIndices != null && lvl.AllowedNodeIndices.Length > 0 && NodePlacementManager.Instance != null)
        {
            sb.Append($"\n<color={m}>Services</color> ");
            for (int i = 0; i < lvl.AllowedNodeIndices.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(NodePlacementManager.Instance.GetNodeNameByIndex(lvl.AllowedNodeIndices[i]));
            }
        }

        TextMeshProUGUI obj = ModalText(card, "Objectives", sb.ToString(), 15f, TextAlignmentOptions.TopLeft);
        obj.lineSpacing = 10f;

        if (!string.IsNullOrEmpty(lvl.ArchitecturalTip))
        {
            Image tipBg = UIFactory.CreatePanel(card, "Tip", new Color(0.20f, 0.15f, 0.03f, 0.9f), true, false);
            VerticalLayoutGroup tv = tipBg.gameObject.AddComponent<VerticalLayoutGroup>();
            tv.padding = new RectOffset(16, 16, 12, 12);
            tv.childControlHeight = true;
            tv.childControlWidth = true;
            UIFactory.CreateText(tipBg.transform, "TipText", $"<color={UIFactory.HexWarn}><b>ARCHITECT'S TIP</b></color>\n{lvl.ArchitecturalTip}", 14f, TextAlignmentOptions.TopLeft, new Color(0.99f, 0.90f, 0.70f));
        }

        Spacer(card, 4f);
        ModalText(card, "Stars", $"<color={UIFactory.HexDim}>3 stars: {lvl.DescribeStars(3)}  ·  2 stars: {lvl.DescribeStars(2)}</color>", 12.5f);

        RectTransform row = ModalButtonRow(card, 50f);
        UIFactory.CreateButton(row, "Menu", "MAIN MENU", new Color(0.16f, 0.20f, 0.30f, 1f), GoToMainMenu, 14f);

        // Levels with a guided tutorial offer it first time round, and as a replay afterwards.
        bool hasTutorial = TutorialManager.HasTutorialFor(lvl);
        _briefingTutorialDefault = hasTutorial && !TutorialManager.IsCompletedFor(lvl);
        if (hasTutorial)
        {
            if (_briefingTutorialDefault)
            {
                UIFactory.CreateButton(row, "NoGuide", "PLAY WITHOUT GUIDE", new Color(0.16f, 0.20f, 0.30f, 1f), () => BeginMission(false), 14f);
                UIFactory.CreateButton(row, "Begin", "START TUTORIAL ►", new Color(0.55f, 0.42f, 0.02f, 1f), () => BeginMission(true), 17f);
            }
            else
            {
                UIFactory.CreateButton(row, "Replay", "REPLAY TUTORIAL", new Color(0.30f, 0.24f, 0.04f, 1f), () => BeginMission(true), 14f);
                UIFactory.CreateButton(row, "Begin", "BEGIN MISSION ►", new Color(0.05f, 0.45f, 0.30f, 1f), () => BeginMission(false), 17f);
            }
        }
        else
        {
            UIFactory.CreateButton(row, "Begin", "BEGIN MISSION ►", new Color(0.05f, 0.45f, 0.30f, 1f), () => BeginMission(false), 17f);
        }
    }

    private bool _briefingTutorialDefault;

    /// <summary>Closes the briefing and starts the level, optionally with the guided tutorial.</summary>
    public void BeginMission(bool withTutorial)
    {
        CloseModal(_briefingModal);
        CampaignManager cm = CampaignManager.Instance;
        if (withTutorial && cm != null && TutorialManager.Begin(cm.CurrentLevel) != null)
            return;
        ShowAlert("Build your network, then press START (top-left) when ready.", AlertType.Info);
    }

    // ─────────────────────────────────────────────────
    //  Game Over
    // ─────────────────────────────────────────────────

    private void CreateGameOverModal(Transform root)
    {
        RectTransform card = CreateModal(root, "GameOverModal", 620f, out _gameOverModal, new Color(0.94f, 0.27f, 0.27f, 0.6f));

        _gameOverTitle = ModalText(card, "Title", "", 32f);
        _gameOverReason = ModalText(card, "Reason", "", 16f, TextAlignmentOptions.Center, new Color(0.99f, 0.65f, 0.65f));
        Divider(card);
        _gameOverStats = ModalText(card, "Stats", "", 15f, TextAlignmentOptions.TopLeft);
        _gameOverStats.lineSpacing = 12f;
        Spacer(card, 4f);

        RectTransform row = ModalButtonRow(card, 50f);
        _gameOverRetryBtn = UIFactory.CreateButton(row, "Retry", "TRY AGAIN", new Color(0.08f, 0.32f, 0.55f, 1f), RestartScene, 16f);
        _gameOverReportBtn = UIFactory.CreateButton(row, "Report", "INCIDENT REPORT", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleReport, 16f);
        UIFactory.CreateButton(row, "Menu", "MAIN MENU", new Color(0.30f, 0.10f, 0.14f, 1f), GoToMainMenu, 16f);
    }

    public void ShowGameOverModal(string reason, float sessionTime, int successful, float goodput, float peakRps, float revenue)
    {
        ClearWorldInteraction();
        if (_gameOverModal == null) return;

        CloseAllModalsImmediate();
        SetGameplayHudVisible(false);
        NodePlacementManager.Instance?.CancelAll();
        Time.timeScale = 0f;

        bool campaign = CampaignManager.Instance != null && CampaignManager.Instance.IsCampaign;
        _gameOverTitle.text = campaign ? $"<color={UIFactory.HexBad}><b>LEVEL FAILED</b></color>" : $"<color={UIFactory.HexBad}><b>SERVICE OUTAGE</b></color>";
        _gameOverReason.text = reason;
        UIFactory.GetLabel(_gameOverRetryBtn).text = campaign ? "<b>RETRY LEVEL</b>" : "<b>TRY AGAIN</b>";

        NetworkTelemetry t = NetworkTelemetry.Instance;
        string m = UIFactory.HexMuted;
        int min = Mathf.FloorToInt(sessionTime / 60f), sec = Mathf.FloorToInt(sessionTime % 60f);
        var sb = new System.Text.StringBuilder();
        sb.Append($"<color={m}>Time survived</color>  <b>{min:00}:{sec:00}</b>");
        if (!campaign && WaveManager.Instance != null && WaveManager.Instance.CurrentWave > 0)
            sb.Append($"      <color={m}>Wave reached</color>  <b>{WaveManager.Instance.CurrentWave}</b>");
        sb.Append($"\n<color={m}>Requests served</color>  <b>{successful:N0}</b>      <color={m}>Goodput</color>  <b>{goodput:F1}%</b>");
        if (t != null)
        {
            sb.Append($"\n<color={m}>Dropped</color>  <b>{t.TotalRequestsDropped:N0}</b>      <color={m}>Blocked</color>  <b>{t.TotalBlocked:N0}</b>      <color={m}>Breaches</color>  <b>{t.TotalBreaches}</b>");
            sb.Append($"\n<color={m}>Peak traffic</color>  <b>{peakRps:F0} req/s</b>      <color={m}>Revenue</color>  <color={UIFactory.HexGood}><b>${revenue:N0}</b></color>      <color={m}>Upkeep</color>  <b>${t.TotalUpkeepPaid:N0}</b>");
            if (!string.IsNullOrEmpty(t.LastDropReason))
                sb.Append($"\n\n<color={UIFactory.HexWarn}>Last drop:</color> <color={m}>{t.LastDropReason}</color>");
            if (!string.IsNullOrEmpty(t.LastBreachedNode))
                sb.Append($"\n<color={UIFactory.HexBad}>Last breach at:</color> <color={m}>{t.LastBreachedNode} — put a Firewall or Identity Provider in front of it.</color>");
        }
        IncidentManager im = IncidentManager.Instance;
        bool hasIncidents = im != null && im.IncidentsEnabled && im.History.Count > 0;
        if (hasIncidents)
        {
            float fix = IncidentReport.MeanTimeToFix(im.History);
            sb.Append($"\n<color={m}>Incidents</color>  <b>{im.History.Count}</b>");
            if (fix >= 0f) sb.Append($"      <color={m}>Average time to fix</color>  <b>{fix:F0}s</b>");
        }
        _gameOverReportBtn.gameObject.SetActive(hasIncidents);
        _gameOverStats.text = sb.ToString();

        _gameOverModal.SetActive(true);
        _gameOverModal.transform.SetAsLastSibling();
        _modalChangedFrame = Time.frameCount;
    }

    // ─────────────────────────────────────────────────
    //  Victory
    // ─────────────────────────────────────────────────

    private void CreateVictoryModal(Transform root)
    {
        RectTransform card = CreateModal(root, "VictoryModal", 780f, out _victoryModal, new Color(0.98f, 0.80f, 0.08f, 0.6f));

        ModalText(card, "Kicker", $"<color={UIFactory.HexGood}><b>MISSION COMPLETE</b></color>", 14f);
        _victoryTitle = ModalText(card, "Title", "", 30f);

        RectTransform starHolder = UIFactory.CreateRect("StarsHolder", card);
        starHolder.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
        _victoryStars = UIFactory.CreateStarRow(starHolder, "Stars", 60f, 14f);
        UIFactory.Fill((RectTransform)_victoryStars[0].transform.parent);

        _victoryRating = ModalText(card, "Rating", "", 16f);
        Divider(card);
        _victoryStats = ModalText(card, "Stats", "", 15f, TextAlignmentOptions.TopLeft);
        _victoryStats.lineSpacing = 12f;
        Spacer(card, 4f);

        RectTransform row = ModalButtonRow(card, 50f);
        UIFactory.CreateButton(row, "Menu", "MAIN MENU", new Color(0.16f, 0.20f, 0.30f, 1f), GoToMainMenu, 15f);
        UIFactory.CreateButton(row, "Replay", "REPLAY", new Color(0.08f, 0.24f, 0.42f, 1f), RestartScene, 15f);
        CampaignManager cmv = CampaignManager.Instance;
        if (cmv != null && cmv.IsCampaign && cmv.CurrentLevel.EnableIncidents)
            UIFactory.CreateButton(row, "Report", "REPORT", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleReport, 15f);
        _victoryNextBtn = UIFactory.CreateButton(row, "Next", "NEXT LEVEL ►", new Color(0.05f, 0.45f, 0.30f, 1f), () =>
        {
            Time.timeScale = 1f;
            if (CampaignManager.Instance != null) CampaignManager.Instance.StartNextLevel();
            else GoToMainMenu();
        }, 15f);
    }

    public void ShowVictoryModal(string title, int stars, int completed, float goodput, float time)
    {
        ClearWorldInteraction();
        if (_victoryModal == null) return;

        CloseAllModalsImmediate();
        SetGameplayHudVisible(false);
        NodePlacementManager.Instance?.CancelAll();
        Time.timeScale = 0f;

        CampaignManager cm = CampaignManager.Instance;
        CampaignLevel lvl = cm != null ? cm.CurrentLevel : null;
        _victoryTitle.text = $"<b>{title}</b>";
        _victoryRating.text = stars >= 3 ? $"<color={UIFactory.HexGold}><b>Flawless architecture!</b></color>"
                            : stars == 2 ? $"<color={UIFactory.HexAccent}><b>Solid performance</b></color>  <color={UIFactory.HexDim}>— 3 stars: {(lvl != null ? lvl.DescribeStars(3) : "")}</color>"
                            : $"<color={UIFactory.HexText}><b>Objectives met</b></color>  <color={UIFactory.HexDim}>— 2 stars: {(lvl != null ? lvl.DescribeStars(2) : "")}</color>";

        NetworkTelemetry t = NetworkTelemetry.Instance;
        string m = UIFactory.HexMuted;
        int min = Mathf.FloorToInt(time / 60f), sec = Mathf.FloorToInt(time % 60f);
        var sb = new System.Text.StringBuilder();
        sb.Append($"<color={m}>Requests served</color>  <b>{completed:N0}</b>      <color={m}>Goodput</color>  <color={UIFactory.HexGood}><b>{goodput:F1}%</b></color>      <color={m}>Time</color>  <b>{min:00}:{sec:00}</b>");
        if (cm != null)
            sb.Append($"\n<color={m}>Attacks blocked</color>  <b>{cm.BlockedAttacks}</b>      <color={m}>Breaches</color>  <color={(cm.Breaches > 0 ? UIFactory.HexBad : UIFactory.HexGood)}><b>{cm.Breaches}</b></color>");
        if (t != null)
            sb.Append($"\n<color={m}>Revenue</color>  <color={UIFactory.HexGood}><b>${t.TotalRevenueEarned:N0}</b></color>      <color={m}>Final budget</color>  <b>${t.Budget:N0}</b>");
        _victoryStats.text = sb.ToString();

        bool hasNext = cm != null && cm.HasNextLevel;
        UIFactory.GetLabel(_victoryNextBtn).text = hasNext ? "<b>NEXT LEVEL ►</b>" : "<b>FINISH CAMPAIGN</b>";

        UIFactory.SetStars(_victoryStars, 0);
        _victoryModal.SetActive(true);
        _victoryModal.transform.SetAsLastSibling();
        _modalChangedFrame = Time.frameCount;
        StartCoroutine(AnimateStars(stars));
    }

    private IEnumerator AnimateStars(int earned)
    {
        for (int i = 0; i < _victoryStars.Length; i++)
        {
            Image star = _victoryStars[i];
            star.transform.localScale = Vector3.one;
            if (i >= earned) continue;

            yield return new WaitForSecondsRealtime(0.25f);
            star.color = UIFactory.Gold;
            float tt = 0f;
            while (tt < 0.3f)
            {
                tt += Time.unscaledDeltaTime;
                float s = 1f + Mathf.Sin(Mathf.Clamp01(tt / 0.3f) * Mathf.PI) * 0.45f;
                star.transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            star.transform.localScale = Vector3.one;
        }
    }

    private void CloseAllModalsImmediate()
    {
        if (_pauseModal != null) _pauseModal.SetActive(false);
        if (_helpModal != null) _helpModal.SetActive(false);
        if (_briefingModal != null) _briefingModal.SetActive(false);
        if (_reportModal != null) _reportModal.SetActive(false);
        if (_savesModal != null) _savesModal.SetActive(false);
        _resumeOnClose = false;
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Modal screens for the HUD: pause menu, guide, settings, campaign briefing,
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
        IsActive(_pauseModal) || IsActive(_helpModal) || IsActive(_briefingModal) || IsActive(_reportModal) || IsActive(_savesModal) || IsActive(_settingsModal) || IsActive(_metricsModal) || ConfirmDialog.IsOpen || IsEndScreenShown;

    public bool IsEndScreenShown => IsActive(_gameOverModal) || IsActive(_victoryModal);

    /// <summary>World input (placement, camera, hover, undo) should be ignored.</summary>
    public bool IsInputBlocked =>
        IsModalOpen || (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver);

    /// <summary>The window the keyboard moves through, or null while the game itself has the keys.</summary>
    private Transform FrontWindow(out string escape)
    {
        escape = "cancel";
        if (ConfirmDialog.IsOpen) return ConfirmDialog.Current.transform;
        escape = "back";
        foreach (GameObject modal in new[] { _metricsModal, _reportModal, _savesModal, _settingsModal, _helpModal })
            if (IsActive(modal)) return modal.transform;
        escape = "begin";
        if (IsActive(_briefingModal)) return _briefingModal.transform;
        escape = "resume";
        if (IsActive(_pauseModal)) return _pauseModal.transform;
        escape = null;
        return IsActive(_gameOverModal) ? _gameOverModal.transform : IsActive(_victoryModal) ? _victoryModal.transform : null;
    }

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
        CreateMetricsModal(root);
        CreateSavesModal(root);
        CreateSettingsModal(root);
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
        SoundManager.Play(Sound.UiBack);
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

        if (ConfirmDialog.IsOpen)
        {
            if (kb.escapeKey.wasPressedThisFrame) ConfirmDialog.Current.Cancel();
            return;
        }

        // These two can sit on top of an end screen, so they are handled first.
        if (IsActive(_metricsModal))
        {
            if (kb.escapeKey.wasPressedThisFrame || GameKeys.Down(GameAction.Metrics)) CloseMetrics();
            return;
        }
        if (IsActive(_reportModal))
        {
            if (kb.escapeKey.wasPressedThisFrame || GameKeys.Down(GameAction.Report)) CloseReport();
            return;
        }
        if (IsActive(_savesModal))
        {
            if (kb.escapeKey.wasPressedThisFrame) CloseSaves();
            return;
        }
        if (IsActive(_settingsModal))
        {
            if (kb.escapeKey.wasPressedThisFrame && !_settings.HandleEscape()) CloseSettings();
            return;
        }
        if (IsEndScreenShown) return;

        if (GameKeys.Down(GameAction.Report))
        {
            SoundManager.Play(Sound.UiClick);
            ToggleReport();
            return;
        }

        if (GameKeys.Down(GameAction.Metrics))
        {
            SoundManager.Play(Sound.UiClick);
            ToggleMetrics();
            return;
        }

        if (GameKeys.Down(GameAction.Help))
        {
            if (IsActive(_briefingModal)) return;
            SoundManager.Play(Sound.UiClick);
            ToggleHelp();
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
        else if (!IsModalOpen)
        {
            SoundManager.Play(Sound.UiClick);
            OpenModal(_pauseModal);
        }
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
            SoundManager.Play(Sound.UiBack);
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
        if (_sandboxCard != null) _sandboxCard.SetActive(visible);
        if (_warningCard != null && !visible) _warningCard.SetActive(false); // UpdateWarningCard shows it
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

    private static bool HasNetwork => BaseNode.AllNodes.Count > 0;
    private static bool IsCampaign => CampaignManager.Instance != null && CampaignManager.Instance.IsCampaign;

    /// <summary>Restarting from the pause menu loses the running game, so it asks first.</summary>
    private void AskRestart()
    {
        if (!HasNetwork) RestartScene();
        else if (IsCampaign)
            ConfirmDialog.Show(this, "Restart the level?", "The network you built in this level is lost. Your stars are kept.", "RESTART", RestartScene);
        else
            ConfirmDialog.Show(this, "Start over?", "The new game soon replaces this one's autosave. Save it to a slot first if you want to keep it.", "START OVER", RestartScene);
    }

    /// <summary>Only a campaign level is lost by leaving; the other modes save themselves.</summary>
    private void AskMainMenu()
    {
        if (!HasNetwork || !IsCampaign) GoToMainMenu();
        else ConfirmDialog.Show(this, "Leave the level?", "The network you built in this level is lost. Your stars are kept.", "LEAVE", GoToMainMenu);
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

        AddMenuButton(card, "RESUME", UIFactory.ButtonPrimary, () => CloseModal(_pauseModal), () => "Esc");
        AddMenuButton(card, "GUIDE", new Color(0.08f, 0.22f, 0.40f, 1f), () => ToggleHelp(), () => GameKeys.Label(GameAction.Help));
        AddMenuButton(card, "FINANCES & METRICS", new Color(0.08f, 0.22f, 0.40f, 1f), ToggleMetrics, () => GameKeys.Label(GameAction.Metrics));
        CampaignManager cmp = CampaignManager.Instance;
        if (cmp == null || !cmp.IsCampaign || cmp.CurrentLevel.EnableIncidents)
            AddMenuButton(card, "INCIDENT REPORT", new Color(0.08f, 0.22f, 0.40f, 1f), ToggleReport, () => GameKeys.Label(GameAction.Report));
        if (SaveSystem.Supports(CurrentMode))
            AddMenuButton(card, "SAVE / LOAD", new Color(0.08f, 0.22f, 0.40f, 1f), OpenSaves);
        AddMenuButton(card, "SETTINGS", new Color(0.08f, 0.22f, 0.40f, 1f), OpenSettings);
        AddMenuButton(card, "RESTART", new Color(0.16f, 0.20f, 0.30f, 1f), AskRestart);
        AddMenuButton(card, "MAIN MENU", new Color(0.30f, 0.10f, 0.14f, 1f), AskMainMenu);

        string leaving = IsCampaign ? "Leaving a level loses the network you built in it." : "The game saves itself when you leave.";
        ModalText(card, "Hint", leaving, 14f, TextAlignmentOptions.Center, UIFactory.TextDim);
    }

    /// <param name="key">The key that does the same during the game, shown at the right edge.</param>
    private void AddMenuButton(Transform card, string label, Color color, UnityEngine.Events.UnityAction action, System.Func<string> key = null)
    {
        Button b = UIFactory.CreateButton(card, label, label, color, action, 16f);
        b.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        if (key == null) return;
        TextMeshProUGUI hint = UIFactory.CreateText(b.transform, "Key", key(), 14f, TextAlignmentOptions.MidlineRight, UIFactory.TextMuted);
        UIFactory.Fill(hint.rectTransform, 0f, 0f, 16f, 0f);
        _menuKeyHints.Add((hint, key));
    }

    // ─────────────────────────────────────────────────
    //  Guide & Settings
    // ─────────────────────────────────────────────────

    private GameObject _settingsModal;
    private SettingsView _settings;

    private void CreateHelpModal(Transform root)
    {
        GuideView.Create(CreateModal(root, "HelpOverlay", 1280f, out _helpModal), CloseHelp);
    }

    private void CreateSettingsModal(Transform root)
    {
        RectTransform card = CreateModal(root, "Settings", 1120f, out _settingsModal);
        // It opens on top of the pause menu, which must not shine through.
        _settingsModal.GetComponent<Image>().color = new Color(UIFactory.Backdrop.r, UIFactory.Backdrop.g, UIFactory.Backdrop.b, 0.97f);
        _settings = SettingsView.Create(card, CloseSettings);
    }

    public void OpenSettings()
    {
        if (!IsEndScreenShown) OpenModal(_settingsModal);
    }

    private void CloseSettings() => CloseModal(_settingsModal); // the pause menu underneath stays open

    // ─────────────────────────────────────────────────
    //  Campaign Briefing
    // ─────────────────────────────────────────────────

    private void CreateBriefingModal(Transform root)
    {
        CampaignManager cm = CampaignManager.Instance;
        if (cm == null || !cm.IsCampaign) return;
        CampaignLevel lvl = cm.CurrentLevel;

        RectTransform card = CreateModal(root, "Briefing", 720f, out _briefingModal, new Color(UIFactory.Emerald.r, UIFactory.Emerald.g, UIFactory.Emerald.b, 0.55f));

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
                UIFactory.CreateButton(row, "Begin", "START TUTORIAL ►", UIFactory.ButtonTutorial, () => BeginMission(true), 17f).gameObject.AddComponent<DefaultFocus>();
            }
            else
            {
                UIFactory.CreateButton(row, "Replay", "REPLAY TUTORIAL", new Color(0.30f, 0.24f, 0.04f, 1f), () => BeginMission(true), 14f);
                UIFactory.CreateButton(row, "Begin", "BEGIN MISSION ►", UIFactory.ButtonPrimary, () => BeginMission(false), 17f).gameObject.AddComponent<DefaultFocus>();
            }
        }
        else
        {
            UIFactory.CreateButton(row, "Begin", "BEGIN MISSION ►", UIFactory.ButtonPrimary, () => BeginMission(false), 17f).gameObject.AddComponent<DefaultFocus>();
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
        RectTransform card = CreateModal(root, "GameOverModal", 760f, out _gameOverModal, new Color(UIFactory.Rose.r, UIFactory.Rose.g, UIFactory.Rose.b, 0.6f));

        _gameOverTitle = ModalText(card, "Title", "", 32f);
        _gameOverReason = ModalText(card, "Reason", "", 16f, TextAlignmentOptions.Center, new Color(0.99f, 0.65f, 0.65f));
        Divider(card);
        _gameOverStats = ModalText(card, "Stats", "", 15f, TextAlignmentOptions.TopLeft);
        _gameOverStats.lineSpacing = 12f;
        Spacer(card, 4f);

        RectTransform row = ModalButtonRow(card, 50f);
        _gameOverRetryBtn = UIFactory.CreateButton(row, "Retry", "TRY AGAIN", UIFactory.ButtonSelected, RestartScene, 16f);
        _gameOverReportBtn = UIFactory.CreateButton(row, "Report", "INCIDENT REPORT", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleReport, 16f);
        UIFactory.CreateButton(row, "OpenMetrics", "METRICS", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleMetrics, 16f);
        UIFactory.CreateButton(row, "Menu", "MAIN MENU", new Color(0.30f, 0.10f, 0.14f, 1f), GoToMainMenu, 16f);
    }

    public void ShowGameOverModal(string reason, float sessionTime, int successful, float goodput, float peakRps, float revenue)
    {
        ClearWorldInteraction();
        if (_gameOverModal == null) return;

        CloseAllModalsImmediate();
        SoundManager.Play(Sound.GameOver);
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
                sb.Append($"\n<color={UIFactory.HexBad}>Last breach:</color> <color={m}>{AttackTypeInfo.GetName(t.LastBreach)} at {t.LastBreachedNode}. {AttackTypeInfo.GetAdvice(t.LastBreach)}.</color>");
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
        sb.Append($"\n\n<color={UIFactory.HexAccent}><b>WHAT TO TRY</b></color>\n{GetRecoveryAdvice(t)}");
        _gameOverStats.text = sb.ToString();

        _gameOverModal.SetActive(true);
        _gameOverModal.transform.SetAsLastSibling();
        _modalChangedFrame = Time.frameCount;
    }

    /// <summary>A next step that fits the way the game was lost.</summary>
    private static string GetRecoveryAdvice(NetworkTelemetry t)
    {
        if (t == null) return "";
        CampaignManager cm = CampaignManager.Instance;
        // Attacks cost money and reputation too, so they are looked at first.
        bool tooManyBreaches = IsCampaign && cm.Breaches > cm.CurrentLevel.MaxAllowedBreaches;
        if (tooManyBreaches || (t.TotalBreaches >= 5 && t.TotalBreaches > t.TotalRequestsDropped))
            return "Put a Firewall right behind the Traffic Generator, so nothing can get around it." +
                   (cm == null || cm.IsNodeAllowed(11) ? " Add an Identity Provider against password guessing." : "");
        if (t.Budget <= t.BankruptcyThreshold)
            return "Every service costs upkeep. Start with a small network, add to it when the traffic grows, and sell what stands idle.";
        if (IsCampaign && t.Reputation > 5f)
            return "The time ran out. Build the whole path before you press START, then use the time for upgrades.";
        return "Look for the service whose bar fills up first. Upgrade it, or add a second one behind a Load Balancer.";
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
        UIFactory.CreateButton(row, "OpenMetrics", "METRICS", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleMetrics, 15f);
        _victoryNextBtn = UIFactory.CreateButton(row, "Next", "NEXT LEVEL ►", UIFactory.ButtonPrimary, () =>
        {
            Time.timeScale = 1f;
            if (CampaignManager.Instance != null) CampaignManager.Instance.StartNextLevel();
            else GoToMainMenu();
        }, 15f);
        _victoryNextBtn.gameObject.AddComponent<DefaultFocus>();
    }

    public void ShowVictoryModal(string title, int stars, int completed, float goodput, float time)
    {
        ClearWorldInteraction();
        if (_victoryModal == null) return;

        CloseAllModalsImmediate();
        SoundManager.Play(Sound.LevelWon);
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
        if (GameSettings.ReduceMotion)
        {
            UIFactory.SetStars(_victoryStars, earned);
            yield break;
        }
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
        if (_metricsModal != null) _metricsModal.SetActive(false);
        if (_savesModal != null) _savesModal.SetActive(false);
        _resumeOnClose = false;
    }
}

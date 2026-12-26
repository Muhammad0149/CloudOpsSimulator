using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Controls the Main Menu scene UI: mode selection (Campaign, Survival, Sandbox),
/// the campaign level select (driven by CampaignManager.Levels, with star ratings
/// and progressive unlocking), the settings and the guide.
/// The whole menu is rebuilt procedurally when the scene starts, so any UI baked
/// into the scene file is replaced by the current design.
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    [Header("UI References (Auto-Detected / Built if null)")]
    public Canvas MainCanvas;
    public TMP_Text TitleText;
    public TMP_FontAsset FontAsset;

    private GameObject _levelSelectModal;
    private GameObject _guideModal;
    private GameObject _savesModal;
    private GameObject _settingsModal;
    private SettingsView _settings;
    private TextMeshProUGUI _campaignProgressText;
    private RectTransform _root;
    private RectTransform _showcase;

    private static readonly string[] GeneratedRoots = { "MainMenuRoot", "LevelSelectModal", "GuideModal", "SavesModal", "SettingsModal" };

    private void Start()
    {
        Time.timeScale = 1f;
        EnsureCampaignManager();
        EnsureEventSystem();

        if (MainCanvas == null) MainCanvas = GetComponentInParent<Canvas>();
        if (MainCanvas == null) MainCanvas = FindAnyObjectByType<Canvas>();
        if (MainCanvas == null)
        {
            Debug.LogWarning("[MENU] No Canvas found for the main menu.");
            return;
        }

        InterfaceScale.Attach(MainCanvas);
        Rebuild();
        MenuNavigator.Create(MainCanvas, FrontWindow);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        FitShowcase();
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (ConfirmDialog.IsOpen)
            {
                ConfirmDialog.Current.Cancel();
                return;
            }
            if (_settings != null && _settings.HandleEscape()) return;
            ShowSettings(false);
            ShowLevelSelect(false);
            ShowGuide(false);
            CloseSaves();
        }
    }

    /// <summary>What the keyboard moves through: the window in front, or the menu itself.</summary>
    private Transform FrontWindow(out string escape)
    {
        escape = "cancel";
        if (ConfirmDialog.IsOpen) return ConfirmDialog.Current.transform;
        escape = "back";
        foreach (GameObject modal in new[] { _savesModal, _settingsModal, _guideModal, _levelSelectModal })
            if (modal != null && modal.activeSelf) return modal.transform;
        escape = null;
        return _root;
    }

    [ContextMenu("Rebuild UI")]
    public void ForceRebuild()
    {
        if (MainCanvas == null) MainCanvas = GetComponentInParent<Canvas>();
        if (MainCanvas != null) Rebuild();
    }

    private void Rebuild()
    {
        foreach (string rootName in GeneratedRoots)
        {
            Transform existing = MainCanvas.transform.Find(rootName);
            if (existing == null) continue;
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }
        BuildMainMenuUI(MainCanvas);
    }

    private static void EnsureEventSystem()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null && FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        }
    }

    private static void EnsureCampaignManager()
    {
        if (CampaignManager.Instance != null || !Application.isPlaying) return;
        if (FindAnyObjectByType<CampaignManager>() != null) return;

        GameObject cmObj = new GameObject("CampaignManager");
        CampaignManager cm = cmObj.AddComponent<CampaignManager>();
        CampaignLevel[] loadedLevels = Resources.FindObjectsOfTypeAll<CampaignLevel>();
        if (loadedLevels != null && loadedLevels.Length > 0)
        {
            cm.Levels.AddRange(loadedLevels);
            cm.Levels.Sort((a, b) => a.LevelNumber.CompareTo(b.LevelNumber));
        }
    }

    private TextMeshProUGUI Text(Transform parent, string name, string text, float size,
                                 TextAlignmentOptions align = TextAlignmentOptions.Center, Color? color = null)
    {
        TextMeshProUGUI t = UIFactory.CreateText(parent, name, text, size, align, color);
        if (FontAsset != null) t.font = FontAsset;
        return t;
    }

    // ─── Main Screen ─────────────────────────────────

    public void BuildMainMenuUI(Canvas canvas)
    {
        RectTransform root = UIFactory.CreateRect("MainMenuRoot", canvas.transform);
        UIFactory.Fill(root);
        _root = root;

        // Background + soft accent glows
        Image bg = UIFactory.CreatePanel(root, "MenuBackground", new Color(0.012f, 0.022f, 0.048f, 1f), false, true);
        UIFactory.Fill(bg.rectTransform);
        AddGlow(root, new Vector2(0.18f, 0.75f), 1100f, new Color(0.22f, 0.74f, 0.97f, 0.10f));
        AddGlow(root, new Vector2(0.85f, 0.20f), 1200f, new Color(0.06f, 0.73f, 0.51f, 0.08f));
        AddGlow(root, new Vector2(0.75f, 0.85f), 700f, new Color(0.66f, 0.33f, 0.97f, 0.06f));

        // Right side: a small network with live traffic
        BuildShowcase(root);

        // Left column: title + buttons
        RectTransform column = UIFactory.CreateRect("Column", root);
        UIFactory.Place(column, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, 0f), new Vector2(700f, 900f));

        TextMeshProUGUI title = Text(column, "Title",
            $"<color=#F1F5F9><b>CLOUD</b></color><color={UIFactory.HexAccent}><b>OPS</b></color>", 104f, TextAlignmentOptions.TopLeft);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(-4f, 0f), new Vector2(0f, 130f));
        if (TitleText == null) TitleText = title;

        TextMeshProUGUI sub = Text(column, "Subtitle",
            "Build a cloud network, keep it running, keep attackers out.",
            21f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(2f, -136f), new Vector2(0f, 34f));

        VerticalLayoutGroup vlg = UIFactory.CreateColumn(column, "ButtonStack", 14f);
        RectTransform stack = (RectTransform)vlg.transform;
        UIFactory.Place(stack, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -218f), new Vector2(580f, 640f));

        CampaignManager cm = CampaignManager.Instance;
        int levelCount = cm != null ? cm.Levels.Count : 0;
        int stars = cm != null ? cm.TotalStars : 0;

        Button campaign = CreateModeButton(stack, "Btn_Campaign", "Campaign",
            "Learn step by step in guided levels.", UIFactory.Accent, 112f, () => ShowLevelSelect(true));
        _campaignProgressText = Text(campaign.transform, "Progress", $"<color={UIFactory.HexGold}><b>{stars} / {levelCount * 3}</b></color>", 20f, TextAlignmentOptions.MidlineRight);
        UIFactory.Place(_campaignProgressText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(120f, 0f));
        Image starIcon = UIFactory.CreateDot(campaign.transform, "StarIcon", UIFactory.Gold, 26f);
        starIcon.sprite = UIFactory.StarSprite;
        UIFactory.Place(starIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(26f, 26f));

        CreateModeButton(stack, "Btn_Survival", "Survival",
            "Traffic grows and things break. How long can you last?", UIFactory.Emerald, 100f, () => OpenMode(GameMode.Survival));
        CreateModeButton(stack, "Btn_Sandbox", "Sandbox",
            "Set the traffic, attacks and rules yourself. No way to lose.", UIFactory.Amber, 100f, () => OpenMode(GameMode.Sandbox));

        RectTransform row = UIFactory.CreateRow(stack, "SmallButtons", 64f, 14f);
        Color small = new Color(0.10f, 0.14f, 0.24f);
        UIFactory.EqualColumn(UIFactory.CreateButton(row, "Btn_Guide", "GUIDE", small, () => ShowGuide(true), 18f));
        UIFactory.EqualColumn(UIFactory.CreateButton(row, "Btn_Settings", "SETTINGS", small, () => ShowSettings(true), 18f));
        UIFactory.EqualColumn(UIFactory.CreateButton(row, "Btn_Quit", "QUIT", new Color(0.24f, 0.09f, 0.13f), AskQuit, 18f));

        TextMeshProUGUI footer = Text(root, "Footer",
            $"<color={UIFactory.HexDim}>CloudOps Simulator  ·  Final Year Project</color>", 15f, TextAlignmentOptions.BottomLeft);
        UIFactory.Place(footer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(142f, 24f), new Vector2(-200f, 24f));

        BuildLevelSelectModal(canvas);
    }

    private static void AddGlow(Transform parent, Vector2 anchor, float size, Color color)
    {
        Image g = UIFactory.CreatePanel(parent, "Glow", color, false, false);
        g.sprite = UIFactory.SoftGlowSprite;
        UIFactory.Place(g.rectTransform, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
    }

    /// <summary>Dark button with a coloured edge, a large title and one line of explanation.</summary>
    private Button CreateModeButton(Transform parent, string objName, string title, string description, Color accent,
                                    float height, UnityEngine.Events.UnityAction action)
    {
        Button btn = UIFactory.CreateButton(parent, objName, "", Color.Lerp(new Color(0.05f, 0.075f, 0.135f), accent, 0.14f), action, 28f);
        btn.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        Image edge = UIFactory.CreatePanel(btn.transform, "Edge", accent, true, false);
        edge.sprite = UIFactory.RoundedSmallSprite;
        UIFactory.Place(edge.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, -28f));

        TextMeshProUGUI label = UIFactory.GetLabel(btn);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.lineSpacing = 6f;
        label.text = $"<b>{title}</b>\n<size=17><color=#CBD5E1>{description}</color></size>";
        UIFactory.Fill(label.rectTransform, 34f, 0f, 16f, 0f);
        return btn;
    }

    /// <summary>A running example network with the request types underneath.</summary>
    private void BuildShowcase(Transform root)
    {
        RectTransform area = UIFactory.CreateRect("Showcase", root);
        _showcase = area;
        UIFactory.Place(area, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90f, 10f), new Vector2(980f, 640f));
        NetworkDiagram diagram = NetworkDiagram.Create(area, ServiceCatalog.TitleScreen, new Vector2(980f, 480f), 1.12f, 16);
        ((RectTransform)diagram.transform).anchoredPosition = new Vector2(0f, 60f);

        var sb = new System.Text.StringBuilder();
        foreach (RequestType t in RequestTypeInfo.All)
            sb.Append($"{RequestTypeInfo.GetTag(t)} {(t == RequestType.Malicious ? "Attack" : t.ToString())}     ");
        TextMeshProUGUI legend = Text(area, "Legend", sb.ToString().TrimEnd(), 17f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        UIFactory.Place(legend.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(0f, 30f));
    }

    /// <summary>Shrinks the example network when the buttons on the left leave less room for it.</summary>
    private void FitShowcase()
    {
        if (_showcase == null) return;
        float free = ((RectTransform)MainCanvas.transform).rect.width - 860f; // buttons, margins and a gap
        _showcase.localScale = Vector3.one * Mathf.Clamp(free / _showcase.rect.width, 0.6f, 1f);
    }

    private void AskQuit() => ConfirmDialog.Show(this, "Quit the game?",
        "Your stars, saved games and settings are already stored.", "QUIT", QuitGame, "STAY");

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ─── Level Select ────────────────────────────────

    private RectTransform CreateModalCard(Canvas canvas, string name, float width, out GameObject modal)
    {
        Image backdrop = UIFactory.CreatePanel(canvas.transform, name, UIFactory.Backdrop, false, true);
        UIFactory.Fill(backdrop.rectTransform);
        modal = backdrop.gameObject;

        Image card = UIFactory.CreatePanel(backdrop.transform, "Card", new Color(UIFactory.Panel.r, UIFactory.Panel.g, UIFactory.Panel.b, 1f));
        UIFactory.AddOutline(card, new Color(0.22f, 0.74f, 0.97f, 0.5f), 1.5f);
        UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 100f));
        VerticalLayoutGroup v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(36, 36, 30, 30);
        v.spacing = 18f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return card.rectTransform;
    }

    private void BuildLevelSelectModal(Canvas canvas)
    {
        RectTransform card = CreateModalCard(canvas, "LevelSelectModal", 1320f, out _levelSelectModal);
        CampaignManager cm = CampaignManager.Instance;
        List<CampaignLevel> levels = cm != null ? cm.Levels : new List<CampaignLevel>();

        Text(card, "Header", "<b>CAMPAIGN</b>", 30f);
        Text(card, "Sub", "Each scenario introduces a real-world cloud pattern. Clear a level to unlock the next.", 15f, TextAlignmentOptions.Center, UIFactory.TextMuted);

        RectTransform grid = UIFactory.CreateRect("LevelGrid", card);
        VerticalLayoutGroup rows = grid.gameObject.AddComponent<VerticalLayoutGroup>();
        rows.spacing = 16f;
        rows.childControlWidth = true;
        rows.childControlHeight = true;
        rows.childForceExpandWidth = true;
        rows.childForceExpandHeight = false;

        if (levels.Count == 0)
        {
            Text(grid, "Empty", "No campaign levels are assigned to the CampaignManager.", 16f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        }

        const int perRow = 3;
        RectTransform line = null;
        for (int i = 0; i < levels.Count; i++)
        {
            if (i % perRow == 0) line = CreateLevelRow(grid);
            CreateLevelCard(line, levels[i], i, cm);
        }
        // Keep the cards of a half-empty last row the same width as the others.
        for (int i = levels.Count; i > 0 && i % perRow != 0; i++)
            UIFactory.EqualColumn(UIFactory.CreatePanel(line, "Empty", Color.clear, false, false));

        RectTransform row = UIFactory.CreateRect("Buttons", card);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        Button back = UIFactory.CreateButton(row, "CloseBtn", "BACK", new Color(0.16f, 0.20f, 0.30f), () => ShowLevelSelect(false), 15f);
        UIFactory.Place((RectTransform)back.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 44f));

        _levelSelectModal.SetActive(false);
    }

    private static RectTransform CreateLevelRow(Transform grid)
    {
        RectTransform row = UIFactory.CreateRect("Row", grid);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 316f;
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 16f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        return row;
    }

    private void CreateLevelCard(Transform parent, CampaignLevel level, int index, CampaignManager cm)
    {
        bool unlocked = cm == null || cm.IsLevelUnlocked(index);
        int stars = cm != null ? cm.GetLevelStars(level.LevelNumber) : 0;

        Image card = UIFactory.CreatePanel(parent, $"Card_{level.LevelNumber}", unlocked ? UIFactory.PanelRaised : new Color(0.03f, 0.045f, 0.08f, 0.95f));
        UIFactory.EqualColumn(card); // same width for every card regardless of text length
        UIFactory.AddOutline(card, unlocked ? new Color(0.16f, 0.24f, 0.38f, 1f) : new Color(0.10f, 0.13f, 0.20f, 1f));
        VerticalLayoutGroup v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(20, 20, 14, 16);
        v.spacing = 8f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        string numHex = unlocked ? UIFactory.HexAccent : UIFactory.HexDim;
        // Level number on the left, stars on the right.
        RectTransform starRow = UIFactory.CreateRect("StarsRow", card.transform);
        starRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        TextMeshProUGUI number = Text(starRow, "Number", $"<color={numHex}><b>LEVEL {level.LevelNumber}</b></color>", 14f, TextAlignmentOptions.MidlineLeft);
        UIFactory.Fill(number.rectTransform);
        Image[] starImgs = UIFactory.CreateStarRow(starRow, "Stars", 24f, 6f);
        RectTransform srt = (RectTransform)starImgs[0].transform.parent;
        srt.anchorMin = new Vector2(1f, 0f);
        srt.anchorMax = new Vector2(1f, 1f);
        srt.pivot = new Vector2(1f, 0.5f);
        srt.sizeDelta = new Vector2(100f, 0f);
        srt.anchoredPosition = Vector2.zero;
        srt.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        UIFactory.SetStars(starImgs, stars);

        Text(card.transform, "Title", $"<b>{level.LevelTitle}</b>", 21f, TextAlignmentOptions.TopLeft, unlocked ? UIFactory.TextPrimary : UIFactory.TextDim);

        TextMeshProUGUI desc = Text(card.transform, "Desc", unlocked ? level.Description : $"Clear Level {level.LevelNumber - 1} to unlock this scenario.",
                                    14.5f, TextAlignmentOptions.TopLeft, unlocked ? UIFactory.TextMuted : UIFactory.TextDim);
        desc.lineSpacing = 6f;
        desc.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

        if (unlocked)
        {
            string facts = $"<color={UIFactory.HexDim}>Budget</color> ${level.StartingBudget:N0}   <color={UIFactory.HexDim}>Goal</color> {level.TargetSuccessfulRequests} served";
            if (level.RequiredIncidents > 0) facts += $"   <color={UIFactory.HexWarn}>Incidents</color>";
            if (level.MaliciousChance > 0f) facts += $"   <color={UIFactory.HexBad}>Attacks</color>";
            Text(card.transform, "Facts", facts, 13f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        }

        string label = !unlocked ? "LOCKED" : stars > 0 ? "REPLAY" : "PLAY ►";
        Color color = !unlocked ? new Color(0.12f, 0.14f, 0.20f) : stars > 0 ? new Color(0.08f, 0.26f, 0.45f) : UIFactory.ButtonPrimary;
        Button play = UIFactory.CreateButton(card.transform, "PlayBtn", label, color, () =>
        {
            ShowLevelSelect(false);
            CampaignManager.Instance?.StartLevel(index);
        }, 15f);
        play.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
        play.interactable = unlocked;
    }

    // ─── Saved Games ─────────────────────────────────

    /// <summary>Starts a mode, or shows its saved games first when there are any.</summary>
    public void OpenMode(GameMode mode)
    {
        if (!SaveSystem.HasAny(mode))
        {
            StartNewGame(mode);
            return;
        }

        CloseSaves();
        RectTransform card = CreateModalCard(MainCanvas, "SavesModal", 860f, out _savesModal);
        Text(card, "Header", $"<b>{mode.ToString().ToUpperInvariant()}</b>", 30f);
        Text(card, "Sub", "Continue a saved game or start a new one. A new game replaces the autosave.", 15f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        new SaveListView(card, mode, false);

        RectTransform row = UIFactory.CreateRect("Buttons", card);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UIFactory.CreateButton(row, "Back", "BACK", new Color(0.16f, 0.20f, 0.30f), CloseSaves, 15f);
        UIFactory.CreateButton(row, "New", "NEW GAME ►", UIFactory.ButtonPrimary, () => AskNewGame(mode), 16f);
    }

    private void AskNewGame(GameMode mode)
    {
        SaveGame autosave = SaveSystem.Read(mode, SaveSystem.AutoSlot, out _);
        if (autosave == null)
        {
            StartNewGame(mode); // nothing can be lost
            return;
        }
        ConfirmDialog.Show(this, "Start a new game?",
            $"It will replace the autosave:\n<color={UIFactory.HexText}>{SaveSystem.Describe(autosave)}</color>\nGames in slots 1 to {SaveSystem.ManualSlots} are kept.",
            "NEW GAME", () => StartNewGame(mode));
    }

    private static void StartNewGame(GameMode mode)
    {
        if (mode == GameMode.Sandbox) CampaignManager.Instance?.StartSandboxMode();
        else CampaignManager.Instance?.StartSurvivalMode();
    }

    private void CloseSaves()
    {
        if (_savesModal == null) return;
        SoundManager.Play(Sound.UiBack);
        Destroy(_savesModal);
        _savesModal = null;
    }

    // ─── Guide & Settings ────────────────────────────

    public void ShowLevelSelect(bool show)
    {
        if (_levelSelectModal == null) return;
        if (!show && _levelSelectModal.activeSelf) SoundManager.Play(Sound.UiBack);
        _levelSelectModal.SetActive(show);
        if (show) _levelSelectModal.transform.SetAsLastSibling();
    }

    public void ShowGuide(bool show)
    {
        if (!show && _guideModal != null) SoundManager.Play(Sound.UiBack);
        if (_guideModal != null) Destroy(_guideModal);
        _guideModal = null;
        if (!show) return;
        GuideView.Create(CreateModalCard(MainCanvas, "GuideModal", 1280f, out _guideModal), () => ShowGuide(false));
    }

    public void ShowSettings(bool show)
    {
        if (!show && _settingsModal != null) SoundManager.Play(Sound.UiBack);
        if (_settingsModal != null) Destroy(_settingsModal);
        _settingsModal = null;
        _settings = null;
        if (!show) return;
        _settings = SettingsView.Create(CreateModalCard(MainCanvas, "SettingsModal", 1120f, out _settingsModal), () => ShowSettings(false));
    }
}

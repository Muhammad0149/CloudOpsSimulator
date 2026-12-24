using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Controls the Main Menu scene UI: mode selection (Campaign, Survival, Sandbox),
/// the campaign level select (driven by CampaignManager.Levels, with star ratings
/// and progressive unlocking) and the architecture guide.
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
    private TextMeshProUGUI _campaignProgressText;

    private static readonly string[] GeneratedRoots = { "MainMenuRoot", "LevelSelectModal", "GuideModal", "SavesModal" };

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

        ConfigureScaler(MainCanvas);
        Rebuild();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            ShowLevelSelect(false);
            ShowGuide(false);
            CloseSaves();
        }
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

    private static void ConfigureScaler(Canvas canvas)
    {
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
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

        // Background + soft accent glows
        Image bg = UIFactory.CreatePanel(root, "MenuBackground", new Color(0.012f, 0.022f, 0.048f, 1f), false, true);
        UIFactory.Fill(bg.rectTransform);
        AddGlow(root, new Vector2(0.18f, 0.75f), 1100f, new Color(0.22f, 0.74f, 0.97f, 0.10f));
        AddGlow(root, new Vector2(0.85f, 0.20f), 1200f, new Color(0.06f, 0.73f, 0.51f, 0.08f));
        AddGlow(root, new Vector2(0.75f, 0.85f), 700f, new Color(0.66f, 0.33f, 0.97f, 0.06f));

        // Left column: title + buttons
        RectTransform column = UIFactory.CreateRect("Column", root);
        UIFactory.Place(column, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(160f, 0f), new Vector2(640f, 860f));

        TextMeshProUGUI kicker = Text(column, "Kicker", $"<color={UIFactory.HexAccent}><b>DISTRIBUTED SYSTEMS SIMULATOR</b></color>", 16f, TextAlignmentOptions.TopLeft);
        kicker.characterSpacing = 6f;
        UIFactory.Place(kicker.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(4f, -40f), new Vector2(0f, 30f));

        TextMeshProUGUI title = Text(column, "Title",
            $"<color=#F1F5F9><b>CLOUD</b></color><color={UIFactory.HexAccent}><b>OPS</b></color>", 100f, TextAlignmentOptions.TopLeft);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -70f), new Vector2(0f, 130f));
        if (TitleText == null) TitleText = title;

        TextMeshProUGUI sub = Text(column, "Subtitle",
            "Design, scale and defend a cloud architecture under live traffic.\nEvery request has a deadline. Every server costs money.",
            19f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        sub.lineSpacing = 10f;
        UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(4f, -210f), new Vector2(0f, 70f));

        RectTransform stack = UIFactory.CreateRect("ButtonStack", column);
        UIFactory.Place(stack, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -320f), new Vector2(460f, 480f));
        VerticalLayoutGroup vlg = stack.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CampaignManager cm = CampaignManager.Instance;
        int levelCount = cm != null ? cm.Levels.Count : 0;
        int stars = cm != null ? cm.TotalStars : 0;

        Button campaign = CreateModeButton(stack, "Btn_Campaign", "► CAMPAIGN",
            "Guided scenarios that teach one cloud pattern at a time.", new Color(0.07f, 0.34f, 0.60f), () => ShowLevelSelect(true), true);
        _campaignProgressText = Text(campaign.transform, "Progress", $"<color={UIFactory.HexGold}>{stars} / {levelCount * 3}</color>", 15f, TextAlignmentOptions.MidlineRight);
        UIFactory.Place(_campaignProgressText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-48f, 0f), new Vector2(120f, 0f));
        Image starIcon = UIFactory.CreateDot(campaign.transform, "StarIcon", UIFactory.Gold, 20f);
        starIcon.sprite = UIFactory.StarSprite;
        UIFactory.Place(starIcon.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(20f, 20f));

        CreateModeButton(stack, "Btn_Survival", "SURVIVAL",
            "Escalating waves and random incidents. How long can your network hold?", new Color(0.05f, 0.40f, 0.29f), () => OpenMode(GameMode.Survival), false);
        CreateModeButton(stack, "Btn_Sandbox", "SANDBOX",
            "Unlimited budget, no defeat. Build anything, then break it on purpose.", new Color(0.40f, 0.24f, 0.08f), () => OpenMode(GameMode.Sandbox), false);
        CreateModeButton(stack, "Btn_Guide", "ARCHITECTURE GUIDE",
            "Controls, request types and which service handles what.", new Color(0.14f, 0.18f, 0.28f), () => ShowGuide(true), false);

        Button quit = UIFactory.CreateButton(stack, "Btn_Quit", "QUIT", new Color(0.30f, 0.08f, 0.12f), QuitGame, 15f);
        quit.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

        // Right side: request type legend card
        BuildFeatureCard(root);

        TextMeshProUGUI footer = Text(root, "Footer",
            $"<color={UIFactory.HexDim}>CloudOps Simulator  ·  Final Year Project  ·  Esc closes dialogs</color>", 13f, TextAlignmentOptions.BottomLeft);
        UIFactory.Place(footer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(164f, 24f), new Vector2(-200f, 24f));

        BuildLevelSelectModal(canvas);
        BuildGuideModal(canvas);
    }

    private static void AddGlow(Transform parent, Vector2 anchor, float size, Color color)
    {
        Image g = UIFactory.CreatePanel(parent, "Glow", color, false, false);
        g.sprite = UIFactory.SoftGlowSprite;
        UIFactory.Place(g.rectTransform, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
    }

    private Button CreateModeButton(Transform parent, string objName, string title, string description, Color color,
                                    UnityEngine.Events.UnityAction action, bool primary)
    {
        Button btn = UIFactory.CreateButton(parent, objName, "", color, action, 15f);
        btn.gameObject.AddComponent<LayoutElement>().preferredHeight = primary ? 84f : 74f;

        TextMeshProUGUI label = UIFactory.GetLabel(btn);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.fontSize = primary ? 24f : 20f;
        label.lineSpacing = 4f;
        label.text = $"<b>{title}</b>\n<size=60%><color=#CBD5E1>{description}</color></size>";
        UIFactory.Fill(label.rectTransform, 22f, 0f, 150f, 0f);
        return btn;
    }

    private void BuildFeatureCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "FeatureCard", new Color(0.03f, 0.05f, 0.10f, 0.85f));
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        UIFactory.Place(card.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-160f, -10f), new Vector2(560f, 10f));
        VerticalLayoutGroup v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(28, 28, 24, 26);
        v.spacing = 12f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Text(card.transform, "Header", $"<color={UIFactory.HexAccent}><b>THE TRAFFIC YOU'LL SERVE</b></color>", 16f, TextAlignmentOptions.TopLeft);

        var sb = new System.Text.StringBuilder();
        foreach (RequestType t in RequestTypeInfo.All)
        {
            string reward = t == RequestType.Malicious ? $"<color={UIFactory.HexBad}>block it</color>" : $"<color={UIFactory.HexGold}>${RequestTypeInfo.GetReward(t):0.00}</color>";
            sb.Append($"{RequestTypeInfo.GetTag(t)}  <b>{t}</b>  {reward}\n<size=85%><color={UIFactory.HexMuted}>     {RequestTypeInfo.GetDestinationHint(t)}</color></size>\n");
        }
        TextMeshProUGUI list = Text(card.transform, "Types", sb.ToString().TrimEnd(), 17f, TextAlignmentOptions.TopLeft, UIFactory.TextPrimary);
        list.lineSpacing = 6f;
    }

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

        Image card = UIFactory.CreatePanel(backdrop.transform, "Card", UIFactory.Panel);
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
        Color color = !unlocked ? new Color(0.12f, 0.14f, 0.20f) : stars > 0 ? new Color(0.08f, 0.26f, 0.45f) : new Color(0.05f, 0.45f, 0.30f);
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
        UIFactory.CreateButton(row, "New", "NEW GAME ►", new Color(0.05f, 0.45f, 0.30f), () => StartNewGame(mode), 16f);
    }

    private static void StartNewGame(GameMode mode)
    {
        if (mode == GameMode.Sandbox) CampaignManager.Instance?.StartSandboxMode();
        else CampaignManager.Instance?.StartSurvivalMode();
    }

    private void CloseSaves()
    {
        if (_savesModal != null) Destroy(_savesModal);
        _savesModal = null;
    }

    // ─── Guide ───────────────────────────────────────

    private void BuildGuideModal(Canvas canvas)
    {
        RectTransform card = CreateModalCard(canvas, "GuideModal", 1100f, out _guideModal);

        Text(card, "Header", "<b>ARCHITECTURE GUIDE</b>", 30f);

        RectTransform cols = UIFactory.CreateRect("Columns", card);
        HorizontalLayoutGroup h = cols.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 40f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = false;

        string a = UIFactory.HexAccent, m = UIFactory.HexMuted;
        string controls =
            $"<color={a}><b>CONTROLS</b></color>\n" +
            $"<color={m}>WASD / arrows</color>  pan camera (Shift = faster)\n" +
            $"<color={m}>Mouse wheel</color>  zoom   <color={m}>F</color>  frame all nodes\n" +
            $"<color={m}>1–0, Y–K or the dock</color>  arm a service\n" +
            $"<color={m}>Left-click grid</color>  place it (Shift keeps it armed)\n" +
            $"<color={m}>Click node, then node</color>  wire a connection\n" +
            $"<color={m}>Drag node → node</color>  wire a connection\n" +
            $"<color={m}>Right-click node</color>  upgrade / unwire / sell\n" +
            $"<color={m}>Ctrl+Z</color>  undo   <color={m}>Del</color>  sell selected\n" +
            $"<color={m}>Space</color>  pause   <color={m}>+ / −</color>  speed   <color={m}>H</color>  help\n\n" +
            $"<color={a}><b>RULES OF THUMB</b></color>\n" +
            $"• Put a Firewall or Identity Provider between the internet and your servers.\n" +
            $"• Compute does not store data — wire it to a Database or Storage.\n" +
            $"• Caches and CDNs answer most requests instantly and cheaply.\n" +
            $"• Queues absorb bursts; Dead-Letter Queues rescue requests that would be dropped.";

        var sb = new System.Text.StringBuilder();
        sb.Append($"<color={a}><b>REQUEST TYPES</b></color>\n");
        foreach (RequestType t in RequestTypeInfo.All)
        {
            sb.Append($"{RequestTypeInfo.GetTag(t)} <b>{t}</b>  <color={UIFactory.HexDim}>{RequestTypeInfo.GetDeadline(t):0}s SLO</color>\n");
            sb.Append($"<size=88%><color={m}>    {RequestTypeInfo.GetDestinationHint(t)}</color></size>\n");
        }

        TextMeshProUGUI left = Text(cols, "Controls", controls, 15f, TextAlignmentOptions.TopLeft);
        left.lineSpacing = 10f;
        TextMeshProUGUI right = Text(cols, "Types", sb.ToString().TrimEnd(), 15f, TextAlignmentOptions.TopLeft);
        right.lineSpacing = 8f;
        UIFactory.EqualColumn(left);
        UIFactory.EqualColumn(right);

        RectTransform row = UIFactory.CreateRect("Buttons", card);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        Button close = UIFactory.CreateButton(row, "CloseBtn", "CLOSE", new Color(0.16f, 0.20f, 0.30f), () => ShowGuide(false), 15f);
        UIFactory.Place((RectTransform)close.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 44f));

        _guideModal.SetActive(false);
    }

    public void ShowLevelSelect(bool show)
    {
        if (_levelSelectModal == null) return;
        _levelSelectModal.SetActive(show);
        if (show) _levelSelectModal.transform.SetAsLastSibling();
    }

    public void ShowGuide(bool show)
    {
        if (_guideModal == null) return;
        _guideModal.SetActive(show);
        if (show) _guideModal.transform.SetAsLastSibling();
    }
}

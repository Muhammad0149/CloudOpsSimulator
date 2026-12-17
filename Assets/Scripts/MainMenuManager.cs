using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controls the Main Menu scene UI: Mode selection (Campaign, Survival, Sandbox),
/// Campaign Level selection modal with persistent star ratings, and the Architecture Guide.
/// Supports both pre-built scene UI and procedural generation on Awake/Start.
/// </summary>
[ExecuteAlways]
public class MainMenuManager : MonoBehaviour
{
    [Header("UI References (Auto-Detected / Built if null)")]
    public Canvas MainCanvas;
    public TMP_Text TitleText;
    public TMP_FontAsset FontAsset;

    private GameObject _levelSelectModal;
    private GameObject _guideModal;
    private TMP_FontAsset _defaultFont;
    private bool _isInitialized = false;

    private void Awake()
    {
        Initialize();
    }

    private void Start()
    {
        Initialize();
    }

    [ContextMenu("Rebuild UI")]
    public void ForceRebuild()
    {
        _isInitialized = false;
        if (MainCanvas == null) MainCanvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();
        if (MainCanvas != null)
        {
            Transform existingRoot = MainCanvas.transform.Find("MainMenuRoot");
            if (existingRoot != null) DestroyImmediate(existingRoot.gameObject);

            Transform existingLvl = MainCanvas.transform.Find("LevelSelectModal");
            if (existingLvl != null) DestroyImmediate(existingLvl.gameObject);

            Transform existingGde = MainCanvas.transform.Find("GuideModal");
            if (existingGde != null) DestroyImmediate(existingGde.gameObject);

            BuildMainMenuUI(MainCanvas);
        }
    }

    private void Initialize()
    {
        if (_isInitialized) return;

        // 1. Resolve Font Asset
        if (FontAsset != null)
        {
            _defaultFont = FontAsset;
        }
        else
        {
            _defaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (_defaultFont == null && TMP_Settings.defaultFontAsset != null)
            {
                _defaultFont = TMP_Settings.defaultFontAsset;
            }
        }

        // 2. Ensure persistent CampaignManager exists in scene
        if (CampaignManager.Instance == null && Application.isPlaying)
        {
            CampaignManager cmInScene = FindAnyObjectByType<CampaignManager>();
            if (cmInScene == null)
            {
                GameObject cmObj = new GameObject("CampaignManager");
                CampaignManager cm = cmObj.AddComponent<CampaignManager>();

                CampaignLevel[] loadedLevels = Resources.FindObjectsOfTypeAll<CampaignLevel>();
                if (loadedLevels != null && loadedLevels.Length > 0)
                {
                    cm.Levels.AddRange(loadedLevels);
                    cm.Levels.Sort((a, b) => a.LevelNumber.CompareTo(b.LevelNumber));
                }
            }
        }

        // 3. Resolve Canvas
        if (MainCanvas == null)
        {
            MainCanvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>();
        }

        if (MainCanvas == null)
        {
            MainCanvas = FindAnyObjectByType<Canvas>();
        }

        if (MainCanvas != null)
        {
            Transform existingRoot = MainCanvas.transform.Find("MainMenuRoot");
            if (existingRoot != null)
            {
                if (Application.isPlaying)
                {
                    WireExistingUI(MainCanvas);
                }
            }
            else
            {
                BuildMainMenuUI(MainCanvas);
            }
            _isInitialized = true;
        }
        else
        {
            Debug.LogWarning("[MainMenuManager] Waiting for Canvas to initialize UI.");
        }
    }

    /// <summary>
    /// If UI GameObjects are pre-baked into the scene, wires up their button listeners and modal references.
    /// </summary>
    private void WireExistingUI(Canvas canvas)
    {
        Transform root = canvas.transform.Find("MainMenuRoot");
        if (root == null) return;

        // Wire button stack
        Transform stack = root.Find("ButtonStack");
        if (stack != null)
        {
            WireButton(stack, "Btn_Campaign", () => ShowLevelSelect(true));
            WireButton(stack, "Btn_Survival", () => CampaignManager.Instance?.StartSurvivalMode());
            WireButton(stack, "Btn_Sandbox", () => CampaignManager.Instance?.StartSandboxMode());
            WireButton(stack, "Btn_Guide", () => ShowGuide(true));
            WireButton(stack, "Btn_Quit", () => Application.Quit());
        }

        // Locate or build modals
        Transform lvlModal = canvas.transform.Find("LevelSelectModal");
        if (lvlModal != null)
        {
            _levelSelectModal = lvlModal.gameObject;
            _levelSelectModal.SetActive(false);
            WireLevelSelectModal();
        }
        else
        {
            BuildLevelSelectModal(canvas);
        }

        Transform gdeModal = canvas.transform.Find("GuideModal");
        if (gdeModal != null)
        {
            _guideModal = gdeModal.gameObject;
            _guideModal.SetActive(false);
            WireGuideModal();
        }
        else
        {
            BuildGuideModal(canvas);
        }

        Debug.Log("[MainMenuManager] Successfully wired existing Main Menu UI in scene.");
    }

    private void WireButton(Transform parent, string name, UnityEngine.Events.UnityAction action)
    {
        Transform child = parent.Find(name);
        if (child != null && child.TryGetComponent<Button>(out var btn))
        {
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }

    private void WireLevelSelectModal()
    {
        if (_levelSelectModal == null) return;

        // Close button
        Transform closeBtn = _levelSelectModal.transform.Find("CloseBtn");
        if (closeBtn != null && closeBtn.TryGetComponent<Button>(out var cBtn))
        {
            cBtn.onClick.RemoveAllListeners();
            cBtn.onClick.AddListener(() => ShowLevelSelect(false));
        }

        // Level grid play buttons
        Transform grid = _levelSelectModal.transform.Find("LevelGrid");
        if (grid != null)
        {
            for (int i = 0; i < grid.childCount; i++)
            {
                Transform card = grid.GetChild(i);
                int levelIdx = i;
                Transform playBtn = card.Find("PlayBtn");
                if (playBtn != null && playBtn.TryGetComponent<Button>(out var pBtn))
                {
                    pBtn.onClick.RemoveAllListeners();
                    pBtn.onClick.AddListener(() =>
                    {
                        ShowLevelSelect(false);
                        CampaignManager.Instance?.StartLevel(levelIdx);
                    });
                }

                // Update stars text dynamically from PlayerPrefs
                Transform starsObj = card.Find("Stars");
                if (starsObj != null && starsObj.TryGetComponent<TextMeshProUGUI>(out var sTxt))
                {
                    int stars = CampaignManager.Instance != null ? CampaignManager.Instance.GetLevelStars(i + 1) : 0;
                    string starsStr = "";
                    for (int s = 0; s < 3; s++)
                        starsStr += s < stars ? "<color=#FACC15>★</color> " : "<color=#475569>☆</color> ";
                    sTxt.text = starsStr.TrimEnd();
                }
            }
        }
    }

    private void WireGuideModal()
    {
        if (_guideModal == null) return;
        Transform closeBtn = _guideModal.transform.Find("CloseBtn");
        if (closeBtn != null && closeBtn.TryGetComponent<Button>(out var cBtn))
        {
            cBtn.onClick.RemoveAllListeners();
            cBtn.onClick.AddListener(() => ShowGuide(false));
        }
    }

    // ─── Procedural UI Builder ────────────────────────

    public void BuildMainMenuUI(Canvas canvas)
    {
        // 1. Root Container
        GameObject root = new GameObject("MainMenuRoot", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.sizeDelta = Vector2.zero;

        // Background dark gradient / panel
        GameObject bgObj = new GameObject("MenuBackground", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.sizeDelta = Vector2.zero;
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.015f, 0.03f, 0.06f, 0.98f);

        // 2. Title & Subtitle Card
        GameObject titleObj = new GameObject("TitleCard", typeof(RectTransform));
        titleObj.transform.SetParent(root.transform, false);
        RectTransform titleRt = titleObj.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 0.78f);
        titleRt.anchorMax = new Vector2(0.5f, 0.78f);
        titleRt.pivot = new Vector2(0.5f, 0.5f);
        titleRt.sizeDelta = new Vector2(920f, 150f);

        TextMeshProUGUI title = titleObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) title.font = _defaultFont;
        title.alignment = TextAlignmentOptions.Center;
        title.fontSize = 42f;
        title.richText = true;
        title.text = "<color=#38BDF8>🛡️ <b>CLOUDOPS DEFENDER</b></color>\n<size=48%><color=#94A3B8>DISTRIBUTED CLOUD ARCHITECTURE & SRE DEFENSE ENGINE</color></size>";

        // 3. Menu Button Stack
        GameObject buttonStack = new GameObject("ButtonStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
        buttonStack.transform.SetParent(root.transform, false);
        RectTransform stackRt = buttonStack.GetComponent<RectTransform>();
        stackRt.anchorMin = new Vector2(0.5f, 0.42f);
        stackRt.anchorMax = new Vector2(0.5f, 0.42f);
        stackRt.pivot = new Vector2(0.5f, 0.5f);
        stackRt.sizeDelta = new Vector2(380f, 290f);

        VerticalLayoutGroup vlg = buttonStack.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateMenuButton(buttonStack, "Btn_Campaign", "▶  START CAMPAIGN", new Color(0.10f, 0.38f, 0.65f), () => ShowLevelSelect(true));
        CreateMenuButton(buttonStack, "Btn_Survival", "⚡  SURVIVAL MODE", new Color(0.08f, 0.50f, 0.36f), () => CampaignManager.Instance?.StartSurvivalMode());
        CreateMenuButton(buttonStack, "Btn_Sandbox", "🛠️  SANDBOX MODE", new Color(0.50f, 0.30f, 0.12f), () => CampaignManager.Instance?.StartSandboxMode());
        CreateMenuButton(buttonStack, "Btn_Guide", "📖  ARCHITECTURE GUIDE", new Color(0.22f, 0.25f, 0.35f), () => ShowGuide(true));
        CreateMenuButton(buttonStack, "Btn_Quit", "❌  QUIT SIMULATOR", new Color(0.50f, 0.12f, 0.16f), () => Application.Quit());

        // 4. Modals
        BuildLevelSelectModal(canvas);
        BuildGuideModal(canvas);

        Debug.Log("[MainMenuManager] Procedurally built Main Menu UI successfully.");
    }

    private Button CreateMenuButton(GameObject parent, string objName, string text, Color baseColor, UnityEngine.Events.UnityAction action)
    {
        GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent.transform, false);

        LayoutElement le = btnObj.GetComponent<LayoutElement>();
        le.preferredHeight = 46f;

        Image img = btnObj.GetComponent<Image>();
        img.color = baseColor;

        Button btn = btnObj.GetComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = baseColor;
        cb.highlightedColor = baseColor * 1.35f;
        cb.pressedColor = baseColor * 0.75f;
        btn.colors = cb;
        btn.onClick.AddListener(action);

        GameObject txtObj = new GameObject("Text", typeof(RectTransform));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform trt = txtObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) tmp.font = _defaultFont;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 17f;
        tmp.text = $"<b>{text}</b>";
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        return btn;
    }

    // ─── Level Select Modal ───────────────────────────

    private void BuildLevelSelectModal(Canvas canvas)
    {
        _levelSelectModal = new GameObject("LevelSelectModal", typeof(RectTransform), typeof(Image));
        _levelSelectModal.transform.SetParent(canvas.transform, false);
        RectTransform rt = _levelSelectModal.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(880f, 530f);

        Image bg = _levelSelectModal.GetComponent<Image>();
        bg.color = new Color(0.035f, 0.06f, 0.12f, 0.98f);

        // Header
        GameObject headerObj = new GameObject("Header", typeof(RectTransform));
        headerObj.transform.SetParent(_levelSelectModal.transform, false);
        RectTransform hRt = headerObj.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = new Vector2(0f, -20f);
        hRt.sizeDelta = new Vector2(0f, 40f);

        TextMeshProUGUI hTxt = headerObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) hTxt.font = _defaultFont;
        hTxt.alignment = TextAlignmentOptions.Center;
        hTxt.fontSize = 24f;
        hTxt.text = "<color=#38BDF8><b>SELECT CAMPAIGN SCENARIO</b></color>";

        // Level Cards Container
        GameObject gridObj = new GameObject("LevelGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        gridObj.transform.SetParent(_levelSelectModal.transform, false);
        RectTransform gRt = gridObj.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 0.5f);
        gRt.anchorMax = new Vector2(1f, 0.5f);
        gRt.pivot = new Vector2(0.5f, 0.5f);
        gRt.anchoredPosition = new Vector2(0f, 10f);
        gRt.sizeDelta = new Vector2(-40f, 320f);

        HorizontalLayoutGroup hlg = gridObj.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 16f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        // Level 1 Card
        CreateLevelCard(gridObj, 1, "Level 1: Hello Cloud",
            "Deploy Compute and Storage to serve user traffic. Learn request flow, buffer queues, and object storage.",
            0);

        // Level 2 Card
        CreateLevelCard(gridObj, 2, "Level 2: Cache Advantage",
            "Database read traffic is surging! Deploy an in-memory Redis Cache to offload reads before reaching the database.",
            1);

        // Level 3 Card
        CreateLevelCard(gridObj, 3, "Level 3: Perimeter Defense",
            "Hostile botnet attack detected! Deploy Firewalls and Identity Provider to filter out cyber attacks at the perimeter.",
            2);

        // Close Button
        GameObject closeObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeObj.transform.SetParent(_levelSelectModal.transform, false);
        RectTransform cRt = closeObj.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0f);
        cRt.anchorMax = new Vector2(0.5f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(0f, 20f);
        cRt.sizeDelta = new Vector2(180f, 38f);

        Image cImg = closeObj.GetComponent<Image>();
        cImg.color = new Color(0.22f, 0.25f, 0.35f);
        Button cBtn = closeObj.GetComponent<Button>();
        cBtn.onClick.AddListener(() => ShowLevelSelect(false));

        GameObject cTxtObj = new GameObject("Text", typeof(RectTransform));
        cTxtObj.transform.SetParent(closeObj.transform, false);
        RectTransform cTRt = cTxtObj.GetComponent<RectTransform>();
        cTRt.anchorMin = Vector2.zero;
        cTRt.anchorMax = Vector2.one;
        cTRt.sizeDelta = Vector2.zero;

        TextMeshProUGUI cTxt = cTxtObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) cTxt.font = _defaultFont;
        cTxt.alignment = TextAlignmentOptions.Center;
        cTxt.fontSize = 15f;
        cTxt.text = "<b>BACK TO MENU</b>";

        _levelSelectModal.SetActive(false);
    }

    private void CreateLevelCard(GameObject parent, int levelNum, string title, string description, int levelIndex)
    {
        GameObject card = new GameObject($"Card_{levelNum}", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        card.transform.SetParent(parent.transform, false);

        Image img = card.GetComponent<Image>();
        img.color = new Color(0.07f, 0.10f, 0.18f, 0.95f);

        VerticalLayoutGroup vlg = card.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 16, 16);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;

        // Title
        GameObject tObj = new GameObject("Title", typeof(RectTransform));
        tObj.transform.SetParent(card.transform, false);
        TextMeshProUGUI tTxt = tObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) tTxt.font = _defaultFont;
        tTxt.fontSize = 17f;
        tTxt.alignment = TextAlignmentOptions.TopLeft;
        tTxt.text = $"<color=#38BDF8><b>{title}</b></color>";

        // Stars earned
        int stars = CampaignManager.Instance != null ? CampaignManager.Instance.GetLevelStars(levelNum) : 0;
        string starsStr = "";
        for (int i = 0; i < 3; i++)
            starsStr += i < stars ? "<color=#FACC15>★</color> " : "<color=#475569>☆</color> ";

        GameObject sObj = new GameObject("Stars", typeof(RectTransform));
        sObj.transform.SetParent(card.transform, false);
        TextMeshProUGUI sTxt = sObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) sTxt.font = _defaultFont;
        sTxt.fontSize = 20f;
        sTxt.text = starsStr.TrimEnd();

        // Description
        GameObject dObj = new GameObject("Desc", typeof(RectTransform));
        dObj.transform.SetParent(card.transform, false);
        TextMeshProUGUI dTxt = dObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) dTxt.font = _defaultFont;
        dTxt.fontSize = 12.5f;
        dTxt.lineSpacing = 1.2f;
        dTxt.color = new Color(0.80f, 0.85f, 0.95f);
        dTxt.text = description;

        // Play Button
        GameObject playObj = new GameObject("PlayBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        playObj.transform.SetParent(card.transform, false);
        LayoutElement le = playObj.GetComponent<LayoutElement>();
        le.preferredHeight = 36f;

        Image pImg = playObj.GetComponent<Image>();
        pImg.color = new Color(0.08f, 0.48f, 0.35f);

        Button pBtn = playObj.GetComponent<Button>();
        pBtn.onClick.AddListener(() =>
        {
            ShowLevelSelect(false);
            if (CampaignManager.Instance != null)
            {
                CampaignManager.Instance.StartLevel(levelIndex);
            }
        });

        GameObject pTxtObj = new GameObject("Text", typeof(RectTransform));
        pTxtObj.transform.SetParent(playObj.transform, false);
        RectTransform pTRt = pTxtObj.GetComponent<RectTransform>();
        pTRt.anchorMin = Vector2.zero;
        pTRt.anchorMax = Vector2.one;
        pTRt.sizeDelta = Vector2.zero;

        TextMeshProUGUI pTxt = pTxtObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) pTxt.font = _defaultFont;
        pTxt.alignment = TextAlignmentOptions.Center;
        pTxt.fontSize = 14f;
        pTxt.text = "<b>LAUNCH SCENARIO</b>";
    }

    // ─── Architecture Guide Modal ─────────────────────

    private void BuildGuideModal(Canvas canvas)
    {
        _guideModal = new GameObject("GuideModal", typeof(RectTransform), typeof(Image));
        _guideModal.transform.SetParent(canvas.transform, false);
        RectTransform rt = _guideModal.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(880f, 540f);

        Image bg = _guideModal.GetComponent<Image>();
        bg.color = new Color(0.035f, 0.06f, 0.12f, 0.98f);

        GameObject txtObj = new GameObject("GuideText", typeof(RectTransform));
        txtObj.transform.SetParent(_guideModal.transform, false);
        RectTransform tRt = txtObj.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = new Vector2(30f, 60f);
        tRt.offsetMax = new Vector2(-30f, -20f);

        TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) txt.font = _defaultFont;
        txt.fontSize = 13.5f;
        txt.lineSpacing = 1.3f;
        txt.text = @"<color=#38BDF8><b>ARCHITECTURAL QUICK REFERENCE</b></color>

<color=#FACC15><b>CONTROLS:</b></color>
• <b>WASD / Arrow Keys:</b> Pan camera across the topology floor (Hold Shift to sprint).
• <b>Mouse Wheel:</b> Zoom along sightline.
• <b>Click Bottom Dock or Hotkeys [1]-[0], [Y]-[K]:</b> Arm node for placement.
• <b>Left-Click Deployed Node:</b> Select as source; click second node to establish high-definition catenary cable.
• <b>Left-Click Node:</b> Open slide-out Node Inspector for T1-T3 upgrades and sell actions.
• <b>Right-Click or ESC:</b> Cancel selection / placement mode.

<color=#4ADE80><b>TRAFFIC TYPES & ROUTING:</b></color>
• <color=#4ADE80>Static</color> → CDN Node (fast cache hit) or S3 Storage (permanent termination).
• <color=#38BDF8>Read</color> → Cache Node (in-memory hit) or Database / Read Replica.
• <color=#FB923C>Write</color> → Primary Database.
• <color=#CBD5E1>Upload</color> → S3 Storage Node.
• <color=#2DD4BF>Search</color> → Search Engine (ElasticSearch) or Database.
• <color=#F87171>Malicious</color> → Firewall / Identity Provider (block before reaching compute!).
• <color=#F472B6>Inference</color> → GPU Cluster (matrix batching).";

        // Close Button
        GameObject closeObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeObj.transform.SetParent(_guideModal.transform, false);
        RectTransform cRt = closeObj.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0f);
        cRt.anchorMax = new Vector2(0.5f, 0f);
        cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(0f, 15f);
        cRt.sizeDelta = new Vector2(160f, 36f);

        Image cImg = closeObj.GetComponent<Image>();
        cImg.color = new Color(0.22f, 0.25f, 0.35f);
        Button cBtn = closeObj.GetComponent<Button>();
        cBtn.onClick.AddListener(() => ShowGuide(false));

        GameObject cTxtObj = new GameObject("Text", typeof(RectTransform));
        cTxtObj.transform.SetParent(closeObj.transform, false);
        RectTransform cTRt = cTxtObj.GetComponent<RectTransform>();
        cTRt.anchorMin = Vector2.zero;
        cTRt.anchorMax = Vector2.one;
        cTRt.sizeDelta = Vector2.zero;

        TextMeshProUGUI cTxt = cTxtObj.AddComponent<TextMeshProUGUI>();
        if (_defaultFont != null) cTxt.font = _defaultFont;
        cTxt.alignment = TextAlignmentOptions.Center;
        cTxt.fontSize = 15f;
        cTxt.text = "<b>CLOSE</b>";

        _guideModal.SetActive(false);
    }

    public void ShowLevelSelect(bool show)
    {
        if (_levelSelectModal != null) _levelSelectModal.SetActive(show);
    }

    public void ShowGuide(bool show)
    {
        if (_guideModal != null) _guideModal.SetActive(show);
    }
}

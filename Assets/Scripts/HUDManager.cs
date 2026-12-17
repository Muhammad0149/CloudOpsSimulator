using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public enum HudStatType { Budget, RPS, Goodput, Reputation, Drops, Breaches }

[System.Serializable]
public class HudStatEntry
{
    public string Label = "Stat";
    public HudStatType Type;
}

public class HUDManager : MonoBehaviour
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

    private const string LabelColor = "#94A3B8";     // Slate 400
    private const string ValueDimColor = "#64748B";  // Slate 500
    private const string GoodColor = "#10B981";      // Emerald 500
    private const string WarnColor = "#F59E0B";      // Amber 500
    private const string BadColor = "#EF4444";       // Rose 500
    private const string RpsColor = "#38BDF8";       // Sky 400
    private const string DropsColor = "#FB923C";     // Orange 400
    private const string RepColor = "#06B6D4";       // Cyan 500

    public static HUDManager Instance { get; private set; }

    private readonly List<TMP_Text> _instances = new List<TMP_Text>();
    private readonly List<UnityEngine.UI.Image> _dockSlotImages = new List<UnityEngine.UI.Image>();
    private UnityEngine.UI.ScrollRect _dockScrollRect;

    // Alert Toast
    private GameObject _alertObj;
    private TMP_Text _alertText;
    private float _alertTimer = 0f;

    // Node Inspector Panel
    private GameObject _inspectorPanel;
    private TMP_Text _inspectorTitleText;
    private TMP_Text _inspectorDetailsText;
    private Button _inspectorUpgradeBtn;
    private TMP_Text _inspectorUpgradeBtnText;
    private Button _inspectorSellBtn;
    private TMP_Text _inspectorSellBtnText;
    private BaseNode _inspectedNode;

    // Speed Controls
    private GameObject _speedControlsObj;
    private TMP_Text _speedText;
    private TMP_Text _pauseBtnText;

    // Game Over Modal & UI Overlay Controls
    private GameObject _gameOverModal;
    private TMP_Text _gameOverReasonText;
    private TMP_Text _gameOverStatsText;
    private GameObject _dockLabelObj;
    private GameObject _dockContainerObj;
    private GameObject _controlsHintObj;
    private GameObject _topMenuBtnObj;

    // Wave indicator
    private GameObject _waveIndicatorObj;
    private TMP_Text _waveIndicatorText;

    // Sparkline (RPS history)
    private GameObject _sparklineObj;
    private Image[] _sparklineBars;
    private const int SparklineBarCount = 60;

    // Campaign & Victory Modals
    private GameObject _objectiveTrackerObj;
    private TMP_Text _objectiveTrackerText;
    private GameObject _victoryModal;
    private TMP_Text _victoryTitleText;
    private TMP_Text _victoryStarsText;
    private TMP_Text _victoryStatsText;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        // Ensure an EventSystem exists in the scene so uGUI buttons receive clicks with the New Input System
        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            GameObject esObj = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            Debug.Log("[HUDManager] Created runtime EventSystem with InputSystemUIInputModule.");
        }

        if (HudContainer == null || StatTextTemplate == null)
        {
            Debug.LogWarning("HUDManager is missing HudContainer or StatTextTemplate.");
            return;
        }

        CreateHeaderBrand();

        foreach (var stat in Stats)
        {
            TMP_Text instance = Instantiate(StatTextTemplate, HudContainer);
            instance.gameObject.SetActive(true);
            instance.gameObject.name = $"Stat_{stat.Type}";
            instance.richText = true;
            instance.textWrappingMode = TextWrappingModes.NoWrap;
            instance.overflowMode = TextOverflowModes.Overflow;
            instance.fontSize = 15f;

            RectTransform rt = instance.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);

            _instances.Add(instance);
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            CreateBottomDock(canvas);
            CreateAlertToast(canvas);
            CreateNodeInspector(canvas);
            CreateGameOverModal(canvas);
            CreateVictoryModal(canvas);
            CreateSpeedIndicator(canvas);
            CreateWaveIndicator(canvas);
            CreateSparkline(canvas);
            CreateObjectiveTracker(canvas);
            CreateTopMenuButton(canvas);
        }

        SetupEnvironment();
    }

    private void CreateHeaderBrand()
    {
        GameObject brandObj = new GameObject("BrandTitle", typeof(RectTransform));
        brandObj.transform.SetParent(HudContainer, false);
        RectTransform rt = brandObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(20f, 0f);
        rt.sizeDelta = new Vector2(250f, 40f);

        TMP_Text title = Instantiate(StatTextTemplate, brandObj.transform);
        title.gameObject.SetActive(true);
        title.fontSize = 17f;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.text = "<color=#00E5FF><b>CLOUDOPS DEFENDER</b></color>  <color=#39FF14><size=80%>● LIVE</size></color>";
        RectTransform trt = title.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;
    }

    private void CreateBottomDock(Canvas canvas)
    {
        // --- "BUILD" label above the dock ---
        _dockLabelObj = new GameObject("DockLabel", typeof(RectTransform));
        _dockLabelObj.transform.SetParent(canvas.transform, false);
        RectTransform dlRt = _dockLabelObj.GetComponent<RectTransform>();
        dlRt.anchorMin = new Vector2(0.5f, 0f);
        dlRt.anchorMax = new Vector2(0.5f, 0f);
        dlRt.pivot = new Vector2(0.5f, 0f);
        dlRt.anchoredPosition = new Vector2(0f, 142f);
        dlRt.sizeDelta = new Vector2(500f, 32f);

        TMP_Text dockLabel = Instantiate(StatTextTemplate, _dockLabelObj.transform);
        dockLabel.gameObject.SetActive(true);
        dockLabel.fontSize = 15f;
        dockLabel.alignment = TextAlignmentOptions.Center;
        dockLabel.text = "<color=#475569>▬▬▬▬</color>  <color=#00E5FF><b>DEPLOY INFRASTRUCTURE SERVICES</b></color> <color=#64748B><size=80%>(SCROLL OR ❮ ❯)</size></color>  <color=#475569>▬▬▬▬</color>";
        RectTransform dlTRt = dockLabel.rectTransform;
        dlTRt.anchorMin = Vector2.zero;
        dlTRt.anchorMax = Vector2.one;
        dlTRt.sizeDelta = Vector2.zero;
        dlTRt.anchoredPosition = Vector2.zero;

        // --- Container for Build Dock ---
        _dockContainerObj = new GameObject("BuildDockContainer", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        _dockContainerObj.transform.SetParent(canvas.transform, false);

        RectTransform dockContainerRt = _dockContainerObj.GetComponent<RectTransform>();
        dockContainerRt.anchorMin = new Vector2(0.5f, 0f);
        dockContainerRt.anchorMax = new Vector2(0.5f, 0f);
        dockContainerRt.pivot = new Vector2(0.5f, 0f);
        dockContainerRt.anchoredPosition = new Vector2(0f, 20f);
        dockContainerRt.sizeDelta = new Vector2(1420f, 114f);

        UnityEngine.UI.Image dockBgImg = _dockContainerObj.GetComponent<UnityEngine.UI.Image>();
        dockBgImg.color = new Color(0.035f, 0.050f, 0.090f, 0.95f);
        if (HudContainer != null && HudContainer.TryGetComponent<UnityEngine.UI.Image>(out var headerImg))
        {
            dockBgImg.sprite = headerImg.sprite;
            dockBgImg.type = UnityEngine.UI.Image.Type.Sliced;
        }

        // --- Left Scroll Arrow Button ---
        GameObject leftBtnObj = new GameObject("ScrollLeftBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        leftBtnObj.transform.SetParent(_dockContainerObj.transform, false);
        RectTransform lRt = leftBtnObj.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0f, 0.5f);
        lRt.anchorMax = new Vector2(0f, 0.5f);
        lRt.pivot = new Vector2(0f, 0.5f);
        lRt.anchoredPosition = new Vector2(6f, 0f);
        lRt.sizeDelta = new Vector2(30f, 96f);

        UnityEngine.UI.Image lImg = leftBtnObj.GetComponent<UnityEngine.UI.Image>();
        lImg.color = new Color(0.08f, 0.14f, 0.25f, 0.90f);
        UnityEngine.UI.Button lBtn = leftBtnObj.GetComponent<UnityEngine.UI.Button>();
        lBtn.onClick.AddListener(() =>
        {
            if (_dockScrollRect != null)
                _dockScrollRect.horizontalNormalizedPosition = Mathf.Clamp01(_dockScrollRect.horizontalNormalizedPosition - 0.20f);
        });

        TMP_Text lTxt = Instantiate(StatTextTemplate, leftBtnObj.transform);
        lTxt.gameObject.SetActive(true);
        lTxt.fontSize = 20f;
        lTxt.alignment = TextAlignmentOptions.Center;
        lTxt.text = "<color=#38BDF8>❮</color>";
        lTxt.rectTransform.anchorMin = Vector2.zero;
        lTxt.rectTransform.anchorMax = Vector2.one;
        lTxt.rectTransform.sizeDelta = Vector2.zero;
        lTxt.rectTransform.anchoredPosition = Vector2.zero;

        // --- Right Scroll Arrow Button ---
        GameObject rightBtnObj = new GameObject("ScrollRightBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        rightBtnObj.transform.SetParent(_dockContainerObj.transform, false);
        RectTransform rRt = rightBtnObj.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(1f, 0.5f);
        rRt.anchorMax = new Vector2(1f, 0.5f);
        rRt.pivot = new Vector2(1f, 0.5f);
        rRt.anchoredPosition = new Vector2(-6f, 0f);
        rRt.sizeDelta = new Vector2(30f, 96f);

        UnityEngine.UI.Image rImg = rightBtnObj.GetComponent<UnityEngine.UI.Image>();
        rImg.color = new Color(0.08f, 0.14f, 0.25f, 0.90f);
        UnityEngine.UI.Button rBtn = rightBtnObj.GetComponent<UnityEngine.UI.Button>();
        rBtn.onClick.AddListener(() =>
        {
            if (_dockScrollRect != null)
                _dockScrollRect.horizontalNormalizedPosition = Mathf.Clamp01(_dockScrollRect.horizontalNormalizedPosition + 0.20f);
        });

        TMP_Text rTxt = Instantiate(StatTextTemplate, rightBtnObj.transform);
        rTxt.gameObject.SetActive(true);
        rTxt.fontSize = 20f;
        rTxt.alignment = TextAlignmentOptions.Center;
        rTxt.text = "<color=#38BDF8>❯</color>";
        rTxt.rectTransform.anchorMin = Vector2.zero;
        rTxt.rectTransform.anchorMax = Vector2.one;
        rTxt.rectTransform.sizeDelta = Vector2.zero;
        rTxt.rectTransform.anchoredPosition = Vector2.zero;

        // --- Scroll Viewport ---
        GameObject viewportObj = new GameObject("DockViewport", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D), typeof(UnityEngine.UI.ScrollRect));
        viewportObj.transform.SetParent(_dockContainerObj.transform, false);

        RectTransform vpRt = viewportObj.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = new Vector2(40f, 8f);
        vpRt.offsetMax = new Vector2(-40f, -8f);

        _dockScrollRect = viewportObj.GetComponent<UnityEngine.UI.ScrollRect>();
        _dockScrollRect.horizontal = true;
        _dockScrollRect.vertical = false;
        _dockScrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
        _dockScrollRect.scrollSensitivity = 25f;

        // --- Scroll Content Container ---
        GameObject contentObj = new GameObject("DockContent", typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter));
        contentObj.transform.SetParent(viewportObj.transform, false);

        RectTransform contentRt = contentObj.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 0f);
        contentRt.anchorMax = new Vector2(0f, 1f);
        contentRt.pivot = new Vector2(0f, 0.5f);
        contentRt.sizeDelta = new Vector2(0f, 0f);

        var hlg = contentObj.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.padding = new RectOffset(6, 6, 2, 2);
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        var csf = contentObj.GetComponent<UnityEngine.UI.ContentSizeFitter>();
        csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;

        _dockScrollRect.content = contentRt;
        _dockScrollRect.viewport = vpRt;

        // --- 17 Infrastructure Node Catalog ---
        (string key, string name, string cost, string hexColor, string icon)[] nodes = new[]
        {
            ("1", "Generator",      "Free",  "#FACC15", "[GEN]"),
            ("2", "Load Balancer",  "$150",  "#38BDF8", "[LB]"),
            ("3", "Compute",        "$200",  "#4ADE80", "[CPU]"),
            ("4", "Firewall",       "$150",  "#F87171", "[FW]"),
            ("5", "CDN",            "$250",  "#22D3EE", "[CDN]"),
            ("6", "Storage",        "$300",  "#CBD5E1", "[STR]"),
            ("7", "Database",       "$350",  "#FB923C", "[DB]"),
            ("8", "Cache",          "$200",  "#E879F9", "[MEM]"),
            ("9", "Msg Queue",      "$200",  "#818CF8", "[MQ]"),
            ("0", "GPU Cluster",    "$400",  "#F472B6", "[GPU]"),
            ("Y", "Search Engine",  "$300",  "#2DD4BF", "[SRC]"),
            ("U", "Auth (IdP)",     "$220",  "#FBBF24", "[IDP]"),
            ("I", "API Gateway",    "$200",  "#C084FC", "[GW]"),
            ("O", "Serverless",     "$100",  "#A3E635", "[FN]"),
            ("P", "Dead-Letter",    "$180",  "#EF4444", "[DLQ]"),
            ("J", "Pub/Sub",        "$220",  "#60A5FA", "[PUB]"),
            ("K", "Read Replica",   "$250",  "#F59E0B", "[REP]")
        };

        _dockSlotImages.Clear();

        for (int i = 0; i < nodes.Length; i++)
        {
            var (key, name, cost, hexColor, icon) = nodes[i];
            GameObject slotObj = new GameObject($"Slot_{key}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            slotObj.transform.SetParent(contentObj.transform, false);

            var le = slotObj.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 114f;

            UnityEngine.UI.Image slotImg = slotObj.GetComponent<UnityEngine.UI.Image>();
            slotImg.color = new Color(0.06f, 0.09f, 0.16f, 0.92f);
            if (dockBgImg.sprite != null)
            {
                slotImg.sprite = dockBgImg.sprite;
                slotImg.type = UnityEngine.UI.Image.Type.Sliced;
            }

            UnityEngine.UI.Button btn = slotObj.GetComponent<UnityEngine.UI.Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.06f, 0.09f, 0.16f, 0.92f);
            cb.highlightedColor = new Color(0.12f, 0.22f, 0.38f, 0.98f);
            cb.pressedColor = new Color(0.20f, 0.38f, 0.60f, 1.0f);
            cb.selectedColor = new Color(0.14f, 0.34f, 0.56f, 0.98f);
            btn.colors = cb;

            int slotIndex = i;
            bool isAllowed = CampaignManager.Instance == null || CampaignManager.Instance.IsNodeAllowed(slotIndex);

            btn.onClick.AddListener(() =>
            {
                NodePlacementManager.Instance?.SelectNodeToPlace(slotIndex);
            });

            _dockSlotImages.Add(slotImg);

            // Colored accent strip at the top of each slot
            Color accentColor;
            ColorUtility.TryParseHtmlString(hexColor, out accentColor);
            GameObject accentObj = new GameObject($"Accent_{key}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            accentObj.transform.SetParent(slotObj.transform, false);
            RectTransform acRt = accentObj.GetComponent<RectTransform>();
            acRt.anchorMin = new Vector2(0f, 1f);
            acRt.anchorMax = new Vector2(1f, 1f);
            acRt.pivot = new Vector2(0.5f, 1f);
            acRt.anchoredPosition = Vector2.zero;
            acRt.sizeDelta = new Vector2(0f, 3f);
            UnityEngine.UI.Image acImg = accentObj.GetComponent<UnityEngine.UI.Image>();
            acImg.color = isAllowed ? accentColor : new Color(0.2f, 0.25f, 0.35f, 0.5f);
            acImg.raycastTarget = false;

            TMP_Text slotText = Instantiate(StatTextTemplate, slotObj.transform);
            slotText.gameObject.SetActive(true);
            slotText.fontSize = 15f;
            slotText.lineSpacing = 1.5f;
            slotText.alignment = TextAlignmentOptions.Center;
            slotText.raycastTarget = false;

            if (isAllowed)
            {
                slotText.text = $"<color={hexColor}><size=120%><b>{icon}</b></size></color>\n<color=#FFFFFF><b>{name}</b></color>\n<size=85%><color=#64748B>[{key}]</color> <color=#94A3B8>{cost}</color></size>";
            }
            else
            {
                slotImg.color = new Color(0.03f, 0.04f, 0.08f, 0.70f);
                btn.interactable = false;
                slotText.text = $"<color=#475569><size=120%><b>[🔒]</b></size></color>\n<color=#64748B><b>{name}</b></color>\n<size=85%><color=#EF4444>LOCKED</color></size>";
            }

            RectTransform textRt = slotText.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;
            textRt.anchoredPosition = new Vector2(0f, -2f);
        }

        // Navigation hints in bottom-left
        _controlsHintObj = new GameObject("ControlsHint", typeof(RectTransform));
        _controlsHintObj.transform.SetParent(canvas.transform, false);
        RectTransform hintRt = _controlsHintObj.GetComponent<RectTransform>();
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(0f, 0f);
        hintRt.pivot = new Vector2(0f, 0f);
        hintRt.anchoredPosition = new Vector2(30f, 142f);
        hintRt.sizeDelta = new Vector2(850f, 40f);

        TMP_Text hintText = Instantiate(StatTextTemplate, _controlsHintObj.transform);
        hintText.gameObject.SetActive(true);
        hintText.fontSize = 16f;
        hintText.alignment = TextAlignmentOptions.Left;
        hintText.text = "<color=#38BDF8>[1-0 / Y-K / Click Dock]</color> <color=#CBD5E1>Place</color>  <color=#334155>│</color>  <color=#38BDF8>[L-Click Node]</color> <color=#CBD5E1>Wire</color>  <color=#334155>│</color>  <color=#38BDF8>[Scroll / ❮ ❯]</color> <color=#CBD5E1>Browse</color>  <color=#334155>│</color>  <color=#EF4444>[R-Click / ESC]</color> <color=#CBD5E1>Cancel</color>";
        RectTransform htRt = hintText.rectTransform;
        htRt.anchorMin = Vector2.zero;
        htRt.anchorMax = Vector2.one;
        htRt.sizeDelta = Vector2.zero;
        htRt.anchoredPosition = Vector2.zero;
    }

    private void CreateAlertToast(Canvas canvas)
    {
        _alertObj = new GameObject("AlertToast", typeof(RectTransform), typeof(Image));
        _alertObj.transform.SetParent(canvas.transform, false);

        RectTransform rt = _alertObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -70f);
        rt.sizeDelta = new Vector2(420f, 44f);

        Image img = _alertObj.GetComponent<Image>();
        img.color = new Color(0.18f, 0.05f, 0.08f, 0.96f);
        if (HudContainer != null && HudContainer.TryGetComponent<Image>(out var hImg) && hImg.sprite != null)
        {
            img.sprite = hImg.sprite;
            img.type = Image.Type.Sliced;
        }

        _alertText = Instantiate(StatTextTemplate, _alertObj.transform);
        _alertText.gameObject.SetActive(true);
        _alertText.fontSize = 14f;
        _alertText.alignment = TextAlignmentOptions.Center;
        _alertText.raycastTarget = false;
        RectTransform trt = _alertText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;

        _alertObj.SetActive(false);
    }

    private void CreateNodeInspector(Canvas canvas)
    {
        _inspectorPanel = new GameObject("NodeInspector", typeof(RectTransform), typeof(Image));
        _inspectorPanel.transform.SetParent(canvas.transform, false);

        RectTransform rt = _inspectorPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-20f, 0f);
        rt.sizeDelta = new Vector2(290f, 275f);

        Image img = _inspectorPanel.GetComponent<Image>();
        img.color = new Color(0.043f, 0.059f, 0.098f, 0.95f);
        if (HudContainer != null && HudContainer.TryGetComponent<Image>(out var hImg) && hImg.sprite != null)
        {
            img.sprite = hImg.sprite;
            img.type = Image.Type.Sliced;
        }

        // Title
        GameObject titleObj = new GameObject("InspectorTitle", typeof(RectTransform));
        titleObj.transform.SetParent(_inspectorPanel.transform, false);
        RectTransform titleRt = titleObj.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -14f);
        titleRt.sizeDelta = new Vector2(-24f, 32f);

        _inspectorTitleText = Instantiate(StatTextTemplate, titleObj.transform);
        _inspectorTitleText.gameObject.SetActive(true);
        _inspectorTitleText.fontSize = 15f;
        _inspectorTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        _inspectorTitleText.raycastTarget = false;
        RectTransform trt = _inspectorTitleText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;

        // Details (Queue, Rate, Upkeep)
        GameObject detailsObj = new GameObject("InspectorDetails", typeof(RectTransform));
        detailsObj.transform.SetParent(_inspectorPanel.transform, false);
        RectTransform detRt = detailsObj.GetComponent<RectTransform>();
        detRt.anchorMin = new Vector2(0f, 1f);
        detRt.anchorMax = new Vector2(1f, 1f);
        detRt.pivot = new Vector2(0.5f, 1f);
        detRt.anchoredPosition = new Vector2(0f, -48f);
        detRt.sizeDelta = new Vector2(-24f, 105f);

        _inspectorDetailsText = Instantiate(StatTextTemplate, detailsObj.transform);
        _inspectorDetailsText.gameObject.SetActive(true);
        _inspectorDetailsText.fontSize = 11.5f;
        _inspectorDetailsText.alignment = TextAlignmentOptions.TopLeft;
        _inspectorDetailsText.raycastTarget = false;
        RectTransform drt = _inspectorDetailsText.rectTransform;
        drt.anchorMin = Vector2.zero;
        drt.anchorMax = Vector2.one;
        drt.sizeDelta = Vector2.zero;
        drt.anchoredPosition = Vector2.zero;

        // Upgrade Button
        GameObject upBtnObj = new GameObject("UpgradeButton", typeof(RectTransform), typeof(Image), typeof(Button));
        upBtnObj.transform.SetParent(_inspectorPanel.transform, false);
        RectTransform upRt = upBtnObj.GetComponent<RectTransform>();
        upRt.anchorMin = new Vector2(0f, 0f);
        upRt.anchorMax = new Vector2(1f, 0f);
        upRt.pivot = new Vector2(0.5f, 0f);
        upRt.anchoredPosition = new Vector2(0f, 56f);
        upRt.sizeDelta = new Vector2(-24f, 36f);

        Image upImg = upBtnObj.GetComponent<Image>();
        upImg.color = new Color(0.08f, 0.25f, 0.42f, 0.95f);
        if (img.sprite != null) { upImg.sprite = img.sprite; upImg.type = Image.Type.Sliced; }

        _inspectorUpgradeBtn = upBtnObj.GetComponent<Button>();
        _inspectorUpgradeBtn.onClick.AddListener(() =>
        {
            NodePlacementManager.Instance?.UpgradeSelectedNode();
        });

        _inspectorUpgradeBtnText = Instantiate(StatTextTemplate, upBtnObj.transform);
        _inspectorUpgradeBtnText.gameObject.SetActive(true);
        _inspectorUpgradeBtnText.fontSize = 12f;
        _inspectorUpgradeBtnText.alignment = TextAlignmentOptions.Center;
        _inspectorUpgradeBtnText.raycastTarget = false;
        RectTransform upTRt = _inspectorUpgradeBtnText.rectTransform;
        upTRt.anchorMin = Vector2.zero;
        upTRt.anchorMax = Vector2.one;
        upTRt.sizeDelta = Vector2.zero;
        upTRt.anchoredPosition = Vector2.zero;

        // Sell Button
        GameObject sellBtnObj = new GameObject("SellButton", typeof(RectTransform), typeof(Image), typeof(Button));
        sellBtnObj.transform.SetParent(_inspectorPanel.transform, false);
        RectTransform sellRt = sellBtnObj.GetComponent<RectTransform>();
        sellRt.anchorMin = new Vector2(0f, 0f);
        sellRt.anchorMax = new Vector2(1f, 0f);
        sellRt.pivot = new Vector2(0.5f, 0f);
        sellRt.anchoredPosition = new Vector2(0f, 14f);
        sellRt.sizeDelta = new Vector2(-24f, 34f);

        Image sellImg = sellBtnObj.GetComponent<Image>();
        sellImg.color = new Color(0.24f, 0.08f, 0.12f, 0.95f);
        if (img.sprite != null) { sellImg.sprite = img.sprite; sellImg.type = Image.Type.Sliced; }

        _inspectorSellBtn = sellBtnObj.GetComponent<Button>();
        _inspectorSellBtn.onClick.AddListener(() =>
        {
            NodePlacementManager.Instance?.SellSelectedNode();
        });

        _inspectorSellBtnText = Instantiate(StatTextTemplate, sellBtnObj.transform);
        _inspectorSellBtnText.gameObject.SetActive(true);
        _inspectorSellBtnText.fontSize = 12f;
        _inspectorSellBtnText.alignment = TextAlignmentOptions.Center;
        _inspectorSellBtnText.raycastTarget = false;
        RectTransform sellTRt = _inspectorSellBtnText.rectTransform;
        sellTRt.anchorMin = Vector2.zero;
        sellTRt.anchorMax = Vector2.one;
        sellTRt.sizeDelta = Vector2.zero;
        sellTRt.anchoredPosition = Vector2.zero;

        _inspectorPanel.SetActive(false);
    }

    private void CreateGameOverModal(Canvas canvas)
    {
        _gameOverModal = new GameObject("GameOverModal", typeof(RectTransform), typeof(Image));
        _gameOverModal.transform.SetParent(canvas.transform, false);

        RectTransform modalRt = _gameOverModal.GetComponent<RectTransform>();
        modalRt.anchorMin = Vector2.zero;
        modalRt.anchorMax = Vector2.one;
        modalRt.sizeDelta = Vector2.zero;
        modalRt.anchoredPosition = Vector2.zero;

        Image backdrop = _gameOverModal.GetComponent<Image>();
        backdrop.color = new Color(0.015f, 0.025f, 0.05f, 0.94f);

        // Center card
        GameObject cardObj = new GameObject("Card", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(_gameOverModal.transform, false);

        RectTransform cardRt = cardObj.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(560f, 420f);

        Image cardImg = cardObj.GetComponent<Image>();
        cardImg.color = new Color(0.05f, 0.08f, 0.14f, 0.98f);
        if (HudContainer != null && HudContainer.TryGetComponent<Image>(out var hImg) && hImg.sprite != null)
        {
            cardImg.sprite = hImg.sprite;
            cardImg.type = Image.Type.Sliced;
        }

        // Header Title
        GameObject headerObj = new GameObject("Header", typeof(RectTransform));
        headerObj.transform.SetParent(cardObj.transform, false);
        RectTransform headRt = headerObj.GetComponent<RectTransform>();
        headRt.anchorMin = new Vector2(0f, 1f);
        headRt.anchorMax = new Vector2(1f, 1f);
        headRt.pivot = new Vector2(0.5f, 1f);
        headRt.anchoredPosition = new Vector2(0f, -22f);
        headRt.sizeDelta = new Vector2(-40f, 44f);

        TMP_Text header = Instantiate(StatTextTemplate, headerObj.transform);
        header.gameObject.SetActive(true);
        header.fontSize = 22f;
        header.alignment = TextAlignmentOptions.Center;
        header.text = "<color=#EF4444><b>⚠️  INFRASTRUCTURE COLLAPSED</b></color>";
        header.raycastTarget = false;
        RectTransform htrt = header.rectTransform;
        htrt.anchorMin = Vector2.zero;
        htrt.anchorMax = Vector2.one;
        htrt.sizeDelta = Vector2.zero;
        htrt.anchoredPosition = Vector2.zero;

        // Reason Text
        GameObject reasonObj = new GameObject("Reason", typeof(RectTransform));
        reasonObj.transform.SetParent(cardObj.transform, false);
        RectTransform rRt = reasonObj.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0f, 1f);
        rRt.anchorMax = new Vector2(1f, 1f);
        rRt.pivot = new Vector2(0.5f, 1f);
        rRt.anchoredPosition = new Vector2(0f, -72f);
        rRt.sizeDelta = new Vector2(-50f, 40f);

        _gameOverReasonText = Instantiate(StatTextTemplate, reasonObj.transform);
        _gameOverReasonText.gameObject.SetActive(true);
        _gameOverReasonText.fontSize = 13.5f;
        _gameOverReasonText.alignment = TextAlignmentOptions.Center;
        _gameOverReasonText.raycastTarget = false;
        RectTransform rtrt = _gameOverReasonText.rectTransform;
        rtrt.anchorMin = Vector2.zero;
        rtrt.anchorMax = Vector2.one;
        rtrt.sizeDelta = Vector2.zero;
        rtrt.anchoredPosition = Vector2.zero;

        // Stats Text
        GameObject statsObj = new GameObject("Stats", typeof(RectTransform));
        statsObj.transform.SetParent(cardObj.transform, false);
        RectTransform sRt = statsObj.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 1f);
        sRt.anchorMax = new Vector2(1f, 1f);
        sRt.pivot = new Vector2(0.5f, 1f);
        sRt.anchoredPosition = new Vector2(0f, -120f);
        sRt.sizeDelta = new Vector2(-60f, 160f);

        _gameOverStatsText = Instantiate(StatTextTemplate, statsObj.transform);
        _gameOverStatsText.gameObject.SetActive(true);
        _gameOverStatsText.fontSize = 14f;
        _gameOverStatsText.alignment = TextAlignmentOptions.TopLeft;
        _gameOverStatsText.lineSpacing = 16f;
        _gameOverStatsText.raycastTarget = false;
        RectTransform strt = _gameOverStatsText.rectTransform;
        strt.anchorMin = Vector2.zero;
        strt.anchorMax = Vector2.one;
        strt.sizeDelta = Vector2.zero;
        strt.anchoredPosition = Vector2.zero;

        // Restart Button
        GameObject rstBtnObj = new GameObject("RestartButton", typeof(RectTransform), typeof(Image), typeof(Button));
        rstBtnObj.transform.SetParent(cardObj.transform, false);
        RectTransform rstRt = rstBtnObj.GetComponent<RectTransform>();
        rstRt.anchorMin = new Vector2(0.5f, 0f);
        rstRt.anchorMax = new Vector2(0.5f, 0f);
        rstRt.pivot = new Vector2(0.5f, 0f);
        rstRt.anchoredPosition = new Vector2(-125f, 26f);
        rstRt.sizeDelta = new Vector2(230f, 48f);

        Image rstImg = rstBtnObj.GetComponent<Image>();
        rstImg.color = new Color(0.08f, 0.45f, 0.72f, 1f);
        if (cardImg.sprite != null) { rstImg.sprite = cardImg.sprite; rstImg.type = Image.Type.Sliced; }

        Button rstBtn = rstBtnObj.GetComponent<Button>();
        ColorBlock rcb = rstBtn.colors;
        rcb.normalColor = new Color(0.08f, 0.45f, 0.72f, 1f);
        rcb.highlightedColor = new Color(0.14f, 0.58f, 0.90f, 1f);
        rcb.pressedColor = new Color(0.05f, 0.32f, 0.52f, 1f);
        rcb.selectedColor = new Color(0.08f, 0.45f, 0.72f, 1f);
        rstBtn.colors = rcb;

        rstBtn.onClick.AddListener(() =>
        {
            Time.timeScale = 1f;
            if (CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Campaign)
            {
                CampaignManager.Instance.RestartCurrentLevel();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        });

        TMP_Text rstText = Instantiate(StatTextTemplate, rstBtnObj.transform);
        rstText.gameObject.SetActive(true);
        rstText.fontSize = 14f;
        rstText.alignment = TextAlignmentOptions.Center;
        rstText.text = "<b>🔄  RESTART LEVEL</b>";
        rstText.raycastTarget = false;
        RectTransform rstTRt = rstText.rectTransform;
        rstTRt.anchorMin = Vector2.zero;
        rstTRt.anchorMax = Vector2.one;
        rstTRt.sizeDelta = Vector2.zero;
        rstTRt.anchoredPosition = Vector2.zero;

        // Main Menu Button
        GameObject menuBtnObj = new GameObject("MenuButton", typeof(RectTransform), typeof(Image), typeof(Button));
        menuBtnObj.transform.SetParent(cardObj.transform, false);
        RectTransform menuRt = menuBtnObj.GetComponent<RectTransform>();
        menuRt.anchorMin = new Vector2(0.5f, 0f);
        menuRt.anchorMax = new Vector2(0.5f, 0f);
        menuRt.pivot = new Vector2(0.5f, 0f);
        menuRt.anchoredPosition = new Vector2(125f, 26f);
        menuRt.sizeDelta = new Vector2(230f, 48f);

        Image menuImg = menuBtnObj.GetComponent<Image>();
        menuImg.color = new Color(0.20f, 0.24f, 0.35f, 1f);
        if (cardImg.sprite != null) { menuImg.sprite = cardImg.sprite; menuImg.type = Image.Type.Sliced; }

        Button menuBtn = menuBtnObj.GetComponent<Button>();
        ColorBlock mcb = menuBtn.colors;
        mcb.normalColor = new Color(0.20f, 0.24f, 0.35f, 1f);
        mcb.highlightedColor = new Color(0.28f, 0.34f, 0.48f, 1f);
        mcb.pressedColor = new Color(0.12f, 0.15f, 0.22f, 1f);
        mcb.selectedColor = new Color(0.20f, 0.24f, 0.35f, 1f);
        menuBtn.colors = mcb;

        menuBtn.onClick.AddListener(() =>
        {
            Time.timeScale = 1f;
            if (CampaignManager.Instance != null)
                CampaignManager.Instance.ReturnToMainMenu();
            else
                SceneManager.LoadScene("MainMenu");
        });

        TMP_Text menuText = Instantiate(StatTextTemplate, menuBtnObj.transform);
        menuText.gameObject.SetActive(true);
        menuText.fontSize = 14f;
        menuText.alignment = TextAlignmentOptions.Center;
        menuText.text = "<b>🏠  MAIN MENU</b>";
        menuText.raycastTarget = false;
        RectTransform menuTRt = menuText.rectTransform;
        menuTRt.anchorMin = Vector2.zero;
        menuTRt.anchorMax = Vector2.one;
        menuTRt.sizeDelta = Vector2.zero;
        menuTRt.anchoredPosition = Vector2.zero;

        _gameOverModal.SetActive(false);
    }

    public void ShowAlert(string message)
    {
        if (_alertObj == null) return;
        _alertText.text = $"<color=#F59E0B>[!]</color>  <color=#F87171><b>{message}</b></color>";
        _alertObj.SetActive(true);
        _alertTimer = 2.5f;
    }

    public void ShowNodeInspector(BaseNode node)
    {
        _inspectedNode = node;
        if (_inspectorPanel != null)
        {
            _inspectorPanel.SetActive(true);
            UpdateNodeInspector();
        }
    }

    public void UpdateNodeInspector()
    {
        if (_inspectedNode == null)
        {
            HideNodeInspector();
            return;
        }

        if (_inspectorTitleText != null)
        {
            string tierBadge = _inspectedNode.PurchaseCost > 0 ? $" <color=#FACC15>[Tier {_inspectedNode.Tier}]</color>" : "";
            _inspectorTitleText.text = $"<color=#38BDF8><b>{_inspectedNode.NodeName}</b></color>{tierBadge}";
        }

        if (_inspectorDetailsText != null)
        {
            float upkeep = _inspectedNode.GetCurrentUpkeepPerMinute();
            string details = $"<color=#94A3B8>Queue:</color> <b>{_inspectedNode.CurrentQueueCount} / {_inspectedNode.MaxQueueCapacity}</b>\n" +
                             $"<color=#94A3B8>Rate:</color> <b>{_inspectedNode.ProcessingRatePerSecond:F1} req/s</b>  <color=#94A3B8>Upkeep:</color> <b>${upkeep:F0}/m</b>";

            if (_inspectedNode.TryGetComponent<CircuitBreaker>(out var cb))
            {
                string cbColor = cb.State == BreakerState.Closed ? "#10B981" : (cb.State == BreakerState.HalfOpen ? "#F59E0B" : "#EF4444");
                details += $"\n<color=#94A3B8>Circuit Breaker:</color> <color={cbColor}><b>{cb.State.ToString().ToUpper()}</b></color> (Trips: {cb.TripCount})";
            }

            if (_inspectedNode.TryGetComponent<AutoScaler>(out var scaler))
            {
                string status = scaler.AutoScalingEnabled ? $"<color=#38BDF8><b>ACTIVE</b></color> ({scaler.ActiveReplicaCount}/{scaler.MaxReplicas})" : "<color=#64748B>DISABLED</color>";
                details += $"\n<color=#94A3B8>Auto-Scale:</color> {status}";
            }

            _inspectorDetailsText.text = details;
        }

        if (_inspectorUpgradeBtn != null && _inspectorUpgradeBtnText != null)
        {
            if (_inspectedNode.PurchaseCost <= 0)
            {
                _inspectorUpgradeBtn.gameObject.SetActive(false);
            }
            else if (_inspectedNode.CanUpgrade)
            {
                _inspectorUpgradeBtn.gameObject.SetActive(true);
                _inspectorUpgradeBtn.interactable = true;
                _inspectorUpgradeBtnText.text = $"Upgrade to T{_inspectedNode.Tier + 1} (${_inspectedNode.UpgradeCost:F0})";
            }
            else
            {
                _inspectorUpgradeBtn.gameObject.SetActive(true);
                _inspectorUpgradeBtn.interactable = false;
                _inspectorUpgradeBtnText.text = "Max Tier (T3)";
            }
        }

        if (_inspectorSellBtn != null && _inspectorSellBtnText != null)
        {
            if (_inspectedNode.PurchaseCost <= 0)
            {
                _inspectorSellBtn.gameObject.SetActive(false);
            }
            else
            {
                _inspectorSellBtn.gameObject.SetActive(true);
                _inspectorSellBtnText.text = $"Decommission (+${_inspectedNode.SellRefund:F0})";
            }
        }
    }

    public void HideNodeInspector()
    {
        _inspectedNode = null;
        if (_inspectorPanel != null)
        {
            _inspectorPanel.SetActive(false);
        }
    }

    public void ShowGameOverModal(string reason, float sessionTime, int successful, float goodput, float peakRps, float revenue)
    {
        if (_gameOverModal == null) return;
        Time.timeScale = 0f;
        _gameOverModal.SetActive(true);
        _gameOverModal.transform.SetAsLastSibling();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (_dockContainerObj != null) _dockContainerObj.SetActive(false);
        if (_dockLabelObj != null) _dockLabelObj.SetActive(false);
        if (_controlsHintObj != null) _controlsHintObj.SetActive(false);
        if (_speedControlsObj != null) _speedControlsObj.SetActive(false);
        if (_topMenuBtnObj != null) _topMenuBtnObj.SetActive(false);
        if (_inspectorPanel != null) _inspectorPanel.SetActive(false);
        if (_objectiveTrackerObj != null) _objectiveTrackerObj.SetActive(false);
        if (_waveIndicatorObj != null) _waveIndicatorObj.SetActive(false);
        if (_sparklineObj != null) _sparklineObj.SetActive(false);
        if (HudContainer != null) HudContainer.gameObject.SetActive(false);

        if (_gameOverReasonText != null)
        {
            _gameOverReasonText.text = $"<color=#F87171>{reason}</color>";
        }

        if (_gameOverStatsText != null)
        {
            int minutes = Mathf.FloorToInt(sessionTime / 60f);
            int seconds = Mathf.FloorToInt(sessionTime % 60f);
            _gameOverStatsText.text = $"<color=#94A3B8>Time Survived:</color> <b>{minutes:00}:{seconds:00}</b>\n" +
                                     $"<color=#94A3B8>Legitimate Requests Served:</color> <b>{successful:N0}</b>\n" +
                                     $"<color=#94A3B8>Peak Ingress Throughput:</color> <b>{peakRps:F0} RPS</b>\n" +
                                     $"<color=#94A3B8>Final Goodput SLA:</color> <b>{goodput:F1}%</b>\n" +
                                     $"<color=#94A3B8>Total Revenue Earned:</color> <color=#10B981><b>${revenue:N0}</b></color>";
        }
    }

    /// <summary>
    /// Highlights the active placement button slot in the bottom dock. Pass -1 to reset.
    /// </summary>
    public void SetActiveDockSlot(int activeIndex)
    {
        for (int i = 0; i < _dockSlotImages.Count; i++)
        {
            if (_dockSlotImages[i] == null) continue;
            if (i == activeIndex)
            {
                _dockSlotImages[i].color = new Color(0.12f, 0.36f, 0.62f, 0.98f);
                _dockSlotImages[i].transform.localScale = Vector3.one * 1.05f;
            }
            else
            {
                _dockSlotImages[i].color = new Color(0.06f, 0.09f, 0.16f, 0.92f);
                _dockSlotImages[i].transform.localScale = Vector3.one;
            }
        }

        // Auto-scroll horizontal quickbar to keep the armed node slot in view
        if (_dockScrollRect != null && activeIndex >= 0 && _dockSlotImages.Count > 1)
        {
            float targetNorm = Mathf.Clamp01((float)activeIndex / (_dockSlotImages.Count - 1));
            _dockScrollRect.horizontalNormalizedPosition = targetNorm;
        }
    }

    private void Update()
    {
        if (_alertObj != null && _alertObj.activeSelf)
        {
            _alertTimer -= Time.deltaTime;
            if (_alertTimer <= 0f)
            {
                _alertObj.SetActive(false);
            }
        }

        if (_inspectedNode != null && _inspectorPanel != null && _inspectorPanel.activeSelf)
        {
            UpdateNodeInspector();
        }

        if (NetworkTelemetry.Instance == null) return;

        for (int i = 0; i < Stats.Count && i < _instances.Count; i++)
        {
            _instances[i].text = FormatStat(Stats[i]);
        }

        ArrangeHorizontally();

        // Update speed indicator
        UpdateSpeedIndicator();

        // Update wave indicator
        UpdateWaveIndicator();

        // Update sparkline
        UpdateSparkline();

        // Update objective tracker for campaign mode
        UpdateObjectiveTracker();
    }

    private void ArrangeHorizontally()
    {
        float leftMargin = 270f;   // Margin reserved for BrandTitle (width 250 + 20)
        float rightMargin = 265f;  // Margin reserved for Menu + Speed buttons
        float containerWidth = (HudContainer != null && HudContainer.rect.width > 0f) ? HudContainer.rect.width : 1920f;
        float availableWidth = Mathf.Max(100f, containerWidth - leftMargin - rightMargin);

        float totalPreferredWidth = 0f;
        foreach (var text in _instances)
        {
            text.rectTransform.sizeDelta = new Vector2(text.preferredWidth, text.rectTransform.sizeDelta.y);
            totalPreferredWidth += text.preferredWidth;
        }

        float effectiveSpacing = Spacing;
        if (_instances.Count > 1)
        {
            float maxSpacing = (availableWidth - totalPreferredWidth) / (_instances.Count - 1);
            effectiveSpacing = Mathf.Clamp(Mathf.Min(Spacing, maxSpacing), 6f, 22f);
        }

        float totalWidth = totalPreferredWidth + effectiveSpacing * Mathf.Max(0, _instances.Count - 1);
        float startX = leftMargin + Mathf.Max(0f, (availableWidth - totalWidth) / 2f);

        foreach (var text in _instances)
        {
            text.rectTransform.anchoredPosition = new Vector2(startX, 0f);
            startX += text.preferredWidth + effectiveSpacing;
        }
    }

    private string FormatStat(HudStatEntry stat)
    {
        NetworkTelemetry t = NetworkTelemetry.Instance;
        switch (stat.Type)
        {
            case HudStatType.Budget:
                {
                    string color = t.Budget >= 0 ? GoodColor : BadColor;
                    return $"<color={color}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={color}><b>${t.Budget:N0}</b></color>";
                }
            case HudStatType.RPS:
                return $"<color={RpsColor}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={RpsColor}><b>{t.CurrentRPS:F0} <size=75%>RPS</size></b></color>";

            case HudStatType.Goodput:
                {
                    string color = t.GoodputPercentage >= 80f ? GoodColor
                                  : t.GoodputPercentage >= 50f ? WarnColor
                                  : BadColor;
                    return $"<color={color}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={color}><b>{t.GoodputPercentage:F1}%</b></color>";
                }
            case HudStatType.Reputation:
                {
                    string color = t.Reputation >= 80f ? RepColor
                                  : t.Reputation >= 50f ? WarnColor
                                  : BadColor;
                    return $"<color={color}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={color}><b>{t.Reputation:F0}%</b></color>";
                }
            case HudStatType.Drops:
                {
                    string color = t.TotalRequestsDropped > 0 ? DropsColor : ValueDimColor;
                    return $"<color={color}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={color}><b>{t.TotalRequestsDropped}</b></color>";
                }
            case HudStatType.Breaches:
                {
                    string color = t.TotalBreaches > 0 ? BadColor : ValueDimColor;
                    return $"<color={color}>●</color> <color={LabelColor}>{stat.Label}</color>  <color={color}><b>{t.TotalBreaches}</b></color>";
                }
            default:
                return $"{stat.Label}: ?";
        }
    }

    // ─── Speed Controls ──────────────────────────────

    private void CreateSpeedIndicator(Canvas canvas)
    {
        _speedControlsObj = new GameObject("SpeedControls", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        _speedControlsObj.transform.SetParent(canvas.transform, false);

        RectTransform rt = _speedControlsObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-16f, -10f);
        rt.sizeDelta = new Vector2(152f, 36f);

        UnityEngine.UI.Image bgImg = _speedControlsObj.GetComponent<UnityEngine.UI.Image>();
        bgImg.color = new Color(0.04f, 0.06f, 0.12f, 0.95f);
        if (HudContainer != null && HudContainer.TryGetComponent<UnityEngine.UI.Image>(out var hImg) && hImg.sprite != null)
        {
            bgImg.sprite = hImg.sprite;
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
        }

        var hlg = _speedControlsObj.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(6, 6, 2, 2);
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        // Decrease Speed Button
        CreateSpeedButton("<<", () => NetworkTelemetry.Instance?.CycleSpeedDown(), new Vector2(24f, 0f), out _);

        // Pause/Play Button
        CreateSpeedButton("||", () => NetworkTelemetry.Instance?.TogglePause(), new Vector2(28f, 0f), out _pauseBtnText);

        // Speed Display Text
        _speedText = Instantiate(StatTextTemplate, _speedControlsObj.transform);
        _speedText.gameObject.name = "SpeedText";
        _speedText.gameObject.SetActive(true);
        _speedText.fontSize = 14f;
        _speedText.alignment = TextAlignmentOptions.Center;
        _speedText.text = "1.0x";
        
        var le = _speedText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.preferredWidth = 45f;
        
        RectTransform trt = _speedText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;

        // Increase Speed Button
        CreateSpeedButton(">>", () => NetworkTelemetry.Instance?.CycleSpeedUp(), new Vector2(24f, 0f), out _);
    }

    private UnityEngine.UI.Button CreateSpeedButton(string label, UnityEngine.Events.UnityAction action, Vector2 size, out TMP_Text textComp)
    {
        GameObject btnObj = new GameObject("SpeedBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
        btnObj.transform.SetParent(_speedControlsObj.transform, false);

        var le = btnObj.GetComponent<UnityEngine.UI.LayoutElement>();
        le.preferredWidth = size.x;

        UnityEngine.UI.Image img = btnObj.GetComponent<UnityEngine.UI.Image>();
        img.color = new Color(0.12f, 0.22f, 0.38f, 0.8f);

        UnityEngine.UI.Button btn = btnObj.GetComponent<UnityEngine.UI.Button>();
        btn.onClick.AddListener(action);

        TMP_Text btnText = Instantiate(StatTextTemplate, btnObj.transform);
        btnText.gameObject.SetActive(true);
        btnText.fontSize = 12f;
        btnText.alignment = TextAlignmentOptions.Center;
        btnText.text = label;
        btnText.raycastTarget = false;
        
        RectTransform trt = btnText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;

        textComp = btnText;
        return btn;
    }

    private void UpdateSpeedIndicator()
    {
        if (_speedText == null || NetworkTelemetry.Instance == null) return;

        float speed = Time.timeScale > 0f ? NetworkTelemetry.Instance.CurrentSpeedMultiplier : 0f;
        if (speed == 0f)
        {
            _speedText.text = "<color=#F59E0B>PAUSED</color>";
            if (_pauseBtnText != null) _pauseBtnText.text = ">";
        }
        else
        {
            string color = speed > 1f ? "#38BDF8" : "#10B981";
            _speedText.text = $"<color={color}>{speed:F1}x</color>";
            if (_pauseBtnText != null) _pauseBtnText.text = "||";
        }
    }

    // ─── Wave Indicator ──────────────────────────────

    private void CreateWaveIndicator(Canvas canvas)
    {
        GameObject obj = new GameObject("WaveIndicator", typeof(RectTransform));
        obj.transform.SetParent(canvas.transform, false);
        _waveIndicatorObj = obj;
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(20f, -60f);
        rt.sizeDelta = new Vector2(320f, 36f);

        _waveIndicatorText = Instantiate(StatTextTemplate, obj.transform);
        _waveIndicatorText.gameObject.SetActive(true);
        _waveIndicatorText.fontSize = 14f;
        _waveIndicatorText.alignment = TextAlignmentOptions.MidlineLeft;
        _waveIndicatorText.raycastTarget = false;
        RectTransform trt = _waveIndicatorText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;
    }

    private void UpdateWaveIndicator()
    {
        if (_waveIndicatorText == null) return;

        if (WaveManager.Instance == null)
        {
            _waveIndicatorText.text = "<color=#475569>Wave Inactive</color>";
            return;
        }

        if (WaveManager.Instance.IsGracePeriod || WaveManager.Instance.CurrentWave == 0)
        {
            _waveIndicatorText.text = $"<color=#F59E0B>WARMING UP</color>  <color=#94A3B8>Wave 1 in</color> <color=#38BDF8><b>{WaveManager.Instance.GraceTimeRemaining:F0}s</b></color>";
            return;
        }

        int wave = WaveManager.Instance.CurrentWave;
        float progress = WaveManager.Instance.WaveProgress;
        float difficulty = WaveManager.Instance.DifficultyMultiplier;

        // Build progress bar: █░ characters
        int filled = Mathf.RoundToInt(progress * 10f);
        string bar = "";
        for (int i = 0; i < 10; i++)
            bar += i < filled ? "<color=#38BDF8>█</color>" : "<color=#1E293B>█</color>";

        string diffColor = difficulty < 2f ? "#10B981" : difficulty < 3f ? "#F59E0B" : "#EF4444";
        _waveIndicatorText.text = $"<color=#94A3B8>WAVE</color> <color=#E2E8F0><b>{wave}</b></color>  {bar}  <color={diffColor}>x{difficulty:F1}</color>";
    }

    // ─── RPS Sparkline ──────────────────────────────

    private void CreateSparkline(Canvas canvas)
    {
        GameObject container = new GameObject("Sparkline", typeof(RectTransform), typeof(Image));
        container.transform.SetParent(canvas.transform, false);
        _sparklineObj = container;

        RectTransform crt = container.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(1f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-20f, -56f);
        crt.sizeDelta = new Vector2(180f, 32f);

        Image bg = container.GetComponent<Image>();
        bg.color = new Color(0.03f, 0.05f, 0.10f, 0.70f);
        bg.raycastTarget = false;

        _sparklineBars = new Image[SparklineBarCount];
        float barWidth = 180f / SparklineBarCount;

        for (int i = 0; i < SparklineBarCount; i++)
        {
            GameObject barObj = new GameObject($"Bar_{i}", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(container.transform, false);

            RectTransform brt = barObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(0f, 0f);
            brt.pivot = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(i * barWidth, 1f);
            brt.sizeDelta = new Vector2(barWidth - 0.5f, 1f); // Start tiny

            Image barImg = barObj.GetComponent<Image>();
            barImg.color = new Color(0.22f, 0.74f, 0.97f, 0.8f);
            barImg.raycastTarget = false;
            _sparklineBars[i] = barImg;
        }
    }

    private void UpdateSparkline()
    {
        if (_sparklineBars == null || NetworkTelemetry.Instance == null) return;

        float[] history = NetworkTelemetry.Instance.RpsHistory;
        int latestIndex = NetworkTelemetry.Instance.RpsHistoryIndex;

        // Find max for scaling
        float maxRps = 1f;
        for (int i = 0; i < history.Length; i++)
            maxRps = Mathf.Max(maxRps, history[i]);

        float maxBarHeight = 30f;

        for (int i = 0; i < SparklineBarCount && i < history.Length; i++)
        {
            // Read oldest to newest
            int idx = (latestIndex + 1 + i) % history.Length;
            float val = history[idx];
            float normalizedHeight = (val / maxRps) * maxBarHeight;
            normalizedHeight = Mathf.Max(1f, normalizedHeight);

            RectTransform brt = _sparklineBars[i].rectTransform;
            brt.sizeDelta = new Vector2(brt.sizeDelta.x, normalizedHeight);

            // Color: dim for old, bright for recent
            float recency = (float)i / SparklineBarCount;
            _sparklineBars[i].color = Color.Lerp(
                new Color(0.15f, 0.40f, 0.60f, 0.4f),
                new Color(0.22f, 0.82f, 1f, 0.9f),
                recency);
        }
    }

    // ─── Top Menu Button ─────────────────────────────

    private void CreateTopMenuButton(Canvas canvas)
    {
        _topMenuBtnObj = new GameObject("TopMenuButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        _topMenuBtnObj.transform.SetParent(canvas.transform, false);

        RectTransform rt = _topMenuBtnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-176f, -10f);
        rt.sizeDelta = new Vector2(74f, 36f);

        UnityEngine.UI.Image img = _topMenuBtnObj.GetComponent<UnityEngine.UI.Image>();
        img.color = new Color(0.08f, 0.12f, 0.22f, 0.95f);
        if (HudContainer != null && HudContainer.TryGetComponent<UnityEngine.UI.Image>(out var hImg) && hImg.sprite != null)
        {
            img.sprite = hImg.sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
        }

        UnityEngine.UI.Button btn = _topMenuBtnObj.GetComponent<UnityEngine.UI.Button>();
        btn.onClick.AddListener(() =>
        {
            Time.timeScale = 1f;
            if (CampaignManager.Instance != null)
                CampaignManager.Instance.ReturnToMainMenu();
            else
                SceneManager.LoadScene("MainMenu");
        });

        TMP_Text btnText = Instantiate(StatTextTemplate, _topMenuBtnObj.transform);
        btnText.gameObject.SetActive(true);
        btnText.fontSize = 13f;
        btnText.alignment = TextAlignmentOptions.Center;
        btnText.text = "<color=#94A3B8><b>MENU</b></color>";
        btnText.raycastTarget = false;

        RectTransform trt = btnText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;
    }

    // ─── Campaign Objective Tracker ───────────────────

    private void CreateObjectiveTracker(Canvas canvas)
    {
        _objectiveTrackerObj = new GameObject("ObjectiveTracker", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        _objectiveTrackerObj.transform.SetParent(canvas.transform, false);

        RectTransform rt = _objectiveTrackerObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(20f, -100f);
        rt.sizeDelta = new Vector2(340f, 136f);

        UnityEngine.UI.Image img = _objectiveTrackerObj.GetComponent<UnityEngine.UI.Image>();
        img.color = new Color(0.03f, 0.05f, 0.10f, 0.92f);
        if (HudContainer != null && HudContainer.TryGetComponent<UnityEngine.UI.Image>(out var hImg) && hImg.sprite != null)
        {
            img.sprite = hImg.sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
        }

        _objectiveTrackerText = Instantiate(StatTextTemplate, _objectiveTrackerObj.transform);
        _objectiveTrackerText.gameObject.SetActive(true);
        _objectiveTrackerText.fontSize = 13f;
        _objectiveTrackerText.lineSpacing = 1.3f;
        _objectiveTrackerText.alignment = TextAlignmentOptions.TopLeft;
        _objectiveTrackerText.raycastTarget = false;

        RectTransform trt = _objectiveTrackerText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 10f);
        trt.offsetMax = new Vector2(-14f, -12f);

        bool isCampaign = CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Campaign;
        _objectiveTrackerObj.SetActive(isCampaign);
    }

    private void UpdateObjectiveTracker()
    {
        if (_objectiveTrackerObj == null || _objectiveTrackerText == null) return;

        if (CampaignManager.Instance == null || CampaignManager.Instance.CurrentMode != GameMode.Campaign || CampaignManager.Instance.CurrentLevel == null)
        {
            if (_objectiveTrackerObj.activeSelf) _objectiveTrackerObj.SetActive(false);
            return;
        }

        if (!_objectiveTrackerObj.activeSelf) _objectiveTrackerObj.SetActive(true);

        CampaignLevel lvl = CampaignManager.Instance.CurrentLevel;
        NetworkTelemetry telem = NetworkTelemetry.Instance;
        float currentGoodput = telem != null ? telem.GoodputPercentage : 100f;

        string reqColor = CampaignManager.Instance.SuccessfulRequests >= lvl.TargetSuccessfulRequests ? "#10B981" : "#FACC15";
        string goodputColor = currentGoodput >= lvl.TargetGoodputPercentage ? "#10B981" : "#EF4444";
        string breachColor = CampaignManager.Instance.Breaches <= lvl.MaxAllowedBreaches ? "#38BDF8" : "#EF4444";

        string blockLine = "";
        if (lvl.TargetBlockedAttacks > 0)
        {
            string blockColor = CampaignManager.Instance.BlockedAttacks >= lvl.TargetBlockedAttacks ? "#10B981" : "#FACC15";
            blockLine = $"\n• Block Attacks: <color={blockColor}><b>{CampaignManager.Instance.BlockedAttacks} / {lvl.TargetBlockedAttacks}</b></color>";
        }

        string timeLine = "";
        if (lvl.TimeLimitSeconds > 0)
        {
            float remaining = Mathf.Max(0f, lvl.TimeLimitSeconds - CampaignManager.Instance.LevelElapsedTime);
            string timeColor = remaining > 15f ? "#94A3B8" : "#EF4444";
            timeLine = $"\n• Deadline: <color={timeColor}><b>{remaining:F0}s remaining</b></color>";
        }

        _objectiveTrackerText.text = $"<color=#00E5FF><b>MISSION: {lvl.LevelTitle.ToUpper()}</b></color>\n" +
                                     $"• Serve Payloads: <color={reqColor}><b>{CampaignManager.Instance.SuccessfulRequests} / {lvl.TargetSuccessfulRequests}</b></color>" +
                                     blockLine +
                                     $"\n• Target Goodput: <color={goodputColor}><b>{currentGoodput:F1}% / {lvl.TargetGoodputPercentage:F0}%</b></color>\n" +
                                     $"• Security Breaches: <color={breachColor}><b>{CampaignManager.Instance.Breaches} / {lvl.MaxAllowedBreaches} Max</b></color>" +
                                     timeLine;
    }

    // ─── Campaign Victory Modal ───────────────────────

    private void CreateVictoryModal(Canvas canvas)
    {
        _victoryModal = new GameObject("VictoryModal", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        _victoryModal.transform.SetParent(canvas.transform, false);

        RectTransform modalRt = _victoryModal.GetComponent<RectTransform>();
        modalRt.anchorMin = Vector2.zero;
        modalRt.anchorMax = Vector2.one;
        modalRt.sizeDelta = Vector2.zero;
        modalRt.anchoredPosition = Vector2.zero;

        UnityEngine.UI.Image backdrop = _victoryModal.GetComponent<UnityEngine.UI.Image>();
        backdrop.color = new Color(0.02f, 0.03f, 0.06f, 0.95f);

        // Center card
        GameObject cardObj = new GameObject("VictoryCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        cardObj.transform.SetParent(_victoryModal.transform, false);

        RectTransform cardRt = cardObj.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(560f, 440f);

        UnityEngine.UI.Image cardImg = cardObj.GetComponent<UnityEngine.UI.Image>();
        cardImg.color = new Color(0.05f, 0.09f, 0.16f, 0.98f);
        if (HudContainer != null && HudContainer.TryGetComponent<UnityEngine.UI.Image>(out var hImg) && hImg.sprite != null)
        {
            cardImg.sprite = hImg.sprite;
            cardImg.type = UnityEngine.UI.Image.Type.Sliced;
        }

        // Header Title
        GameObject headerObj = new GameObject("VictoryHeader", typeof(RectTransform));
        headerObj.transform.SetParent(cardObj.transform, false);
        RectTransform headRt = headerObj.GetComponent<RectTransform>();
        headRt.anchorMin = new Vector2(0f, 1f);
        headRt.anchorMax = new Vector2(1f, 1f);
        headRt.pivot = new Vector2(0.5f, 1f);
        headRt.anchoredPosition = new Vector2(0f, -22f);
        headRt.sizeDelta = new Vector2(-40f, 40f);

        _victoryTitleText = Instantiate(StatTextTemplate, headerObj.transform);
        _victoryTitleText.gameObject.SetActive(true);
        _victoryTitleText.fontSize = 22f;
        _victoryTitleText.alignment = TextAlignmentOptions.Center;
        _victoryTitleText.text = "<color=#10B981><b>★ MISSION ACCOMPLISHED ★</b></color>";
        RectTransform htrt = _victoryTitleText.rectTransform;
        htrt.anchorMin = Vector2.zero;
        htrt.anchorMax = Vector2.one;
        htrt.sizeDelta = Vector2.zero;
        htrt.anchoredPosition = Vector2.zero;

        // Stars Row Text
        GameObject starsObj = new GameObject("StarsRow", typeof(RectTransform));
        starsObj.transform.SetParent(cardObj.transform, false);
        RectTransform starsRt = starsObj.GetComponent<RectTransform>();
        starsRt.anchorMin = new Vector2(0f, 1f);
        starsRt.anchorMax = new Vector2(1f, 1f);
        starsRt.pivot = new Vector2(0.5f, 1f);
        starsRt.anchoredPosition = new Vector2(0f, -66f);
        starsRt.sizeDelta = new Vector2(-40f, 36f);

        _victoryStarsText = Instantiate(StatTextTemplate, starsObj.transform);
        _victoryStarsText.gameObject.SetActive(true);
        _victoryStarsText.fontSize = 26f;
        _victoryStarsText.alignment = TextAlignmentOptions.Center;
        _victoryStarsText.text = "<color=#FACC15>★ ★ ★</color>";
        RectTransform strt = _victoryStarsText.rectTransform;
        strt.anchorMin = Vector2.zero;
        strt.anchorMax = Vector2.one;
        strt.sizeDelta = Vector2.zero;
        strt.anchoredPosition = Vector2.zero;

        // Stats Text
        GameObject statsObj = new GameObject("StatsDetails", typeof(RectTransform));
        statsObj.transform.SetParent(cardObj.transform, false);
        RectTransform sRt = statsObj.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0f, 1f);
        sRt.anchorMax = new Vector2(1f, 1f);
        sRt.pivot = new Vector2(0.5f, 1f);
        sRt.anchoredPosition = new Vector2(0f, -112f);
        sRt.sizeDelta = new Vector2(-60f, 190f);

        _victoryStatsText = Instantiate(StatTextTemplate, statsObj.transform);
        _victoryStatsText.gameObject.SetActive(true);
        _victoryStatsText.fontSize = 13.5f;
        _victoryStatsText.alignment = TextAlignmentOptions.TopLeft;
        _victoryStatsText.lineSpacing = 16f;
        RectTransform vstrt = _victoryStatsText.rectTransform;
        vstrt.anchorMin = Vector2.zero;
        vstrt.anchorMax = Vector2.one;
        vstrt.sizeDelta = Vector2.zero;
        vstrt.anchoredPosition = Vector2.zero;

        // Buttons Container
        GameObject btnRowObj = new GameObject("ButtonRow", typeof(RectTransform));
        btnRowObj.transform.SetParent(cardObj.transform, false);
        RectTransform brRt = btnRowObj.GetComponent<RectTransform>();
        brRt.anchorMin = new Vector2(0.5f, 0f);
        brRt.anchorMax = new Vector2(0.5f, 0f);
        brRt.pivot = new Vector2(0.5f, 0f);
        brRt.anchoredPosition = new Vector2(0f, 22f);
        brRt.sizeDelta = new Vector2(500f, 44f);

        // Next Level Button
        CreateModalButton(btnRowObj.transform, "NEXT LEVEL", new Vector2(-170f, 0f), new Vector2(150f, 44f), new Color(0.06f, 0.45f, 0.28f, 1f), cardImg.sprite, () =>
        {
            Time.timeScale = 1f;
            CampaignManager.Instance?.StartNextLevel();
        });

        // Replay Button
        CreateModalButton(btnRowObj.transform, "REPLAY", new Vector2(0f, 0f), new Vector2(150f, 44f), new Color(0.12f, 0.30f, 0.52f, 1f), cardImg.sprite, () =>
        {
            Time.timeScale = 1f;
            CampaignManager.Instance?.RestartCurrentLevel();
        });

        // Main Menu Button
        CreateModalButton(btnRowObj.transform, "MAIN MENU", new Vector2(170f, 0f), new Vector2(150f, 44f), new Color(0.20f, 0.16f, 0.28f, 1f), cardImg.sprite, () =>
        {
            Time.timeScale = 1f;
            CampaignManager.Instance?.ReturnToMainMenu();
        });

        _victoryModal.SetActive(false);
    }

    private UnityEngine.UI.Button CreateModalButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, Sprite sprite, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(label + "Btn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        UnityEngine.UI.Image img = btnObj.GetComponent<UnityEngine.UI.Image>();
        img.color = bgColor;
        if (sprite != null) { img.sprite = sprite; img.type = UnityEngine.UI.Image.Type.Sliced; }

        UnityEngine.UI.Button btn = btnObj.GetComponent<UnityEngine.UI.Button>();
        btn.onClick.AddListener(onClick);

        TMP_Text txt = Instantiate(StatTextTemplate, btnObj.transform);
        txt.gameObject.SetActive(true);
        txt.fontSize = 12.5f;
        txt.alignment = TextAlignmentOptions.Center;
        txt.text = $"<b>{label}</b>";
        txt.raycastTarget = false;

        RectTransform trt = txt.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        trt.anchoredPosition = Vector2.zero;

        return btn;
    }

    public void ShowVictoryModal(string title, int stars, int completed, float goodput, float time)
    {
        if (_victoryModal == null) return;
        Time.timeScale = 0f;
        _victoryModal.SetActive(true);
        _victoryModal.transform.SetAsLastSibling();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (_dockContainerObj != null) _dockContainerObj.SetActive(false);
        if (_dockLabelObj != null) _dockLabelObj.SetActive(false);
        if (_controlsHintObj != null) _controlsHintObj.SetActive(false);
        if (_speedControlsObj != null) _speedControlsObj.SetActive(false);
        if (_topMenuBtnObj != null) _topMenuBtnObj.SetActive(false);
        if (_inspectorPanel != null) _inspectorPanel.SetActive(false);
        if (_objectiveTrackerObj != null) _objectiveTrackerObj.SetActive(false);
        if (_waveIndicatorObj != null) _waveIndicatorObj.SetActive(false);
        if (_sparklineObj != null) _sparklineObj.SetActive(false);
        if (HudContainer != null) HudContainer.gameObject.SetActive(false);

        if (_victoryTitleText != null)
        {
            _victoryTitleText.text = $"<color=#10B981><b>★ {title.ToUpper()} COMPLETED! ★</b></color>";
        }

        if (_victoryStarsText != null)
        {
            string starStr = "";
            for (int i = 0; i < 3; i++)
            {
                starStr += i < stars ? "<color=#FACC15>★</color> " : "<color=#334155>★</color> ";
            }
            _victoryStarsText.text = starStr.TrimEnd();
        }

        if (_victoryStatsText != null)
        {
            int min = Mathf.FloorToInt(time / 60f);
            int sec = Mathf.FloorToInt(time % 60f);
            string starDesc = stars == 3 ? "<color=#10B981>Exceptional Architecture (3/3 Stars)</color>"
                            : stars == 2 ? "<color=#38BDF8>Solid Performance (2/3 Stars)</color>"
                            : "<color=#FACC15>Objective Passed (1/3 Stars)</color>";

            _victoryStatsText.text = $"<color=#94A3B8>Performance Assessment:</color> <b>{starDesc}</b>\n" +
                                     $"<color=#94A3B8>Total Reqs Served:</color> <b>{completed:N0}</b>\n" +
                                     $"<color=#94A3B8>Final Goodput SLA:</color> <color=#10B981><b>{goodput:F1}%</b></color>\n" +
                                     $"<color=#94A3B8>Completion Time:</color> <b>{min:00}:{sec:00}</b>\n" +
                                     $"<color=#94A3B8>Infrastructure Integrity:</color> <color=#10B981>100% OPERATIONAL</color>";
        }
    }

    // ─── Environment Setup ───────────────────────────

    /// <summary>
    /// Sets up dark cyber atmosphere: skybox color, fog, and ambient lighting.
    /// </summary>
    private void SetupEnvironment()
    {
        // Dark navy skybox / clear color
        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.012f, 0.024f, 0.055f, 1f);
        }

        // Dark atmospheric fog
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.02f, 0.04f, 0.08f, 1f);

        // Dim ambient for darker feel — nodes' own colors pop more
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.14f, 0.20f, 1f);
    }
}
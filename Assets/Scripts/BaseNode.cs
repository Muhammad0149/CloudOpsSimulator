using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>Architectural tier a node belongs to. Used for UI grouping and descriptions.</summary>
public enum NodeCategory { Ingress, Security, Routing, Compute, Data, Messaging }

public abstract partial class BaseNode : MonoBehaviour
{
    // ─── Global Registry ─────────────────────────────
    // Cheaper and safer than FindObjectsByType: ghost previews are never registered.
    private static readonly List<BaseNode> _allNodes = new List<BaseNode>();
    public static IReadOnlyList<BaseNode> AllNodes => _allNodes;

    /// <summary>When false (default) per-request Debug.Log spam is suppressed for performance.</summary>
    public static bool VerboseLogging = false;

    [Header("Node Configuration")]
    public string NodeName = "Base Node";
    public Color NodeColor = Color.white;
    public int MaxQueueCapacity = 10;
    public float ProcessingRatePerSecond = 2f;
    public int CurrentQueueCount => IncomingQueue.Count;
    public float QueueFill => MaxQueueCapacity > 0 ? Mathf.Clamp01((float)CurrentQueueCount / MaxQueueCapacity) : 0f;

    [Header("Connections")]
    public List<BaseNode> OutputNodes = new List<BaseNode>();

    protected Queue<NetworkRequest> IncomingQueue = new Queue<NetworkRequest>();
    protected float ProcessingTimer = 0f;

    [Header("Economy & Lifecycle")]
    public float PurchaseCost = 200f;
    public float BaseUpkeepPerMinute = 15f;
    public int Tier = 1;

    protected virtual float DefaultPurchaseCost => 200f;
    protected virtual float DefaultBaseUpkeep => 15f;

    /// <summary>Effective purchase cost this node type will charge (mirrors the Awake default logic).</summary>
    public float GetEffectivePurchaseCost()
    {
        return (PurchaseCost == 200f && DefaultPurchaseCost != 200f) ? DefaultPurchaseCost : PurchaseCost;
    }

    public const int MaxTier = 3;
    public bool CanUpgrade => Tier < MaxTier && PurchaseCost > 0f;
    public float UpgradeCost => PurchaseCost * 0.75f * Tier;
    public float SellRefund => PurchaseCost * 0.6f * Tier * (0.5f + 0.5f * HealthShare); // damaged hardware sells for less

    public virtual float GetCurrentUpkeepPerMinute() => BaseUpkeepPerMinute * Tier;

    // ─── Live Statistics (shown in the Node Inspector) ─────
    public int TotalCompleted { get; private set; }
    public int TotalForwarded { get; private set; }
    public int TotalDropped { get; private set; }
    public int TotalBlocked { get; private set; }
    public int TotalBreaches { get; private set; }

    /// <summary>Requests that arrived here since the scene was loaded, including those a full queue turned away.</summary>
    public int TotalReceived { get; private set; }

    /// <summary>One upgrade makes a node this much faster.</summary>
    public const float UpgradeSpeedFactor = 1.4f;

    // ─── Type Metadata (override per node) ───────────
    public virtual NodeCategory Category => NodeCategory.Compute;

    /// <summary>One-line educational description used by tooltips and the inspector.</summary>
    public virtual string Description => "";

    /// <summary>
    /// True when this node is the natural destination for a request type (e.g. Database for Writes).
    /// Upstream routers send traffic to serving nodes first.
    /// </summary>
    public virtual bool Serves(RequestType type) => false;

    /// <summary>
    /// False when this node can never do anything useful with the request type
    /// (e.g. Storage receiving a Write). Routers skip such nodes entirely.
    /// </summary>
    public virtual bool Accepts(RequestType type) => true;

    /// <summary>Terminal nodes complete traffic and never forward it.</summary>
    public virtual bool IsTerminal => false;

    // Visual Mesh Reference
    private Renderer _nodeRenderer;
    private MaterialPropertyBlock _propBlock;

    // Floating World-Space Label
    private GameObject _labelRoot;
    private const float LabelWorldScale = 0.01f; // canvas units -> world units
    private const float LabelHeight = 1.25f;      // world units above the node pivot
    private TMP_Text _labelNameText;
    private Image _queueFillBar;
    private Image _queueFillBarBg;
    private TMP_Text _labelQueueText;
    private Image _healthBar;
    private GameObject _healthBarRoot;

    // Glowing base plate (load indicator)
    private GameObject _basePlate;
    private Renderer _basePlateRenderer;
    private MaterialPropertyBlock _basePlateBlock;

    // Hover Glow (driven by TooltipManager raycasts; OnMouseEnter does not fire with the new Input System)
    private bool _isHovered = false;
    private bool _wasHovered = false;

    // Scale handling
    private Vector3 _baseScale = Vector3.one;
    public Vector3 BaseScale => _baseScale;

    // Routing
    private int _rrCursor = 0;
    private static readonly List<BaseNode> _tierServing = new List<BaseNode>();
    private static readonly List<BaseNode> _tierAccepting = new List<BaseNode>();

    // Subclasses override this to say what they should be called by default.
    protected virtual string DefaultNodeName => "Base Node";
    protected virtual Color DefaultNodeColor => Color.white;

    protected virtual void Awake()
    {
        // Only replace the name if it's still the untouched base default —
        // anything typed in manually in the Inspector is left alone.
        if (string.IsNullOrWhiteSpace(NodeName) || NodeName == "Base Node")
        {
            NodeName = DefaultNodeName;
        }

        if (NodeColor == Color.white)
        {
            NodeColor = DefaultNodeColor;
        }

        PurchaseCost = GetEffectivePurchaseCost();

        if (BaseUpkeepPerMinute == 15f && DefaultBaseUpkeep != 15f)
        {
            BaseUpkeepPerMinute = DefaultBaseUpkeep;
        }

        _baseScale = transform.localScale;

        _nodeRenderer = GetComponent<Renderer>();
        if (_nodeRenderer != null)
        {
            _propBlock = new MaterialPropertyBlock();
            _nodeRenderer.GetPropertyBlock(_propBlock);
            ApplyBodyColor(NodeColor);
        }

        CreateFloatingLabel();
        CreateBasePlate();
    }

    protected virtual void OnEnable()
    {
        if (!_allNodes.Contains(this)) _allNodes.Add(this);
        if (_labelRoot != null) _labelRoot.SetActive(true);
    }

    protected virtual void OnDisable()
    {
        _allNodes.Remove(this);
        if (_labelRoot != null) _labelRoot.SetActive(false);
    }

    protected virtual void Start()
    {
        // Elastic spawn animation: scale from zero to full
        transform.localScale = Vector3.zero;
        StartCoroutine(AnimateSpawnIn());
    }

    /// <summary>Overrides the resting scale (used when cloning a node mid-animation).</summary>
    public void SetBaseScale(Vector3 scale)
    {
        _baseScale = scale;
    }

    private System.Collections.IEnumerator AnimateSpawnIn()
    {
        float elapsed = 0f;
        float duration = 0.45f;

        while (elapsed < duration && !GameSettings.ReduceMotion)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Elastic overshoot curve
            float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.30f * (1f - t);
            float scale = Mathf.Min(t / 0.75f, 1f) * overshoot;
            transform.localScale = _baseScale * Mathf.Max(0.001f, scale);
            yield return null;
        }

        transform.localScale = _baseScale;

        // Spawn particle burst
        VFXManager.Instance?.SpawnParticleBurst(transform.position, NodeColor, 10, 1.5f, 0.06f);
    }

    private void ApplyBodyColor(Color c)
    {
        if (_nodeRenderer == null || _propBlock == null) return;
        _propBlock.SetColor("_BaseColor", c);
        _propBlock.SetColor("_Color", c);
        _nodeRenderer.SetPropertyBlock(_propBlock);
    }

    // ─── Floating Label ──────────────────────────────

    /// <summary>
    /// Creates a world-space Canvas label floating above the node showing
    /// name, tier badge, and a live queue fill bar.
    /// </summary>
    private void CreateFloatingLabel()
    {
        // Not parented to the node: the node mesh is often non-uniformly scaled (flat Storage,
        // thin Load Balancer) and would stretch the billboard. Update() keeps it above the node.
        _labelRoot = new GameObject($"Label_{NodeName}");
        _labelRoot.transform.position = transform.position + Vector3.up * LabelHeight;

        Canvas canvas = _labelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRt = _labelRoot.GetComponent<RectTransform>();
        // 260x76 canvas units at 0.01 scale = a 2.6 x 0.76 world-unit plate (readable at default zoom).
        canvasRt.sizeDelta = new Vector2(260f, 76f);
        canvasRt.localScale = Vector3.one * LabelWorldScale;

        // Disable raycasting so labels don't block node clicks
        CanvasGroup cg = _labelRoot.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        GameObject bgObj = new GameObject("LabelBg", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.sizeDelta = Vector2.zero;
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.sprite = UIFactory.RoundedSprite;
        bgImg.type = Image.Type.Sliced;
        bgImg.pixelsPerUnitMultiplier = 3f;
        bgImg.color = new Color(0.03f, 0.05f, 0.10f, 0.82f);
        bgImg.raycastTarget = false;

        GameObject nameObj = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform nameRt = nameObj.GetComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0f, 0.40f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.sizeDelta = Vector2.zero;

        _labelNameText = nameObj.GetComponent<TextMeshProUGUI>();
        _labelNameText.alignment = TextAlignmentOptions.Center;
        _labelNameText.fontSize = 28f;
        _labelNameText.raycastTarget = false;
        _labelNameText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelNameText.overflowMode = TextOverflowModes.Overflow;
        RefreshLabel();

        GameObject qBarBgObj = new GameObject("QueueBarBg", typeof(RectTransform), typeof(Image));
        qBarBgObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform qBarBgRt = qBarBgObj.GetComponent<RectTransform>();
        qBarBgRt.anchorMin = new Vector2(0.1f, 0.12f);
        qBarBgRt.anchorMax = new Vector2(0.9f, 0.30f);
        qBarBgRt.sizeDelta = Vector2.zero;
        _queueFillBarBg = qBarBgObj.GetComponent<Image>();
        _queueFillBarBg.color = new Color(0.15f, 0.18f, 0.25f, 0.70f);
        _queueFillBarBg.raycastTarget = false;

        GameObject qBarObj = new GameObject("QueueBarFill", typeof(RectTransform), typeof(Image));
        qBarObj.transform.SetParent(qBarBgObj.transform, false);
        RectTransform qBarRt = qBarObj.GetComponent<RectTransform>();
        qBarRt.anchorMin = Vector2.zero;
        qBarRt.anchorMax = new Vector2(0f, 1f);
        qBarRt.sizeDelta = Vector2.zero;
        _queueFillBar = qBarObj.GetComponent<Image>();
        _queueFillBar.color = UIFactory.Emerald;
        _queueFillBar.raycastTarget = false;

        GameObject qTextObj = new GameObject("QueueText", typeof(RectTransform), typeof(TextMeshProUGUI));
        qTextObj.transform.SetParent(qBarBgObj.transform, false);
        RectTransform qTextRt = qTextObj.GetComponent<RectTransform>();
        qTextRt.anchorMin = Vector2.zero;
        qTextRt.anchorMax = Vector2.one;
        qTextRt.sizeDelta = Vector2.zero;
        _labelQueueText = qTextObj.GetComponent<TextMeshProUGUI>();
        _labelQueueText.alignment = TextAlignmentOptions.Center;
        _labelQueueText.fontSize = 16f;
        _labelQueueText.raycastTarget = false;
        _labelQueueText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelQueueText.color = new Color(0.88f, 0.91f, 0.96f, 0.95f);

        // Thin health bar along the bottom edge, only shown while the node is damaged.
        Image healthBg = UIFactory.CreatePanel(_labelRoot.transform, "HealthBarBg", new Color(0.15f, 0.05f, 0.07f, 0.9f), false, false);
        healthBg.rectTransform.anchorMin = new Vector2(0.1f, 0.02f);
        healthBg.rectTransform.anchorMax = new Vector2(0.9f, 0.09f);
        healthBg.rectTransform.sizeDelta = Vector2.zero;
        _healthBar = UIFactory.CreatePanel(healthBg.transform, "HealthBarFill", UIFactory.Emerald, false, false);
        _healthBar.rectTransform.anchorMin = Vector2.zero;
        _healthBar.rectTransform.anchorMax = Vector2.one;
        _healthBar.rectTransform.sizeDelta = Vector2.zero;
        _healthBarRoot = healthBg.gameObject;
        _healthBarRoot.SetActive(false);

        // Traffic-mix row above the plate: one coloured shape per request type passing through.
        GameObject mixObj = new GameObject("MixText", typeof(RectTransform), typeof(TextMeshProUGUI));
        mixObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform mixRt = mixObj.GetComponent<RectTransform>();
        mixRt.anchorMin = new Vector2(-0.2f, 1.02f);
        mixRt.anchorMax = new Vector2(1.2f, 1.5f);
        mixRt.sizeDelta = Vector2.zero;
        _labelMixText = mixObj.GetComponent<TextMeshProUGUI>();
        _labelMixText.alignment = TextAlignmentOptions.Center;
        _labelMixText.fontSize = 30f;
        _labelMixText.characterSpacing = 8f;
        _labelMixText.raycastTarget = false;
        _labelMixText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelMixText.text = "";
    }

    /// <summary>
    /// Refreshes the label text content (call after upgrade, undo or name change).
    /// </summary>
    public void RefreshLabel()
    {
        if (_labelNameText == null) return;

        string hexColor = ColorUtility.ToHtmlStringRGB(NodeColor);
        string tierBadge = PurchaseCost > 0 ? $" <color=#FACC15><size=75%>T{Tier}</size></color>" : "";
        _labelNameText.text = $"<color=#{hexColor}><b>{NodeName}</b></color>{tierBadge}";
    }

    /// <summary>Text shown inside the label's queue bar. Generators show their RPS instead.</summary>
    protected virtual string GetLabelStatusText() => $"{CurrentQueueCount}/{MaxQueueCapacity}";

    /// <summary>0-1 fill displayed by the label bar.</summary>
    protected virtual float GetLabelFill() => QueueFill;

    private void UpdateQueueBar()
    {
        if (_queueFillBar == null || _queueFillBarBg == null) return;

        float fillPercent = GetLabelFill();
        _queueFillBar.rectTransform.anchorMax = new Vector2(fillPercent, 1f);
        _queueFillBar.color = UIFactory.LoadColor(fillPercent);

        if (_labelQueueText != null)
        {
            _labelQueueText.text = IsRepairing ? "REPAIRING" : RansomwareLabel ?? (IsFailed ? "OFFLINE" : GetLabelStatusText());
        }

        if (IsRepairing)
        {
            _queueFillBar.rectTransform.anchorMax = new Vector2(1f - Mathf.Clamp01(_repairTimer / Mathf.Max(0.01f, _repairDuration)), 1f);
            _queueFillBar.color = UIFactory.Amber;
        }

        if (_healthBarRoot != null)
        {
            bool damaged = CanFail && Health < MaxHealth - 0.5f;
            if (_healthBarRoot.activeSelf != damaged) _healthBarRoot.SetActive(damaged);
            if (damaged)
            {
                _healthBar.rectTransform.anchorMax = new Vector2(HealthShare, 1f);
                _healthBar.color = UIFactory.LoadColor(1f - HealthShare);
            }
        }

        // Glyphs of the request types flowing through this node, refreshed a few times a second.
        if (_labelMixText != null && Time.unscaledTime >= _nextMixRefresh)
        {
            _nextMixRefresh = Time.unscaledTime + 0.3f;
            string mix = GetTrafficMixText(true);
            if (_labelMixText.text != mix) _labelMixText.text = mix;
        }
    }

    private TextMeshProUGUI _labelMixText;
    private float _nextMixRefresh;

    // ─── Base Plate ──────────────────────────────────

    private void CreateBasePlate()
    {
        _basePlate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _basePlate.name = "BasePlate";
        if (_basePlate.TryGetComponent<Collider>(out var col)) Destroy(col);
        _basePlate.transform.SetParent(transform, false);

        // Sit flush on the floor regardless of the node's own scale.
        Vector3 s = transform.localScale;
        float sx = s.x > 0.001f ? 1f / s.x : 1f;
        float sy = s.y > 0.001f ? 1f / s.y : 1f;
        float sz = s.z > 0.001f ? 1f / s.z : 1f;
        _basePlate.transform.localScale = new Vector3(1.55f * sx, 0.015f * sy, 1.55f * sz);
        _basePlate.transform.localPosition = new Vector3(0f, (-transform.position.y + 0.02f) * sy, 0f);

        _basePlateRenderer = _basePlate.GetComponent<Renderer>();
        UIFactory.UseNodeMaterial(_basePlateRenderer, this);
        _basePlateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _basePlateBlock = new MaterialPropertyBlock();
        UpdateBasePlate();
    }

    private void UpdateBasePlate()
    {
        if (_basePlateRenderer == null) return;

        float fill = QueueFill;
        Color baseCol = Color.Lerp(new Color(0.05f, 0.08f, 0.14f), NodeColor, 0.30f);
        Color c = baseCol;
        if (IsFailed)
        {
            float blink = GameSettings.ReduceMotion ? 1f : Mathf.PingPong(Time.unscaledTime * 1.5f, 1f);
            c = Color.Lerp(new Color(0.10f, 0.02f, 0.03f), new Color(0.80f, 0.12f, 0.12f), blink);
        }
        else if (IsIsolated)
        {
            c = Color.Lerp(baseCol, UIFactory.Accent, 0.5f);
        }
        else if (IsInfected)
        {
            float beat = 0.5f + 0.5f * Mathf.Sin(GameSettings.MotionTime * 5f);
            c = Color.Lerp(baseCol, RequestTypeInfo.GetColor(RequestType.Malicious), 0.55f + 0.4f * beat);
        }
        else if (fill > 0.75f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(GameSettings.MotionTime * 8f);
            c = Color.Lerp(baseCol, UIFactory.Rose, 0.45f + 0.4f * pulse);
        }
        else if (_isSelected)
        {
            c = Color.Lerp(baseCol, new Color(0.22f, 0.82f, 1f), 0.45f);
        }

        _basePlateRenderer.GetPropertyBlock(_basePlateBlock);
        _basePlateBlock.SetColor("_BaseColor", c);
        _basePlateBlock.SetColor("_Color", c);
        _basePlateRenderer.SetPropertyBlock(_basePlateBlock);
    }

    // ─── Upgrade / Sell ──────────────────────────────

    public virtual bool TryUpgrade()
    {
        if (!CanUpgrade) return false;
        if (IsFailed)
        {
            HUDManager.Instance?.ShowError($"{NodeName} is offline — repair it before upgrading", AlertType.Warning);
            return false;
        }
        float cost = UpgradeCost;
        if (NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget < cost)
        {
            HUDManager.Instance?.ShowError($"Need ${cost:N0} to upgrade {NodeName}", AlertType.Warning);
            return false;
        }

        UndoManager.Instance?.RecordUpgrade(this, cost, Tier, MaxQueueCapacity, ProcessingRatePerSecond);

        NetworkTelemetry.Instance.DeductCost(cost, CostType.Upgrades);
        Tier++;
        MaxQueueCapacity = Mathf.RoundToInt(MaxQueueCapacity * 1.5f);
        ProcessingRatePerSecond = Mathf.Round((ProcessingRatePerSecond * UpgradeSpeedFactor) * 10f) / 10f;

        SoundManager.Play(Sound.NodeUpgrade);
        StartCoroutine(AnimateUpgradePulse());
        RefreshLabel();
        VFXManager.Instance?.SpawnFloatingText(transform.position, $"UPGRADED T{Tier}", new Color(0.98f, 0.80f, 0.08f));
        Debug.Log($"[UPGRADE] {NodeName} upgraded to Tier {Tier}. Queue: {MaxQueueCapacity}, Rate: {ProcessingRatePerSecond:F1}/s");
        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    private System.Collections.IEnumerator AnimateUpgradePulse()
    {
        float elapsed = 0f;
        while (elapsed < 0.35f && !GameSettings.ReduceMotion)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / 0.35f;
            float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localScale = _baseScale * s;
            yield return null;
        }
        transform.localScale = _baseScale;
    }

    /// <summary>The player sells this node.</summary>
    public void Sell()
    {
        SoundManager.Play(SellRefund > 0f ? Sound.NodeSell : Sound.UiBack);
        Decommission();
    }

    public virtual void Decommission()
    {
        float refund = SellRefund;
        if (refund > 0f)
        {
            NetworkTelemetry.Instance?.AddSale(refund);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"SOLD +${refund:N0}", new Color(0.6f, 0.75f, 0.95f));
        }
        Debug.Log($"[DECOMMISSION] Removed {NodeName} (T{Tier}) for +${refund:N0} refund.");

        RemoveFromTopology(this);
        VFXManager.Instance?.SpawnParticleBurst(transform.position, NodeColor, 14, 2f, 0.07f);
        Destroy(gameObject);
    }

    /// <summary>
    /// Severs every cable to and from a node and removes it from all upstream routing tables.
    /// </summary>
    public static void RemoveFromTopology(BaseNode node)
    {
        if (node == null) return;

        for (int i = 0; i < _allNodes.Count; i++)
        {
            BaseNode other = _allNodes[i];
            if (other != null && other != node) other.OutputNodes.Remove(node);
        }

        CableLink.DestroyCablesFor(node);
    }

    // ─── Wiring ──────────────────────────────────────

    /// <summary>Adds a routing edge and its physical cable.</summary>
    public void ConnectTo(BaseNode target)
    {
        if (target == null || OutputNodes.Contains(target)) return;
        OutputNodes.Add(target);
        CableLink.Create(this, target);
    }

    /// <summary>Removes a routing edge and its physical cable.</summary>
    public void DisconnectFrom(BaseNode target)
    {
        if (target == null) return;
        OutputNodes.Remove(target);
        CableLink.DestroyCable(this, target);
    }

    /// <summary>Removes every outgoing connection from this node.</summary>
    public int DisconnectAllOutputs()
    {
        int count = 0;
        for (int i = OutputNodes.Count - 1; i >= 0; i--)
        {
            BaseNode target = OutputNodes[i];
            OutputNodes.RemoveAt(i);
            if (target != null)
            {
                CableLink.DestroyCable(this, target);
                count++;
            }
        }
        return count;
    }

    public int ValidOutputCount
    {
        get
        {
            int c = 0;
            foreach (var n in OutputNodes) if (n != null) c++;
            return c;
        }
    }

    public int CountUpstreamNodes()
    {
        int c = 0;
        foreach (var n in _allNodes)
            if (n != null && n != this && n.OutputNodes.Contains(this)) c++;
        return c;
    }

    // ─── Request Intake ──────────────────────────────

    /// <summary>
    /// Attempts to enqueue a request. Returns false when the queue is full.
    /// Refusal is NOT counted as a drop here: the sender decides whether to try
    /// another route, divert to a Dead-Letter Queue, or drop.
    /// </summary>
    // ─── Traffic Mix ─────────────────────────────────

    private readonly float[] _recentMix = new float[RequestTypeInfo.All.Length];
    private const float MixHalfLifeSeconds = 6f;

    /// <summary>Counts a request of this type passing through the node (decays over a few seconds).</summary>
    public void RecordTraffic(RequestType type)
    {
        int i = (int)type;
        if (i >= 0 && i < _recentMix.Length) _recentMix[i] += 1f;
    }

    /// <summary>Recent share (0-1) of a request type among the traffic this node has handled.</summary>
    public float GetMixShare(RequestType type)
    {
        float total = 0f;
        for (int i = 0; i < _recentMix.Length; i++) total += _recentMix[i];
        int idx = (int)type;
        return total > 0.01f && idx >= 0 && idx < _recentMix.Length ? _recentMix[idx] / total : 0f;
    }

    /// <summary>True when the node has handled any traffic in the last few seconds.</summary>
    public bool HasRecentTraffic
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < _recentMix.Length; i++) total += _recentMix[i];
            return total > 0.3f;
        }
    }

    /// <summary>
    /// Rich-text summary of recent traffic, biggest share first, e.g. "● Static 60%  ■ Read 40%".
    /// Compact form shows glyphs only (for the floating label).
    /// </summary>
    public string GetTrafficMixText(bool compact)
    {
        if (!HasRecentTraffic) return "";
        var types = new List<RequestType>(RequestTypeInfo.All);
        types.Sort((a, b) => GetMixShare(b).CompareTo(GetMixShare(a)));
        var sb = new System.Text.StringBuilder();
        foreach (RequestType t in types)
        {
            float share = GetMixShare(t);
            if (share < 0.05f) continue;
            if (sb.Length > 0) sb.Append(compact ? " " : "   ");
            if (compact) sb.Append(RequestTypeInfo.GetTag(t));
            else sb.Append($"{RequestTypeInfo.GetTag(t)}\u00A0<color={RequestTypeInfo.GetHex(t)}>{t}</color>\u00A0{share * 100f:F0}%");
        }
        return sb.ToString();
    }

    private void DecayTrafficMix(float dt)
    {
        if (dt <= 0f) return;
        float k = Mathf.Pow(0.5f, dt / MixHalfLifeSeconds);
        for (int i = 0; i < _recentMix.Length; i++) _recentMix[i] *= k;
    }

    /// <summary>
    /// Every successful hand-off between two nodes goes through here: it updates both
    /// nodes' traffic mix and draws the packet travelling along the cable.
    /// </summary>
    public static void RecordTransfer(BaseNode from, BaseNode to, NetworkRequest req)
    {
        if (to != null) to.RecordTraffic(req.Type);
        if (from is TrafficGeneratorNode) from.RecordTraffic(req.Type); // generators never receive
        if (from != null && to != null) TrafficVisualizer.Instance?.SpawnPayloadVisual(from, to, req.Type, req.Attack);
    }

    public virtual bool ReceiveRequest(NetworkRequest req)
    {
        if (IsFailed) return false;
        if (IncomingQueue.Count >= MaxQueueCapacity)
        {
            _lastRefusedAt = Time.time;
            return false;
        }
        IncomingQueue.Enqueue(req);
        TotalReceived++;
        return true;
    }

    // ─── Selection & Hover ───────────────────────────

    private GameObject _selectionRing;
    private bool _isSelected = false;
    public bool IsSelected => _isSelected;

    public virtual void SetSelected(bool isSelected)
    {
        _isSelected = isSelected;
        if (_isSelected)
        {
            if (_selectionRing == null) CreateSelectionRing();
            _selectionRing.SetActive(true);
        }
        else if (_selectionRing != null)
        {
            _selectionRing.SetActive(false);
        }
    }

    public void SetHovered(bool hovered)
    {
        _isHovered = hovered;
    }

    private void CreateSelectionRing()
    {
        _selectionRing = new GameObject("SelectionRing");
        _selectionRing.transform.SetParent(transform, false);
        _selectionRing.transform.localPosition = new Vector3(0f, -0.42f, 0f);

        LineRenderer lr = _selectionRing.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 48;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.08f;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Color neonColor = new Color(0.2f, 0.85f, 1f, 0.95f);
        lr.material = UIFactory.UnlitMaterial;
        lr.startColor = neonColor;
        lr.endColor = neonColor;

        float radius = 0.95f;
        for (int i = 0; i < 48; i++)
        {
            float angle = (i / 48f) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.02f, Mathf.Sin(angle) * radius));
        }
    }

    // ─── Main Loop ───────────────────────────────────

    protected virtual void Update()
    {
        UpdateHealth();
        ProcessQueue();

        if (_isSelected && _selectionRing != null)
        {
            float pulse = 1f + Mathf.Sin(GameSettings.MotionTime * 6f) * 0.06f;
            _selectionRing.transform.localScale = new Vector3(pulse, 1f, pulse);
        }

        if (_labelRoot != null && Camera.main != null)
        {
            Transform lt = _labelRoot.transform;
            lt.rotation = Camera.main.transform.rotation;

            lt.position = transform.position + Vector3.up * LabelHeight;
        }

        DecayTrafficMix(Time.deltaTime);
        UpdateQueueBar();
        UpdateBasePlate();

        if (_nodeRenderer != null && _propBlock != null)
        {
            if (_isHovered)
            {
                float glow = 1.3f + Mathf.Sin(GameSettings.MotionTime * 4f) * 0.15f;
                Color body = BodyColor;
                ApplyBodyColor(new Color(
                    Mathf.Min(body.r * glow, 1f),
                    Mathf.Min(body.g * glow, 1f),
                    Mathf.Min(body.b * glow, 1f),
                    body.a));
            }
            else if (_wasHovered || _bodyColorDirty)
            {
                ApplyBodyColor(BodyColor);
                _bodyColorDirty = false;
            }
            _wasHovered = _isHovered;
        }
    }

    protected virtual void OnDestroy()
    {
        _allNodes.Remove(this);
        if (_labelRoot != null) Destroy(_labelRoot); // the label lives outside the node's hierarchy
        if (_cage != null) Destroy(_cage);
    }

    protected virtual void ProcessQueue()
    {
        // Purge requests that timed out while waiting at the head of the queue
        while (IncomingQueue.Count > 0 && IsRequestExpired(IncomingQueue.Peek()))
        {
            ExpireRequest(IncomingQueue.Dequeue());
        }

        // Offline nodes do no work (durable queues still hold their messages).
        if (IsFailed)
        {
            ProcessingTimer = 0f;
            return;
        }

        if (IncomingQueue.Count == 0)
        {
            ProcessingTimer = 0f;
            return;
        }

        // Accumulator keeps the real throughput independent of frame rate / sim speed.
        float interval = 1f / Mathf.Max(0.05f, EffectiveProcessingRate);
        ProcessingTimer += Time.deltaTime;

        int guard = 0;
        while (ProcessingTimer >= interval && IncomingQueue.Count > 0 && guard++ < 64)
        {
            ProcessingTimer -= interval;
            NetworkRequest req = IncomingQueue.Dequeue();
            if (IsRequestExpired(req))
            {
                ExpireRequest(req);
                continue;
            }
            OnRequestProcessed(req);
        }
    }

    protected virtual bool IsRequestExpired(NetworkRequest req) => req.IsExpired;

    private void ExpireRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious)
        {
            // An attack that times out in a queue never reached its target: harmless.
            return;
        }
        _lastTimeoutAt = Time.time; // it can't keep up: counts as overload (see UpdateHealth)
        DropRequest(req, $"timed out after {req.DeadLine:F0}s waiting at {NodeName}");
    }

    /// <summary>
    /// Default behaviour: forward downstream if wired, otherwise the request has nowhere to go.
    /// Nodes that complete traffic override this.
    /// </summary>
    protected virtual void OnRequestProcessed(NetworkRequest req)
    {
        if (ValidOutputCount > 0)
        {
            ForwardRequest(req);
        }
        else if (req.Type == RequestType.Malicious)
        {
            BreachRequest(req);
        }
        else
        {
            DropRequest(req, $"{NodeName} has no downstream service for {req.Type} traffic");
        }
    }

    // ─── Routing ─────────────────────────────────────

    /// <summary>
    /// Type-aware round-robin forwarding with spill-over:
    ///  1. Outputs that SERVE the request type (e.g. Database for Writes) are tried first.
    ///  2. Then any output that can ACCEPT it (routers, compute, caches...).
    ///  3. If nothing accepts it, a connected Dead-Letter Queue catches it.
    ///  4. Otherwise it is dropped (counted exactly once).
    /// A Circuit Breaker on this node can short-circuit the whole process.
    /// </summary>
    protected virtual void ForwardRequest(NetworkRequest req)
    {
        TryGetComponent<CircuitBreaker>(out var breaker);
        if (breaker != null && breaker.isActiveAndEnabled && !breaker.CanForward())
        {
            breaker.HandleBlockedRequest(req, this);
            return;
        }

        if (TryDeliver(req, out _, out bool anyCompatible))
        {
            if (breaker != null) breaker.RecordSuccess();
            return;
        }

        if (breaker != null) breaker.RecordFailure();

        if (TryDeadLetter(req)) return;

        DropRequest(req, !anyCompatible
            ? $"no connection from {NodeName} can handle {req.Type} traffic"
            : IsIsolated
                ? $"{NodeName} is isolated"
            : LastDeliveryHitOutage
                ? $"the route out of {NodeName} is down and there is no working alternative"
                : $"every downstream queue from {NodeName} is full");
    }

    /// <summary>True when the last failed delivery skipped an offline node or a cut cable.</summary>
    protected bool LastDeliveryHitOutage { get; private set; }

    /// <summary>False when the target is offline, either end is isolated or the cable is cut.</summary>
    protected bool CanReach(BaseNode target) =>
        target != null && target.IsOnline && !IsIsolated && !target.IsIsolated && !CableLink.IsLinkDown(this, target);

    /// <summary>
    /// True when losing the route from one node to another would strand traffic: no other
    /// working output accepts every request type the target has been receiving.
    /// </summary>
    public static bool IsOnlyRoute(BaseNode from, BaseNode to)
    {
        if (from == null || to == null) return false;
        foreach (RequestType type in RequestTypeInfo.All)
        {
            if (type == RequestType.Malicious || !to.Accepts(type)) continue;
            if (to.HasRecentTraffic && to.GetMixShare(type) < 0.02f) continue;

            bool alternative = false;
            foreach (BaseNode other in from.OutputNodes)
            {
                if (other == null || other == to || other is DeadLetterQueueNode) continue;
                if (from.CanReach(other) && other.Accepts(type)) { alternative = true; break; }
            }
            if (!alternative) return true;
        }
        return false;
    }

    /// <summary>
    /// Attempts delivery to the best output. Does not count drops.
    /// </summary>
    protected bool TryDeliver(NetworkRequest req, out BaseNode target, out bool anyCompatible)
    {
        target = null;
        _tierServing.Clear();
        _tierAccepting.Clear();
        anyCompatible = false;
        LastDeliveryHitOutage = false;

        for (int i = 0; i < OutputNodes.Count; i++)
        {
            BaseNode n = OutputNodes[i];
            if (n == null || n is DeadLetterQueueNode) continue;
            bool serves = n.Serves(req.Type);
            if (!serves && !n.Accepts(req.Type)) continue;

            // Offline nodes and cut cables still count as compatible: the route exists, it is just down.
            anyCompatible = true;
            if (!CanReach(n)) { LastDeliveryHitOutage = true; continue; }

            if (serves) _tierServing.Add(n);
            else _tierAccepting.Add(n);
        }

        if (TryTier(_tierServing, req, out target)) return true;
        if (TryTier(_tierAccepting, req, out target)) return true;
        return false;
    }

    private bool TryTier(List<BaseNode> tier, NetworkRequest req, out BaseNode target)
    {
        target = null;
        int count = tier.Count;
        if (count == 0) return false;

        int start = (_rrCursor++ & int.MaxValue) % count;
        for (int i = 0; i < count; i++)
        {
            BaseNode candidate = tier[(start + i) % count];
            if (candidate.ReceiveRequest(req))
            {
                target = candidate;
                TotalForwarded++;
                RecordTransfer(this, candidate, req);
                return true;
            }
        }
        tier[start].TotalReceived++; // nobody had room: it belongs to the load of the one whose turn it was
        return false;
    }

    /// <summary>Diverts a request that could not be delivered into a connected Dead-Letter Queue.</summary>
    public bool TryDeadLetter(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious) return false;

        for (int i = 0; i < OutputNodes.Count; i++)
        {
            if (OutputNodes[i] is DeadLetterQueueNode dlq && CanReach(dlq) && dlq.ReceiveRequest(req))
            {
                RecordTransfer(this, dlq, req);
                LogVerbose($"[DLQ] {req.Id} diverted from {NodeName} to {dlq.NodeName}.");
                return true;
            }
        }
        return false;
    }

    // ─── Outcome Helpers (single source of truth for telemetry + VFX) ───

    /// <summary>Request reached its destination: earns revenue.</summary>
    public void CompleteRequest(NetworkRequest req, float rewardMultiplier = 1f, string tag = null)
    {
        TotalCompleted++;
        if (req.IsFanOutCopy)
        {
            // Fan-out copies are delivered for realism but do not multiply revenue.
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
            return;
        }

        float reward = NetworkTelemetry.Instance != null
            ? NetworkTelemetry.Instance.RegisterSuccess(req.Type, rewardMultiplier, req.Age)
            : 0f;

        LogVerbose($"[SUCCESS] {req.Id} ({req.Type}) completed at {NodeName} (+${reward:F2}).");
        VFXManager.Instance?.SpawnRewardText(transform.position, reward, tag);
        VFXManager.Instance?.SpawnSuccessEffect(transform.position);
    }

    /// <summary>Request was lost: hurts reputation and goodput.</summary>
    public void DropRequest(NetworkRequest req, string reason)
    {
        TotalDropped++;

        // A dropped attack is harmless, and copies only count once (the original).
        if (req.Type == RequestType.Malicious || req.IsFanOutCopy)
        {
            LogVerbose($"[DISCARD] {req.Id} ({req.Type}) discarded at {NodeName}: {reason}");
            return;
        }

        LogVerbose($"[DROP] {req.Id} ({req.Type}): {reason}");
        NetworkTelemetry.Instance?.RegisterDrop(req.Type, reason);
        VFXManager.Instance?.SpawnDropEffect(transform.position);
    }

    /// <summary>Malicious request executed on an internal service.</summary>
    public void BreachRequest(NetworkRequest req)
    {
        TotalBreaches++;
        Debug.LogWarning($"[BREACH] {AttackTypeInfo.GetName(req.Attack)} {req.Id} breached {NodeName}!");
        NetworkTelemetry.Instance?.RegisterBreach(this, req.Attack);
        VFXManager.Instance?.SpawnBreachEffect(transform.position, $"{req.Attack.ToString().ToUpperInvariant()} BREACH!");
        if (req.Attack != AttackType.Malware) return;
        TakeMalwareDamage();
        IncidentManager.Instance?.OnMalwareGotIn(this);
    }

    /// <summary>Security control neutralised an attack.</summary>
    public void BlockRequest(NetworkRequest req, string label = "BLOCKED")
    {
        TotalBlocked++;
        LogVerbose($"[BLOCKED] {NodeName} neutralised {req.Id}.");
        NetworkTelemetry.Instance?.RegisterBlocked(req.Attack);
        VFXManager.Instance?.SpawnBlockEffect(transform.position, label);
    }

    protected static void LogVerbose(string message)
    {
        if (VerboseLogging) Debug.Log(message);
    }

    // ─── Cloning Support (AutoScaler) ────────────────

    /// <summary>
    /// When a node is duplicated with Instantiate, runtime-generated children (labels, rings,
    /// cables, LEDs) are copied too. This removes the stale copies, keeping only the clone's own.
    /// </summary>
    public void StripClonedRuntimeChildren()
    {
        CircuitBreaker breaker = GetComponent<CircuitBreaker>();
        GameObject ownLed = breaker != null ? breaker.StatusLed : null;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child == _labelRoot || child == _selectionRing || child == _basePlate || child == ownLed) continue;

            bool runtimeGenerated = child.name.StartsWith("Label_") || child.name == "SelectionRing" ||
                                    child.name == "BasePlate" || child.name == "CircuitBreakerLED" ||
                                    child.GetComponent<CableLink>() != null;
            if (runtimeGenerated) Destroy(child);
        }
    }
}

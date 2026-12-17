using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>Architectural tier a node belongs to. Used for UI grouping and descriptions.</summary>
public enum NodeCategory { Ingress, Security, Routing, Compute, Data, Messaging }

public abstract class BaseNode : MonoBehaviour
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
    public float SellRefund => PurchaseCost * 0.6f * Tier;

    public virtual float GetCurrentUpkeepPerMinute() => BaseUpkeepPerMinute * Tier;

    // ─── Live Statistics (shown in the Node Inspector) ─────
    public int TotalCompleted { get; private set; }
    public int TotalForwarded { get; private set; }
    public int TotalDropped { get; private set; }
    public int TotalBlocked { get; private set; }
    public int TotalBreaches { get; private set; }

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
    private TMP_Text _labelNameText;
    private Image _queueFillBar;
    private Image _queueFillBarBg;
    private TMP_Text _labelQueueText;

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
    }

    protected virtual void OnDisable()
    {
        _allNodes.Remove(this);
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

        while (elapsed < duration)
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
        _labelRoot = new GameObject($"Label_{NodeName}");
        _labelRoot.transform.SetParent(transform, false);
        _labelRoot.transform.localPosition = new Vector3(0f, 1.35f, 0f);

        Canvas canvas = _labelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRt = _labelRoot.GetComponent<RectTransform>();
        canvasRt.sizeDelta = new Vector2(2.4f, 0.7f);
        canvasRt.localScale = Vector3.one * 0.01f;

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
        _labelNameText.fontSize = 14f;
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
        _labelQueueText.fontSize = 8f;
        _labelQueueText.raycastTarget = false;
        _labelQueueText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelQueueText.color = new Color(0.88f, 0.91f, 0.96f, 0.95f);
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
            _labelQueueText.text = GetLabelStatusText();
        }
    }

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
        if (fill > 0.75f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            c = Color.Lerp(baseCol, new Color(0.94f, 0.27f, 0.27f), 0.45f + 0.4f * pulse);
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
        float cost = UpgradeCost;
        if (NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget < cost)
        {
            HUDManager.Instance?.ShowAlert($"Need ${cost:N0} to upgrade {NodeName}", AlertType.Warning);
            return false;
        }

        UndoManager.Instance?.RecordUpgrade(this, cost, Tier, MaxQueueCapacity, ProcessingRatePerSecond);

        NetworkTelemetry.Instance.DeductCost(cost);
        Tier++;
        MaxQueueCapacity = Mathf.RoundToInt(MaxQueueCapacity * 1.5f);
        ProcessingRatePerSecond = Mathf.Round((ProcessingRatePerSecond * 1.4f) * 10f) / 10f;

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
        while (elapsed < 0.35f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / 0.35f;
            float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localScale = _baseScale * s;
            yield return null;
        }
        transform.localScale = _baseScale;
    }

    public virtual void Decommission()
    {
        float refund = SellRefund;
        if (refund > 0f)
        {
            NetworkTelemetry.Instance?.Refund(refund);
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
    public virtual bool ReceiveRequest(NetworkRequest req)
    {
        if (IncomingQueue.Count >= MaxQueueCapacity) return false;
        IncomingQueue.Enqueue(req);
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
        ProcessQueue();

        if (_isSelected && _selectionRing != null)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f;
            _selectionRing.transform.localScale = new Vector3(pulse, 1f, pulse);
        }

        if (_labelRoot != null && Camera.main != null)
        {
            _labelRoot.transform.rotation = Camera.main.transform.rotation;
        }

        UpdateQueueBar();
        UpdateBasePlate();

        if (_nodeRenderer != null && _propBlock != null)
        {
            if (_isHovered)
            {
                float glow = 1.3f + Mathf.Sin(Time.unscaledTime * 4f) * 0.15f;
                ApplyBodyColor(new Color(
                    Mathf.Min(NodeColor.r * glow, 1f),
                    Mathf.Min(NodeColor.g * glow, 1f),
                    Mathf.Min(NodeColor.b * glow, 1f),
                    NodeColor.a));
            }
            else if (_wasHovered)
            {
                ApplyBodyColor(NodeColor);
            }
            _wasHovered = _isHovered;
        }
    }

    protected virtual void OnDestroy()
    {
        _allNodes.Remove(this);
    }

    protected virtual void ProcessQueue()
    {
        // Purge requests that timed out while waiting at the head of the queue
        while (IncomingQueue.Count > 0 && IsRequestExpired(IncomingQueue.Peek()))
        {
            ExpireRequest(IncomingQueue.Dequeue());
        }

        if (IncomingQueue.Count == 0)
        {
            ProcessingTimer = 0f;
            return;
        }

        // Accumulator keeps the real throughput independent of frame rate / sim speed.
        float interval = 1f / Mathf.Max(0.05f, ProcessingRatePerSecond);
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

        DropRequest(req, anyCompatible
            ? $"every downstream queue from {NodeName} is full"
            : $"no connection from {NodeName} can handle {req.Type} traffic");
    }

    /// <summary>
    /// Attempts delivery to the best output. Does not count drops.
    /// </summary>
    protected bool TryDeliver(NetworkRequest req, out BaseNode target, out bool anyCompatible)
    {
        target = null;
        _tierServing.Clear();
        _tierAccepting.Clear();

        for (int i = 0; i < OutputNodes.Count; i++)
        {
            BaseNode n = OutputNodes[i];
            if (n == null || n is DeadLetterQueueNode) continue;
            if (n.Serves(req.Type)) _tierServing.Add(n);
            else if (n.Accepts(req.Type)) _tierAccepting.Add(n);
        }

        anyCompatible = _tierServing.Count + _tierAccepting.Count > 0;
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
                TrafficVisualizer.Instance?.SpawnPayloadVisual(this, candidate, req.Type);
                return true;
            }
        }
        return false;
    }

    /// <summary>Diverts a request that could not be delivered into a connected Dead-Letter Queue.</summary>
    public bool TryDeadLetter(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious) return false;

        for (int i = 0; i < OutputNodes.Count; i++)
        {
            if (OutputNodes[i] is DeadLetterQueueNode dlq && dlq != null && dlq.ReceiveRequest(req))
            {
                TrafficVisualizer.Instance?.SpawnPayloadVisual(this, dlq, req.Type);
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
            ? NetworkTelemetry.Instance.RegisterSuccess(req.Type, rewardMultiplier)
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
        Debug.LogWarning($"[BREACH] Malicious request {req.Id} breached {NodeName}!");
        NetworkTelemetry.Instance?.RegisterBreach(this);
        VFXManager.Instance?.SpawnBreachEffect(transform.position);
    }

    /// <summary>Security control neutralised an attack.</summary>
    public void BlockRequest(NetworkRequest req, string label = "BLOCKED")
    {
        TotalBlocked++;
        LogVerbose($"[BLOCKED] {NodeName} neutralised {req.Id}.");
        NetworkTelemetry.Instance?.RegisterBlocked();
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

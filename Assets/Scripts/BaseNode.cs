using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public abstract class BaseNode : MonoBehaviour
{
    [Header("Node Configuration")]
    public string NodeName = "Base Node";
    public Color NodeColor = Color.white;
    public int MaxQueueCapacity = 10;
    public float ProcessingRatePerSecond = 2f;
    public int CurrentQueueCount => IncomingQueue.Count;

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

    public bool CanUpgrade => Tier < 3;
    public float UpgradeCost => PurchaseCost * 0.75f * Tier;
    public float SellRefund => PurchaseCost * 0.6f * Tier;

    public virtual float GetCurrentUpkeepPerMinute() => BaseUpkeepPerMinute * Tier;

    // Visual Mesh Reference
    private Renderer _nodeRenderer;
    private MaterialPropertyBlock _propBlock;

    // Floating World-Space Label
    private GameObject _labelRoot;
    private TMP_Text _labelNameText;
    private Image _queueFillBar;
    private Image _queueFillBarBg;
    private TMP_Text _labelQueueText;

    // Hover Glow
    private bool _isHovered = false;
    private bool _wasHovered = false;

    // Spawn Animation
    private Vector3 _targetScale;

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

        if (PurchaseCost == 200f && DefaultPurchaseCost != 200f)
        {
            PurchaseCost = DefaultPurchaseCost;
        }

        if (BaseUpkeepPerMinute == 15f && DefaultBaseUpkeep != 15f)
        {
            BaseUpkeepPerMinute = DefaultBaseUpkeep;
        }

        _nodeRenderer = GetComponent<Renderer>();
        if (_nodeRenderer != null)
        {
            _propBlock = new MaterialPropertyBlock();
            _nodeRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor("_BaseColor", NodeColor);
            _propBlock.SetColor("_Color", NodeColor);
            _nodeRenderer.SetPropertyBlock(_propBlock);
        }

        CreateFloatingLabel();
    }

    protected virtual void Start()
    {
        // Elastic spawn animation: scale from zero to full
        _targetScale = transform.localScale;
        transform.localScale = Vector3.zero;
        StartCoroutine(AnimateSpawnIn());
    }

    private System.Collections.IEnumerator AnimateSpawnIn()
    {
        float elapsed = 0f;
        float duration = 0.45f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Elastic overshoot curve
            float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.30f * (1f - t);
            float scale = Mathf.Min(t / 0.75f, 1f) * overshoot;
            transform.localScale = _targetScale * Mathf.Clamp01(scale);
            yield return null;
        }

        transform.localScale = _targetScale;

        // Spawn particle burst
        VFXManager.Instance?.SpawnParticleBurst(transform.position, NodeColor, 10, 1.5f, 0.06f);
    }

    /// <summary>
    /// Creates a world-space Canvas label floating above the node showing
    /// name, tier badge, and a live queue fill bar.
    /// </summary>
    private void CreateFloatingLabel()
    {
        // Root container positioned above the node
        _labelRoot = new GameObject($"Label_{NodeName}");
        _labelRoot.transform.SetParent(transform, false);
        _labelRoot.transform.localPosition = new Vector3(0f, 1.35f, 0f);

        // World-space canvas so it renders in 3D but always faces camera
        Canvas canvas = _labelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRt = _labelRoot.GetComponent<RectTransform>();
        canvasRt.sizeDelta = new Vector2(2.4f, 0.7f);
        canvasRt.localScale = Vector3.one * 0.01f; // Scale down to world units

        // Disable raycasting so labels don't block node clicks
        CanvasGroup cg = _labelRoot.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        // Background panel with semi-transparent dark backdrop
        GameObject bgObj = new GameObject("LabelBg", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.sizeDelta = Vector2.zero;
        bgRt.anchoredPosition = Vector2.zero;
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.03f, 0.05f, 0.10f, 0.80f);
        bgImg.raycastTarget = false;

        // Node name text
        GameObject nameObj = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform nameRt = nameObj.GetComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0f, 0.40f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.sizeDelta = Vector2.zero;
        nameRt.anchoredPosition = Vector2.zero;

        _labelNameText = nameObj.GetComponent<TextMeshProUGUI>();
        _labelNameText.alignment = TextAlignmentOptions.Center;
        _labelNameText.fontSize = 14f;
        _labelNameText.raycastTarget = false;
        _labelNameText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelNameText.overflowMode = TextOverflowModes.Overflow;
        UpdateLabelText();

        // Queue fill bar background
        GameObject qBarBgObj = new GameObject("QueueBarBg", typeof(RectTransform), typeof(Image));
        qBarBgObj.transform.SetParent(_labelRoot.transform, false);
        RectTransform qBarBgRt = qBarBgObj.GetComponent<RectTransform>();
        qBarBgRt.anchorMin = new Vector2(0.1f, 0.12f);
        qBarBgRt.anchorMax = new Vector2(0.9f, 0.30f);
        qBarBgRt.sizeDelta = Vector2.zero;
        qBarBgRt.anchoredPosition = Vector2.zero;
        _queueFillBarBg = qBarBgObj.GetComponent<Image>();
        _queueFillBarBg.color = new Color(0.15f, 0.18f, 0.25f, 0.70f);
        _queueFillBarBg.raycastTarget = false;

        // Queue fill bar foreground (stretches based on fill %)
        GameObject qBarObj = new GameObject("QueueBarFill", typeof(RectTransform), typeof(Image));
        qBarObj.transform.SetParent(qBarBgObj.transform, false);
        RectTransform qBarRt = qBarObj.GetComponent<RectTransform>();
        qBarRt.anchorMin = Vector2.zero;
        qBarRt.anchorMax = new Vector2(0f, 1f); // Width controlled dynamically
        qBarRt.sizeDelta = Vector2.zero;
        qBarRt.anchoredPosition = Vector2.zero;
        _queueFillBar = qBarObj.GetComponent<Image>();
        _queueFillBar.color = new Color(0.06f, 0.73f, 0.51f, 0.95f); // Emerald
        _queueFillBar.raycastTarget = false;

        // Small queue count text overlay
        GameObject qTextObj = new GameObject("QueueText", typeof(RectTransform), typeof(TextMeshProUGUI));
        qTextObj.transform.SetParent(qBarBgObj.transform, false);
        RectTransform qTextRt = qTextObj.GetComponent<RectTransform>();
        qTextRt.anchorMin = Vector2.zero;
        qTextRt.anchorMax = Vector2.one;
        qTextRt.sizeDelta = Vector2.zero;
        qTextRt.anchoredPosition = Vector2.zero;
        _labelQueueText = qTextObj.GetComponent<TextMeshProUGUI>();
        _labelQueueText.alignment = TextAlignmentOptions.Center;
        _labelQueueText.fontSize = 8f;
        _labelQueueText.raycastTarget = false;
        _labelQueueText.textWrappingMode = TextWrappingModes.NoWrap;
        _labelQueueText.color = new Color(0.88f, 0.91f, 0.96f, 0.95f);
    }

    /// <summary>
    /// Refreshes the label text content (call after upgrade or name change).
    /// </summary>
    private void UpdateLabelText()
    {
        if (_labelNameText == null) return;

        string hexColor = ColorUtility.ToHtmlStringRGB(NodeColor);
        string tierBadge = PurchaseCost > 0 ? $" <color=#FACC15><size=75%>T{Tier}</size></color>" : "";
        _labelNameText.text = $"<color=#{hexColor}><b>{NodeName}</b></color>{tierBadge}";
    }

    /// <summary>
    /// Updates the queue fill bar width and color based on current queue utilization.
    /// </summary>
    private void UpdateQueueBar()
    {
        if (_queueFillBar == null || _queueFillBarBg == null) return;

        float fillPercent = MaxQueueCapacity > 0 ? (float)CurrentQueueCount / MaxQueueCapacity : 0f;
        fillPercent = Mathf.Clamp01(fillPercent);

        // Stretch the fill bar's right anchor to match queue %
        RectTransform fillRt = _queueFillBar.rectTransform;
        fillRt.anchorMax = new Vector2(fillPercent, 1f);

        // Color shift: green → yellow → red
        if (fillPercent < 0.5f)
            _queueFillBar.color = Color.Lerp(
                new Color(0.06f, 0.73f, 0.51f, 0.95f),  // Emerald
                new Color(0.96f, 0.80f, 0.08f, 0.95f),  // Amber
                fillPercent * 2f);
        else
            _queueFillBar.color = Color.Lerp(
                new Color(0.96f, 0.80f, 0.08f, 0.95f),  // Amber
                new Color(0.94f, 0.27f, 0.27f, 0.95f),  // Red
                (fillPercent - 0.5f) * 2f);

        // Update queue count text
        if (_labelQueueText != null)
        {
            _labelQueueText.text = $"{CurrentQueueCount}/{MaxQueueCapacity}";
        }
    }

    public virtual bool TryUpgrade()
    {
        if (!CanUpgrade) return false;
        if (NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget < UpgradeCost)
        {
            Debug.LogWarning($"[UPGRADE] Insufficient funds to upgrade {NodeName} to Tier {Tier + 1}! Need ${UpgradeCost:N0}");
            HUDManager.Instance?.ShowAlert($"Need ${UpgradeCost:N0} to upgrade {NodeName}!");
            return false;
        }

        // Record for undo before changing state
        float cost = UpgradeCost;
        UndoManager.Instance?.RecordUpgrade(this, cost, Tier, MaxQueueCapacity, ProcessingRatePerSecond);

        NetworkTelemetry.Instance.DeductCost(cost);
        Tier++;
        MaxQueueCapacity = Mathf.RoundToInt(MaxQueueCapacity * 1.5f);
        ProcessingRatePerSecond = Mathf.Round((ProcessingRatePerSecond * 1.4f) * 10f) / 10f;

        StartCoroutine(AnimateUpgradePulse());
        UpdateLabelText(); // Refresh floating label with new tier
        VFXManager.Instance?.SpawnFloatingText(transform.position, $"UPGRADED T{Tier}", new Color(0.98f, 0.80f, 0.08f));
        Debug.Log($"[UPGRADE] {NodeName} upgraded to Tier {Tier}! New Queue: {MaxQueueCapacity}, Rate: {ProcessingRatePerSecond:F1}/s");
        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    private System.Collections.IEnumerator AnimateUpgradePulse()
    {
        Vector3 baseScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < 0.35f)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / 0.35f;
            float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localScale = baseScale * s;
            yield return null;
        }
        transform.localScale = baseScale;
    }

    public virtual void Decommission()
    {
        if (NetworkTelemetry.Instance != null)
        {
            NetworkTelemetry.Instance.AddRevenue(SellRefund);
            Debug.Log($"[DECOMMISSION] Sold {NodeName} (T{Tier}) for +${SellRefund:N0} refund.");
        }

        // Clean up connections: remove this node from any upstream OutputNodes
        BaseNode[] allNodes = FindObjectsByType<BaseNode>(FindObjectsSortMode.None);
        foreach (var node in allNodes)
        {
            if (node != null && node != this && node.OutputNodes.Contains(this))
            {
                node.OutputNodes.Remove(this);
            }
        }

        // Destroy any attached cables
        CableLink[] allCables = FindObjectsByType<CableLink>(FindObjectsSortMode.None);
        foreach (var cable in allCables)
        {
            if (cable != null && (cable.FromNode == this || cable.ToNode == this))
            {
                Destroy(cable.gameObject);
            }
        }

        Destroy(gameObject);
    }

    public virtual bool ReceiveRequest(NetworkRequest req)
    {
        if (IncomingQueue.Count >= MaxQueueCapacity)
        {
            Debug.LogWarning($"[DROP] {NodeName} queue full! Request {req.Id} dropped.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
            return false;
        }

        IncomingQueue.Enqueue(req);
        return true;
    }

    [Header("Selection & Highlights")]
    private GameObject _selectionRing;
    private bool _isSelected = false;

    public virtual void SetSelected(bool isSelected)
    {
        _isSelected = isSelected;
        if (_isSelected)
        {
            if (_selectionRing == null)
            {
                CreateSelectionRing();
            }
            _selectionRing.SetActive(true);
        }
        else
        {
            if (_selectionRing != null)
            {
                _selectionRing.SetActive(false);
            }
        }
    }

    private void CreateSelectionRing()
    {
        _selectionRing = new GameObject("SelectionRing");
        _selectionRing.transform.SetParent(transform, false);
        _selectionRing.transform.localPosition = new Vector3(0f, -0.42f, 0f);

        LineRenderer lr = _selectionRing.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 32;
        lr.startWidth = 0.08f;
        lr.endWidth = 0.08f;
        lr.alignment = LineAlignment.View;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material ringMat = new Material(shader);
        Color neonColor = new Color(0.2f, 0.85f, 1f, 0.95f);
        ringMat.color = neonColor;
        lr.material = ringMat;
        lr.startColor = neonColor;
        lr.endColor = neonColor;

        float radius = 0.85f;
        for (int i = 0; i < 32; i++)
        {
            float angle = (i / 32f) * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.02f, Mathf.Sin(angle) * radius));
        }
    }

    protected virtual void Update()
    {
        ProcessQueue();

        if (_isSelected && _selectionRing != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.06f;
            _selectionRing.transform.localScale = new Vector3(pulse, 1f, pulse);
        }

        // Billboard the floating label to always face the camera
        if (_labelRoot != null && Camera.main != null)
        {
            _labelRoot.transform.rotation = Camera.main.transform.rotation;
        }

        // Update queue fill bar
        UpdateQueueBar();

        // Hover glow effect
        if (_nodeRenderer != null && _propBlock != null)
        {
            if (_isHovered)
            {
                float glow = 1.3f + Mathf.Sin(Time.time * 4f) * 0.15f;
                Color hoverColor = new Color(
                    Mathf.Min(NodeColor.r * glow, 1f),
                    Mathf.Min(NodeColor.g * glow, 1f),
                    Mathf.Min(NodeColor.b * glow, 1f),
                    NodeColor.a);
                _propBlock.SetColor("_BaseColor", hoverColor);
                _propBlock.SetColor("_Color", hoverColor);
                _nodeRenderer.SetPropertyBlock(_propBlock);
            }
            else if (_wasHovered)
            {
                // Restore original color on hover exit
                _propBlock.SetColor("_BaseColor", NodeColor);
                _propBlock.SetColor("_Color", NodeColor);
                _nodeRenderer.SetPropertyBlock(_propBlock);
            }
            _wasHovered = _isHovered;
        }
    }

    protected virtual void OnDestroy()
    {
        if (_selectionRing != null)
        {
            Destroy(_selectionRing);
        }
        if (_labelRoot != null)
        {
            Destroy(_labelRoot);
        }
    }

    protected virtual void ProcessQueue()
    {
        while (IncomingQueue.Count > 0 && IsExpired(IncomingQueue.Peek()))
        {
            NetworkRequest expired = IncomingQueue.Dequeue();
            Debug.LogWarning($"[TIMEOUT] Request {expired.Id} expired waiting at {NodeName}.");
            NetworkTelemetry.Instance?.RegisterDrop();
        }

        if (IncomingQueue.Count == 0) return;

        ProcessingTimer += Time.deltaTime;
        if (ProcessingTimer >= (1f / ProcessingRatePerSecond))
        {
            ProcessingTimer = 0f;
            NetworkRequest req = IncomingQueue.Dequeue();
            OnRequestProcessed(req);
        }
    }

    private bool IsExpired(NetworkRequest req)
    {
        return (Time.time - req.SpawnTime) >= req.DeadLine;
    }

    protected virtual void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious request {req.Id} reached {NodeName} unfiltered!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
        }
        else
        {
            Debug.Log($"[SUCCESS] Request {req.Id} ({req.Type}) completed at {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float reward = RequestTypeInfo.GetReward(req.Type);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${reward:F0}", new Color(0.06f, 0.73f, 0.31f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
        }
    }

    protected virtual void ForwardRequest(NetworkRequest req)
    {
        if (TryGetComponent<CircuitBreaker>(out var breaker))
        {
            if (!breaker.CanForward())
            {
                breaker.HandleBlockedRequest(req, this);
                return;
            }
        }

        foreach (var node in OutputNodes)
        {
            if (node != null && node.ReceiveRequest(req))
            {
                breaker?.RecordSuccess();
                TrafficVisualizer.Instance?.SpawnPayloadVisual(transform.position, node.transform.position, req.Type);
                return;
            }
        }

        breaker?.RecordFailure();
        Debug.LogWarning($"[DROP] No downstream node could accept request {req.Id} from {NodeName}.");
        NetworkTelemetry.Instance?.RegisterDrop();
    }

    private void OnMouseEnter()
    {
        _isHovered = true;
        TooltipManager.Instance?.ShowTooltip(NodeName);
    }

    private void OnMouseExit()
    {
        _isHovered = false;
        TooltipManager.Instance?.HideTooltip();
    }
}

using System.Collections.Generic;
using UnityEngine;

public enum BreakerState
{
    Closed,     // Normal: traffic allowed through, monitoring error rate
    Open,       // Tripped: downstream failing, fast-failing/shedding or routing to fallback
    HalfOpen    // Canary/Trial: allowing limited probe requests to test recovery
}

public class CircuitBreaker : MonoBehaviour
{
    [Header("Circuit Breaker Configuration")]
    [Tooltip("State of the breaker: Closed (healthy), Open (tripped), HalfOpen (testing recovery).")]
    public BreakerState State = BreakerState.Closed;

    [Tooltip("Failure rate threshold (0.0 to 1.0) over the sample window required to trip the breaker.")]
    [Range(0.1f, 1.0f)]
    public float FailureThreshold = 0.5f;

    [Tooltip("Number of consecutive delivery/queue failures required to trip immediately.")]
    public int ConsecutiveFailuresToTrip = 4;

    [Tooltip("Seconds the breaker remains OPEN before transitioning to HALF-OPEN for probe test.")]
    public float CooldownDuration = 6.0f;

    [Tooltip("Number of consecutive successful probes in HALF-OPEN required to reset to CLOSED.")]
    public int ProbesRequiredToClose = 2;

    [Tooltip("Optional fallback node (e.g., Dead-Letter Queue or Cache) to route requests when OPEN.")]
    public BaseNode FallbackNode;

    [Header("Live Telemetry")]
    public int TripCount = 0;
    public float CurrentFailureRate = 0f;

    // Rolling window
    private const int WindowSize = 10;
    private readonly Queue<bool> _rollingWindow = new Queue<bool>();
    private int _consecutiveFailures = 0;
    private float _cooldownTimer = 0f;
    private int _halfOpenSuccesses = 0;

    // Visual Status LED Indicator
    private GameObject _ledObj;
    private Renderer _ledRenderer;
    private MaterialPropertyBlock _ledPropBlock;
    private BaseNode _attachedNode;

    /// <summary>The LED sphere this breaker created (used when cloning nodes).</summary>
    public GameObject StatusLed => _ledObj;

    private void Awake()
    {
        _attachedNode = GetComponent<BaseNode>();
        CreateStatusVisual();
    }

    private void Update()
    {
        if (State == BreakerState.Open)
        {
            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer <= 0f)
            {
                TransitionTo(BreakerState.HalfOpen);
            }
        }

        UpdateVisualColor();
    }

    public float CooldownRemaining => State == BreakerState.Open ? _cooldownTimer : 0f;

    /// <summary>Applies saved values without the alerts of a real state change.</summary>
    public void RestoreState(BreakerState state, float cooldown, int trips)
    {
        State = state;
        _cooldownTimer = cooldown;
        TripCount = trips;
    }

    public bool CanForward()
    {
        if (State == BreakerState.Closed) return true;
        if (State == BreakerState.HalfOpen) return true; // Allow canary probe
        return false; // Open: shedding load
    }

    public void RecordSuccess()
    {
        _consecutiveFailures = 0;
        AddToWindow(true);

        if (State == BreakerState.HalfOpen)
        {
            _halfOpenSuccesses++;
            if (_halfOpenSuccesses >= ProbesRequiredToClose)
            {
                TransitionTo(BreakerState.Closed);
            }
        }
    }

    public void RecordFailure()
    {
        _consecutiveFailures++;
        AddToWindow(false);

        if (State == BreakerState.HalfOpen)
        {
            // Canary probe failed; re-trip immediately
            TransitionTo(BreakerState.Open);
            return;
        }

        if (State == BreakerState.Closed)
        {
            bool tripped = false;
            if (_consecutiveFailures >= ConsecutiveFailuresToTrip)
            {
                tripped = true;
            }
            else if (_rollingWindow.Count >= 5 && CurrentFailureRate >= FailureThreshold)
            {
                tripped = true;
            }

            if (tripped)
            {
                TripCount++;
                TransitionTo(BreakerState.Open);
            }
        }
    }

    public void HandleBlockedRequest(NetworkRequest req, BaseNode contextNode)
    {
        // 1. Try Fallback node if assigned
        if (FallbackNode != null && FallbackNode != contextNode && FallbackNode.IsOnline && !FallbackNode.IsIsolated && FallbackNode.ReceiveRequest(req))
        {
            VFXManager.Instance?.SpawnFloatingText(transform.position, "CB: FALLBACK", new Color(0.38f, 0.74f, 0.97f), true);
            BaseNode.RecordTransfer(contextNode, FallbackNode, req);
            return;
        }

        // 2. Divert to a Dead-Letter Queue wired to this node
        if (contextNode != null && contextNode.TryDeadLetter(req))
        {
            VFXManager.Instance?.SpawnFloatingText(transform.position, "CB: DLQ", new Color(0.96f, 0.60f, 0.15f), true);
            return;
        }

        // 3. Fast fail / Shed
        if (contextNode != null)
        {
            contextNode.DropRequest(req, $"circuit breaker OPEN on {contextNode.NodeName} (load shed)");
        }
        else
        {
            NetworkTelemetry.Instance?.RegisterDrop(req.Type, "circuit breaker open");
        }
        VFXManager.Instance?.SpawnFloatingText(transform.position, "CB SHED", UIFactory.Rose, true);
    }

    private void TransitionTo(BreakerState newState)
    {
        State = newState;
        string nodeName = _attachedNode != null ? _attachedNode.NodeName : name;

        switch (newState)
        {
            case BreakerState.Open:
                _cooldownTimer = CooldownDuration;
                _halfOpenSuccesses = 0;
                Debug.LogWarning($"[CIRCUIT BREAKER] {nodeName} TRIPPED -> OPEN. Shedding traffic for {CooldownDuration:F1}s.");
                VFXManager.Instance?.SpawnFloatingText(transform.position, "CB OPEN", UIFactory.Rose);
                HUDManager.Instance?.ShowAlert($"Circuit breaker TRIPPED on {nodeName} — shedding traffic for {CooldownDuration:F0}s", AlertType.Danger);
                break;

            case BreakerState.HalfOpen:
                _halfOpenSuccesses = 0;
                Debug.Log($"[CIRCUIT BREAKER] {nodeName} cooled down -> HALF-OPEN. Probing downstream health...");
                VFXManager.Instance?.SpawnFloatingText(transform.position, "CB HALF-OPEN", new Color(0.96f, 0.80f, 0.08f));
                break;

            case BreakerState.Closed:
                _rollingWindow.Clear();
                _consecutiveFailures = 0;
                CurrentFailureRate = 0f;
                Debug.Log($"[CIRCUIT BREAKER] {nodeName} probe succeeded -> CLOSED. Normal routing restored.");
                VFXManager.Instance?.SpawnFloatingText(transform.position, "CB CLOSED", UIFactory.Emerald);
                HUDManager.Instance?.ShowAlert($"Circuit breaker on {nodeName} reset — downstream recovered", AlertType.Success);
                break;
        }

        HUDManager.Instance?.UpdateNodeInspector();
    }

    private void AddToWindow(bool success)
    {
        _rollingWindow.Enqueue(success);
        while (_rollingWindow.Count > WindowSize)
        {
            _rollingWindow.Dequeue();
        }

        int failures = 0;
        foreach (bool item in _rollingWindow)
        {
            if (!item) failures++;
        }
        CurrentFailureRate = (float)failures / _rollingWindow.Count;
    }

    private void CreateStatusVisual()
    {
        _ledObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _ledObj.name = "CircuitBreakerLED";
        _ledObj.transform.SetParent(transform, false);
        _ledObj.transform.localPosition = new Vector3(-0.45f, 0.55f, -0.45f);
        _ledObj.transform.localScale = Vector3.one * 0.22f;

        if (_ledObj.TryGetComponent<Collider>(out var col)) Destroy(col);
        if (_ledObj.TryGetComponent<Renderer>(out var ledRend)) ledRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        _ledRenderer = _ledObj.GetComponent<Renderer>();
        UIFactory.UseNodeMaterial(_ledRenderer, this);
        _ledPropBlock = new MaterialPropertyBlock();
        UpdateVisualColor();
    }

    private void UpdateVisualColor()
    {
        if (_ledRenderer == null) return;

        Color ledColor;
        switch (State)
        {
            case BreakerState.Open:
                float pulse = GameSettings.ReduceMotion ? 1f : 0.5f + Mathf.PingPong(Time.unscaledTime * 4f, 0.5f);
                ledColor = new Color(0.95f * pulse, 0.1f, 0.1f, 1f);
                break;
            case BreakerState.HalfOpen:
                ledColor = new Color(0.95f, 0.75f, 0.05f, 1f);
                break;
            case BreakerState.Closed:
            default:
                ledColor = new Color(0.1f, 0.85f, 0.3f, 1f);
                break;
        }

        _ledRenderer.GetPropertyBlock(_ledPropBlock);
        _ledPropBlock.SetColor("_BaseColor", ledColor);
        _ledPropBlock.SetColor("_Color", ledColor);
        _ledRenderer.SetPropertyBlock(_ledPropBlock);
    }

    public void ResetBreaker()
    {
        TransitionTo(BreakerState.Closed);
    }

    public void TripManual()
    {
        TransitionTo(BreakerState.Open);
    }
}

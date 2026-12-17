using UnityEngine;

/// <summary>
/// API Gateway node.
/// Central ingress reverse proxy with configurable RPS rate limiting.
/// When ingress exceeds the rate limit, it issues HTTP 429 Too Many Requests
/// backpressure, shedding excessive traffic safely without triggering harsh reputation penalties.
/// </summary>
public class ApiGatewayNode : BaseNode
{
    protected override string DefaultNodeName => "API Gateway";
    protected override Color DefaultNodeColor => new Color(0.66f, 0.33f, 0.97f); // Purple / Violet

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    [Header("Rate Limiting Settings")]
    public float MaxAllowedRps = 15f; // Allowed requests per second before throttling

    private int _requestsInWindow = 0;
    private float _windowTimer = 0f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 40;
        ProcessingRatePerSecond = 15f;
    }

    protected override void Update()
    {
        base.Update();

        _windowTimer += Time.deltaTime;
        if (_windowTimer >= 1.0f)
        {
            _windowTimer = 0f;
            _requestsInWindow = 0; // Reset rate-limiting bucket
        }
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        _requestsInWindow++;

        // Check rate limit threshold
        if (_requestsInWindow > MaxAllowedRps)
        {
            Debug.LogWarning($"[HTTP 429] Rate limit exceeded at {NodeName} ({_requestsInWindow}/{MaxAllowedRps} RPS). Request {req.Id} throttled.");
            VFXManager.Instance?.SpawnFloatingText(transform.position, "HTTP 429", new Color(0.96f, 0.62f, 0.04f));
            // Backpressure absorbs the surge: slight warning without catastrophic reputation loss
            return true;
        }

        return base.ReceiveRequest(req);
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious request {req.Id} passed through API Gateway!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
        }
        else
        {
            Debug.Log($"[SUCCESS] Request {req.Id} serviced by {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
        }
    }
}

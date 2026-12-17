using UnityEngine;

/// <summary>
/// API Gateway: ingress reverse proxy with a token-bucket rate limiter.
/// Excess traffic receives HTTP 429 (Too Many Requests) instead of overloading
/// the backend; throttling costs far less reputation than a dropped request.
/// </summary>
public class ApiGatewayNode : BaseNode
{
    protected override string DefaultNodeName => "API Gateway";
    protected override Color DefaultNodeColor => new Color(0.66f, 0.33f, 0.97f); // Violet

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    public override NodeCategory Category => NodeCategory.Routing;
    public override string Description => "Rate-limits ingress (token bucket). Excess gets HTTP 429, which hurts reputation far less than a drop.";

    [Header("Rate Limiting Settings")]
    [Tooltip("Sustained requests per second allowed through.")]
    public float MaxAllowedRps = 12f;
    [Tooltip("Burst capacity of the token bucket.")]
    public float BurstCapacity = 12f;

    private float _tokens;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 40;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 15f;
        _tokens = BurstCapacity;
    }

    protected override void Update()
    {
        base.Update();
        float rate = MaxAllowedRps * (1f + 0.4f * (Tier - 1));
        _tokens = Mathf.Min(BurstCapacity * Tier, _tokens + rate * Time.deltaTime);
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (_tokens < 1f || IncomingQueue.Count >= MaxQueueCapacity)
        {
            if (req.Type != RequestType.Malicious && !req.IsFanOutCopy)
            {
                NetworkTelemetry.Instance?.RegisterThrottled();
                VFXManager.Instance?.SpawnFloatingText(transform.position, "429", new Color(0.96f, 0.62f, 0.04f), true);
            }
            return true; // Answered with 429: handled gracefully, not dropped
        }

        _tokens -= 1f;
        return base.ReceiveRequest(req);
    }
}

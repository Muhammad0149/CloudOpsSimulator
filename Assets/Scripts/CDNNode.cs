using UnityEngine;

/// <summary>
/// Content Delivery Network edge. Serves most STATIC requests from cache;
/// misses and all other traffic are forwarded downstream.
/// </summary>
public class CDNNode : BaseNode
{
    protected override string DefaultNodeName => "CDN";
    protected override Color DefaultNodeColor => new Color(0.13f, 0.83f, 0.93f);

    protected override float DefaultPurchaseCost => 250f;
    protected override float DefaultBaseUpkeep => 20f;

    public override NodeCategory Category => NodeCategory.Routing;
    public override string Description => "Edge cache: serves 95% of STATIC requests instantly. Misses go downstream.";

    [Header("CDN Settings")]
    [Range(0f, 1f)]
    public float CacheHitRate = 0.95f;

    public override bool Serves(RequestType type) => type == RequestType.Static;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 30;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 12f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Static && Random.value < CacheHitRate)
        {
            CompleteRequest(req, 1f, "HIT");
            return;
        }

        base.OnRequestProcessed(req);
    }
}

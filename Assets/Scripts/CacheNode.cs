using UnityEngine;

/// <summary>
/// Redis-style in-memory cache. Serves most READ queries directly;
/// misses, writes and everything else pass through to the database.
/// </summary>
public class CacheNode : BaseNode
{
    protected override string DefaultNodeName => "Cache";
    protected override Color DefaultNodeColor => new Color(0.91f, 0.47f, 0.98f);

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    public override NodeCategory Category => NodeCategory.Data;
    public override string Description => "In-memory cache: answers 80% of READ queries. Misses and writes pass through to the database.";

    [Header("Cache Settings")]
    [Range(0f, 1f)]
    public float CacheHitRate = 0.80f;

    public override bool Serves(RequestType type) => type == RequestType.Read;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 25;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 10f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Read && Random.value < CacheHitRate)
        {
            CompleteRequest(req, 1f, "HIT");
            return;
        }

        base.OnRequestProcessed(req);
    }
}

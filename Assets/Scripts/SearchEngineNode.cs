using UnityEngine;

/// <summary>
/// Search Engine node (ElasticSearch / Solr).
/// High-throughput specialized database indexing and handling Search traffic
/// significantly faster and with higher capacity than a generic database.
/// </summary>
public class SearchEngineNode : BaseNode
{
    protected override string DefaultNodeName => "Search Engine";
    protected override Color DefaultNodeColor => new Color(0.08f, 0.72f, 0.65f); // Teal

    protected override float DefaultPurchaseCost => 300f;
    protected override float DefaultBaseUpkeep => 25f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 25;
        ProcessingRatePerSecond = 6f; // Rapid inverted-index query resolution
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Search)
        {
            Debug.Log($"[SUCCESS] Search query {req.Id} resolved by {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float reward = RequestTypeInfo.GetReward(req.Type);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${reward:F2} SRC", new Color(0.08f, 0.72f, 0.65f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
            return;
        }

        if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious request {req.Id} breached {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
            return;
        }

        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else
        {
            Debug.LogWarning($"[DROP] Search Engine {NodeName} cannot handle {req.Type} traffic without downstream targets.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}

using UnityEngine;

/// <summary>
/// Search Engine node (ElasticSearch / Solr).
/// Specialised index resolving Search traffic much faster than a generic database.
/// </summary>
public class SearchEngineNode : BaseNode
{
    protected override string DefaultNodeName => "Search Engine";
    protected override Color DefaultNodeColor => new Color(0.08f, 0.72f, 0.65f); // Teal

    protected override float DefaultPurchaseCost => 300f;
    protected override float DefaultBaseUpkeep => 25f;

    public override NodeCategory Category => NodeCategory.Data;
    public override string Description => "Inverted index (ElasticSearch): completes SEARCH queries far faster than a database.";

    public override bool Serves(RequestType type) => type == RequestType.Search;
    public override bool Accepts(RequestType type) =>
        type == RequestType.Search || type == RequestType.Malicious || ValidOutputCount > 0;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 25;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 8f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Search)
        {
            CompleteRequest(req, 1f, "SEARCH");
            return;
        }

        base.OnRequestProcessed(req);
    }
}

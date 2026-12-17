using UnityEngine;

/// <summary>
/// Primary SQL/NoSQL database. Terminates Read, Write and Search queries.
/// </summary>
public class DatabaseNode : BaseNode
{
    protected override string DefaultNodeName => "Database";
    protected override Color DefaultNodeColor => new Color(1f, 0.5f, 0f); // Orange

    protected override float DefaultPurchaseCost => 350f;
    protected override float DefaultBaseUpkeep => 30f;

    public override NodeCategory Category => NodeCategory.Data;
    public override string Description => "Primary data store. Completes READ, WRITE and SEARCH queries.";
    public override bool IsTerminal => true;

    public override bool Serves(RequestType type) =>
        type == RequestType.Read || type == RequestType.Write || type == RequestType.Search;

    public override bool Accepts(RequestType type) => Serves(type) || type == RequestType.Malicious;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 15;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 4f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (Serves(req.Type)) CompleteRequest(req);
        else if (req.Type == RequestType.Malicious) BreachRequest(req);
        else DropRequest(req, $"{NodeName} cannot process {req.Type} traffic");
    }
}

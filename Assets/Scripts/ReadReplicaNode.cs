using UnityEngine;

/// <summary>
/// Database Read Replica node.
/// Read-only copy that scales out Read traffic cheaply. Writes are forwarded
/// to the primary database if one is connected downstream.
/// </summary>
public class ReadReplicaNode : BaseNode
{
    protected override string DefaultNodeName => "Read Replica";
    protected override Color DefaultNodeColor => new Color(0.96f, 0.62f, 0.04f); // Amber

    protected override float DefaultPurchaseCost => 250f;
    protected override float DefaultBaseUpkeep => 20f;

    public override NodeCategory Category => NodeCategory.Data;
    public override string Description => "Read-only DB copy: completes READ queries quickly. Forwards writes to a connected primary.";

    public override bool Serves(RequestType type) => type == RequestType.Read;
    public override bool Accepts(RequestType type) =>
        type == RequestType.Read || type == RequestType.Malicious || ValidOutputCount > 0;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 35;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 6f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Read)
        {
            CompleteRequest(req, 1f, "READ");
            return;
        }

        base.OnRequestProcessed(req);
    }
}

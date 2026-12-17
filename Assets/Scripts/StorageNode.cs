using UnityEngine;

/// <summary>
/// S3-style object storage. Terminates Static and Upload traffic.
/// </summary>
public class StorageNode : BaseNode
{
    protected override string DefaultNodeName => "Storage";
    protected override Color DefaultNodeColor => new Color(0.55f, 0.60f, 0.72f); // Slate

    protected override float DefaultPurchaseCost => 300f;
    protected override float DefaultBaseUpkeep => 20f;

    public override NodeCategory Category => NodeCategory.Data;
    public override string Description => "Object storage (S3). Completes STATIC and UPLOAD requests.";
    public override bool IsTerminal => true;

    public override bool Serves(RequestType type) => type == RequestType.Static || type == RequestType.Upload;
    public override bool Accepts(RequestType type) => Serves(type) || type == RequestType.Malicious;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 20;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 5f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (Serves(req.Type)) CompleteRequest(req);
        else if (req.Type == RequestType.Malicious) BreachRequest(req);
        else DropRequest(req, $"{NodeName} cannot process {req.Type} traffic");
    }
}

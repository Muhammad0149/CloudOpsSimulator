using UnityEngine;

/// <summary>
/// General-purpose application server. Runs business logic and hands data
/// operations to the data tier. Can run AI Inference and Search itself (slowly)
/// when no specialised node is available.
/// </summary>
public class ComputeNode : BaseNode
{
    protected override string DefaultNodeName => "Compute Node";
    protected override Color DefaultNodeColor => new Color(0.29f, 0.87f, 0.50f);

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    public override NodeCategory Category => NodeCategory.Compute;
    public override string Description => "Application server. Passes data requests to Database/Storage; can run Search and Inference itself.";

    private bool CanRunLocally(RequestType type) => type == RequestType.Inference || type == RequestType.Search;

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        // Prefer a specialised downstream service when one is wired up...
        if (ValidOutputCount > 0 && TryDeliver(req, out _, out _))
        {
            return;
        }

        // ...otherwise handle compute-only work locally.
        if (CanRunLocally(req.Type))
        {
            CompleteRequest(req);
            return;
        }

        if (req.Type == RequestType.Malicious)
        {
            BreachRequest(req);
            return;
        }

        if (TryDeadLetter(req)) return;

        DropRequest(req, ValidOutputCount > 0
            ? (LastDeliveryHitOutage
                ? $"{NodeName}: the route for {req.Type} is down and there is no working alternative"
                : $"{NodeName}: downstream for {req.Type} is full or missing")
            : $"{NodeName} needs a downstream Database or Storage to complete {req.Type}");
    }
}

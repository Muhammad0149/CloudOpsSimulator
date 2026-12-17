using UnityEngine;

/// <summary>
/// Perimeter firewall. Inspects every payload on arrival and absorbs malicious
/// traffic with <see cref="DetectionChance"/> before it can reach internal services.
/// </summary>
public class FirewallNode : BaseNode
{
    protected override string DefaultNodeName => "Firewall";
    protected override Color DefaultNodeColor => new Color(0.94f, 0.27f, 0.27f);

    protected override float DefaultPurchaseCost => 150f;
    protected override float DefaultBaseUpkeep => 10f;

    public override NodeCategory Category => NodeCategory.Security;
    public override string Description => "Filters attacks at the edge (85% detection). Forwards clean traffic downstream.";

    [Header("Firewall Settings")]
    [Range(0f, 1f)]
    public float DetectionChance = 0.85f; // Chance a malicious request is caught here

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 30;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 12f;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious && Random.value < DetectionChance)
        {
            BlockRequest(req, "BLOCKED");
            return true; // Absorbed here — never queued, never forwarded further
        }

        return base.ReceiveRequest(req);
    }
}

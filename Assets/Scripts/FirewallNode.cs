using UnityEngine;

/// <summary>
/// Perimeter firewall. Inspects every payload on arrival and absorbs malicious traffic before it
/// can reach internal services. Strong against floods and injection, weak against password guessing
/// (see <see cref="AttackTypeInfo"/>).
/// </summary>
public class FirewallNode : BaseNode
{
    protected override string DefaultNodeName => "Firewall";
    protected override Color DefaultNodeColor => new Color(0.94f, 0.27f, 0.27f);

    protected override float DefaultPurchaseCost => 150f;
    protected override float DefaultBaseUpkeep => 10f;

    public override NodeCategory Category => NodeCategory.Security;
    public override string Description => $"First check at the edge. {AttackTypeInfo.DescribeStops(AttackTypeInfo.FirewallStops)} Ransomware can't get past it.";

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 30;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 12f;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious && Random.value < AttackTypeInfo.FirewallStops(req.Attack))
        {
            BlockRequest(req, "BLOCKED");
            return true; // Absorbed here — never queued, never forwarded further
        }

        return base.ReceiveRequest(req);
    }
}

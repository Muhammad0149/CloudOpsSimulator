using UnityEngine;

/// <summary>
/// Identity Provider / Auth Node (OAuth2 / OIDC / Cognito).
/// Layer-7 authentication gate: rejects nearly all password guessing and part of the other
/// attacks (see <see cref="AttackTypeInfo"/>), then forwards verified traffic downstream.
/// </summary>
public class AuthNode : BaseNode
{
    protected override string DefaultNodeName => "Identity Provider";
    protected override Color DefaultNodeColor => new Color(0.92f, 0.70f, 0.03f); // Amber Gold

    protected override float DefaultPurchaseCost => 220f;
    protected override float DefaultBaseUpkeep => 18f;

    public override NodeCategory Category => NodeCategory.Security;
    public override string Description => $"Checks who is asking. {AttackTypeInfo.DescribeStops(AttackTypeInfo.IdentityStops)} Ransomware can't get past it.";

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 20;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 8f;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious && Random.value < AttackTypeInfo.IdentityStops(req.Attack))
        {
            BlockRequest(req, "AUTH REJECTED");
            return true; // Neutralized here; not forwarded
        }

        return base.ReceiveRequest(req);
    }
}

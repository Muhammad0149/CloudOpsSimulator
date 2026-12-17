using UnityEngine;

/// <summary>
/// Identity Provider / Auth Node (OAuth2 / OIDC / Cognito).
/// Layer-7 authentication gate: rejects credential attacks and forged tokens
/// with high probability, then forwards verified traffic downstream.
/// </summary>
public class AuthNode : BaseNode
{
    protected override string DefaultNodeName => "Identity Provider";
    protected override Color DefaultNodeColor => new Color(0.92f, 0.70f, 0.03f); // Amber Gold

    protected override float DefaultPurchaseCost => 220f;
    protected override float DefaultBaseUpkeep => 18f;

    public override NodeCategory Category => NodeCategory.Security;
    public override string Description => "Authentication gate: rejects 90% of attacks with forged credentials. Forwards verified traffic.";

    [Header("Security Settings")]
    [Range(0f, 1f)]
    public float AuthDetectionChance = 0.90f;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 20;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 8f;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious && Random.value < AuthDetectionChance)
        {
            BlockRequest(req, "AUTH REJECTED");
            return true; // Neutralized here; not forwarded
        }

        return base.ReceiveRequest(req);
    }
}

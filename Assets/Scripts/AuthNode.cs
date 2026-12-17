using UnityEngine;

/// <summary>
/// Identity Provider / Auth Node (OAuth2 / OIDC / Cognito).
/// Layer-7 authentication filter that inspects incoming requests, detecting and
/// absorbing credential attacks and unauthorized malicious payloads with high probability.
/// </summary>
public class AuthNode : BaseNode
{
    protected override string DefaultNodeName => "Identity Provider";
    protected override Color DefaultNodeColor => new Color(0.92f, 0.70f, 0.03f); // Amber Gold

    protected override float DefaultPurchaseCost => 220f;
    protected override float DefaultBaseUpkeep => 18f;

    [Header("Security Settings")]
    [Range(0f, 1f)]
    public float AuthDetectionChance = 0.90f; // Catches 90% of auth/token attacks

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 20;
        ProcessingRatePerSecond = 5f;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious && Random.value < AuthDetectionChance)
        {
            Debug.Log($"[AUTH BLOCKED] {NodeName} intercepted malicious credential attack {req.Id}.");
            NetworkTelemetry.Instance?.RegisterBlocked();
            VFXManager.Instance?.SpawnBlockEffect(transform.position);
            VFXManager.Instance?.SpawnFloatingText(transform.position, "AUTH REJECTED", new Color(0.92f, 0.70f, 0.03f));
            return true; // Neutralized here; not forwarded
        }

        return base.ReceiveRequest(req);
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious payload {req.Id} slipped past {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
        }
        else
        {
            // Authenticated request successfully verified
            Debug.Log($"[AUTH VERIFIED] Request {req.Id} authenticated by {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
        }
    }
}

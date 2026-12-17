using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dead-Letter Queue (DLQ) node.
/// Captures and buffers failed or unprocessable requests instead of immediately dropping them.
/// Automatically or manually drains buffered failures, restoring customer reputation
/// for a small operational reprocessing fee.
/// </summary>
public class DeadLetterQueueNode : BaseNode
{
    protected override string DefaultNodeName => "Dead-Letter Queue";
    protected override Color DefaultNodeColor => new Color(0.70f, 0.15f, 0.15f); // Crimson / Dark Red

    protected override float DefaultPurchaseCost => 180f;
    protected override float DefaultBaseUpkeep => 12f;

    [Header("DLQ Settings")]
    public float ReprocessingFeePerRequest = 0.25f;
    public float ReputationRestorePerRequest = 0.20f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 60;
        ProcessingRatePerSecond = 2f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        // When DLQ processes a queued failed request, it repairs the failure
        if (req.Type != RequestType.Malicious)
        {
            NetworkTelemetry.Instance?.DeductCost(ReprocessingFeePerRequest);
            NetworkTelemetry.Instance?.ApplyReputationDelta(ReputationRestorePerRequest);

            Debug.Log($"[DLQ RESCUE] Rescued failed request {req.Id} (+{ReputationRestorePerRequest:F2}% Rep, -${ReprocessingFeePerRequest:F2}).");
            VFXManager.Instance?.SpawnFloatingText(transform.position, "+REP (DLQ)", new Color(0.10f, 0.73f, 0.61f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
        }
        else
        {
            Debug.LogWarning($"[DLQ DISPOSE] Disposed malicious payload {req.Id} quarantined in DLQ.");
            VFXManager.Instance?.SpawnBlockEffect(transform.position);
        }
    }
}

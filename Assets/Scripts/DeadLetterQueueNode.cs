using UnityEngine;

/// <summary>
/// Dead-Letter Queue. Never receives normal traffic: upstream nodes divert requests
/// here only when they would otherwise be dropped (full queues, no route, open circuit breaker).
/// Parked requests do not count as drops. If the DLQ is wired to a worker it re-drives
/// them (retry); otherwise it parks them and slowly restores reputation.
/// </summary>
public class DeadLetterQueueNode : BaseNode
{
    protected override string DefaultNodeName => "Dead-Letter Queue";
    protected override Color DefaultNodeColor => new Color(0.75f, 0.18f, 0.22f); // Crimson

    protected override float DefaultPurchaseCost => 180f;
    protected override float DefaultBaseUpkeep => 12f;

    public override NodeCategory Category => NodeCategory.Messaging;
    public override string Description => "Catches requests that would be dropped. Wire it to a worker to retry them; otherwise parks them.";

    // Durable buffer: being full is its job, and messages survive an outage.
    protected override bool WearsUnderLoad => false;
    protected override bool KeepsQueueOnFailure => true;

    [Header("DLQ Settings")]
    public float ReprocessingFeePerRequest = 0.25f;
    public float ReputationRestorePerRequest = 0.10f;
    public int MaxRetries = 2;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 60;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 3f;
    }

    // Parked messages never time out.
    protected override bool IsRequestExpired(NetworkRequest req) => false;

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (req.Type == RequestType.Malicious) return false;
        return base.ReceiveRequest(req);
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        NetworkTelemetry.Instance?.DeductCost(ReprocessingFeePerRequest, CostType.UsageFees);

        if (ValidOutputCount > 0 && req.RetryCount < MaxRetries)
        {
            // Re-drive: the retry gets a fresh deadline.
            req.RetryCount++;
            req.SpawnTime = Time.time;
            req.DeadLine = RequestTypeInfo.GetDeadline(req.Type) * SandboxRules.DeadlineScale;
            if (TryDeliver(req, out _, out _))
            {
                VFXManager.Instance?.SpawnFloatingText(transform.position, "RETRY", new Color(0.96f, 0.60f, 0.15f), true);
                return;
            }
        }

        // Park it: the customer gets an apology instead of an error.
        NetworkTelemetry.Instance?.ApplyReputationDelta(ReputationRestorePerRequest);
        NetworkTelemetry.Instance?.RegisterParked();
        VFXManager.Instance?.SpawnFloatingText(transform.position, "PARKED", new Color(0.10f, 0.73f, 0.61f), true);
    }
}

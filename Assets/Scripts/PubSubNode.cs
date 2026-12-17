using UnityEngine;

/// <summary>
/// Pub/Sub topic. Broadcasts every incoming message to all subscribers (fan-out).
/// The first delivery is the "real" request; the rest are copies that do the same work
/// but do not multiply revenue.
/// </summary>
public class PubSubNode : BaseNode
{
    protected override string DefaultNodeName => "Pub/Sub Topic";
    protected override Color DefaultNodeColor => new Color(0.38f, 0.65f, 0.98f); // Sky Blue

    protected override float DefaultPurchaseCost => 220f;
    protected override float DefaultBaseUpkeep => 15f;

    public override NodeCategory Category => NodeCategory.Messaging;
    public override string Description => "Fan-out: copies each message to every subscriber. Copies add load but no extra revenue.";

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 35;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 8f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (ValidOutputCount == 0)
        {
            DropRequest(req, $"{NodeName} has no subscribers");
            return;
        }

        bool originalDelivered = false;
        foreach (var subscriber in OutputNodes)
        {
            if (subscriber == null || subscriber is DeadLetterQueueNode) continue;
            if (!subscriber.Accepts(req.Type)) continue;

            NetworkRequest payload = originalDelivered ? req.CreateFanOutCopy() : req;
            if (subscriber.ReceiveRequest(payload))
            {
                TrafficVisualizer.Instance?.SpawnPayloadVisual(this, subscriber, req.Type);
                if (!originalDelivered) originalDelivered = true;
            }
        }

        if (!originalDelivered)
        {
            if (TryDeadLetter(req)) return;
            DropRequest(req, $"all subscribers of {NodeName} refused the message");
        }
    }
}

using UnityEngine;

/// <summary>
/// Pub/Sub Topic node (SNS / Kafka Topic / Google Cloud Pub/Sub).
/// Implements message fan-out patterns by duplicating every incoming request
/// and dispatching a copy to ALL connected output nodes simultaneously.
/// </summary>
public class PubSubNode : BaseNode
{
    protected override string DefaultNodeName => "Pub/Sub Topic";
    protected override Color DefaultNodeColor => new Color(0.15f, 0.39f, 0.92f); // Electric Blue / Royal Blue

    protected override float DefaultPurchaseCost => 220f;
    protected override float DefaultBaseUpkeep => 15f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 35;
        ProcessingRatePerSecond = 8f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count == 0)
        {
            Debug.LogWarning($"[DROP] Pub/Sub Topic {NodeName} has no registered subscribers! Message {req.Id} discarded.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
            return;
        }

        int delivered = 0;
        foreach (var subscriber in OutputNodes)
        {
            if (subscriber != null)
            {
                // Create fan-out clone of payload
                NetworkRequest clone = new NetworkRequest(req.Type);
                if (subscriber.ReceiveRequest(clone))
                {
                    delivered++;
                    TrafficVisualizer.Instance?.SpawnPayloadVisual(transform.position, subscriber.transform.position, req.Type);
                }
            }
        }

        if (delivered > 0)
        {
            Debug.Log($"[FAN-OUT] Pub/Sub topic {NodeName} broadcasted payload {req.Id} to {delivered} subscribers.");
        }
        else
        {
            Debug.LogWarning($"[DROP] All subscribers to Pub/Sub {NodeName} refused payload {req.Id}.");
            NetworkTelemetry.Instance?.RegisterDrop();
        }
    }
}

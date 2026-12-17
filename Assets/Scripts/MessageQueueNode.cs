using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Message Queue node (SQS / RabbitMQ).
/// Provides a massive FIFO buffer (capacity 100) that absorbs traffic spikes
/// and feeds downstream worker nodes asynchronously at a controlled dispatch rate.
/// </summary>
public class MessageQueueNode : BaseNode
{
    protected override string DefaultNodeName => "Message Queue";
    protected override Color DefaultNodeColor => new Color(0.39f, 0.40f, 0.95f); // Indigo

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    [Header("Queue Settings")]
    public float DispatchRatePerSecond = 4f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 100; // Deep buffer to withstand bursts
        ProcessingRatePerSecond = DispatchRatePerSecond;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count == 0)
        {
            Debug.LogWarning($"[DROP] Message Queue {NodeName} has no downstream consumers! Request {req.Id} dropped.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
            return;
        }

        // Forward to the first available downstream node that has buffer space
        foreach (var node in OutputNodes)
        {
            if (node != null && node.ReceiveRequest(req))
            {
                TrafficVisualizer.Instance?.SpawnPayloadVisual(transform.position, node.transform.position, req.Type);
                return;
            }
        }

        // If all workers are full, re-enqueue into this queue instead of dropping immediately
        if (IncomingQueue.Count < MaxQueueCapacity)
        {
            IncomingQueue.Enqueue(req);
            Debug.Log($"[QUEUE BUFFER] Downstream workers busy; request {req.Id} re-buffered in {NodeName}.");
        }
        else
        {
            Debug.LogWarning($"[DROP] Message Queue {NodeName} overflowed; request {req.Id} dropped.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}

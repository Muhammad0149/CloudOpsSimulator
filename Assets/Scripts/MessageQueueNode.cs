using UnityEngine;

/// <summary>
/// Message Queue (SQS / RabbitMQ).
/// Deep FIFO buffer that absorbs bursts and feeds downstream workers at their own pace.
/// Queued work is asynchronous, so it receives a longer deadline.
/// </summary>
public class MessageQueueNode : BaseNode
{
    protected override string DefaultNodeName => "Message Queue";
    protected override Color DefaultNodeColor => new Color(0.39f, 0.40f, 0.95f); // Indigo

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    public override NodeCategory Category => NodeCategory.Messaging;
    public override string Description => "100-slot async buffer: absorbs traffic spikes (+15s deadline) and feeds workers when they have room.";

    // Durable buffer: being full is its job, and messages survive an outage.
    protected override bool WearsUnderLoad => false;
    protected override bool KeepsQueueOnFailure => true;

    [Header("Queue Settings")]
    public float DispatchRatePerSecond = 8f;
    [Tooltip("Extra seconds of deadline granted to requests that enter the queue (async processing).")]
    public float DeadlineExtension = 15f;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 100;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = DispatchRatePerSecond;
    }

    public override bool ReceiveRequest(NetworkRequest req)
    {
        if (!base.ReceiveRequest(req)) return false;
        if (!req.HasQueueExtension)
        {
            req.DeadLine += DeadlineExtension;
            req.HasQueueExtension = true;
        }
        return true;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (ValidOutputCount == 0)
        {
            DropRequest(req, $"{NodeName} has no consumers");
            return;
        }

        if (TryDeliver(req, out _, out bool anyCompatible))
        {
            return;
        }

        if (!anyCompatible)
        {
            if (TryDeadLetter(req)) return;
            DropRequest(req, $"no consumer of {NodeName} can handle {req.Type}");
            return;
        }

        // Consumers are busy: keep the message buffered (it will expire if it waits too long).
        IncomingQueue.Enqueue(req);
        // Back off briefly so a saturated consumer isn't hammered every frame.
        ProcessingTimer = -0.15f;
    }
}

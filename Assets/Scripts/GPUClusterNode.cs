using UnityEngine;

/// <summary>
/// GPU Cluster node.
/// High-performance accelerator specialized for batching and executing
/// AI Inference requests. Earns a bonus on every inference it completes.
/// </summary>
public class GPUClusterNode : BaseNode
{
    protected override string DefaultNodeName => "GPU Cluster";
    protected override Color DefaultNodeColor => new Color(0.93f, 0.28f, 0.60f); // Neon Pink

    protected override float DefaultPurchaseCost => 400f;
    protected override float DefaultBaseUpkeep => 35f;

    public override NodeCategory Category => NodeCategory.Compute;
    public override string Description => "AI accelerator: completes INFERENCE requests fast with a 1.5x revenue bonus.";

    [Header("GPU Specs")]
    public float InferenceRewardMultiplier = 1.5f;

    public override bool Serves(RequestType type) => type == RequestType.Inference;
    public override bool Accepts(RequestType type) =>
        type == RequestType.Inference || type == RequestType.Malicious || ValidOutputCount > 0;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 20;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 8f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Inference)
        {
            CompleteRequest(req, InferenceRewardMultiplier, "AI");
            return;
        }

        base.OnRequestProcessed(req);
    }
}

using UnityEngine;

/// <summary>
/// GPU Cluster node.
/// High-performance compute node specialized for batching and executing
/// AI Inference requests at ultra-fast speeds. High capital and power upkeep.
/// </summary>
public class GPUClusterNode : BaseNode
{
    protected override string DefaultNodeName => "GPU Cluster";
    protected override Color DefaultNodeColor => new Color(0.93f, 0.28f, 0.60f); // Bright Fuchsia / Neon Pink

    protected override float DefaultPurchaseCost => 400f;
    protected override float DefaultBaseUpkeep => 35f;

    [Header("GPU Specs")]
    public float InferenceRewardMultiplier = 1.5f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 20;
        ProcessingRatePerSecond = 8f; // Rapid tensor processing
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Inference)
        {
            // Successfully completed specialized AI inference
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float baseReward = RequestTypeInfo.GetReward(req.Type);
            float totalReward = baseReward * InferenceRewardMultiplier;
            NetworkTelemetry.Instance?.AddRevenue(totalReward - baseReward); // Add extra bonus margin

            Debug.Log($"[SUCCESS] AI Inference {req.Id} processed by {NodeName} (+${totalReward:F2}).");
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${totalReward:F2} AI", new Color(0.93f, 0.28f, 0.60f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
            return;
        }

        if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious payload {req.Id} hit {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
            return;
        }

        // Non-AI traffic forwarded downstream if connections exist
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else
        {
            Debug.LogWarning($"[DROP] GPU Cluster cannot process non-AI traffic '{req.Type}' without downstream targets.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}

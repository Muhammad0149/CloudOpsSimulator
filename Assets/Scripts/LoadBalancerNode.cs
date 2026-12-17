using UnityEngine;

/// <summary>
/// Layer-7 load balancer. High-throughput router that spreads traffic round-robin
/// across its outputs, preferring nodes that directly serve each request type.
/// Routing itself lives in <see cref="BaseNode.ForwardRequest"/>.
/// </summary>
public class LoadBalancerNode : BaseNode
{
    protected override string DefaultNodeName => "Load Balancer";
    protected override Color DefaultNodeColor => new Color(0.22f, 0.55f, 0.97f);

    protected override float DefaultPurchaseCost => 150f;
    protected override float DefaultBaseUpkeep => 10f;

    public override NodeCategory Category => NodeCategory.Routing;
    public override string Description => "Spreads traffic round-robin across servers, sending each type to the best target.";

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 50;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 20f;
    }
}

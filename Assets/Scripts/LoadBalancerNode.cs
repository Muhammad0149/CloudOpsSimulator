using System.Collections.Generic;
using UnityEngine;

public class LoadBalancerNode : BaseNode
{
    protected override string DefaultNodeName => "Load Balancer";
    protected override Color DefaultNodeColor => Color.blue;

    protected override float DefaultPurchaseCost => 150f;
    protected override float DefaultBaseUpkeep => 10f;

    private int _rrIndex = 0;

    protected override void Awake()
    {
        base.Awake();
        // Load Balancers have much higher throughput and queues than standard nodes
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 50;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 20f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count == 0)
        {
            Debug.LogWarning($"[DROP] Load Balancer {NodeName} has no output targets!");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
            return;
        }

        // --- Smart API Gateway Routing ---
        List<BaseNode> specializedCandidates = new List<BaseNode>();
        List<BaseNode> computeCandidates = new List<BaseNode>();
        
        foreach (var node in OutputNodes)
        {
            if (node is DatabaseNode || node is StorageNode || node is CacheNode || node is CDNNode ||
                node is ReadReplicaNode || node is SearchEngineNode || node is GPUClusterNode || node is MessageQueueNode)
            {
                if (CanHandleType(node, req.Type)) specializedCandidates.Add(node);
            }
            else if (node is ComputeNode || node is ServerlessNode)
            {
                computeCandidates.Add(node);
            }
        }
        
        // Prefer specialized backends, fallback to compute tier
        List<BaseNode> candidates = specializedCandidates.Count > 0 ? specializedCandidates : computeCandidates;
        
        // Final fallback: just use whatever is connected
        if (candidates.Count == 0)
        {
            candidates.AddRange(OutputNodes);
        }

        BaseNode target = candidates[_rrIndex % candidates.Count];
        _rrIndex++;

        if (TryGetComponent<CircuitBreaker>(out var breaker))
        {
            if (!breaker.CanForward())
            {
                breaker.HandleBlockedRequest(req, this);
                return;
            }
        }

        if (!target.ReceiveRequest(req))
        {
            breaker?.RecordFailure();
            Debug.LogWarning($"[DROP] Target {target.NodeName} refused request from LB.");
        }
        else
        {
            breaker?.RecordSuccess();
            TrafficVisualizer.Instance?.SpawnPayloadVisual(transform.position, target.transform.position, req.Type);
        }
    }

    private bool CanHandleType(BaseNode node, RequestType type)
    {
        if (node is DatabaseNode && (type == RequestType.Read || type == RequestType.Write || type == RequestType.Search)) return true;
        if (node is ReadReplicaNode && type == RequestType.Read) return true;
        if (node is SearchEngineNode && type == RequestType.Search) return true;
        if (node is GPUClusterNode && type == RequestType.Inference) return true;
        if (node is MessageQueueNode) return true; // Can buffer any incoming payload
        if (node is StorageNode && (type == RequestType.Static || type == RequestType.Upload)) return true;
        if (node is CacheNode && type == RequestType.Read) return true;
        if (node is CDNNode && type == RequestType.Static) return true;
        return false;
    }

    protected override void ForwardRequest(NetworkRequest req) { }
}

using UnityEngine;

/// <summary>
/// Database Read Replica node.
/// Dedicated read-only replica scaling out Read query throughput.
/// Terminates Read traffic at high speeds with lower upkeep than a primary database.
/// Forwards Write queries to the primary database if connected, or warns on invalid write attempts.
/// </summary>
public class ReadReplicaNode : BaseNode
{
    protected override string DefaultNodeName => "Read Replica";
    protected override Color DefaultNodeColor => new Color(0.96f, 0.62f, 0.04f); // Amber / Yellow-Orange

    protected override float DefaultPurchaseCost => 250f;
    protected override float DefaultBaseUpkeep => 20f;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 35;
        ProcessingRatePerSecond = 6f; // Faster than primary DB for reads
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (req.Type == RequestType.Read)
        {
            Debug.Log($"[SUCCESS] Read query {req.Id} completed at Read Replica {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float reward = RequestTypeInfo.GetReward(req.Type);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${reward:F2} READ", new Color(0.96f, 0.62f, 0.04f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
            return;
        }

        if (req.Type == RequestType.Write)
        {
            // Read replicas cannot execute writes directly; must forward to primary DB
            if (OutputNodes.Count > 0)
            {
                Debug.Log($"[REPLICA FORWARD] Forwarding Write query {req.Id} to primary database...");
                ForwardRequest(req);
            }
            else
            {
                Debug.LogWarning($"[DROP] Read Replica {NodeName} cannot execute WRITE query {req.Id} without a master Database target!");
                NetworkTelemetry.Instance?.RegisterDrop();
                VFXManager.Instance?.SpawnDropEffect(transform.position);
            }
            return;
        }

        if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious request {req.Id} breached Read Replica {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
            return;
        }

        // Other traffic (e.g. static/inference)
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else
        {
            Debug.LogWarning($"[DROP] Read Replica {NodeName} cannot handle {req.Type} traffic.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}

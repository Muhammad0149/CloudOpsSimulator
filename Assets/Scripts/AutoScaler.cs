using System.Collections.Generic;
using UnityEngine;

public class AutoScaler : MonoBehaviour
{
    [Header("Auto-Scaling Policies")]
    [Tooltip("Whether dynamic auto-scaling is currently enabled for this compute cluster.")]
    public bool AutoScalingEnabled = true;

    [Tooltip("Minimum number of compute instances in this cluster (including primary).")]
    public int MinReplicas = 1;

    [Tooltip("Maximum allowed compute instances in this cluster.")]
    public int MaxReplicas = 4;

    [Tooltip("Queue saturation percentage (0.0 to 1.0) that triggers scale-up evaluation.")]
    [Range(0.5f, 1.0f)]
    public float ScaleUpThreshold = 0.80f;

    [Tooltip("Queue saturation percentage (0.0 to 1.0) that triggers scale-down evaluation.")]
    [Range(0.0f, 0.5f)]
    public float ScaleDownThreshold = 0.20f;

    [Tooltip("Consecutive seconds of sustained high saturation required before provisioning a replica.")]
    public float ScaleUpDelay = 4.0f;

    [Tooltip("Consecutive seconds of sustained low saturation required before deprovisioning a replica.")]
    public float ScaleDownDelay = 8.0f;

    [Header("Economy")]
    [Tooltip("Cost deducted from Budget to provision each replica instance.")]
    public float ReplicaCost = 150f;

    [Tooltip("Upkeep cost per minute incurred per active replica instance.")]
    public float ReplicaUpkeepPerMinute = 12f;

    [Header("Cluster Status")]
    [Tooltip("Whether this specific instance is a replica worker managed by a primary AutoScaler.")]
    public bool IsReplica = false;

    public int ActiveReplicaCount => 1 + _spawnedReplicas.Count;
    public float CurrentAverageSaturation { get; private set; } = 0f;

    private readonly List<BaseNode> _spawnedReplicas = new List<BaseNode>();
    private float _highLoadTimer = 0f;
    private float _lowLoadTimer = 0f;
    private BaseNode _primaryNode;

    private void Awake()
    {
        _primaryNode = GetComponent<BaseNode>();
    }

    private void Update()
    {
        // Replicas are passive worker nodes; only the primary controller runs auto-scaling logic
        if (IsReplica || !AutoScalingEnabled || _primaryNode == null) return;

        CleanDestroyedReplicas();
        EvaluateClusterSaturation();
    }

    private void CleanDestroyedReplicas()
    {
        for (int i = _spawnedReplicas.Count - 1; i >= 0; i--)
        {
            if (_spawnedReplicas[i] == null)
            {
                _spawnedReplicas.RemoveAt(i);
            }
        }
    }

    private void EvaluateClusterSaturation()
    {
        int totalQueue = _primaryNode.CurrentQueueCount;
        int totalCapacity = _primaryNode.MaxQueueCapacity;

        foreach (var replica in _spawnedReplicas)
        {
            if (replica != null)
            {
                totalQueue += replica.CurrentQueueCount;
                totalCapacity += replica.MaxQueueCapacity;
            }
        }

        CurrentAverageSaturation = totalCapacity > 0 ? (float)totalQueue / totalCapacity : 0f;

        // --- Scale-Up Check ---
        if (CurrentAverageSaturation >= ScaleUpThreshold && ActiveReplicaCount < MaxReplicas)
        {
            _highLoadTimer += Time.deltaTime;
            _lowLoadTimer = 0f;

            if (_highLoadTimer >= ScaleUpDelay)
            {
                _highLoadTimer = 0f;
                TryScaleUp();
            }
        }
        // --- Scale-Down Check ---
        else if (CurrentAverageSaturation <= ScaleDownThreshold && _spawnedReplicas.Count > 0)
        {
            _lowLoadTimer += Time.deltaTime;
            _highLoadTimer = 0f;

            if (_lowLoadTimer >= ScaleDownDelay)
            {
                _lowLoadTimer = 0f;
                TryScaleDown();
            }
        }
        else
        {
            _highLoadTimer = 0f;
            _lowLoadTimer = 0f;
        }
    }

    public bool TryScaleUp()
    {
        if (ActiveReplicaCount >= MaxReplicas) return false;

        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.Budget < ReplicaCost)
        {
            Debug.LogWarning($"[AUTOSCALER] Cannot scale up {_primaryNode.NodeName}: Insufficient budget (${NetworkTelemetry.Instance.Budget:N0} < ${ReplicaCost:N0}).");
            HUDManager.Instance?.ShowAlert($"[AUTOSCALER] Need ${ReplicaCost:N0} to scale up compute replica!");
            return false;
        }

        // Deduct provisioning cost
        NetworkTelemetry.Instance?.DeductCost(ReplicaCost);

        // Find adjacent position (offset horizontally along X axis)
        int replicaIndex = _spawnedReplicas.Count + 1;
        Vector3 spawnPos = transform.position + new Vector3(2.5f * replicaIndex, 0f, 0f);

        // Instantiate clone
        GameObject replicaObj = Instantiate(gameObject, spawnPos, transform.rotation);
        replicaObj.name = $"{_primaryNode.NodeName}_Replica_{replicaIndex}";

        BaseNode replicaNode = replicaObj.GetComponent<BaseNode>();
        if (replicaNode != null)
        {
            replicaNode.NodeName = $"{_primaryNode.NodeName} #{replicaIndex + 1}";
            replicaNode.BaseUpkeepPerMinute = ReplicaUpkeepPerMinute;
        }

        // Configure replica AutoScaler as passive worker
        AutoScaler replicaScaler = replicaObj.GetComponent<AutoScaler>();
        if (replicaScaler != null)
        {
            replicaScaler.IsReplica = true;
            replicaScaler.AutoScalingEnabled = false;
        }

        // Auto-wire topology:
        // 1. Upstream nodes feeding primary node should also feed the replica
        BaseNode[] allNodes = FindObjectsByType<BaseNode>(FindObjectsSortMode.None);
        foreach (var upstream in allNodes)
        {
            if (upstream != null && upstream != _primaryNode && upstream != replicaNode && upstream.OutputNodes.Contains(_primaryNode))
            {
                if (!upstream.OutputNodes.Contains(replicaNode))
                {
                    upstream.OutputNodes.Add(replicaNode);
                    NodePlacementManager.Instance?.CreateCableVisual(upstream, replicaNode);
                }
            }
        }

        // 2. Replica connects to all downstream targets that the primary connects to
        if (replicaNode != null)
        {
            replicaNode.OutputNodes.Clear();
            foreach (var downstream in _primaryNode.OutputNodes)
            {
                if (downstream != null)
                {
                    replicaNode.OutputNodes.Add(downstream);
                    NodePlacementManager.Instance?.CreateCableVisual(replicaNode, downstream);
                }
            }
        }

        _spawnedReplicas.Add(replicaNode);

        // Effects & Alerts
        VFXManager.Instance?.SpawnParticleBurst(spawnPos, _primaryNode.NodeColor, 16, 2.0f, 0.08f);
        VFXManager.Instance?.SpawnFloatingText(spawnPos, "+SCALE UP", new Color(0.22f, 0.82f, 1f));
        HUDManager.Instance?.ShowAlert($"[AUTOSCALER] Scaled UP {_primaryNode.NodeName} to {ActiveReplicaCount} replicas (-${ReplicaCost:N0})");
        Debug.Log($"[AUTOSCALER] Scaled UP {_primaryNode.NodeName} -> {ActiveReplicaCount} active replicas.");

        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    public bool TryScaleDown()
    {
        if (_spawnedReplicas.Count == 0) return false;

        // Choose the last replica to decommission
        BaseNode lastReplica = _spawnedReplicas[_spawnedReplicas.Count - 1];
        _spawnedReplicas.RemoveAt(_spawnedReplicas.Count - 1);

        if (lastReplica != null)
        {
            Vector3 pos = lastReplica.transform.position;
            lastReplica.Decommission();
            VFXManager.Instance?.SpawnFloatingText(pos, "-SCALE DOWN", new Color(0.6f, 0.65f, 0.75f));
        }

        HUDManager.Instance?.ShowAlert($"[AUTOSCALER] Scaled DOWN {_primaryNode.NodeName} to {ActiveReplicaCount} replicas.");
        Debug.Log($"[AUTOSCALER] Scaled DOWN {_primaryNode.NodeName} -> {ActiveReplicaCount} active replicas.");

        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    private void OnDestroy()
    {
        // When primary node is decommissioned or destroyed, decommission its replica workers
        if (!IsReplica)
        {
            foreach (var replica in _spawnedReplicas)
            {
                if (replica != null)
                {
                    Destroy(replica.gameObject);
                }
            }
            _spawnedReplicas.Clear();
        }
    }
}

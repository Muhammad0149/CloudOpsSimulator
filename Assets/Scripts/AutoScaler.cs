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
    public IReadOnlyList<BaseNode> Replicas => _spawnedReplicas;

    /// <summary>Makes a node rebuilt from a save file a replica of this one again.</summary>
    public void AdoptReplica(BaseNode replica)
    {
        _spawnedReplicas.Add(replica);
        if (!replica.TryGetComponent<AutoScaler>(out var scaler)) return;
        scaler.IsReplica = true;
        scaler.AutoScalingEnabled = false;
    }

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
        // An offline or isolated primary has an empty queue: don't mistake that for low load and
        // remove the replicas that are carrying the traffic.
        if (_primaryNode.IsFailed || _primaryNode.IsIsolated) return;

        int totalQueue = _primaryNode.CurrentQueueCount;
        int totalCapacity = _primaryNode.MaxQueueCapacity;

        foreach (var replica in _spawnedReplicas)
        {
            if (replica != null && replica.IsOnline)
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
            HUDManager.Instance?.ShowAlert($"Auto-scaler needs ${ReplicaCost:N0} to add a {_primaryNode.NodeName} replica", AlertType.Warning);
            return false;
        }

        if (!TryFindFreeSpot(out Vector3 spawnPos))
        {
            HUDManager.Instance?.ShowAlert($"Auto-scaler: no free space next to {_primaryNode.NodeName}", AlertType.Warning);
            return false;
        }

        NetworkTelemetry.Instance?.DeductCost(ReplicaCost, CostType.AutoScaling);

        int replicaNumber = _spawnedReplicas.Count + 2;
        GameObject replicaObj = Instantiate(gameObject, spawnPos, transform.rotation);
        replicaObj.name = $"{gameObject.name}_Replica_{replicaNumber}";

        BaseNode replicaNode = replicaObj.GetComponent<BaseNode>();
        if (replicaNode == null)
        {
            Destroy(replicaObj);
            return false;
        }

        // Instantiate copies runtime children (labels, cables, LEDs): strip the stale copies.
        replicaNode.StripClonedRuntimeChildren();
        replicaNode.SetBaseScale(_primaryNode.BaseScale);
        replicaNode.NodeName = $"{_primaryNode.NodeName} #{replicaNumber}";
        replicaNode.PurchaseCost = ReplicaCost;
        replicaNode.BaseUpkeepPerMinute = ReplicaUpkeepPerMinute;
        replicaNode.Tier = _primaryNode.Tier;
        replicaNode.MaxQueueCapacity = _primaryNode.MaxQueueCapacity;
        replicaNode.ProcessingRatePerSecond = _primaryNode.ProcessingRatePerSecond;
        replicaNode.OutputNodes.Clear();
        replicaNode.RefreshLabel();

        AutoScaler replicaScaler = replicaObj.GetComponent<AutoScaler>();
        if (replicaScaler != null)
        {
            replicaScaler.IsReplica = true;
            replicaScaler.AutoScalingEnabled = false;
        }

        // Auto-wire topology:
        // 1. Every upstream node feeding the primary also feeds the replica.
        foreach (var upstream in BaseNode.AllNodes)
        {
            if (upstream != null && upstream != _primaryNode && upstream != replicaNode &&
                upstream.OutputNodes.Contains(_primaryNode))
            {
                upstream.ConnectTo(replicaNode);
            }
        }

        // 2. The replica connects to every downstream target of the primary.
        foreach (var downstream in _primaryNode.OutputNodes)
        {
            if (downstream != null) replicaNode.ConnectTo(downstream);
        }

        _spawnedReplicas.Add(replicaNode);

        VFXManager.Instance?.SpawnParticleBurst(spawnPos, _primaryNode.NodeColor, 16, 2.0f, 0.08f);
        VFXManager.Instance?.SpawnFloatingText(spawnPos, "+SCALE UP", new Color(0.22f, 0.82f, 1f));
        HUDManager.Instance?.ShowAlert($"Auto-scaled {_primaryNode.NodeName} up to {ActiveReplicaCount} instances (-${ReplicaCost:N0})", AlertType.Info);
        Debug.Log($"[AUTOSCALER] Scaled UP {_primaryNode.NodeName} -> {ActiveReplicaCount} instances.");

        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    /// <summary>Finds an unoccupied grid cell near the primary node.</summary>
    private bool TryFindFreeSpot(out Vector3 position)
    {
        Vector3 origin = transform.position;
        Vector3[] offsets =
        {
            new Vector3(2f, 0f, 0f), new Vector3(-2f, 0f, 0f), new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -2f),
            new Vector3(2f, 0f, 2f), new Vector3(-2f, 0f, 2f), new Vector3(2f, 0f, -2f), new Vector3(-2f, 0f, -2f),
            new Vector3(4f, 0f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, 4f), new Vector3(0f, 0f, -4f)
        };

        foreach (var off in offsets)
        {
            Vector3 candidate = new Vector3(Mathf.Round(origin.x + off.x), origin.y, Mathf.Round(origin.z + off.z));
            bool occupied = NodePlacementManager.Instance != null
                ? NodePlacementManager.Instance.IsPositionOccupied(candidate, 1.2f)
                : false;
            if (!occupied)
            {
                position = candidate;
                return true;
            }
        }

        position = origin;
        return false;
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

        HUDManager.Instance?.ShowAlert($"Auto-scaled {_primaryNode.NodeName} down to {ActiveReplicaCount} instances", AlertType.Info);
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
                    BaseNode.RemoveFromTopology(replica);
                    Destroy(replica.gameObject);
                }
            }
            _spawnedReplicas.Clear();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>Saving and restoring one node (see <see cref="SaveManager"/>).</summary>
public abstract partial class BaseNode
{
    public NodeState CaptureState(IReadOnlyDictionary<BaseNode, int> ids)
    {
        var s = new NodeState
        {
            Service = NodePlacementManager.GetServiceIndex(this),
            Name = NodeName,
            Position = transform.position,
            Tier = Tier,
            QueueCapacity = MaxQueueCapacity,
            ProcessingRate = ProcessingRatePerSecond,
            PurchaseCost = PurchaseCost,
            UpkeepPerMinute = BaseUpkeepPerMinute,
            Health = Health,
            Failed = IsFailed,
            MemoryLeak = HasMemoryLeak,
            Infected = IsInfected,
            Locked = IsLocked,
            Isolated = IsIsolated,
            SpreadTimer = _spreadTimer,
            LockTimer = _lockTimer,
            RepairTimer = _repairTimer,
            RepairDuration = _repairDuration,
            AutoRestartTimer = _autoRestartTimer,
            Completed = TotalCompleted,
            Forwarded = TotalForwarded,
            Dropped = TotalDropped,
            Blocked = TotalBlocked,
            Breaches = TotalBreaches
        };

        foreach (var o in OutputNodes)
            if (o != null && ids.TryGetValue(o, out int id)) s.Outputs.Add(id);

        foreach (NetworkRequest r in IncomingQueue)
        {
            s.Queue.Add(new RequestState
            {
                Type = r.Type, Attack = r.Attack, Age = r.Age, Deadline = r.DeadLine,
                FanOutCopy = r.IsFanOutCopy, QueueExtension = r.HasQueueExtension, Retries = r.RetryCount
            });
        }

        if (TryGetComponent<CircuitBreaker>(out var breaker))
        {
            s.Breaker = breaker.State;
            s.BreakerCooldown = breaker.CooldownRemaining;
            s.BreakerTrips = breaker.TripCount;
        }
        return s;
    }

    /// <summary>Applies saved values to a freshly spawned node. Cables are connected afterwards.</summary>
    public void RestoreState(NodeState s)
    {
        NodeName = s.Name;
        Tier = s.Tier;
        MaxQueueCapacity = s.QueueCapacity;
        ProcessingRatePerSecond = s.ProcessingRate;
        PurchaseCost = s.PurchaseCost;
        BaseUpkeepPerMinute = s.UpkeepPerMinute;

        Health = Mathf.Clamp(s.Health, 0f, MaxHealth);
        IsFailed = s.Failed;
        HasMemoryLeak = s.MemoryLeak;
        IsInfected = s.Infected;
        IsLocked = s.Locked;
        _spreadTimer = s.SpreadTimer;
        _lockTimer = s.LockTimer;
        SetIsolated(s.Isolated);
        _repairTimer = s.RepairTimer;
        _repairDuration = s.RepairDuration;
        _autoRestartTimer = s.AutoRestartTimer;
        _wearWarned = Health <= WearWarningHealth;
        _bodyColorDirty = true;

        TotalCompleted = s.Completed;
        TotalForwarded = s.Forwarded;
        TotalDropped = s.Dropped;
        TotalBlocked = s.Blocked;
        TotalBreaches = s.Breaches;

        IncomingQueue.Clear();
        foreach (RequestState r in s.Queue)
        {
            IncomingQueue.Enqueue(new NetworkRequest(r.Type)
            {
                Attack = r.Attack, SpawnTime = Time.time - r.Age, DeadLine = r.Deadline,
                IsFanOutCopy = r.FanOutCopy, HasQueueExtension = r.QueueExtension, RetryCount = r.Retries
            });
        }

        if (TryGetComponent<CircuitBreaker>(out var breaker)) breaker.RestoreState(s.Breaker, s.BreakerCooldown, s.BreakerTrips);
        RefreshLabel();
    }
}

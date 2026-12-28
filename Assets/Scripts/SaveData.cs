using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything needed to rebuild a Survival or Sandbox session. Plain data, written as JSON by
/// <see cref="SaveSystem"/>. Nodes refer to each other by their position in <see cref="Nodes"/> (-1 = none).
/// Raise <see cref="CurrentVersion"/> when a change makes older files unreadable or changes a field's meaning.
/// </summary>
[Serializable]
public class SaveGame
{
    public const int CurrentVersion = 1;

    public int Version;
    public GameMode Mode;
    public string SavedAtUtc = ""; // ISO 8601

    public TelemetryState Telemetry = new TelemetryState();
    public WaveState Wave = new WaveState();
    public List<NodeState> Nodes = new List<NodeState>();
    public IncidentLogState Incidents = new IncidentLogState();
    // The default is what files without this field get: their traffic always grew.
    public SandboxRules Sandbox = new SandboxRules { GrowthPerWave = 0.25f };
}

[Serializable]
public class TelemetryState
{
    public float Budget, Reputation, Goodput;
    public int Generated, Successful, Dropped, Throttled, Parked, Breaches, Blocked;
    public float SessionTime, PeakRps, Revenue, UpkeepPaid;
    public string LastDropReason = "", LastBreachedNode = "";
    public AttackType LastBreach;
    public int[] AttacksBlocked = new int[0], AttacksBreached = new int[0]; // per AttackType
    public float[] RpsHistory = new float[0];     // oldest first
    public float[] RevenueBuckets = new float[0]; // oldest first
    public float[] FeeBuckets = new float[0];     // oldest first
    public float[] Costs = new float[0];          // per CostType
    public float[] IncomeByType = new float[0];   // per RequestType
    public float Sales;
    public List<MetricSample> Samples = new List<MetricSample>(); // oldest first
    public int OverloadsPredicted, PredictionsCameTrue;
}

[Serializable]
public class WaveState
{
    public int Wave;
    public float WaveTimer;
    public bool TrafficStarted;
    public float PreparationTime;
}

[Serializable]
public class NodeState
{
    public int Service = -1; // dock index
    public string Name = "";
    public Vector3 Position;
    public int Tier = 1;
    public int QueueCapacity;
    public float ProcessingRate;
    public float PurchaseCost;
    public float UpkeepPerMinute;
    public List<int> Outputs = new List<int>();
    public List<RequestState> Queue = new List<RequestState>();
    public int ReplicaOf = -1; // auto-scaled copies: the primary node

    public float Health = 100f;
    public bool Failed, MemoryLeak;
    public bool Infected, Locked, Isolated;
    public float SpreadTimer, LockTimer;
    public float RepairTimer, RepairDuration, AutoRestartTimer;

    public int Completed, Forwarded, Dropped, Blocked, Breaches;

    public BreakerState Breaker;
    public float BreakerCooldown;
    public int BreakerTrips;
}

[Serializable]
public class RequestState
{
    public RequestType Type;
    public AttackType Attack;
    public float Age, Deadline;
    public bool FanOutCopy, QueueExtension;
    public int Retries;
}

[Serializable]
public class IncidentLogState
{
    public float NextIn;
    public int LastRandomType = -1;
    public List<IncidentState> History = new List<IncidentState>();
}

[Serializable]
public class IncidentState
{
    public IncidentType Type;
    public IncidentPhase Phase;
    public IncidentOutcome Outcome;
    public int Node = -1, From = -1, To = -1;
    public string TargetName = "", SpreadFrom = "";
    public float WarnedAt, StartedAt, NoticedAt, ResolvedAt, PhaseEndsAt, FixDoneAt;
    public bool WasOnlyRoute, CausedOutage, HardwareFault;
    public float Strength;
    public int Dropped, Breaches, Blocked, DropBase, BreachBase, BlockBase;
}

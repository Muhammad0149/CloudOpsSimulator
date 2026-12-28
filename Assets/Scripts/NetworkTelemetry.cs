using UnityEngine;

/// <summary>
/// Economy engine and live metrics: budget, reputation, throughput, goodput,
/// drops, breaches, cash-flow and defeat conditions.
/// </summary>
public class NetworkTelemetry : MonoBehaviour
{
    public static NetworkTelemetry Instance;

    [Header("Economy Settings")]
    public float Budget = 1000f;
    public float NodeUpkeepInterval = 5f;

    [Header("Reputation Settings")]
    public float Reputation = 100f;
    public float ReputationDropPenalty = 0.5f;
    public float ReputationThrottlePenalty = 0.1f;
    public float ReputationRegenPerSecond = 0.5f;

    [Header("Live Metrics (Read-Only)")]
    public int TotalRequestsGenerated = 0;
    public int TotalRequestsSuccessful = 0;
    public int TotalRequestsDropped = 0;
    public int TotalRequestsThrottled = 0;
    public int TotalRequestsParked = 0;
    public int TotalBreaches = 0;
    public int TotalBlocked = 0;

    /// <summary>Attacks stopped and let in, per AttackType.</summary>
    public int[] AttacksBlocked { get; private set; } = new int[AttackTypeInfo.Count];
    public int[] AttacksBreached { get; private set; } = new int[AttackTypeInfo.Count];
    public float CurrentRPS = 0f;
    public float GoodputPercentage = 100f;

    [Header("Game Over & Session Stats")]
    public float BankruptcyThreshold = -1000f;
    public bool IsGameOver { get; private set; } = false;
    public float SessionTime { get; private set; } = 0f;
    public float PeakRPS { get; private set; } = 0f;
    public float TotalRevenueEarned { get; private set; } = 0f;
    public float TotalUpkeepPaid => Costs[(int)CostType.Upkeep];

    /// <summary>Money spent so far, per CostType. Undone purchases don't count.</summary>
    public float[] Costs { get; private set; } = new float[CostTypes];

    /// <summary>Money earned so far, per RequestType.</summary>
    public float[] IncomeByType { get; private set; } = new float[RequestTypeInfo.All.Length];

    /// <summary>Money from sold services. Not part of the revenue.</summary>
    public float SalesIncome { get; private set; } = 0f;

    /// <summary>The course of the game since the traffic started, for the metrics panel.</summary>
    public MetricsHistory Metrics { get; } = new MetricsHistory();

    /// <summary>Overloads the early warnings predicted, and how many of them really came.</summary>
    [HideInInspector] public int OverloadsPredicted, PredictionsCameTrue;

    private static readonly int CostTypes = System.Enum.GetValues(typeof(CostType)).Length;

    /// <summary>Human-readable reason of the most recent drop (for the HUD advisor).</summary>
    public string LastDropReason { get; private set; } = "";
    public float LastDropTime { get; private set; } = -100f;

    /// <summary>Name of the node that was most recently breached.</summary>
    public string LastBreachedNode { get; private set; } = "";
    public AttackType LastBreach { get; private set; }

    // Cash-flow tracking (rolling 60s window)
    private readonly float[] _revenueBuckets = new float[60];
    private float _revenueThisSecond = 0f;
    private int _revenueBucketIndex = 0;
    public float RevenuePerMinute { get; private set; } = 0f;
    public float UpkeepPerMinute { get; private set; } = 0f;

    // Costs that come with the traffic: usage fees and attacks that got in (same 60s window)
    private readonly float[] _feeBuckets = new float[60];
    private float _feesThisSecond = 0f;
    public float FeesPerMinute { get; private set; } = 0f;

    /// <summary>What it costs to keep going: upkeep, usage fees and attacks, but nothing bought once.</summary>
    public float RunningCostPerMinute => UpkeepPerMinute + FeesPerMinute;
    public float NetIncomePerMinute => RevenuePerMinute - RunningCostPerMinute;

    // Totals at the last history sample
    private int _sampledServed, _sampledLost;
    private float _responseSum;

    private int _requestsThisSecond = 0;
    private float _rpsTimer = 0f;
    private float _upkeepTimer = 0f;

    // RPS history for sparkline display (last 60 seconds)
    public float[] RpsHistory { get; private set; } = new float[60];
    private int _rpsHistoryIndex = 0;

    // Speed control
    public float CurrentSpeedMultiplier { get; private set; } = 1f;
    public bool IsPaused => Time.timeScale <= 0f && !IsGameOver;
    private float _cachedSpeed = 1f;

    public bool IsSandbox => CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Sandbox;
    public bool HasUnlimitedMoney => IsSandbox && SandboxRules.Current.HasUnlimitedMoney;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f; // Ensure time flows when reloading after Game Over
    }

    private void Start()
    {
        RecalculateUpkeep();
    }

    private void Update()
    {
        if (IsGameOver) return;

        SessionTime += Time.deltaTime;

        _rpsTimer += Time.deltaTime;
        if (_rpsTimer >= 1.0f)
        {
            _rpsTimer -= 1.0f;

            CurrentRPS = _requestsThisSecond;
            if (CurrentRPS > PeakRPS) PeakRPS = CurrentRPS;
            _requestsThisSecond = 0;

            RpsHistory[_rpsHistoryIndex] = CurrentRPS;
            _rpsHistoryIndex = (_rpsHistoryIndex + 1) % RpsHistory.Length;

            RecalculateUpkeep();
            RecordSample(1f);

            _revenueBuckets[_revenueBucketIndex] = _revenueThisSecond;
            _feeBuckets[_revenueBucketIndex] = _feesThisSecond;
            _revenueBucketIndex = (_revenueBucketIndex + 1) % _revenueBuckets.Length;
            _revenueThisSecond = 0f;
            _feesThisSecond = 0f;

            RecalculateRevenue();
            CalculateGoodput();
        }

        _upkeepTimer += Time.deltaTime;
        if (_upkeepTimer >= NodeUpkeepInterval)
        {
            _upkeepTimer -= NodeUpkeepInterval;
            DeductNodeUpkeep();
        }

        // Checked before regenerating: the tiny regen below would lift 0 back above 0 every frame.
        bool reputationLost = Reputation <= 0f;
        ApplyReputationDelta(ReputationRegenPerSecond * Time.deltaTime);

        // Sandbox mode: no defeat, and infinite capital unless the player set a budget.
        if (IsSandbox)
        {
            if (HasUnlimitedMoney && Budget < 50000f) Budget = 99999f;
            return;
        }

        if (Budget <= BankruptcyThreshold)
        {
            TriggerGameOver($"BANKRUPTCY: Operating capital fell below -${Mathf.Abs(BankruptcyThreshold):N0}.");
        }
        else if (reputationLost)
        {
            TriggerGameOver("SLA COLLAPSE: Customer reputation reached 0%. Too many requests were dropped or breached.");
        }
    }

    // ─── Money ───────────────────────────────────────

    public void DeductCost(float amount, CostType type)
    {
        Budget -= amount;
        Costs[(int)type] += amount;
        if (type == CostType.UsageFees || type == CostType.Attacks) _feesThisSecond += amount;
    }

    /// <summary>Income from operations (counts towards revenue stats).</summary>
    public void AddRevenue(float amount)
    {
        Budget += amount;
        TotalRevenueEarned += amount;
        _revenueThisSecond += amount;
    }

    /// <summary>Takes back a purchase (undo): the full price returns, as if it had never been spent.</summary>
    public void Refund(float amount, CostType type)
    {
        Budget += amount;
        Costs[(int)type] -= amount;
    }

    /// <summary>Money from selling a service (does NOT count as revenue).</summary>
    public void AddSale(float amount)
    {
        Budget += amount;
        SalesIncome += amount;
    }

    public bool CanAfford(float amount) => Budget >= amount;

    // ─── Events ──────────────────────────────────────

    public void TriggerGameOver(string reason)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        CalculateGoodput();
        if (_rpsTimer > 0.001f) RecordSample(_rpsTimer);
        Metrics.Finish(); // so the charts end with the defeat
        SaveManager.Instance?.OnGameOver();
        Debug.LogWarning($"[GAME OVER] {reason}");
        Time.timeScale = 0f; // Freeze simulation loop
        HUDManager.Instance?.ShowGameOverModal(reason, SessionTime, TotalRequestsSuccessful, GoodputPercentage, PeakRPS, TotalRevenueEarned);
    }

    public void RegisterRequestSpawned()
    {
        TotalRequestsGenerated++;
        _requestsThisSecond++;
    }

    /// <summary>Registers a completed request and pays its reward. Returns the amount earned.</summary>
    public float RegisterSuccess(RequestType type = RequestType.Static, float rewardMultiplier = 1f, float responseSeconds = 0f)
    {
        TotalRequestsSuccessful++;
        SoundManager.Play(Sound.RequestServed);
        _responseSum += responseSeconds;
        float reward = RequestTypeInfo.GetReward(type) * rewardMultiplier;
        AddRevenue(reward);
        IncomeByType[(int)type] += reward;
        CampaignManager.Instance?.RegisterSuccess();
        return reward;
    }

    public void RegisterDrop(RequestType type = RequestType.Static, string reason = "")
    {
        TotalRequestsDropped++;
        SoundManager.Play(Sound.RequestDropped);
        ApplyReputationDelta(-ReputationDropPenalty);
        if (!string.IsNullOrEmpty(reason))
        {
            LastDropReason = reason;
            LastDropTime = Time.time;
        }
    }

    public void RegisterThrottled()
    {
        TotalRequestsThrottled++;
        ApplyReputationDelta(-ReputationThrottlePenalty);
    }

    public void RegisterParked()
    {
        TotalRequestsParked++;
    }

    public void RegisterBreach(BaseNode node, AttackType attack)
    {
        TotalBreaches++;
        SoundManager.Play(Sound.AttackBreach);
        AttacksBreached[(int)attack]++;
        DeductCost(AttackTypeInfo.GetBreachCost(attack), CostType.Attacks);
        ApplyReputationDelta(-AttackTypeInfo.GetBreachReputation(attack));
        LastBreach = attack;
        LastBreachedNode = node.NodeName;
        CampaignManager.Instance?.RegisterBreach();

        // The first one of each type explains how to stop the rest.
        if (AttacksBreached[(int)attack] == 1)
            HUDManager.Instance?.ShowAlert($"{AttackTypeInfo.GetName(attack)} got into {node.NodeName}. {AttackTypeInfo.GetAdvice(attack)}.", AlertType.Danger);
    }

    // Losing data hurts much more than losing a server that only passes requests on.
    public const float LockedDataCost = 100f;
    public const float LockedDataReputation = 10f;
    public const float LockedServiceReputation = 3f;

    /// <summary>Ransomware has locked a service's files.</summary>
    public void RegisterDataLocked(BaseNode node)
    {
        bool holdsData = node.Category == NodeCategory.Data;
        if (holdsData) DeductCost(LockedDataCost, CostType.Attacks);
        ApplyReputationDelta(-(holdsData ? LockedDataReputation : LockedServiceReputation));
    }

    public void RegisterBlocked(AttackType attack)
    {
        TotalBlocked++;
        SoundManager.Play(Sound.AttackBlocked);
        AttacksBlocked[(int)attack]++;
        CampaignManager.Instance?.RegisterBlock();
        // Intentionally no Budget/Reputation/Goodput impact — this is the
        // system working correctly, not a success or a failure event.
    }

    public void ApplyReputationDelta(float delta)
    {
        Reputation = Mathf.Clamp(Reputation + delta, 0f, 100f);
    }

    /// <summary>Starts all counters again (sandbox), so a change can be measured on its own.</summary>
    public void ResetStatistics()
    {
        IncidentManager.Instance?.OnStatisticsReset(); // needs the old totals
        TotalRequestsGenerated = TotalRequestsSuccessful = TotalRequestsDropped = 0;
        TotalRequestsThrottled = TotalRequestsParked = TotalBreaches = TotalBlocked = 0;
        System.Array.Clear(AttacksBlocked, 0, AttacksBlocked.Length);
        System.Array.Clear(AttacksBreached, 0, AttacksBreached.Length);
        TotalRevenueEarned = SalesIncome = 0f;
        System.Array.Clear(Costs, 0, Costs.Length);
        System.Array.Clear(IncomeByType, 0, IncomeByType.Length);
        Metrics.Clear();
        _sampledServed = _sampledLost = 0;
        _responseSum = 0f;
        OverloadsPredicted = PredictionsCameTrue = 0;
        PeakRPS = CurrentRPS;
        Reputation = 100f;
        LastDropReason = LastBreachedNode = "";
        CalculateGoodput();
    }

    private void CalculateGoodput()
    {
        int totalFinished = TotalRequestsSuccessful + TotalRequestsDropped + TotalBreaches + TotalRequestsThrottled;
        GoodputPercentage = totalFinished > 0
            ? ((float)TotalRequestsSuccessful / totalFinished) * 100f
            : 100f;
    }

    private void RecalculateRevenue()
    {
        int window = Mathf.RoundToInt(Mathf.Clamp(SessionTime, 1f, 60f));
        GetRecentRates(window, out float revenue, out float fees);
        RevenuePerMinute = revenue;
        FeesPerMinute = fees;
    }

    /// <summary>Income and traffic-related costs per minute, measured over the last few seconds (up to 60).</summary>
    public void GetRecentRates(int seconds, out float revenue, out float fees)
    {
        revenue = fees = 0f;
        for (int i = 1; i <= seconds; i++)
        {
            int slot = (_revenueBucketIndex - i + _revenueBuckets.Length) % _revenueBuckets.Length;
            revenue += _revenueBuckets[slot];
            fees += _feeBuckets[slot];
        }
        revenue *= 60f / seconds;
        fees *= 60f / seconds;
    }

    private void RecordSample(float seconds)
    {
        if (WaveManager.Instance != null && !WaveManager.Instance.TrafficEnabled) return;

        int lost = TotalRequestsDropped + TotalRequestsThrottled + TotalBreaches;
        Metrics.Add(new MetricSample
        {
            Time = SessionTime, Seconds = seconds, Budget = Budget, Reputation = Reputation,
            Earned = _revenueThisSecond, RunningCost = _feesThisSecond + UpkeepPerMinute * seconds / 60f,
            Served = TotalRequestsSuccessful - _sampledServed, Lost = lost - _sampledLost, ResponseSum = _responseSum,
            Wave = WaveManager.Instance != null ? WaveManager.Instance.CurrentWave : 0
        });
        _sampledServed = TotalRequestsSuccessful;
        _sampledLost = lost;
        _responseSum = 0f;
    }

    private void RecalculateUpkeep()
    {
        float total = 0f;
        var nodes = BaseNode.AllNodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] != null) total += nodes[i].GetCurrentUpkeepPerMinute();
        }
        UpkeepPerMinute = total;
    }

    private void DeductNodeUpkeep()
    {
        // No bills during the preparation phase: nothing can earn money yet.
        if (WaveManager.Instance != null && !WaveManager.Instance.TrafficEnabled) return;

        RecalculateUpkeep();
        DeductCost(UpkeepPerMinute * (NodeUpkeepInterval / 60f), CostType.Upkeep);
    }

    // ─── Saving ──────────────────────────────────────

    public TelemetryState CaptureState() => new TelemetryState
    {
        Budget = Budget, Reputation = Reputation, Goodput = GoodputPercentage,
        Generated = TotalRequestsGenerated, Successful = TotalRequestsSuccessful, Dropped = TotalRequestsDropped,
        Throttled = TotalRequestsThrottled, Parked = TotalRequestsParked, Breaches = TotalBreaches, Blocked = TotalBlocked,
        SessionTime = SessionTime, PeakRps = PeakRPS, Revenue = TotalRevenueEarned, UpkeepPaid = TotalUpkeepPaid,
        LastDropReason = LastDropReason, LastBreachedNode = LastBreachedNode, LastBreach = LastBreach,
        AttacksBlocked = (int[])AttacksBlocked.Clone(), AttacksBreached = (int[])AttacksBreached.Clone(),
        RpsHistory = Unroll(RpsHistory, _rpsHistoryIndex),
        RevenueBuckets = Unroll(_revenueBuckets, _revenueBucketIndex),
        FeeBuckets = Unroll(_feeBuckets, _revenueBucketIndex),
        Costs = (float[])Costs.Clone(), IncomeByType = (float[])IncomeByType.Clone(), Sales = SalesIncome,
        Samples = new System.Collections.Generic.List<MetricSample>(Metrics.Samples),
        OverloadsPredicted = OverloadsPredicted, PredictionsCameTrue = PredictionsCameTrue
    };

    public void RestoreState(TelemetryState s)
    {
        Budget = s.Budget;
        Reputation = s.Reputation;
        GoodputPercentage = s.Goodput;
        TotalRequestsGenerated = s.Generated;
        TotalRequestsSuccessful = s.Successful;
        TotalRequestsDropped = s.Dropped;
        TotalRequestsThrottled = s.Throttled;
        TotalRequestsParked = s.Parked;
        TotalBreaches = s.Breaches;
        TotalBlocked = s.Blocked;
        SessionTime = s.SessionTime;
        PeakRPS = s.PeakRps;
        TotalRevenueEarned = s.Revenue;
        System.Array.Copy(s.Costs, Costs, Mathf.Min(s.Costs.Length, Costs.Length));
        Costs[(int)CostType.Upkeep] = s.UpkeepPaid; // the only cost that older files have
        System.Array.Copy(s.IncomeByType, IncomeByType, Mathf.Min(s.IncomeByType.Length, IncomeByType.Length));
        SalesIncome = s.Sales;
        Metrics.Restore(s.Samples);
        OverloadsPredicted = s.OverloadsPredicted;
        PredictionsCameTrue = s.PredictionsCameTrue;
        _sampledServed = s.Successful;
        _sampledLost = s.Dropped + s.Throttled + s.Breaches;
        LastDropReason = s.LastDropReason;
        LastBreachedNode = s.LastBreachedNode;
        LastBreach = s.LastBreach;
        System.Array.Copy(s.AttacksBlocked, AttacksBlocked, Mathf.Min(s.AttacksBlocked.Length, AttacksBlocked.Length));
        System.Array.Copy(s.AttacksBreached, AttacksBreached, Mathf.Min(s.AttacksBreached.Length, AttacksBreached.Length));

        // Both ring buffers continue at slot 0, which holds the oldest value.
        System.Array.Copy(s.RpsHistory, RpsHistory, Mathf.Min(s.RpsHistory.Length, RpsHistory.Length));
        System.Array.Copy(s.RevenueBuckets, _revenueBuckets, Mathf.Min(s.RevenueBuckets.Length, _revenueBuckets.Length));
        System.Array.Copy(s.FeeBuckets, _feeBuckets, Mathf.Min(s.FeeBuckets.Length, _feeBuckets.Length));
        _rpsHistoryIndex = 0;
        _revenueBucketIndex = 0;
        CurrentRPS = RpsHistory[RpsHistoryIndex];
        RecalculateRevenue();
        RecalculateUpkeep();
    }

    /// <summary>Copies a ring buffer in order, oldest value first.</summary>
    private static float[] Unroll(float[] ring, int oldest)
    {
        var result = new float[ring.Length];
        for (int i = 0; i < ring.Length; i++) result[i] = ring[(oldest + i) % ring.Length];
        return result;
    }

    // ─── Speed Control ───────────────────────────────

    public static readonly float[] SpeedSteps = { 0.5f, 1f, 2f, 3f };

    /// <summary>Sets the simulation speed multiplier (0 = paused, 1 = normal, 2 = fast, etc.).</summary>
    public void SetSpeed(float multiplier)
    {
        if (IsGameOver) return;
        if (multiplier > 0f) CurrentSpeedMultiplier = multiplier;
        Time.timeScale = multiplier;
    }

    /// <summary>Pauses or resumes while remembering the chosen speed.</summary>
    public void SetPaused(bool paused)
    {
        if (IsGameOver) return;
        if (paused && Time.timeScale > 0f)
        {
            _cachedSpeed = CurrentSpeedMultiplier;
            Time.timeScale = 0f;
        }
        else if (!paused && Time.timeScale <= 0f)
        {
            SetSpeed(_cachedSpeed > 0f ? _cachedSpeed : 1f);
        }
    }

    public void TogglePause()
    {
        SetPaused(Time.timeScale > 0f);
    }

    public void CycleSpeedUp()
    {
        float current = (Time.timeScale == 0f) ? _cachedSpeed : CurrentSpeedMultiplier;
        for (int i = 0; i < SpeedSteps.Length - 1; i++)
        {
            if (current < SpeedSteps[i + 1] - 0.01f)
            {
                if (Time.timeScale > 0f) SetSpeed(SpeedSteps[i + 1]);
                else _cachedSpeed = CurrentSpeedMultiplier = SpeedSteps[i + 1];
                return;
            }
        }
    }

    public void CycleSpeedDown()
    {
        float current = (Time.timeScale == 0f) ? _cachedSpeed : CurrentSpeedMultiplier;
        for (int i = SpeedSteps.Length - 1; i > 0; i--)
        {
            if (current > SpeedSteps[i - 1] + 0.01f)
            {
                if (Time.timeScale > 0f) SetSpeed(SpeedSteps[i - 1]);
                else _cachedSpeed = CurrentSpeedMultiplier = SpeedSteps[i - 1];
                return;
            }
        }
    }

    /// <summary>Index of the most recently written RPS history slot.</summary>
    public int RpsHistoryIndex => (_rpsHistoryIndex + RpsHistory.Length - 1) % RpsHistory.Length;
}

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
    public float TotalUpkeepPaid { get; private set; } = 0f;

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
    public float NetIncomePerMinute => RevenuePerMinute - UpkeepPerMinute;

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

            _revenueBuckets[_revenueBucketIndex] = _revenueThisSecond;
            _revenueBucketIndex = (_revenueBucketIndex + 1) % _revenueBuckets.Length;
            _revenueThisSecond = 0f;

            RecalculateRevenue();
            RecalculateUpkeep();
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

    public void DeductCost(float amount)
    {
        Budget -= amount;
    }

    /// <summary>Income from operations (counts towards revenue stats).</summary>
    public void AddRevenue(float amount)
    {
        Budget += amount;
        TotalRevenueEarned += amount;
        _revenueThisSecond += amount;
    }

    /// <summary>Money returned from selling/undoing (does NOT count as revenue).</summary>
    public void Refund(float amount)
    {
        Budget += amount;
    }

    public bool CanAfford(float amount) => Budget >= amount;

    // ─── Events ──────────────────────────────────────

    public void TriggerGameOver(string reason)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        CalculateGoodput();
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
    public float RegisterSuccess(RequestType type = RequestType.Static, float rewardMultiplier = 1f)
    {
        TotalRequestsSuccessful++;
        float reward = RequestTypeInfo.GetReward(type) * rewardMultiplier;
        AddRevenue(reward);
        CampaignManager.Instance?.RegisterSuccess();
        return reward;
    }

    public void RegisterDrop(RequestType type = RequestType.Static, string reason = "")
    {
        TotalRequestsDropped++;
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
        AttacksBreached[(int)attack]++;
        Budget -= AttackTypeInfo.GetBreachCost(attack);
        ApplyReputationDelta(-AttackTypeInfo.GetBreachReputation(attack));
        LastBreach = attack;
        LastBreachedNode = node.NodeName;
        CampaignManager.Instance?.RegisterBreach();

        // The first one of each type explains how to stop the rest.
        if (AttacksBreached[(int)attack] == 1)
            HUDManager.Instance?.ShowAlert($"{AttackTypeInfo.GetName(attack)} got into {node.NodeName}. {AttackTypeInfo.GetAdvice(attack)}.", AlertType.Danger);
    }

    public void RegisterBlocked(AttackType attack)
    {
        TotalBlocked++;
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
        TotalRevenueEarned = TotalUpkeepPaid = 0f;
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
        float sum = 0f;
        for (int i = 0; i < _revenueBuckets.Length; i++) sum += _revenueBuckets[i];
        float window = Mathf.Clamp(SessionTime, 1f, 60f);
        RevenuePerMinute = sum * (60f / window);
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
        float amount = UpkeepPerMinute * (NodeUpkeepInterval / 60f);
        Budget -= amount;
        TotalUpkeepPaid += amount;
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
        RevenueBuckets = Unroll(_revenueBuckets, _revenueBucketIndex)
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
        TotalUpkeepPaid = s.UpkeepPaid;
        LastDropReason = s.LastDropReason;
        LastBreachedNode = s.LastBreachedNode;
        LastBreach = s.LastBreach;
        System.Array.Copy(s.AttacksBlocked, AttacksBlocked, Mathf.Min(s.AttacksBlocked.Length, AttacksBlocked.Length));
        System.Array.Copy(s.AttacksBreached, AttacksBreached, Mathf.Min(s.AttacksBreached.Length, AttacksBreached.Length));

        // Both ring buffers continue at slot 0, which holds the oldest value.
        System.Array.Copy(s.RpsHistory, RpsHistory, Mathf.Min(s.RpsHistory.Length, RpsHistory.Length));
        System.Array.Copy(s.RevenueBuckets, _revenueBuckets, Mathf.Min(s.RevenueBuckets.Length, _revenueBuckets.Length));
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

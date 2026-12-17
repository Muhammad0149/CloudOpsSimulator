using System.Collections.Generic;
using UnityEngine;

public class NetworkTelemetry : MonoBehaviour
{
    public static NetworkTelemetry Instance;

    [Header("Economy Settings")]
    public float Budget = 1000f;
    public float NodeUpkeepInterval = 5f;
    public float BreachPenalty = 25f;

    [Header("Reputation Settings")]
    public float Reputation = 100f;
    public float ReputationDropPenalty = 0.5f;
    public float ReputationBreachPenalty = 5f;
    public float ReputationRegenPerSecond = 0.5f;

    [Header("Live Metrics (Read-Only)")]
    public int TotalRequestsGenerated = 0;
    public int TotalRequestsSuccessful = 0;
    public int TotalRequestsDropped = 0;
    public int TotalBreaches = 0;
    public int TotalBlocked = 0;
    public float CurrentRPS = 0f;
    public float GoodputPercentage = 100f;

    [Header("Game Over & Session Stats")]
    public float BankruptcyThreshold = -1000f;
    public bool IsGameOver { get; private set; } = false;
    public float SessionTime { get; private set; } = 0f;
    public float PeakRPS { get; private set; } = 0f;
    public float TotalRevenueEarned { get; private set; } = 0f;

    private int _requestsThisSecond = 0;
    private float _rpsTimer = 0f;
    private float _upkeepTimer = 0f;

    // RPS history for sparkline display (last 60 seconds)
    public float[] RpsHistory { get; private set; } = new float[60];
    private int _rpsHistoryIndex = 0;

    // Speed control
    public float CurrentSpeedMultiplier { get; private set; } = 1f;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f; // Ensure time flows when reloading after Game Over
    }

    private void Update()
    {
        if (IsGameOver) return;

        SessionTime += Time.deltaTime;

        _rpsTimer += Time.deltaTime;
        if (_rpsTimer >= 1.0f)
        {
            CurrentRPS = _requestsThisSecond;
            if (CurrentRPS > PeakRPS) PeakRPS = CurrentRPS;
            _requestsThisSecond = 0;
            _rpsTimer = 0f;

            // Record for sparkline
            RpsHistory[_rpsHistoryIndex] = CurrentRPS;
            _rpsHistoryIndex = (_rpsHistoryIndex + 1) % RpsHistory.Length;

            CalculateGoodput();
        }

        _upkeepTimer += Time.deltaTime;
        if (_upkeepTimer >= NodeUpkeepInterval)
        {
            _upkeepTimer = 0f;
            DeductNodeUpkeep();
        }

        ApplyReputationDelta(ReputationRegenPerSecond * Time.deltaTime);

        // Sandbox mode suppresses defeat conditions
        if (CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Sandbox)
        {
            return;
        }

        // Check Defeat Conditions
        if (Budget <= BankruptcyThreshold)
        {
            TriggerGameOver("BANKRUPTCY: Operating capital dropped below -$1,000 threshold.");
        }
        else if (Reputation <= 0f)
        {
            TriggerGameOver("SLA COLLAPSE: Reputation dropped to 0%. Service level agreement failed.");
        }
    }

    public void DeductCost(float amount)
    {
        Budget -= amount;
    }

    public void AddRevenue(float amount)
    {
        Budget += amount;
        TotalRevenueEarned += amount;
    }

    public void TriggerGameOver(string reason)
    {
        if (IsGameOver) return;
        IsGameOver = true;
        Debug.LogWarning($"[GAME OVER] {reason}");
        Time.timeScale = 0f; // Freeze simulation loop
        HUDManager.Instance?.ShowGameOverModal(reason, SessionTime, TotalRequestsSuccessful, GoodputPercentage, PeakRPS, TotalRevenueEarned);
    }

    public void RegisterRequestSpawned()
    {
        TotalRequestsGenerated++;
        _requestsThisSecond++;
    }

    public void RegisterSuccess(RequestType type = RequestType.Static)
    {
        TotalRequestsSuccessful++;
        float reward = RequestTypeInfo.GetReward(type);
        Budget += reward;
        TotalRevenueEarned += reward;
        CampaignManager.Instance?.RegisterSuccess();
    }

    public void RegisterDrop()
    {
        TotalRequestsDropped++;
        ApplyReputationDelta(-ReputationDropPenalty);
    }

    public void RegisterBreach()
    {
        TotalBreaches++;
        Budget -= BreachPenalty;
        ApplyReputationDelta(-ReputationBreachPenalty);
        CampaignManager.Instance?.RegisterBreach();
    }

    public void RegisterBlocked()
    {
        TotalBlocked++;
        CampaignManager.Instance?.RegisterBlock();
        // Intentionally no Budget/Reputation/Goodput impact — this is the
        // system working correctly, not a success or a failure event.
    }

    public void ApplyReputationDelta(float delta)
    {
        Reputation = Mathf.Clamp(Reputation + delta, 0f, 100f);
    }

    private void CalculateGoodput()
    {
        int totalProcessed = TotalRequestsSuccessful + TotalRequestsDropped + TotalBreaches;
        if (totalProcessed > 0)
        {
            GoodputPercentage = ((float)TotalRequestsSuccessful / totalProcessed) * 100f;
        }
        else
        {
            GoodputPercentage = 100f;
        }
    }

    private void DeductNodeUpkeep()
    {
        BaseNode[] allNodes = FindObjectsByType<BaseNode>(FindObjectsSortMode.None);
        float intervalFractionOfMinute = NodeUpkeepInterval / 60f;
        float totalUpkeep = 0f;
        foreach (var node in allNodes)
        {
            totalUpkeep += node.GetCurrentUpkeepPerMinute() * intervalFractionOfMinute;
        }
        Budget -= totalUpkeep;
    }

    // ─── Speed Control ───────────────────────────────

    public static readonly float[] SpeedSteps = { 0.5f, 1f, 2f, 3f };

    /// <summary>Sets the simulation speed multiplier (0 = paused, 1 = normal, 2 = fast, etc.).</summary>
    public void SetSpeed(float multiplier)
    {
        CurrentSpeedMultiplier = multiplier;
        Time.timeScale = multiplier;
    }

    /// <summary>Toggles between paused and the last active speed.</summary>
    public void TogglePause()
    {
        if (Time.timeScale > 0f)
        {
            _cachedSpeed = CurrentSpeedMultiplier;
            SetSpeed(0f);
        }
        else
        {
            SetSpeed(_cachedSpeed > 0f ? _cachedSpeed : 1f);
        }
    }
    private float _cachedSpeed = 1f;

    public void CycleSpeedUp()
    {
        float current = (Time.timeScale == 0f) ? _cachedSpeed : CurrentSpeedMultiplier;
        for (int i = 0; i < SpeedSteps.Length - 1; i++)
        {
            if (current < SpeedSteps[i + 1] - 0.01f)
            {
                if (Time.timeScale > 0f) SetSpeed(SpeedSteps[i + 1]);
                else _cachedSpeed = SpeedSteps[i + 1];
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
                else _cachedSpeed = SpeedSteps[i - 1];
                return;
            }
        }
    }

    /// <summary>Index of the most recently written RPS history slot.</summary>
    public int RpsHistoryIndex => (_rpsHistoryIndex + RpsHistory.Length - 1) % RpsHistory.Length;
}

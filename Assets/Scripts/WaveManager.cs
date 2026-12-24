using UnityEngine;

/// <summary>
/// Controls the session timeline:
///  1. A preparation phase (no traffic) so the player can build a starter topology.
///  2. Traffic flows. In Survival/Sandbox, escalating waves raise RPS and attack frequency.
///     In Campaign mode traffic stays at the level's fixed profile.
/// </summary>
public class WaveManager : MonoBehaviour
{
    public static WaveManager Instance;

    [Header("Wave Configuration")]
    public float WaveDurationSeconds = 45f;
    public float BaseRequestsPerSecond = 2f;       // RPS of each generator in wave 1
    public float RpsMultiplierPerWave = 0.25f;     // +25% RPS each wave
    public float BaseMaliciousWeight = 0.18f;
    public float MaliciousChanceIncrease = 0.02f;  // +2% malicious weight per wave
    public float MaxMaliciousWeight = 0.45f;
    public float GracePeriodSeconds = 15f;         // Preparation time before traffic starts

    [Header("Live State (Read-Only)")]
    public int CurrentWave = 0;
    public float WaveTimer = 0f;

    /// <summary>True during the preparation countdown before traffic starts.</summary>
    public bool IsGracePeriod => !_graceComplete;

    /// <summary>Traffic generators only emit once preparation is over.</summary>
    public bool TrafficEnabled => _graceComplete;

    /// <summary>Waves escalate in Survival and Sandbox, but not in Campaign scenarios.</summary>
    public bool EscalationEnabled =>
        CampaignManager.Instance == null || CampaignManager.Instance.CurrentMode != GameMode.Campaign;

    /// <summary>While true (guided tutorial), the preparation countdown is frozen.</summary>
    public bool HoldPreparation { get; set; }

    /// <summary>Remaining grace period time in seconds.</summary>
    public float GraceTimeRemaining => Mathf.Max(0f, GracePeriodSeconds - _graceTimer);

    /// <summary>0-1 progress through the current wave.</summary>
    public float WaveProgress => WaveDurationSeconds > 0 ? Mathf.Clamp01(WaveTimer / WaveDurationSeconds) : 0f;

    /// <summary>Traffic multiplier for this wave (1.0 = wave 1).</summary>
    public float DifficultyMultiplier => 1f + (Mathf.Max(0, CurrentWave - 1) * RpsMultiplierPerWave);

    public float CurrentMaliciousWeight =>
        Mathf.Min(MaxMaliciousWeight, BaseMaliciousWeight + Mathf.Max(0, CurrentWave - 1) * MaliciousChanceIncrease);

    private float _graceTimer = 0f;
    private bool _graceComplete = false;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        // No scene setup needed: add an IncidentManager yourself only to tune its values.
        if (IncidentManager.Instance == null) gameObject.AddComponent<IncidentManager>();

        if (SaveManager.Instance == null) gameObject.AddComponent<SaveManager>();

        // Bigger campaign levels give more time to build.
        CampaignManager cm = CampaignManager.Instance;
        if (cm != null && cm.IsCampaign && cm.CurrentLevel.PreparationSeconds > 0f)
            GracePeriodSeconds = cm.CurrentLevel.PreparationSeconds;
    }

    private void Update()
    {
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver) return;

        if (!_graceComplete)
        {
            if (HoldPreparation) return;
            _graceTimer += Time.deltaTime;
            if (_graceTimer >= GracePeriodSeconds)
            {
                BeginTraffic();
            }
            return;
        }

        if (!EscalationEnabled) return;

        WaveTimer += Time.deltaTime;
        if (WaveTimer >= WaveDurationSeconds)
        {
            StartNextWave();
        }
    }

    /// <summary>Ends the preparation phase immediately (the "Start Traffic" button).</summary>
    public void StartTrafficNow()
    {
        if (_graceComplete) return;
        if (TutorialManager.Instance != null && !TutorialManager.Instance.AllowStartTraffic)
        {
            HUDManager.Instance?.ShowAlert("Tutorial: finish building the network first — follow the card on the left.", AlertType.Info);
            return;
        }
        _graceTimer = GracePeriodSeconds;
        BeginTraffic();
    }

    private void BeginTraffic()
    {
        if (_graceComplete) return;
        _graceComplete = true;

        if (EscalationEnabled)
        {
            StartNextWave();
        }
        else
        {
            ApplyWaveScaling();
            HUDManager.Instance?.ShowAlert("Traffic is live! Keep goodput above the SLA target.", AlertType.Info);
        }
    }

    public WaveState CaptureState() => new WaveState
    {
        Wave = CurrentWave, WaveTimer = WaveTimer, TrafficStarted = _graceComplete, PreparationTime = _graceTimer
    };

    public void RestoreState(WaveState s)
    {
        CurrentWave = s.Wave;
        WaveTimer = s.WaveTimer;
        _graceComplete = s.TrafficStarted;
        _graceTimer = s.PreparationTime;
        ApplyWaveScaling();
    }

    private void StartNextWave()
    {
        CurrentWave++;
        WaveTimer = 0f;

        string msg = CurrentWave == 1
            ? "WAVE 1 — Traffic is live!"
            : $"WAVE {CurrentWave} INCOMING — Traffic x{DifficultyMultiplier:F2}, attacks {CurrentMaliciousWeight * 100f:F0}%";
        HUDManager.Instance?.ShowAlert(msg, CurrentWave == 1 ? AlertType.Info : AlertType.Warning);
        Debug.Log($"[WAVE] Wave {CurrentWave} started. Difficulty x{DifficultyMultiplier:F2}");

        ApplyWaveScaling();
    }

    /// <summary>
    /// Applies the current traffic profile to every generator in the scene.
    /// Called at each wave start and whenever a generator is placed.
    /// </summary>
    public void ApplyWaveScaling()
    {
        foreach (var node in BaseNode.AllNodes)
        {
            if (node is TrafficGeneratorNode gen) ApplyTo(gen);
        }
    }

    public void ApplyTo(TrafficGeneratorNode gen)
    {
        if (gen == null) return;

        // Campaign levels define a fixed traffic profile.
        if (CampaignManager.Instance == null || !CampaignManager.Instance.ApplyLevelProfile(gen))
        {
            gen.RequestsPerSecond = BaseRequestsPerSecond * DifficultyMultiplier;
            gen.MaliciousChance = CurrentMaliciousWeight;
        }

        // Traffic spikes and DDoS bursts come on top.
        IncidentManager.Instance?.ApplyTrafficEvents(gen);
    }
}

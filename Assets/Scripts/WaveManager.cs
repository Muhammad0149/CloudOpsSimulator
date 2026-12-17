using UnityEngine;

/// <summary>
/// Manages escalating wave-based traffic difficulty.
/// Each wave increases traffic RPS and malicious-traffic probability.
/// Provides wave state for the HUD to display.
/// Attach to a persistent GameObject in the scene.
/// </summary>
public class WaveManager : MonoBehaviour
{
    public static WaveManager Instance;

    [Header("Wave Configuration")]
    public float WaveDurationSeconds = 45f;
    public float RpsMultiplierPerWave = 0.25f;    // +25% RPS each wave
    public float MaliciousChanceIncrease = 0.02f;  // +2% malicious per wave
    public float GracePeriodSeconds = 15f;         // Seconds before first wave

    [Header("Live State (Read-Only)")]
    public int CurrentWave = 0;
    public float WaveTimer = 0f;

    /// <summary>True during initial grace countdown before wave 1.</summary>
    public bool IsGracePeriod => !_graceComplete;

    /// <summary>Remaining grace period time in seconds.</summary>
    public float GraceTimeRemaining => Mathf.Max(0f, GracePeriodSeconds - _graceTimer);

    /// <summary>0-1 progress through the current wave.</summary>
    public float WaveProgress => WaveDurationSeconds > 0 ? Mathf.Clamp01(WaveTimer / WaveDurationSeconds) : 0f;

    /// <summary>Traffic multiplier for this wave (1.0 = base).</summary>
    public float DifficultyMultiplier => 1f + (CurrentWave * RpsMultiplierPerWave);

    private bool _waveActive = false;
    private float _graceTimer = 0f;
    private bool _graceComplete = false;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver) return;

        // Grace period before waves start
        if (!_graceComplete)
        {
            _graceTimer += Time.deltaTime;
            if (_graceTimer >= GracePeriodSeconds)
            {
                _graceComplete = true;
                StartNextWave();
            }
            return;
        }

        if (!_waveActive) return;

        WaveTimer += Time.deltaTime;
        if (WaveTimer >= WaveDurationSeconds)
        {
            StartNextWave();
        }
    }

    private void StartNextWave()
    {
        CurrentWave++;
        WaveTimer = 0f;
        _waveActive = true;

        // Wave announcement
        HUDManager.Instance?.ShowAlert($"WAVE {CurrentWave} INCOMING — Traffic x{DifficultyMultiplier:F1}");
        Debug.Log($"[WAVE] Wave {CurrentWave} started! Difficulty x{DifficultyMultiplier:F1}");

        // Scale all existing traffic generators
        ApplyWaveScaling();
    }

    /// <summary>
    /// Applies current wave scaling to all TrafficGeneratorNodes in the scene.
    /// Called each wave start and can be called manually for newly placed generators.
    /// </summary>
    public void ApplyWaveScaling()
    {
        TrafficGeneratorNode[] generators = FindObjectsByType<TrafficGeneratorNode>(FindObjectsSortMode.None);
        foreach (var gen in generators)
        {
            gen.RequestsPerSecond = 1f * DifficultyMultiplier;
            gen.MaliciousChance = Mathf.Min(0.50f, 0.20f + (CurrentWave * MaliciousChanceIncrease));
        }
    }
}

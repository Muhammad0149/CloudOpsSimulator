using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameMode { Survival, Campaign, Sandbox }

/// <summary>
/// Persistent singleton managing game modes, campaign level progression,
/// live objective tracking, and player star ratings.
/// Survives scene transitions via DontDestroyOnLoad.
/// </summary>
public class CampaignManager : MonoBehaviour
{
    public static CampaignManager Instance { get; private set; }

    public const string GameSceneName = "SampleScene";
    public const string MenuSceneName = "MainMenu";

    [Header("Game Mode State")]
    public GameMode CurrentMode = GameMode.Survival;
    public int ActiveLevelIndex = 0;
    public CampaignLevel CurrentLevel;

    [Header("Level Catalog")]
    public List<CampaignLevel> Levels = new List<CampaignLevel>();

    [Header("Live Level Progress")]
    public int SuccessfulRequests = 0;
    public int BlockedAttacks = 0;
    public int Breaches = 0;
    public float LevelElapsedTime = 0f;
    public bool IsLevelCompleted { get; private set; } = false;

    public bool IsCampaign => CurrentMode == GameMode.Campaign && CurrentLevel != null;
    public bool HasNextLevel => ActiveLevelIndex + 1 < Levels.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Levels.RemoveAll(l => l == null);
        Levels.Sort((a, b) => a.LevelNumber.CompareTo(b.LevelNumber));
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameSceneName)
        {
            ApplyModeSettings();
        }
    }

    /// <summary>
    /// Configures the simulation scene according to the active game mode.
    /// </summary>
    public void ApplyModeSettings()
    {
        IsLevelCompleted = false;
        SuccessfulRequests = 0;
        BlockedAttacks = 0;
        Breaches = 0;
        LevelElapsedTime = 0f;

        if (NetworkTelemetry.Instance == null) return;

        if (CurrentMode == GameMode.Sandbox)
        {
            NetworkTelemetry.Instance.Budget = SandboxRules.Current.HasUnlimitedMoney ? 99999f : SandboxRules.Current.Budget;
            NetworkTelemetry.Instance.Reputation = 100f;
            Debug.Log("[MODE] Configured Sandbox Mode.");
        }
        else if (IsCampaign)
        {
            NetworkTelemetry.Instance.Budget = CurrentLevel.StartingBudget;
            NetworkTelemetry.Instance.Reputation = 100f;
            Debug.Log($"[MODE] Loaded Campaign Level {CurrentLevel.LevelNumber}: {CurrentLevel.LevelTitle}");
        }
        else
        {
            Debug.Log("[MODE] Configured Survival Mode.");
        }
    }

    /// <summary>
    /// Applies the active level's fixed traffic profile to a generator.
    /// Returns false when not in a campaign level (caller applies wave scaling instead).
    /// </summary>
    public bool ApplyLevelProfile(TrafficGeneratorNode gen)
    {
        if (!IsCampaign || gen == null) return false;

        CampaignLevel l = CurrentLevel;
        gen.ApplyProfile(l.RequestsPerSecond, l.StaticChance, l.ReadChance, l.WriteChance,
                         l.UploadChance, l.SearchChance, l.MaliciousChance, l.InferenceChance);
        gen.AttackMix = l.AttackMix;
        return true;
    }

    private void Update()
    {
        if (!IsCampaign || IsLevelCompleted) return;

        NetworkTelemetry telemetry = NetworkTelemetry.Instance;
        if (telemetry == null || telemetry.IsGameOver) return; // Not in the game scene, or already lost

        // The clock starts once traffic is flowing.
        if (WaveManager.Instance != null && !WaveManager.Instance.TrafficEnabled) return;

        LevelElapsedTime += Time.deltaTime;

        if (Breaches > CurrentLevel.MaxAllowedBreaches)
        {
            telemetry.TriggerGameOver($"LEVEL FAILED: More than {CurrentLevel.MaxAllowedBreaches} security breaches. Filter attacks before they reach your servers.");
            return;
        }

        if (CurrentLevel.TimeLimitSeconds > 0 && LevelElapsedTime >= CurrentLevel.TimeLimitSeconds)
        {
            telemetry.TriggerGameOver($"LEVEL FAILED: The {CurrentLevel.TimeLimitSeconds:F0}s service deadline expired.");
            return;
        }

        if (AreObjectivesMet(telemetry))
        {
            CompleteLevel();
        }
    }

    public bool AreObjectivesMet(NetworkTelemetry telemetry)
    {
        if (!IsCampaign) return false;
        bool reqsMet = SuccessfulRequests >= CurrentLevel.TargetSuccessfulRequests;
        bool blocksMet = CurrentLevel.TargetBlockedAttacks == 0 || BlockedAttacks >= CurrentLevel.TargetBlockedAttacks;
        bool goodputMet = telemetry == null || telemetry.GoodputPercentage >= CurrentLevel.TargetGoodputPercentage;
        bool budgetMet = CurrentLevel.TargetBudget <= 0f || telemetry == null || telemetry.Budget >= CurrentLevel.TargetBudget;
        return reqsMet && blocksMet && goodputMet && budgetMet && IncidentsHandled >= CurrentLevel.RequiredIncidents;
    }

    /// <summary>Scheduled incidents of this level that are over (fixed, weathered or recovered).</summary>
    public int IncidentsHandled => IncidentManager.Instance != null ? IncidentManager.Instance.ScheduledResolved : 0;

    public void RegisterSuccess() { SuccessfulRequests++; }
    public void RegisterBlock() { BlockedAttacks++; }
    public void RegisterBreach() { Breaches++; }

    private void CompleteLevel()
    {
        IsLevelCompleted = true;

        float goodput = NetworkTelemetry.Instance != null ? NetworkTelemetry.Instance.GoodputPercentage : 100f;
        int stars = CurrentLevel.CalculateStars(goodput, Breaches);

        int prevStars = GetLevelStars(CurrentLevel.LevelNumber);
        if (stars > prevStars)
        {
            PlayerPrefs.SetInt(StarsKey(CurrentLevel.LevelNumber), stars);
            PlayerPrefs.Save();
        }

        Debug.Log($"[VICTORY] Completed Level {CurrentLevel.LevelNumber} with {stars} stars.");
        HUDManager.Instance?.ShowVictoryModal(CurrentLevel.LevelTitle, stars, SuccessfulRequests, goodput, LevelElapsedTime);
    }

    // ─── Mode & Level Launchers ───────────────────────

    public void StartLevel(int levelIndex)
    {
        if (levelIndex < 0 || levelIndex >= Levels.Count) return;

        Time.timeScale = 1f;
        ActiveLevelIndex = levelIndex;
        CurrentLevel = Levels[levelIndex];
        CurrentMode = GameMode.Campaign;
        SceneLoader.Load(GameSceneName, $"Loading level {CurrentLevel.LevelNumber}...");
    }

    public void StartNextLevel()
    {
        if (HasNextLevel) StartLevel(ActiveLevelIndex + 1);
        else ReturnToMainMenu();
    }

    public void RestartCurrentLevel()
    {
        Time.timeScale = 1f;
        if (IsCampaign) StartLevel(ActiveLevelIndex);
        else SceneLoader.Load(GameSceneName, $"Loading {CurrentMode}...");
    }

    public void StartSurvivalMode()
    {
        Time.timeScale = 1f;
        CurrentMode = GameMode.Survival;
        CurrentLevel = null;
        SceneLoader.Load(GameSceneName, "Loading Survival...");
    }

    public void StartSandboxMode()
    {
        Time.timeScale = 1f;
        CurrentMode = GameMode.Sandbox;
        SandboxRules.Current = new SandboxRules();
        CurrentLevel = null;
        SceneLoader.Load(GameSceneName, "Loading Sandbox...");
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        SceneLoader.Load(MenuSceneName, "Loading main menu...");
    }

    private static string StarsKey(int levelNumber) => $"Level_{levelNumber}_Stars";

    public int GetLevelStars(int levelNumber)
    {
        return PlayerPrefs.GetInt(StarsKey(levelNumber), 0);
    }

    /// <summary>Level 1 is always open; each later level unlocks once the previous one is cleared.</summary>
    public bool IsLevelUnlocked(int levelIndex)
    {
        if (levelIndex <= 0) return true;
        if (levelIndex >= Levels.Count) return false;
        CampaignLevel previous = Levels[levelIndex - 1];
        return previous != null && GetLevelStars(previous.LevelNumber) > 0;
    }

    public int TotalStars
    {
        get
        {
            int total = 0;
            foreach (var l in Levels) if (l != null) total += GetLevelStars(l.LevelNumber);
            return total;
        }
    }

    /// <summary>
    /// Checks whether a given node index is unlocked and allowed to be deployed in the active mode/scenario.
    /// </summary>
    public bool IsNodeAllowed(int index)
    {
        if (!IsCampaign) return true;
        if (CurrentLevel.AllowedNodeIndices == null || CurrentLevel.AllowedNodeIndices.Length == 0) return true;

        for (int i = 0; i < CurrentLevel.AllowedNodeIndices.Length; i++)
        {
            if (CurrentLevel.AllowedNodeIndices[i] == index) return true;
        }

        return false;
    }
}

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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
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
        if (scene.name == "SampleScene")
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

        if (CurrentMode == GameMode.Sandbox)
        {
            if (NetworkTelemetry.Instance != null)
            {
                NetworkTelemetry.Instance.Budget = 99999f;
                NetworkTelemetry.Instance.Reputation = 100f;
            }
            HUDManager.Instance?.ShowAlert("SANDBOX MODE: Infinite Capital & Relaxed Penalties");
            Debug.Log("[MODE] Configured Sandbox Mode.");
        }
        else if (CurrentMode == GameMode.Campaign && CurrentLevel != null)
        {
            if (NetworkTelemetry.Instance != null)
            {
                NetworkTelemetry.Instance.Budget = CurrentLevel.StartingBudget;
                NetworkTelemetry.Instance.Reputation = 100f;
            }

            // Configure initial traffic generators to match level profile
            TrafficGeneratorNode[] gens = FindObjectsByType<TrafficGeneratorNode>(FindObjectsSortMode.None);
            foreach (var gen in gens)
            {
                gen.RequestsPerSecond = CurrentLevel.RequestsPerSecond;
                gen.MaliciousChance = CurrentLevel.MaliciousChance;
                gen.StaticChance = CurrentLevel.StaticChance;
                gen.ReadChance = CurrentLevel.ReadChance;
                gen.WriteChance = CurrentLevel.WriteChance;
                gen.UploadChance = CurrentLevel.UploadChance;
                gen.SearchChance = CurrentLevel.SearchChance;
            }

            HUDManager.Instance?.ShowAlert($"CAMPAIGN: Level {CurrentLevel.LevelNumber} — {CurrentLevel.LevelTitle}");
            Debug.Log($"[MODE] Loaded Campaign Level {CurrentLevel.LevelNumber}: {CurrentLevel.LevelTitle}");
        }
    }

    private void Update()
    {
        if (CurrentMode != GameMode.Campaign || CurrentLevel == null || IsLevelCompleted) return;
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver) return;

        LevelElapsedTime += Time.deltaTime;

        // Check fail condition: breaches
        if (Breaches > CurrentLevel.MaxAllowedBreaches)
        {
            NetworkTelemetry.Instance?.TriggerGameOver($"LEVEL FAILED: Security breach threshold ({CurrentLevel.MaxAllowedBreaches}) exceeded!");
            return;
        }

        // Check fail condition: time limit
        if (CurrentLevel.TimeLimitSeconds > 0 && LevelElapsedTime >= CurrentLevel.TimeLimitSeconds)
        {
            NetworkTelemetry.Instance?.TriggerGameOver($"LEVEL FAILED: Service Level deadline ({CurrentLevel.TimeLimitSeconds:F0}s) expired!");
            return;
        }

        // Check win objectives
        bool reqsMet = SuccessfulRequests >= CurrentLevel.TargetSuccessfulRequests;
        bool blocksMet = CurrentLevel.TargetBlockedAttacks == 0 || BlockedAttacks >= CurrentLevel.TargetBlockedAttacks;
        bool goodputMet = NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.GoodputPercentage >= CurrentLevel.TargetGoodputPercentage;

        if (reqsMet && blocksMet && goodputMet)
        {
            CompleteLevel();
        }
    }

    public void RegisterSuccess()
    {
        SuccessfulRequests++;
    }

    public void RegisterBlock()
    {
        BlockedAttacks++;
    }

    public void RegisterBreach()
    {
        Breaches++;
    }

    private void CompleteLevel()
    {
        IsLevelCompleted = true;

        // Calculate star rating (1 to 3 stars)
        int stars = 1;
        float goodput = NetworkTelemetry.Instance != null ? NetworkTelemetry.Instance.GoodputPercentage : 100f;
        if (goodput >= 95f && Breaches == 0)
        {
            stars = 3;
        }
        else if (goodput >= 85f && Breaches <= 1)
        {
            stars = 2;
        }

        // Save progress persistently
        int prevStars = PlayerPrefs.GetInt($"Level_{CurrentLevel.LevelNumber}_Stars", 0);
        if (stars > prevStars)
        {
            PlayerPrefs.SetInt($"Level_{CurrentLevel.LevelNumber}_Stars", stars);
            PlayerPrefs.Save();
        }

        Debug.Log($"[VICTORY] Completed Level {CurrentLevel.LevelNumber} with {stars} Stars!");
        HUDManager.Instance?.ShowVictoryModal(CurrentLevel.LevelTitle, stars, SuccessfulRequests, goodput, LevelElapsedTime);
    }

    // ─── Mode & Level Launchers ───────────────────────

    public void StartLevel(int levelIndex)
    {
        if (levelIndex >= 0 && levelIndex < Levels.Count)
        {
            Time.timeScale = 1f;
            ActiveLevelIndex = levelIndex;
            CurrentLevel = Levels[levelIndex];
            CurrentMode = GameMode.Campaign;
            SceneManager.LoadScene("SampleScene");
        }
    }

    public void StartNextLevel()
    {
        if (ActiveLevelIndex + 1 < Levels.Count)
        {
            StartLevel(ActiveLevelIndex + 1);
        }
        else
        {
            ReturnToMainMenu();
        }
    }

    public void RestartCurrentLevel()
    {
        Time.timeScale = 1f;
        StartLevel(ActiveLevelIndex);
    }

    public void StartSurvivalMode()
    {
        Time.timeScale = 1f;
        CurrentMode = GameMode.Survival;
        CurrentLevel = null;
        SceneManager.LoadScene("SampleScene");
    }

    public void StartSandboxMode()
    {
        Time.timeScale = 1f;
        CurrentMode = GameMode.Sandbox;
        CurrentLevel = null;
        SceneManager.LoadScene("SampleScene");
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public int GetLevelStars(int levelNumber)
    {
        return PlayerPrefs.GetInt($"Level_{levelNumber}_Stars", 0);
    }

    /// <summary>
    /// Checks whether a given node index is unlocked and allowed to be deployed in the active mode/scenario.
    /// </summary>
    public bool IsNodeAllowed(int index)
    {
        if (CurrentMode != GameMode.Campaign || CurrentLevel == null) return true;
        if (CurrentLevel.AllowedNodeIndices == null || CurrentLevel.AllowedNodeIndices.Length == 0) return true;

        for (int i = 0; i < CurrentLevel.AllowedNodeIndices.Length; i++)
        {
            if (CurrentLevel.AllowedNodeIndices[i] == index) return true;
        }

        return false;
    }
}

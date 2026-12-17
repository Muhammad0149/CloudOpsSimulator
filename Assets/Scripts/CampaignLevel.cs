using UnityEngine;

/// <summary>
/// ScriptableObject defining a structured campaign level.
/// Specifies educational briefing, starting budget, unlocked services,
/// ingress traffic parameters, and win/loss objectives.
/// </summary>
[CreateAssetMenu(fileName = "NewCampaignLevel", menuName = "CloudOps/Campaign Level")]
public class CampaignLevel : ScriptableObject
{
    [Header("Level Information")]
    public int LevelNumber = 1;
    public string LevelTitle = "Hello Cloud";
    [TextArea(3, 5)]
    public string Description = "Deploy compute and storage infrastructure to process incoming client payloads.";
    [TextArea(2, 4)]
    public string ArchitecturalTip = "Tip: Compute nodes cannot process Static or Upload payloads alone—wire them downstream to Storage!";

    [Header("Starting Economy")]
    public float StartingBudget = 1000f;
    public float UpkeepMultiplier = 1.0f;

    [Header("Allowed Services (Dock Indices 0-16)")]
    // If empty, all services are allowed. Otherwise, only these indices are unlocked.
    public int[] AllowedNodeIndices = new int[] { 0, 1, 2, 5 };

    [Header("Traffic Generation Profile (relative weights)")]
    public float RequestsPerSecond = 1.5f;
    [Range(0f, 1f)] public float MaliciousChance = 0.0f;
    [Range(0f, 1f)] public float StaticChance = 0.50f;
    [Range(0f, 1f)] public float ReadChance = 0.0f;
    [Range(0f, 1f)] public float WriteChance = 0.0f;
    [Range(0f, 1f)] public float UploadChance = 0.50f;
    [Range(0f, 1f)] public float SearchChance = 0.0f;
    [Range(0f, 1f)] public float InferenceChance = 0.0f;

    [Header("Win Objectives")]
    public int TargetSuccessfulRequests = 30;
    public int TargetBlockedAttacks = 0;
    public float TargetGoodputPercentage = 80f;
    public float TargetBudget = 0f; // 0 = not required

    [Header("Fail Conditions")]
    public int MaxAllowedBreaches = 2;
    public float TimeLimitSeconds = 0f; // 0 = no time limit
}

using System;
using UnityEngine;

/// <summary>One incident that always happens at the same moment of a campaign level.</summary>
[Serializable]
public class ScheduledIncident
{
    public IncidentType Type;
    [Tooltip("Seconds after traffic starts when the warning appears (hardware failures have no warning).")]
    public float AtSeconds = 20f;
    [Tooltip("Dock index of the service to hit; for a cable cut, the sending end. -1 = any busy one.")]
    public int Target = -1;
    [Tooltip("Cable cut only: dock index of the receiving end. -1 = any busy cable.")]
    public int CableTo = -1;
    [Tooltip("Traffic spike / DDoS only: traffic multiplier. 0 = the IncidentManager's default.")]
    public float Strength = 0f;
}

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

    [Tooltip("Seconds to build before traffic starts. 0 = the WaveManager's default.")]
    public float PreparationSeconds = 0f;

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
    [Tooltip("Weights of the attack types: bot flood, injection, password guessing, malware.")]
    public int[] AttackMix = (int[])AttackTypeInfo.DefaultMix.Clone();

    [Header("Win Objectives")]
    public int TargetSuccessfulRequests = 30;
    public int TargetBlockedAttacks = 0;
    public float TargetGoodputPercentage = 80f;
    public float TargetBudget = 0f; // 0 = not required

    [Header("Fail Conditions")]
    public int MaxAllowedBreaches = 2;
    public float TimeLimitSeconds = 0f; // 0 = no time limit

    [Header("Incidents")]
    [Tooltip("Random incidents (cable cuts, memory leaks, spikes, DDoS) and node wear. Off for the introductory levels.")]
    public bool EnableIncidents = false;
    [Tooltip("Incidents at fixed times. When set, there are no random ones, and all of them must be over before the level can be won.")]
    public ScheduledIncident[] Incidents = new ScheduledIncident[0];

    [Header("Star Rating")]
    public float ThreeStarGoodput = 95f;
    public int ThreeStarMaxBreaches = 0;
    public float TwoStarGoodput = 85f;
    public int TwoStarMaxBreaches = 1;

    /// <summary>Incidents that must be dealt with before the level can be won.</summary>
    public int RequiredIncidents => EnableIncidents && Incidents != null ? Incidents.Length : 0;

    /// <summary>False for levels without any malicious traffic, where breaches can't happen.</summary>
    public bool HasAttacks
    {
        get
        {
            if (MaliciousChance > 0f) return true;
            if (RequiredIncidents > 0)
                foreach (var i in Incidents) if (i.Type == IncidentType.DdosBurst) return true;
            return EnableIncidents && RequiredIncidents == 0; // random incidents include DDoS bursts
        }
    }

    public int CalculateStars(float goodput, int breaches)
    {
        if (goodput >= ThreeStarGoodput && breaches <= ThreeStarMaxBreaches) return 3;
        if (goodput >= TwoStarGoodput && breaches <= TwoStarMaxBreaches) return 2;
        return 1;
    }

    /// <summary>Player-facing requirement for a rating, e.g. "goodput ≥ 95% with no breaches".</summary>
    public string DescribeStars(int stars)
    {
        float goodput = stars >= 3 ? ThreeStarGoodput : TwoStarGoodput;
        int breaches = stars >= 3 ? ThreeStarMaxBreaches : TwoStarMaxBreaches;
        string limit = breaches == 0 ? "no breaches" : $"at most {breaches} breach{(breaches == 1 ? "" : "es")}";
        return HasAttacks ? $"goodput ≥ {goodput:F0}% with {limit}" : $"goodput ≥ {goodput:F0}%";
    }
}

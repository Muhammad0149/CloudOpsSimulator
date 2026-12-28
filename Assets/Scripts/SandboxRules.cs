using System;
using UnityEngine;

/// <summary>
/// Everything the player can change in Sandbox: traffic rate and mix, attacks, random incidents and
/// a few game rules. The rest of the game asks <see cref="Current"/> only while
/// <see cref="Active"/> is true, so Survival and Campaign are never affected.
/// Stored inside sandbox saves; the field values below are the defaults.
/// </summary>
[Serializable]
public class SandboxRules
{
    public const float MaxRequestsPerSecond = 50f; // per generator, however far the traffic has grown

    public static bool Active => CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Sandbox;

    // ─── Traffic ─────────────────────────────────────
    public float RequestsPerSecond = 2f; // each generator
    public float GrowthPerWave = 0f;     // 0.25 = +25% every wave, 0 = steady
    public int[] Mix = Copy(BalancedMix); // relative weights, in the order of RequestType

    // ─── Attacks ─────────────────────────────────────
    // All lists in the order of AttackType
    public int[] AttackMix = Copy(AttackTypeInfo.DefaultMix); // relative weights
    public int[] FirewallStops = Copy(AttackTypeInfo.DefaultFirewallStops); // percent
    public int[] IdentityStops = Copy(AttackTypeInfo.DefaultIdentityStops);

    // ─── Incidents ───────────────────────────────────
    public int IncidentsPerMinute = 0;   // random ones; 0 = only the chaos buttons
    public int[] IncidentMix = Copy(DefaultIncidentMix); // relative weights, in the order of IncidentType
    public float SpikeStrength = 2f;
    public float DdosStrength = 2f;
    public float EventSeconds = 15f;     // how long spikes and DDoS bursts last

    // ─── Rules ───────────────────────────────────────
    public float TimeLimitScale = 1f;
    public float PacketSpeedScale = 1f;  // animation only
    public bool OverloadDamage = true;
    public float Budget = 0f;            // 0 = unlimited, otherwise the amount the player chose

    public bool HasUnlimitedMoney => Budget <= 0f;

    //                                             Static Read Write Upload Search Malicious Inference
    private static readonly int[] BalancedMix        = { 28, 22, 12,  6,  8, 18,  6 };
    //                                             Cable Leak Spike DDoS Crash Ransomware
    private static readonly int[] DefaultIncidentMix = { 20, 20, 20, 20, 20, 20 };

    /// <summary>Rules of the running sandbox. Kept on restart, reset when a new sandbox starts.</summary>
    public static SandboxRules Current = new SandboxRules(); // must stay below the lists it copies

    /// <summary>Ready-made traffic mixes. Each adds up to 100.</summary>
    public static readonly (string name, int[] mix)[] Presets =
    {
        ("NORMAL", BalancedMix),
        ("SHOP",   new[] { 35, 30, 12,  3, 15,  5,  0 }),
        ("MEDIA",  new[] { 50, 10,  5, 30,  3,  2,  0 }),
        ("AI",     new[] { 10, 15,  5,  5, 15,  5, 45 }),
        ("ATTACK", new[] { 15, 10,  5,  3,  5, 60,  2 })
    };

    public void UsePreset(int index) => Mix = Copy(Presets[index].mix);

    /// <summary>Share of one entry in a list of weights, 0-1.</summary>
    public static float Share(int[] weights, int index)
    {
        int total = 0;
        foreach (int w in weights) total += w;
        return total > 0 ? (float)weights[index] / total : 0f;
    }

    /// <summary>Share of a request type, 0-1. There are no attacks when every attack type is switched off.</summary>
    public float TrafficShare(RequestType type)
    {
        bool noAttacks = true;
        foreach (int w in AttackMix) noAttacks &= w <= 0;
        if (!noAttacks) return Share(Mix, (int)type);
        if (type == RequestType.Malicious) return 0f;

        int[] legitimate = Copy(Mix);
        legitimate[(int)RequestType.Malicious] = 0;
        return Share(legitimate, (int)type);
    }

    /// <summary>Requests per second of one generator, including growth.</summary>
    public float GetRate(float growthMultiplier) => Mathf.Min(MaxRequestsPerSecond, RequestsPerSecond * growthMultiplier);

    /// <summary>Sets up a generator's traffic. Spikes and DDoS bursts come on top.</summary>
    public void ApplyTo(TrafficGeneratorNode gen, float growthMultiplier)
    {
        float W(RequestType type) => TrafficShare(type);
        gen.AttackMix = AttackMix;
        gen.ApplyProfile(GetRate(growthMultiplier),
            W(RequestType.Static), W(RequestType.Read), W(RequestType.Write), W(RequestType.Upload),
            W(RequestType.Search), W(RequestType.Malicious), W(RequestType.Inference));
        if (gen.TotalWeight <= 0f) gen.RequestsPerSecond = 0f; // every type is switched off
    }

    /// <summary>Repairs lists from a file written by a version with other request, attack or incident types.</summary>
    public void Validate()
    {
        if (Mix == null || Mix.Length != BalancedMix.Length) Mix = Copy(BalancedMix);
        if (AttackMix == null || AttackMix.Length != AttackTypeInfo.Count) AttackMix = Copy(AttackTypeInfo.DefaultMix);
        if (FirewallStops == null || FirewallStops.Length != AttackTypeInfo.Count) FirewallStops = Copy(AttackTypeInfo.DefaultFirewallStops);
        if (IdentityStops == null || IdentityStops.Length != AttackTypeInfo.Count) IdentityStops = Copy(AttackTypeInfo.DefaultIdentityStops);
        if (IncidentMix != null && IncidentMix.Length == DefaultIncidentMix.Length - 1) Array.Resize(ref IncidentMix, DefaultIncidentMix.Length); // from before ransomware: off
        if (IncidentMix == null || IncidentMix.Length != DefaultIncidentMix.Length) IncidentMix = Copy(DefaultIncidentMix);
    }

    private static int[] Copy(int[] source) => (int[])source.Clone();

    // ─── Shortcuts for code that runs in every mode ──

    /// <summary>Multiplier for every request's time limit.</summary>
    public static float DeadlineScale => Active ? Current.TimeLimitScale : 1f;

    public static bool OverloadDamageEnabled => !Active || Current.OverloadDamage;
}

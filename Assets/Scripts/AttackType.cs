using System;
using System.Text;
using UnityEngine;

/// <summary>What kind of attack a malicious request is. Each one is stopped by different services.</summary>
public enum AttackType
{
    Flood,     // junk requests from a botnet: Firewall
    Injection, // commands hidden in the input: Firewall
    Passwords, // logins with stolen or guessed passwords: Identity Provider
    Malware    // harmful files: takes both
}

/// <summary>
/// Names, looks, block rates and consequences of every attack type.
/// In Sandbox the block rates come from <see cref="SandboxRules"/>.
/// </summary>
public static class AttackTypeInfo
{
    public static readonly AttackType[] All =
    {
        AttackType.Flood, AttackType.Injection, AttackType.Passwords, AttackType.Malware
    };

    public static int Count => All.Length;

    // Lists below are in the order of AttackType: Flood Injection Passwords Malware

    /// <summary>Relative weights when all types occur.</summary>
    public static readonly int[] DefaultMix = { 35, 25, 25, 15 };

    /// <summary>Attacks stopped, in percent.</summary>
    public static readonly int[] DefaultFirewallStops = { 97, 96, 30, 80 };
    public static readonly int[] DefaultIdentityStops = { 60, 50, 98, 80 };

    /// <summary>Health a service loses when malware gets in. Never takes it offline by itself.</summary>
    public const float MalwareDamage = 20f;

    public static float FirewallStops(AttackType type) =>
        (SandboxRules.Active ? SandboxRules.Current.FirewallStops : DefaultFirewallStops)[(int)type] / 100f;

    public static float IdentityStops(AttackType type) =>
        (SandboxRules.Active ? SandboxRules.Current.IdentityStops : DefaultIdentityStops)[(int)type] / 100f;

    /// <summary>Money lost when one gets in.</summary>
    public static float GetBreachCost(AttackType type)
    {
        switch (type)
        {
            case AttackType.Flood:     return 10f;
            case AttackType.Injection: return 50f; // stolen data
            default:                   return 25f;
        }
    }

    /// <summary>Reputation lost when one gets in, in percent.</summary>
    public static float GetBreachReputation(AttackType type)
    {
        switch (type)
        {
            case AttackType.Flood:     return 2f;
            case AttackType.Injection: return 8f;
            default:                   return 5f;
        }
    }

    public static string GetName(AttackType type)
    {
        switch (type)
        {
            case AttackType.Flood:     return "Bot flood";
            case AttackType.Passwords: return "Password guessing";
            default:                   return type.ToString();
        }
    }

    public static string GetExample(AttackType type)
    {
        switch (type)
        {
            case AttackType.Flood:     return "Junk requests from thousands of hijacked computers";
            case AttackType.Injection: return "Commands hidden in a form, to steal your data";
            case AttackType.Passwords: return "Trying stolen passwords until one works";
            default:                   return "A harmful program hidden in a request";
        }
    }

    /// <summary>How to stop it, as the end of a sentence or a line of its own.</summary>
    public static string GetAdvice(AttackType type)
    {
        switch (type)
        {
            case AttackType.Passwords: return "An Identity Provider stops it";
            case AttackType.Malware:   return "Use a Firewall and an Identity Provider";
            default:                   return "A Firewall stops it";
        }
    }

    /// <summary>
    /// Symbol for texts. The packets on the cables have the same shapes; red always means attack.
    /// All of them exist in the fonts of the UI.
    /// </summary>
    public static string GetGlyph(AttackType type)
    {
        switch (type)
        {
            case AttackType.Injection: return "▼";
            case AttackType.Passwords: return "□";
            case AttackType.Malware:   return "¤";
            default:                   return "×";
        }
    }

    public static string GetTag(AttackType type) =>
        $"<color={RequestTypeInfo.GetHex(RequestType.Malicious)}>{GetGlyph(type)}</color>";

    /// <summary>"× Flood 97%   ▼ Injection 96% ..." for the description of a security service.</summary>
    public static string DescribeStops(Func<AttackType, float> stops)
    {
        var sb = new StringBuilder("Stops ");
        foreach (AttackType type in All)
            sb.Append($"{GetTag(type)}\u00A0{type}\u00A0{stops(type) * 100f:F0}%{((int)type < Count - 1 ? ", " : ".")}");
        return sb.ToString();
    }

    /// <summary>Picks a type by weight.</summary>
    public static AttackType Roll(int[] weights)
    {
        int total = 0;
        foreach (int w in weights) total += w;
        if (total <= 0) return AttackType.Flood;

        int roll = UnityEngine.Random.Range(0, total);
        int pick = 0;
        while (roll >= weights[pick]) roll -= weights[pick++];
        return (AttackType)pick;
    }
}

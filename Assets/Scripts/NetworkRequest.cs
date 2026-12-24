using UnityEngine;

/// <summary>
/// All traffic types in the simulation, matching the Server Survival model.
/// Each type has a designated destination category and reward value.
/// </summary>
public enum RequestType
{
    Static,     // Green  — CDN / Storage
    Read,       // Blue   — Database / Cache / Read Replica
    Write,      // Orange — Database
    Upload,     // Yellow — Storage
    Search,     // Cyan   — Search Engine / Database
    Malicious,  // Red    — Blocked by Firewall / Identity Provider
    Inference   // Fuchsia — GPU Cluster
}

/// <summary>
/// Lookup table for per-type reward values, SLO deadlines and visual colors.
/// Based on Server Survival's traffic reward model.
/// </summary>
public static class RequestTypeInfo
{
    public static readonly RequestType[] All =
    {
        RequestType.Static, RequestType.Read, RequestType.Write, RequestType.Upload,
        RequestType.Search, RequestType.Malicious, RequestType.Inference
    };

    /// <summary>
    /// Revenue earned when a request of this type is successfully processed.
    /// </summary>
    public static float GetReward(RequestType type)
    {
        switch (type)
        {
            case RequestType.Static:    return 0.50f;
            case RequestType.Read:      return 0.80f;
            case RequestType.Write:     return 1.20f;
            case RequestType.Upload:    return 1.50f;
            case RequestType.Search:    return 1.20f;
            case RequestType.Malicious: return 0.00f;
            case RequestType.Inference: return 2.00f;
            default:                    return 0.50f;
        }
    }

    /// <summary>
    /// Service Level Objective: seconds a request may spend in the system before it times out.
    /// </summary>
    public static float GetDeadline(RequestType type)
    {
        switch (type)
        {
            case RequestType.Static:    return 4f;
            case RequestType.Read:      return 5f;
            case RequestType.Write:     return 6f;
            case RequestType.Upload:    return 8f;
            case RequestType.Search:    return 6f;
            case RequestType.Inference: return 9f;
            default:                    return 5f;
        }
    }

    /// <summary>
    /// Visual color for traffic visualizer payloads and legends.
    /// </summary>
    public static Color GetColor(RequestType type) => GamePalette.GetTraffic(type);

    public static string GetHex(RequestType type) => GamePalette.GetTrafficHex(type);

    /// <summary>
    /// Shape symbol for each type. Packets on the cables use the same shapes, so types can be
    /// told apart without relying on colour alone. All glyphs exist in the default TMP font.
    /// </summary>
    public static string GetGlyph(RequestType type)
    {
        switch (type)
        {
            case RequestType.Static:    return "●";
            case RequestType.Read:      return "■";
            case RequestType.Write:     return "♦";
            case RequestType.Upload:    return "▲";
            case RequestType.Search:    return "○";
            case RequestType.Malicious: return "×";
            case RequestType.Inference: return "◊";
            default:                    return "●";
        }
    }

    /// <summary>The type's glyph in its colour, as TMP rich text.</summary>
    public static string GetTag(RequestType type) => $"<color={GetHex(type)}>{GetGlyph(type)}</color>";

    /// <summary>
    /// Where this traffic type should end up — shown in tooltips and the help overlay.
    /// </summary>
    public static string GetDestinationHint(RequestType type)
    {
        switch (type)
        {
            case RequestType.Static:    return "CDN or Storage";
            case RequestType.Read:      return "Cache, Read Replica or Database";
            case RequestType.Write:     return "Database";
            case RequestType.Upload:    return "Storage";
            case RequestType.Search:    return "Search Engine or Database";
            case RequestType.Malicious: return "Block with Firewall / Identity Provider";
            case RequestType.Inference: return "GPU Cluster (or Compute, slowly)";
            default:                    return "";
        }
    }
}

public class NetworkRequest
{
    public string Id;
    public RequestType Type;

    /// <summary>Kind of attack. Only means something for Malicious requests.</summary>
    public AttackType Attack;

    public float SpawnTime;
    public float DeadLine = 5.0f;

    /// <summary>True for Pub/Sub fan-out copies: they travel normally but earn no extra revenue.</summary>
    public bool IsFanOutCopy;

    /// <summary>True once a Message Queue has granted this request its async deadline extension.</summary>
    public bool HasQueueExtension;

    /// <summary>How many times a Dead-Letter Queue has re-driven this request.</summary>
    public int RetryCount;

    private static int _nextId = 1;

    public NetworkRequest(RequestType type = RequestType.Static)
    {
        Id = $"REQ-{_nextId++:D6}";
        Type = type;
        SpawnTime = Time.time;
        DeadLine = RequestTypeInfo.GetDeadline(type) * SandboxRules.DeadlineScale;
    }

    /// <summary>Seconds elapsed since the request entered the system.</summary>
    public float Age => Time.time - SpawnTime;

    public bool IsExpired => Age >= DeadLine;

    /// <summary>
    /// Creates a fan-out copy (Pub/Sub) that keeps the original's timing.
    /// </summary>
    public NetworkRequest CreateFanOutCopy()
    {
        return new NetworkRequest(Type)
        {
            SpawnTime = SpawnTime,
            DeadLine = DeadLine,
            IsFanOutCopy = true,
            Attack = Attack
        };
    }
}

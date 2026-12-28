using UnityEngine;

/// <summary>
/// Health, failure and repair for every node.
///  - A node that is overloaded (queue nearly full, or requests timing out in it) wears out; a memory leak drains it even when idle.
///  - Below <see cref="DegradedThreshold"/> it processes more slowly; at 0 it goes offline,
///    loses its queue and upstream nodes route around it (if they have another route).
///  - The player repairs it for money, or it restarts by itself after a longer outage.
/// Only active where <see cref="IncidentManager.IncidentsEnabled"/> is true.
/// </summary>
public abstract partial class BaseNode
{
    public const float MaxHealth = 100f;
    private const float DegradedThreshold = 0.7f;    // full speed above this health share
    private const float MinSpeedShare = 0.4f;        // speed just before failing
    private const float WearQueueFill = 0.85f;       // queue fill that counts as overload
    private const float TimeoutWearSeconds = 2f;     // so do requests timing out in the queue, for this long
    private const float OverloadWearPerSecond = 2f;  // ~50 s of constant overload to fail
    private const float LeakDrainPerSecond = 4f;     // ~25 s from leak to failure
    private const float OnlineRepairSeconds = 2.5f;
    private const float OfflineRepairSeconds = 4f;
    private const float AutoRestartSeconds = 25f;
    private const float AutoRestartHealth = 50f;
    private const float WearWarningHealth = 50f;

    public float Health { get; private set; } = MaxHealth;
    public float HealthShare => Health / MaxHealth;
    public bool IsFailed { get; private set; }
    public bool IsOnline => !IsFailed;
    public bool HasMemoryLeak { get; private set; }
    public bool IsRepairing => _repairTimer > 0f;

    /// <summary>Seconds until a failed node restarts by itself.</summary>
    public float AutoRestartRemaining => IsFailed ? Mathf.Max(0f, _autoRestartTimer) : 0f;

    private float _repairTimer;
    private float _repairDuration;
    private float _autoRestartTimer;
    private float _nextSmoke;
    private float _lastTimeoutAt = -100f;
    private float _lastRefusedAt = -100f;
    private bool _wearWarned;
    private bool _bodyColorDirty;

    /// <summary>False for nodes that can never break (traffic sources).</summary>
    public virtual bool CanFail => true;

    /// <summary>False for buffers: a full queue is what they are built for.</summary>
    protected virtual bool WearsUnderLoad => true;

    /// <summary>True for durable queues, which keep their messages through an outage.</summary>
    protected virtual bool KeepsQueueOnFailure => false;

    /// <summary>The queue is nearly full, or requests are timing out in it.</summary>
    public bool IsOverloaded => WearsUnderLoad &&
        (QueueFill >= WearQueueFill || Time.time - _lastTimeoutAt < TimeoutWearSeconds);

    /// <summary>It can't keep up right now: it turns requests away, or they time out in its queue.</summary>
    public bool IsLosingRequests => IsOnline && Time.time - Mathf.Max(_lastRefusedAt, _lastTimeoutAt) < TimeoutWearSeconds;

    /// <summary>Seconds until constant overload takes the node offline, or infinity when it isn't wearing out.</summary>
    public float SecondsUntilWornOut =>
        CanFail && IsOnline && !IsRepairing && IsOverloaded && SandboxRules.OverloadDamageEnabled &&
        IncidentManager.Instance != null && IncidentManager.Instance.IncidentsEnabled
            ? Health / OverloadWearPerSecond : float.PositiveInfinity;

    /// <summary>True for buffers that are meant to fill up (message queues).</summary>
    public bool IsBuffer => !WearsUnderLoad;

    public bool IsSlowedByDamage => IsOnline && HealthShare < DegradedThreshold;

    /// <summary>Queue length at which requests start to be lost: full, or too long for the last one to be served in time.</summary>
    public float LossQueueLength
    {
        get
        {
            if (IsBuffer) return MaxQueueCapacity;
            float patience = 0f, total = 0f;
            foreach (RequestType type in RequestTypeInfo.All)
            {
                if (type == RequestType.Malicious) continue;
                float share = GetMixShare(type);
                patience += share * RequestTypeInfo.GetDeadline(type) * SandboxRules.DeadlineScale;
                total += share;
            }
            if (total < 0.01f) return MaxQueueCapacity;
            return Mathf.Clamp(EffectiveProcessingRate * patience / total, 1f, MaxQueueCapacity);
        }
    }

    /// <summary>Throughput after damage: full speed when healthy, slower when degraded, 0 when offline.</summary>
    public float EffectiveProcessingRate => IsFailed ? 0f : ProcessingRatePerSecond *
        (HealthShare >= DegradedThreshold ? 1f : Mathf.Lerp(MinSpeedShare, 1f, HealthShare / DegradedThreshold));

    /// <summary>True when a repair would do something (including heading off a predicted incident).</summary>
    public bool NeedsRepair => CanFail && !IsRepairing &&
        (IsFailed || HasMemoryLeak || Health < MaxHealth - 0.5f ||
         (IncidentManager.Instance != null && IncidentManager.Instance.HasOpenIncident(this)));

    public float RepairCost => Mathf.Max(10f, Mathf.Round(
        PurchaseCost * Tier * 0.25f * (1f - HealthShare) + (IsFailed ? PurchaseCost * 0.15f : 0f) + RansomwareRepairCost));

    // ─── Damage ──────────────────────────────────────

    private void UpdateHealth()
    {
        if (!CanFail) return;
        float dt = Time.deltaTime;
        UpdateRansomware(dt);

        if (IsRepairing)
        {
            _repairTimer -= dt;
            if (_repairTimer <= 0f) Recover(MaxHealth, false);
            return;
        }

        if (IsFailed)
        {
            _autoRestartTimer -= dt;
            if (_autoRestartTimer <= 0f)
            {
                Recover(AutoRestartHealth, true);
                return;
            }
            if (Time.time >= _nextSmoke)
            {
                _nextSmoke = Time.time + 0.7f;
                VFXManager.Instance?.SpawnParticleBurst(transform.position + Vector3.up * 0.4f, new Color(0.45f, 0.45f, 0.5f), 6, 0.9f, 0.14f);
            }
            return;
        }

        if (IncidentManager.Instance == null || !IncidentManager.Instance.IncidentsEnabled) return;

        float drain = 0f;
        if (HasMemoryLeak) drain += LeakDrainPerSecond;
        if (IsOverloaded && SandboxRules.OverloadDamageEnabled) drain += OverloadWearPerSecond;
        if (drain <= 0f) return;

        Health = Mathf.Max(0f, Health - drain * dt);
        _bodyColorDirty = true;

        if (Health <= 0f)
        {
            Fail();
        }
        else if (!_wearWarned && !HasMemoryLeak && Health <= WearWarningHealth)
        {
            _wearWarned = true;
            HUDManager.Instance?.ShowAlert($"{NodeName} is overloaded and wearing out — repair it or add capacity", AlertType.Warning);
        }
    }

    /// <summary>Malware weakens a service, but doesn't take it offline by itself.</summary>
    private void TakeMalwareDamage()
    {
        if (!CanFail || IsFailed || IsRepairing) return;
        if (IncidentManager.Instance == null || !IncidentManager.Instance.IncidentsEnabled) return; // nothing breaks in this level
        Health = Mathf.Min(Health, Mathf.Max(5f, Health - AttackTypeInfo.MalwareDamage));
        _bodyColorDirty = true;
    }

    public void StartMemoryLeak()
    {
        if (!CanFail || IsFailed) return;
        HasMemoryLeak = true;
    }

    /// <summary>Sudden hardware failure (scheduled campaign incidents).</summary>
    public void FailHardware()
    {
        if (CanFail) Fail("hardware failure");
    }

    private void Fail(string cause = null)
    {
        if (IsFailed) return;
        IsFailed = true;
        _repairTimer = 0f; // a repair in progress is lost
        Health = 0f;
        _autoRestartTimer = IsLocked ? LockedRestartSeconds : AutoRestartSeconds;
        _bodyColorDirty = true;
        Debug.LogWarning($"[HEALTH] {NodeName} went OFFLINE ({cause ?? (HasMemoryLeak ? "memory leak" : "overload")}).");

        // Report first, so the requests lost below are counted against this outage.
        IncidentManager.Instance?.OnNodeFailed(this);

        if (!KeepsQueueOnFailure)
        {
            while (IncomingQueue.Count > 0)
            {
                NetworkRequest req = IncomingQueue.Dequeue();
                if (!TryDeadLetter(req)) DropRequest(req, $"{NodeName} went offline with requests in its queue");
            }
        }

        VFXManager.Instance?.SpawnParticleBurst(transform.position, new Color(1f, 0.45f, 0.1f), 26, 3.5f, 0.12f);
        VFXManager.Instance?.SpawnFloatingText(transform.position, IsLocked ? "DATA LOCKED" : "OFFLINE", UIFactory.Rose);
        HUDManager.Instance?.UpdateNodeInspector();
    }

    // ─── Repair ──────────────────────────────────────

    /// <summary>Pays for a repair/restart. Returns false (with an alert) when it is not possible.</summary>
    public bool TryRepair()
    {
        if (!NeedsRepair) return false;

        float cost = RepairCost;
        if (NetworkTelemetry.Instance != null && !NetworkTelemetry.Instance.CanAfford(cost))
        {
            string wait = IsFailed ? $" — it restarts by itself in {AutoRestartRemaining:F0}s" : "";
            HUDManager.Instance?.ShowError($"Need ${cost:N0} to {RepairVerb.ToLower()} {NodeName}{wait}", AlertType.Warning);
            return false;
        }

        NetworkTelemetry.Instance?.DeductCost(cost, CostType.Repairs);
        _repairDuration = IsInfected || IsLocked ? CleanRepairSeconds : IsFailed ? OfflineRepairSeconds : OnlineRepairSeconds;
        _repairTimer = _repairDuration;
        IncidentManager.Instance?.MarkNoticed(this);
        SoundManager.Play(Sound.NodeRepair);
        VFXManager.Instance?.SpawnFloatingText(transform.position, $"{(IsLocked ? "RESTORING" : IsInfected ? "CLEANING" : "REPAIRING")} -${cost:N0}", UIFactory.Amber);
        Debug.Log($"[HEALTH] Repairing {NodeName} for ${cost:N0}.");
        HUDManager.Instance?.UpdateNodeInspector();
        return true;
    }

    private void Recover(float health, bool automatic)
    {
        _repairTimer = 0f;
        IsFailed = false;
        HasMemoryLeak = false;
        Health = health;
        _wearWarned = health <= WearWarningHealth;
        _bodyColorDirty = true;
        ClearRansomware();

        VFXManager.Instance?.SpawnFloatingText(transform.position, automatic ? "RESTARTED" : "REPAIRED", UIFactory.Emerald);
        VFXManager.Instance?.SpawnParticleBurst(transform.position, UIFactory.Emerald, 14, 2f, 0.08f);
        Debug.Log($"[HEALTH] {NodeName} is back at {health:F0}% ({(automatic ? "automatic restart" : "repaired")}).");
        IncidentManager.Instance?.OnNodeRecovered(this, automatic);
        HUDManager.Instance?.UpdateNodeInspector();
    }

    // ─── Presentation ────────────────────────────────

    /// <summary>Node colour, fading to charcoal as it takes damage.</summary>
    private Color BodyColor
    {
        get
        {
            if (IsFailed) return new Color(0.13f, 0.12f, 0.13f);
            return HealthShare >= DegradedThreshold
                ? NodeColor
                : Color.Lerp(new Color(0.25f, 0.20f, 0.20f), NodeColor, 0.3f + 0.7f * HealthShare / DegradedThreshold);
        }
    }

    /// <summary>For the inspector and tooltip, or empty when the node is in perfect shape.</summary>
    public string GetHealthText()
    {
        string health = GetPlainHealthText(), ransomware = GetRansomwareText();
        return health.Length > 0 && ransomware.Length > 0 ? $"{ransomware}\n{health}" : ransomware + health;
    }

    private string GetPlainHealthText()
    {
        if (!CanFail) return "";
        string m = UIFactory.HexMuted;
        if (IsRepairing) return $"<color={m}>Health</color> <color={UIFactory.HexWarn}><b>REPAIRING</b> {_repairTimer:F0}s</color>";
        if (IsFailed) return $"<color={m}>Health</color> <color={UIFactory.HexBad}><b>{(IsLocked ? "DATA LOCKED" : "OFFLINE")}</b></color> <color={UIFactory.HexDim}>restarts by itself in {AutoRestartRemaining:F0}s</color>";
        if (Health >= MaxHealth - 0.5f && !HasMemoryLeak) return "";

        string hex = HealthShare >= DegradedThreshold ? UIFactory.HexGood : HealthShare >= 0.35f ? UIFactory.HexWarn : UIFactory.HexBad;
        string text = $"<color={m}>Health</color> <color={hex}><b>{Health:F0}%</b></color>";
        if (HasMemoryLeak) text += $" <color={UIFactory.HexBad}>memory leak</color>";
        else if (HealthShare < DegradedThreshold) text += $" <color={UIFactory.HexWarn}>slowed to {EffectiveProcessingRate:F1}/s</color>";
        return text;
    }
}

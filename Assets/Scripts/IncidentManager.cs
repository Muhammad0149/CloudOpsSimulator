using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum IncidentType { CableCut, MemoryLeak, TrafficSpike, DdosBurst, NodeFailure, Ransomware }

public enum IncidentPhase { Warning, Active, Resolved }

public enum IncidentOutcome
{
    None,
    Prevented,      // fixed during the warning, before it did any harm
    FixedByPlayer,
    AutoRecovered,  // nobody fixed it: it recovered by itself after a long outage
    Weathered,      // a traffic event that ran its course
    TargetRemoved   // the affected node was sold or undone
}

/// <summary>One thing that went wrong, from first warning to resolution.</summary>
public class Incident
{
    public IncidentType Type;
    public IncidentPhase Phase = IncidentPhase.Warning;
    public IncidentOutcome Outcome = IncidentOutcome.None;

    public BaseNode Node;          // MemoryLeak / NodeFailure / Ransomware
    public BaseNode From, To;      // CableCut
    public string TargetName = ""; // kept after the node is gone, for the report

    public string SpreadFrom = ""; // Ransomware: the service it came from, empty for the first one

    public float WarnedAt;
    public float StartedAt = -1f;
    public float NoticedAt = -1f;
    public float ResolvedAt = -1f;
    public float PhaseEndsAt;      // warning over / traffic event over / automatic recovery

    public bool WasOnlyRoute;      // nothing else could carry the traffic
    public bool CausedOutage;      // a leak or ransomware that was left until the node went offline
    public bool IsHardwareFault;   // NodeFailure that was scheduled, not caused by overload
    public bool IsScheduled;       // part of a campaign level's script
    public float Strength;         // traffic events: multiplier (0 = the manager's default)

    public int Dropped, Breaches, Blocked;
    public int DropBase, BreachBase, BlockBase;

    public float FixDoneAt = -1f;  // CableCut: splice in progress
    public GameObject Beacon;
    public Image BeaconImage;

    public bool IsTrafficEvent => Type == IncidentType.TrafficSpike || Type == IncidentType.DdosBurst;
    public bool IsOpen => Phase != IncidentPhase.Resolved;
    public bool IsActive => Phase == IncidentPhase.Active;
    public bool HasStarted => StartedAt >= 0f;
    public bool IsBeingFixed => IsOpen && (FixDoneAt >= 0f || (Node != null && Node.IsRepairing));
}

/// <summary>
/// Chaos engine: schedules random incidents (with a warning first), applies and ends their
/// effects, and keeps the history the after-action report is built from.
/// Survival: random incidents from wave 2. Sandbox: triggered by the player, plus random ones as set in
/// <see cref="SandboxRules"/>.
/// Campaign: only in levels with <see cref="CampaignLevel.EnableIncidents"/>, at the times listed in
/// <see cref="CampaignLevel.Incidents"/> (or random, if that list is empty).
/// Created automatically by <see cref="WaveManager"/>; add it to the scene to tune the values.
/// </summary>
public class IncidentManager : MonoBehaviour
{
    public static IncidentManager Instance { get; private set; }

    [Header("Schedule")]
    public int FirstWave = 2;
    [Tooltip("Seconds between random incidents in the first wave that has them.")]
    public float EarlyInterval = 34f;
    [Tooltip("Seconds between random incidents from wave 10 onwards.")]
    public float LateInterval = 16f;
    [Tooltip("Warning time before an incident starts. Fixing the target in this time prevents it.")]
    public float WarningSeconds = 7f;
    public int DdosFirstWave = 3;

    [Header("Cable Cuts")]
    public float SpliceCost = 40f;
    public float SpliceSeconds = 2f;
    public float CableAutoRecoverySeconds = 25f;

    [Header("Traffic Events")]
    public float SpikeSeconds = 15f;
    public float SpikeTrafficMultiplier = 2.2f;
    public float DdosSeconds = 10f;
    public float DdosTrafficMultiplier = 1.8f;
    [Tooltip("Added to the relative weight of malicious requests during a DDoS burst.")]
    public float DdosAttackWeight = 0.5f;

    [Header("Ransomware")]
    [Tooltip("Chance that malware which got into a service brings ransomware (Survival and Sandbox).")]
    [Range(0f, 1f)] public float RansomwareChance = 0.35f;

    private readonly List<Incident> _history = new List<Incident>();
    private readonly List<Incident> _open = new List<Incident>();
    private float _nextIn;
    private IncidentType? _lastRandomType;

    /// <summary>Every incident of this session, oldest first.</summary>
    public IReadOnlyList<Incident> History => _history;

    /// <summary>Incidents in their warning or active phase.</summary>
    public IReadOnlyList<Incident> Open => _open;

    /// <summary>Simulation clock (pauses with the game).</summary>
    public static float Now => NetworkTelemetry.Instance != null ? NetworkTelemetry.Instance.SessionTime : Time.timeSinceLevelLoad;

    public bool IsManualMode => CampaignManager.Instance != null && CampaignManager.Instance.CurrentMode == GameMode.Sandbox;

    /// <summary>Whether nodes can wear out and incidents can happen in this session.</summary>
    public bool IncidentsEnabled
    {
        get
        {
            CampaignManager cm = CampaignManager.Instance;
            return cm == null || !cm.IsCampaign || cm.CurrentLevel.EnableIncidents;
        }
    }

    /// <summary>Applies active traffic spikes and DDoS bursts on top of a generator's normal profile.</summary>
    public void ApplyTrafficEvents(TrafficGeneratorNode gen)
    {
        foreach (var i in _open)
        {
            if (!i.IsActive || !i.IsTrafficEvent) continue;
            gen.RequestsPerSecond *= GetMultiplier(i);
            if (i.Type != IncidentType.DdosBurst) continue;

            // A flood with a set strength is made of attacks only: legitimate traffic keeps its normal rate.
            float attacks = i.Strength > 0f ? (i.Strength - 1f) * gen.TotalWeight : DdosAttackWeight;
            gen.MaliciousChance += attacks;
            gen.FloodSurge += attacks;
        }
    }

    /// <summary>Traffic multiplier of a spike or DDoS burst.</summary>
    public float GetMultiplier(Incident i) =>
        i.Strength > 0f ? i.Strength : i.Type == IncidentType.TrafficSpike ? SpikeTrafficMultiplier : DdosTrafficMultiplier;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        _nextIn = 8f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!IncidentsEnabled) return;
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver) return;

        for (int i = _open.Count - 1; i >= 0; i--)
        {
            if (i < _open.Count) Tick(_open[i]);
        }

        TickScheduler();
    }

    // ─── Scheduling ──────────────────────────────────

    private void TickScheduler()
    {
        WaveManager wm = WaveManager.Instance;
        if (wm == null || !wm.TrafficEnabled) return;
        if (IsManualMode)
        {
            TickSandbox(SandboxRules.Current);
            return;
        }

        CampaignManager cm = CampaignManager.Instance;
        if (cm != null && cm.IsCampaign && cm.CurrentLevel.RequiredIncidents > 0)
        {
            TickLevelScript(cm);
            return;
        }

        if (wm.EscalationEnabled && wm.CurrentWave < FirstWave) return;

        _nextIn -= Time.deltaTime;
        if (_nextIn > 0f) return;

        int wave = Mathf.Max(FirstWave, wm.CurrentWave);
        float ramp = Mathf.InverseLerp(FirstWave, 10f, wave);
        int limit = Mathf.Min(3, 1 + wave / 4);

        if (CountOpenRandom() >= limit)
        {
            _nextIn = 3f; // busy: look again shortly
            return;
        }

        _nextIn = Mathf.Lerp(EarlyInterval, LateInterval, ramp) * Random.Range(0.8f, 1.2f);
        TriggerRandom(wave);
    }

    // ─── Sandbox ─────────────────────────────────────

    private const int MaxOpenInSandbox = 4;

    private void TickSandbox(SandboxRules rules)
    {
        if (rules.IncidentsPerMinute <= 0) return;

        float interval = 60f / rules.IncidentsPerMinute;
        _nextIn = Mathf.Min(_nextIn, interval * 1.2f) - Time.deltaTime; // a faster setting works right away
        if (_nextIn > 0f) return;

        if (_open.Count >= MaxOpenInSandbox)
        {
            _nextIn = 1f; // busy: look again shortly
            return;
        }
        _nextIn = interval * Random.Range(0.8f, 1.2f);

        // Draw by weight. A type with nothing to break is taken out and the draw repeated.
        var weights = (int[])rules.IncidentMix.Clone();
        while (true)
        {
            int total = 0;
            foreach (int w in weights) total += w;
            if (total <= 0) return;

            int roll = Random.Range(0, total);
            int pick = 0;
            while (roll >= weights[pick]) roll -= weights[pick++];

            var type = (IncidentType)pick;
            if (type == IncidentType.NodeFailure ? TriggerCrash(-1) != null : Trigger(type, WarningSeconds)) return;
            weights[pick] = 0;
        }
    }

    /// <summary>Takes a node offline without warning. Returns null when there is none to break.</summary>
    private Incident TriggerCrash(int service)
    {
        BaseNode node = PickNode(service);
        if (node == null) return null;
        node.FailHardware(); // reports itself through OnNodeFailed
        Incident inc = FindNodeIncident(node);
        if (inc != null) inc.IsHardwareFault = true;
        return inc;
    }

    /// <summary>The counters are about to restart at 0: keeps the losses of open incidents correct.</summary>
    public void OnStatisticsReset()
    {
        foreach (var i in _open)
        {
            if (!i.HasStarted) continue;
            CaptureDamage(i);
            i.DropBase = -i.Dropped;
            i.BreachBase = -i.Breaches;
            i.BlockBase = -i.Blocked;
        }
    }

    // ─── Campaign script ─────────────────────────────

    private List<ScheduledIncident> _script;
    private int _scriptIndex;

    /// <summary>Scheduled incidents that are over.</summary>
    public int ScheduledResolved { get; private set; }

    private void TickLevelScript(CampaignManager cm)
    {
        if (cm.IsLevelCompleted) return;
        if (_script == null)
        {
            _script = new List<ScheduledIncident>(cm.CurrentLevel.Incidents);
            _script.Sort((a, b) => a.AtSeconds.CompareTo(b.AtSeconds));
        }

        while (_scriptIndex < _script.Count && cm.LevelElapsedTime >= _script[_scriptIndex].AtSeconds)
        {
            // Nothing left to break (e.g. everything was sold): it counts as dealt with.
            if (!TriggerScheduled(_script[_scriptIndex++])) ScheduledResolved++;
        }
    }

    private bool TriggerScheduled(ScheduledIncident s)
    {
        if (s.Type != IncidentType.NodeFailure) return Trigger(s.Type, WarningSeconds, s);

        Incident inc = TriggerCrash(s.Target);
        if (inc == null) return false;
        inc.IsScheduled = true;
        return true;
    }

    private int CountOpenRandom()
    {
        int n = 0;
        foreach (var i in _open) if (i.Type != IncidentType.NodeFailure) n++;
        return n;
    }

    private void TriggerRandom(int wave)
    {
        var types = new List<IncidentType> { IncidentType.CableCut, IncidentType.MemoryLeak, IncidentType.TrafficSpike };
        if (wave >= DdosFirstWave) types.Add(IncidentType.DdosBurst);
        if (_lastRandomType.HasValue) types.Remove(_lastRandomType.Value); // never the same twice in a row

        while (types.Count > 0)
        {
            IncidentType pick = types[Random.Range(0, types.Count)];
            if (Trigger(pick, WarningSeconds))
            {
                _lastRandomType = pick;
                return;
            }
            types.Remove(pick);
        }
    }

    /// <summary>Sandbox chaos buttons: starts an incident after a short warning.</summary>
    public void TriggerManual(IncidentType type)
    {
        if (WaveManager.Instance != null && !WaveManager.Instance.TrafficEnabled)
        {
            HUDManager.Instance?.ShowError("Start the traffic first, then break something", AlertType.Info);
            return;
        }
        if (type == IncidentType.NodeFailure ? TriggerCrash(-1) != null : Trigger(type, 3f)) return;

        HUDManager.Instance?.ShowError(type switch
        {
            IncidentType.CableCut => "No cable available to cut",
            IncidentType.MemoryLeak => "No healthy node available for a memory leak",
            IncidentType.NodeFailure => "No healthy node available to crash",
            IncidentType.Ransomware => "No healthy node available to infect",
            _ => $"A {TitleInSentence(type)} is already under way"
        }, AlertType.Info);
    }

    /// <summary>Announces an incident. Returns false when there is no suitable target.</summary>
    public bool Trigger(IncidentType type, float warning, ScheduledIncident script = null)
    {
        var inc = new Incident
        {
            Type = type, WarnedAt = Now, PhaseEndsAt = Now + warning,
            IsScheduled = script != null, Strength = script != null ? script.Strength : GetSandboxStrength(type)
        };

        switch (type)
        {
            case IncidentType.CableCut:
                if (!PickCable(out inc.From, out inc.To, script)) return false;
                inc.TargetName = $"{inc.From.NodeName} → {inc.To.NodeName}";
                break;
            case IncidentType.MemoryLeak:
                inc.Node = PickNode(script != null ? script.Target : -1);
                if (inc.Node == null) return false;
                inc.TargetName = inc.Node.NodeName;
                break;
            case IncidentType.Ransomware:
                inc.Node = PickNode(script != null ? script.Target : -1, true);
                if (inc.Node == null) return false;
                inc.TargetName = inc.Node.NodeName;
                break;
            case IncidentType.TrafficSpike:
            case IncidentType.DdosBurst:
                foreach (var o in _open) if (o.Type == type) return false;
                inc.TargetName = "all ingress";
                break;
            default:
                return false; // node failures come from OnNodeFailed
        }

        Register(inc);
        HUDManager.Instance?.ShowAlert(WarningMessage(inc, warning), AlertType.Warning);
        Debug.Log($"[INCIDENT] Warning: {GetTitle(type)} ({inc.TargetName}) in {warning:F0}s.");
        return true;
    }

    private static float GetSandboxStrength(IncidentType type)
    {
        if (!SandboxRules.Active) return 0f;
        return type == IncidentType.TrafficSpike ? SandboxRules.Current.SpikeStrength
             : type == IncidentType.DdosBurst ? SandboxRules.Current.DdosStrength : 0f;
    }

    /// <summary>How long a traffic spike or DDoS burst lasts.</summary>
    public float GetEventSeconds(IncidentType type) =>
        SandboxRules.Active ? SandboxRules.Current.EventSeconds : type == IncidentType.TrafficSpike ? SpikeSeconds : DdosSeconds;

    private static string WarningMessage(Incident inc, float seconds) => inc.Type switch
    {
        IncidentType.CableCut => $"Unstable cable: {inc.TargetName} may fail in {seconds:F0}s",
        IncidentType.MemoryLeak => $"{inc.TargetName}: memory use is climbing — restart it within {seconds:F0}s",
        IncidentType.Ransomware => $"{inc.TargetName}: a suspicious program is running — clean it within {seconds:F0}s",
        IncidentType.TrafficSpike => $"You're trending — traffic spike in {seconds:F0}s",
        _ => $"Botnet probing detected — DDoS expected in {seconds:F0}s"
    };

    // ─── Targets ─────────────────────────────────────

    /// <summary>A healthy node to break: preferably the given service, preferably one with traffic.</summary>
    private BaseNode PickNode(int service = -1, bool toInfect = false)
    {
        BaseNode wanted = null;
        if (service >= 0)
        {
            // First match in build order, so a level plays out the same way every time.
            foreach (var n in BaseNode.AllNodes)
            {
                if (!NodePlacementManager.IsService(n, service) || !CanBreak(n) || (toInfect && !n.CanBeInfected)) continue;
                if (n.HasRecentTraffic) return n;
                if (wanted == null) wanted = n;
            }
            if (wanted != null) return wanted;
        }

        var busy = new List<BaseNode>();
        var idle = new List<BaseNode>();
        foreach (var n in BaseNode.AllNodes)
        {
            if (!CanBreak(n) || (toInfect && !n.CanBeInfected)) continue;
            (n.HasRecentTraffic ? busy : idle).Add(n);
        }
        List<BaseNode> pool = busy.Count > 0 ? busy : idle;
        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    private bool CanBreak(BaseNode n) =>
        n != null && n.CanFail && !n.IsFailed && !n.HasMemoryLeak && !n.IsRepairing && !n.IsIsolated && !HasOpenIncident(n);

    private bool PickCable(out BaseNode from, out BaseNode to, ScheduledIncident script = null)
    {
        if (script != null && script.Target >= 0)
        {
            foreach (var n in BaseNode.AllNodes)
            {
                if (!NodePlacementManager.IsService(n, script.Target)) continue;
                foreach (var o in n.OutputNodes)
                {
                    if (!NodePlacementManager.IsService(o, script.CableTo) || FindCableIncident(n, o) != null) continue;
                    from = n;
                    to = o;
                    return true;
                }
            }
        }

        var busy = new List<(BaseNode, BaseNode)>();
        var idle = new List<(BaseNode, BaseNode)>();
        foreach (var n in BaseNode.AllNodes)
        {
            if (n == null) continue;
            foreach (var o in n.OutputNodes)
            {
                if (o == null || FindCableIncident(n, o) != null) continue;
                (o.HasRecentTraffic ? busy : idle).Add((n, o));
            }
        }
        List<(BaseNode, BaseNode)> pool = busy.Count > 0 ? busy : idle;
        if (pool.Count == 0)
        {
            from = to = null;
            return false;
        }
        (from, to) = pool[Random.Range(0, pool.Count)];
        return true;
    }

    // ─── Lifecycle ───────────────────────────────────

    private void Register(Incident inc)
    {
        _history.Add(inc);
        _open.Add(inc);
        CreateBeacon(inc);
    }

    private void Tick(Incident inc)
    {
        if (TargetIsGone(inc))
        {
            Resolve(inc, IncidentOutcome.TargetRemoved);
            return;
        }

        UpdateBeacon(inc);

        if (inc.FixDoneAt >= 0f && Now >= inc.FixDoneAt)
        {
            Resolve(inc, inc.HasStarted ? IncidentOutcome.FixedByPlayer : IncidentOutcome.Prevented);
            return;
        }

        if (inc.FixDoneAt >= 0f || Now < inc.PhaseEndsAt) return;

        if (inc.Phase == IncidentPhase.Warning)
        {
            // A restart already under way will head it off (see OnNodeRecovered).
            if (inc.Node == null || !(inc.Node.IsRepairing || inc.Node.IsFailed)) Activate(inc);
        }
        else if (inc.IsTrafficEvent)
        {
            Resolve(inc, IncidentOutcome.Weathered);
        }
        else if (inc.Type == IncidentType.CableCut)
        {
            Resolve(inc, IncidentOutcome.AutoRecovered);
        }
        // Leaks, node failures and ransomware end when the node recovers (OnNodeRecovered).
    }

    private static bool TargetIsGone(Incident inc)
    {
        if (inc.IsTrafficEvent) return false;
        return inc.Type == IncidentType.CableCut ? inc.From == null || inc.To == null : inc.Node == null;
    }

    private void Activate(Incident inc)
    {
        inc.Phase = IncidentPhase.Active;
        inc.StartedAt = Now;
        NetworkTelemetry t = NetworkTelemetry.Instance;
        if (t != null)
        {
            inc.DropBase = t.TotalRequestsDropped;
            inc.BreachBase = t.TotalBreaches;
            inc.BlockBase = t.TotalBlocked;
        }

        switch (inc.Type)
        {
            case IncidentType.CableCut:
                inc.WasOnlyRoute = BaseNode.IsOnlyRoute(inc.From, inc.To);
                inc.PhaseEndsAt = Now + CableAutoRecoverySeconds;
                CableLink cable = CableLink.Find(inc.From, inc.To);
                if (cable != null) cable.IsDown = true;
                HUDManager.Instance?.ShowAlert($"CABLE CUT: {inc.TargetName}", AlertType.Danger);
                break;

            case IncidentType.MemoryLeak:
                inc.WasOnlyRoute = IsOnlyRouteToNode(inc.Node);
                inc.Node.StartMemoryLeak();
                HUDManager.Instance?.ShowAlert($"MEMORY LEAK in {inc.TargetName} — restart it before it goes offline", AlertType.Danger);
                break;

            case IncidentType.Ransomware:
                inc.WasOnlyRoute = IsOnlyRouteToNode(inc.Node);
                inc.Node.Infect();
                HUDManager.Instance?.ShowAlert(string.IsNullOrEmpty(inc.SpreadFrom)
                    ? $"RANSOMWARE in {inc.TargetName} — isolate it before it spreads"
                    : $"RANSOMWARE spread from {inc.SpreadFrom} to {inc.TargetName}", AlertType.Danger);
                break;

            case IncidentType.TrafficSpike:
                inc.PhaseEndsAt = Now + GetEventSeconds(inc.Type);
                WaveManager.Instance?.ApplyWaveScaling();
                HUDManager.Instance?.ShowAlert($"TRAFFIC SPIKE: x{GetMultiplier(inc):0.#} requests for {GetEventSeconds(inc.Type):F0}s", AlertType.Danger);
                break;

            case IncidentType.DdosBurst:
                inc.PhaseEndsAt = Now + GetEventSeconds(inc.Type);
                WaveManager.Instance?.ApplyWaveScaling();
                HUDManager.Instance?.ShowAlert($"DDoS ATTACK: malicious flood for {GetEventSeconds(inc.Type):F0}s", AlertType.Danger);
                break;
        }
        Debug.LogWarning($"[INCIDENT] Started: {GetTitle(inc.Type)} ({inc.TargetName}).");
    }

    private void Resolve(Incident inc, IncidentOutcome outcome)
    {
        if (!inc.IsOpen) return;
        CaptureDamage(inc);
        inc.Phase = IncidentPhase.Resolved;
        inc.Outcome = outcome;
        inc.ResolvedAt = Now;
        if (inc.IsScheduled) ScheduledResolved++;
        _open.Remove(inc);
        if (inc.Beacon != null) Destroy(inc.Beacon);

        if (inc.Type == IncidentType.CableCut)
        {
            CableLink cable = CableLink.Find(inc.From, inc.To);
            if (cable != null) cable.IsDown = false;
        }
        if (inc.IsTrafficEvent) WaveManager.Instance?.ApplyWaveScaling();
        if (inc.Type == IncidentType.Ransomware && !HasRansomware) EndIsolation();

        string title = GetTitle(inc.Type);
        string message = outcome switch
        {
            IncidentOutcome.Prevented => $"Prevented: {TitleInSentence(inc.Type)} on {inc.TargetName}",
            IncidentOutcome.FixedByPlayer when inc.Type == IncidentType.Ransomware => $"{inc.TargetName} is free of ransomware",
            IncidentOutcome.FixedByPlayer => $"Fixed: {inc.TargetName} is back after {inc.ResolvedAt - inc.StartedAt:F0}s",
            IncidentOutcome.AutoRecovered => $"{inc.TargetName} recovered by itself after {inc.ResolvedAt - inc.StartedAt:F0}s",
            IncidentOutcome.Weathered => $"{title} is over — {inc.Dropped} dropped{(inc.Type == IncidentType.DdosBurst ? $", {inc.Breaches} breached" : "")}",
            _ => null
        };
        if (message != null)
            HUDManager.Instance?.ShowAlert(message, outcome == IncidentOutcome.AutoRecovered ? AlertType.Info : AlertType.Success);
        Debug.Log($"[INCIDENT] Resolved: {title} ({inc.TargetName}) — {outcome}, {inc.Dropped} dropped.");
    }

    /// <summary>Updates the losses recorded against an incident (also used for unfinished ones in the report).</summary>
    public void CaptureDamage(Incident inc)
    {
        NetworkTelemetry t = NetworkTelemetry.Instance;
        if (t == null || !inc.HasStarted || !inc.IsOpen) return;
        inc.Dropped = t.TotalRequestsDropped - inc.DropBase;
        inc.Breaches = t.TotalBreaches - inc.BreachBase;
        inc.Blocked = t.TotalBlocked - inc.BlockBase;
    }

    // ─── Node events ─────────────────────────────────

    /// <summary>A node just went offline (called before its queue is lost).</summary>
    public void OnNodeFailed(BaseNode node)
    {
        // Left alone, a leak or ransomware becomes an outage: one incident, not two.
        Incident inc = node.IsLocked ? FindRansomware(node) : FindNodeIncident(node, false);
        if (inc != null && inc.IsActive)
        {
            inc.CausedOutage = true;
        }
        else
        {
            // A leak that was only predicted is overtaken by the real failure.
            if (inc != null)
            {
                Resolve(inc, IncidentOutcome.TargetRemoved);
                _history.Remove(inc);
            }

            inc = new Incident { Type = IncidentType.NodeFailure, Node = node, TargetName = node.NodeName, WarnedAt = Now };
            Register(inc);
            inc.CausedOutage = true;
            inc.WasOnlyRoute = IsOnlyRouteToNode(node);
            Activate(inc);
        }
        HUDManager.Instance?.ShowAlert(node.IsLocked
            ? $"{node.NodeName}: DATA LOCKED by ransomware — restore it"
            : $"{node.NodeName} is OFFLINE — repair it or route around it", AlertType.Danger);
    }

    public void OnNodeRecovered(BaseNode node, bool automatic)
    {
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            Incident inc = _open[i];
            if (inc.Node != node || inc.Type == IncidentType.CableCut) continue;
            Resolve(inc, automatic ? IncidentOutcome.AutoRecovered
                       : inc.HasStarted ? IncidentOutcome.FixedByPlayer : IncidentOutcome.Prevented);
        }
    }

    // ─── Ransomware ──────────────────────────────────

    /// <summary>True from the first warning until the last service is clean.</summary>
    public bool HasRansomware
    {
        get
        {
            foreach (var i in _open) if (i.Type == IncidentType.Ransomware) return true;
            return false;
        }
    }

    /// <summary>Malware reached a service: sometimes it brings ransomware. One outbreak at a time.</summary>
    public void OnMalwareGotIn(BaseNode node)
    {
        CampaignManager cm = CampaignManager.Instance;
        if (!IncidentsEnabled || (cm != null && cm.IsCampaign)) return; // levels only have what their script says
        if (SandboxRules.Active && SandboxRules.Current.IncidentMix[(int)IncidentType.Ransomware] <= 0) return;
        if (HasRansomware || Random.value >= RansomwareChance) return;
        StartRansomware(node, null);
    }

    /// <summary>Infects a node at once. The source is null for the first one of an outbreak.</summary>
    public void StartRansomware(BaseNode node, BaseNode source)
    {
        if (node == null || !node.CanBeInfected || node.IsIsolated) return;

        // One that was only announced is overtaken by the real thing.
        Incident inc = FindRansomware(node);
        if (inc == null)
        {
            inc = new Incident { Type = IncidentType.Ransomware, Node = node, TargetName = node.NodeName, WarnedAt = Now };
            Register(inc);
        }
        inc.SpreadFrom = source != null ? source.NodeName : "";
        Activate(inc);
    }

    /// <summary>The outbreak is over: services the player cut off as a precaution go back to work.</summary>
    private static void EndIsolation()
    {
        foreach (var n in BaseNode.AllNodes) if (n != null) n.SetIsolated(false);
    }

    private static bool IsOnlyRouteToNode(BaseNode node)
    {
        foreach (var up in BaseNode.AllNodes)
            if (up != null && up != node && up.OutputNodes.Contains(node) && BaseNode.IsOnlyRoute(up, node)) return true;
        return false;
    }

    // ─── Player response ─────────────────────────────

    /// <summary>Records that the player has seen the problem (selected, located or started fixing it).</summary>
    public void MarkNoticed(Incident inc)
    {
        if (inc != null && inc.IsOpen && inc.NoticedAt < 0f) inc.NoticedAt = Now;
    }

    public void MarkNoticed(BaseNode node)
    {
        foreach (var inc in _open)
            if (inc.Node == node || (inc.Type == IncidentType.CableCut && (inc.From == node || inc.To == node))) MarkNoticed(inc);
    }

    /// <summary>What fixing this incident costs right now (0 = nothing to pay for).</summary>
    public float GetFixCost(Incident inc)
    {
        if (inc.IsTrafficEvent) return 0f;
        if (inc.Type == IncidentType.CableCut) return SpliceCost;
        return inc.Node != null ? inc.Node.RepairCost : 0f;
    }

    /// <summary>The next sensible step: ransomware is isolated first and then cleaned, everything else is fixed.</summary>
    public void Respond(Incident inc)
    {
        if (OffersIsolation(inc)) inc.Node.ToggleIsolation();
        else TryFix(inc);
    }

    public static bool OffersIsolation(Incident inc) =>
        inc != null && inc.Type == IncidentType.Ransomware && inc.IsActive && inc.Node != null && inc.Node.CanIsolate;

    /// <summary>Repairs the node or splices the cable behind an incident.</summary>
    public bool TryFix(Incident inc)
    {
        if (inc == null || !inc.IsOpen || inc.IsTrafficEvent || inc.IsBeingFixed || TargetIsGone(inc)) return false;
        if (inc.Type != IncidentType.CableCut) return inc.Node.TryRepair();

        NetworkTelemetry t = NetworkTelemetry.Instance;
        if (t != null && !t.CanAfford(SpliceCost))
        {
            HUDManager.Instance?.ShowError($"Need ${SpliceCost:N0} to splice {inc.TargetName}", AlertType.Warning);
            return false;
        }
        t?.DeductCost(SpliceCost, CostType.Repairs);
        MarkNoticed(inc);
        inc.FixDoneAt = Now + SpliceSeconds;
        SoundManager.Play(Sound.NodeRepair);
        VFXManager.Instance?.SpawnFloatingText(GetPosition(inc), $"SPLICING -${SpliceCost:N0}", UIFactory.Amber);
        return true;
    }

    /// <summary>Fixes the most urgent problem on a node: the node itself, then its cables.</summary>
    public bool TryFixNode(BaseNode node)
    {
        if (node == null) return false;
        if (node.NeedsRepair) return node.TryRepair();
        Incident cable = FindOpenCableIncident(node);
        return cable != null && TryFix(cable);
    }

    // ─── Saving ──────────────────────────────────────

    public IncidentLogState CaptureState(IReadOnlyDictionary<BaseNode, int> ids)
    {
        int Id(BaseNode n) => n != null && ids.TryGetValue(n, out int id) ? id : -1;

        var log = new IncidentLogState { NextIn = _nextIn, LastRandomType = _lastRandomType.HasValue ? (int)_lastRandomType.Value : -1 };
        foreach (Incident i in _history)
        {
            log.History.Add(new IncidentState
            {
                Type = i.Type, Phase = i.Phase, Outcome = i.Outcome,
                Node = Id(i.Node), From = Id(i.From), To = Id(i.To), TargetName = i.TargetName, SpreadFrom = i.SpreadFrom,
                WarnedAt = i.WarnedAt, StartedAt = i.StartedAt, NoticedAt = i.NoticedAt,
                ResolvedAt = i.ResolvedAt, PhaseEndsAt = i.PhaseEndsAt, FixDoneAt = i.FixDoneAt,
                WasOnlyRoute = i.WasOnlyRoute, CausedOutage = i.CausedOutage, HardwareFault = i.IsHardwareFault, Strength = i.Strength,
                Dropped = i.Dropped, Breaches = i.Breaches, Blocked = i.Blocked,
                DropBase = i.DropBase, BreachBase = i.BreachBase, BlockBase = i.BlockBase
            });
        }
        return log;
    }

    /// <summary>Restores the history and picks up open incidents where they were. Needs the nodes, cables and clock first.</summary>
    public void RestoreState(IncidentLogState log, System.Func<int, BaseNode> getNode)
    {
        _nextIn = log.NextIn;
        _lastRandomType = log.LastRandomType >= 0 ? (IncidentType?)log.LastRandomType : null;

        foreach (IncidentState s in log.History)
        {
            var inc = new Incident
            {
                Type = s.Type, Phase = s.Phase, Outcome = s.Outcome,
                Node = getNode(s.Node), From = getNode(s.From), To = getNode(s.To), TargetName = s.TargetName, SpreadFrom = s.SpreadFrom,
                WarnedAt = s.WarnedAt, StartedAt = s.StartedAt, NoticedAt = s.NoticedAt,
                ResolvedAt = s.ResolvedAt, PhaseEndsAt = s.PhaseEndsAt, FixDoneAt = s.FixDoneAt,
                WasOnlyRoute = s.WasOnlyRoute, CausedOutage = s.CausedOutage, IsHardwareFault = s.HardwareFault, Strength = s.Strength,
                Dropped = s.Dropped, Breaches = s.Breaches, Blocked = s.Blocked,
                DropBase = s.DropBase, BreachBase = s.BreachBase, BlockBase = s.BlockBase
            };
            if (!inc.IsOpen)
            {
                _history.Add(inc);
                continue;
            }

            Register(inc);
            CableLink cable = inc.Type == IncidentType.CableCut && inc.IsActive ? CableLink.Find(inc.From, inc.To) : null;
            if (cable != null) cable.IsDown = true;
        }
    }

    // ─── Queries ─────────────────────────────────────

    public bool HasOpenIncident(BaseNode node) => FindNodeIncident(node) != null;

    private Incident FindNodeIncident(BaseNode node, bool withRansomware = true)
    {
        foreach (var i in _open)
            if (i.Node == node && i.Type != IncidentType.CableCut && (withRansomware || i.Type != IncidentType.Ransomware)) return i;
        return null;
    }

    private Incident FindRansomware(BaseNode node)
    {
        foreach (var i in _open) if (i.Node == node && i.Type == IncidentType.Ransomware) return i;
        return null;
    }

    private Incident FindCableIncident(BaseNode from, BaseNode to)
    {
        foreach (var i in _open) if (i.Type == IncidentType.CableCut && i.From == from && i.To == to) return i;
        return null;
    }

    /// <summary>A cable problem on either end of this node that nobody is fixing yet.</summary>
    public Incident FindOpenCableIncident(BaseNode node)
    {
        foreach (var i in _open)
            if (i.Type == IncidentType.CableCut && !i.IsBeingFixed && (i.From == node || i.To == node)) return i;
        return null;
    }

    public bool IsLinkCut(BaseNode from, BaseNode to)
    {
        Incident i = FindCableIncident(from, to);
        return i != null && i.IsActive;
    }

    /// <summary>World position of the problem (cables: the middle of the run).</summary>
    public Vector3 GetPosition(Incident inc)
    {
        if (inc.Type == IncidentType.CableCut && inc.From != null && inc.To != null)
            return CableLink.GetPathPoint(inc.From, inc.To, 0.5f);
        return inc.Node != null ? inc.Node.transform.position : Vector3.zero;
    }

    public static string GetTitle(IncidentType type) => type switch
    {
        IncidentType.CableCut => "Cable cut",
        IncidentType.MemoryLeak => "Memory leak",
        IncidentType.TrafficSpike => "Traffic spike",
        IncidentType.DdosBurst => "DDoS burst",
        IncidentType.Ransomware => "Ransomware",
        _ => "Node offline"
    };

    private static string TitleInSentence(IncidentType type) =>
        type == IncidentType.DdosBurst ? GetTitle(type) : GetTitle(type).ToLower();

    // ─── World beacon ────────────────────────────────

    /// <summary>A pulsing "!" badge over the affected node or cable: amber = warning, red = active.</summary>
    private void CreateBeacon(Incident inc)
    {
        if (inc.IsTrafficEvent) return;

        GameObject root = new GameObject("IncidentBeacon");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 15;
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(80f, 80f);
        rt.localScale = Vector3.one * 0.01f;

        inc.BeaconImage = UIFactory.CreatePanel(root.transform, "Disc", UIFactory.Amber, false, false);
        inc.BeaconImage.sprite = UIFactory.CircleSprite;
        UIFactory.Fill(inc.BeaconImage.rectTransform);
        TextMeshProUGUI mark = UIFactory.CreateText(root.transform, "Mark", "<b>!</b>", 62f, TextAlignmentOptions.Center, Color.white);
        UIFactory.Fill(mark.rectTransform);

        inc.Beacon = root;
        UpdateBeacon(inc);
    }

    private void UpdateBeacon(Incident inc)
    {
        if (inc.Beacon == null) return;
        bool cable = inc.Type == IncidentType.CableCut;
        float bob = Mathf.Sin(GameSettings.MotionTime * 4f) * 0.08f;
        Transform t = inc.Beacon.transform;
        // Clear of the node's name plate and traffic row
        t.position = GetPosition(inc) + Vector3.up * ((cable ? 0.75f : 2.45f) + bob);
        if (Camera.main != null) t.rotation = Camera.main.transform.rotation;
        t.localScale = Vector3.one * 0.01f * (1f + 0.12f * Mathf.Sin(GameSettings.MotionTime * 8f));
        inc.BeaconImage.color = inc.IsBeingFixed ? UIFactory.Accent : inc.IsActive ? UIFactory.Rose : UIFactory.Amber;
    }
}

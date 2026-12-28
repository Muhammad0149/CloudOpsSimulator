using System.Collections.Generic;
using UnityEngine;

public enum WarningKind { Overload, Growth, Money, Reputation }

/// <summary>What the button of a warning does.</summary>
public enum WarningFix { Repair, Upgrade, AddService, Show, Details }

/// <summary>Something that is about to go wrong, when, and what to do about it.</summary>
public class EarlyWarning
{
    public WarningKind Kind;
    public BaseNode Node;       // the service in trouble (money: one that could be sold), or null
    public string Subject = ""; // what it is about
    public string Message = ""; // what happens and when
    public string Advice = "";
    public WarningFix Fix;
    public float FixCost;
    public float EventAt;       // simulation clock
    public bool IsHappening;    // no longer a prediction

    public bool IsAboutService => Kind == WarningKind.Overload || Kind == WarningKind.Growth;
}

/// <summary>
/// Predicts trouble before it happens, the way AIOps tools do, from trends the player can check:
///  - a queue that keeps growing: when requests start to be lost, or when the service goes offline;
///  - more traffic on its way (next wave, announced spike or DDoS): which service it is too much for;
///  - money or reputation running out.
/// Problems that already have an incident of their own are left to the incident list.
/// Created automatically by <see cref="WaveManager"/>.
/// </summary>
public class EarlyWarnings : MonoBehaviour
{
    public static EarlyWarnings Instance { get; private set; }

    private const float TickSeconds = 0.5f;
    private const int TrendTicks = 12;           // the queue trend looks at 6 s
    private const int MinTrendTicks = 5;
    private const float LoadSeconds = 8f;        // the load is an average of about this long
    private const float QueueHorizon = 20f;      // seconds to look ahead
    private const float WaveHorizon = 20f;
    private const float MoneyHorizon = 45f;
    private const float ReputationHorizon = 25f;
    private const float CalmSeconds = 3f;        // a warning stays this long after its cause is gone
    private const float FollowUpSeconds = 20f;   // an overload this soon after a warning proves it right
    private const float SettleSeconds = 6f;
    private const int TicksToWarn = 3;           // a trend has to last before it counts

    private class Track
    {
        public readonly Queue<float> Queue = new Queue<float>();
        public int LastReceived;
        public float Rate, Weight; // smoothed requests per second, and how settled that average is
        public int HotTicks;
        public float LastSeenAt;
        public bool IsPredicted;     // an overload was predicted and hasn't come yet ...
        public float PredictedUntil; // ... and counts as predicted up to this moment
        public int Tier;
        public float QuietUntil;     // just upgraded: the queue needs a moment to shrink

        public float Load(BaseNode n) =>
            Weight > 0.01f && n.EffectiveProcessingRate > 0f ? Rate / Weight / n.EffectiveProcessingRate : 0f;
    }

    private readonly Dictionary<BaseNode, Track> _tracks = new Dictionary<BaseNode, Track>();
    private readonly List<EarlyWarning> _current = new List<EarlyWarning>();
    private readonly List<BaseNode> _gone = new List<BaseNode>();
    private readonly Queue<(float reputation, int breaches)> _reputation = new Queue<(float, int)>();
    private float _tickTimer;
    private float _trafficSeconds;
    private bool _announced;

    /// <summary>The most urgent first.</summary>
    public IReadOnlyList<EarlyWarning> Current => _current;

    /// <summary>Silent before the traffic starts, during the tutorial and once the game is decided.</summary>
    private static bool IsWatching
    {
        get
        {
            NetworkTelemetry t = NetworkTelemetry.Instance;
            CampaignManager cm = CampaignManager.Instance;
            return t != null && !t.IsGameOver && WaveManager.Instance != null && WaveManager.Instance.TrafficEnabled &&
                   (cm == null || !cm.IsCampaign || !cm.IsLevelCompleted) &&
                   (TutorialManager.Instance == null || !TutorialManager.Instance.IsActive);
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        _tickTimer += Time.deltaTime;
        if (_tickTimer < TickSeconds) return;
        float dt = _tickTimer;
        _tickTimer = 0f;

        Measure(dt);
        if (IsWatching) Predict(dt);
        else _current.Clear();
    }

    // ─── Queries ─────────────────────────────────────

    /// <summary>Requests arriving at a node as a share of what it can process (1 = no room left).</summary>
    public float GetLoad(BaseNode node) => node != null && _tracks.TryGetValue(node, out Track t) ? t.Load(node) : 0f;

    /// <summary>The warning about a service, or null.</summary>
    public EarlyWarning Find(BaseNode node)
    {
        foreach (EarlyWarning w in _current) if (w.IsAboutService && w.Node == node) return w;
        return null;
    }

    /// <summary>The player just did something about a warning. It comes back if that wasn't enough.</summary>
    public void OnFixed(EarlyWarning w)
    {
        _current.Remove(w);
        if (w.Node != null && _tracks.TryGetValue(w.Node, out Track t)) Settle(t);
    }

    private static void Settle(Track t)
    {
        t.QuietUntil = IncidentManager.Now + SettleSeconds;
        t.HotTicks = 0;
        t.Queue.Clear();
    }

    // ─── Measuring ───────────────────────────────────

    private void Measure(float dt)
    {
        float k = 1f - Mathf.Exp(-dt / LoadSeconds);
        foreach (BaseNode n in BaseNode.AllNodes)
        {
            if (n == null || n is TrafficGeneratorNode) continue;
            if (!_tracks.TryGetValue(n, out Track t)) _tracks[n] = t = new Track { LastReceived = n.TotalReceived, Tier = n.Tier };
            if (t.Tier != n.Tier) Settle(t);
            t.Tier = n.Tier;

            t.Rate += ((n.TotalReceived - t.LastReceived) / dt - t.Rate) * k;
            t.Weight += (1f - t.Weight) * k;
            t.LastReceived = n.TotalReceived;

            if (n.IsFailed) t.Queue.Clear(); // it starts again from an empty queue
            t.Queue.Enqueue(n.CurrentQueueCount);
            while (t.Queue.Count > TrendTicks) t.Queue.Dequeue();
        }

        _gone.Clear();
        foreach (BaseNode n in _tracks.Keys) if (n == null) _gone.Add(n);
        foreach (BaseNode n in _gone) _tracks.Remove(n);
    }

    /// <summary>Requests per second by which the queue grows: the slope of a line through the last few seconds.</summary>
    private static float Trend(Track t)
    {
        int n = t.Queue.Count;
        if (n < MinTrendTicks) return 0f;
        float middle = (n - 1) / 2f, sumXY = 0f, sumXX = 0f;
        int i = 0;
        foreach (float q in t.Queue)
        {
            float x = i++ - middle;
            sumXY += x * q;
            sumXX += x * x;
        }
        return sumXY / sumXX / TickSeconds;
    }

    // ─── Predicting ──────────────────────────────────

    private void Predict(float dt)
    {
        _trafficSeconds += dt;
        foreach (BaseNode n in BaseNode.AllNodes)
            if (n != null && _tracks.TryGetValue(n, out Track t)) PredictNode(n, t);
        PredictMoney();
        PredictReputation();

        for (int i = _current.Count - 1; i >= 0; i--)
            if (_current[i].Node == null && _current[i].IsAboutService) _current.RemoveAt(i); // sold
        _current.Sort((a, b) => a.IsHappening != b.IsHappening ? b.IsHappening.CompareTo(a.IsHappening) : a.EventAt.CompareTo(b.EventAt));

        if (_announced || _current.Count == 0) return;
        _announced = true;
        EarlyWarning first = _current[0];
        HUDManager.Instance?.ShowAlert($"Early warning: {first.Subject} {first.Message}. See the list on the right.", AlertType.Warning);
    }

    private void PredictNode(BaseNode n, Track t)
    {
        IncidentManager im = IncidentManager.Instance;
        EarlyWarning w = Find(n);
        if (n.IsFailed || n.IsRepairing || (im != null && im.HasOpenIncident(n)))
        {
            // The incident list has it now. An outage also proves the prediction right.
            if (n.IsFailed) Confirm(t);
            if (w != null) _current.Remove(w);
            t.HotTicks = 0;
            return;
        }

        float now = IncidentManager.Now;
        float level = n.LossQueueLength;
        float trend = Trend(t);
        float load = t.Load(n);
        // A full worker behind a message queue is that queue doing its job, unless the worker wears out.
        bool losing = n.IsLosingRequests && (!FedByQueuesOnly(n) || !float.IsInfinity(n.SecondsUntilWornOut));
        if (losing) Confirm(t);
        if (now < t.QuietUntil || trend < -0.2f) losing = false; // on its way back
        bool wearing = n.SecondsUntilWornOut <= 30f;
        float full = trend > 0.1f && n.CurrentQueueCount >= level * 0.3f && !FedByQueuesOnly(n)
            ? Mathf.Max(0f, level - n.CurrentQueueCount) / trend : float.PositiveInfinity;

        WarningKind kind = WarningKind.Overload;
        string message = null;
        float eventIn = 0f;
        float need = Mathf.Max(load, losing ? 1.05f : 0f);
        if (wearing)
        {
            eventIn = n.SecondsUntilWornOut;
            message = $"offline in {eventIn:F0}s";
        }
        else if (losing) message = "is overloaded";
        else if (full <= QueueHorizon)
        {
            eventIn = full;
            message = $"full in {Mathf.Max(1f, eventIn):F0}s";
        }

        t.HotTicks = message != null ? t.HotTicks + 1 : 0;
        int wait = full < 5f || losing ? 1 : TicksToWarn; // no time to lose
        if (message != null && t.HotTicks < wait && (w == null || w.Kind != WarningKind.Overload)) message = null;

        if (message == null && FindGrowth(n, load, level, out string cause, out float growthIn, out float needed))
        {
            kind = WarningKind.Growth;
            eventIn = growthIn;
            need = needed;
            message = $"too slow for {cause} in {growthIn:F0}s";
        }

        if (message == null)
        {
            if (w == null) return;
            bool passed = w.Kind == WarningKind.Growth && now >= w.EventAt; // its wave is here: the queue tells the rest
            if (passed || now - t.LastSeenAt > CalmSeconds) _current.Remove(w);
            return;
        }

        if (w == null)
        {
            _current.Add(w = new EarlyWarning { Node = n });
            if (!losing && !(t.IsPredicted && now <= t.PredictedUntil))
            {
                t.IsPredicted = true;
                NetworkTelemetry.Instance.OverloadsPredicted++;
                Debug.Log($"[WARNING] {n.NodeName} {message} (load {load * 100f:F0}%).");
            }
        }
        // "Too slow for wave 3" is about the whole wave, not just its start.
        float valid = kind == WarningKind.Growth ? Mathf.Max(FollowUpSeconds, WaveManager.Instance.WaveDurationSeconds) : FollowUpSeconds;
        if (!losing) t.PredictedUntil = now + eventIn + valid;
        t.LastSeenAt = now;
        w.Kind = kind;
        w.Subject = n.NodeName;
        w.Message = message;
        w.EventAt = now + eventIn;
        w.IsHappening = losing || wearing;
        ChooseFix(w, n, need, wearing);
    }

    /// <summary>The overload is here. Counts once for every prediction.</summary>
    private static void Confirm(Track t)
    {
        if (t.IsPredicted && IncidentManager.Now <= t.PredictedUntil) NetworkTelemetry.Instance.PredictionsCameTrue++;
        t.IsPredicted = false;
    }

    private static bool FedByQueuesOnly(BaseNode node)
    {
        bool any = false;
        foreach (BaseNode up in BaseNode.AllNodes)
        {
            if (up == null || !up.OutputNodes.Contains(node)) continue;
            if (!(up is MessageQueueNode)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Whether traffic that is already announced is more than the node can take.</summary>
    private bool FindGrowth(BaseNode n, float load, float level, out string cause, out float seconds, out float need)
    {
        cause = "";
        seconds = need = 0f;
        if (n.IsBuffer || load <= 0f || load > 1.5f || _trafficSeconds < LoadSeconds) return false;

        IncidentManager im = IncidentManager.Instance;
        bool eventRunning = false;
        if (im != null)
        {
            foreach (Incident i in im.Open)
            {
                if (!i.IsTrafficEvent) continue;
                if (i.IsActive)
                {
                    eventRunning = true; // the load of this moment says nothing about the next wave
                    continue;
                }
                bool ddos = i.Type == IncidentType.DdosBurst;
                if (ddos && !FacesTheInternet(n)) continue; // most of it is stopped at the entrance
                float extra = load * im.GetMultiplier(i) - 1f;
                float room = level - n.CurrentQueueCount;
                if (extra * n.EffectiveProcessingRate * im.GetEventSeconds(i.Type) <= room) continue; // the queue can take it
                cause = ddos ? "the DDoS" : "the spike";
                seconds = Mathf.Max(0f, i.PhaseEndsAt - IncidentManager.Now);
                need = 1f + extra;
                return true;
            }
        }
        if (eventRunning) return false;

        WaveManager wm = WaveManager.Instance;
        float growth = wm.NextWaveGrowth;
        seconds = wm.WaveDurationSeconds - wm.WaveTimer;
        need = load * growth;
        cause = SandboxRules.Active ? "more traffic" : $"wave {wm.CurrentWave + 1}";
        return growth > 1.001f && seconds <= WaveHorizon && need > 1.05f;
    }

    private static bool FacesTheInternet(BaseNode node)
    {
        foreach (BaseNode up in BaseNode.AllNodes)
            if (up is TrafficGeneratorNode && up.OutputNodes.Contains(node)) return true;
        return false;
    }

    // ─── Advice ──────────────────────────────────────

    /// <summary>The cheapest thing that solves it: repair, then upgrade, then a second one.</summary>
    private static void ChooseFix(EarlyWarning w, BaseNode n, float need, bool wearing)
    {
        if (n.NeedsRepair && (wearing || n.IsSlowedByDamage))
        {
            w.Fix = WarningFix.Repair;
            w.FixCost = n.RepairCost;
            w.Advice = wearing ? "Repair it, then add capacity" : "Damage slows it down";
        }
        else if (n.IsBuffer)
        {
            w.Fix = WarningFix.Show;
            w.FixCost = 0f;
            w.Advice = "The services behind it are too slow";
        }
        else if (n.CanUpgrade && need <= BaseNode.UpgradeSpeedFactor)
        {
            w.Fix = WarningFix.Upgrade;
            w.FixCost = n.UpgradeCost;
            w.Advice = $"Upgrade: {n.ProcessingRatePerSecond:0.#}/s to {n.ProcessingRatePerSecond * BaseNode.UpgradeSpeedFactor:0.#}/s";
        }
        else
        {
            int service = NodePlacementManager.GetServiceIndex(n);
            w.Fix = WarningFix.AddService;
            w.FixCost = NodePlacementManager.Instance != null ? NodePlacementManager.Instance.GetCostForIndex(service) : 0f;
            w.Advice = "Add a second one, connect it too";
        }
    }

    // ─── Money and reputation ────────────────────────

    private const int IncomeSeconds = 30;      // the current income is measured over this long ...
    private const int FeeSeconds = 60;         // ... and usage fees and attacks over this long
    private const float FirstForecastSeconds = 20f;
    private const float AlmostGoneSeconds = 10f;

    private void PredictMoney()
    {
        NetworkTelemetry t = NetworkTelemetry.Instance;
        EarlyWarning w = FindKind(WarningKind.Money);
        float left = float.PositiveInfinity;
        bool inDebt = false;
        if (!t.IsSandbox && _trafficSeconds >= FirstForecastSeconds)
        {
            t.GetRecentRates(Mathf.Min(IncomeSeconds, Mathf.FloorToInt(_trafficSeconds)), out float revenue, out _);
            // Breaches are rare but expensive: over a short time, a single one would look like a trend.
            // So this is always the full time, also when the traffic hasn't run that long.
            t.GetRecentRates(FeeSeconds, out _, out float fees);
            float lossPerSecond = (t.UpkeepPerMinute + fees - revenue) / 60f;
            float room = t.Budget > 0f ? t.Budget : t.Budget - t.BankruptcyThreshold;
            if (lossPerSecond > 0.01f)
            {
                left = room / lossPerSecond;
                inDebt = t.Budget <= 0f;
            }
        }
        if (left > MoneyHorizon && !inDebt)
        {
            if (w != null) _current.Remove(w);
            return;
        }

        if (w == null) _current.Add(w = new EarlyWarning { Kind = WarningKind.Money, Subject = "Money" });
        w.EventAt = IncidentManager.Now + left;
        w.IsHappening = inDebt;
        w.Message = inDebt ? (left < 300f ? $"in debt, bankrupt in {TimeChart.Clock(left)}" : "in debt") : MoneyLeftText(left);

        BaseNode idle = FindIdle();
        w.Node = idle;
        w.Fix = idle != null ? WarningFix.Show : WarningFix.Details;
        w.Advice = idle != null ? $"{idle.NodeName} is idle: ${idle.GetCurrentUpkeepPerMinute():0}/min" : "Costs are higher than income";
    }

    /// <summary>
    /// Income and attacks come at random, so about one forecast in five is far off. The text doesn't
    /// pretend to know the second.
    /// </summary>
    private static string MoneyLeftText(float seconds) =>
        seconds < AlmostGoneSeconds ? "almost gone" : $"runs out in about {Mathf.RoundToInt(seconds / 5f) * 5}s";

    /// <summary>The service that costs the most without having anything to do, or null.</summary>
    private static BaseNode FindIdle()
    {
        BaseNode best = null;
        foreach (BaseNode n in BaseNode.AllNodes)
        {
            if (n == null || n.IsBuffer || n.IsIsolated || n.HasRecentTraffic || n.GetCurrentUpkeepPerMinute() <= 0f) continue;
            if (best == null || n.GetCurrentUpkeepPerMinute() > best.GetCurrentUpkeepPerMinute()) best = n;
        }
        return best;
    }

    private void PredictReputation()
    {
        NetworkTelemetry t = NetworkTelemetry.Instance;
        EarlyWarning w = FindKind(WarningKind.Reputation);
        _reputation.Enqueue((t.Reputation, t.TotalBreaches));
        while (_reputation.Count > TrendTicks) _reputation.Dequeue();

        var oldest = _reputation.Peek();
        float lossPerSecond = _reputation.Count < TrendTicks ? 0f
            : (oldest.reputation - t.Reputation) / ((_reputation.Count - 1) * TickSeconds);
        float left = lossPerSecond > 0.2f ? t.Reputation / lossPerSecond : float.PositiveInfinity;
        if (t.IsSandbox || left > ReputationHorizon)
        {
            if (w != null) _current.Remove(w);
            return;
        }

        if (w == null) _current.Add(w = new EarlyWarning { Kind = WarningKind.Reputation, Subject = "Reputation" });
        w.EventAt = IncidentManager.Now + left;
        w.IsHappening = t.Reputation < 25f;
        w.Message = $"gone in {left:F0}s";
        w.Fix = WarningFix.Details;
        w.Advice = t.TotalBreaches > oldest.breaches ? "Attacks are getting in" : "Too many requests are lost";
    }

    private EarlyWarning FindKind(WarningKind kind)
    {
        foreach (EarlyWarning w in _current) if (w.Kind == kind) return w;
        return null;
    }
}

using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Turns the incident history into an after-action report: what failed, how long it took to
/// notice and fix, and what to change in the design. Text only; HUDManager shows it.
/// </summary>
public static class IncidentReport
{
    public const int MaxTimelineRows = 8;
    private const int MaxFindings = 4;
    private const int DeadLetterQueueIndex = 14; // dock index

    /// <summary>Average seconds from the start of an outage to the player noticing it, or -1.</summary>
    public static float MeanTimeToNotice(IReadOnlyList<Incident> history)
    {
        float sum = 0f;
        int n = 0;
        foreach (var i in history)
        {
            if (i.IsTrafficEvent || !i.HasStarted || i.NoticedAt < 0f) continue;
            sum += Mathf.Max(0f, i.NoticedAt - i.StartedAt); // noticed during the warning = 0
            n++;
        }
        return n > 0 ? sum / n : -1f;
    }

    /// <summary>Average seconds from the start of an outage to recovery, or -1.</summary>
    public static float MeanTimeToFix(IReadOnlyList<Incident> history)
    {
        float sum = 0f;
        int n = 0;
        foreach (var i in history)
        {
            if (i.IsTrafficEvent || !i.HasStarted || i.ResolvedAt < 0f || i.Outcome == IncidentOutcome.TargetRemoved) continue;
            sum += i.ResolvedAt - i.StartedAt;
            n++;
        }
        return n > 0 ? sum / n : -1f;
    }

    private static string Seconds(float s) => s < 0f ? "—" : $"{s:F0}s";
    private static string Clock(float s) => $"{Mathf.FloorToInt(s / 60f):00}:{Mathf.FloorToInt(s % 60f):00}";

    // ─── Summary ─────────────────────────────────────

    public static string BuildSummary(IncidentManager im)
    {
        int prevented = 0, fixedCount = 0, auto = 0;
        foreach (var i in im.History)
        {
            if (i.Outcome == IncidentOutcome.Prevented) prevented++;
            else if (i.Outcome == IncidentOutcome.FixedByPlayer) fixedCount++;
            else if (i.Outcome == IncidentOutcome.AutoRecovered) auto++;
        }

        string m = UIFactory.HexMuted, g = UIFactory.HexGood, w = UIFactory.HexWarn;
        return $"<color={m}>Incidents</color> <b>{im.History.Count}</b>     " +
               $"<color={m}>Prevented</color> <color={g}><b>{prevented}</b></color>     " +
               $"<color={m}>Fixed by you</color> <b>{fixedCount}</b>     " +
               $"<color={m}>Recovered alone</color> <color={(auto > 0 ? w : UIFactory.HexText)}><b>{auto}</b></color>\n" +
               $"<color={m}>Average time to notice</color> <b>{Seconds(MeanTimeToNotice(im.History))}</b>     " +
               $"<color={m}>Average time to fix</color> <b>{Seconds(MeanTimeToFix(im.History))}</b>";
    }

    // ─── Timeline ────────────────────────────────────

    public static string BuildTimeline(IncidentManager im)
    {
        int first = Mathf.Max(0, im.History.Count - MaxTimelineRows);
        var sb = new StringBuilder(1024);
        string d = UIFactory.HexDim;
        sb.Append($"<color={d}><size=85%>TIME<pos=9%>WHAT FAILED<pos=52%>NOTICED<pos=64%>DURATION<pos=78%>LOST<pos=86%>RESULT</size></color>");

        for (int k = first; k < im.History.Count; k++)
        {
            Incident i = im.History[k];
            im.CaptureDamage(i);

            string notice = !i.HasStarted || i.IsTrafficEvent ? "—"
                          : i.NoticedAt < 0f ? $"<color={UIFactory.HexWarn}>never</color>"
                          : Seconds(Mathf.Max(0f, i.NoticedAt - i.StartedAt));
            string duration = !i.HasStarted ? "—" : Seconds((i.IsOpen ? IncidentManager.Now : i.ResolvedAt) - i.StartedAt);
            string lost = !i.HasStarted ? "—" : i.Dropped > 0 ? $"<color=#FB923C>{i.Dropped}</color>" : "0";

            string title = IncidentManager.GetTitle(i.Type);
            if (i.Type == IncidentType.MemoryLeak && i.CausedOutage) title = "Leak, then outage";
            if (i.Type == IncidentType.Ransomware && i.CausedOutage) title = "Ransomware, locked";
            if (i.IsHardwareFault) title = "Hardware failure";
            string target = i.IsTrafficEvent ? "" : $"  <color={UIFactory.HexMuted}>{i.TargetName}{(i.SpreadFrom.Length > 0 ? $" (from {i.SpreadFrom})" : "")}</color>";

            sb.Append($"\n<color={d}>{Clock(i.WarnedAt)}</color><pos=9%><b>{title}</b>{target}<pos=52%>{notice}<pos=64%>{duration}<pos=78%>{lost}<pos=86%>{OutcomeText(i)}");
        }

        if (first > 0) sb.Append($"\n<color={d}><size=85%>+ {first} earlier</size></color>");
        return sb.ToString();
    }

    private static string OutcomeText(Incident i)
    {
        if (i.IsOpen) return i.IsActive ? $"<color={UIFactory.HexBad}>ongoing</color>" : $"<color={UIFactory.HexWarn}>warning</color>";
        return i.Outcome switch
        {
            IncidentOutcome.Prevented => $"<color={UIFactory.HexGood}>prevented</color>",
            IncidentOutcome.FixedByPlayer => $"<color={UIFactory.HexGood}>fixed</color>",
            IncidentOutcome.AutoRecovered => $"<color={UIFactory.HexWarn}>by itself</color>",
            IncidentOutcome.Weathered when i.Type == IncidentType.DdosBurst && i.Breaches > 0 =>
                $"<color={UIFactory.HexBad}>{i.Breaches} breach{(i.Breaches == 1 ? "" : "es")}</color>",
            IncidentOutcome.Weathered => $"<color={UIFactory.HexMuted}>passed</color>",
            _ => $"<color={UIFactory.HexDim}>removed</color>"
        };
    }

    // ─── Findings ────────────────────────────────────

    /// <summary>Names the attack type that got in most often and what is missing against it.</summary>
    private static void AddAttackFinding(List<(float weight, string text)> findings, bool floodsCovered)
    {
        if (NetworkTelemetry.Instance == null) return;
        int[] breached = NetworkTelemetry.Instance.AttacksBreached;
        int worst = -1;
        for (int i = 0; i < breached.Length; i++)
        {
            if (floodsCovered && i == (int)AttackType.Flood) continue; // the DDoS finding has them
            if (breached[i] >= 2 && (worst < 0 || breached[i] > breached[worst])) worst = i;
        }
        if (worst < 0) return;

        var type = (AttackType)worst;
        bool wantsFirewall = type != AttackType.Passwords, wantsIdentity = type == AttackType.Passwords || type == AttackType.Malware;
        string fix = wantsFirewall && !HasNode<FirewallNode>() ? "Add a Firewall."
                   : wantsIdentity && !HasNode<AuthNode>() ? "Add an Identity Provider: a Firewall alone misses too many of them."
                   : "Make sure every path from the internet passes both the Firewall and the Identity Provider.";
        findings.Add((14f + breached[worst] * 4f, $"<b>{AttackTypeInfo.GetName(type)}</b> got in {breached[worst]} times. {fix}"));
    }

    /// <summary>Up to four concrete design changes, worst problem first.</summary>
    public static string BuildFindings(IncidentManager im)
    {
        var findings = new List<(float weight, string text)>();
        var overloads = new Dictionary<string, int>();
        var singles = new Dictionary<string, int>();
        int spikeDrops = 0, ddosBreaches = 0, leakOutages = 0, outageDrops = 0, ransomSpread = 0, ransomLocked = 0;

        foreach (var i in im.History)
        {
            if (!i.HasStarted) continue;
            im.CaptureDamage(i);

            if (i.Type == IncidentType.TrafficSpike) { spikeDrops += i.Dropped; continue; }
            if (i.Type == IncidentType.DdosBurst) { ddosBreaches += i.Breaches; continue; }

            outageDrops += i.Dropped;
            if (i.Type == IncidentType.Ransomware)
            {
                if (i.SpreadFrom.Length > 0) ransomSpread++;
                if (i.CausedOutage) ransomLocked++;
                continue; // a second path doesn't help against it
            }
            // A leak the player restarted in time never interrupted the route.
            bool interrupted = i.Type == IncidentType.CableCut || i.CausedOutage;
            if (interrupted && i.WasOnlyRoute) Add(singles, i.TargetName, i.Dropped);
            if (i.Type == IncidentType.NodeFailure && !i.IsHardwareFault) Add(overloads, i.TargetName, i.Dropped);
            if (i.Type == IncidentType.MemoryLeak && i.CausedOutage) leakOutages++;
        }

        foreach (var kv in singles)
            findings.Add((20f + kv.Value, $"<b>{kv.Key}</b> was the only route for its traffic, so losing it stopped everything behind it. Build a second path in parallel."));
        foreach (var kv in overloads)
            findings.Add((15f + kv.Value, $"<b>{kv.Key}</b> failed from overload. Upgrade it, share its work with a second one, or put a Message Queue in front."));
        if (ddosBreaches > 0)
            findings.Add((18f + ddosBreaches * 5f, HasNode<AuthNode>()
                ? $"{ddosBreaches} attacks got through during DDoS bursts. Make sure every path from the internet passes both the Firewall and the Identity Provider."
                : $"{ddosBreaches} attacks got through during DDoS bursts. Add an Identity Provider behind the Firewall as a second check."));
        AddAttackFinding(findings, ddosBreaches > 0);
        if (ransomSpread + ransomLocked > 0)
        {
            string harm = ransomSpread > 0 ? $"<b>Ransomware</b> spread to {ransomSpread} more service{(ransomSpread == 1 ? "" : "s")}" : "<b>Ransomware</b> had time to do harm";
            if (ransomLocked > 0) harm += $" and locked {ransomLocked}";
            findings.Add((25f + ransomSpread * 4f + ransomLocked * 8f, $"{harm}. Isolate the first one at once ({GameKeys.Label(GameAction.Isolate)}), then clean it. It can't get past a Firewall: put one between your servers and your data."));
        }
        if (spikeDrops > 5)
            findings.Add((10f + spikeDrops, HasNode<MessageQueueNode>()
                ? $"{spikeDrops} requests were dropped during traffic spikes. Upgrade the node whose bar turned red, or add workers behind your Message Queue so it drains faster."
                : $"{spikeDrops} requests were dropped during traffic spikes. A Message Queue in front of your servers would absorb them."));
        if (leakOutages > 0)
            findings.Add((12f + leakOutages * 4f, "A memory leak was left until the node went offline. Restart a leaking node as soon as the warning appears: it is cheaper and nothing is lost."));
        bool dlqAvailable = CampaignManager.Instance == null || CampaignManager.Instance.IsNodeAllowed(DeadLetterQueueIndex);
        if (outageDrops > 10 && dlqAvailable && !HasNode<DeadLetterQueueNode>())
            findings.Add((8f + Mathf.Min(30f, outageDrops * 0.5f), "Requests with nowhere to go were lost during outages. A Dead-Letter Queue would catch them and retry later."));
        float notice = MeanTimeToNotice(im.History);
        if (notice > 8f)
            findings.Add((9f + notice, $"It took {notice:F0}s on average to notice an outage. Watch the incident list (left): clicking an entry jumps straight to the problem."));

        if (findings.Count == 0)
        {
            return im.History.Count == 0
                ? $"<color={UIFactory.HexMuted}>Nothing has gone wrong yet.</color>"
                : $"<color={UIFactory.HexGood}>√</color>  No design weaknesses found: the network absorbed every incident.";
        }

        findings.Sort((a, b) => b.weight.CompareTo(a.weight));
        var sb = new StringBuilder();
        for (int k = 0; k < findings.Count && k < MaxFindings; k++)
        {
            if (k > 0) sb.Append('\n');
            sb.Append($"<color={UIFactory.HexWarn}><b>{k + 1}</b></color>  {findings[k].text}");
        }
        return sb.ToString();
    }

    private static void Add(Dictionary<string, int> map, string key, int amount)
    {
        map.TryGetValue(key, out int current);
        map[key] = current + amount;
    }

    private static bool HasNode<T>() where T : BaseNode
    {
        foreach (var n in BaseNode.AllNodes) if (n is T) return true;
        return false;
    }
}

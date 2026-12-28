using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The finances and metrics panel: where the money comes from and goes, how the network performed over the
/// whole game, and what every service does for its upkeep. It shows the moment it was opened.
/// </summary>
public class MetricsView : MonoBehaviour
{
    public enum Tab { Finances, Performance, Services }

    private const float ContentWidth = 1208f, ContentHeight = 640f, Gap = 12f;
    private const float SmoothSeconds = 10f; // single seconds with few requests would make the lines jump
    private const int RowsPerPage = 12;

    private static readonly Color Selected = UIFactory.ButtonSelected;
    private static readonly Color Neutral = new Color(0.12f, 0.16f, 0.26f);
    private static readonly Color PanelColor = new Color(0.020f, 0.032f, 0.065f, 0.95f);

    // Two line colours that stay apart with every kind of colour blindness.
    private static readonly Color MainLine = new Color(0.169f, 0.639f, 0.859f); // #2BA3DB
    private static readonly Color CostLine = new Color(0.816f, 0.545f, 0.110f); // #D08B1C

    private RectTransform _content;
    private readonly List<Button> _tabs = new List<Button>();
    private readonly List<TimeChart> _charts = new List<TimeChart>();
    private Tab _tab = Tab.Finances;
    private int _page;
    private Action<BaseNode> _onLocate;

    private static NetworkTelemetry T => NetworkTelemetry.Instance;

    /// <summary>Fills a window (a vertical layout) with the panel.</summary>
    /// <param name="onLocate">Called when the player clicks a service in the list.</param>
    public static MetricsView Create(RectTransform card, Action onClose, Action<BaseNode> onLocate)
    {
        MetricsView view = card.gameObject.AddComponent<MetricsView>();
        view._onLocate = onLocate;
        view.Build(card, onClose);
        return view;
    }

    private void Build(RectTransform card, Action onClose)
    {
        UIFactory.CreateText(card, "Title", "<b>FINANCES & METRICS</b>", 30f, TextAlignmentOptions.Center);
        RectTransform tabs = UIFactory.CreateRow(card, "Tabs", 48f, 10f);
        foreach (Tab tab in Enum.GetValues(typeof(Tab)))
        {
            Tab t = tab;
            Button b = UIFactory.CreateButton(tabs, "MetricsTab_" + tab, tab.ToString().ToUpperInvariant(), Neutral, () => Show(t), 17f);
            UIFactory.EqualColumn(b);
            _tabs.Add(b);
        }

        _content = UIFactory.CreateRect("Content", card);
        _content.gameObject.AddComponent<LayoutElement>().preferredHeight = ContentHeight;

        RectTransform footer = UIFactory.CreateRow(card, "Footer", 48f, 0f);
        footer.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        Button close = UIFactory.CreateButton(footer, "Close", "CLOSE", UIFactory.ButtonPrimary, () => onClose?.Invoke(), 17f);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 260f;
    }

    public void Show() => Show(_tab);

    public void Show(Tab tab)
    {
        if (tab != _tab) _page = 0;
        _tab = tab;
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].image.color = i == (int)tab ? Selected : Neutral;
        UIFactory.Clear(_content);
        _charts.Clear();
        if (T == null) return;

        switch (tab)
        {
            case Tab.Finances: BuildFinances(); break;
            case Tab.Performance: BuildPerformance(); break;
            case Tab.Services: BuildServices(); break;
        }
    }

    // ─── Finances ────────────────────────────────────

    private void BuildFinances()
    {
        const float tileHeight = 88f, chartHeight = 256f;
        float net = T.NetIncomePerMinute;
        string last, lastNote;
        if (T.HasUnlimitedMoney) (last, lastNote) = ("∞", "unlimited in this sandbox");
        else if (net >= 0f) (last, lastNote) = ("Growing", "income covers the costs");
        else if (T.Budget <= 0f) (last, lastNote) = ("In debt", "nothing left to build with");
        else (last, lastNote) = (TimeChart.Clock(Mathf.Min(T.Budget / -net * 60f, 5999f)), "until the money is gone");

        var tiles = new (string label, string value, string note, string hex)[]
        {
            ("Money", T.HasUnlimitedMoney ? "∞" : Money(T.Budget), "right now", T.Budget < 0f ? UIFactory.HexBad : UIFactory.HexText),
            ("Income", Money(T.RevenuePerMinute), "in the last minute", UIFactory.HexText),
            ("Running costs", Money(T.RunningCostPerMinute), "in the last minute", UIFactory.HexText),
            ("Profit", (net > 0f ? "+" : "") + Money(net), "in the last minute", net >= 0f ? UIFactory.HexGood : UIFactory.HexBad),
            ("Money lasts", last, lastNote, net >= 0f || T.HasUnlimitedMoney ? UIFactory.HexText : UIFactory.HexWarn)
        };
        float w = (ContentWidth - Gap * (tiles.Length - 1)) / tiles.Length;
        for (int i = 0; i < tiles.Length; i++)
        {
            RectTransform tile = Panel("Tile_" + tiles[i].label, i * (w + Gap), 0f, w, tileHeight);
            TextMeshProUGUI t = UIFactory.CreateText(tile, "Text",
                $"<size=15><color={UIFactory.HexMuted}>{tiles[i].label}</color></size>\n<color={tiles[i].hex}><b>{tiles[i].value}</b></color>\n<size=13><color={UIFactory.HexMuted}>{tiles[i].note}</color></size>",
                25f, TextAlignmentOptions.MidlineLeft);
            t.lineSpacing = -6f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Fill(t.rectTransform, 16f, 0f, 8f, 0f);
        }

        float half = (ContentWidth - Gap) / 2f, top = tileHeight + Gap;
        if (HasHistory)
        {
            float[] money = Values(1f, s => s.Budget);
            money[money.Length - 1] = T.Budget; // the last sample can be a second old
            AddChart(0f, top, half, chartHeight, new ChartData
            {
                Title = "Money",
                Format = Money,
                Series = { new ChartSeries { Name = "Money", Color = MainLine, Values = money } }
            });
            AddChart(half + Gap, top, half, chartHeight, new ChartData
            {
                Title = "Per minute",
                Format = Money,
                Series =
                {
                    new ChartSeries { Name = "Income", Color = MainLine, Values = Values(SmoothSeconds, s => s.Earned / s.Seconds * 60f) },
                    new ChartSeries { Name = "Running costs", Color = CostLine, Values = Values(SmoothSeconds, s => s.RunningCost / s.Seconds * 60f) }
                }
            });
        }
        else NoHistory(top, chartHeight);

        top += chartHeight + Gap;
        float listHeight = ContentHeight - top - 30f;
        List<(string, float)> income = Income(), costs = CostList();
        float largest = 1f;
        foreach (var (_, amount) in income) largest = Mathf.Max(largest, amount);
        foreach (var (_, amount) in costs) largest = Mathf.Max(largest, amount);
        Bars("Income", $"Where it came from: <b>{Money(Sum(income))}</b>", 0f, top, half, listHeight, income, largest, MainLine);
        Bars("Costs", $"Where it went: <b>{Money(Sum(costs))}</b>", half + Gap, top, half, listHeight, costs, largest, CostLine);

        string note = T.IsSandbox ? "Both lists use the same scale."
            : $"Started with {Money(T.Budget - Sum(income) + Sum(costs))}, earned {Money(Sum(income))}, spent {Money(Sum(costs))}: that leaves {Money(T.Budget)}.";
        Note(note);
    }

    private static List<(string, float)> Income()
    {
        var list = new List<(string, float)>();
        float known = 0f;
        foreach (RequestType type in RequestTypeInfo.All)
        {
            float amount = T.IncomeByType[(int)type];
            known += amount;
            if (amount > 0.005f) list.Add(($"{RequestTypeInfo.GetTag(type)}  {type} requests", amount));
        }
        if (T.SalesIncome > 0.005f) list.Add(("Sold services", T.SalesIncome));
        // Saved games from before the ledger only know the total.
        if (T.TotalRevenueEarned - known > 1f) list.Add(("Not itemised", T.TotalRevenueEarned - known));
        return list;
    }

    private static List<(string, float)> CostList()
    {
        var list = new List<(string, float)>();
        foreach (CostType type in Enum.GetValues(typeof(CostType)))
            if (T.Costs[(int)type] > 0.005f) list.Add((CostName(type), T.Costs[(int)type]));
        return list;
    }

    private static string CostName(CostType type) => type switch
    {
        CostType.Building => "New services",
        CostType.UsageFees => "Usage fees",
        CostType.AutoScaling => "Auto-scaling",
        CostType.Attacks => "Attacks that got in",
        _ => type.ToString()
    };

    private static float Sum(List<(string, float amount)> list)
    {
        float sum = 0f;
        foreach (var (_, amount) in list) sum += amount;
        return sum;
    }

    private void Bars(string name, string title, float x, float top, float width, float height, List<(string label, float amount)> rows, float largest, Color color)
    {
        const float labelWidth = 178f, valueWidth = 92f, rowHeight = 25f;
        RectTransform panel = Panel(name, x, top, width, height);
        TextMeshProUGUI head = UIFactory.CreateText(panel, "Title", title, 15f, TextAlignmentOptions.MidlineLeft);
        UIFactory.Place(head.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(-32f, 28f));

        for (int i = 0; i < rows.Count; i++)
        {
            RectTransform row = UIFactory.CreateRect("Bar_" + i, panel);
            UIFactory.Place(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -38f - i * rowHeight), new Vector2(-32f, rowHeight));
            TextMeshProUGUI label = UIFactory.CreateText(row, "Label", rows[i].label, 15f, TextAlignmentOptions.MidlineLeft);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(label.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(labelWidth, 0f));

            float room = width - 32f - labelWidth - valueWidth;
            float length = Mathf.Max(2f, room * rows[i].amount / largest);
            Image bar = UIFactory.CreatePanel(row, "Bar", color, length > 8f, false);
            if (length > 8f) bar.sprite = UIFactory.RoundedSmallSprite;
            UIFactory.Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(labelWidth, 0f), new Vector2(length, 13f));

            TextMeshProUGUI value = UIFactory.CreateText(row, "Value", $"<b>{Money(rows[i].amount)}</b>", 15f, TextAlignmentOptions.MidlineLeft);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(value.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(labelWidth + length + 8f, 0f), new Vector2(valueWidth - 8f, 0f));
        }
        if (rows.Count > 0) return;
        TextMeshProUGUI empty = UIFactory.CreateText(panel, "Empty", "Nothing yet", 15f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        UIFactory.Fill(empty.rectTransform);
    }

    // ─── Performance ─────────────────────────────────

    private void BuildPerformance()
    {
        if (!HasHistory)
        {
            NoHistory(0f, ContentHeight);
            return;
        }

        float w = (ContentWidth - Gap) / 2f, h = (ContentHeight - Gap - 54f) / 2f;
        AddChart(0f, 0f, w, h, new ChartData
        {
            Title = "Requests per second",
            Format = v => v.ToString("0.##"),
            Series =
            {
                new ChartSeries { Name = "Served", Color = MainLine, Values = Values(SmoothSeconds, s => s.Served / s.Seconds) },
                new ChartSeries { Name = "Lost", Color = UIFactory.Rose, Values = Values(SmoothSeconds, s => s.Lost / s.Seconds) }
            }
        });

        CampaignManager cm = CampaignManager.Instance;
        float target = cm != null && cm.IsCampaign ? cm.CurrentLevel.TargetGoodputPercentage : 80f;
        float goodput = 100f; // stays where it was while nothing arrives
        AddChart(w + Gap, 0f, w, h, new ChartData
        {
            Title = "Goodput",
            Format = v => $"{v:0}%",
            FixedMax = 100f,
            Target = (target, $"Target {target:0}%"),
            Series =
            {
                new ChartSeries { Name = "Goodput", Color = MainLine, Values = Values(SmoothSeconds, s => goodput = s.Served + s.Lost > 0 ? 100f * s.Served / (s.Served + s.Lost) : goodput) }
            }
        });

        float response = 0f;
        AddChart(0f, h + Gap, w, h, new ChartData
        {
            Title = "Response time",
            Format = v => $"{v:0.0#} s",
            Series =
            {
                new ChartSeries { Name = "Response time", Color = MainLine, Values = Values(SmoothSeconds, s => response = s.Served > 0 ? s.ResponseSum / s.Served : response) }
            }
        });
        AddChart(w + Gap, h + Gap, w, h, new ChartData
        {
            Title = "Reputation",
            Format = v => $"{v:0}%",
            FixedMax = 100f,
            Series = { new ChartSeries { Name = "Reputation", Color = MainLine, Values = Values(1f, s => s.Reputation) } }
        });

        string warnings = T.OverloadsPredicted > 0
            ? $"Early warnings: {T.OverloadsPredicted} overload{(T.OverloadsPredicted == 1 ? "" : "s")} predicted, {T.PredictionsCameTrue} happened.{(T.PredictionsCameTrue < T.OverloadsPredicted ? " The rest passed or was prevented, by you or by auto-scaling." : "")}"
            : "Early warnings: no overload was predicted.";
        Note($"{warnings}\n<color={UIFactory.HexMuted}>Point at a chart to see the values of a moment. The first three are averages over {SmoothSeconds:0} seconds.{(HasShades ? " Red background: an incident was active." : "")}</color>", 48f);
    }

    // ─── Charts ──────────────────────────────────────

    private static bool HasHistory => T.Metrics.Samples.Count >= 5;
    private static bool HasShades => IncidentManager.Instance != null && IncidentTimes().Count > 0;

    private static float[] Values(float window, Func<MetricSample, float> get)
    {
        MetricsHistory m = T.Metrics;
        var values = new float[m.Samples.Count];
        for (int i = 0; i < values.Length; i++) values[i] = get(m.Window(i, window));
        return values;
    }

    private static List<(float, float)> IncidentTimes()
    {
        var list = new List<(float, float)>();
        float start = T.Metrics.Samples[0].Time;
        if (IncidentManager.Instance == null) return list;
        foreach (Incident i in IncidentManager.Instance.History)
        {
            float end = i.IsOpen ? IncidentManager.Now : i.ResolvedAt;
            if (i.HasStarted && end > start) list.Add((Mathf.Max(i.StartedAt, start), end));
        }
        list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        for (int i = list.Count - 1; i > 0; i--) // overlapping ones would look darker
        {
            if (list[i].Item1 > list[i - 1].Item2) continue;
            list[i - 1] = (list[i - 1].Item1, Mathf.Max(list[i - 1].Item2, list[i].Item2));
            list.RemoveAt(i);
        }
        return list;
    }

    private static List<(float, string)> WaveMarks()
    {
        var marks = new List<(float, string)>();
        CampaignManager cm = CampaignManager.Instance;
        if (cm != null && cm.CurrentMode != GameMode.Survival) return marks;
        IReadOnlyList<MetricSample> samples = T.Metrics.Samples;
        for (int i = 1; i < samples.Count; i++)
            if (samples[i].Wave != samples[i - 1].Wave) marks.Add((samples[i].Time, "W" + samples[i].Wave));
        return marks;
    }

    private void AddChart(float x, float top, float width, float height, ChartData data)
    {
        IReadOnlyList<MetricSample> samples = T.Metrics.Samples;
        data.Times = new float[samples.Count];
        for (int i = 0; i < samples.Count; i++) data.Times[i] = samples[i].Time;
        data.Shades = IncidentTimes();
        data.Marks = WaveMarks();

        TimeChart chart = TimeChart.Create(Panel("Chart_" + data.Title, x, top, width, height), data, new Vector2(width, height));
        chart.Hovered = index =>
        {
            foreach (TimeChart c in _charts) c.SetCursor(index); // the same moment in every chart
        };
        _charts.Add(chart);
    }

    private void NoHistory(float top, float height)
    {
        TextMeshProUGUI t = UIFactory.CreateText(Panel("NoHistory", 0f, top, ContentWidth, height), "Text",
            "The charts start with the traffic. Come back a few seconds after START.", 17f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        UIFactory.Fill(t.rectTransform);
    }

    // ─── Services ────────────────────────────────────

    private static readonly float[] Columns = { 0f, 0.27f, 0.47f, 0.57f, 0.68f, 0.79f, 1f };

    private void BuildServices()
    {
        var nodes = new List<BaseNode>();
        float upkeep = 0f;
        foreach (BaseNode n in BaseNode.AllNodes)
        {
            if (n == null || n is TrafficGeneratorNode) continue;
            nodes.Add(n);
            upkeep += n.GetCurrentUpkeepPerMinute();
        }
        if (nodes.Count == 0)
        {
            TextMeshProUGUI none = UIFactory.CreateText(_content, "Empty", "You haven't built any services yet.", 17f, TextAlignmentOptions.Center, UIFactory.TextMuted);
            UIFactory.Fill(none.rectTransform);
            return;
        }
        EarlyWarnings ew = EarlyWarnings.Instance;
        float Load(BaseNode n) => ew != null && !n.IsFailed ? ew.GetLoad(n) : 0f;
        nodes.Sort((a, b) => a.IsFailed != b.IsFailed ? b.IsFailed.CompareTo(a.IsFailed) : Load(b).CompareTo(Load(a)));

        const float headHeight = 30f, rowHeight = 43f;
        RectTransform head = UIFactory.CreateRect("Head", _content);
        PlaceAt(head, 0f, 0f, ContentWidth, headHeight);
        string[] titles = { "SERVICE", "LOAD", "QUEUE", "HANDLED", "UPKEEP", "STATE" };
        for (int i = 0; i < titles.Length; i++) Cell(head, i, $"<color={UIFactory.HexAccent}><b>{titles[i]}</b></color>", 14f);

        int pages = Mathf.CeilToInt(nodes.Count / (float)RowsPerPage);
        _page = Mathf.Clamp(_page, 0, pages - 1);
        bool canLocate = HUDManager.Instance != null && !HUDManager.Instance.IsEndScreenShown;
        for (int i = 0; i < RowsPerPage && _page * RowsPerPage + i < nodes.Count; i++)
        {
            BaseNode n = nodes[_page * RowsPerPage + i];
            Button row = UIFactory.CreateButton(_content, "Service_" + i, "", new Color(0.05f, 0.075f, 0.135f, 0.9f), () => _onLocate?.Invoke(n));
            row.image.sprite = UIFactory.RoundedSmallSprite;
            row.enabled = canLocate;
            PlaceAt((RectTransform)row.transform, 0f, headHeight + i * rowHeight, ContentWidth, rowHeight - 5f);

            float load = Load(n);
            string tier = n.PurchaseCost > 0f ? $"  <size=80%><color={UIFactory.HexGold}>T{n.Tier}</color></size>" : "";
            Cell(row.transform, 0, $"<color={UIFactory.Hex(n.NodeColor)}><b>{n.NodeName}</b></color>{tier}", 16f);
            Cell(row.transform, 1, $"<b>{load * 100f:0}%</b>", 16f, 122f);
            Meter(row.transform, load);
            Cell(row.transform, 2, $"{n.CurrentQueueCount} / {n.MaxQueueCapacity}", 16f);
            Cell(row.transform, 3, $"{n.TotalCompleted + n.TotalForwarded + n.TotalBlocked:N0}", 16f);
            Cell(row.transform, 4, $"${n.GetCurrentUpkeepPerMinute():0}/min", 16f);
            Cell(row.transform, 5, StateText(n, ew), 15f);
        }

        string count = $"{nodes.Count} service{(nodes.Count == 1 ? "" : "s")}, ${upkeep:N0} upkeep per minute.";
        Note($"{count} <color={UIFactory.HexMuted}>Load: requests arriving, compared to what the service can process.{(canLocate ? " Click a service to go to it." : "")}</color>");
        if (pages < 2) return;
        PageButton("Previous", "◄", 80f, _page > 0, -1);
        PageButton("Next", "►", 0f, _page < pages - 1, 1);
        TextMeshProUGUI number = UIFactory.CreateText(_content, "Page", $"{_page + 1} / {pages}", 15f, TextAlignmentOptions.Center);
        UIFactory.Place(number.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 0f), new Vector2(40f, 28f));
    }

    private void PageButton(string name, string label, float fromRight, bool enabled, int step)
    {
        Button b = UIFactory.CreateButton(_content, "Page" + name, label, Neutral, () =>
        {
            _page += step;
            Show(Tab.Services);
        }, 15f);
        b.interactable = enabled;
        UIFactory.Place((RectTransform)b.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-fromRight, 0f), new Vector2(40f, 28f));
    }

    private static string StateText(BaseNode n, EarlyWarnings ew)
    {
        if (n.IsLocked) return $"<color={UIFactory.HexBad}><b>Data locked</b></color>";
        if (n.IsFailed) return $"<color={UIFactory.HexBad}><b>Offline</b></color>";
        if (n.IsInfected) return $"<color={UIFactory.HexBad}>Ransomware</color>";
        if (n.IsIsolated) return $"<color={UIFactory.HexAccent}>Isolated</color>";
        if (n.IsRepairing) return $"<color={UIFactory.HexAccent}>Being repaired</color>";
        EarlyWarning w = ew != null ? ew.Find(n) : null;
        if (w != null) return $"<color={(w.IsHappening ? UIFactory.HexBad : UIFactory.HexWarn)}><b>{char.ToUpper(w.Message[0])}{w.Message.Substring(1)}</b></color>";
        if (n.HasMemoryLeak) return $"<color={UIFactory.HexBad}>Memory leak</color>";
        if (n.IsSlowedByDamage) return $"<color={UIFactory.HexWarn}>Slowed by damage</color>";
        if (n.HasRecentTraffic) return $"<color={UIFactory.HexGood}>Working</color>";
        return n.IsBuffer ? $"<color={UIFactory.HexMuted}>Standing by</color>" : $"<color={UIFactory.HexMuted}>Idle: sell it if it stays unused</color>";
    }

    private static void Meter(Transform row, float load)
    {
        Image track = UIFactory.CreatePanel(row, "Meter", new Color(0.13f, 0.18f, 0.30f), true, false);
        track.sprite = UIFactory.RoundedSmallSprite;
        track.rectTransform.anchorMin = track.rectTransform.anchorMax = new Vector2(Columns[1], 0.5f);
        track.rectTransform.pivot = new Vector2(0f, 0.5f);
        track.rectTransform.anchoredPosition = new Vector2(8f, 0f);
        track.rectTransform.sizeDelta = new Vector2(104f, 10f);
        if (load < 0.01f) return;
        Image fill = UIFactory.CreatePanel(track.transform, "Fill", load < 0.8f ? UIFactory.Accent : load <= 1f ? UIFactory.Amber : UIFactory.Rose, true, false);
        fill.sprite = UIFactory.RoundedSmallSprite;
        UIFactory.Place(fill.rectTransform, Vector2.zero, new Vector2(Mathf.Clamp(load, 0.08f, 1f), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
    }

    private static void Cell(Transform row, int column, string text, float size, float left = 8f)
    {
        TextMeshProUGUI t = UIFactory.CreateText(row, "Cell" + column, text, size, TextAlignmentOptions.MidlineLeft);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.rectTransform.anchorMin = new Vector2(Columns[column], 0f);
        t.rectTransform.anchorMax = new Vector2(Columns[column + 1], 1f);
        t.rectTransform.offsetMin = new Vector2(column == 0 ? 16f : left, 0f);
        t.rectTransform.offsetMax = new Vector2(-8f, 0f);
    }

    // ─── Building blocks ─────────────────────────────

    private RectTransform Panel(string name, float x, float top, float width, float height)
    {
        Image panel = UIFactory.CreatePanel(_content, name, PanelColor, true, false);
        PlaceAt(panel.rectTransform, x, top, width, height);
        return panel.rectTransform;
    }

    private static void PlaceAt(RectTransform rt, float x, float top, float width, float height) =>
        UIFactory.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -top), new Vector2(width, height));

    private void Note(string text, float height = 26f)
    {
        TextMeshProUGUI t = UIFactory.CreateText(_content, "Note", text, 15f, TextAlignmentOptions.BottomLeft);
        UIFactory.Place(t.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(-8f, height));
    }

    private static string Money(float amount)
    {
        float rounded = Mathf.Round(amount);
        return rounded < 0f ? $"-${-rounded:N0}" : $"${Mathf.Abs(rounded):N0}";
    }
}

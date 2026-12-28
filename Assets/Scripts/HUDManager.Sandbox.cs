using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Sandbox controls (left column, below the chaos lab): traffic rate and mix, attacks,
/// random incidents and game rules. Not a modal, so the effect of a change is visible while the traffic runs.
/// All values live in <see cref="SandboxRules"/>.
/// </summary>
public partial class HUDManager
{
    private const float SandboxRowHeight = 26f;
    private static readonly string[] SandboxTabs = { "TRAFFIC", "ATTACKS", "INCIDENTS", "RULES" };
    private static readonly Color SandboxButton = new Color(0.10f, 0.16f, 0.28f, 1f);
    private static readonly Color SandboxSelected = UIFactory.ButtonSelected;

    private static bool _sandboxOpen = true; // remembered while the game runs
    private static int _sandboxTab;
    private static bool _sandboxShowsIdentity; // whose block rates the ATTACKS tab shows

    private GameObject _sandboxCard;
    private GameObject _sandboxBody;
    private TextMeshProUGUI _sandboxArrow;
    private readonly Button[] _sandboxTabButtons = new Button[SandboxTabs.Length];
    private readonly GameObject[] _sandboxPages = new GameObject[SandboxTabs.Length];

    /// <summary>Brings every slider, value and choice in line with the rules.</summary>
    private readonly List<Action> _sandboxRefresh = new List<Action>();

    private static SandboxRules Rules => SandboxRules.Current;

    private void CreateSandboxCard(Transform root)
    {
        if (!SandboxRules.Active) return;

        Image card = UIFactory.CreatePanel(root, "SandboxCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        _sandboxCard = card.gameObject;
        UIFactory.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -LeftCardsTop), new Vector2(380f, 10f));
        VerticalLayoutGroup column = card.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(12, 12, 8, 8);
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header: the whole line opens and closes the card.
        Button header = UIFactory.CreateButton(card.transform, "SandboxHeader", "", new Color(1f, 1f, 1f, 0f), ToggleSandboxCard);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        TextMeshProUGUI title = UIFactory.GetLabel(header);
        title.text = "<color=#C084FC><b>SANDBOX CONTROLS</b></color>";
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.margin = new Vector4(-4f, 0f, 0f, 0f);
        _sandboxArrow = UIFactory.CreateText(header.transform, "Arrow", "", 13f, TextAlignmentOptions.MidlineRight, UIFactory.TextMuted);
        UIFactory.Fill(_sandboxArrow.rectTransform, 0f, 0f, 4f, 0f);

        VerticalLayoutGroup body = UIFactory.CreateColumn(card.transform, "Body", 8f);
        body.padding = new RectOffset(0, 0, 5, 2);
        _sandboxBody = body.gameObject;

        RectTransform tabs = UIFactory.CreateRow(body.transform, "Tabs", 28f, 5f);
        for (int i = 0; i < SandboxTabs.Length; i++)
        {
            int index = i;
            _sandboxTabButtons[i] = UIFactory.CreateButton(tabs, "SandboxTab_" + SandboxTabs[i], SandboxTabs[i], SandboxButton, () => ShowSandboxTab(index), 12f);
            UIFactory.EqualColumn(_sandboxTabButtons[i]);
        }

        for (int i = 0; i < SandboxTabs.Length; i++)
            _sandboxPages[i] = UIFactory.CreateColumn(body.transform, "Page_" + SandboxTabs[i], 1f).gameObject;
        BuildSandboxTraffic(_sandboxPages[0].transform);
        BuildSandboxAttacks(_sandboxPages[1].transform);
        BuildSandboxIncidents(_sandboxPages[2].transform);
        BuildSandboxRules(_sandboxPages[3].transform);

        RectTransform footer = UIFactory.CreateRow(body.transform, "Footer", 28f, 6f);
        UIFactory.EqualColumn(UIFactory.CreateButton(footer, "SandboxResetStats", "RESTART STATS", SandboxButton, () =>
        {
            NetworkTelemetry.Instance?.ResetStatistics();
            ShowAlert("Statistics restarted from zero", AlertType.Info);
        }, 12f));
        UIFactory.EqualColumn(UIFactory.CreateButton(footer, "SandboxDefaults", "DEFAULTS", SandboxButton, () =>
        {
            SandboxRules.Current = new SandboxRules();
            OnSandboxRulesChanged();
        }, 12f));

        ShowSandboxTab(_sandboxTab);
        SetSandboxOpen(_sandboxOpen);
        RefreshSandboxControls();
    }

    private void ToggleSandboxCard() => SetSandboxOpen(!_sandboxOpen);

    private void SetSandboxOpen(bool open)
    {
        _sandboxOpen = open;
        _sandboxBody.SetActive(open);
        _sandboxArrow.text = open ? "▲" : "▼";
    }

    private void ShowSandboxTab(int index)
    {
        _sandboxTab = index;
        for (int i = 0; i < _sandboxPages.Length; i++)
        {
            _sandboxPages[i].SetActive(i == index);
            _sandboxTabButtons[i].image.color = i == index ? SandboxSelected : SandboxButton;
        }
    }

    // ─── Pages ───────────────────────────────────────

    private void BuildSandboxTraffic(Transform page)
    {
        SandboxSlider(page, "Requests", 0, 40, () => Mathf.RoundToInt(Rules.RequestsPerSecond * 2f), v => Rules.RequestsPerSecond = v / 2f,
            () => Rules.RequestsPerSecond > 0f ? $"{Rules.RequestsPerSecond:0.#} / s" : "none");
        SandboxSlider(page, "Growth", 0, 20, () => Mathf.RoundToInt(Rules.GrowthPerWave * 20f), v => Rules.GrowthPerWave = v / 20f,
            () => Rules.GrowthPerWave > 0f ? $"+{Rules.GrowthPerWave * 100f:F0}%" : "steady");
        float wave = WaveManager.Instance != null ? WaveManager.Instance.WaveDurationSeconds : 45f;
        SandboxNote(page, $"Requests are per generator. Growth is added every {wave:F0} s.");

        SandboxHeading(page, "TRAFFIC MIX");
        foreach (RequestType type in RequestTypeInfo.All)
        {
            int i = (int)type;
            SandboxSlider(page, type.ToString(), 0, 100, () => Rules.Mix[i], v => Rules.Mix[i] = v,
                () => $"{Rules.TrafficShare(type) * 100f:F0}%", RequestTypeInfo.GetColor(type), UIFactory.GetPacketSprite(type));
        }

        RectTransform presets = UIFactory.CreateRow(page, "Presets", 30f, 5f);
        presets.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 5, 0);
        for (int i = 0; i < SandboxRules.Presets.Length; i++)
        {
            int index = i;
            Button b = UIFactory.CreateButton(presets, "Preset_" + SandboxRules.Presets[i].name, SandboxRules.Presets[i].name, SandboxButton, () =>
            {
                Rules.UsePreset(index);
                OnSandboxRulesChanged();
            }, 11f);
            UIFactory.EqualColumn(b);
        }
    }

    private void BuildSandboxAttacks(Transform page)
    {
        Color red = RequestTypeInfo.GetColor(RequestType.Malicious);
        SandboxHeading(page, "ATTACK MIX");
        foreach (AttackType type in AttackTypeInfo.All)
        {
            int i = (int)type;
            SandboxSlider(page, type.ToString(), 0, 100, () => Rules.AttackMix[i], v => Rules.AttackMix[i] = v,
                () => $"{SandboxRules.Share(Rules.AttackMix, i) * 100f:F0}%", red, UIFactory.GetAttackSprite(type));
        }
        SandboxNote(page, "How many there are: Malicious in the TRAFFIC tab.");

        SandboxHeading(page, "STOPPED BY");
        RectTransform service = SandboxChoices(page, "Service");
        SandboxChoice(service, "FIREWALL", () => !_sandboxShowsIdentity, () => _sandboxShowsIdentity = false);
        SandboxChoice(service, "IDENTITY PROVIDER", () => _sandboxShowsIdentity, () => _sandboxShowsIdentity = true);
        int[] Stops() => _sandboxShowsIdentity ? Rules.IdentityStops : Rules.FirewallStops;
        foreach (AttackType type in AttackTypeInfo.All)
        {
            int i = (int)type;
            SandboxSlider(page, type.ToString(), 0, 100, () => Stops()[i], v => Stops()[i] = v,
                () => $"{Stops()[i]}%", red, UIFactory.GetAttackSprite(type));
        }
    }

    private void BuildSandboxIncidents(Transform page)
    {
        SandboxSlider(page, "Random incidents", 0, 12, () => Rules.IncidentsPerMinute, v => Rules.IncidentsPerMinute = v,
            () => Rules.IncidentsPerMinute > 0 ? $"{Rules.IncidentsPerMinute} / min" : "off");

        SandboxHeading(page, "CHANCE OF EACH TYPE");
        SandboxIncidentSlider(page, "Cable cut", IncidentType.CableCut);
        SandboxIncidentSlider(page, "Memory leak", IncidentType.MemoryLeak);
        SandboxIncidentSlider(page, "Server crash", IncidentType.NodeFailure);
        SandboxIncidentSlider(page, "Traffic spike", IncidentType.TrafficSpike);
        SandboxIncidentSlider(page, "DDoS attack", IncidentType.DdosBurst);
        SandboxIncidentSlider(page, "Ransomware", IncidentType.Ransomware);
        SandboxNote(page, "Malware can bring ransomware too, unless it is at 0%.");

        SandboxHeading(page, "STRENGTH");
        SandboxSlider(page, "Traffic spike", 3, 10, () => Mathf.RoundToInt(Rules.SpikeStrength * 2f), v => Rules.SpikeStrength = v / 2f,
            () => $"x{Rules.SpikeStrength:0.#}");
        SandboxSlider(page, "DDoS attack", 3, 10, () => Mathf.RoundToInt(Rules.DdosStrength * 2f), v => Rules.DdosStrength = v / 2f,
            () => $"x{Rules.DdosStrength:0.#}");
        SandboxSlider(page, "Both last", 1, 12, () => Mathf.RoundToInt(Rules.EventSeconds / 5f), v => Rules.EventSeconds = v * 5f,
            () => $"{Rules.EventSeconds:F0} s");
        SandboxNote(page, "Strength also applies to the SPIKE and DDoS buttons.");
    }

    private void BuildSandboxRules(Transform page)
    {
        SandboxHeading(page, "REQUESTS");
        SandboxSlider(page, "Time limits", 2, 12, () => Mathf.RoundToInt(Rules.TimeLimitScale * 4f), v => Rules.TimeLimitScale = v / 4f,
            () => $"{Rules.TimeLimitScale * 100f:F0}%");
        SandboxSlider(page, "Packet animation", 1, 12, () => Mathf.RoundToInt(Rules.PacketSpeedScale * 4f), v => Rules.PacketSpeedScale = v / 4f,
            () => $"{Rules.PacketSpeedScale * 100f:F0}%");
        SandboxNote(page, "Animation speed only changes how it looks.");

        SandboxHeading(page, "OVERLOADED SERVICES");
        RectTransform wear = SandboxChoices(page, "Wear");
        SandboxChoice(wear, "WEAR OUT", () => Rules.OverloadDamage, () => Rules.OverloadDamage = true);
        SandboxChoice(wear, "STAY HEALTHY", () => !Rules.OverloadDamage, () => Rules.OverloadDamage = false);

        SandboxHeading(page, "MONEY");
        RectTransform money = SandboxChoices(page, "Money");
        SandboxChoice(money, "UNLIMITED", () => Rules.HasUnlimitedMoney, () => SetSandboxBudget(0f), 1.6f);
        foreach (float amount in new[] { 1000f, 5000f, 20000f })
            SandboxChoice(money, $"${amount / 1000f:F0}k", () => Mathf.Approximately(Rules.Budget, amount), () => SetSandboxBudget(amount));
    }

    private static void SetSandboxBudget(float amount)
    {
        Rules.Budget = amount;
        if (NetworkTelemetry.Instance != null) NetworkTelemetry.Instance.Budget = amount > 0f ? amount : 99999f;
    }

    // ─── Building blocks ─────────────────────────────

    private void SandboxIncidentSlider(Transform page, string label, IncidentType type)
    {
        int i = (int)type;
        SandboxSlider(page, label, 0, 100, () => Rules.IncidentMix[i], v => Rules.IncidentMix[i] = v,
            () => $"{SandboxRules.Share(Rules.IncidentMix, i) * 100f:F0}%");
    }

    private void SandboxSlider(Transform page, string label, int min, int max, Func<int> get, Action<int> set, Func<string> text, Color iconColor = default, Sprite icon = null)
    {
        RectTransform row = UIFactory.CreateRect("Row_" + label, page);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = SandboxRowHeight;

        if (icon != null)
        {
            Image shape = UIFactory.CreatePanel(row, "Icon", iconColor, false, false);
            shape.sprite = icon;
            shape.preserveAspect = true;
            UIFactory.Place(shape.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(13f, 13f));
        }
        TextMeshProUGUI name = UIFactory.CreateText(row, "Label", label, 14f, TextAlignmentOptions.MidlineLeft);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(name.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(icon != null ? 24f : 2f, 0f), new Vector2(icon != null ? 104f : 126f, 0f));

        TextMeshProUGUI value = UIFactory.CreateText(row, "Value", "", 14f, TextAlignmentOptions.MidlineRight);
        value.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(value.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-2f, 0f), new Vector2(62f, 0f));

        Slider slider = UIFactory.CreateSlider(row, "Slider", min, max, get(), v =>
        {
            set(Mathf.RoundToInt(v));
            OnSandboxRulesChanged();
        });
        slider.wholeNumbers = true;
        slider.handleRect.sizeDelta = new Vector2(18f, -8f);
        UIFactory.Fill((RectTransform)slider.transform, 130f, 0f, 68f, 0f);

        _sandboxRefresh.Add(() =>
        {
            slider.SetValueWithoutNotify(get());
            value.text = $"<b>{text()}</b>";
        });
    }

    private static void SandboxHeading(Transform page, string text)
    {
        TextMeshProUGUI t = UIFactory.CreateText(page, "Heading", $"<color={UIFactory.HexAccent}><b>{text}</b></color>", 12f, TextAlignmentOptions.BottomLeft);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;
        t.margin = new Vector4(2f, 0f, 0f, 1f);
    }

    private static void SandboxNote(Transform page, string text)
    {
        TextMeshProUGUI t = UIFactory.CreateText(page, "Note", text, 12.5f, TextAlignmentOptions.MidlineLeft, UIFactory.TextMuted);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;
        t.margin = new Vector4(2f, 0f, 0f, 0f);
    }

    private static RectTransform SandboxChoices(Transform page, string name) => UIFactory.CreateRow(page, "Choices_" + name, 28f, 5f);

    private void SandboxChoice(Transform row, string label, Func<bool> isSelected, Action choose, float width = 1f)
    {
        Button b = UIFactory.CreateButton(row, "Choice_" + label, label, SandboxButton, () =>
        {
            choose();
            OnSandboxRulesChanged();
        }, 12f);
        UIFactory.EqualColumn(b);
        b.GetComponent<LayoutElement>().flexibleWidth = width;
        _sandboxRefresh.Add(() => b.image.color = isSelected() ? SandboxSelected : SandboxButton);
    }

    // ─── Updates ─────────────────────────────────────

    private void OnSandboxRulesChanged()
    {
        WaveManager.Instance?.ApplyWaveScaling(); // generators pick up the new rate and mix, spikes included
        RefreshSandboxControls();
    }

    private void RefreshSandboxControls()
    {
        foreach (Action refresh in _sandboxRefresh) refresh();
    }

    /// <summary>Keeps the card below the chaos lab, which grows with every open incident.</summary>
    private void PlaceSandboxCard(float top)
    {
        if (_sandboxCard != null) ((RectTransform)_sandboxCard.transform).anchoredPosition = new Vector2(16f, -top);
    }

    /// <summary>How many incidents fit in the list without pushing the sandbox controls into the dock.</summary>
    private int GetVisibleIncidentRows(float top)
    {
        if (_sandboxCard == null) return MaxIncidentRows;
        const float rowHeight = 50f, emptyIncidentCard = 80f, gap = 10f;
        float bottom = ((RectTransform)OverlayCanvas.transform).rect.height - DockHeight - 44f;
        float free = bottom - top - emptyIncidentCard - gap - ((RectTransform)_sandboxCard.transform).rect.height;
        return Mathf.Clamp(Mathf.FloorToInt(free / rowHeight), 1, MaxIncidentRows);
    }
}

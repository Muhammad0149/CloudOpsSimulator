using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// The guide: how to play, the request and attack types, every service and example networks to copy.
/// Shown in the main menu and during the game. Contents come from <see cref="ServiceCatalog"/>.
/// </summary>
public class GuideView : MonoBehaviour
{
    public enum Tab { Basics, Requests, Attacks, Services, Designs }

    private const float ContentHeight = 640f;
    private const float ListWidth = 300f;

    private static readonly Color Selected = UIFactory.ButtonSelected;
    private static readonly Color Neutral = new Color(0.12f, 0.16f, 0.26f);
    private static readonly Color RowColor = new Color(0.05f, 0.075f, 0.135f, 0.9f);

    private RectTransform _content;
    private RectTransform _detail;
    private readonly List<Button> _tabs = new List<Button>();
    private readonly List<Button> _entries = new List<Button>();
    private Tab _tab = Tab.Basics;
    private int _service = 1;
    private int _design;

    /// <summary>Fills a window (a vertical layout) with the guide.</summary>
    public static GuideView Create(RectTransform card, Action onClose)
    {
        GuideView view = card.gameObject.AddComponent<GuideView>();
        view.Build(card, onClose);
        return view;
    }

    private void Build(RectTransform card, Action onClose)
    {
        UIFactory.CreateText(card, "Title", "<b>GUIDE</b>", 30f, TextAlignmentOptions.Center);
        RectTransform tabs = UIFactory.CreateRow(card, "Tabs", 48f, 10f);
        foreach (Tab tab in Enum.GetValues(typeof(Tab)))
        {
            Tab t = tab;
            string label = tab == Tab.Designs ? "EXAMPLE NETWORKS" : tab.ToString().ToUpperInvariant();
            Button b = UIFactory.CreateButton(tabs, "Tab_" + tab, label, Neutral, () => Show(t), 17f);
            UIFactory.EqualColumn(b);
            _tabs.Add(b);
        }

        _content = UIFactory.CreateRect("Content", card);
        _content.gameObject.AddComponent<LayoutElement>().preferredHeight = ContentHeight;

        RectTransform footer = UIFactory.CreateRow(card, "Footer", 48f, 0f);
        footer.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        Button close = UIFactory.CreateButton(footer, "Close", "CLOSE", UIFactory.ButtonPrimary, () => onClose?.Invoke(), 17f);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 260f;
        Show(_tab);
    }

    private void OnEnable()
    {
        if (_content != null) Show(_tab); // key labels may have changed
    }

    public void Show(Tab tab)
    {
        _tab = tab;
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].image.color = i == (int)tab ? Selected : Neutral;
        UIFactory.Clear(_content);
        _entries.Clear();
        _detail = null;

        switch (tab)
        {
            case Tab.Basics: BuildBasics(); break;
            case Tab.Requests: BuildRequests(); break;
            case Tab.Attacks: BuildAttacks(); break;
            case Tab.Services: BuildServices(); break;
            case Tab.Designs: BuildDesigns(); break;
        }
    }

    // ─── Basics ──────────────────────────────────────

    private void BuildBasics()
    {
        VerticalLayoutGroup steps = UIFactory.CreateColumn(_content, "Steps", 12f);
        RectTransform left = (RectTransform)steps.transform;
        UIFactory.Fill(left);
        left.anchorMax = new Vector2(0.6f, 1f);
        left.offsetMax = new Vector2(-14f, 0f);

        Step(left, 1, "Place services", "Pick one from the bar at the bottom, then click the grid. Start with a Traffic Generator: that's where requests come from.");
        Step(left, 2, "Connect them", "Drag from one service to the next. Requests travel along the cables in that direction until a service completes them.");
        Step(left, 3, "Press START", "Each request served in time earns money. Services cost upkeep every minute, so don't build more than you need.");
        Step(left, 4, "Watch the cables", "They turn amber, then red, when the service they lead to fills up. Upgrade it, or add a second one.");
        Step(left, 5, "Don't go under", "You lose at -$1,000 or 0% reputation. Late requests cost reputation, and attacks that reach a server cost money and reputation.");

        VerticalLayoutGroup keys = UIFactory.CreateColumn(_content, "Keys", 5f);
        RectTransform right = (RectTransform)keys.transform;
        UIFactory.Fill(right);
        right.anchorMin = new Vector2(0.6f, 0f);
        right.offsetMin = new Vector2(14f, 0f);
        Heading(right, "CONTROLS");
        KeyLine(right, "Drag service to service", "Connect");
        KeyLine(right, "Right-click service", "Upgrade, sell, disconnect");
        KeyLine(right, "Mouse wheel", "Zoom");
        KeyLine(right, GameKeys.PanLabel, "Move the camera");
        KeyLine(right, GameKeys.Label(GameAction.FitView), "Show the whole network");
        KeyLine(right, GameKeys.Label(GameAction.Modifier) + " + click", "Place several");
        KeyLine(right, GameKeys.Label(GameAction.Pause), "Pause");
        KeyLine(right, $"{GameKeys.Label(GameAction.SpeedUp)}  {GameKeys.Label(GameAction.SpeedDown)}", "Change speed");
        KeyLine(right, GameKeys.Label(GameAction.Undo), "Undo");
        KeyLine(right, GameKeys.Label(GameAction.Sell), "Sell selected");
        KeyLine(right, GameKeys.Label(GameAction.Repair), "Repair selected");
        KeyLine(right, GameKeys.Label(GameAction.Isolate), "Isolate selected");
        KeyLine(right, GameKeys.Label(GameAction.Report), "Incident report");
        KeyLine(right, GameKeys.Label(GameAction.Metrics), "Finances & metrics");
        KeyLine(right, GameKeys.Label(GameAction.Help), "This guide");
        TextMeshProUGUI hint = UIFactory.CreateText(right, "Hint", "You can change the keys in Settings.", 16f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        hint.margin = new Vector4(0f, 6f, 0f, 0f);
    }

    private static void Step(Transform parent, int number, string title, string text)
    {
        Image row = UIFactory.CreatePanel(parent, "Step" + number, RowColor, true, false);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 118f;
        TextMeshProUGUI num = UIFactory.CreateText(row.transform, "Number", $"<b>{number}</b>", 38f, TextAlignmentOptions.Center, UIFactory.Accent);
        UIFactory.Place(num.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(74f, 0f));
        TextMeshProUGUI body = UIFactory.CreateText(row.transform, "Text", $"<b><size=118%>{title}</size></b>\n<color=#CBD5E1>{text}</color>", 17f);
        body.lineSpacing = 8f;
        UIFactory.Fill(body.rectTransform, 76f, 4f, 18f, 4f);
    }

    private static void KeyLine(Transform parent, string keys, string meaning)
    {
        RectTransform row = UIFactory.CreateRect("KeyLine", parent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
        Image chip = UIFactory.CreatePanel(row, "Key", new Color(0.13f, 0.18f, 0.30f), true, false);
        chip.sprite = UIFactory.RoundedSmallSprite;
        UIFactory.Place(chip.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(214f, 0f));
        TextMeshProUGUI k = UIFactory.CreateText(chip.transform, "Label", $"<b>{keys}</b>", 16f, TextAlignmentOptions.Center);
        k.textWrappingMode = TextWrappingModes.NoWrap;
        k.enableAutoSizing = true; // long key names after rebinding
        k.fontSizeMin = 10f;
        k.fontSizeMax = 16f;
        UIFactory.Fill(k.rectTransform, 6f, 0f, 6f, 0f);
        TextMeshProUGUI m = UIFactory.CreateText(row, "Meaning", meaning, 17f);
        m.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(m.rectTransform, 228f);
    }

    private static TextMeshProUGUI Heading(Transform parent, string text)
    {
        TextMeshProUGUI t = UIFactory.CreateText(parent, "Heading", $"<color={UIFactory.HexAccent}><b>{text}</b></color>", 15f, TextAlignmentOptions.BottomLeft);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
        return t;
    }

    // ─── Requests ────────────────────────────────────

    private void BuildRequests()
    {
        VerticalLayoutGroup v = UIFactory.CreateColumn(_content, "Rows", 8f);
        UIFactory.Fill((RectTransform)v.transform);

        RectTransform head = UIFactory.CreateRect("Head", v.transform);
        head.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        string[] titles = { "REQUEST", "COMPLETED BY", "EARNS", "TIME LIMIT" };
        for (int i = 0; i < titles.Length; i++) Cell(head, i, $"<color={UIFactory.HexAccent}><b>{titles[i]}</b></color>", 15f);

        foreach (RequestType type in RequestTypeInfo.All)
        {
            Image row = UIFactory.CreatePanel(v.transform, "Row_" + type, RowColor, true, false);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            Image icon = UIFactory.CreatePanel(row.transform, "Icon", RequestTypeInfo.GetColor(type), false, false);
            icon.sprite = UIFactory.GetPacketSprite(type);
            UIFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(30f, 30f));

            bool attack = type == RequestType.Malicious;
            Cell(row.transform, 0, $"<b>{type}</b>\n<size=82%><color={UIFactory.HexMuted}>{Example(type)}</color></size>", 18f);
            Cell(row.transform, 2, attack ? "–" : $"<color={UIFactory.HexGold}><b>${RequestTypeInfo.GetReward(type):0.00}</b></color>", 18f);
            Cell(row.transform, 3, attack ? "–" : $"{RequestTypeInfo.GetDeadline(type):0} s", 18f);

            var names = new List<string>();
            foreach (ServiceInfo s in ServiceCatalog.All)
                if (attack ? s.Blocks : s.CanHandle(type)) names.Add($"<color={s.Hex}>{s.Name}</color>");
            Cell(row.transform, 1, (attack ? "Blocked by " : "") + string.Join(", ", names), 17f);
        }
        TextMeshProUGUI note = UIFactory.CreateText(v.transform, "Note",
            "Every type has its own colour and shape, on the cables and in the list at the top right of the screen.",
            16f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        note.margin = new Vector4(18f, 6f, 0f, 0f);
    }

    private static string Example(RequestType type)
    {
        switch (type)
        {
            case RequestType.Static: return "Pages and images";
            case RequestType.Read: return "Looking something up";
            case RequestType.Write: return "Saving an order";
            case RequestType.Upload: return "Sending a file";
            case RequestType.Search: return "Searching the shop";
            case RequestType.Malicious: return "An attack. See ATTACKS above.";
            case RequestType.Inference: return "Asking an AI model";
            default: return "";
        }
    }

    // ─── Attacks ─────────────────────────────────────

    private void BuildAttacks()
    {
        VerticalLayoutGroup v = UIFactory.CreateColumn(_content, "Rows", 8f);
        UIFactory.Fill((RectTransform)v.transform);

        float[] columns = { 0f, 0.42f, 0.55f, 0.70f, 1f };
        bool playing = NetworkTelemetry.Instance != null; // a sandbox can have rates of its own
        RectTransform head = UIFactory.CreateRect("Head", v.transform);
        head.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        string[] titles = { "ATTACK", "FIREWALL", "IDENTITY PROVIDER", "IF IT GETS IN" };
        for (int i = 0; i < titles.Length; i++) Cell(head, i, $"<color={UIFactory.HexAccent}><b>{titles[i]}</b></color>", 15f, columns);

        foreach (AttackType type in AttackTypeInfo.All)
        {
            Image row = UIFactory.CreatePanel(v.transform, "Row_" + type, RowColor, true, false);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;
            Image icon = UIFactory.CreatePanel(row.transform, "Icon", RequestTypeInfo.GetColor(RequestType.Malicious), false, false);
            icon.sprite = UIFactory.GetAttackSprite(type);
            UIFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(32f, 32f));

            Cell(row.transform, 0, $"<b>{AttackTypeInfo.GetName(type)}</b>\n<size=82%><color={UIFactory.HexMuted}>{AttackTypeInfo.GetExample(type)}</color></size>", 18f, columns);
            Cell(row.transform, 1, StopText(playing ? AttackTypeInfo.FirewallStops(type) : AttackTypeInfo.DefaultFirewallStops[(int)type] / 100f), 18f, columns);
            Cell(row.transform, 2, StopText(playing ? AttackTypeInfo.IdentityStops(type) : AttackTypeInfo.DefaultIdentityStops[(int)type] / 100f), 18f, columns);
            string harm = $"-${AttackTypeInfo.GetBreachCost(type):0} and -{AttackTypeInfo.GetBreachReputation(type):0}% reputation";
            if (type == AttackType.Malware) harm += $"\n<size=82%><color={UIFactory.HexMuted}>The service also loses {AttackTypeInfo.MalwareDamage:0}% health</color></size>";
            Cell(row.transform, 3, harm, 17f, columns);
        }

        Image ransom = UIFactory.CreatePanel(v.transform, "Row_Ransomware", new Color(0.16f, 0.07f, 0.11f), true, false);
        ransom.gameObject.AddComponent<LayoutElement>().preferredHeight = 112f;
        TextMeshProUGUI how = UIFactory.CreateText(ransom.transform, "Text",
            $"<b>Ransomware</b>  <color={UIFactory.HexMuted}>sometimes comes with malware</color>\n" +
            $"<size=88%>It jumps to a connected service every {BaseNode.SpreadSeconds:0} seconds and locks each one's data after {BaseNode.LockSeconds:0}. " +
            $"<b>Isolate</b> the service first ({GameKeys.Label(GameAction.Isolate)}, free), then <b>clean</b> it ({GameKeys.Label(GameAction.Repair)}). " +
            "It can't get past a Firewall or an Identity Provider, so one of them in front of your data keeps the data safe.</size>", 18f);
        how.lineSpacing = 6f;
        UIFactory.Fill(how.rectTransform, 18f, 4f, 18f, 4f);

        TextMeshProUGUI note = UIFactory.CreateText(v.transform, "Note",
            "Attacks are always red, and each type has its own shape. Put a Firewall and an Identity Provider one after the other: each stops what the other misses.\n" +
            "In Survival, floods and injection come first. Password guessing joins in wave 3 and malware in wave 5. A DDoS attack is a huge bot flood.",
            16f, TextAlignmentOptions.TopLeft, UIFactory.TextMuted);
        note.lineSpacing = 12f;
        note.margin = new Vector4(18f, 10f, 0f, 0f);
    }

    private static string StopText(float share)
    {
        string hex = share >= 0.9f ? UIFactory.HexGood : share >= 0.7f ? UIFactory.HexWarn : UIFactory.HexBad;
        return $"<color={hex}><b>{share * 100f:F0}%</b></color> stopped";
    }

    private static readonly float[] RequestColumns = { 0f, 0.25f, 0.78f, 0.89f, 1f };

    private static void Cell(Transform row, int column, string text, float size, float[] starts = null)
    {
        starts ??= RequestColumns;
        TextMeshProUGUI t = UIFactory.CreateText(row, "Cell" + column, text, size);
        t.rectTransform.anchorMin = new Vector2(starts[column], 0f);
        t.rectTransform.anchorMax = new Vector2(starts[column + 1], 1f);
        t.rectTransform.offsetMin = new Vector2(column == 0 ? 66f : 8f, 0f);
        t.rectTransform.offsetMax = new Vector2(-8f, 0f);
    }

    // ─── List + detail ───────────────────────────────

    private RectTransform CreateList(float spacing)
    {
        VerticalLayoutGroup v = UIFactory.CreateColumn(_content, "List", spacing);
        RectTransform list = (RectTransform)v.transform;
        UIFactory.Place(list, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(ListWidth, 0f));

        Image panel = UIFactory.CreatePanel(_content, "Detail", RowColor, true, false);
        UIFactory.Fill(panel.rectTransform, ListWidth + 18f);
        _detail = panel.rectTransform;
        return list;
    }

    private void AddEntry(Transform list, string name, string label, float height, Action onClick)
    {
        Button b = UIFactory.CreateButton(list, name, "", Neutral, () => onClick(), 17f);
        b.image.sprite = UIFactory.RoundedSmallSprite;
        b.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        TextMeshProUGUI t = UIFactory.GetLabel(b);
        t.alignment = TextAlignmentOptions.Left;
        t.text = label;
        UIFactory.Fill(t.rectTransform, 14f, 0f, 6f, 0f);
        _entries.Add(b);
    }

    private void MarkEntry(int index)
    {
        for (int i = 0; i < _entries.Count; i++) _entries[i].image.color = i == index ? Selected : Neutral;
        UIFactory.Clear(_detail);
    }

    private static TextMeshProUGUI DetailText(Transform parent, string name, string text, float size, float top, float height, float left = 28f, float right = 28f)
    {
        TextMeshProUGUI t = UIFactory.CreateText(parent, name, text, size, TextAlignmentOptions.TopLeft);
        t.lineSpacing = 8f;
        t.rectTransform.anchorMin = new Vector2(0f, 1f);
        t.rectTransform.anchorMax = new Vector2(1f, 1f);
        t.rectTransform.pivot = new Vector2(0.5f, 1f);
        t.rectTransform.offsetMin = new Vector2(left, -top - height);
        t.rectTransform.offsetMax = new Vector2(-right, -top);
        return t;
    }

    private NetworkDiagram AddDiagram(NetworkDesign design, float top, float height, float scale, int packets, int highlight = -1)
    {
        Image area = UIFactory.CreatePanel(_detail, "DiagramArea", new Color(0.015f, 0.026f, 0.055f, 1f), true, false);
        area.rectTransform.anchorMin = new Vector2(0f, 1f);
        area.rectTransform.anchorMax = new Vector2(1f, 1f);
        area.rectTransform.pivot = new Vector2(0.5f, 1f);
        area.rectTransform.offsetMin = new Vector2(20f, -top - height);
        area.rectTransform.offsetMax = new Vector2(-20f, -top);
        return NetworkDiagram.Create(area.transform, design, new Vector2(820f, height - 32f), scale, packets, highlight);
    }

    // ─── Services ────────────────────────────────────

    private void BuildServices()
    {
        RectTransform list = CreateList(4f);
        for (int i = 0; i < ServiceCatalog.All.Length; i++)
        {
            int index = i;
            ServiceInfo s = ServiceCatalog.All[i];
            AddEntry(list, "Service_" + i, $"<color={s.Hex}><b>{s.Tag}</b></color><pos=62>{s.Name}", 33.5f, () => ShowService(index));
        }
        ShowService(_service);
    }

    public void ShowService(int index)
    {
        _service = index;
        MarkEntry(index);
        ServiceInfo s = ServiceCatalog.All[index];

        DetailText(_detail, "Name", $"<color={s.Hex}><b>{s.Name}</b></color>", 28f, 20f, 36f);
        DetailText(_detail, "What", s.What, 19f, 64f, 60f);

        RectTransform facts = UIFactory.CreateRow(_detail, "Facts", 0f, 10f);
        UIFactory.Place(facts, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(-40f, 62f));
        Fact(facts, "PRICE", s.Price > 0f ? $"${s.Price:N0}" : "Free");
        Fact(facts, "UPKEEP", s.Upkeep > 0f ? $"${s.Upkeep:0} / min" : "None");
        if (s.Speed > 0f) Fact(facts, "SPEED", $"{s.Speed:0} / second");
        if (s.Queue > 0) Fact(facts, "ROOM FOR", $"{s.Queue} waiting");
        Fact(facts, "KEY", GameKeys.Label(GameKeys.Build(index)));

        var types = new List<string>();
        foreach (RequestType t in s.Handles) types.Add($"{RequestTypeInfo.GetTag(t)} {t}");
        string completes = types.Count > 0 ? string.Join("   ", types) : s.Blocks ? $"{RequestTypeInfo.GetTag(RequestType.Malicious)} Stops attacks, passes the rest on" : index == 0 ? "Nothing, it only sends" : "Nothing, it passes requests on";
        string a = UIFactory.HexAccent;
        DetailText(_detail, "Use", $"<color={a}><b>COMPLETES</b></color><pos=155>{completes}\n<color={a}><b>USE IT</b></color><pos=155><indent=155>{s.When}</indent>\n<color={a}><b>GOOD TO KNOW</b></color><pos=155><indent=155>{s.Tip}</indent>", 17f, 210f, 134f).paragraphSpacing = 45f;

        DetailText(_detail, "Neighbours", $"<color={a}><b>USUAL NEIGHBOURS</b></color>", 15f, 352f, 22f);
        AddDiagram(ServiceCatalog.Neighbourhood(index), 380f, 240f, 1f, 4, 0);
    }

    private static void Fact(Transform row, string name, string value)
    {
        Image box = UIFactory.CreatePanel(row, "Fact_" + name, new Color(0.09f, 0.125f, 0.21f), true, false);
        UIFactory.EqualColumn(box);
        TextMeshProUGUI t = UIFactory.CreateText(box.transform, "Text", $"<size=70%><color={UIFactory.HexMuted}>{name}</color></size>\n<b>{value}</b>", 19f, TextAlignmentOptions.Center);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(t.rectTransform);
    }

    // ─── Example networks ────────────────────────────

    private void BuildDesigns()
    {
        RectTransform list = CreateList(10f);
        for (int i = 0; i < ServiceCatalog.Designs.Length; i++)
        {
            int index = i;
            NetworkDesign d = ServiceCatalog.Designs[i];
            AddEntry(list, "Design_" + i, $"<b>{d.Title}</b>\n<size=85%><color={UIFactory.HexGold}>${d.Price:N0}</color></size>", 72f, () => ShowDesign(index));
        }
        ShowDesign(_design);
    }

    public void ShowDesign(int index)
    {
        _design = index;
        MarkEntry(index);
        NetworkDesign d = ServiceCatalog.Designs[index];
        DetailText(_detail, "Name", $"<b>{d.Title}</b>", 28f, 20f, 36f);
        DetailText(_detail, "Summary", d.Summary, 18f, 62f, 62f);
        AddDiagram(d, 134f, 390f, 1f, 12);
        DetailText(_detail, "Notes", $"<color={UIFactory.HexGood}><b>GOOD FOR</b></color><pos=130><indent=130>{d.GoodFor}</indent>\n<color={UIFactory.HexWarn}><b>WATCH OUT</b></color><pos=130><indent=130>{d.WatchOut}</indent>", 17f, 540f, 90f).paragraphSpacing = 45f;
    }
}

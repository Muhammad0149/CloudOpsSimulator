using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Incident part of the HUD: the live incident list (left), the sandbox chaos buttons,
/// the inspector's repair button and the after-action report.
/// </summary>
public partial class HUDManager
{
    private const int MaxIncidentRows = 4;
    private const float LeftCardsTop = TopBarHeight + 98f; // below the phase card

    private class IncidentRow
    {
        public GameObject Root;
        public Image Stripe;
        public TextMeshProUGUI Text;
        public Button FixButton;
        public Incident Incident;
    }

    private GameObject _incidentCard;
    private TextMeshProUGUI _incidentHeader;
    private readonly IncidentRow[] _incidentRows = new IncidentRow[MaxIncidentRows];
    private GameObject _chaosRow;

    private Button _inspRepairBtn;
    private Button _inspIsolateBtn;

    private GameObject _reportModal;
    private TextMeshProUGUI _reportSummary;
    private TextMeshProUGUI _reportTimeline;
    private TextMeshProUGUI _reportFindings;
    private Button _gameOverReportBtn;

    // ─────────────────────────────────────────────────
    //  Incident List
    // ─────────────────────────────────────────────────

    private void CreateIncidentCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "IncidentCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(0.16f, 0.24f, 0.38f, 0.8f));
        _incidentCard = card.gameObject;
        UIFactory.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -LeftCardsTop), new Vector2(380f, 10f));

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(12, 12, 8, 10);
        vlg.spacing = 6f;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform header = UIFactory.CreateRect("Header", card.transform);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        _incidentHeader = UIFactory.CreateText(header, "Title", "", 14f, TextAlignmentOptions.MidlineLeft);
        _incidentHeader.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(_incidentHeader.rectTransform, 2f, 0f, 84f, 0f);
        Button report = UIFactory.CreateButton(header, "Report", "REPORT", new Color(0.10f, 0.16f, 0.28f, 1f), ToggleReport, 11f);
        UIFactory.Place((RectTransform)report.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(78f, 24f));

        for (int i = 0; i < MaxIncidentRows; i++) _incidentRows[i] = CreateIncidentRow(card.transform);

        RectTransform chaos = UIFactory.CreateRect("Chaos", card.transform);
        chaos.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
        HorizontalLayoutGroup h = chaos.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        AddChaosButton(chaos, "CUT", IncidentType.CableCut);
        AddChaosButton(chaos, "LEAK", IncidentType.MemoryLeak);
        AddChaosButton(chaos, "CRASH", IncidentType.NodeFailure);
        AddChaosButton(chaos, "SPIKE", IncidentType.TrafficSpike);
        AddChaosButton(chaos, "DDoS", IncidentType.DdosBurst);
        AddChaosButton(chaos, "RANSOM", IncidentType.Ransomware);
        _chaosRow = chaos.gameObject;

        _incidentCard.SetActive(false);
    }

    private static void AddChaosButton(Transform parent, string label, IncidentType type)
    {
        Button button = UIFactory.CreateButton(parent, $"Chaos_{type}", label, new Color(0.34f, 0.13f, 0.16f, 1f),
            () => IncidentManager.Instance?.TriggerManual(type), 11f);
        UIFactory.Fill(UIFactory.GetLabel(button).rectTransform, 1f, 0f, 1f, 0f); // six in one row
    }

    private IncidentRow CreateIncidentRow(Transform parent)
    {
        var row = new IncidentRow();
        Image bg = UIFactory.CreatePanel(parent, "Incident", UIFactory.PanelInset);
        bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        row.Root = bg.gameObject;

        // The whole row jumps to the problem.
        Button locate = bg.gameObject.AddComponent<Button>();
        locate.targetGraphic = bg;
        Navigation nav = locate.navigation;
        nav.mode = Navigation.Mode.None;
        locate.navigation = nav;
        UIFactory.AddClickSound(locate);
        locate.onClick.AddListener(() => LocateIncident(row.Incident));

        row.Stripe = UIFactory.CreatePanel(bg.transform, "Stripe", UIFactory.Rose, false, false);
        UIFactory.Place(row.Stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(4f, -12f));

        row.Text = UIFactory.CreateText(bg.transform, "Text", "", 13.5f, TextAlignmentOptions.MidlineLeft);
        row.Text.textWrappingMode = TextWrappingModes.NoWrap;
        row.Text.overflowMode = TextOverflowModes.Ellipsis;
        row.Text.lineSpacing = -4f;
        UIFactory.Fill(row.Text.rectTransform, 15f, 2f, 111f, 2f);

        row.FixButton = UIFactory.CreateButton(bg.transform, "Fix", "FIX", UIFactory.ButtonPrimary,
            () => IncidentManager.Instance?.Respond(row.Incident), 12f);
        UIFactory.Place((RectTransform)row.FixButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(100f, 30f));

        row.Root.SetActive(false);
        return row;
    }

    /// <summary>The fix button of the first incident nobody is fixing yet (tutorial highlight), or null.</summary>
    public RectTransform FirstFixButtonRect
    {
        get
        {
            foreach (var row in _incidentRows)
                if (row != null && row.Incident != null && row.FixButton.gameObject.activeInHierarchy)
                    return (RectTransform)row.FixButton.transform;
            return null;
        }
    }

    private void LocateIncident(Incident inc)
    {
        IncidentManager im = IncidentManager.Instance;
        if (im == null || inc == null || !inc.IsOpen || IsInputBlocked) return;
        im.MarkNoticed(inc);
        if (inc.IsTrafficEvent) return;

        if (Camera.main != null && Camera.main.TryGetComponent<CameraController>(out var cam))
            cam.FocusOn(im.GetPosition(inc));
        BaseNode node = inc.Type == IncidentType.CableCut ? inc.From : inc.Node;
        NodePlacementManager.Instance?.SelectNode(node);
    }

    private void UpdateIncidentCard()
    {
        if (_incidentCard == null) return;
        IncidentManager im = IncidentManager.Instance;
        bool show = im != null && im.IncidentsEnabled && !IsEndScreenShown;
        if (_incidentCard.activeSelf != show) _incidentCard.SetActive(show);
        if (!show) return;

        // Levels with incidents also show the objective card: sit below it.
        float top = LeftCardsTop;
        if (IsActive(_objectiveCard)) top += ((RectTransform)_objectiveCard.transform).rect.height + 10f;
        RectTransform rt = (RectTransform)_incidentCard.transform;
        rt.anchoredPosition = new Vector2(16f, -top);

        int active = 0, warnings = 0;
        foreach (var i in im.Open)
        {
            if (i.IsActive) active++;
            else warnings++;
        }

        string status = active > 0 ? $"<color={UIFactory.HexBad}>● {active} active</color>"
                      : warnings > 0 ? $"<color={UIFactory.HexWarn}>● {warnings} warning{(warnings == 1 ? "" : "s")}</color>"
                      : $"<color={UIFactory.HexGood}>● all systems normal</color>";
        _incidentHeader.text = $"<color={UIFactory.HexAccent}><b>{(im.IsManualMode ? "CHAOS LAB" : "INCIDENTS")}</b></color>  <size=90%>{status}</size>";

        if (_chaosRow.activeSelf != im.IsManualMode) _chaosRow.SetActive(im.IsManualMode);

        int visibleRows = GetVisibleIncidentRows(top);
        PlaceSandboxCard(top + rt.rect.height + 10f);

        for (int r = 0; r < MaxIncidentRows; r++)
        {
            IncidentRow row = _incidentRows[r];
            Incident inc = r < visibleRows && r < im.Open.Count ? im.Open[r] : null;
            row.Incident = inc;
            if (row.Root.activeSelf != (inc != null)) row.Root.SetActive(inc != null);
            if (inc != null) FillIncidentRow(row, inc, im);
        }
    }

    private static void FillIncidentRow(IncidentRow row, Incident inc, IncidentManager im)
    {
        string hex = inc.IsBeingFixed ? UIFactory.HexAccent : inc.IsActive ? UIFactory.HexBad : UIFactory.HexWarn;
        row.Stripe.color = inc.IsBeingFixed ? UIFactory.Accent : inc.IsActive ? UIFactory.Rose : UIFactory.Amber;

        float left = Mathf.Max(0f, inc.PhaseEndsAt - IncidentManager.Now);
        BaseNode sick = inc.Type == IncidentType.Ransomware && inc.IsActive ? inc.Node : null;
        string title = inc.CausedOutage && sick == null ? IncidentManager.GetTitle(IncidentType.NodeFailure) : IncidentManager.GetTitle(inc.Type);
        string detail;
        if (inc.IsBeingFixed) detail = "repair in progress";
        else if (!inc.IsActive) detail = $"starts in {left:F0}s";
        else if (inc.IsTrafficEvent) detail = $"ends in {left:F0}s";
        else if (inc.Type == IncidentType.CableCut) detail = $"recovers alone in {left:F0}s";
        else if (sick != null && !sick.IsFailed) detail = $"locks its data in {Mathf.Max(0f, sick.LocksIn):F0}s";
        else if (inc.Node != null && inc.Node.IsFailed) detail = $"restarts alone in {inc.Node.AutoRestartRemaining:F0}s";
        else detail = inc.Node != null ? $"health {inc.Node.Health:F0}%, falling" : "";

        string second = inc.IsTrafficEvent
            ? (inc.Type == IncidentType.TrafficSpike ? $"x{im.GetMultiplier(inc):0.#} requests on every generator" : "flood of malicious requests")
            : inc.TargetName;
        if (sick != null)
            second += sick.IsLocked ? ": data locked" : sick.IsIsolated ? $" <color={UIFactory.HexAccent}>(isolated)</color>"
                    : sick.SpreadTarget != null ? $" → {sick.SpreadTarget.NodeName} <color={UIFactory.HexMuted}>{Mathf.Max(0f, sick.SpreadIn):F0}s</color>" : "";
        row.Text.text = $"<color={hex}><b>{title}</b></color>  <color={UIFactory.HexMuted}><size=88%>{detail}</size></color>\n<size=92%>{second}</size>";

        bool fixable = !inc.IsTrafficEvent && !inc.IsBeingFixed;
        if (row.FixButton.gameObject.activeSelf != fixable) row.FixButton.gameObject.SetActive(fixable);
        if (!fixable) return;
        if (IncidentManager.OffersIsolation(inc))
        {
            UIFactory.GetLabel(row.FixButton).text = "<b>ISOLATE</b>";
            row.FixButton.interactable = true;
            return;
        }

        string verb = inc.Type == IncidentType.CableCut ? "SPLICE"
                    : inc.Type == IncidentType.Ransomware && inc.Node != null ? (inc.IsActive ? inc.Node.RepairVerb : "CLEAN")
                    : inc.Node != null && inc.Node.IsFailed ? "REPAIR" : "RESTART";
        float cost = im.GetFixCost(inc);
        UIFactory.GetLabel(row.FixButton).text = $"<b>{verb}</b> <size=88%>${cost:N0}</size>";
        row.FixButton.interactable = NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.CanAfford(cost);
    }

    // ─────────────────────────────────────────────────
    //  Inspector: repair button
    // ─────────────────────────────────────────────────

    private void CreateInspectorRepairButton(Transform panel)
    {
        _inspRepairBtn = UIFactory.CreateButton(panel, "Repair", "REPAIR", UIFactory.ButtonPrimary,
            () => NodePlacementManager.Instance?.RepairSelectedNode(), 13f);
        _inspRepairBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        _inspRepairBtn.gameObject.SetActive(false);

        _inspIsolateBtn = UIFactory.CreateButton(panel, "Isolate", "ISOLATE", UIFactory.ButtonSelected,
            () => NodePlacementManager.Instance?.IsolateSelectedNode(), 13f);
        _inspIsolateBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        _inspIsolateBtn.gameObject.SetActive(false);
    }

    private void UpdateInspectorRepairButton(BaseNode n)
    {
        IncidentManager im = IncidentManager.Instance;
        bool isolation = n.IsIsolated || n.CanIsolate;
        if (_inspIsolateBtn.gameObject.activeSelf != isolation) _inspIsolateBtn.gameObject.SetActive(isolation);
        if (isolation)
            UIFactory.GetLabel(_inspIsolateBtn).text = $"<b>{(n.IsIsolated ? "RECONNECT" : "ISOLATE")}</b>  <size=88%>[{GameKeys.Label(GameAction.Isolate)}]</size>";

        string label = null;
        float cost = 0f;

        if (im != null && im.IncidentsEnabled)
        {
            if (n.NeedsRepair)
            {
                cost = n.RepairCost;
                label = n.IsInfected || n.IsLocked ? n.RepairVerb : n.IsFailed || (!n.HasMemoryLeak && !im.HasOpenIncident(n)) ? "REPAIR" : "RESTART";
            }
            else
            {
                Incident cable = im.FindOpenCableIncident(n);
                if (cable != null)
                {
                    cost = im.SpliceCost;
                    label = "SPLICE CUT CABLE";
                }
            }
        }

        if (_inspRepairBtn.gameObject.activeSelf != (label != null)) _inspRepairBtn.gameObject.SetActive(label != null);
        if (label == null) return;
        _inspRepairBtn.interactable = NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.CanAfford(cost);
        UIFactory.GetLabel(_inspRepairBtn).text = $"<b>{label}</b>  <size=88%>${cost:N0}  <color=#A7F3D0>[{GameKeys.Label(GameAction.Repair)}]</color></size>";
    }

    // ─────────────────────────────────────────────────
    //  After-Action Report
    // ─────────────────────────────────────────────────

    private void CreateReportModal(Transform root)
    {
        RectTransform card = CreateModal(root, "IncidentReport", 960f, out _reportModal);
        // It can open on top of an end screen, which must not shine through.
        _reportModal.GetComponent<Image>().color = new Color(UIFactory.Backdrop.r, UIFactory.Backdrop.g, UIFactory.Backdrop.b, 0.97f);

        ModalText(card, "Title", "<b>AFTER-ACTION REPORT</b>", 28f);
        _reportSummary = ModalText(card, "Summary", "", 15f);
        _reportSummary.lineSpacing = 12f;
        Divider(card);
        _reportTimeline = ModalText(card, "Timeline", "", 14f, TextAlignmentOptions.TopLeft);
        _reportTimeline.lineSpacing = 14f;
        _reportTimeline.textWrappingMode = TextWrappingModes.NoWrap;
        Divider(card);
        ModalText(card, "FindingsTitle", $"<color={UIFactory.HexAccent}><b>WHAT TO CHANGE IN THE DESIGN</b></color>", 14f, TextAlignmentOptions.TopLeft);
        _reportFindings = ModalText(card, "Findings", "", 14.5f, TextAlignmentOptions.TopLeft);
        _reportFindings.lineSpacing = 8f;
        _reportFindings.paragraphSpacing = 10f;

        RectTransform row = ModalButtonRow(card);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        Button close = UIFactory.CreateButton(row, "Close", "CLOSE", new Color(0.08f, 0.22f, 0.40f, 1f), CloseReport, 16f);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;
    }

    /// <summary>Opens or closes the report. Works during play, from the pause menu and from end screens.</summary>
    public void ToggleReport()
    {
        if (IsActive(_reportModal))
        {
            CloseReport();
            return;
        }
        IncidentManager im = IncidentManager.Instance;
        if (_reportModal == null || im == null || !im.IncidentsEnabled || IsActive(_briefingModal) || IsActive(_helpModal)) return;

        _reportSummary.text = IncidentReport.BuildSummary(im);
        _reportTimeline.text = im.History.Count > 0 ? IncidentReport.BuildTimeline(im) : "";
        _reportFindings.text = IncidentReport.BuildFindings(im);
        OpenModal(_reportModal);
    }

    private void CloseReport() => CloseModal(_reportModal); // whatever was open underneath stays open
}

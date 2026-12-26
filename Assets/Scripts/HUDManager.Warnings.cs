using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Early warning part of the HUD: a list on the right that says what is about to go wrong,
/// with a button that does something about it. Hidden while there is nothing to warn about.
/// </summary>
public partial class HUDManager
{
    private const int MaxWarningRows = 4;
    private const float WarningRowHeight = 64f;
    private const float WarningCardWidth = 360f;

    private class WarningRow
    {
        public GameObject Root;
        public Image Stripe;
        public TextMeshProUGUI Text;
        public Button FixButton;
        public EarlyWarning Warning;
    }

    private GameObject _warningCard;
    private TextMeshProUGUI _warningHeader;
    private readonly WarningRow[] _warningRows = new WarningRow[MaxWarningRows];

    private void CreateWarningCard(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "WarningCard", UIFactory.Panel);
        UIFactory.AddOutline(card, new Color(UIFactory.Accent.r, UIFactory.Accent.g, UIFactory.Accent.b, 0.45f));
        _warningCard = card.gameObject;
        UIFactory.Place(card.rectTransform, Vector2.one, Vector2.one, Vector2.one, new Vector2(-16f, -TopBarHeight - 12f), new Vector2(WarningCardWidth, 10f));

        VerticalLayoutGroup vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(12, 12, 8, 10);
        vlg.spacing = 6f;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _warningHeader = UIFactory.CreateText(card.transform, "Title", "", 14f, TextAlignmentOptions.MidlineLeft);
        _warningHeader.textWrappingMode = TextWrappingModes.NoWrap;
        _warningHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

        for (int i = 0; i < MaxWarningRows; i++) _warningRows[i] = CreateWarningRow(card.transform);
        _warningCard.SetActive(false);
    }

    private WarningRow CreateWarningRow(Transform parent)
    {
        var row = new WarningRow();
        Image bg = UIFactory.CreatePanel(parent, "Warning", UIFactory.PanelInset);
        bg.gameObject.AddComponent<LayoutElement>().preferredHeight = WarningRowHeight;
        row.Root = bg.gameObject;

        // The whole row jumps to the service.
        Button locate = bg.gameObject.AddComponent<Button>();
        locate.targetGraphic = bg;
        locate.navigation = new Navigation { mode = Navigation.Mode.None };
        UIFactory.AddClickSound(locate);
        locate.onClick.AddListener(() => LocateNode(row.Warning?.Node));

        row.Stripe = UIFactory.CreatePanel(bg.transform, "Stripe", UIFactory.Amber, false, false);
        UIFactory.Place(row.Stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(4f, -12f));

        row.Text = UIFactory.CreateText(bg.transform, "Text", "", 13.5f, TextAlignmentOptions.MidlineLeft);
        row.Text.textWrappingMode = TextWrappingModes.NoWrap;
        row.Text.overflowMode = TextOverflowModes.Ellipsis;
        row.Text.lineSpacing = -4f;
        UIFactory.Fill(row.Text.rectTransform, 15f, 2f, 118f, 2f);

        row.FixButton = UIFactory.CreateButton(bg.transform, "Fix", "FIX", UIFactory.ButtonPrimary, () => ApplyFix(row.Warning), 12f);
        UIFactory.Place((RectTransform)row.FixButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(108f, 32f));

        row.Root.SetActive(false);
        return row;
    }

    /// <summary>Moves the camera to a service and selects it.</summary>
    private void LocateNode(BaseNode node)
    {
        if (node == null || IsInputBlocked) return;
        if (Camera.main != null && Camera.main.TryGetComponent<CameraController>(out var cam)) cam.FocusOn(node.transform.position);
        NodePlacementManager.Instance?.SelectNode(node);
    }

    private void ApplyFix(EarlyWarning w)
    {
        if (w == null || IsInputBlocked) return;
        switch (w.Fix)
        {
            case WarningFix.Repair:
                if (w.Node != null && w.Node.TryRepair()) EarlyWarnings.Instance?.OnFixed(w);
                break;
            case WarningFix.Upgrade:
                if (w.Node != null && w.Node.TryUpgrade()) EarlyWarnings.Instance?.OnFixed(w);
                break;
            case WarningFix.AddService:
                NodePlacementManager npm = NodePlacementManager.Instance;
                if (w.Node == null || npm == null) break;
                LocateNode(w.Node);
                int service = NodePlacementManager.GetServiceIndex(w.Node);
                if (npm.ArmedIndex != service) npm.SelectNodeToPlace(service);
                break;
            case WarningFix.Show:
                LocateNode(w.Node);
                break;
            case WarningFix.Details:
                OpenMetrics(w.Kind == WarningKind.Money ? MetricsView.Tab.Finances : MetricsView.Tab.Performance);
                break;
        }
    }

    private void UpdateWarningCard()
    {
        if (_warningCard == null) return;
        EarlyWarnings ew = EarlyWarnings.Instance;
        int count = ew != null && !IsEndScreenShown ? ew.Current.Count : 0;

        // Between the traffic card and the inspector (or the dock); the inspector grows with its contents.
        float top = TopBarHeight + 12f;
        if (IsActive(_trafficCard)) top += ((RectTransform)_trafficCard.transform).rect.height + 10f;
        float bottom = DockHeight + 56f;
        if (IsActive(_inspectorPanel)) bottom += ((RectTransform)_inspectorPanel.transform).rect.height + 10f;
        float free = ((RectTransform)OverlayCanvas.transform).rect.height - top - bottom - 40f;
        int rows = Mathf.Clamp(Mathf.FloorToInt(free / (WarningRowHeight + 6f)), 0, Mathf.Min(count, MaxWarningRows));

        if (_warningCard.activeSelf != rows > 0) _warningCard.SetActive(rows > 0);
        if (rows == 0) return;

        ((RectTransform)_warningCard.transform).anchoredPosition = new Vector2(-16f, -top);
        string more = count > rows ? $"  <color={UIFactory.HexMuted}><size=90%>+{count - rows} more</size></color>" : "";
        _warningHeader.text = $"<color={UIFactory.HexAccent}><b>EARLY WARNINGS</b></color>{more}";
        for (int i = 0; i < MaxWarningRows; i++)
        {
            WarningRow row = _warningRows[i];
            row.Warning = i < rows ? ew.Current[i] : null;
            if (row.Root.activeSelf != i < rows) row.Root.SetActive(i < rows);
            if (row.Warning != null) FillWarningRow(row, row.Warning);
        }
    }

    private static void FillWarningRow(WarningRow row, EarlyWarning w)
    {
        row.Stripe.color = w.IsHappening ? UIFactory.Rose : UIFactory.Amber;
        string hex = w.IsHappening ? UIFactory.HexBad : UIFactory.HexWarn;
        row.Text.text = $"<b>{w.Subject}</b>\n<color={hex}>{char.ToUpper(w.Message[0])}{w.Message.Substring(1)}</color>\n<size=92%><color={UIFactory.HexMuted}>{w.Advice}</color></size>";

        string label = w.Fix switch
        {
            WarningFix.Repair => $"<b>REPAIR</b> <size=88%>${w.FixCost:N0}</size>",
            WarningFix.Upgrade => $"<b>UPGRADE</b> <size=88%>${w.FixCost:N0}</size>",
            WarningFix.AddService => $"<b>ADD</b> <size=88%>${w.FixCost:N0}</size>",
            WarningFix.Show => "<b>SHOW</b>",
            _ => "<b>DETAILS</b>"
        };
        TextMeshProUGUI text = UIFactory.GetLabel(row.FixButton);
        if (text.text != label) text.text = label;
        row.FixButton.interactable = w.FixCost <= 0f || NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.CanAfford(w.FixCost);
    }
}

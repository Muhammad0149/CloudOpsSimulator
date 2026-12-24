using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Hover tooltip for nodes. Raycasts each frame (OnMouseEnter does not fire under
/// the new Input System), drives the node hover glow, auto-sizes the panel to its
/// text and keeps it on screen.
/// </summary>
public class TooltipManager : MonoBehaviour
{
    public static TooltipManager Instance;

    public TextMeshProUGUI TooltipText;
    public GameObject TooltipPanel;

    [Header("Layout")]
    public float MaxWidth = 340f;
    public Vector2 Padding = new Vector2(14f, 10f);
    public Vector2 CursorOffset = new Vector2(22f, -22f);

    private BaseNode _hovered;
    private RectTransform _panelRt;
    private Canvas _canvas;
    private string _externalText;

    private void Awake()
    {
        Instance = this;
        if (TooltipText != null)
        {
            if (TMP_Settings.defaultFontAsset != null) TooltipText.font = TMP_Settings.defaultFontAsset;
            TooltipText.fontSize = 15f;
            TooltipText.alignment = TextAlignmentOptions.TopLeft;
            TooltipText.textWrappingMode = TextWrappingModes.Normal;
            TooltipText.raycastTarget = false;
            TooltipText.richText = true;

            RectTransform trt = TooltipText.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(Padding.x, Padding.y);
            trt.offsetMax = new Vector2(-Padding.x, -Padding.y);
        }

        if (TooltipPanel != null)
        {
            _panelRt = TooltipPanel.GetComponent<RectTransform>();
            _canvas = TooltipPanel.GetComponentInParent<Canvas>();
            if (_panelRt != null)
            {
                _panelRt.anchorMin = Vector2.zero;
                _panelRt.anchorMax = Vector2.zero;
                _panelRt.pivot = new Vector2(0f, 1f);
            }

            if (TooltipPanel.TryGetComponent<UnityEngine.UI.Image>(out var img))
            {
                img.raycastTarget = false;
                img.sprite = UIFactory.RoundedSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.color = new Color(0.03f, 0.05f, 0.10f, 0.96f);
                if (img.GetComponent<UnityEngine.UI.Outline>() == null)
                    UIFactory.AddOutline(img, new Color(0.22f, 0.74f, 0.97f, 0.45f));
            }

            if (TooltipPanel.TryGetComponent<CanvasGroup>(out var cg))
            {
                cg.blocksRaycasts = false;
            }
        }

        HideTooltip();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || Camera.main == null) return;

        Vector2 mousePos = mouse.position.ReadValue();
        BaseNode hitNode = null;

        bool blocked = HUDManager.Instance != null && HUDManager.Instance.IsInputBlocked;
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (!blocked && !overUI)
        {
            Ray ray = Camera.main.ScreenPointToRay(mousePos);
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                hitNode = hit.collider.GetComponentInParent<BaseNode>();
            }
        }

        SetHovered(hitNode);

        if (hitNode != null)
        {
            ShowTooltip(BuildNodeTooltip(hitNode));
        }
        else if (!string.IsNullOrEmpty(_externalText) && !blocked)
        {
            ShowTooltip(_externalText);
        }
        else
        {
            HideTooltip();
        }

        if (TooltipPanel != null && TooltipPanel.activeSelf) PositionAt(mousePos);
    }

    private void SetHovered(BaseNode node)
    {
        if (_hovered == node) return;
        if (_hovered != null) _hovered.SetHovered(false);
        _hovered = node;
        if (_hovered != null) _hovered.SetHovered(true);
    }

    private static string BuildNodeTooltip(BaseNode n)
    {
        var sb = new System.Text.StringBuilder(256);
        sb.Append($"<color={UIFactory.Hex(n.NodeColor)}><b>{n.NodeName}</b></color>");
        if (n.PurchaseCost > 0) sb.Append($"  <color={UIFactory.HexGold}><size=85%>T{n.Tier}</size></color>");
        sb.Append($"  <color={UIFactory.HexDim}><size=80%>{n.Category.ToString().ToUpper()}</size></color>");

        if (!string.IsNullOrEmpty(n.Description))
            sb.Append($"\n<size=85%><color={UIFactory.HexMuted}>{n.Description}</color></size>");

        if (n is TrafficGeneratorNode gen)
        {
            sb.Append($"\n<color={UIFactory.HexMuted}>Emitting:</color> <b>{gen.RequestsPerSecond:F1} req/s</b>");
        }
        else
        {
            Color load = UIFactory.LoadColor(n.QueueFill);
            sb.Append($"\n<color={UIFactory.HexMuted}>Queue</color> <color={UIFactory.Hex(load)}><b>{n.CurrentQueueCount}/{n.MaxQueueCapacity}</b></color>");
            sb.Append($"   <color={UIFactory.HexMuted}>Rate</color> <b>{n.EffectiveProcessingRate:F1}/s</b>");
            if (n.PurchaseCost > 0)
                sb.Append($"   <color={UIFactory.HexMuted}>Upkeep</color> <b>${n.GetCurrentUpkeepPerMinute():F0}/m</b>");
        }

        string health = n.GetHealthText();
        if (!string.IsNullOrEmpty(health)) sb.Append($"\n{health}");

        string mix = n.GetTrafficMixText(false);
        if (!string.IsNullOrEmpty(mix)) sb.Append($"\n{mix}");

        int outs = n.ValidOutputCount;
        if (!n.IsTerminal)
        {
            sb.Append(outs == 0
                ? $"\n<color={UIFactory.HexWarn}>No outputs — drag to another node to wire it</color>"
                : $"\n<color={UIFactory.HexDim}>Outputs: {outs}</color>");
        }

        sb.Append($"\n<size=80%><color={UIFactory.HexDim}>Click select · Drag wire · Right-click menu</color></size>");
        return sb.ToString();
    }

    private void PositionAt(Vector2 screenPos)
    {
        if (_panelRt == null) return;

        float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
        Vector2 canvasSize = new Vector2(Screen.width, Screen.height) / scale;
        Vector2 pos = screenPos / scale + CursorOffset;
        Vector2 size = _panelRt.sizeDelta;

        // Flip to the other side of the cursor when it would leave the screen.
        if (pos.x + size.x > canvasSize.x - 4f) pos.x = screenPos.x / scale - CursorOffset.x - size.x;
        if (pos.y - size.y < 4f) pos.y = screenPos.y / scale - CursorOffset.y + size.y;
        pos.x = Mathf.Clamp(pos.x, 4f, Mathf.Max(4f, canvasSize.x - size.x - 4f));
        pos.y = Mathf.Clamp(pos.y, size.y + 4f, canvasSize.y - 4f);

        _panelRt.anchoredPosition = pos;
    }

    /// <summary>Shows a tooltip for UI elements (dock buttons). Pass null to clear.</summary>
    public void SetExternalTooltip(string text)
    {
        _externalText = text;
    }

    public void ShowTooltip(string text)
    {
        if (TooltipText == null || TooltipPanel == null) return;

        if (TooltipText.text != text)
        {
            TooltipText.text = text;
            Vector2 pref = TooltipText.GetPreferredValues(text, MaxWidth - Padding.x * 2f, 0f);
            float w = Mathf.Min(MaxWidth, pref.x + Padding.x * 2f + 2f);
            Vector2 wrapped = TooltipText.GetPreferredValues(text, w - Padding.x * 2f, 0f);
            if (_panelRt != null) _panelRt.sizeDelta = new Vector2(w, wrapped.y + Padding.y * 2f);
        }

        if (!TooltipPanel.activeSelf) TooltipPanel.SetActive(true);
        TooltipPanel.transform.SetAsLastSibling();
    }

    public void HideTooltip()
    {
        if (TooltipPanel != null && TooltipPanel.activeSelf)
        {
            TooltipPanel.SetActive(false);
        }
    }
}

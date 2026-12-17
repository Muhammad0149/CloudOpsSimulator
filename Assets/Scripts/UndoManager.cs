using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tracks recent player actions and supports Ctrl+Z undo for placement,
/// wiring and upgrades. Undoing a purchase gives a full refund only within a
/// short window, so undo can't be used as a free "sell at 100%" button.
/// </summary>
public class UndoManager : MonoBehaviour
{
    public static UndoManager Instance;

    public enum ActionType { Place, Wire, Upgrade }

    [Tooltip("Seconds after buying/upgrading during which Ctrl+Z gives a full refund.")]
    public float RefundWindowSeconds = 10f;

    public class UndoAction
    {
        public ActionType Type;
        public float Timestamp;
        // Placement
        public GameObject PlacedObject;
        public float PlacementCost;
        // Wiring
        public BaseNode WireFrom;
        public BaseNode WireTo;
        // Upgrade
        public BaseNode UpgradedNode;
        public float UpgradeCost;
        public int PreviousTier;
        public int PreviousQueueCapacity;
        public float PreviousProcessingRate;
    }

    private readonly List<UndoAction> _history = new List<UndoAction>();
    private const int MaxHistory = 50;

    public bool HasHistory => _history.Count > 0;

    private void Awake() => Instance = this;

    // ─── Record Methods ──────────────────────────────

    private void Push(UndoAction action)
    {
        action.Timestamp = Time.unscaledTime;
        _history.Add(action);
        if (_history.Count > MaxHistory) _history.RemoveAt(0);
    }

    public void RecordPlacement(GameObject placed, float cost)
    {
        Push(new UndoAction { Type = ActionType.Place, PlacedObject = placed, PlacementCost = cost });
    }

    public void RecordWire(BaseNode from, BaseNode to)
    {
        Push(new UndoAction { Type = ActionType.Wire, WireFrom = from, WireTo = to });
    }

    public void RecordUpgrade(BaseNode node, float cost, int prevTier, int prevQueue, float prevRate)
    {
        Push(new UndoAction
        {
            Type = ActionType.Upgrade,
            UpgradedNode = node,
            UpgradeCost = cost,
            PreviousTier = prevTier,
            PreviousQueueCapacity = prevQueue,
            PreviousProcessingRate = prevRate
        });
    }

    // ─── Undo ────────────────────────────────────────

    public bool Undo()
    {
        // Skip entries whose objects no longer exist (sold, auto-scaled away, ...)
        while (_history.Count > 0)
        {
            UndoAction action = _history[_history.Count - 1];
            _history.RemoveAt(_history.Count - 1);

            bool stillValid = action.Type switch
            {
                ActionType.Place => action.PlacedObject != null,
                ActionType.Wire => action.WireFrom != null && action.WireTo != null && action.WireFrom.OutputNodes.Contains(action.WireTo),
                ActionType.Upgrade => action.UpgradedNode != null && action.UpgradedNode.Tier == action.PreviousTier + 1,
                _ => false
            };
            if (!stillValid) continue;

            bool expired = Time.unscaledTime - action.Timestamp > RefundWindowSeconds;
            if (expired && action.Type != ActionType.Wire)
            {
                HUDManager.Instance?.ShowAlert($"Too late to undo (>{RefundWindowSeconds:F0}s). Use Decommission instead.", AlertType.Warning);
                _history.Clear();
                return false;
            }

            switch (action.Type)
            {
                case ActionType.Place: UndoPlacement(action); break;
                case ActionType.Wire: UndoWire(action); break;
                case ActionType.Upgrade: UndoUpgrade(action); break;
            }
            return true;
        }

        HUDManager.Instance?.ShowAlert("Nothing to undo", AlertType.Info);
        return false;
    }

    private void UndoPlacement(UndoAction action)
    {
        BaseNode node = action.PlacedObject.GetComponent<BaseNode>();
        string name = node != null ? node.NodeName : "Node";

        if (node != null)
        {
            NodePlacementManager.Instance?.NotifyNodeRemoved(node);
            BaseNode.RemoveFromTopology(node);
        }

        Destroy(action.PlacedObject);
        NetworkTelemetry.Instance?.Refund(action.PlacementCost);

        HUDManager.Instance?.ShowAlert($"Undo: {name} removed (+${action.PlacementCost:N0})", AlertType.Info);
        Debug.Log($"[UNDO] Removed {name}, refunded ${action.PlacementCost:N0}");
    }

    private void UndoWire(UndoAction action)
    {
        action.WireFrom.DisconnectFrom(action.WireTo);
        HUDManager.Instance?.ShowAlert($"Undo: {action.WireFrom.NodeName} → {action.WireTo.NodeName} disconnected", AlertType.Info);
        HUDManager.Instance?.UpdateNodeInspector();
    }

    private void UndoUpgrade(UndoAction action)
    {
        BaseNode node = action.UpgradedNode;
        node.Tier = action.PreviousTier;
        node.MaxQueueCapacity = action.PreviousQueueCapacity;
        node.ProcessingRatePerSecond = action.PreviousProcessingRate;
        node.RefreshLabel();

        NetworkTelemetry.Instance?.Refund(action.UpgradeCost);

        HUDManager.Instance?.ShowAlert($"Undo: {node.NodeName} back to T{action.PreviousTier} (+${action.UpgradeCost:N0})", AlertType.Info);
        HUDManager.Instance?.UpdateNodeInspector();
    }

    // ─── Input Handling ──────────────────────────────

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (HUDManager.Instance != null && HUDManager.Instance.IsInputBlocked) return;

        bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        if (ctrl && kb.zKey.wasPressedThisFrame)
        {
            Undo();
        }
    }
}

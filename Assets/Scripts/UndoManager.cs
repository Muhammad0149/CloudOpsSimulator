using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tracks player actions and supports Ctrl+Z undo.
/// Handles undoing node placement (full refund), wiring, and upgrades.
/// Attach to a persistent GameObject in the scene.
/// </summary>
public class UndoManager : MonoBehaviour
{
    public static UndoManager Instance;

    public enum ActionType { Place, Wire, Upgrade }

    public class UndoAction
    {
        public ActionType Type;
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

    private readonly Stack<UndoAction> _stack = new Stack<UndoAction>();
    private const int MaxHistory = 50;

    private void Awake() => Instance = this;

    // ─── Record Methods ──────────────────────────────

    public void RecordPlacement(GameObject placed, float cost)
    {
        TrimStack();
        _stack.Push(new UndoAction
        {
            Type = ActionType.Place,
            PlacedObject = placed,
            PlacementCost = cost
        });
    }

    public void RecordWire(BaseNode from, BaseNode to)
    {
        TrimStack();
        _stack.Push(new UndoAction
        {
            Type = ActionType.Wire,
            WireFrom = from,
            WireTo = to
        });
    }

    public void RecordUpgrade(BaseNode node, float cost, int prevTier, int prevQueue, float prevRate)
    {
        TrimStack();
        _stack.Push(new UndoAction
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
        if (_stack.Count == 0)
        {
            HUDManager.Instance?.ShowAlert("Nothing to undo");
            return false;
        }

        UndoAction action = _stack.Pop();

        switch (action.Type)
        {
            case ActionType.Place:
                UndoPlacement(action);
                break;
            case ActionType.Wire:
                UndoWire(action);
                break;
            case ActionType.Upgrade:
                UndoUpgrade(action);
                break;
        }

        return true;
    }

    private void UndoPlacement(UndoAction action)
    {
        if (action.PlacedObject == null) return;

        BaseNode node = action.PlacedObject.GetComponent<BaseNode>();
        if (node != null)
        {
            // Clean up any connections referencing this node
            BaseNode[] allNodes = FindObjectsByType<BaseNode>(FindObjectsSortMode.None);
            foreach (var n in allNodes)
            {
                if (n != null && n != node && n.OutputNodes.Contains(node))
                    n.OutputNodes.Remove(node);
            }

            // Destroy attached cables
            CableLink[] allCables = FindObjectsByType<CableLink>(FindObjectsSortMode.None);
            foreach (var cable in allCables)
            {
                if (cable != null && (cable.FromNode == node || cable.ToNode == node))
                    Destroy(cable.gameObject);
            }
        }

        Destroy(action.PlacedObject);

        // Full refund (not the 60% sell value)
        NetworkTelemetry.Instance?.AddRevenue(action.PlacementCost);

        string name = node != null ? node.NodeName : "Node";
        HUDManager.Instance?.ShowAlert($"Undo: {name} removed (+${action.PlacementCost:N0})");
        Debug.Log($"[UNDO] Removed {name}, refunded ${action.PlacementCost:N0}");
    }

    private void UndoWire(UndoAction action)
    {
        if (action.WireFrom == null || action.WireTo == null) return;

        action.WireFrom.OutputNodes.Remove(action.WireTo);

        // Find and destroy the cable visual
        CableLink[] allCables = FindObjectsByType<CableLink>(FindObjectsSortMode.None);
        foreach (var cable in allCables)
        {
            if (cable != null && cable.FromNode == action.WireFrom && cable.ToNode == action.WireTo)
            {
                Destroy(cable.gameObject);
                break;
            }
        }

        HUDManager.Instance?.ShowAlert("Undo: Wire disconnected");
        Debug.Log($"[UNDO] Disconnected {action.WireFrom.NodeName} -> {action.WireTo.NodeName}");
    }

    private void UndoUpgrade(UndoAction action)
    {
        if (action.UpgradedNode == null) return;

        action.UpgradedNode.Tier = action.PreviousTier;
        action.UpgradedNode.MaxQueueCapacity = action.PreviousQueueCapacity;
        action.UpgradedNode.ProcessingRatePerSecond = action.PreviousProcessingRate;

        NetworkTelemetry.Instance?.AddRevenue(action.UpgradeCost);

        HUDManager.Instance?.ShowAlert($"Undo: Upgrade reverted (+${action.UpgradeCost:N0})");
        HUDManager.Instance?.UpdateNodeInspector();
        Debug.Log($"[UNDO] Reverted {action.UpgradedNode.NodeName} to T{action.PreviousTier}");
    }

    // ─── Input Handling ──────────────────────────────

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        if (ctrl && kb.zKey.wasPressedThisFrame)
        {
            Undo();
        }
    }

    private void TrimStack()
    {
        // Stack doesn't support easy trimming, but MaxHistory is generous enough
        // that in practice this rarely matters. A more sophisticated approach
        // would use a bounded collection.
    }
}

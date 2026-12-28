using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Player input for building the topology: arming/placing nodes (dock or hotkeys),
/// selecting, click- or drag-wiring with architectural validation, and the
/// right-click context menu (upgrade / disconnect / decommission).
/// </summary>
public class NodePlacementManager : MonoBehaviour
{
    public static NodePlacementManager Instance { get; private set; }

    public const int NodeTypeCount = 17;

    [Header("Core Node Prefabs (Keys 1-8)")]
    public GameObject ClientGeneratorPrefab; // 0
    public GameObject LoadBalancerPrefab;     // 1
    public GameObject ComputePrefab;          // 2
    public GameObject FirewallPrefab;         // 3
    public GameObject CdnPrefab;              // 4
    public GameObject StoragePrefab;          // 5
    public GameObject DatabasePrefab;         // 6
    public GameObject CachePrefab;            // 7

    [Header("Advanced Node Prefabs (Keys 9, 0, Y-K)")]
    public GameObject MessageQueuePrefab;     // 8
    public GameObject GpuClusterPrefab;       // 9
    public GameObject SearchEnginePrefab;     // 10
    public GameObject AuthPrefab;             // 11
    public GameObject ApiGatewayPrefab;       // 12
    public GameObject ServerlessPrefab;       // 13
    public GameObject DeadLetterQueuePrefab;  // 14
    public GameObject PubSubPrefab;           // 15
    public GameObject ReadReplicaPrefab;      // 16

    [Header("Wiring Visuals")]
    public Material CableMaterial;

    [Header("Placement")]
    [Tooltip("Minimum distance between two nodes.")]
    public float MinNodeSpacing = 1.5f;

    private BaseNode _selectedSourceNode;
    private int _armedIndex = -1;
    private GameObject _armedPrefab = null;

    public int ArmedIndex => _armedIndex;
    public BaseNode SelectedNode => _selectedSourceNode;

    // Ghost preview
    private GameObject _ghostPreview;
    private int _ghostIndex = -1;
    private Material _ghostMaterial;

    // Drag-to-wire
    private BaseNode _dragSourceNode;
    private Vector2 _dragStartScreenPos;
    private bool _isDragging = false;
    private LineRenderer _dragLine;
    private const float DragThreshold = 12f; // pixels
    private bool _mouseDownOnNode = false;

    // Right-click context menu
    private GameObject _contextMenu;
    private BaseNode _contextNode;

    private static readonly string[] NodeNames =
    {
        "Traffic Generator", "Load Balancer", "Compute Node", "Firewall", "CDN", "Storage", "Database", "Cache",
        "Message Queue", "GPU Cluster", "Search Engine", "Identity Provider", "API Gateway", "Serverless Function",
        "Dead-Letter Queue", "Pub/Sub Topic", "Read Replica"
    };

    private static readonly float[] DefaultCosts =
    {
        0f, 150f, 200f, 150f, 250f, 300f, 350f, 200f, 200f, 400f, 300f, 220f, 200f, 100f, 180f, 220f, 250f
    };

    private void Awake()
    {
        Instance = this;
    }

    public GameObject GetPrefabByIndex(int index)
    {
        switch (index)
        {
            case 0: return ClientGeneratorPrefab;
            case 1: return LoadBalancerPrefab;
            case 2: return ComputePrefab;
            case 3: return FirewallPrefab;
            case 4: return CdnPrefab;
            case 5: return StoragePrefab;
            case 6: return DatabasePrefab;
            case 7: return CachePrefab;
            case 8: return MessageQueuePrefab;
            case 9: return GpuClusterPrefab;
            case 10: return SearchEnginePrefab;
            case 11: return AuthPrefab;
            case 12: return ApiGatewayPrefab;
            case 13: return ServerlessPrefab;
            case 14: return DeadLetterQueuePrefab;
            case 15: return PubSubPrefab;
            case 16: return ReadReplicaPrefab;
            default: return null;
        }
    }

    public static float GetDefaultCostForIndex(int index) =>
        index >= 0 && index < DefaultCosts.Length ? DefaultCosts[index] : 200f;

    public string GetNodeNameByIndex(int index) => GetServiceName(index);

    public static string GetServiceName(int index) =>
        index >= 0 && index < NodeNames.Length ? NodeNames[index] : "Node";

    /// <summary>
    /// The price actually charged for a node type. Reads the prefab but applies the same
    /// default-cost logic as <see cref="BaseNode.Awake"/>, so the affordability check and
    /// the deduction always agree.
    /// </summary>
    public float GetCostForIndex(int index)
    {
        GameObject prefab = GetPrefabByIndex(index);
        BaseNode prefabNode = prefab != null ? prefab.GetComponent<BaseNode>() : null;
        return prefabNode != null ? prefabNode.GetEffectivePurchaseCost() : GetDefaultCostForIndex(index);
    }

    public GameObject CreateProceduralNodeInstance(int index, Vector3 position)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.transform.position = position;
        obj.name = GetNodeNameByIndex(index);

        switch (index)
        {
            case 0: obj.AddComponent<TrafficGeneratorNode>(); break;
            case 1: obj.AddComponent<LoadBalancerNode>(); break;
            case 2: obj.AddComponent<ComputeNode>(); break;
            case 3: obj.AddComponent<FirewallNode>(); break;
            case 4: obj.AddComponent<CDNNode>(); break;
            case 5: obj.AddComponent<StorageNode>(); break;
            case 6: obj.AddComponent<DatabaseNode>(); break;
            case 7: obj.AddComponent<CacheNode>(); break;
            case 8: obj.AddComponent<MessageQueueNode>(); break;
            case 9: obj.AddComponent<GPUClusterNode>(); break;
            case 10: obj.AddComponent<SearchEngineNode>(); break;
            case 11: obj.AddComponent<AuthNode>(); break;
            case 12: obj.AddComponent<ApiGatewayNode>(); break;
            case 13: obj.AddComponent<ServerlessNode>(); break;
            case 14: obj.AddComponent<DeadLetterQueueNode>(); break;
            case 15: obj.AddComponent<PubSubNode>(); break;
            case 16: obj.AddComponent<ReadReplicaNode>(); break;
            default: obj.AddComponent<ComputeNode>(); break;
        }

        return obj;
    }

    /// <summary>
    /// Arms or toggles a node type for placement. Called by dock buttons or hotkeys.
    /// </summary>
    public void SelectNodeToPlace(int index)
    {
        if (index < 0 || index >= NodeTypeCount) return;

        if (CampaignManager.Instance != null && !CampaignManager.Instance.IsNodeAllowed(index))
        {
            HUDManager.Instance?.ShowError($"{GetNodeNameByIndex(index)} is locked in this scenario", AlertType.Warning);
            return;
        }

        if (_armedIndex == index)
        {
            SoundManager.Play(Sound.UiBack);
            CancelPlacement();
            return;
        }

        if (TutorialManager.Instance != null && !TutorialManager.Instance.AllowArm(index, out string tutorialReason))
        {
            HUDManager.Instance?.ShowError(tutorialReason, AlertType.Info);
            return;
        }

        ClearSelection();
        HideContextMenu();

        SoundManager.Play(Sound.UiClick);
        _armedIndex = index;
        _armedPrefab = GetPrefabByIndex(index);

        HUDManager.Instance?.SetActiveDockSlot(_armedIndex);
    }

    public void CancelPlacement()
    {
        _armedIndex = -1;
        _armedPrefab = null;
        HUDManager.Instance?.SetActiveDockSlot(-1);
        DestroyGhost();
    }

    private void Update()
    {
        bool blocked = HUDManager.Instance != null && HUDManager.Instance.IsInputBlocked;
        if (blocked || (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver))
        {
            if (_ghostPreview != null) _ghostPreview.SetActive(false);
            if (_isDragging) EndDrag();
            _mouseDownOnNode = false;
            if (_dragLine != null) _dragLine.enabled = false;
            return;
        }

        HandleKeyboardInput();
        HandleMouseInput();
        UpdateGhostPreview();
        UpdateWireLine();
    }

    private void HandleKeyboardInput()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Ctrl is reserved for shortcuts such as Ctrl+Z
        if (GameKeys.CtrlHeld) return;

        for (int i = 0; i < NodeTypeCount; i++)
            if (GameKeys.Down(GameKeys.Build(i))) SelectNodeToPlace(i);

        if (GameKeys.Down(GameAction.Sell) && _selectedSourceNode != null)
        {
            SellSelectedNode();
        }

        if (GameKeys.Down(GameAction.Repair)) RepairSelectedNode();
        if (GameKeys.Down(GameAction.Isolate)) IsolateSelectedNode();

        if (kb.escapeKey.wasPressedThisFrame)
        {
            bool hadSomething = _armedIndex >= 0 || _selectedSourceNode != null || _contextMenu != null;
            CancelAll();
            if (hadSomething) SoundManager.Play(Sound.UiBack);
            else HUDManager.Instance?.TogglePauseMenu();
        }
    }

    private bool PointerOverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private bool RaycastScene(out RaycastHit hit)
    {
        hit = default;
        if (Camera.main == null || Mouse.current == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        return Physics.Raycast(ray, out hit, 500f);
    }

    private void HandleMouseInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        // Right click: context menu on node, or cancel
        if (mouse.rightButton.wasPressedThisFrame)
        {
            if (!PointerOverUI && _armedIndex < 0 && RaycastScene(out RaycastHit hit))
            {
                BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();
                if (hitNode != null)
                {
                    ShowContextMenu(hitNode, mouse.position.ReadValue());
                    return;
                }
            }
            if (_armedIndex >= 0 || _selectedSourceNode != null) SoundManager.Play(Sound.UiBack);
            CancelAll();
            return;
        }

        // Left mouse button DOWN
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (PointerOverUI) return;
            HideContextMenu();

            if (!RaycastScene(out RaycastHit hit)) return;
            BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();

            if (_armedIndex >= 0)
            {
                TryPlaceArmedNode(hit, hitNode);
            }
            else if (hitNode != null)
            {
                _mouseDownOnNode = true;
                _dragSourceNode = hitNode;
                _dragStartScreenPos = mouse.position.ReadValue();
            }
            else
            {
                ClearSelection();
            }
        }

        // Left mouse button UP
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (_isDragging && _dragSourceNode != null)
            {
                if (RaycastScene(out RaycastHit hit))
                {
                    BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();
                    if (hitNode != null && hitNode != _dragSourceNode)
                    {
                        TryWire(_dragSourceNode, hitNode);
                    }
                }
                EndDrag();
            }
            else if (_mouseDownOnNode && _dragSourceNode != null)
            {
                HandleNodeClick(_dragSourceNode);
            }

            _mouseDownOnNode = false;
            _dragSourceNode = null;
        }

        // Detect drag threshold while holding
        if (_mouseDownOnNode && !_isDragging && _dragSourceNode != null && mouse.leftButton.isPressed)
        {
            if (Vector2.Distance(mouse.position.ReadValue(), _dragStartScreenPos) > DragThreshold)
            {
                StartDrag();
            }
        }
    }

    private void HandleNodeClick(BaseNode clickedNode)
    {
        if (_selectedSourceNode == null)
        {
            Select(clickedNode);
        }
        else if (_selectedSourceNode == clickedNode)
        {
            ClearSelection();
        }
        else
        {
            // Second click on another node wires selected → clicked
            BaseNode source = _selectedSourceNode;
            bool wired = TryWire(source, clickedNode);
            if (wired)
            {
                // Keep the source selected so several outputs can be wired in a row
                HUDManager.Instance?.UpdateNodeInspector();
            }
        }
    }

    private void Select(BaseNode node)
    {
        ClearSelection();
        _selectedSourceNode = node;
        node.SetSelected(true);
        IncidentManager.Instance?.MarkNoticed(node);
        HUDManager.Instance?.ShowNodeInspector(node);
    }

    public void ClearSelection()
    {
        if (_selectedSourceNode != null) _selectedSourceNode.SetSelected(false);
        _selectedSourceNode = null;
        HUDManager.Instance?.HideNodeInspector();
    }

    private void TryPlaceArmedNode(RaycastHit hit, BaseNode hitNode)
    {
        if (hitNode != null)
        {
            HUDManager.Instance?.ShowError("Cannot place on top of another node", AlertType.Warning);
            return;
        }

        Vector3 targetPos = SnapToGrid(hit.point);
        if (TutorialManager.Instance != null && !TutorialManager.Instance.AdjustPlacement(_armedIndex, ref targetPos, out string tutorialReason))
        {
            HUDManager.Instance?.ShowError(tutorialReason, AlertType.Info);
            return;
        }
        if (IsPositionOccupied(targetPos))
        {
            HUDManager.Instance?.ShowError("Too close to another node", AlertType.Warning);
            return;
        }

        float cost = GetCostForIndex(_armedIndex);
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.Budget < cost)
        {
            HUDManager.Instance?.ShowError($"Insufficient budget — {GetNodeNameByIndex(_armedIndex)} costs ${cost:N0}", AlertType.Danger);
            return;
        }

        GameObject spawnedObj = SpawnNode(_armedIndex, targetPos);

        BaseNode spawnedNode = spawnedObj.GetComponent<BaseNode>();
        if (spawnedNode != null)
        {
            spawnedNode.PurchaseCost = cost;
            NetworkTelemetry.Instance?.DeductCost(cost, CostType.Building);
            UndoManager.Instance?.RecordPlacement(spawnedObj, cost);

            if (cost > 0f)
                VFXManager.Instance?.SpawnFloatingText(targetPos, $"-${cost:N0}", new Color(0.98f, 0.57f, 0.24f));

            if (spawnedNode is TrafficGeneratorNode gen)
                WaveManager.Instance?.ApplyTo(gen);
        }

        SoundManager.Play(Sound.NodePlace);
        Debug.Log($"[PLACEMENT] Deployed {spawnedObj.name} at {targetPos} for ${cost:N0}.");
        HUDManager.Instance?.NotifyTopologyChanged();

        bool keepArmed = GameKeys.Held(GameAction.Modifier);
        if (!keepArmed) CancelPlacement();
    }

    /// <summary>Creates a node of the given service without charging for it. Returns null for an unknown index.</summary>
    public GameObject SpawnNode(int index, Vector3 position)
    {
        if (index < 0 || index >= NodeTypeCount) return null;
        GameObject prefab = GetPrefabByIndex(index);
        GameObject obj = prefab != null
            ? Instantiate(prefab, position, Quaternion.identity)
            : CreateProceduralNodeInstance(index, position);
        obj.name = GetNodeNameByIndex(index);
        return obj;
    }

    private static Vector3 SnapToGrid(Vector3 point) =>
        new Vector3(Mathf.Round(point.x), 0.5f, Mathf.Round(point.z));

    /// <summary>Validates and creates a connection. Returns true on success.</summary>
    public bool TryWire(BaseNode source, BaseNode target)
    {
        if (TutorialManager.Instance != null && !TutorialManager.Instance.AllowWire(source, target, out string tutorialReason))
        {
            HUDManager.Instance?.ShowError(tutorialReason, AlertType.Info);
            return false;
        }

        if (!ValidateConnection(source, target, out string reason))
        {
            HUDManager.Instance?.ShowError(reason, AlertType.Danger);
            if (target != null) VFXManager.Instance?.SpawnFloatingText(target.transform.position, "INVALID", UIFactory.Rose, true);
            return false;
        }

        source.ConnectTo(target);
        SoundManager.Play(Sound.CableConnect);
        UndoManager.Instance?.RecordWire(source, target);
        Debug.Log($"[WIRING] Connected {source.NodeName} -> {target.NodeName}");
        HUDManager.Instance?.NotifyTopologyChanged();
        return true;
    }

    public void CancelAll()
    {
        CancelPlacement();
        HideContextMenu();
        ClearSelection();
        if (_isDragging) EndDrag();
    }

    /// <summary>Selects a node from code (e.g. clicking an incident).</summary>
    public void SelectNode(BaseNode node)
    {
        if (node == null) return;
        CancelPlacement();
        HideContextMenu();
        Select(node);
    }

    /// <summary>Repairs the selected node, or splices a cut cable attached to it.</summary>
    public void RepairSelectedNode()
    {
        IncidentManager im = IncidentManager.Instance;
        if (im == null || !im.IncidentsEnabled) return;
        if (_selectedSourceNode == null)
        {
            HUDManager.Instance?.ShowError($"Select a damaged node first, then press {GameKeys.Label(GameAction.Repair)}", AlertType.Info);
            return;
        }
        if (im.TryFixNode(_selectedSourceNode)) return;
        if (!_selectedSourceNode.NeedsRepair && !_selectedSourceNode.IsRepairing && im.FindOpenCableIncident(_selectedSourceNode) == null)
            HUDManager.Instance?.ShowError($"{_selectedSourceNode.NodeName} doesn't need a repair", AlertType.Info);
    }

    /// <summary>Cuts the selected node off from its neighbours, or connects it again.</summary>
    public void IsolateSelectedNode()
    {
        IncidentManager im = IncidentManager.Instance;
        if (im == null || !im.IncidentsEnabled) return;
        if (_selectedSourceNode != null && (_selectedSourceNode.IsIsolated || _selectedSourceNode.CanIsolate)) _selectedSourceNode.ToggleIsolation();
        else if (!im.HasRansomware) HUDManager.Instance?.ShowError("Isolation is for ransomware: there is none right now", AlertType.Info);
        else if (_selectedSourceNode == null) HUDManager.Instance?.ShowError($"Select an infected node first, then press {GameKeys.Label(GameAction.Isolate)}", AlertType.Info);
        else HUDManager.Instance?.ShowError($"{_selectedSourceNode.NodeName} can't be isolated", AlertType.Info);
    }

    public void UpgradeSelectedNode()
    {
        if (_selectedSourceNode != null) _selectedSourceNode.TryUpgrade();
    }

    public void SellSelectedNode()
    {
        if (_selectedSourceNode == null) return;
        BaseNode nodeToSell = _selectedSourceNode;
        ClearSelection();
        nodeToSell.Sell();
        HUDManager.Instance?.NotifyTopologyChanged();
    }

    public void DisconnectSelectedNode()
    {
        if (_selectedSourceNode == null) return;
        int removed = _selectedSourceNode.DisconnectAllOutputs();
        HUDManager.Instance?.ShowAlert(removed > 0
            ? $"Removed {removed} outgoing connection(s) from {_selectedSourceNode.NodeName}"
            : $"{_selectedSourceNode.NodeName} has no outgoing connections", AlertType.Info);
        HUDManager.Instance?.UpdateNodeInspector();
        HUDManager.Instance?.NotifyTopologyChanged();
    }

    /// <summary>Called when a node disappears outside the normal sell flow (undo, autoscaler).</summary>
    public void NotifyNodeRemoved(BaseNode node)
    {
        if (node == null) return;
        if (_selectedSourceNode == node) ClearSelection();
        if (_contextNode == node) HideContextMenu();
        if (_dragSourceNode == node) EndDrag();
    }

    /// <summary>
    /// Checks whether an existing node is within the minimum spacing of a position.
    /// </summary>
    public bool IsPositionOccupied(Vector3 position, float radius = -1f)
    {
        if (radius < 0f) radius = MinNodeSpacing;
        var nodes = BaseNode.AllNodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            BaseNode node = nodes[i];
            if (node == null) continue;
            Vector3 nodePos = node.transform.position;
            nodePos.y = position.y;
            if (Vector3.Distance(nodePos, position) < radius) return true;
        }
        return false;
    }

    private static readonly System.Type[] ServiceTypes =
    {
        typeof(TrafficGeneratorNode), typeof(LoadBalancerNode), typeof(ComputeNode), typeof(FirewallNode),
        typeof(CDNNode), typeof(StorageNode), typeof(DatabaseNode), typeof(CacheNode), typeof(MessageQueueNode),
        typeof(GPUClusterNode), typeof(SearchEngineNode), typeof(AuthNode), typeof(ApiGatewayNode),
        typeof(ServerlessNode), typeof(DeadLetterQueueNode), typeof(PubSubNode), typeof(ReadReplicaNode)
    };

    /// <summary>Whether a node is the service with this dock index (any service when the index is out of range).</summary>
    public static bool IsService(BaseNode node, int index)
    {
        if (node == null) return false;
        return index < 0 || index >= ServiceTypes.Length || node.GetType() == ServiceTypes[index];
    }

    /// <summary>Dock index of a node's service, or -1.</summary>
    public static int GetServiceIndex(BaseNode node) => node != null ? System.Array.IndexOf(ServiceTypes, node.GetType()) : -1;

    public void CreateCableVisual(BaseNode fromNode, BaseNode toNode)
    {
        CableLink.Create(fromNode, toNode);
    }

    /// <summary>
    /// Validates whether a connection between source and target obeys architectural tier rules.
    /// </summary>
    public static bool ValidateConnection(BaseNode source, BaseNode target, out string reason)
    {
        if (source == null || target == null)
        {
            reason = "Invalid node reference.";
            return false;
        }

        if (source == target)
        {
            reason = "Cannot connect a node to itself.";
            return false;
        }

        if (source.OutputNodes.Contains(target))
        {
            reason = $"{source.NodeName} is already connected to {target.NodeName}.";
            return false;
        }

        if (target is TrafficGeneratorNode)
        {
            reason = "Traffic Generators are ingress sources — nothing can route traffic into them.";
            return false;
        }

        if (source.IsTerminal)
        {
            reason = $"{source.NodeName} is a terminal data store: it completes requests and never forwards them.";
            return false;
        }

        if (target.OutputNodes.Contains(source))
        {
            reason = $"Routing loop: {target.NodeName} already sends traffic to {source.NodeName}.";
            return false;
        }

        // Rule 1: Ingress traffic cannot bypass security/routing to hit data tier directly
        if (source is TrafficGeneratorNode &&
            (target is DatabaseNode || target is ReadReplicaNode || target is StorageNode || target is SearchEngineNode))
        {
            reason = "Tier violation: public ingress cannot reach the data tier directly. Route through a Firewall, API Gateway or Load Balancer first.";
            return false;
        }

        // Rule 2: Load Balancers cannot connect straight to raw DB or Storage
        if (source is LoadBalancerNode && (target is DatabaseNode || target is StorageNode))
        {
            reason = "Tier violation: Load Balancers can't wire directly to Databases or Storage. Put a Compute, Serverless or Cache node in between.";
            return false;
        }

        // Rule 3: Dead-Letter Queues only re-drive into workers
        if (source is DeadLetterQueueNode && !(target is ComputeNode || target is ServerlessNode || target is MessageQueueNode))
        {
            reason = "A Dead-Letter Queue can only re-drive failed requests into Compute, Serverless or a Message Queue.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    // ─── Ghost Preview System ─────────────────────────

    private void UpdateGhostPreview()
    {
        if (_armedIndex < 0 || Mouse.current == null || PointerOverUI)
        {
            if (_ghostPreview != null) _ghostPreview.SetActive(false);
            return;
        }

        if (_ghostPreview == null || _ghostIndex != _armedIndex)
        {
            DestroyGhost();
            CreateGhost();
        }

        if (RaycastScene(out RaycastHit hit))
        {
            Vector3 targetPos = SnapToGrid(hit.point);
            TutorialManager.Instance?.SnapPreview(_armedIndex, ref targetPos);
            _ghostPreview.transform.position = targetPos;
            _ghostPreview.SetActive(true);

            bool occupied = hit.collider.GetComponentInParent<BaseNode>() != null || IsPositionOccupied(targetPos);
            bool canAfford = NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget >= GetCostForIndex(_armedIndex);
            bool valid = !occupied && canAfford;

            float pulse = 0.30f + 0.08f * Mathf.Sin(GameSettings.MotionTime * 5f);
            if (_ghostMaterial != null)
            {
                _ghostMaterial.color = valid
                    ? new Color(0.2f, 1f, 0.5f, pulse)
                    : new Color(1f, 0.25f, 0.25f, pulse);
            }
        }
        else
        {
            _ghostPreview.SetActive(false);
        }
    }

    /// <summary>
    /// Builds a purely visual copy of the armed node. The copy is instantiated under an
    /// inactive parent so no node script ever runs (no upkeep, no registry entry).
    /// </summary>
    private void CreateGhost()
    {
        GameObject holder = new GameObject("GhostHolder");
        holder.SetActive(false);

        GameObject ghost;
        if (_armedPrefab != null)
        {
            ghost = Instantiate(_armedPrefab, holder.transform);
        }
        else
        {
            ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ghost.transform.SetParent(holder.transform, false);
        }
        ghost.name = $"Ghost_{GetNodeNameByIndex(_armedIndex)}";

        // Reverse order so dependent components go before the ones they depend on.
        MonoBehaviour[] behaviours = ghost.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = behaviours.Length - 1; i >= 0; i--) DestroyImmediate(behaviours[i]);
        foreach (var col in ghost.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);

        if (_ghostMaterial == null)
        {
            _ghostMaterial = new Material(UIFactory.UnlitMaterial) { name = "GhostPreview" };
        }

        foreach (var rend in ghost.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = new Material[rend.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = _ghostMaterial;
            rend.sharedMaterials = mats;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        ghost.transform.SetParent(null, true);
        Destroy(holder);

        _ghostPreview = ghost;
        _ghostIndex = _armedIndex;
    }

    private void DestroyGhost()
    {
        if (_ghostPreview != null)
        {
            Destroy(_ghostPreview);
        }
        _ghostPreview = null;
        _ghostIndex = -1;
    }

    private void OnDestroy()
    {
        if (_ghostMaterial != null) Destroy(_ghostMaterial);
    }

    // ─── Wire Preview Line (drag, or hover while a node is selected) ───

    private void StartDrag()
    {
        _isDragging = true;
        if (_selectedSourceNode != null && _selectedSourceNode != _dragSourceNode) ClearSelection();
        EnsureWireLine();
    }

    private void EnsureWireLine()
    {
        if (_dragLine != null) return;
        GameObject lineObj = new GameObject("WirePreviewLine");
        _dragLine = lineObj.AddComponent<LineRenderer>();
        _dragLine.useWorldSpace = true;
        _dragLine.positionCount = 2;
        _dragLine.startWidth = 0.07f;
        _dragLine.endWidth = 0.05f;
        _dragLine.alignment = LineAlignment.View;
        _dragLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _dragLine.material = UIFactory.UnlitMaterial;
        _dragLine.enabled = false;
    }

    private void UpdateWireLine()
    {
        BaseNode source = _isDragging ? _dragSourceNode : _selectedSourceNode;
        if (source == null || Mouse.current == null || PointerOverUI)
        {
            if (_dragLine != null) _dragLine.enabled = false;
            return;
        }

        Vector3 endPos;
        Color lineColor = new Color(0.22f, 0.82f, 1f, 0.7f);
        BaseNode hoverNode = null;

        if (RaycastScene(out RaycastHit hit))
        {
            hoverNode = hit.collider.GetComponentInParent<BaseNode>();
            endPos = hoverNode != null ? hoverNode.transform.position + Vector3.up * 0.15f : hit.point;
        }
        else
        {
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            endPos = ray.GetPoint(20f);
        }

        // When only selected (not dragging), the line appears only while hovering a potential target.
        if (!_isDragging && (hoverNode == null || hoverNode == source))
        {
            if (_dragLine != null) _dragLine.enabled = false;
            return;
        }

        if (hoverNode != null && hoverNode != source)
        {
            bool ok = ValidateConnection(source, hoverNode, out _);
            lineColor = ok ? new Color(0.2f, 1f, 0.45f, 0.9f) : new Color(1f, 0.3f, 0.3f, 0.9f);
        }

        EnsureWireLine();
        _dragLine.enabled = true;
        _dragLine.startColor = lineColor;
        _dragLine.endColor = new Color(lineColor.r, lineColor.g, lineColor.b, lineColor.a * 0.5f);
        _dragLine.SetPosition(0, source.transform.position + Vector3.up * 0.15f);
        _dragLine.SetPosition(1, endPos);
    }

    private void EndDrag()
    {
        _isDragging = false;
        _mouseDownOnNode = false;
        _dragSourceNode = null;
        if (_dragLine != null) _dragLine.enabled = false;
    }

    // ─── Right-Click Context Menu ─────────────────────

    private void ShowContextMenu(BaseNode node, Vector2 screenPos)
    {
        HideContextMenu();
        _contextNode = node;

        Canvas canvas = HUDManager.Instance != null ? HUDManager.Instance.OverlayCanvas : null;
        if (canvas == null) return;

        Image menuBg = UIFactory.CreatePanel(canvas.transform, "ContextMenu", UIFactory.Panel);
        UIFactory.AddOutline(menuBg, UIFactory.Border);
        _contextMenu = menuBg.gameObject;

        RectTransform menuRt = menuBg.rectTransform;
        menuRt.anchorMin = Vector2.zero;
        menuRt.anchorMax = Vector2.zero;
        menuRt.pivot = new Vector2(0f, 1f);
        menuRt.sizeDelta = new Vector2(220f, 0f);

        var vlg = _contextMenu.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 6, 6);
        vlg.spacing = 4f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = _contextMenu.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI title = UIFactory.CreateText(_contextMenu.transform, "Title",
            $"<color={UIFactory.Hex(node.NodeColor)}><b>{node.NodeName}</b></color>  <color={UIFactory.HexGold}><size=80%>T{node.Tier}</size></color>", 13f);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
        title.margin = new Vector4(6f, 0f, 0f, 0f);

        if (node.NeedsRepair)
        {
            AddContextButton($"{node.RepairVerb[0]}{node.RepairVerb.Substring(1).ToLower()}  (${node.RepairCost:N0})", new Color(0.05f, 0.38f, 0.25f), () =>
            {
                node.TryRepair();
                HideContextMenu();
            });
        }

        if (node.IsIsolated || node.CanIsolate)
        {
            AddContextButton(node.IsIsolated ? "Reconnect" : "Isolate", new Color(0.08f, 0.30f, 0.50f), () =>
            {
                node.ToggleIsolation();
                HideContextMenu();
            });
        }

        Incident cableIncident = IncidentManager.Instance != null ? IncidentManager.Instance.FindOpenCableIncident(node) : null;
        if (cableIncident != null)
        {
            AddContextButton($"Splice cable  (${IncidentManager.Instance.SpliceCost:N0})", new Color(0.05f, 0.38f, 0.25f), () =>
            {
                IncidentManager.Instance?.TryFix(cableIncident);
                HideContextMenu();
            });
        }

        if (node.CanUpgrade)
        {
            AddContextButton($"Upgrade to T{node.Tier + 1}  (${node.UpgradeCost:N0})", new Color(0.08f, 0.30f, 0.50f), () =>
            {
                node.TryUpgrade();
                HideContextMenu();
            });
        }

        if (node.ValidOutputCount > 0)
        {
            AddContextButton($"Disconnect outputs  ({node.ValidOutputCount})", new Color(0.18f, 0.22f, 0.32f), () =>
            {
                int n = node.DisconnectAllOutputs();
                HUDManager.Instance?.ShowAlert($"Removed {n} connection(s) from {node.NodeName}", AlertType.Info);
                HUDManager.Instance?.UpdateNodeInspector();
                HUDManager.Instance?.NotifyTopologyChanged();
                HideContextMenu();
            });
        }

        string sellLabel = node.SellRefund > 0f ? $"Decommission  (+${node.SellRefund:N0})" : "Remove";
        AddContextButton(sellLabel, new Color(0.38f, 0.10f, 0.14f), () =>
        {
            NotifyNodeRemoved(node);
            node.Sell();
            HUDManager.Instance?.NotifyTopologyChanged();
            HideContextMenu();
        });

        // Position at the cursor, kept fully on screen.
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(menuRt);
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        Vector2 local = screenPos / scale;
        Vector2 canvasSize = ((RectTransform)canvas.transform).rect.size;
        float h = menuRt.rect.height;
        local.x = Mathf.Clamp(local.x + 6f, 4f, canvasSize.x - menuRt.rect.width - 4f);
        local.y = Mathf.Clamp(local.y - 6f, h + 4f, canvasSize.y - 4f);
        menuRt.anchoredPosition = local;
        _contextMenu.transform.SetAsLastSibling();
    }

    private void AddContextButton(string text, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        Button btn = UIFactory.CreateButton(_contextMenu.transform, "CtxBtn", text, bgColor, onClick, 12.5f);
        btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
        TextMeshProUGUI label = UIFactory.GetLabel(btn);
        if (label != null) label.alignment = TextAlignmentOptions.MidlineLeft;
    }

    public void HideContextMenu()
    {
        if (_contextMenu != null)
        {
            Destroy(_contextMenu);
            _contextMenu = null;
        }
        _contextNode = null;
    }
}

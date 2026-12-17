using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class NodePlacementManager : MonoBehaviour
{
    public static NodePlacementManager Instance { get; private set; }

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

    private BaseNode _selectedSourceNode;
    private int _armedIndex = -1;
    private GameObject _armedPrefab = null;

    // Ghost preview
    private GameObject _ghostPreview;
    private Renderer[] _ghostRenderers;
    private Material[] _ghostMaterials;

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

    public float GetDefaultCostForIndex(int index)
    {
        switch (index)
        {
            case 0: return 0f;
            case 1: return 150f;
            case 2: return 200f;
            case 3: return 150f;
            case 4: return 250f;
            case 5: return 300f;
            case 6: return 350f;
            case 7: return 200f;
            case 8: return 200f;
            case 9: return 400f;
            case 10: return 300f;
            case 11: return 220f;
            case 12: return 200f;
            case 13: return 100f;
            case 14: return 180f;
            case 15: return 220f;
            case 16: return 250f;
            default: return 200f;
        }
    }

    public string GetNodeNameByIndex(int index)
    {
        switch (index)
        {
            case 0: return "Traffic Generator";
            case 1: return "Load Balancer";
            case 2: return "Compute Node";
            case 3: return "Firewall";
            case 4: return "CDN";
            case 5: return "Storage";
            case 6: return "Database";
            case 7: return "Cache";
            case 8: return "Message Queue";
            case 9: return "GPU Cluster";
            case 10: return "Search Engine";
            case 11: return "Identity Provider";
            case 12: return "API Gateway";
            case 13: return "Serverless Function";
            case 14: return "Dead-Letter Queue";
            case 15: return "Pub/Sub Topic";
            case 16: return "Read Replica";
            default: return "Node";
        }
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
        if (CampaignManager.Instance != null && !CampaignManager.Instance.IsNodeAllowed(index))
        {
            string nodeName = GetNodeNameByIndex(index);
            HUDManager.Instance?.ShowAlert($"Service '{nodeName}' is locked in this scenario!");
            Debug.LogWarning($"[PLACEMENT LOCKED] Service index {index} ('{nodeName}') is locked for current scenario.");
            return;
        }

        if (_armedIndex == index)
        {
            // Toggle off if already selected
            CancelPlacement();
            return;
        }

        // Cancel any existing wiring selection
        if (_selectedSourceNode != null)
        {
            _selectedSourceNode.SetSelected(false);
            _selectedSourceNode = null;
        }

        _armedIndex = index;
        _armedPrefab = GetPrefabByIndex(index);

        HUDManager.Instance?.SetActiveDockSlot(_armedIndex);
        Debug.Log($"[PLACEMENT MODE] Armed {_armedPrefab?.name ?? "Node"} for placement. Click grid to place, R-Click or ESC to cancel.");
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
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver)
        {
            if (_ghostPreview != null) DestroyGhost();
            if (_isDragging)
            {
                _isDragging = false;
                _dragSourceNode = null;
                if (_dragLine != null) _dragLine.enabled = false;
            }
            return;
        }

        HandleKeyboardInput();
        HandleMouseInput();
        UpdateGhostPreview();
        UpdateDragLine();
    }

    private void HandleKeyboardInput()
    {
        if (Keyboard.current == null) return;

        // Number keys (0-9)
        if (Keyboard.current.digit1Key.wasPressedThisFrame) SelectNodeToPlace(0);
        if (Keyboard.current.digit2Key.wasPressedThisFrame) SelectNodeToPlace(1);
        if (Keyboard.current.digit3Key.wasPressedThisFrame) SelectNodeToPlace(2);
        if (Keyboard.current.digit4Key.wasPressedThisFrame) SelectNodeToPlace(3);
        if (Keyboard.current.digit5Key.wasPressedThisFrame) SelectNodeToPlace(4);
        if (Keyboard.current.digit6Key.wasPressedThisFrame) SelectNodeToPlace(5);
        if (Keyboard.current.digit7Key.wasPressedThisFrame) SelectNodeToPlace(6);
        if (Keyboard.current.digit8Key.wasPressedThisFrame) SelectNodeToPlace(7);
        if (Keyboard.current.digit9Key.wasPressedThisFrame) SelectNodeToPlace(8);
        if (Keyboard.current.digit0Key.wasPressedThisFrame) SelectNodeToPlace(9);

        // Extended letters (Y, U, I, O, P, J, K)
        if (Keyboard.current.yKey.wasPressedThisFrame) SelectNodeToPlace(10);
        if (Keyboard.current.uKey.wasPressedThisFrame) SelectNodeToPlace(11);
        if (Keyboard.current.iKey.wasPressedThisFrame) SelectNodeToPlace(12);
        if (Keyboard.current.oKey.wasPressedThisFrame) SelectNodeToPlace(13);
        if (Keyboard.current.pKey.wasPressedThisFrame) SelectNodeToPlace(14);
        if (Keyboard.current.jKey.wasPressedThisFrame) SelectNodeToPlace(15);
        if (Keyboard.current.kKey.wasPressedThisFrame) SelectNodeToPlace(16);

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelAll();
        }
    }

    private void HandleMouseInput()
    {
        if (Mouse.current == null) return;

        // Right click: context menu on node, or cancel
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            // Check if right-clicking on a node
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                Vector2 mousePos = Mouse.current.position.ReadValue();
                Ray ray = Camera.main.ScreenPointToRay(mousePos);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();
                    if (hitNode != null && hitNode.PurchaseCost > 0)
                    {
                        ShowContextMenu(hitNode, mousePos);
                        return;
                    }
                }
            }
            HideContextMenu();
            CancelAll();
            return;
        }

        // Left mouse button DOWN
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            HideContextMenu();

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(mousePos);

            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();

                if (_armedIndex >= 0)
                {
                    // Placement mode
                    if (hitNode != null)
                    {
                        Debug.LogWarning($"[PLACEMENT BLOCKED] Cannot place node on top of existing node '{hitNode.NodeName}'!");
                        HUDManager.Instance?.ShowAlert("Cannot place node on top of existing node!");
                        return;
                    }

                    Vector3 targetPos = new Vector3(Mathf.Round(hit.point.x), 0.5f, Mathf.Round(hit.point.z));
                    if (IsPositionOccupied(targetPos))
                    {
                        Debug.LogWarning($"[PLACEMENT BLOCKED] Position {targetPos} is already occupied by a node!");
                        HUDManager.Instance?.ShowAlert("Grid position already occupied!");
                        return;
                    }

                    float cost = _armedPrefab != null
                        ? (_armedPrefab.GetComponent<BaseNode>()?.PurchaseCost ?? GetDefaultCostForIndex(_armedIndex))
                        : GetDefaultCostForIndex(_armedIndex);

                    if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.Budget < cost)
                    {
                        string nodeDisplayName = _armedPrefab != null ? _armedPrefab.name : GetNodeNameByIndex(_armedIndex);
                        Debug.LogWarning($"[BUDGET] Cannot afford {nodeDisplayName}! Needed: ${cost:N0}, Current: ${NetworkTelemetry.Instance.Budget:N0}");
                        HUDManager.Instance?.ShowAlert($"Insufficient Budget! Needed ${cost:N0}");
                        return;
                    }

                    GameObject spawnedObj = _armedPrefab != null
                        ? Instantiate(_armedPrefab, targetPos, Quaternion.identity)
                        : CreateProceduralNodeInstance(_armedIndex, targetPos);

                    BaseNode spawnedNode = spawnedObj.GetComponent<BaseNode>();
                    if (spawnedNode != null)
                    {
                        NetworkTelemetry.Instance?.DeductCost(spawnedNode.PurchaseCost);
                        UndoManager.Instance?.RecordPlacement(spawnedObj, spawnedNode.PurchaseCost);
                    }
                    string placedName = _armedPrefab != null ? _armedPrefab.name : GetNodeNameByIndex(_armedIndex);
                    Debug.Log($"[PLACEMENT] Deployed {placedName} at {targetPos} for ${cost:N0}.");

                    // Apply wave scaling to newly placed generators
                    if (spawnedNode is TrafficGeneratorNode && WaveManager.Instance != null)
                        WaveManager.Instance.ApplyWaveScaling();

                    bool keepArmed = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
                    if (!keepArmed)
                        CancelPlacement();
                }
                else if (hitNode != null)
                {
                    // Start potential drag-to-wire
                    _mouseDownOnNode = true;
                    _dragSourceNode = hitNode;
                    _dragStartScreenPos = Mouse.current.position.ReadValue();
                }
                else
                {
                    // Clicked empty ground: deselect
                    if (_selectedSourceNode != null)
                    {
                        _selectedSourceNode.SetSelected(false);
                        _selectedSourceNode = null;
                        HUDManager.Instance?.HideNodeInspector();
                    }
                }
            }
        }

        // Left mouse button UP
        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            if (_isDragging && _dragSourceNode != null)
            {
                // Check if released over a different node
                Vector2 mousePos = Mouse.current.position.ReadValue();
                Ray ray = Camera.main.ScreenPointToRay(mousePos);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();
                    if (hitNode != null && hitNode != _dragSourceNode)
                    {
                        if (!ValidateConnection(_dragSourceNode, hitNode, out string reason))
                        {
                            Debug.LogWarning($"[WIRING REJECTED] {reason}");
                            HUDManager.Instance?.ShowAlert(reason);
                            VFXManager.Instance?.SpawnDropEffect(hitNode.transform.position);
                        }
                        else
                        {
                            _dragSourceNode.OutputNodes.Add(hitNode);
                            CreateCableVisual(_dragSourceNode, hitNode);
                            UndoManager.Instance?.RecordWire(_dragSourceNode, hitNode);
                            Debug.Log($"[WIRING] Drag-connected {_dragSourceNode.NodeName} -> {hitNode.NodeName}");
                        }
                    }
                }
                EndDrag();
            }
            else if (_mouseDownOnNode && _dragSourceNode != null)
            {
                // Simple click (no drag) - existing select/wire behavior
                BaseNode clickedNode = _dragSourceNode;

                if (_selectedSourceNode == null)
                {
                    _selectedSourceNode = clickedNode;
                    _selectedSourceNode.SetSelected(true);
                    HUDManager.Instance?.ShowNodeInspector(clickedNode);
                    Debug.Log($"[SELECTED] {_selectedSourceNode.NodeName}. Click target node to wire, or drag to connect.");
                }
                else if (_selectedSourceNode != clickedNode)
                {
                    if (!ValidateConnection(_selectedSourceNode, clickedNode, out string reason))
                    {
                        Debug.LogWarning($"[WIRING REJECTED] {reason}");
                        HUDManager.Instance?.ShowAlert(reason);
                        VFXManager.Instance?.SpawnDropEffect(clickedNode.transform.position);
                    }
                    else
                    {
                        _selectedSourceNode.OutputNodes.Add(clickedNode);
                        CreateCableVisual(_selectedSourceNode, clickedNode);
                        UndoManager.Instance?.RecordWire(_selectedSourceNode, clickedNode);
                        Debug.Log($"[WIRING] Connected {_selectedSourceNode.NodeName} -> {clickedNode.NodeName}");
                    }
                    _selectedSourceNode.SetSelected(false);
                    _selectedSourceNode = null;
                    HUDManager.Instance?.HideNodeInspector();
                }
            }

            _mouseDownOnNode = false;
            _dragSourceNode = null;
        }

        // Detect drag threshold while holding
        if (_mouseDownOnNode && !_isDragging && _dragSourceNode != null && Mouse.current.leftButton.isPressed)
        {
            Vector2 currentPos = Mouse.current.position.ReadValue();
            if (Vector2.Distance(currentPos, _dragStartScreenPos) > DragThreshold)
            {
                StartDrag();
            }
        }
    }

    public void CancelAll()
    {
        CancelPlacement();
        if (_selectedSourceNode != null)
        {
            _selectedSourceNode.SetSelected(false);
            _selectedSourceNode = null;
        }
        HUDManager.Instance?.HideNodeInspector();
    }

    public void UpgradeSelectedNode()
    {
        if (_selectedSourceNode != null)
        {
            _selectedSourceNode.TryUpgrade();
        }
    }

    public void SellSelectedNode()
    {
        if (_selectedSourceNode != null)
        {
            BaseNode nodeToSell = _selectedSourceNode;
            _selectedSourceNode = null;
            HUDManager.Instance?.HideNodeInspector();
            nodeToSell.Decommission();
        }
    }

    /// <summary>
    /// Checks whether an existing BaseNode is located within the minimum proximity threshold.
    /// </summary>
    public bool IsPositionOccupied(Vector3 position, float radius = 0.85f)
    {
        BaseNode[] allNodes = FindObjectsByType<BaseNode>(FindObjectsSortMode.None);
        foreach (var node in allNodes)
        {
            // Skip the ghost preview to prevent it from blocking its own placement
            if (_ghostPreview != null && node.gameObject == _ghostPreview)
                continue;

            Vector3 nodePos = node.transform.position;
            nodePos.y = position.y;
            if (Vector3.Distance(nodePos, position) < radius)
            {
                return true;
            }
        }
        return false;
    }

    public void CreateCableVisual(BaseNode fromNode, BaseNode toNode)
    {
        GameObject cableObj = new GameObject($"Cable_{fromNode.NodeName}_to_{toNode.NodeName}");
        CableLink cable = cableObj.AddComponent<CableLink>();
        cable.Initialize(fromNode, toNode, CableMaterial);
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

        // Rule 1: Ingress traffic cannot bypass security/routing to hit data tier directly
        if (source is TrafficGeneratorNode)
        {
            if (target is DatabaseNode || target is ReadReplicaNode || target is StorageNode || target is SearchEngineNode)
            {
                reason = "Tier Violation: Public Ingress cannot connect directly to internal Databases or Storage. Route through a Firewall, API Gateway, or Load Balancer first.";
                return false;
            }
        }

        // Rule 2: Load Balancers operate at Layer 7 / HTTP. Cannot connect directly to raw DB or Storage without Compute/Cache
        if (source is LoadBalancerNode)
        {
            if (target is DatabaseNode || target is StorageNode)
            {
                reason = "Tier Violation: Load Balancers cannot wire directly to Databases or Storage. Connect through a Compute Node, Serverless, or Cache.";
                return false;
            }
        }

        // Rule 3: Data persistence tier cannot route traffic backwards into Ingress
        if (source is DatabaseNode || source is StorageNode || source is ReadReplicaNode)
        {
            if (target is TrafficGeneratorNode)
            {
                reason = "Topology Error: Data persistence tier cannot route traffic backwards into Ingress.";
                return false;
            }
        }

        // Rule 4: Dead-Letter Queue is a terminal sink for failed/dropped payloads
        if (source is DeadLetterQueueNode)
        {
            if (target is TrafficGeneratorNode)
            {
                reason = "Topology Error: Dead-Letter Queue cannot route backwards into Ingress.";
                return false;
            }
        }

        reason = string.Empty;
        return true;
    }

    // ─── Ghost Preview System ─────────────────────────

    private void UpdateGhostPreview()
    {
        if (_armedIndex < 0 || Mouse.current == null)
        {
            if (_ghostPreview != null) _ghostPreview.SetActive(false);
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            if (_ghostPreview != null) _ghostPreview.SetActive(false);
            return;
        }

        string expectedGhostName = _armedPrefab != null ? $"Ghost_{_armedPrefab.name}" : $"Ghost_{GetNodeNameByIndex(_armedIndex)}";
        // Lazy-create ghost when armed node changes
        if (_ghostPreview == null || _ghostPreview.name != expectedGhostName)
        {
            DestroyGhost();
            CreateGhost();
        }

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            Vector3 targetPos = new Vector3(Mathf.Round(hit.point.x), 0.5f, Mathf.Round(hit.point.z));
            _ghostPreview.transform.position = targetPos;
            _ghostPreview.SetActive(true);

            // Validity check
            bool occupied = IsPositionOccupied(targetPos);
            float cost = _armedPrefab != null
                ? (_armedPrefab.GetComponent<BaseNode>()?.PurchaseCost ?? GetDefaultCostForIndex(_armedIndex))
                : GetDefaultCostForIndex(_armedIndex);
            bool canAfford = NetworkTelemetry.Instance == null || NetworkTelemetry.Instance.Budget >= cost;
            bool valid = !occupied && canAfford;

            Color ghostColor = valid
                ? new Color(0.2f, 1f, 0.4f, 0.35f)
                : new Color(1f, 0.2f, 0.2f, 0.35f);

            if (_ghostMaterials != null)
            {
                foreach (var mat in _ghostMaterials)
                {
                    if (mat != null) mat.color = ghostColor;
                }
            }
        }
        else
        {
            _ghostPreview.SetActive(false);
        }
    }

    private void CreateGhost()
    {
        string ghostName = _armedPrefab != null ? $"Ghost_{_armedPrefab.name}" : $"Ghost_{GetNodeNameByIndex(_armedIndex)}";
        if (_armedPrefab != null)
        {
            _ghostPreview = Instantiate(_armedPrefab);
        }
        else
        {
            _ghostPreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
        }
        _ghostPreview.name = ghostName;

        // Disable all behaviors so it's purely visual
        foreach (var comp in _ghostPreview.GetComponentsInChildren<MonoBehaviour>())
            comp.enabled = false;

        // Remove colliders so it doesn't interfere with raycasting
        foreach (var col in _ghostPreview.GetComponentsInChildren<Collider>())
            Destroy(col);

        // Destroy any floating labels created by BaseNode.Awake
        foreach (var canvas in _ghostPreview.GetComponentsInChildren<Canvas>())
            Destroy(canvas.gameObject);

        // Make all renderers transparent
        _ghostRenderers = _ghostPreview.GetComponentsInChildren<Renderer>();
        _ghostMaterials = new Material[_ghostRenderers.Length];
        for (int i = 0; i < _ghostRenderers.Length; i++)
        {
            Material mat = new Material(_ghostRenderers[i].material);
            // URP transparency setup
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", 0);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.color = new Color(0.2f, 1f, 0.4f, 0.35f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _ghostRenderers[i].material = mat;
            _ghostMaterials[i] = mat;
        }
    }

    private void DestroyGhost()
    {
        if (_ghostPreview != null)
        {
            Destroy(_ghostPreview);
            _ghostPreview = null;
            _ghostRenderers = null;
            _ghostMaterials = null;
        }
    }

    // ─── Drag-to-Wire System ──────────────────────────

    private void StartDrag()
    {
        _isDragging = true;

        // Deselect any existing selection
        if (_selectedSourceNode != null)
        {
            _selectedSourceNode.SetSelected(false);
            _selectedSourceNode = null;
            HUDManager.Instance?.HideNodeInspector();
        }

        // Show visual drag line
        if (_dragLine == null)
        {
            GameObject lineObj = new GameObject("DragLine");
            _dragLine = lineObj.AddComponent<LineRenderer>();
            _dragLine.useWorldSpace = true;
            _dragLine.positionCount = 2;
            _dragLine.startWidth = 0.06f;
            _dragLine.endWidth = 0.06f;
            _dragLine.alignment = LineAlignment.View;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material lineMat = new Material(shader);
            lineMat.color = new Color(0.22f, 0.82f, 1f, 0.8f);
            _dragLine.material = lineMat;
            _dragLine.startColor = new Color(0.22f, 0.82f, 1f, 0.8f);
            _dragLine.endColor = new Color(0.22f, 0.82f, 1f, 0.4f);
        }
    }

    private void UpdateDragLine()
    {
        if (!_isDragging || _dragSourceNode == null || _dragLine == null || Mouse.current == null)
        {
            if (_dragLine != null) _dragLine.enabled = false;
            return;
        }

        _dragLine.enabled = true;
        Vector3 startPos = _dragSourceNode.transform.position + Vector3.up * 0.5f;
        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePos);

        Vector3 endPos;
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            BaseNode hitNode = hit.collider.GetComponentInParent<BaseNode>();
            endPos = hitNode != null ? hitNode.transform.position + Vector3.up * 0.5f : hit.point;

            // Color: green if over a valid target, cyan otherwise
            Color lineColor = (hitNode != null && hitNode != _dragSourceNode)
                ? new Color(0.2f, 1f, 0.4f, 0.8f)
                : new Color(0.22f, 0.82f, 1f, 0.6f);
            _dragLine.startColor = lineColor;
            _dragLine.endColor = lineColor * 0.6f;
        }
        else
        {
            endPos = ray.GetPoint(20f);
        }

        _dragLine.SetPosition(0, startPos);
        _dragLine.SetPosition(1, endPos);
    }

    private void EndDrag()
    {
        _isDragging = false;
        _mouseDownOnNode = false;
        _dragSourceNode = null;
        if (_dragLine != null)
        {
            Destroy(_dragLine.gameObject);
            _dragLine = null;
        }
    }

    // ─── Right-Click Context Menu ─────────────────────

    private void ShowContextMenu(BaseNode node, Vector2 screenPos)
    {
        _contextNode = node;

        if (_contextMenu != null) Destroy(_contextMenu);

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        _contextMenu = new GameObject("ContextMenu", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        _contextMenu.transform.SetParent(canvas.transform, false);

        RectTransform menuRt = _contextMenu.GetComponent<RectTransform>();
        menuRt.anchorMin = new Vector2(0f, 0f);
        menuRt.anchorMax = new Vector2(0f, 0f);
        menuRt.pivot = new Vector2(0f, 1f);
        menuRt.position = (Vector3)screenPos;
        menuRt.sizeDelta = new Vector2(180f, 0f); // Height auto from layout

        UnityEngine.UI.Image menuBg = _contextMenu.GetComponent<UnityEngine.UI.Image>();
        menuBg.color = new Color(0.04f, 0.06f, 0.12f, 0.96f);

        var vlg = _contextMenu.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        vlg.padding = new RectOffset(4, 4, 4, 4);
        vlg.spacing = 3f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = _contextMenu.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        // Upgrade button
        if (node.CanUpgrade)
        {
            CreateContextButton($"Upgrade to T{node.Tier + 1} (${node.UpgradeCost:F0})", new Color(0.08f, 0.25f, 0.42f, 0.95f), () =>
            {
                node.TryUpgrade();
                HideContextMenu();
            });
        }

        // Sell button
        CreateContextButton($"Decommission (+${node.SellRefund:F0})", new Color(0.24f, 0.08f, 0.12f, 0.95f), () =>
        {
            if (_selectedSourceNode == node)
            {
                _selectedSourceNode.SetSelected(false);
                _selectedSourceNode = null;
                HUDManager.Instance?.HideNodeInspector();
            }
            node.Decommission();
            HideContextMenu();
        });
    }

    private void CreateContextButton(string text, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject("CtxBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
        btnObj.transform.SetParent(_contextMenu.transform, false);

        UnityEngine.UI.Image img = btnObj.GetComponent<UnityEngine.UI.Image>();
        img.color = bgColor;

        UnityEngine.UI.LayoutElement le = btnObj.GetComponent<UnityEngine.UI.LayoutElement>();
        le.preferredHeight = 32f;

        UnityEngine.UI.Button btn = btnObj.GetComponent<UnityEngine.UI.Button>();
        btn.onClick.AddListener(onClick);

        // Find a text template or create basic text
        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform trt = textObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;

        TMPro.TextMeshProUGUI tmp = textObj.GetComponent<TMPro.TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = 12f;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = new Color(0.88f, 0.91f, 0.96f);
        tmp.raycastTarget = false;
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
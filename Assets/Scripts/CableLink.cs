using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Physicalized datacenter network cable linking two nodes.
/// Renders a catenary curve that shifts cyan → amber → red with downstream load,
/// surface-mounted transceiver plugs, and exposes its curve so traffic packets
/// travel exactly along the wire.
/// All cables are tracked in a registry keyed by (from, to).
/// </summary>
public class CableLink : MonoBehaviour
{
    public BaseNode FromNode { get; private set; }
    public BaseNode ToNode { get; private set; }

    private static readonly Dictionary<(BaseNode, BaseNode), CableLink> _registry = new Dictionary<(BaseNode, BaseNode), CableLink>();
    private static readonly List<CableLink> _scratch = new List<CableLink>();
    private static Transform _root;

    private LineRenderer _cableLine;
    private GameObject _plugSource;
    private GameObject _plugTarget;

    private const int SegmentCount = 28;
    private Vector3 _startPort;
    private Vector3 _endPort;
    private float _sagAmount = 0.18f;

    // ─── Registry API ────────────────────────────────

    /// <summary>Creates (or returns the existing) cable between two nodes.</summary>
    public static CableLink Create(BaseNode fromNode, BaseNode toNode)
    {
        if (fromNode == null || toNode == null) return null;
        if (_registry.TryGetValue((fromNode, toNode), out var existing) && existing != null) return existing;

        if (_root == null)
        {
            _root = new GameObject("Cables").transform;
        }

        GameObject cableObj = new GameObject($"Cable_{fromNode.NodeName}_to_{toNode.NodeName}");
        cableObj.transform.SetParent(_root, false);
        CableLink cable = cableObj.AddComponent<CableLink>();
        cable.Initialize(fromNode, toNode);
        // Unplugging and re-plugging a cut cable doesn't fix it.
        if (IncidentManager.Instance != null && IncidentManager.Instance.IsLinkCut(fromNode, toNode)) cable.IsDown = true;
        return cable;
    }

    /// <summary>True while the cable is cut: nothing can be sent along it.</summary>
    public bool IsDown { get; set; }

    public static bool IsLinkDown(BaseNode fromNode, BaseNode toNode)
    {
        CableLink c = Find(fromNode, toNode);
        return c != null && c.IsDown;
    }

    private float _nextSpark;

    public static CableLink Find(BaseNode fromNode, BaseNode toNode)
    {
        if (fromNode == null || toNode == null) return null;
        return _registry.TryGetValue((fromNode, toNode), out var c) && c != null ? c : null;
    }

    public static void DestroyCable(BaseNode fromNode, BaseNode toNode)
    {
        CableLink c = Find(fromNode, toNode);
        if (c != null)
        {
            _registry.Remove((fromNode, toNode));
            Destroy(c.gameObject);
        }
    }

    /// <summary>Destroys every cable attached to a node (both directions).</summary>
    public static void DestroyCablesFor(BaseNode node)
    {
        _scratch.Clear();
        foreach (var kv in _registry)
        {
            if (kv.Value != null && (kv.Value.FromNode == node || kv.Value.ToNode == node)) _scratch.Add(kv.Value);
        }
        foreach (var c in _scratch)
        {
            _registry.Remove((c.FromNode, c.ToNode));
            Destroy(c.gameObject);
        }
        _scratch.Clear();
    }

    /// <summary>
    /// Point on the cable between two nodes at progress t. Falls back to a
    /// computed curve when no physical cable exists.
    /// </summary>
    public static Vector3 GetPathPoint(BaseNode fromNode, BaseNode toNode, float t)
    {
        CableLink c = Find(fromNode, toNode);
        if (c != null) return c.Evaluate(t);
        Vector3 a = fromNode != null ? fromNode.transform.position : Vector3.zero;
        Vector3 b = toNode != null ? toNode.transform.position : a;
        return EvaluateCurve(a, b, t);
    }

    // ─── Instance ────────────────────────────────────

    public void Initialize(BaseNode fromNode, BaseNode toNode, Material customMaterial = null)
    {
        FromNode = fromNode;
        ToNode = toNode;
        _registry[(fromNode, toNode)] = this;
        BuildCableVisuals(customMaterial);
    }

    /// <summary>Point on this cable's curve (0 = source port, 1 = target port).</summary>
    public Vector3 Evaluate(float t) => SampleCurvePoints(_startPort, _endPort, _sagAmount, Mathf.Clamp01(t));

    private void OnDestroy()
    {
        // Purge this cable (and any dead entries) from the registry.
        List<(BaseNode, BaseNode)> dead = null;
        foreach (var kv in _registry)
        {
            if (ReferenceEquals(kv.Value, this) || kv.Value == null)
            {
                dead ??= new List<(BaseNode, BaseNode)>();
                dead.Add(kv.Key);
            }
        }
        if (dead != null) foreach (var k in dead) _registry.Remove(k);
    }

    private void Update()
    {
        // Auto-cleanup if either node is sold, deleted, or missing
        if (FromNode == null || ToNode == null)
        {
            Destroy(gameObject);
            return;
        }

        if (_cableLine == null) return;

        if (IsDown)
        {
            // Dead cable: thin, dark red and sparking at the break.
            float flicker = GameSettings.ReduceMotion ? 1f : Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.3f);
            Color dead = Color.Lerp(new Color(0.42f, 0.07f, 0.08f, 1f), new Color(0.95f, 0.20f, 0.15f, 1f), flicker > 0.6f ? 1f : 0.15f);
            _cableLine.startWidth = _cableLine.endWidth = 0.045f;
            _cableLine.startColor = _cableLine.endColor = dead;
            if (Time.time >= _nextSpark)
            {
                _nextSpark = Time.time + Random.Range(0.35f, 0.9f);
                VFXManager.Instance?.SpawnParticleBurst(Evaluate(0.5f), new Color(1f, 0.75f, 0.25f), 8, 2f, 0.06f);
            }
            return;
        }
        if (FromNode.IsIsolated || ToNode.IsIsolated)
        {
            _cableLine.startWidth = _cableLine.endWidth = 0.04f;
            _cableLine.startColor = _cableLine.endColor = new Color(0.28f, 0.33f, 0.42f, 1f);
            return;
        }
        _cableLine.startWidth = _cableLine.endWidth = 0.075f;

        // Cable color shifts based on downstream node load
        float fill = ToNode.QueueFill;
        Color baseColor;
        if (fill < 0.5f)
            baseColor = Color.Lerp(new Color(0.22f, 0.82f, 1f, 1f), new Color(0.96f, 0.80f, 0.08f, 1f), fill * 2f);
        else
            baseColor = Color.Lerp(new Color(0.96f, 0.80f, 0.08f, 1f), UIFactory.Rose, (fill - 0.5f) * 2f);

        float pulseSpeed = 3.5f + fill * 4f;
        float pulse = 0.88f + Mathf.Sin(GameSettings.MotionTime * pulseSpeed) * 0.12f;

        Color c = baseColor * pulse;
        c.a = 1f;
        _cableLine.startColor = c;
        _cableLine.endColor = new Color(c.r * 0.92f, c.g * 0.92f, c.b * 0.92f, 1f);
    }

    private void BuildCableVisuals(Material customMaterial)
    {
        _startPort = GetPortPosition(FromNode, ToNode.transform.position);
        _endPort = GetPortPosition(ToNode, FromNode.transform.position);

        Vector3 diff = (_endPort - _startPort);
        Vector3 horizDir = new Vector3(diff.x, 0f, diff.z);
        if (horizDir.sqrMagnitude < 0.001f) horizDir = Vector3.forward;
        horizDir.Normalize();

        float dist = Vector3.Distance(_startPort, _endPort);
        float minPortY = Mathf.Min(_startPort.y, _endPort.y);
        float maxAllowedSag = Mathf.Max(0.04f, minPortY - 0.22f);
        _sagAmount = Mathf.Clamp(dist * 0.055f, 0.04f, maxAllowedSag);

        Vector3[] curvePoints = new Vector3[SegmentCount];
        for (int i = 0; i < SegmentCount; i++)
        {
            float t = (float)i / (SegmentCount - 1);
            curvePoints[i] = SampleCurvePoints(_startPort, _endPort, _sagAmount, t);
        }

        Quaternion plugRot = Quaternion.LookRotation(horizDir, Vector3.up);
        _plugSource = CreatePlug("Plug_Source", _startPort, plugRot, new Color(0.15f, 0.85f, 0.45f));
        _plugTarget = CreatePlug("Plug_Target", _endPort, plugRot, new Color(0.25f, 0.80f, 1f));

        _cableLine = gameObject.AddComponent<LineRenderer>();
        _cableLine.useWorldSpace = true;
        _cableLine.positionCount = SegmentCount;
        _cableLine.SetPositions(curvePoints);
        _cableLine.startWidth = 0.075f;
        _cableLine.endWidth = 0.075f;
        _cableLine.alignment = LineAlignment.View;
        _cableLine.numCapVertices = 6;
        _cableLine.numCornerVertices = 6;
        _cableLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _cableLine.receiveShadows = false;
        _cableLine.material = customMaterial != null ? customMaterial : UIFactory.UnlitMaterial;
        _cableLine.startColor = new Color(0.22f, 0.82f, 1f, 1f);
        _cableLine.endColor = new Color(0.15f, 0.70f, 0.95f, 1f);
    }

    /// <summary>
    /// Computes the surface contact point on any node shape facing the target node.
    /// </summary>
    public static Vector3 GetPortPosition(BaseNode node, Vector3 targetPos)
    {
        if (node == null) return targetPos;

        Collider col = node.GetComponent<Collider>();
        Vector3 port;

        if (col != null && col.enabled)
        {
            port = col.ClosestPoint(new Vector3(targetPos.x, node.transform.position.y, targetPos.z));
            port.y = node.transform.position.y + 0.15f;
        }
        else
        {
            Vector3 diff = (targetPos - node.transform.position);
            diff.y = 0f;
            if (diff.sqrMagnitude < 0.001f) diff = Vector3.forward;
            port = node.transform.position + Vector3.up * 0.15f + diff.normalized * 0.5f;
        }

        return port;
    }

    private static MaterialPropertyBlock _plugBlock;

    private GameObject CreatePlug(string name, Vector3 position, Quaternion rotation, Color ledColor)
    {
        _plugBlock ??= new MaterialPropertyBlock();

        GameObject plug = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plug.name = name;
        plug.transform.SetParent(transform, true);
        plug.transform.position = position;
        plug.transform.rotation = rotation;
        plug.transform.localScale = new Vector3(0.16f, 0.16f, 0.20f);

        Collider col = plug.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = plug.GetComponent<Renderer>();
        if (rend != null)
        {
            UIFactory.UseNodeMaterial(rend, FromNode);
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color chassis = new Color(0.12f, 0.16f, 0.22f);
            _plugBlock.Clear();
            _plugBlock.SetColor("_BaseColor", chassis);
            _plugBlock.SetColor("_Color", chassis);
            rend.SetPropertyBlock(_plugBlock);
        }

        GameObject led = GameObject.CreatePrimitive(PrimitiveType.Cube);
        led.name = "LED";
        led.transform.SetParent(plug.transform, false);
        led.transform.localPosition = new Vector3(0f, 0.52f, 0f);
        led.transform.localScale = new Vector3(0.45f, 0.15f, 0.45f);
        Collider ledCol = led.GetComponent<Collider>();
        if (ledCol != null) Destroy(ledCol);

        Renderer ledRend = led.GetComponent<Renderer>();
        if (ledRend != null)
        {
            UIFactory.UseNodeMaterial(ledRend, FromNode);
            ledRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _plugBlock.Clear();
            _plugBlock.SetColor("_BaseColor", ledColor);
            _plugBlock.SetColor("_Color", ledColor);
            _plugBlock.SetColor("_EmissionColor", ledColor * 2f);
            ledRend.SetPropertyBlock(_plugBlock);
        }

        return plug;
    }

    /// <summary>
    /// Approximate curve between two node centres (used when no cable exists).
    /// </summary>
    public static Vector3 EvaluateCurve(Vector3 startNodePos, Vector3 endNodePos, float t)
    {
        Vector3 diff = (endNodePos - startNodePos);
        Vector3 horizDir = new Vector3(diff.x, 0f, diff.z);
        if (horizDir.sqrMagnitude < 0.001f) horizDir = Vector3.forward;
        horizDir.Normalize();

        Vector3 pStart = startNodePos + Vector3.up * 0.15f + horizDir * 0.5f;
        Vector3 pEnd = endNodePos + Vector3.up * 0.15f - horizDir * 0.5f;

        float dist = Vector3.Distance(pStart, pEnd);
        float minPortY = Mathf.Min(pStart.y, pEnd.y);
        float maxAllowedSag = Mathf.Max(0.04f, minPortY - 0.22f);
        float sag = Mathf.Clamp(dist * 0.055f, 0.04f, maxAllowedSag);

        return SampleCurvePoints(pStart, pEnd, sag, t);
    }

    private static Vector3 SampleCurvePoints(Vector3 pStart, Vector3 pEnd, float sag, float t)
    {
        Vector3 pt = Vector3.Lerp(pStart, pEnd, t);
        // Parabolic sag: 4 * t * (1 - t) peaks at t = 0.5
        float ySag = sag * 4f * t * (1f - t);
        pt.y = Mathf.Max(0.22f, pt.y - ySag);
        return pt;
    }
}

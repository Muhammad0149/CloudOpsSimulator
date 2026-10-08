using UnityEngine;

/// <summary>
/// Physicalized datacenter network cable linking two nodes.
/// Renders a solid, high-definition catenary curve in vibrant cyber-cyan with zero Z-fighting,
/// realistic surface-mounted transceiver plugs, and guided packet paths.
/// </summary>
public class CableLink : MonoBehaviour
{
    public BaseNode FromNode { get; private set; }
    public BaseNode ToNode { get; private set; }

    private LineRenderer _cableLine;
    private GameObject _plugSource;
    private GameObject _plugTarget;

    private const int SegmentCount = 28;
    private Vector3 _startPort;
    private Vector3 _endPort;
    private float _sagAmount = 0.18f;

    public void Initialize(BaseNode fromNode, BaseNode toNode, Material customMaterial = null)
    {
        FromNode = fromNode;
        ToNode = toNode;

        transform.SetParent(fromNode.transform, true);
        BuildCableVisuals();
    }

    private void Update()
    {
        // Auto-cleanup if either node is sold, deleted, or missing
        if (FromNode == null || ToNode == null)
        {
            Destroy(gameObject);
            return;
        }

        // Cable color shifts based on downstream node load
        if (_cableLine != null)
        {
            float fill = ToNode.MaxQueueCapacity > 0
                ? (float)ToNode.CurrentQueueCount / ToNode.MaxQueueCapacity
                : 0f;
            fill = Mathf.Clamp01(fill);

            // Base color: cyan → amber → red based on load
            Color baseColor;
            if (fill < 0.5f)
                baseColor = Color.Lerp(
                    new Color(0.22f, 0.82f, 1f, 1f),    // Cyber Cyan
                    new Color(0.96f, 0.80f, 0.08f, 1f), // Amber
                    fill * 2f);
            else
                baseColor = Color.Lerp(
                    new Color(0.96f, 0.80f, 0.08f, 1f), // Amber
                    new Color(0.94f, 0.27f, 0.27f, 1f), // Red
                    (fill - 0.5f) * 2f);

            // Pulse speed increases with load
            float pulseSpeed = 3.5f + fill * 4f;
            float pulse = 0.88f + Mathf.Sin(Time.time * pulseSpeed) * 0.12f;

            _cableLine.startColor = baseColor * pulse;
            _cableLine.endColor = baseColor * pulse * 0.92f;
        }
    }

    private void BuildCableVisuals()
    {
        _startPort = GetPortPosition(FromNode, ToNode.transform.position);
        _endPort = GetPortPosition(ToNode, FromNode.transform.position);

        Vector3 diff = (_endPort - _startPort);
        Vector3 horizDir = new Vector3(diff.x, 0f, diff.z);
        if (horizDir.sqrMagnitude < 0.001f) horizDir = Vector3.forward;
        horizDir.Normalize();

        float dist = Vector3.Distance(_startPort, _endPort);
        // Moderate sag proportional to distance, with a strict floor clearance of at least 0.22f
        float minPortY = Mathf.Min(_startPort.y, _endPort.y);
        float maxAllowedSag = Mathf.Max(0.04f, minPortY - 0.22f);
        _sagAmount = Mathf.Clamp(dist * 0.055f, 0.04f, maxAllowedSag);

        // Precompute multi-segment curve points
        Vector3[] curvePoints = new Vector3[SegmentCount];
        for (int i = 0; i < SegmentCount; i++)
        {
            float t = (float)i / (SegmentCount - 1);
            curvePoints[i] = SampleCurvePoints(_startPort, _endPort, _sagAmount, t);
        }

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

        // 1. Hardware Transceiver Plugs on node surface
        Quaternion plugRot = Quaternion.LookRotation(horizDir, Vector3.up);
        _plugSource = CreatePlug("Plug_Source", _startPort, plugRot, new Color(0.15f, 0.85f, 0.45f)); // Green LED on sender
        _plugTarget = CreatePlug("Plug_Target", _endPort, plugRot, new Color(0.25f, 0.80f, 1f));     // Cyan LED on receiver

        // 2. Single Solid High-Definition Cyber Cable (Zero Z-Fighting)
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

        Material cableMat = new Material(unlitShader);
        cableMat.color = new Color(0.22f, 0.82f, 1f, 1f); // Vibrant Cyber Cyan #38BDF8
        _cableLine.material = cableMat;
        _cableLine.startColor = new Color(0.22f, 0.82f, 1f, 1f);
        _cableLine.endColor = new Color(0.15f, 0.70f, 0.95f, 1f);
    }

    /// <summary>
    /// Computes the exact surface contact point on any node shape (Sphere, Cube, Cylinder, or Thin Wall)
    /// facing the target node.
    /// </summary>
    public static Vector3 GetPortPosition(BaseNode node, Vector3 targetPos)
    {
        if (node == null) return targetPos;

        Collider col = node.GetComponent<Collider>();
        Vector3 port;

        if (col != null)
        {
            // ClosestPoint finds the exact boundary on any 3D collider surface
            port = col.ClosestPoint(targetPos);
            // Place port at standard rack height (just below upper face)
            port.y = node.transform.position.y + 0.15f;
        }
        else
        {
            Vector3 diff = (targetPos - node.transform.position);
            diff.y = 0f;
            if (diff.sqrMagnitude < 0.001f) diff = Vector3.forward;
            port = node.transform.position + Vector3.up * 0.65f + diff.normalized * 0.5f;
        }

        return port;
    }

    private GameObject CreatePlug(string name, Vector3 position, Quaternion rotation, Color ledColor)
    {
        GameObject plug = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plug.name = name;
        plug.transform.SetParent(transform, true);
        plug.transform.position = position;
        plug.transform.rotation = rotation;
        plug.transform.localScale = new Vector3(0.16f, 0.16f, 0.20f);

        // Strip collider so raycasting is never blocked
        Collider col = plug.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = plug.GetComponent<Renderer>();
        if (rend != null)
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            Material plugMat = new Material(unlitShader);
            plugMat.color = new Color(0.12f, 0.16f, 0.22f); // Dark graphite chassis
            rend.material = plugMat;
        }

        // Tiny illuminated LED status indicator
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
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            Material ledMat = new Material(unlitShader);
            ledMat.color = ledColor;
            ledRend.material = ledMat;
        }

        return plug;
    }

    /// <summary>
    /// Computes the exact 3D point on the catenary curve between two nodes at progress t (0 to 1).
    /// Used by TrafficVisualizer so payload packets glide along the physical wire.
    /// </summary>
    public static Vector3 EvaluateCurve(Vector3 startNodePos, Vector3 endNodePos, float t)
    {
        Vector3 diff = (endNodePos - startNodePos);
        Vector3 horizDir = new Vector3(diff.x, 0f, diff.z);
        if (horizDir.sqrMagnitude < 0.001f) horizDir = Vector3.forward;
        horizDir.Normalize();

        Vector3 pStart = startNodePos + Vector3.up * 0.65f + horizDir * 0.5f;
        Vector3 pEnd = endNodePos + Vector3.up * 0.65f - horizDir * 0.5f;

        float dist = Vector3.Distance(pStart, pEnd);
        float minPortY = Mathf.Min(pStart.y, pEnd.y);
        float maxAllowedSag = Mathf.Max(0.04f, minPortY - 0.22f);
        float sag = Mathf.Clamp(dist * 0.055f, 0.04f, maxAllowedSag);

        return SampleCurvePoints(pStart, pEnd, sag, t);
    }

    private static Vector3 SampleCurvePoints(Vector3 pStart, Vector3 pEnd, float sag, float t)
    {
        Vector3 pt = Vector3.Lerp(pStart, pEnd, t);
        // Parabolic catenary sag formula: 4 * t * (1 - t) peaks at t = 0.5
        float ySag = sag * 4f * t * (1f - t);
        pt.y = Mathf.Max(0.22f, pt.y - ySag);
        return pt;
    }
}

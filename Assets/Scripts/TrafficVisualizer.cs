using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animates color-coded request packets along the physical cables between nodes.
/// Packets are pooled and tinted with a MaterialPropertyBlock (no per-packet
/// material instances), and the number of simultaneous packets is capped.
/// </summary>
public class TrafficVisualizer : MonoBehaviour
{
    public static TrafficVisualizer Instance;
    public GameObject PayloadPrefab; // Small sphere scaled to (0.2, 0.2, 0.2)
    public float TravelSpeed = 4f;   // Cable traversals per second
    public int MaxActivePackets = 250;

    private struct Packet
    {
        public Transform Tr;
        public BaseNode From;
        public BaseNode To;
        public Vector3 Start;
        public Vector3 End;
        public float Progress;
    }

    private readonly List<Packet> _active = new List<Packet>();
    private readonly Stack<GameObject> _pool = new Stack<GameObject>();
    private MaterialPropertyBlock _block;
    private Transform _root;

    private void Awake()
    {
        Instance = this;
        _block = new MaterialPropertyBlock();
        _root = new GameObject("Packets").transform;
    }

    /// <summary>Spawns a packet travelling along the cable from one node to another.</summary>
    public void SpawnPayloadVisual(BaseNode from, BaseNode to, RequestType type = RequestType.Static)
    {
        if (from == null || to == null) return;
        Spawn(from, to, from.transform.position, to.transform.position, type);
    }

    /// <summary>Legacy overload: packet between two world positions.</summary>
    public void SpawnPayloadVisual(Vector3 start, Vector3 end, RequestType type = RequestType.Static)
    {
        Spawn(null, null, start, end, type);
    }

    private void Spawn(BaseNode from, BaseNode to, Vector3 start, Vector3 end, RequestType type)
    {
        if (_active.Count >= MaxActivePackets) return;

        GameObject p = GetPacketObject();
        if (p == null) return;

        Renderer rend = p.GetComponent<Renderer>();
        if (rend != null)
        {
            Color c = RequestTypeInfo.GetColor(type);
            rend.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            _block.SetColor("_EmissionColor", c * 1.5f);
            rend.SetPropertyBlock(_block);
        }

        var packet = new Packet { Tr = p.transform, From = from, To = to, Start = start, End = end, Progress = 0f };
        p.transform.position = PointOf(packet, 0f);
        p.SetActive(true);
        _active.Add(packet);
    }

    private GameObject GetPacketObject()
    {
        while (_pool.Count > 0)
        {
            GameObject pooled = _pool.Pop();
            if (pooled != null) return pooled;
        }

        GameObject p;
        if (PayloadPrefab != null)
        {
            p = Instantiate(PayloadPrefab, _root);
        }
        else
        {
            p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            p.transform.SetParent(_root, false);
            p.transform.localScale = Vector3.one * 0.2f;
        }

        p.name = "Packet";
        foreach (var col in p.GetComponentsInChildren<Collider>()) Destroy(col);
        foreach (var r in p.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p;
    }

    private static Vector3 PointOf(in Packet p, float t)
    {
        if (p.From != null && p.To != null) return CableLink.GetPathPoint(p.From, p.To, t);
        return CableLink.EvaluateCurve(p.Start, p.End, t);
    }

    private void Update()
    {
        float step = Time.deltaTime * TravelSpeed;
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Packet p = _active[i];
            p.Progress += step;

            bool endpointsGone = (p.From == null || p.To == null) && (!ReferenceEquals(p.From, null) || !ReferenceEquals(p.To, null));
            if (p.Progress >= 1f || p.Tr == null || endpointsGone)
            {
                Recycle(p.Tr);
                _active.RemoveAt(i);
                continue;
            }

            p.Tr.position = PointOf(p, p.Progress);
            _active[i] = p;
        }
    }

    private void Recycle(Transform tr)
    {
        if (tr == null) return;
        tr.gameObject.SetActive(false);
        _pool.Push(tr.gameObject);
    }
}

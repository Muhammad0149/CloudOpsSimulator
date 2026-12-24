using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Animates request packets along the physical cables between nodes.
/// Each packet is a camera-facing shape (one shape per request type, matching the HUD
/// legend: ● Static, ■ Read, ♦ Write, ▲ Upload, ○ Search, × Malicious, ◊ Inference) in the
/// type's colour, with a soft glow and a short trail. Packets travel at a constant world
/// speed so they stay on screen long enough to read. They are pooled and share one
/// material; the number of simultaneous packets is capped.
/// </summary>
public class TrafficVisualizer : MonoBehaviour
{
    public static TrafficVisualizer Instance;

    [Header("Legacy")]
    [Tooltip("No longer used: packets are generated shape sprites so each request type is recognisable.")]
    public GameObject PayloadPrefab;

    [Header("Packets")]
    public float PacketSpeed = 6f;          // World units per second along a cable
    public float MinTravelSeconds = 0.45f;  // Very short cables still show the packet
    public float MaxTravelSeconds = 1.6f;
    public float PacketSize = 0.5f;         // World size of the shape
    public float GlowSize = 1.15f;
    public int MaxActivePackets = 400;

    private class PacketVisual
    {
        public GameObject Root;
        public SpriteRenderer Shape;
        public SpriteRenderer Glow;
        public TrailRenderer Trail;
    }

    private struct Packet
    {
        public PacketVisual Visual;
        public BaseNode From;
        public BaseNode To;
        public Vector3 Start;
        public Vector3 End;
        public float Progress;
        public float Duration;
        public bool Spin;
    }

    private const float HeightOffset = 0.18f; // ride just above the cable

    private readonly List<Packet> _active = new List<Packet>();
    private readonly Stack<PacketVisual> _pool = new Stack<PacketVisual>();
    private Transform _root;

    private void Awake()
    {
        Instance = this;
        _root = new GameObject("Packets").transform;
    }

    /// <summary>Spawns a packet travelling along the cable from one node to another.</summary>
    public void SpawnPayloadVisual(BaseNode from, BaseNode to, RequestType type = RequestType.Static, AttackType attack = AttackType.Flood)
    {
        if (from == null || to == null) return;
        Spawn(from, to, from.transform.position, to.transform.position, type, attack);
    }

    /// <summary>Legacy overload: packet between two world positions.</summary>
    public void SpawnPayloadVisual(Vector3 start, Vector3 end, RequestType type = RequestType.Static)
    {
        Spawn(null, null, start, end, type);
    }

    private void Spawn(BaseNode from, BaseNode to, Vector3 start, Vector3 end, RequestType type, AttackType attack = AttackType.Flood)
    {
        if (_active.Count >= MaxActivePackets) return;

        PacketVisual v = GetVisual();
        Color c = RequestTypeInfo.GetColor(type);
        v.Shape.sprite = type == RequestType.Malicious ? UIFactory.GetAttackSprite(attack) : UIFactory.GetPacketSprite(type);
        v.Shape.color = c;
        v.Glow.color = new Color(c.r, c.g, c.b, 0.45f);
        v.Trail.startColor = new Color(c.r, c.g, c.b, 0.75f);
        v.Trail.endColor = new Color(c.r, c.g, c.b, 0f);
        v.Shape.transform.localRotation = Quaternion.identity;

        // Approximate cable length (the curve sags a little) -> constant on-screen speed.
        float length = Vector3.Distance(start, end) * 1.1f;
        float duration = Mathf.Clamp(length / Mathf.Max(0.1f, PacketSpeed), MinTravelSeconds, MaxTravelSeconds);
        if (SandboxRules.Active) duration /= SandboxRules.Current.PacketSpeedScale;

        var packet = new Packet
        {
            Visual = v, From = from, To = to, Start = start, End = end,
            Progress = 0f, Duration = duration, Spin = type == RequestType.Malicious && (attack == AttackType.Flood || attack == AttackType.Malware)
        };

        v.Root.transform.position = PointOf(packet, 0f);
        v.Root.SetActive(true);
        v.Trail.Clear(); // don't streak from where this pooled packet was last used
        _active.Add(packet);
    }

    private PacketVisual GetVisual()
    {
        while (_pool.Count > 0)
        {
            PacketVisual pooled = _pool.Pop();
            if (pooled != null && pooled.Root != null) return pooled;
        }

        var v = new PacketVisual { Root = new GameObject("Packet") };
        v.Root.transform.SetParent(_root, false);

        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(v.Root.transform, false);
        v.Glow = glow.AddComponent<SpriteRenderer>();
        v.Glow.sprite = UIFactory.SoftGlowSprite;
        v.Glow.sharedMaterial = UIFactory.UnlitMaterial;
        v.Glow.sortingOrder = 0;
        float glowSpriteSize = Mathf.Max(0.01f, UIFactory.SoftGlowSprite.bounds.size.x);
        glow.transform.localScale = Vector3.one * (GlowSize / glowSpriteSize);

        GameObject shape = new GameObject("Shape");
        shape.transform.SetParent(v.Root.transform, false);
        shape.transform.localPosition = new Vector3(0f, 0f, -0.01f); // in front of the glow
        v.Shape = shape.AddComponent<SpriteRenderer>();
        v.Shape.sharedMaterial = UIFactory.UnlitMaterial;
        v.Shape.sortingOrder = 1;
        shape.transform.localScale = Vector3.one * PacketSize; // shape sprites are 1x1 world units

        v.Trail = v.Root.AddComponent<TrailRenderer>();
        v.Trail.sharedMaterial = UIFactory.UnlitMaterial;
        v.Trail.time = 0.28f;
        v.Trail.minVertexDistance = 0.05f;
        v.Trail.widthMultiplier = 1f;
        v.Trail.widthCurve = new AnimationCurve(new Keyframe(0f, PacketSize * 0.45f), new Keyframe(1f, 0f));
        v.Trail.numCapVertices = 2;
        v.Trail.alignment = LineAlignment.View;
        v.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        v.Trail.receiveShadows = false;

        v.Root.SetActive(false);
        return v;
    }

    private static Vector3 PointOf(in Packet p, float t)
    {
        Vector3 pos = p.From != null && p.To != null
            ? CableLink.GetPathPoint(p.From, p.To, t)
            : CableLink.EvaluateCurve(p.Start, p.End, t);
        return pos + Vector3.up * HeightOffset;
    }

    private void Update()
    {
        Camera cam = Camera.main;
        Quaternion facing = cam != null ? cam.transform.rotation : Quaternion.identity;
        float dt = Time.deltaTime;
        float spin = GameSettings.MotionTime * 240f;

        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Packet p = _active[i];
            p.Progress += dt / p.Duration;

            bool endpointsGone = (p.From == null || p.To == null) && (!ReferenceEquals(p.From, null) || !ReferenceEquals(p.To, null));
            if (p.Progress >= 1f || p.Visual == null || p.Visual.Root == null || endpointsGone)
            {
                Recycle(p.Visual);
                _active.RemoveAt(i);
                continue;
            }

            Transform tr = p.Visual.Root.transform;
            tr.position = PointOf(p, p.Progress);
            tr.rotation = facing;
            if (p.Spin) p.Visual.Shape.transform.localRotation = Quaternion.Euler(0f, 0f, spin);
            _active[i] = p;
        }
    }

    private void Recycle(PacketVisual v)
    {
        if (v == null || v.Root == null) return;
        v.Root.SetActive(false);
        _pool.Push(v);
    }
}

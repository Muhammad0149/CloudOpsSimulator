using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Draws a <see cref="NetworkDesign"/> as a flat diagram and lets request packets run through it.
/// Packets follow the same rules as the game: they prefer a service that completes their type,
/// and security services stop attacks. Runs on unscaled time, so it also works while paused.
/// </summary>
public class NetworkDiagram : MonoBehaviour
{
    private class Packet
    {
        public RectTransform Rect;
        public Image Image;
        public RequestType Type;
        public int From;
        public int To = -1;
        public float Progress;
        public float Wait;
    }

    private const float ChipWidth = 116f;
    private const float ChipHeight = 60f;

    private NetworkDesign _design;
    private float _scale;
    private Vector2[] _positions;
    private RectTransform[] _chips;
    private float[] _pulse;
    private bool _hasSecurity;
    private readonly List<int> _entries = new List<int>();
    private readonly List<Packet> _packets = new List<Packet>();
    private readonly List<int> _candidates = new List<int>();
    private readonly System.Random _random = new System.Random();

    /// <param name="size">Area the diagram may use.</param>
    /// <param name="highlight">Node to outline, or -1.</param>
    public static NetworkDiagram Create(Transform parent, NetworkDesign design, Vector2 size, float scale, int packetCount, int highlight = -1)
    {
        RectTransform rt = UIFactory.CreateRect("NetworkDiagram", parent);
        rt.sizeDelta = size;
        NetworkDiagram d = rt.gameObject.AddComponent<NetworkDiagram>();
        d.Build(design, size, scale, packetCount, highlight);
        return d;
    }

    private void Build(NetworkDesign design, Vector2 size, float scale, int packetCount, int highlight)
    {
        _design = design;
        _scale = scale;
        Vector2 chip = new Vector2(ChipWidth, ChipHeight) * scale;

        // Fit the design's grid into the area, centred.
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
        foreach (var n in design.Nodes)
        {
            min = Vector2.Min(min, new Vector2(n.x, n.y));
            max = Vector2.Max(max, new Vector2(n.x, n.y));
        }
        Vector2 span = max - min, centre = (min + max) * 0.5f;
        float stepX = span.x > 0f ? Mathf.Min((size.x - chip.x) / span.x, 260f * scale) : 0f;
        float stepY = span.y > 0f ? Mathf.Min((size.y - chip.y) / span.y, 130f * scale) : 0f;

        int count = design.Nodes.Length;
        _positions = new Vector2[count];
        _chips = new RectTransform[count];
        _pulse = new float[count];
        for (int i = 0; i < count; i++)
            _positions[i] = new Vector2((design.Nodes[i].x - centre.x) * stepX, (design.Nodes[i].y - centre.y) * stepY);

        var hasInput = new bool[count];
        foreach (var link in design.Links)
        {
            CreateLink(_positions[link.from], _positions[link.to]);
            hasInput[link.to] = true;
        }
        for (int i = 0; i < count; i++)
        {
            if (!hasInput[i]) _entries.Add(i);
            if (Info(i).Blocks) _hasSecurity = true;
        }

        for (int i = 0; i < packetCount; i++)
        {
            RectTransform rt = UIFactory.CreateRect("Packet", transform);
            rt.sizeDelta = Vector2.one * 17f * scale;
            Image img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            _packets.Add(new Packet { Rect = rt, Image = img, Wait = i * 0.45f });
            rt.gameObject.SetActive(false);
        }

        // Chips last, so packets disappear underneath them.
        for (int i = 0; i < count; i++) _chips[i] = CreateChip(Info(i), _positions[i], chip, i == highlight);
    }

    private ServiceInfo Info(int node) => ServiceCatalog.All[_design.Nodes[node].service];

    private void CreateLink(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        Image line = UIFactory.CreatePanel(transform, "Link", new Color(0.22f, 0.74f, 0.97f, 0.38f), false, false);
        line.rectTransform.sizeDelta = new Vector2(d.magnitude, 2.5f * _scale);
        line.rectTransform.anchoredPosition = (a + b) * 0.5f;
        line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

        // The Upload symbol is a triangle that points up.
        Image arrow = UIFactory.CreatePanel(transform, "Arrow", new Color(0.45f, 0.83f, 0.99f, 0.8f), false, false);
        arrow.sprite = UIFactory.GetPacketSprite(RequestType.Upload);
        arrow.rectTransform.sizeDelta = Vector2.one * 13f * _scale;
        arrow.rectTransform.anchoredPosition = (a + b) * 0.5f;
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
    }

    private RectTransform CreateChip(ServiceInfo info, Vector2 position, Vector2 size, bool highlight)
    {
        ColorUtility.TryParseHtmlString(info.Hex, out Color accent);
        Image bg = UIFactory.CreatePanel(transform, info.ShortName, Color.Lerp(new Color(0.04f, 0.06f, 0.11f, 1f), accent, highlight ? 0.22f : 0.10f), true, false);
        bg.rectTransform.sizeDelta = size;
        bg.rectTransform.anchoredPosition = position;

        Image frame = UIFactory.CreatePanel(bg.transform, "Frame", new Color(accent.r, accent.g, accent.b, highlight ? 1f : 0.55f), true, false);
        frame.sprite = UIFactory.RoundedFrameSprite;
        UIFactory.Fill(frame.rectTransform);

        TextMeshProUGUI label = UIFactory.CreateText(bg.transform, "Label",
            $"<color={info.Hex}><b>{info.Tag}</b></color>\n<size=68%>{info.ShortName}</size>", 19f * _scale, TextAlignmentOptions.Center);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Fill(label.rectTransform);
        return bg.rectTransform;
    }

    // ─── Traffic ─────────────────────────────────────

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        foreach (Packet p in _packets) Advance(p, dt);
        for (int i = 0; i < _chips.Length; i++)
        {
            _pulse[i] = Mathf.Max(0f, _pulse[i] - dt * 4f);
            _chips[i].localScale = Vector3.one * (1f + 0.07f * _pulse[i]);
        }
    }

    private void Advance(Packet p, float dt)
    {
        if (p.Wait > 0f || p.To < 0)
        {
            p.Wait -= dt;
            if (p.Wait <= 0f && !Launch(p)) p.Wait = 1f;
            return;
        }

        Vector2 a = _positions[p.From], b = _positions[p.To];
        p.Progress += dt * 135f * _scale / Mathf.Max(1f, Vector2.Distance(a, b));
        if (p.Progress < 1f)
        {
            p.Rect.anchoredPosition = Vector2.Lerp(a, b, p.Progress);
            return;
        }

        _pulse[p.To] = 1f;
        ServiceInfo info = Info(p.To);
        bool stopped = p.Type == RequestType.Malicious && info.Blocks;
        // Caches miss now and then, so some packets carry on.
        bool completed = info.CanHandle(p.Type) && (info.OnlyHandles || _random.NextDouble() < 0.8);
        int next = stopped || completed ? -1 : PickNext(p.To, p.Type);
        if (next < 0)
        {
            p.Rect.gameObject.SetActive(false);
            p.Wait = 0.2f + (float)_random.NextDouble() * 1.2f;
            return;
        }
        Travel(p, p.To, next);
    }

    private bool Launch(Packet p)
    {
        int start = _entries.Count > 0 ? _entries[_random.Next(_entries.Count)] : 0;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            RequestType type = RequestTypeInfo.All[_random.Next(RequestTypeInfo.All.Length)];
            if (type == RequestType.Malicious && !_hasSecurity) continue;
            int next = PickNext(start, type);
            if (next < 0) continue;

            p.Type = type;
            p.Image.sprite = UIFactory.GetPacketSprite(type);
            p.Image.color = RequestTypeInfo.GetColor(type);
            p.Rect.gameObject.SetActive(true);
            Travel(p, start, next);
            return true;
        }
        return false;
    }

    private void Travel(Packet p, int from, int to)
    {
        p.From = from;
        p.To = to;
        p.Progress = 0f;
        p.Rect.anchoredPosition = _positions[from];
    }

    /// <summary>The next node for a packet: one that completes its type if possible, otherwise one that passes it on.</summary>
    private int PickNext(int node, RequestType type)
    {
        _candidates.Clear();
        foreach (var link in _design.Links)
            if (link.from == node && Info(link.to).CanHandle(type) && Info(link.to).OnlyHandles) _candidates.Add(link.to);
        if (_candidates.Count == 0)
        {
            foreach (var link in _design.Links)
                if (link.from == node && !Info(link.to).OnlyHandles) _candidates.Add(link.to);
        }
        return _candidates.Count == 0 ? -1 : _candidates[_random.Next(_candidates.Count)];
    }
}

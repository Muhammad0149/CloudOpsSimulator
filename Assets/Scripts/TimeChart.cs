using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>One line of a <see cref="TimeChart"/>.</summary>
public class ChartSeries
{
    public string Name;
    public Color Color;
    public float[] Values;
}

/// <summary>What a <see cref="TimeChart"/> shows. All series share one scale.</summary>
public class ChartData
{
    public string Title = "";
    public float[] Times; // one per value, rising
    public List<ChartSeries> Series = new List<ChartSeries>();
    public Func<float, string> Format = v => v.ToString("0");
    public float? FixedMax;
    public (float value, string label)? Target;                      // dashed line
    public List<(float from, float to)> Shades;                      // tinted stretches of time
    public List<(float time, string label)> Marks;                   // upright lines
}

/// <summary>
/// A line chart over time with grid, scale and a cursor: pointing at it shows the values of that moment
/// in its title row. Built from UI objects; the data doesn't change afterwards.
/// </summary>
public class TimeChart : MonoBehaviour
{
    private const float Left = 72f, Right = 16f, Top = 44f, Bottom = 28f;
    private const float LabelSize = 13f;
    private static readonly Color GridColor = new Color(0.16f, 0.22f, 0.33f, 0.75f);
    private static readonly float[] TimeSteps = { 5f, 10f, 15f, 30f, 60f, 120f, 300f, 600f, 1200f, 1800f, 3600f, 7200f };

    private ChartData _data;
    private RectTransform _plot;
    private Image _cursor;
    private readonly List<Image> _dots = new List<Image>();
    private TextMeshProUGUI _readout;
    private float _min, _max, _start, _end;
    private int _shown = -2;

    /// <summary>Raised when the mouse moves to another moment (-1: it left the chart).</summary>
    public Action<int> Hovered;

    /// <summary>Builds the chart inside a panel, which must already have its final size.</summary>
    public static TimeChart Create(RectTransform panel, ChartData data, Vector2 size)
    {
        TimeChart chart = panel.gameObject.AddComponent<TimeChart>();
        chart.Build(panel, data, size - new Vector2(Left + Right, Top + Bottom));
        return chart;
    }

    private void Build(RectTransform panel, ChartData data, Vector2 plotSize)
    {
        _data = data;
        _start = data.Times[0];
        _end = Mathf.Max(data.Times[data.Times.Length - 1], _start + 1f);

        TextMeshProUGUI title = UIFactory.CreateText(panel, "Title", $"<b>{data.Title}</b>", 15f, TextAlignmentOptions.MidlineLeft);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(0f, 30f));
        _readout = UIFactory.CreateText(panel, "Readout", "", 15f, TextAlignmentOptions.MidlineRight);
        _readout.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(_readout.rectTransform, new Vector2(0.3f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Right, -6f), new Vector2(0f, 30f));

        _plot = UIFactory.CreateRect("Plot", panel);
        UIFactory.Fill(_plot, Left, Bottom, Right, Top);

        BuildShades();
        BuildScale();
        BuildTimeAxis(plotSize.x);
        BuildMarks(plotSize.x);
        if (data.Target.HasValue && data.Target.Value.value <= _max && data.Target.Value.value >= _min) BuildTarget(plotSize.x);

        for (int s = 0; s < data.Series.Count; s++)
        {
            ChartSeries series = data.Series[s];
            RectTransform rt = UIFactory.CreateRect("Line_" + series.Name, _plot);
            UIFactory.Fill(rt);
            ChartLine line = rt.gameObject.AddComponent<ChartLine>();
            line.raycastTarget = false;
            line.color = series.Color;
            line.FillAlpha = data.Series.Count == 1 ? 0.025f : 0f; // looks stronger than it sounds: the project blends in linear colour space
            line.Baseline = Y(Mathf.Max(0f, _min));
            var points = new Vector2[data.Times.Length];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(X(data.Times[i]), Y(series.Values[i]));
            line.Points = points;
        }

        _cursor = UIFactory.CreatePanel(_plot, "Cursor", new Color(1f, 1f, 1f, 0.45f), false, false);
        foreach (ChartSeries series in data.Series)
        {
            Image ring = UIFactory.CreatePanel(_plot, "Dot", UIFactory.PanelInset, false, false);
            ring.sprite = UIFactory.CircleSprite;
            Image dot = UIFactory.CreatePanel(ring.transform, "Fill", series.Color, false, false);
            dot.sprite = UIFactory.CircleSprite;
            UIFactory.Fill(dot.rectTransform, 2f, 2f, 2f, 2f);
            _dots.Add(ring);
        }
        SetCursor(-1);
    }

    // ─── Scale ───────────────────────────────────────

    private float X(float time) => Mathf.Clamp01((time - _start) / (_end - _start));
    private float Y(float value) => Mathf.Clamp01((value - _min) / (_max - _min));

    private void BuildScale()
    {
        float low = 0f, high = 0f;
        foreach (ChartSeries s in _data.Series)
            foreach (float v in s.Values)
            {
                low = Mathf.Min(low, v);
                high = Mathf.Max(high, v);
            }
        if (_data.FixedMax.HasValue) high = _data.FixedMax.Value;
        if (high - low < 0.001f) high = low + 1f;

        float step = NiceStep((high - low) / 4f);
        _min = Mathf.Floor(low / step + 0.001f) * step;
        _max = Mathf.Ceil(high / step - 0.001f) * step;

        for (float v = _min; v <= _max + step * 0.01f; v += step)
        {
            bool zero = Mathf.Abs(v) < step * 0.01f;
            Image line = UIFactory.CreatePanel(_plot, "Grid", zero ? new Color(0.35f, 0.44f, 0.58f, 0.9f) : GridColor, false, false);
            UIFactory.Place(line.rectTransform, new Vector2(0f, Y(v)), new Vector2(1f, Y(v)), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 1f));
            Label(_data.Format(zero ? 0f : v), new Vector2(0f, Y(v)), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), TextAlignmentOptions.MidlineRight);
        }
    }

    /// <summary>1, 2, 2.5 or 5 times a power of ten.</summary>
    private static float NiceStep(float rough)
    {
        float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(rough)));
        foreach (float m in new[] { 1f, 2f, 2.5f, 5f }) if (rough <= m * power * 1.001f) return m * power;
        return 10f * power;
    }

    private void BuildTimeAxis(float width)
    {
        float length = _end - _start;
        int most = Mathf.Max(2, Mathf.FloorToInt(width / 70f));
        float step = TimeSteps[TimeSteps.Length - 1];
        foreach (float s in TimeSteps)
        {
            if (length / s > most) continue;
            step = s;
            break;
        }
        for (float t = 0f; t <= length + 0.01f; t += step)
            Label(Clock(t), new Vector2(t / length, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), TextAlignmentOptions.Top);
    }

    private void Label(string text, Vector2 anchor, Vector2 pivot, Vector2 offset, TextAlignmentOptions align)
    {
        TextMeshProUGUI t = UIFactory.CreateText(_plot, "Label", text, LabelSize, align, UIFactory.TextMuted);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(t.rectTransform, anchor, anchor, pivot, offset, new Vector2(64f, 18f));
    }

    public static string Clock(float seconds) => $"{Mathf.FloorToInt(seconds / 60f)}:{Mathf.FloorToInt(seconds % 60f):00}";

    // ─── Context ─────────────────────────────────────

    private void BuildShades()
    {
        if (_data.Shades == null) return;
        Color c = UIFactory.Rose;
        foreach (var (from, to) in _data.Shades)
        {
            if (to <= _start || from >= _end) continue;
            Image shade = UIFactory.CreatePanel(_plot, "Shade", new Color(c.r, c.g, c.b, 0.045f), false, false);
            shade.rectTransform.anchorMin = new Vector2(X(from), 0f);
            shade.rectTransform.anchorMax = new Vector2(Mathf.Max(X(to), X(from) + 0.004f), 1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        }
    }

    private void BuildMarks(float width)
    {
        if (_data.Marks == null) return;
        float free = 0f; // labels only where there is room
        foreach (var (time, label) in _data.Marks)
        {
            if (time < _start || time > _end) continue;
            float x = X(time);
            Image line = UIFactory.CreatePanel(_plot, "Mark", GridColor, false, false);
            UIFactory.Place(line.rectTransform, new Vector2(x, 0f), new Vector2(x, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 0f));
            if (x * width < free || x * width > width - 26f) continue;
            free = x * width + 44f;
            TextMeshProUGUI t = UIFactory.CreateText(_plot, "MarkLabel", label, LabelSize, TextAlignmentOptions.TopLeft, UIFactory.TextDim);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(t.rectTransform, new Vector2(x, 1f), new Vector2(x, 1f), new Vector2(0f, 0f), new Vector2(2f, 1f), new Vector2(40f, 15f));
        }
    }

    private void BuildTarget(float width)
    {
        var (value, label) = _data.Target.Value;
        for (float x = 0f; x < width; x += 10f)
        {
            Image dash = UIFactory.CreatePanel(_plot, "Target", UIFactory.TextMuted, false, false);
            UIFactory.Place(dash.rectTransform, new Vector2(0f, Y(value)), new Vector2(0f, Y(value)), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(Mathf.Min(6f, width - x), 1.5f));
        }
        TextMeshProUGUI t = UIFactory.CreateText(_plot, "TargetLabel", label, LabelSize, TextAlignmentOptions.TopRight, UIFactory.TextMuted);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(t.rectTransform, new Vector2(1f, Y(value)), new Vector2(1f, Y(value)), new Vector2(1f, 1f), new Vector2(-2f, -3f), new Vector2(160f, 18f));
    }

    // ─── Cursor ──────────────────────────────────────

    private void Update()
    {
        if (Mouse.current == null || Hovered == null) return;
        int index = -1;
        Vector2 mouse = Mouse.current.position.ReadValue();
        if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, mouse) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_plot, mouse, null, out Vector2 local))
        {
            float time = Mathf.Lerp(_start, _end, Mathf.InverseLerp(_plot.rect.xMin, _plot.rect.xMax, local.x));
            index = 0;
            for (int i = 1; i < _data.Times.Length; i++)
                if (Mathf.Abs(_data.Times[i] - time) < Mathf.Abs(_data.Times[index] - time)) index = i;
        }
        if (index == _hovered) return;
        _hovered = index;
        Hovered(index);
    }

    private int _hovered = -1;

    /// <summary>Shows the values of one moment, or the latest ones for -1.</summary>
    public void SetCursor(int index)
    {
        if (index == _shown) return;
        _shown = index;
        bool on = index >= 0;
        int i = on ? index : _data.Times.Length - 1;
        float x = X(_data.Times[i]);

        _cursor.gameObject.SetActive(on);
        UIFactory.Place(_cursor.rectTransform, new Vector2(x, 0f), new Vector2(x, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 0f));

        var text = new System.Text.StringBuilder();
        if (on) text.Append($"<color={UIFactory.HexMuted}>at {Clock(_data.Times[i] - _start)}</color>");
        for (int s = 0; s < _data.Series.Count; s++)
        {
            ChartSeries series = _data.Series[s];
            float y = Y(series.Values[i]);
            UIFactory.Place(_dots[s].rectTransform, new Vector2(x, y), new Vector2(x, y), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            if (text.Length > 0) text.Append("    ");
            // One line needs no legend: the title names it.
            if (_data.Series.Count > 1) text.Append($"<color={UIFactory.Hex(series.Color)}>●</color> {series.Name} ");
            text.Append($"<b>{_data.Format(series.Values[i])}</b>");
        }
        _readout.text = text.ToString();
    }
}

/// <summary>Draws a smooth-edged line, optionally with a light fill down to a baseline. Points are 0-1 in both directions.</summary>
public class ChartLine : MaskableGraphic
{
    public Vector2[] Points;
    public float FillAlpha;
    public float Baseline;

    private const float HalfWidth = 1.1f, Feather = 0.9f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Points == null || Points.Length < 2) return;
        Rect r = rectTransform.rect;
        Vector2 At(int i) => new Vector2(r.xMin + Points[i].x * r.width, r.yMin + Points[i].y * r.height);

        Color32 solid = color, clear = new Color(color.r, color.g, color.b, 0f), fill = new Color(color.r, color.g, color.b, color.a * FillAlpha);
        float floor = r.yMin + Baseline * r.height;
        if (FillAlpha > 0f)
        {
            for (int i = 0; i < Points.Length; i++)
            {
                Vector2 p = At(i);
                vh.AddVert(p, fill, Vector2.zero);
                vh.AddVert(new Vector2(p.x, floor), fill, Vector2.zero);
                if (i == 0) continue;
                int v = 2 * i;
                vh.AddTriangle(v - 2, v, v - 1);
                vh.AddTriangle(v - 1, v, v + 1);
            }
        }

        int first = vh.currentVertCount;
        for (int i = 0; i < Points.Length; i++)
        {
            Vector2 p = At(i);
            Vector2 before = i > 0 ? (p - At(i - 1)).normalized : Vector2.zero;
            Vector2 after = i < Points.Length - 1 ? (At(i + 1) - p).normalized : Vector2.zero;
            Vector2 along = (before + after).normalized;
            if (along == Vector2.zero) along = after != Vector2.zero ? after : Vector2.right;
            Vector2 side = new Vector2(-along.y, along.x);
            // Corners are widened so the line keeps its thickness, up to a limit for very sharp ones.
            Vector2 edge = after != Vector2.zero ? after : before;
            float corner = 1f / Mathf.Max(0.7f, Mathf.Abs(Vector2.Dot(side, new Vector2(-edge.y, edge.x))));

            vh.AddVert(p + side * (HalfWidth + Feather) * corner, clear, Vector2.zero);
            vh.AddVert(p + side * HalfWidth * corner, solid, Vector2.zero);
            vh.AddVert(p - side * HalfWidth * corner, solid, Vector2.zero);
            vh.AddVert(p - side * (HalfWidth + Feather) * corner, clear, Vector2.zero);
            if (i == 0) continue;
            int v = first + 4 * i;
            for (int k = 0; k < 3; k++)
            {
                vh.AddTriangle(v - 4 + k, v + k, v - 3 + k);
                vh.AddTriangle(v - 3 + k, v + k, v + 1 + k);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Shared visual language for all procedurally-built UI:
/// palette, procedurally generated sprites (rounded panels, circles, stars)
/// and small builders for panels, text and buttons.
/// Sprites are generated once at runtime, so no art assets are required and
/// glyphs missing from the default TMP font (★, emoji) are never needed.
/// </summary>
public static class UIFactory
{
    // ─── Palette ─────────────────────────────────────
    public static readonly Color Backdrop    = new Color(0.010f, 0.018f, 0.040f, 0.88f);
    public static readonly Color Panel       = new Color(0.035f, 0.052f, 0.095f, 0.96f);
    public static readonly Color PanelRaised = new Color(0.060f, 0.090f, 0.160f, 0.97f);
    public static readonly Color PanelInset  = new Color(0.020f, 0.032f, 0.065f, 0.95f);
    public static readonly Color Border      = new Color(0.16f, 0.24f, 0.38f, 1f);

    public static readonly Color Accent  = new Color(0.22f, 0.74f, 0.97f);  // Sky 400  #38BDF8
    public static Color Emerald => GamePalette.Good; // the three status colours follow the
    public static Color Amber   => GamePalette.Warn; // colour-blind setting
    public static Color Rose    => GamePalette.Bad;
    public static readonly Color Gold    = new Color(0.98f, 0.80f, 0.08f);  // #FACC15
    public static readonly Color Violet  = new Color(0.66f, 0.33f, 0.97f);

    // Dark enough for a contrast of at least 4.5:1 with the light labels on them.
    public static readonly Color ButtonPrimary  = new Color(0.04f, 0.33f, 0.22f);
    public static readonly Color ButtonSelected = new Color(0.07f, 0.27f, 0.50f);
    public static readonly Color ButtonTutorial = new Color(0.36f, 0.27f, 0.02f);

    public static readonly Color TextPrimary = new Color(0.89f, 0.92f, 0.97f);
    public static readonly Color TextMuted   = new Color(0.58f, 0.64f, 0.72f);
    public static readonly Color TextDim     = new Color(0.51f, 0.57f, 0.67f);

    public const string HexAccent = "#38BDF8";
    public static string HexGood => GamePalette.GoodHex;
    public static string HexWarn => GamePalette.WarnHex;
    public static string HexBad => GamePalette.BadHex;
    public const string HexGold = "#FACC15";
    public const string HexMuted = "#A9B6C9";
    public const string HexDim = "#8291AB";
    public const string HexText = "#E2E8F0";

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    /// <summary>Green → amber → red ramp for load/saturation displays.</summary>
    public static Color LoadColor(float fill)
    {
        fill = Mathf.Clamp01(fill);
        if (fill < 0.5f) return Color.Lerp(Emerald, Amber, fill * 2f);
        return Color.Lerp(Amber, Rose, (fill - 0.5f) * 2f);
    }

    // ─── Fonts ───────────────────────────────────────

    /// <summary>The bold weight of the default font (the font that is used for &lt;b&gt;).</summary>
    public static TMP_FontAsset BoldFont
    {
        get
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null) return null;
            TMP_FontWeightPair[] weights = font.fontWeightTable;
            TMP_FontAsset bold = weights != null && weights.Length > 7 ? weights[7].regularTypeface : null;
            return bold != null ? bold : font;
        }
    }

    // ─── Generated Sprites ───────────────────────────

    private static Sprite _rounded;
    private static Sprite _roundedSmall;
    private static Sprite _circle;
    private static Sprite _star;
    private static Sprite _softGlow;
    private static Sprite _roundedFrame;
    private static Material _unlit;

    /// <summary>9-sliced rounded rectangle (12px corners).</summary>
    public static Sprite RoundedSprite
    {
        get
        {
            if (_rounded == null) _rounded = CreateRoundedSprite(64, 12f, 16);
            return _rounded;
        }
    }

    /// <summary>9-sliced rounded rectangle with tighter (6px) corners for small chips.</summary>
    public static Sprite RoundedSmallSprite
    {
        get
        {
            if (_roundedSmall == null) _roundedSmall = CreateRoundedSprite(32, 6f, 8);
            return _roundedSmall;
        }
    }

    public static Sprite CircleSprite
    {
        get
        {
            if (_circle == null) _circle = CreateCircleSprite(64);
            return _circle;
        }
    }

    public static Sprite StarSprite
    {
        get
        {
            if (_star == null) _star = CreateStarSprite(96);
            return _star;
        }
    }

    /// <summary>9-sliced rounded outline (3px stroke), used for highlight frames.</summary>
    public static Sprite RoundedFrameSprite
    {
        get
        {
            if (_roundedFrame == null) _roundedFrame = CreateRoundedSprite(64, 12f, 16, 3f);
            return _roundedFrame;
        }
    }

    // ─── Request-type packet shapes ──────────────────
    // Same shapes as RequestTypeInfo.GetGlyph: ● ■ ♦ ▲ ○ × ◊

    private static Sprite[] _packetSprites;

    /// <summary>White shape sprite for a request type (tint it with the type colour).</summary>
    public static Sprite GetPacketSprite(RequestType type)
    {
        if (_packetSprites == null)
        {
            _packetSprites = new Sprite[RequestTypeInfo.All.Length];
            for (int i = 0; i < _packetSprites.Length; i++)
                _packetSprites[i] = CreateSdfSprite(64, "Packet_" + (RequestType)i, PacketShapeSdf((RequestType)i));
        }
        int idx = (int)type;
        return idx >= 0 && idx < _packetSprites.Length ? _packetSprites[idx] : _packetSprites[0];
    }

    /// <summary>Signed distance (in -1..1 sprite space, negative = inside) for each packet shape.</summary>
    private static System.Func<Vector2, float> PacketShapeSdf(RequestType type)
    {
        switch (type)
        {
            case RequestType.Read: // square
                return p => { Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - new Vector2(0.62f, 0.62f);
                              return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - 0.12f; };
            case RequestType.Write: // diamond
                return p => (Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.92f) * 0.7071f;
            case RequestType.Upload: // triangle (pointing up)
                return p =>
                {
                    Vector2 q = new Vector2(Mathf.Abs(p.x), p.y + 0.25f);
                    float edge = (q.x * 0.866f + (q.y - 0.95f) * 0.5f);
                    return Mathf.Max(edge, -q.y - 0.45f);
                };
            case RequestType.Search: // ring
                return p => Mathf.Abs(p.magnitude - 0.68f) - 0.18f;
            case RequestType.Malicious: // cross
                return p =>
                {
                    Vector2 r = new Vector2(Mathf.Abs(p.x + p.y), Mathf.Abs(p.x - p.y)) * 0.7071f;
                    float a = Mathf.Max(r.x - 0.2f, r.y - 0.88f);
                    float b = Mathf.Max(r.y - 0.2f, r.x - 0.88f);
                    return Mathf.Min(a, b);
                };
            case RequestType.Inference: // hollow diamond
                return p => Mathf.Abs((Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.78f) * 0.7071f) - 0.13f;
            default: // Static: circle
                return p => p.magnitude - 0.78f;
        }
    }

    // ─── Attack packet shapes ────────────────────────
    // Same shapes as AttackTypeInfo.GetGlyph: × ▼ □ ¤

    private static Sprite[] _attackSprites;

    /// <summary>White shape sprite for an attack type (tint it with the colour of Malicious).</summary>
    public static Sprite GetAttackSprite(AttackType type)
    {
        if (_attackSprites == null)
        {
            _attackSprites = new Sprite[AttackTypeInfo.Count];
            foreach (AttackType t in AttackTypeInfo.All)
                _attackSprites[(int)t] = t == AttackType.Flood ? GetPacketSprite(RequestType.Malicious) : CreateSdfSprite(64, "Attack_" + t, AttackShapeSdf(t));
        }
        return _attackSprites[(int)type];
    }

    private static System.Func<Vector2, float> AttackShapeSdf(AttackType type)
    {
        switch (type)
        {
            case AttackType.Injection: // triangle pointing down
                System.Func<Vector2, float> up = PacketShapeSdf(RequestType.Upload);
                return p => up(new Vector2(p.x, -p.y));
            case AttackType.Passwords: // hollow square
                return p => Mathf.Abs(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - 0.62f) - 0.16f;
            default: // Malware: disc with eight spikes, like a virus
                return p =>
                {
                    float angle = Mathf.Repeat(Mathf.Atan2(p.y, p.x) + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
                    float along = p.magnitude * Mathf.Cos(angle), across = Mathf.Abs(p.magnitude * Mathf.Sin(angle));
                    return Mathf.Min(p.magnitude - 0.52f, Mathf.Max(across - 0.11f, along - 0.95f));
                };
        }
    }

    private static Sprite CreateSdfSprite(int size, string name, System.Func<Vector2, float> sdf)
    {
        Texture2D tex = NewTexture(size, size, name);
        Color32[] px = new Color32[size * size];
        float pixel = 2f / size; // one pixel in -1..1 space
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float a = Mathf.Clamp01(0.5f - sdf(p) / pixel);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>Radial soft glow, used for decorative backgrounds.</summary>
    public static Sprite SoftGlowSprite
    {
        get
        {
            if (_softGlow == null) _softGlow = CreateSoftGlowSprite(128);
            return _softGlow;
        }
    }

    /// <summary>Unlit material that respects vertex colors (LineRenderers, rings).</summary>
    public static Material UnlitMaterial
    {
        get
        {
            if (_unlit == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _unlit = new Material(shader) { name = "CloudOps_UnlitVertexColor" };
            }
            return _unlit;
        }
    }

    /// <summary>
    /// Gives a CreatePrimitive object the material of a node's own mesh. Unity's default
    /// primitive material is not URP-compatible in built players and renders magenta there.
    /// </summary>
    public static void UseNodeMaterial(Renderer target, Component node)
    {
        if (target == null) return;
        Renderer source = node != null ? node.GetComponent<Renderer>() : null;
        target.sharedMaterial = source != null && source.sharedMaterial != null ? source.sharedMaterial : UnlitMaterial;
    }

    private static Texture2D NewTexture(int w, int h, string name)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        return tex;
    }

    private static Sprite CreateRoundedSprite(int size, float radius, int border, float stroke = 0f)
    {
        Texture2D tex = NewTexture(size, size, "RoundedRect");
        Color32[] px = new Color32[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Signed distance to a rounded box
                float px0 = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float py0 = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float ox = Mathf.Max(px0, 0f), oy = Mathf.Max(py0, 0f);
                float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(px0, py0), 0f) - radius;
                float a = Mathf.Clamp01(0.5f - dist);
                if (stroke > 0f) a *= Mathf.Clamp01(dist + stroke + 0.5f); // hollow: keep only the outer band
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    private static Sprite CreateCircleSprite(int size)
    {
        Texture2D tex = NewTexture(size, size, "Circle");
        Color32[] px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float a = Mathf.Clamp01(r - 0.5f - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateSoftGlowSprite(int size)
    {
        Texture2D tex = NewTexture(size, size, "SoftGlow");
        Color32[] px = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 2.2f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateStarSprite(int size)
    {
        // Five-point star polygon
        Vector2[] poly = new Vector2[10];
        Vector2 c = new Vector2(size / 2f, size / 2f - size * 0.03f);
        float outer = size * 0.48f, inner = outer * 0.42f;
        for (int i = 0; i < 10; i++)
        {
            float ang = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float rad = (i % 2 == 0) ? outer : inner;
            poly[i] = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
        }

        Texture2D tex = NewTexture(size, size, "Star");
        Color32[] px = new Color32[size * size];
        const int ss = 4; // 4x4 supersampling for smooth edges
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                        if (PointInPolygon(new Vector2(x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss), poly)) hits++;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static bool PointInPolygon(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                inside = !inside;
        }
        return inside;
    }

    // ─── Builders ────────────────────────────────────

    public static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>Stretches to fill the parent with the given insets (left, bottom, right, top).</summary>
    public static void Fill(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    public static Image CreatePanel(Transform parent, string name, Color color, bool rounded = true, bool raycast = true)
    {
        RectTransform rt = CreateRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        if (rounded)
        {
            img.sprite = RoundedSprite;
            img.type = Image.Type.Sliced;
        }
        return img;
    }

    /// <summary>Adds a thin outline frame around a panel.</summary>
    public static void AddOutline(Graphic g, Color color, float width = 1.2f)
    {
        Outline o = g.gameObject.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(width, -width);
        o.useGraphicAlpha = true;
    }

    public static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
                                             TextAlignmentOptions align = TextAlignmentOptions.Left,
                                             Color? color = null)
    {
        RectTransform rt = CreateRect(name, parent);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color ?? TextPrimary;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    public static Button CreateButton(Transform parent, string name, string label, Color color,
                                      UnityEngine.Events.UnityAction onClick, float fontSize = 14f)
    {
        Image img = CreatePanel(parent, name, color, true, true);
        Button btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        cb.colorMultiplier = 1.4f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        AddClickSound(btn);
        if (onClick != null) btn.onClick.AddListener(onClick);

        TextMeshProUGUI txt = CreateText(img.transform, "Label", $"<b>{label}</b>", fontSize, TextAlignmentOptions.Center);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        Fill(txt.rectTransform, 6f, 0f, 6f, 0f);
        return btn;
    }

    /// <summary>For buttons that aren't made by <see cref="CreateButton"/>.</summary>
    public static void AddClickSound(Button button) => button.onClick.AddListener(() => SoundManager.Play(Sound.UiClick));

    /// <summary>Makes a layout child share the row width equally with its siblings.</summary>
    public static void EqualColumn(Component c)
    {
        if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 1f;
        le.flexibleWidth = 1f;
    }

    /// <summary>Row whose children share the height; the caller decides about the widths.</summary>
    public static RectTransform CreateRow(Transform parent, string name, float height, float spacing)
    {
        RectTransform row = CreateRect(name, parent);
        if (height > 0f)
        {
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleHeight = 0f; // the row itself would otherwise take all free height
        }
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        return row;
    }

    /// <summary>Column whose children keep their preferred height and fill the width.</summary>
    public static VerticalLayoutGroup CreateColumn(Transform parent, string name, float spacing)
    {
        VerticalLayoutGroup v = CreateRect(name, parent).gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    public static Slider CreateSlider(Transform parent, string name, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChanged)
    {
        RectTransform root = CreateRect(name, parent);
        Slider slider = root.gameObject.AddComponent<Slider>();

        // The whole height reacts to the mouse, not just the thin bar.
        Image hit = CreatePanel(root, "HitArea", Color.clear, false, true);
        Fill(hit.rectTransform);
        Image track = CreatePanel(root, "Track", new Color(0.13f, 0.18f, 0.30f), true, false);
        track.sprite = RoundedSmallSprite;
        Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 12f));

        // The slider stretches the fill over its parent's height, so that is as thin as the track.
        RectTransform fillArea = CreateRect("FillArea", root);
        Place(fillArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 12f));
        Image fill = CreatePanel(fillArea, "Fill", Accent, true, false);
        fill.sprite = RoundedSmallSprite;
        fill.rectTransform.sizeDelta = new Vector2(24f, 0f);
        RectTransform handleArea = CreateRect("HandleArea", root);
        Fill(handleArea, 12f, 0f, 12f, 0f);
        Image handle = CreatePanel(handleArea, "Handle", Color.white, false, true);
        handle.sprite = CircleSprite;
        handle.rectTransform.sizeDelta = new Vector2(26f, 0f);
        handle.preserveAspect = true;

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    /// <summary>Removes all children right away from layouts, and from memory at the end of the frame.</summary>
    public static void Clear(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            Object.Destroy(child);
        }
    }

    public static TextMeshProUGUI GetLabel(Button btn) => btn != null ? btn.GetComponentInChildren<TextMeshProUGUI>(true) : null;

    /// <summary>Row of three star icons; returns the images so they can be tinted.</summary>
    public static Image[] CreateStarRow(Transform parent, string name, float starSize, float spacing)
    {
        RectTransform row = CreateRect(name, parent);
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Image[] stars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            RectTransform s = CreateRect($"Star_{i}", row);
            s.sizeDelta = new Vector2(starSize, starSize);
            Image img = s.gameObject.AddComponent<Image>();
            img.sprite = StarSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            stars[i] = img;
        }
        return stars;
    }

    public static void SetStars(Image[] stars, int earned)
    {
        if (stars == null) return;
        for (int i = 0; i < stars.Length; i++)
        {
            if (stars[i] != null) stars[i].color = i < earned ? Gold : new Color(0.20f, 0.25f, 0.33f, 1f);
        }
    }

    /// <summary>Small colored circle (status dot / legend swatch).</summary>
    public static Image CreateDot(Transform parent, string name, Color color, float size)
    {
        RectTransform rt = CreateRect(name, parent);
        rt.sizeDelta = new Vector2(size, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = CircleSprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}

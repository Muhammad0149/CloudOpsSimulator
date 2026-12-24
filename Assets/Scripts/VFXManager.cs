using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// Visual effects: particle bursts on key game events and floating
/// revenue / status text that rises and fades above nodes.
/// Uses shared materials (no per-effect allocations of materials) and
/// rate-limits low-priority effects so high traffic stays readable and fast.
/// </summary>
public class VFXManager : MonoBehaviour
{
    public static VFXManager Instance;

    [Header("Budgets")]
    [Tooltip("Max particle bursts spawned per frame.")]
    public int MaxBurstsPerFrame = 6;
    [Tooltip("Max floating texts alive at once.")]
    public int MaxFloatingTexts = 36;
    [Tooltip("Minimum seconds between low-priority floating texts at the same spot.")]
    public float TextCooldownPerSpot = 0.35f;

    private Material _particleMaterial;
    private Material _textMaterial;
    private int _burstsThisFrame;
    private int _lastFrame = -1;
    private int _activeTexts;
    private readonly Dictionary<Vector3Int, float> _spotCooldown = new Dictionary<Vector3Int, float>();

    private void Awake() => Instance = this;

    private Material ParticleMaterial
    {
        get
        {
            if (_particleMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                _particleMaterial = new Material(shader) { name = "VFX_Particles" };
            }
            return _particleMaterial;
        }
    }

    private Material TextMaterial
    {
        get
        {
            if (_textMaterial == null && UIFactory.BoldFont != null)
            {
                _textMaterial = new Material(UIFactory.BoldFont.material) { name = "VFX_TextOutline" };
                _textMaterial.EnableKeyword("OUTLINE_ON");
                _textMaterial.SetFloat("_OutlineWidth", 0.18f);
                _textMaterial.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0.75f));
                _textMaterial.SetFloat("_FaceDilate", 0.1f);
            }
            return _textMaterial;
        }
    }

    private bool TryConsumeBurst()
    {
        if (_lastFrame != Time.frameCount)
        {
            _lastFrame = Time.frameCount;
            _burstsThisFrame = 0;
        }
        if (_burstsThisFrame >= MaxBurstsPerFrame) return false;
        _burstsThisFrame++;
        return true;
    }

    // ─────────────────────────────────────────────────
    //  Particle Burst Effects
    // ─────────────────────────────────────────────────

    /// <summary>
    /// Generic colored particle burst at a world position.
    /// </summary>
    public void SpawnParticleBurst(Vector3 position, Color color, int count = 12, float speed = 2f, float size = 0.08f)
    {
        if (GameSettings.ReduceMotion || !TryConsumeBurst()) return;

        GameObject obj = new GameObject("VFX_Burst");
        obj.transform.position = position;

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.startLifetime = 0.8f;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.6f;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.1f;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, 0f);

        var rend = obj.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = ParticleMaterial;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
        Destroy(obj, 2f); // Safety net in case stopAction is skipped
    }

    // ─── Typed event effects ─────────────────────────

    /// <summary>Red burst + text on security breach.</summary>
    public void SpawnBreachEffect(Vector3 position, string label = "BREACH!")
    {
        SpawnParticleBurst(position, UIFactory.Rose, 24, 3.5f, 0.10f);
        SpawnFloatingText(position, label, UIFactory.Rose);
    }

    /// <summary>Orange sparks on request drop.</summary>
    public void SpawnDropEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.97f, 0.57f, 0.24f, 1f), 8, 1.5f);
        SpawnFloatingText(position, "DROP", new Color(0.98f, 0.57f, 0.24f), true);
    }

    /// <summary>Green shield flash when a security node blocks malicious traffic.</summary>
    public void SpawnBlockEffect(Vector3 position, string label = "BLOCKED")
    {
        SpawnParticleBurst(position, UIFactory.Emerald, 10, 2f);
        if (!string.IsNullOrEmpty(label))
            SpawnFloatingText(position, label, new Color(0.20f, 0.90f, 0.60f), true);
    }

    /// <summary>Subtle green pulse on successful request completion.</summary>
    public void SpawnSuccessEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.29f, 0.87f, 0.50f, 1f), 5, 0.8f, 0.06f);
    }

    /// <summary>"+$0.80" style revenue popup (rate-limited per node).</summary>
    public void SpawnRewardText(Vector3 position, float amount, string tag = null)
    {
        if (amount <= 0f) return;
        string text = string.IsNullOrEmpty(tag) ? $"+${amount:0.00}" : $"+${amount:0.00} {tag}";
        SpawnFloatingText(position, text, new Color(0.29f, 0.90f, 0.50f), true);
    }

    // ─────────────────────────────────────────────────
    //  Floating Text
    // ─────────────────────────────────────────────────

    /// <summary>
    /// Spawns a floating label that rises and fades. Low-priority texts are
    /// rate-limited per location and skipped when too many are on screen.
    /// </summary>
    public void SpawnFloatingText(Vector3 worldPos, string text, Color color, bool lowPriority = false)
    {
        if (lowPriority)
        {
            if (_activeTexts >= MaxFloatingTexts) return;
            Vector3Int spot = Vector3Int.RoundToInt(worldPos);
            if (_spotCooldown.TryGetValue(spot, out float next) && Time.unscaledTime < next) return;
            _spotCooldown[spot] = Time.unscaledTime + TextCooldownPerSpot;
        }
        else if (_activeTexts >= MaxFloatingTexts * 2)
        {
            return;
        }

        StartCoroutine(AnimateFloatingText(worldPos, text, color));
    }

    private IEnumerator AnimateFloatingText(Vector3 startPos, string text, Color color)
    {
        _activeTexts++;

        GameObject obj = new GameObject("FloatingText");
        obj.transform.position = startPos + Vector3.up * 1.8f + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);

        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;

        RectTransform canvasRt = obj.GetComponent<RectTransform>();
        canvasRt.sizeDelta = new Vector2(3f, 0.5f);
        canvasRt.localScale = Vector3.one * 0.012f;

        CanvasGroup cg = obj.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(obj.transform, false);
        RectTransform trt = textObj.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        // The bold font directly instead of <b>, which would need an extra mesh per text.
        if (UIFactory.BoldFont != null) tmp.font = UIFactory.BoldFont;
        if (TextMaterial != null) tmp.fontSharedMaterial = TextMaterial;
        tmp.text = text;
        tmp.color = color;
        tmp.fontSize = 20f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        float duration = 1.3f;
        float elapsed = 0f;
        Vector3 origin = obj.transform.position;

        while (elapsed < duration && obj != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;

            obj.transform.position = origin + Vector3.up * (t * 1.8f);
            cg.alpha = t < 0.4f ? 1f : 1f - ((t - 0.4f) / 0.6f);

            float scaleMult = 1f + Mathf.Sin(t * Mathf.PI) * 0.2f;
            canvasRt.localScale = Vector3.one * 0.012f * scaleMult;

            if (Camera.main != null)
                obj.transform.rotation = Camera.main.transform.rotation;

            yield return null;
        }

        if (obj != null) Destroy(obj);
        _activeTexts--;
    }

    private void OnDestroy()
    {
        if (_particleMaterial != null) Destroy(_particleMaterial);
        if (_textMaterial != null) Destroy(_textMaterial);
    }
}

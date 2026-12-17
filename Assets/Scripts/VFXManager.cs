using UnityEngine;
using TMPro;
using System.Collections;

/// <summary>
/// Singleton manager for visual effects: particle bursts on key game events
/// and floating damage/revenue text that rises and fades above nodes.
/// Attach to a persistent GameObject in the scene.
/// </summary>
public class VFXManager : MonoBehaviour
{
    public static VFXManager Instance;

    private void Awake() => Instance = this;

    // ─────────────────────────────────────────────────
    //  Particle Burst Effects
    // ─────────────────────────────────────────────────

    /// <summary>
    /// Generic colored particle burst at a world position.
    /// </summary>
    public void SpawnParticleBurst(Vector3 position, Color color, int count = 12, float speed = 2f, float size = 0.08f)
    {
        GameObject obj = new GameObject("VFX_Burst");
        obj.transform.position = position;

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();

        // Stop the default auto-play so we can configure first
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
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, 0f);

        // Particle renderer material
        var rend = obj.GetComponent<ParticleSystemRenderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        rend.material = new Material(shader) { color = color };

        ps.Play();
        Destroy(obj, 2f);
    }

    // ─── Typed event effects ─────────────────────────

    /// <summary>Red burst + "BREACH!" text on security breach.</summary>
    public void SpawnBreachEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.94f, 0.27f, 0.27f, 1f), 24, 3.5f, 0.10f);
        SpawnFloatingText(position, "BREACH!", new Color(0.94f, 0.27f, 0.27f));
    }

    /// <summary>Orange sparks on request drop.</summary>
    public void SpawnDropEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.97f, 0.57f, 0.24f, 1f), 8, 1.5f);
    }

    /// <summary>Green shield flash when firewall blocks malicious traffic.</summary>
    public void SpawnBlockEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.06f, 0.73f, 0.51f, 1f), 10, 2f);
    }

    /// <summary>Subtle green pulse on successful request completion.</summary>
    public void SpawnSuccessEffect(Vector3 position)
    {
        SpawnParticleBurst(position, new Color(0.29f, 0.87f, 0.50f, 1f), 5, 0.8f, 0.06f);
    }

    // ─────────────────────────────────────────────────
    //  Floating Damage / Revenue Numbers
    // ─────────────────────────────────────────────────

    /// <summary>
    /// Spawns a floating text label that rises and fades (e.g., "+$5" or "−$25").
    /// Uses unscaled time so it works even when the game is paused.
    /// </summary>
    public void SpawnFloatingText(Vector3 worldPos, string text, Color color)
    {
        StartCoroutine(AnimateFloatingText(worldPos, text, color));
    }

    private IEnumerator AnimateFloatingText(Vector3 startPos, string text, Color color)
    {
        // Create a world-space canvas for the text
        GameObject obj = new GameObject("FloatingText");
        obj.transform.position = startPos + Vector3.up * 1.8f;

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
        trt.anchoredPosition = Vector2.zero;

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        tmp.text = $"<b>{text}</b>";
        tmp.color = color;
        tmp.fontSize = 20f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.outlineWidth = 0.15f;
        tmp.outlineColor = new Color32(0, 0, 0, 180);

        float duration = 1.3f;
        float elapsed = 0f;
        Vector3 origin = obj.transform.position;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;

            // Rise upward
            obj.transform.position = origin + Vector3.up * (t * 1.8f);

            // Fade: hold full opacity for first 40%, then fade out
            cg.alpha = t < 0.4f ? 1f : 1f - ((t - 0.4f) / 0.6f);

            // Scale: slight grow at start, shrink at end
            float scaleMult = 1f + Mathf.Sin(t * Mathf.PI) * 0.2f;
            canvasRt.localScale = Vector3.one * 0.012f * scaleMult;

            // Billboard to face camera
            if (Camera.main != null)
                obj.transform.rotation = Camera.main.transform.rotation;

            yield return null;
        }

        Destroy(obj);
    }
}

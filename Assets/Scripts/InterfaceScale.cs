using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scales a canvas with the screen and with the interface size from the settings. A larger size is
/// limited to what still fits, so no window can grow past the edges of a small screen.
/// </summary>
[RequireComponent(typeof(CanvasScaler))]
public class InterfaceScale : MonoBehaviour
{
    private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
    private static readonly Vector2 SmallestCanvas = new Vector2(1600f, 930f); // the largest windows need this much

    private CanvasScaler _scaler;

    public static void Attach(Canvas canvas)
    {
        if (!canvas.TryGetComponent(out CanvasScaler scaler)) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        if (!canvas.TryGetComponent(out InterfaceScale scale)) scale = canvas.gameObject.AddComponent<InterfaceScale>();
        scale._scaler = scaler;
        scale.Update();
    }

    /// <summary>The factor in use on this screen, at most the one from the settings.</summary>
    public static float Effective
    {
        get
        {
            // Size of the canvas at 100%, the way CanvasScaler computes it.
            float natural = Mathf.Sqrt(Screen.width / Reference.x * (Screen.height / Reference.y));
            float fits = Mathf.Min(Screen.width / natural / SmallestCanvas.x, Screen.height / natural / SmallestCanvas.y);
            return Mathf.Min(GameSettings.InterfaceSize, Mathf.Max(1f, fits));
        }
    }

    private void Update()
    {
        if (_scaler == null) return;
        Vector2 wanted = Reference / Effective;
        if (_scaler.referenceResolution != wanted) _scaler.referenceResolution = wanted;
    }
}

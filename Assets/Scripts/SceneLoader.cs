using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Changes scenes behind a cover that says what is loading, so the player always sees that the click
/// worked. The cover also takes all clicks until the new scene is ready.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    private const float FadeSeconds = 0.25f;

    private static SceneLoader _instance;

    private CanvasGroup _group;
    private TextMeshProUGUI _text;
    private string _scene;

    public static bool IsLoading => _instance != null && _instance._scene != null;

    public static void Load(string scene, string message)
    {
        if (_instance == null) Create();
        bool busy = IsLoading;
        _instance._scene = scene;
        _instance._text.text = $"<b>{message}</b>";
        if (busy) return;
        _instance.StopAllCoroutines();
        _instance.gameObject.SetActive(true);
        _instance.StartCoroutine(_instance.Run());
    }

    private static void Create()
    {
        GameObject root = new GameObject("SceneLoader", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        _instance = root.AddComponent<SceneLoader>();
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000; // above every scene, below the brightness layers
        InterfaceScale.Attach(canvas);
        _instance._group = root.GetComponent<CanvasGroup>();

        Image cover = UIFactory.CreatePanel(root.transform, "Cover", new Color(0.012f, 0.022f, 0.048f, 1f), false, true);
        UIFactory.Fill(cover.rectTransform);
        _instance._text = UIFactory.CreateText(cover.transform, "Text", "", 30f, TextAlignmentOptions.Center);
        UIFactory.Fill(_instance._text.rectTransform);
    }

    private IEnumerator Run()
    {
        _group.alpha = 1f;
        _group.blocksRaycasts = true;
        Time.timeScale = 0f; // the old scene must not go on behind the cover
        yield return null;   // draw the cover before loading blocks the game

        Time.timeScale = 1f;
        SceneManager.LoadScene(_scene);
        yield return null;
        yield return null; // the new scene has built its interface

        _scene = null;
        _group.blocksRaycasts = false;
        for (float t = 0f; t < FadeSeconds && !GameSettings.ReduceMotion; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            _group.alpha = 1f - t / FadeSeconds;
            yield return null;
        }
        gameObject.SetActive(false);
    }
}

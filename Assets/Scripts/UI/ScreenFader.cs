using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Persistent full-screen fade. Every scene load fades in from the level's dark navy; restarts of the same
/// scene use a much shorter fade so retries stay quick. Never blocks input or raycasts.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    private const float SceneFadeInDuration = 0.4f;
    private const float RestartFadeInDuration = 0.12f;
    private static readonly Color FadeColor = new Color(0.01f, 0.015f, 0.05f, 1f);

    private static ScreenFader instance;

    private Image overlay;
    private Coroutine fadeRoutine;
    private string lastSceneName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
        {
            return;
        }

        var go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenFader>();
        instance.lastSceneName = SceneManager.GetActiveScene().name;
    }

    /// <summary>Fades to the fade colour over the given seconds (unscaled time).</summary>
    public static void FadeOut(float duration)
    {
        if (instance != null)
        {
            instance.StartFade(1f, duration);
        }
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;

        var image = new GameObject("Overlay", typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(transform, false);
        var rect = (RectTransform)image.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image.raycastTarget = false;
        image.color = new Color(FadeColor.r, FadeColor.g, FadeColor.b, 0f);
        image.enabled = false;
        overlay = image;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this)
        {
            instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
        {
            return;
        }

        bool restart = scene.name == lastSceneName;
        lastSceneName = scene.name;
        SetAlpha(1f);
        StartFade(0f, restart ? RestartFadeInDuration : SceneFadeInDuration);
    }

    private void StartFade(float target, float duration)
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(Fade(target, duration));
    }

    private IEnumerator Fade(float target, float duration)
    {
        float start = overlay.color.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }

        SetAlpha(target);
        fadeRoutine = null;
    }

    private void SetAlpha(float alpha)
    {
        Color color = FadeColor;
        color.a = alpha;
        overlay.color = color;
        overlay.enabled = alpha > 0.001f;
    }
}

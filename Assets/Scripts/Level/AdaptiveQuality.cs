using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Lowers the 3D scene's quality on phones that cannot hold the target frame rate. Text and buttons always render at
/// the screen's own resolution. The level a phone needs is remembered until the next app version.
/// </summary>
public sealed class AdaptiveQuality : MonoBehaviour
{
    /// <summary>Index of the lightest quality level; 0 is the full look.</summary>
    public const int LightestLevel = 3;

    private const string LevelKey = "RenderQualityLevel";
    private const string VersionKey = "RenderQualityMeasuredFor";
    private const float WindowSeconds = 1.5f;
    private const float SettleSeconds = 3f;
    private const int SlowWindowsBeforeStep = 2;

    // Measured on a Galaxy A52 at 2400x1080: level 0 runs the menu at 65 FPS and Level 30 at 60, level 3 both at 90.
    private static readonly float[] Scales = { 0.8f, 0.7f, 0.6f, 0.6f };
    private static readonly int[] MsaaSamples = { 2, 1, 1, 1 };
    private static readonly bool[] Hdr = { true, true, true, false };

    private int level;
    private int slowWindows;
    private int frames;
    private float windowStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        // Changing the pipeline asset in the editor would edit the project file.
        if (!Application.isMobilePlatform || Application.isEditor)
        {
            return;
        }

        var go = new GameObject("AdaptiveQuality");
        DontDestroyOnLoad(go);
        go.AddComponent<AdaptiveQuality>();
    }

    /// <summary>A phone is too slow for its level when it misses more than a tenth of the frames.</summary>
    public static bool IsTooSlow(float framesPerSecond, float targetFrameRate)
    {
        return framesPerSecond < targetFrameRate * 0.9f;
    }

    private void Awake()
    {
        bool sameVersion = PlayerPrefs.GetString(VersionKey, string.Empty) == Application.version;
        Apply(sameVersion ? Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, 0), 0, LightestLevel) : 0);
        SceneManager.sceneLoaded += OnSceneLoaded;
        Restart();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Restart();
    }

    private void OnApplicationFocus(bool focused)
    {
        Restart();
    }

    private void OnApplicationPause(bool paused)
    {
        Restart();
    }

    /// <summary>Loading and app switches drop frames that say nothing about the phone's speed.</summary>
    private void Restart()
    {
        slowWindows = 0;
        frames = 0;
        windowStart = Time.unscaledTime + SettleSeconds;
    }

    private void Update()
    {
        if (level >= LightestLevel || Time.unscaledTime < windowStart)
        {
            return;
        }

        // Loading an ad slows any phone for a few seconds.
        if (TimeClone.Ads.InterstitialAds.IsLoading)
        {
            Restart();
            return;
        }

        frames++;
        float elapsed = Time.unscaledTime - windowStart;
        if (elapsed < WindowSeconds)
        {
            return;
        }

        float framesPerSecond = frames / elapsed;
        frames = 0;
        windowStart = Time.unscaledTime;

        // A screen running below the target (battery saver, touch lock) limits the frame rate, not the graphics.
        float screenRate = (float)Screen.currentResolution.refreshRateRatio.value;
        if (screenRate + 1f < Application.targetFrameRate || !IsTooSlow(framesPerSecond, Application.targetFrameRate))
        {
            slowWindows = 0;
            return;
        }

        if (++slowWindows < SlowWindowsBeforeStep)
        {
            return;
        }

        Debug.Log($"{framesPerSecond:0} FPS: render quality level {level} -> {level + 1}");
        Apply(level + 1);
        PlayerPrefs.SetInt(LevelKey, level);
        PlayerPrefs.SetString(VersionKey, Application.version);
        PlayerPrefs.Save();
        slowWindows = 0;
        windowStart = Time.unscaledTime + 0.5f;
    }

    private void Apply(int newLevel)
    {
        level = newLevel;
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null)
        {
            return;
        }

        pipeline.renderScale = Scales[level];
        pipeline.msaaSampleCount = MsaaSamples[level];
        pipeline.supportsHDR = Hdr[level];
    }
}

using UnityEngine;

/// <summary>
/// Runs phones at 60 FPS or a little more instead of the 30 FPS mobile default, so swipes and clone replays stay
/// smooth. Desktop builds keep their existing vSync behaviour.
/// </summary>
public static class FrameRateBootstrap
{
    public const int MinimumMobileFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (!Application.isMobilePlatform)
        {
            return;
        }

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = FrameRateFor(HighestRefreshRate());
    }

    /// <summary>
    /// The fastest rate the screen supports. The current rate is no guide: a dimmed phone may start the game at 60 Hz
    /// and return to 90 Hz later, which would leave the game at 45.
    /// </summary>
    private static double HighestRefreshRate()
    {
        double highest = 0.0;
        foreach (Resolution resolution in Screen.resolutions)
        {
            highest = System.Math.Max(highest, resolution.refreshRateRatio.value);
        }

        return highest > 0.0 ? highest : Screen.currentResolution.refreshRateRatio.value;
    }

    /// <summary>
    /// The lowest rate of at least 60 that divides the screen's refresh rate evenly: 60 on 60 and 120 Hz, 90 on
    /// 90 Hz, 72 on 144 Hz. A new frame can only appear on a refresh, so asking a 90 Hz screen for 60 gives 45,
    /// and phones may refuse to switch to 60 Hz (both measured on a Galaxy A52).
    /// </summary>
    public static int FrameRateFor(double refreshRate)
    {
        // Screens report values such as 59.94 or 60.000004; the small margins keep those at 60.
        int refreshesPerFrame = Mathf.Max(1, Mathf.FloorToInt((float)refreshRate / MinimumMobileFrameRate + 0.02f));
        return Mathf.Max(MinimumMobileFrameRate, Mathf.CeilToInt((float)refreshRate / refreshesPerFrame - 0.01f));
    }
}

using TimeClone.Level;
using UnityEngine;

/// <summary>
/// Runs phones at 60 FPS or a little more instead of the 30 FPS mobile default, so swipes and clone replays stay
/// smooth. The battery saver halves that. Desktop builds keep their existing vSync behaviour.
/// </summary>
public static class FrameRateBootstrap
{
    public const int MinimumMobileFrameRate = 60;

    private static int fullFrameRate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (!Application.isMobilePlatform)
        {
            return;
        }

        QualitySettings.vSyncCount = 0;
        double refreshRate = HighestRefreshRate();
        fullFrameRate = FrameRateFor(refreshRate);
        Refresh();
        Debug.Log($"Frame rate target {Application.targetFrameRate} for a {refreshRate:0} Hz screen");
    }

    /// <summary>Applies the battery saver setting; half the full rate still divides the refresh rate evenly.</summary>
    public static void Refresh()
    {
        if (fullFrameRate > 0)
        {
            Application.targetFrameRate = DeviceSettings.BatterySaver ? fullFrameRate / 2 : fullFrameRate;
        }
    }

    /// <summary>
    /// The fastest rate the screen supports. The current rate is no guide: a dimmed phone may start the game at 60 Hz
    /// and return to 90 Hz later, which would leave the game at 45. Unity lists a single mode on a Galaxy A52, so
    /// Android is asked directly.
    /// </summary>
    private static double HighestRefreshRate()
    {
        double highest = Screen.currentResolution.refreshRateRatio.value;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var windows = activity.Call<AndroidJavaObject>("getWindowManager"))
            using (var display = windows.Call<AndroidJavaObject>("getDefaultDisplay"))
            {
                foreach (AndroidJavaObject mode in display.Call<AndroidJavaObject[]>("getSupportedModes"))
                {
                    using (mode)
                    {
                        highest = System.Math.Max(highest, mode.Call<float>("getRefreshRate"));
                    }
                }
            }
        }
        catch (AndroidJavaException exception)
        {
            Debug.LogWarning("Could not read the screen's refresh rates: " + exception.Message);
        }
#endif
        return highest;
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

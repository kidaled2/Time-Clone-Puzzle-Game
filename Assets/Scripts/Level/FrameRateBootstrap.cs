using UnityEngine;

/// <summary>
/// Runs phones at 60 FPS instead of the 30 FPS mobile default so swipes and clone replays stay smooth.
/// Desktop builds keep their existing vSync behaviour.
/// </summary>
public static class FrameRateBootstrap
{
    public const int MobileTargetFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (!Application.isMobilePlatform)
        {
            return;
        }

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = MobileTargetFrameRate;
    }
}

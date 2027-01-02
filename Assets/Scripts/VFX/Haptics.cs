using TimeClone.Level;
using UnityEngine;

/// <summary>
/// Short touch feedback on Android. It uses the system's own effects, so it needs no permission and stays silent when
/// the player has turned touch vibration off for the whole phone.
/// </summary>
public static class Haptics
{
#if UNITY_ANDROID && !UNITY_EDITOR
    // android.view.HapticFeedbackConstants
    private const int LongPress = 0;
    private const int KeyboardTap = 3;
#endif

    /// <summary>A refused step.</summary>
    public static void Tap()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Perform(KeyboardTap);
#endif
    }

    /// <summary>A new clone or a finished level.</summary>
    public static void Strong()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Perform(LongPress);
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void Perform(int effect)
    {
        if (!DeviceSettings.Vibration)
        {
            return;
        }

        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (activity)
                    using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                    using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                    {
                        view.Call<bool>("performHapticFeedback", effect);
                    }
                }));
            }
        }
        catch (AndroidJavaException exception)
        {
            Debug.LogWarning("Haptic feedback failed: " + exception.Message);
        }
    }
#endif
}

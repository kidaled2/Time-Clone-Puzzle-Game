using UnityEngine;

/// <summary>
/// Fits this RectTransform to the device safe area (notches, rounded corners, gesture bars) and refits
/// when the safe area or screen size changes, e.g. on rotation.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class SafeAreaFitter : MonoBehaviour
{
#if UNITY_EDITOR
    /// <summary>
    /// Editor/test only: a pixel-space safe area used instead of <see cref="Screen.safeArea"/> (which is the
    /// whole screen in the Game view) to check notch and home-indicator insets. Not compiled into builds.
    /// </summary>
    public static Rect? DebugSafeAreaOverride;
#endif

    private RectTransform rectTransform;
    private Rect appliedSafeArea;
    private Vector2Int appliedScreenSize;

    private void Awake()
    {
        rectTransform = (RectTransform)transform;
        Apply();
    }

    private void Update()
    {
        if (CurrentSafeArea() != appliedSafeArea || Screen.width != appliedScreenSize.x || Screen.height != appliedScreenSize.y)
        {
            Apply();
        }
    }

    private void Apply()
    {
        Rect safeArea = CurrentSafeArea();
        appliedSafeArea = safeArea;
        appliedScreenSize = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        Vector2 min = safeArea.position;
        Vector2 max = safeArea.position + safeArea.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;

        rectTransform.anchorMin = min;
        rectTransform.anchorMax = max;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private static Rect CurrentSafeArea()
    {
#if UNITY_EDITOR
        if (DebugSafeAreaOverride.HasValue)
        {
            return DebugSafeAreaOverride.Value;
        }
#endif
        return Screen.safeArea;
    }
}

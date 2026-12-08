using TMPro;
using UnityEngine;

/// <summary>
/// "Level complete" card shown during the exit's completion delay. It sits in the screen half away from
/// the exit so the portal's completion surge stays visible. Purely visual: it never blocks input and does
/// not change when the next level loads.
/// </summary>
public sealed class LevelCompleteBanner : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform card;
    [SerializeField] private TextMeshProUGUI timeLabel;
    [SerializeField] private GameObject newBestBadge;
    [SerializeField, Min(0.01f)] private float revealDuration = 0.25f;
    [SerializeField, Range(0.5f, 1f)] private float startScale = 0.86f;

    private float shownAt = -1f;

    /// <summary>Shows the card. Pass a negative time when no turn time is available.</summary>
    public void Show(float elapsedSeconds, bool isNewBest, Vector3 exitWorldPosition)
    {
        gameObject.SetActive(true);

        if (card != null)
        {
            Camera view = Camera.main;
            bool exitInUpperHalf = view == null || view.WorldToViewportPoint(exitWorldPosition).y >= 0.5f;
            Vector2 anchor = new Vector2(0.5f, exitInUpperHalf ? 0.24f : 0.76f);
            card.anchorMin = anchor;
            card.anchorMax = anchor;
            card.anchoredPosition = Vector2.zero;
        }

        if (timeLabel != null)
        {
            timeLabel.gameObject.SetActive(elapsedSeconds >= 0f);
            timeLabel.text = "TIME  " + elapsedSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
        }

        if (newBestBadge != null)
        {
            newBestBadge.SetActive(isNewBest);
        }

        shownAt = Time.unscaledTime;
        ApplyReveal(0f);
    }

    private void Update()
    {
        if (shownAt >= 0f)
        {
            ApplyReveal(Mathf.Clamp01((Time.unscaledTime - shownAt) / revealDuration));
        }
    }

    private void ApplyReveal(float t)
    {
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        if (canvasGroup != null)
        {
            canvasGroup.alpha = eased;
        }

        if (card != null)
        {
            card.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, eased);
        }
    }
}

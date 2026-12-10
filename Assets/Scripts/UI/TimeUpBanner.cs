using UnityEngine;

/// <summary>
/// "Time's up" failure card shown when the turn timer runs out, before the level restarts. A dark backdrop
/// fades in over the board and the card pops in at the centre. Purely visual: LevelResetManager holds input
/// off and restarts the level after its own delay.
/// </summary>
public sealed class TimeUpBanner : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform card;
    [SerializeField, Min(0.01f)] private float revealDuration = 0.3f;
    [SerializeField, Range(0.5f, 1.5f)] private float startScale = 1.2f;

    private float shownAt = -1f;

    public bool IsShown => shownAt >= 0f;

    public void Show()
    {
        gameObject.SetActive(true);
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

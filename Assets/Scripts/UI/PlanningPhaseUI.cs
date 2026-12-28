using TMPro;
using UnityEngine;

/// <summary>
/// Tells the player that the level starts in a planning phase: the turn timer does not run until the
/// first move. While planning, a small card under the top bar explains this, the timer's TIME label reads
/// PLAN and the frozen number breathes. Everything fades back the moment the first move starts the timer.
/// Allocation-free; text is only rewritten when the phase changes.
/// </summary>
public sealed class PlanningPhaseUI : MonoBehaviour
{
    [SerializeField] private LevelResetManager levelResetManager;
    [SerializeField] private CanvasGroup cardGroup;
    [SerializeField] private TextMeshProUGUI timerLabel;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private string planningLabel = "PLAN";
    [SerializeField] private string runningLabel = "TIME";
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.3f;
    [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.35f;
    [SerializeField, Min(0.1f)] private float breathePeriod = 1.6f;
    [SerializeField, Range(0f, 1f)] private float breatheMinAlpha = 0.45f;

    private int shownPhase = -1;

    public bool IsShowingPlanning => shownPhase == 1;

    private void Awake()
    {
        if (levelResetManager == null)
        {
            levelResetManager = FindFirstObjectByType<LevelResetManager>();
        }

        if (cardGroup != null)
        {
            cardGroup.alpha = 0f;
            cardGroup.interactable = false;
            cardGroup.blocksRaycasts = false;
        }
    }

    private void Update()
    {
        bool planning = levelResetManager != null && levelResetManager.IsPlanning;
        int phase = planning ? 1 : 0;
        if (phase != shownPhase)
        {
            shownPhase = phase;
            if (timerLabel != null)
            {
                timerLabel.text = planning ? planningLabel : runningLabel;
            }

            if (!planning)
            {
                SetTimerAlpha(1f);
            }
        }

        if (cardGroup != null)
        {
            // Hidden while paused, so it never sticks out from behind the pause card.
            bool showCard = planning && Time.timeScale > 0f;
            float target = showCard ? 1f : 0f;
            float duration = showCard ? fadeInDuration : fadeOutDuration;
            cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, target, Time.unscaledDeltaTime / duration);
        }

        if (planning)
        {
            float wave = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * (2f * Mathf.PI / breathePeriod));
            SetTimerAlpha(Mathf.Lerp(breatheMinAlpha, 1f, wave));
        }
    }

    private void SetTimerAlpha(float alpha)
    {
        if (timerText == null)
        {
            return;
        }

        Color color = timerText.color;
        if (!Mathf.Approximately(color.a, alpha))
        {
            color.a = alpha;
            timerText.color = color;
        }
    }
}

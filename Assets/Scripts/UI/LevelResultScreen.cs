using System;
using System.Collections;
using TimeClone.Ads;
using TimeClone.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Card shown when a turn is over, won or lost. The game waits here until the player picks what comes next; an ad
/// that is due plays after that press. Enter or space takes the leading button, back returns to the main menu.
/// </summary>
public abstract class LevelResultScreen : MonoBehaviour
{
    private const float FadeOutSeconds = 0.35f;

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] protected RectTransform card;
    [SerializeField, Min(0.01f)] private float revealDuration = 0.3f;
    [SerializeField, Range(0.5f, 1.5f)] private float startScale = 1f;
    [Tooltip("Presses this soon after the card appears were meant for the board.")]
    [SerializeField, Min(0f)] private float inputDelay = 0.4f;
    [SerializeField] protected Button nextButton;
    [SerializeField] private Button replayButton;
    [SerializeField] private Button menuButton;

    private float shownAt = -1f;
    private Action choice;

    public bool IsShown => shownAt >= 0f;

    private bool AcceptsInput => IsShown && choice == null && Time.unscaledTime - shownAt >= inputDelay;

    /// <summary>Waits for the player's choice, shows an ad if one is due, then loads the chosen scene.</summary>
    public IEnumerator WaitForChoiceAndLeave()
    {
        while (choice == null)
        {
            yield return null;
        }

        ScreenFader.FadeOut(FadeOutSeconds);
        yield return new WaitForSecondsRealtime(FadeOutSeconds);
        yield return InterstitialAds.ShowIfDue(SceneManager.GetActiveScene().name);
        choice();
    }

    protected void Reveal()
    {
        gameObject.SetActive(true);
        choice = null;
        shownAt = Time.unscaledTime;
        ApplyReveal(0f);
    }

    /// <summary>Loads the level after this one; only the completion card has one.</summary>
    protected virtual void LoadNext()
    {
    }

    private void Awake()
    {
        if (nextButton != null)
        {
            nextButton.onClick.AddListener(() => Choose(LoadNext));
        }

        replayButton.onClick.AddListener(() => Choose(ReloadLevel));
        menuButton.onClick.AddListener(() => Choose(LoadMenu));
    }

    private void Update()
    {
        if (!IsShown)
        {
            return;
        }

        ApplyReveal(Mathf.Clamp01((Time.unscaledTime - shownAt) / revealDuration));

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
        {
            bool hasNext = nextButton != null && nextButton.gameObject.activeSelf;
            (hasNext ? nextButton : replayButton).onClick.Invoke();
        }
        else if (BackButton.WasPressedThisFrame)
        {
            menuButton.onClick.Invoke();
        }
    }

    private void Choose(Action leave)
    {
        if (AcceptsInput && Time.timeScale > 0f)
        {
            choice = leave;
        }
    }

    private static void ReloadLevel()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    private static void LoadMenu()
    {
        SceneManager.LoadScene(0);
    }

    private void ApplyReveal(float t)
    {
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        canvasGroup.alpha = eased;
        card.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, eased);
    }
}

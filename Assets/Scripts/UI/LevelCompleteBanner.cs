using System;
using TMPro;
using UnityEngine;

/// <summary>
/// "Level complete" card: next level, play again or main menu. It sits in the screen half away from the exit so the
/// portal's completion surge stays visible.
/// </summary>
public sealed class LevelCompleteBanner : LevelResultScreen
{
    [SerializeField] private TextMeshProUGUI timeLabel;
    [SerializeField] private GameObject newBestBadge;

    private Action loadNextLevel;

    /// <summary>
    /// Shows the card. Pass a negative time when no turn time is available, and no
    /// <paramref name="loadNext"/> after the last level.
    /// </summary>
    public void Show(float elapsedSeconds, bool isNewBest, Vector3 exitWorldPosition, Action loadNext)
    {
        loadNextLevel = loadNext;
        nextButton.gameObject.SetActive(loadNext != null);

        Camera view = Camera.main;
        bool exitInUpperHalf = view == null || view.WorldToViewportPoint(exitWorldPosition).y >= 0.5f;
        Vector2 anchor = new Vector2(0.5f, exitInUpperHalf ? 0.24f : 0.76f);
        card.anchorMin = anchor;
        card.anchorMax = anchor;
        card.anchoredPosition = Vector2.zero;

        timeLabel.gameObject.SetActive(elapsedSeconds >= 0f);
        timeLabel.text = "TIME  " + elapsedSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
        newBestBadge.SetActive(isNewBest);
        Reveal();
    }

    protected override void LoadNext()
    {
        loadNextLevel();
    }
}

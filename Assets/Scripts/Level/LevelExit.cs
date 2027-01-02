using System.Collections;
using TimeClone.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles level completion when the player reaches the exit trigger tile.
/// </summary>
public class LevelExit : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private int nextSceneIndex = -1;

    [Header("References")]
    [SerializeField] private Light exitLight;
    [SerializeField] private GameObject completionVFX;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip achievementClip;
    [SerializeField, Range(0f, 1f)] private float achievementVolume = 1f;

    private bool isActive = true;
    private bool isTriggered;

    /// <summary>Raised once when the player reaches an exit, before the completion sequence plays.</summary>
    public static event System.Action LevelCompleted;

    private float baseLightIntensity = 2.5f;
    private float pulseSpeed = 2f;
    private float pulseAmount = 0.8f;

    private void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    private void Update()
    {
        if (exitLight == null || !isActive || isTriggered)
        {
            return;
        }

        float pulse = Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        exitLight.intensity = baseLightIntensity + pulse;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActive || isTriggered)
        {
            return;
        }

        IActorTag actor = other.GetComponent<IActorTag>();
        if (actor == null || actor.ActorId != "Player")
        {
            return;
        }

        isTriggered = true;
        StartCoroutine(CompleteLevel(other));
    }

    /// <summary>
    /// Enables or disables the exit trigger during turn transitions.
    /// </summary>
    /// <param name="active">True to allow triggering the exit.</param>
    public void SetActive(bool active)
    {
        isActive = active;
        isTriggered = false;
    }

    private IEnumerator CompleteLevel(Collider other)
    {
        Debug.Log("[LevelExit] Level complete!");
        LevelCompleted?.Invoke();

        bool isNewBest = RecordBestTime(out float elapsedSeconds);
        TimeClone.Ads.InterstitialAds.CountCompletedLevel(SceneManager.GetActiveScene().name);
        LevelCompleteBanner banner = FindFirstObjectByType<LevelCompleteBanner>(FindObjectsInactive.Include);
        banner.Show(elapsedSeconds, isNewBest, transform.position, HasNextLevel ? LoadNextLevel : (System.Action)null);

        LevelResetManager resetManager = FindFirstObjectByType<LevelResetManager>();
        if (resetManager != null)
        {
            resetManager.HandleLevelCompleted();
        }

        PlayAchievementSound();
        Haptics.Strong();

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayLevelComplete(transform.position);
        }

        if (completionVFX != null)
        {
            completionVFX.SetActive(true);
            ParticleSystem[] particleSystems = completionVFX.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                particleSystems[i].Play(true);
            }
        }

        if (exitLight != null)
        {
            exitLight.intensity = 6f;
            exitLight.color = Color.white;
        }

        ExitPortalAnimator portal = GetComponentInParent<ExitPortalAnimator>();
        if (portal != null)
        {
            portal.PlayCompletion();
        }

        ActorSquashStretch playerSquash = other != null ? other.GetComponentInParent<ActorSquashStretch>() : null;
        if (playerSquash != null)
        {
            playerSquash.PlayStep(0.45f);
        }

        PlayerEyeExpressions playerEyes = other != null ? other.GetComponentInParent<PlayerEyeExpressions>() : null;
        if (playerEyes != null)
        {
            playerEyes.PlayHappy();
        }

        yield return banner.WaitForChoiceAndLeave();
    }

    /// <summary>The last level leads back to the main menu, which has index 0.</summary>
    private bool HasNextLevel => nextSceneIndex > 0 && nextSceneIndex < SceneManager.sceneCountInBuildSettings;

    private void LoadNextLevel()
    {
        SceneManager.LoadScene(nextSceneIndex);
    }

    private void PlayAchievementSound()
    {
        if (audioSource == null || achievementClip == null || achievementVolume <= 0f)
        {
            return;
        }

        audioSource.PlayOneShot(achievementClip, achievementVolume * TimeClone.Audio.SoundSettings.EffectsVolume);
    }

    /// <summary>
    /// Saves the level as completed with this turn's time. Returns true when it beat an earlier best;
    /// <paramref name="elapsedSeconds"/> is negative when no timer is available.
    /// </summary>
    private bool RecordBestTime(out float elapsedSeconds)
    {
        elapsedSeconds = -1f;
        TurnTimer[] timers = FindObjectsByType<TurnTimer>(FindObjectsSortMode.None);
        if (timers.Length > 0)
        {
            TurnTimer timer = timers[0];
            elapsedSeconds = Mathf.Clamp(
                timer.TurnDuration - timer.TimeRemaining,
                0f,
                timer.TurnDuration);
        }

        Scene activeScene = SceneManager.GetActiveScene();
        return activeScene.buildIndex >= 0 && GameProgress.RecordCompletion(activeScene.name, elapsedSeconds);
    }
}

using TimeClone.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TimeClone.UI
{
    public sealed class PauseMenuManager : MonoBehaviour
    {
        [SerializeField] private GameObject pauseMenuPanel;
        [SerializeField] private PlayerInputHandler inputHandler;

        private bool IsPaused => pauseMenuPanel != null && pauseMenuPanel.activeSelf;

        /// <summary>The back button closes the audio panel, resumes or pauses.</summary>
        private void Update()
        {
            if (!BackButton.WasPressedThisFrame)
            {
                return;
            }

            if (!IsPaused)
            {
                PauseUnlessTurnIsOver();
                return;
            }

            MusicVolumeControl audioControl = pauseMenuPanel.GetComponentInChildren<MusicVolumeControl>();
            if (audioControl != null && audioControl.IsOpen)
            {
                audioControl.Hide();
            }
            else
            {
                OnResumePressed();
            }
        }

        /// <summary>A call or a switch to another app must not cost the player the turn.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused && !IsPaused)
            {
                PauseUnlessTurnIsOver();
            }
        }

        private void PauseUnlessTurnIsOver()
        {
            // The level-complete and time's-up screens are inactive until they are shown.
            if (FindAnyObjectByType<LevelCompleteBanner>() == null && FindAnyObjectByType<TimeUpBanner>() == null)
            {
                OnPausePressed();
            }
        }

        public void OnPausePressed()
        {
            Time.timeScale = 0f;

            if (inputHandler != null)
            {
                inputHandler.SetInputPaused(true);
            }

            if (pauseMenuPanel != null)
            {
                pauseMenuPanel.SetActive(true);
            }
        }

        public void OnResumePressed()
        {
            Time.timeScale = 1f;

            if (inputHandler != null)
            {
                inputHandler.SetInputPaused(false);
            }

            if (pauseMenuPanel != null)
            {
                pauseMenuPanel.SetActive(false);
            }
        }

        public void OnQuitToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(0);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}

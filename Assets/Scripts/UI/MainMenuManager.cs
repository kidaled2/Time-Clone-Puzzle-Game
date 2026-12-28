using TimeClone.Level;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TimeClone.UI
{
    public class MainMenuManager : MonoBehaviour
    {
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject levelSelectPanel;
        [SerializeField] private LevelSelectPager levelSelectPager;
        [SerializeField] private TextMeshProUGUI startLabel;

        public const string TutorialSceneName = "Level_Tutorial";

        public static bool enteredViaLevelSelect = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void TrackLastPlayedLevel()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            int level;
            if (LevelSelectPager.TryParseLevel(scene.name, LevelSelectPager.LevelScenePrefix, out level))
            {
                GameProgress.LastPlayedLevel = level;
            }
        }

        private MusicVolumeControl audioControl;

        private void Start()
        {
            if (startLabel != null)
            {
                startLabel.text = GetContinueLevel() > 1 ? "CONTINUE" : "START";
            }

            audioControl = GetComponentInChildren<MusicVolumeControl>(true);
            OnBackToMainMenu();
        }

        /// <summary>The back button closes the open panel; on the menu itself it leaves the game.</summary>
        private void Update()
        {
            if (!BackButton.WasPressedThisFrame)
            {
                return;
            }

            if (audioControl != null && audioControl.IsOpen)
            {
                audioControl.Hide();
            }
            else if (levelSelectPanel != null && levelSelectPanel.activeSelf)
            {
                OnBackToMainMenu();
            }
            else if (Application.isMobilePlatform)
            {
                Application.Quit();
            }
        }

        /// <summary>First-time players start with the tutorial; afterwards Start continues where they left off.</summary>
        public void OnStartPressed()
        {
            enteredViaLevelSelect = false;
            if (!TutorialGuide.IsCompleted && Application.CanStreamedLevelBeLoaded(TutorialSceneName))
            {
                SceneManager.LoadScene(TutorialSceneName);
                return;
            }

            SceneManager.LoadScene(LevelSelectPager.LevelScenePrefix + GetContinueLevel());
        }

        /// <summary>
        /// The level opened last, or the next unfinished one after it (starting over from Level 1 if needed).
        /// Level 1 for a new player and once every level is completed.
        /// </summary>
        public static int GetContinueLevel()
        {
            int levelCount = 0;
            while (Application.CanStreamedLevelBeLoaded(LevelSelectPager.LevelScenePrefix + (levelCount + 1)))
            {
                levelCount++;
            }

            int first = Mathf.Clamp(GameProgress.LastPlayedLevel, 1, Mathf.Max(1, levelCount));
            for (int i = 0; i < levelCount; i++)
            {
                int level = (first - 1 + i) % levelCount + 1;
                if (!GameProgress.IsCompleted(LevelSelectPager.LevelScenePrefix + level))
                {
                    return level;
                }
            }

            return 1;
        }

        /// <summary>Replays the tutorial; finishing it continues to Level 1.</summary>
        public void OnHowToPlayPressed()
        {
            enteredViaLevelSelect = false;
            SceneManager.LoadScene(TutorialSceneName);
        }

        public void OnLevelSelectPressed()
        {
            ShowPanel(mainMenuPanel, false);
            ShowPanel(levelSelectPanel, true);
            ShowLevelSelectPageFor(GameProgress.LastPlayedLevel);
        }

        /// <summary>Switches the level select grid to the page that holds the given level number.</summary>
        public void ShowLevelSelectPageFor(int level)
        {
            if (levelSelectPager != null)
            {
                levelSelectPager.ShowPageForLevel(level);
            }
        }

        public void OnLevelButtonPressed(int levelIndex)
        {
            enteredViaLevelSelect = true;
            SceneManager.LoadScene(levelIndex);
        }

        public void OnBackToMainMenu()
        {
            ShowPanel(levelSelectPanel, false);
            ShowPanel(mainMenuPanel, true);
        }

        private static void ShowPanel(GameObject panel, bool shouldShow)
        {
            if (panel != null)
            {
                panel.SetActive(shouldShow);
            }
        }
    }
}

using TMPro;
using TimeClone.Level;
using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    public class LevelSelectButton : MonoBehaviour
    {
        [SerializeField] private int levelSceneIndex;
        [SerializeField] private MainMenuManager menuManager;
        [SerializeField] private TextMeshProUGUI bestTimeLabel;

        public int LevelSceneIndex => levelSceneIndex;

        /// <summary>Sets the build index for a button generated at runtime (before its Start runs).</summary>
        public void Configure(int sceneIndex)
        {
            levelSceneIndex = sceneIndex;
            RefreshBestTimeLabel();
        }

        private void Start()
        {
            if (menuManager == null)
            {
                menuManager = GetComponentInParent<MainMenuManager>();
            }

            Button button = GetComponent<Button>();
            if (button != null && menuManager != null)
            {
                button.onClick.AddListener(() => menuManager.OnLevelButtonPressed(levelSceneIndex));
            }

            RefreshBestTimeLabel();
        }

        private void OnEnable()
        {
            RefreshBestTimeLabel();
        }

        public void RefreshBestTimeLabel()
        {
            if (bestTimeLabel == null)
            {
                return;
            }

            if (LevelBestTimeSession.TryGetBestTime(levelSceneIndex, out float bestSeconds))
            {
                bestTimeLabel.gameObject.SetActive(true);
                bestTimeLabel.text = $"Best time: {FormatSeconds(bestSeconds)} seconds";
            }
            else
            {
                bestTimeLabel.text = string.Empty;
                bestTimeLabel.gameObject.SetActive(false);
            }
        }

        private static string FormatSeconds(float seconds)
        {
            return seconds < 10f
                ? seconds.ToString("0.0")
                : Mathf.CeilToInt(seconds).ToString();
        }
    }
}

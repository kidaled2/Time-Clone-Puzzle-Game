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
        [Tooltip("Frame of the level that CONTINUE opens.")]
        [SerializeField] private Sprite nextLevelFrame;

        public int LevelSceneIndex => levelSceneIndex;

        /// <summary>Sets the build index for a button generated at runtime (before its Start runs).</summary>
        public void Configure(int sceneIndex)
        {
            levelSceneIndex = sceneIndex;
            RefreshBestTimeLabel();
        }

        /// <summary>The level name sits in the middle of the frame and moves up only to make room for a best time.</summary>
        private void PlaceLabels(bool hasBestTime)
        {
            foreach (TextMeshProUGUI label in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                float y = -26f;
                if (label != bestTimeLabel)
                {
                    y = hasBestTime ? 15f : 0f;
                    label.fontSize = hasBestTime ? 34f : 38f;
                }

                RectTransform rect = label.rectTransform;
                rect.anchorMin = new Vector2(rect.anchorMin.x, 0.5f);
                rect.anchorMax = new Vector2(rect.anchorMax.x, 0.5f);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, label.fontSize * 1.3f);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            }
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
            if (nextLevelFrame != null && name == LevelSelectPager.ButtonPrefix + MainMenuManager.GetContinueLevel())
            {
                GetComponent<Image>().sprite = nextLevelFrame;
            }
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

            if (GameProgress.TryGetBestTime(levelSceneIndex, out float bestSeconds))
            {
                bestTimeLabel.gameObject.SetActive(true);
                bestTimeLabel.text = $"BEST {FormatSeconds(bestSeconds)}s";
                PlaceLabels(true);
            }
            else
            {
                bestTimeLabel.text = string.Empty;
                bestTimeLabel.gameObject.SetActive(false);
                PlaceLabels(false);
            }
        }

        private static string FormatSeconds(float seconds)
        {
            return seconds < 10f
                ? seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                : Mathf.CeilToInt(seconds).ToString();
        }
    }
}

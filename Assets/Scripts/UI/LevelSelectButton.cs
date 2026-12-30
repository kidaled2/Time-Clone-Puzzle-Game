using TMPro;
using TimeClone.Level;
using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    public class LevelSelectButton : MonoBehaviour
    {
        private const float LockedAlpha = 0.45f;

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
            Refresh();
        }

        /// <summary>The level name sits in the middle of the frame and moves up only to make room for a second line.</summary>
        private void PlaceLabels(bool hasSecondLine)
        {
            foreach (TextMeshProUGUI label in GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                float y = -26f;
                if (label != bestTimeLabel)
                {
                    y = hasSecondLine ? 15f : 0f;
                    label.fontSize = hasSecondLine ? 34f : 38f;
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

            Refresh();
            if (nextLevelFrame != null && name == LevelSelectPager.ButtonPrefix + MainMenuManager.GetContinueLevel())
            {
                GetComponent<Image>().sprite = nextLevelFrame;
            }
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void Refresh()
        {
            int level;
            bool open = !LevelSelectPager.TryParseLevel(name, LevelSelectPager.ButtonPrefix, out level) || LevelLock.IsOpen(level);
            GetComponent<Button>().interactable = open;
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            group.alpha = open ? 1f : LockedAlpha;
            if (bestTimeLabel == null)
            {
                return;
            }

            if (!open)
            {
                bestTimeLabel.gameObject.SetActive(true);
                bestTimeLabel.text = "LOCKED";
                bestTimeLabel.color = Color.white;
                PlaceLabels(true);
            }
            else if (GameProgress.TryGetBestTime(levelSceneIndex, out float bestSeconds))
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

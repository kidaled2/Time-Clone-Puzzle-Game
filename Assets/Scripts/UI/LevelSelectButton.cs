using TMPro;
using TimeClone.Level;
using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>One tile of the level grid: open, finished with its best time, next to play, or locked.</summary>
    public class LevelSelectButton : MonoBehaviour
    {
        private const float LockedAlpha = 0.55f;
        // The number moves up to make room for the line or the lock under it.
        private const float NumberY = 6f;
        private const float NumberWithLineY = 24f;

        [SerializeField] private int levelSceneIndex;
        [SerializeField] private MainMenuManager menuManager;
        [SerializeField] private TextMeshProUGUI numberLabel;
        [SerializeField] private TextMeshProUGUI bestTimeLabel;
        [SerializeField] private GameObject lockIcon;
        [SerializeField] private GameObject doneMark;
        [Header("The level that CONTINUE opens")]
        [SerializeField] private Color nextColor = Color.cyan;
        [SerializeField] private Color nextTextColor = Color.black;

        public int LevelSceneIndex => levelSceneIndex;

        /// <summary>Sets the build index for a button generated at runtime (before its Start runs).</summary>
        public void Configure(int sceneIndex)
        {
            levelSceneIndex = sceneIndex;
            Refresh();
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
            if (name == LevelSelectPager.ButtonPrefix + MainMenuManager.GetContinueLevel())
            {
                GetComponent<Image>().color = nextColor;
                numberLabel.color = nextTextColor;
                bestTimeLabel.color = nextTextColor;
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
            lockIcon.SetActive(!open);

            float bestSeconds = 0f;
            bool hasBest = open && GameProgress.TryGetBestTime(levelSceneIndex, out bestSeconds);
            doneMark.SetActive(hasBest);
            bestTimeLabel.gameObject.SetActive(hasBest);
            bestTimeLabel.text = hasBest ? $"BEST {FormatSeconds(bestSeconds)}s" : string.Empty;
            numberLabel.rectTransform.anchoredPosition = new Vector2(0f, open && !hasBest ? NumberY : NumberWithLineY);
        }

        private static string FormatSeconds(float seconds)
        {
            return seconds < 10f
                ? seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                : Mathf.CeilToInt(seconds).ToString();
        }
    }
}

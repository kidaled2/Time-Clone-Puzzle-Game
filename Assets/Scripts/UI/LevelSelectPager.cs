using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>
    /// Pages the level select grid. Buttons named LevelButton_N that already exist in the scene keep their
    /// serialized build index; any other "Level_N" scene in Build Settings gets a button cloned from the
    /// first one at runtime, so adding a level to the menu only needs the scene in Build Settings.
    /// </summary>
    public class LevelSelectPager : MonoBehaviour
    {
        public const string ButtonPrefix = "LevelButton_";
        public const string LevelScenePrefix = "Level_";

        [SerializeField] private Transform grid;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private TextMeshProUGUI pageLabel;
        [SerializeField, Min(1)] private int levelsPerPage = 10;
        [Tooltip("Name of the environment on each page.")]
        [SerializeField] private string[] pageNames = new string[0];
        [SerializeField, Min(10f)] private float swipeThreshold = 120f;

        private readonly SortedDictionary<int, GameObject> buttonsByLevel = new SortedDictionary<int, GameObject>();
        private bool built;
        private int pageCount = 1;
        private bool swipeTracking;
        private Vector2 swipeStart;

        public int CurrentPage { get; private set; }
        public int PageCount { get { EnsureBuilt(); return pageCount; } }

        private void Awake()
        {
            if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
            if (nextButton != null) nextButton.onClick.AddListener(NextPage);
            EnsureBuilt();
        }

        public void ShowPageForLevel(int level)
        {
            EnsureBuilt();
            ShowPage(level > 0 ? (level - 1) / levelsPerPage : 0);
        }

        public void NextPage()
        {
            ShowPage(CurrentPage + 1);
        }

        public void PreviousPage()
        {
            ShowPage(CurrentPage - 1);
        }

        public void ShowPage(int page)
        {
            EnsureBuilt();
            CurrentPage = Mathf.Clamp(page, 0, pageCount - 1);
            int first = CurrentPage * levelsPerPage + 1;
            int last = first + levelsPerPage - 1;
            foreach (KeyValuePair<int, GameObject> entry in buttonsByLevel)
            {
                entry.Value.SetActive(entry.Key >= first && entry.Key <= last);
            }

            bool paged = pageCount > 1;
            SetVisible(previousButton, paged);
            SetVisible(nextButton, paged);
            if (previousButton != null) previousButton.interactable = CurrentPage > 0;
            if (nextButton != null) nextButton.interactable = CurrentPage < pageCount - 1;
            if (pageLabel != null)
            {
                pageLabel.gameObject.SetActive(paged);
                string pageName = CurrentPage < pageNames.Length ? pageNames[CurrentPage] + "   " : string.Empty;
                pageLabel.text = pageName + (CurrentPage + 1) + " / " + pageCount;
            }
        }

        private void Update()
        {
            if (pageCount < 2)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) PreviousPage();
                else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) NextPage();
            }

            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return;
            }

            var touch = touchscreen.primaryTouch;
            if (touch.press.wasPressedThisFrame)
            {
                swipeTracking = true;
                swipeStart = touch.position.ReadValue();
            }
            else if (swipeTracking && touch.press.wasReleasedThisFrame)
            {
                swipeTracking = false;
                Vector2 delta = touch.position.ReadValue() - swipeStart;
                if (Mathf.Abs(delta.x) >= swipeThreshold && Mathf.Abs(delta.x) > Mathf.Abs(delta.y) * 1.5f)
                {
                    if (delta.x < 0f) NextPage();
                    else PreviousPage();
                }
            }
        }

        private void EnsureBuilt()
        {
            if (built)
            {
                return;
            }

            built = true;
            if (grid == null)
            {
                grid = transform;
            }

            GameObject template = null;
            foreach (Transform child in grid)
            {
                int level;
                if (TryParseLevel(child.name, ButtonPrefix, out level) && !buttonsByLevel.ContainsKey(level))
                {
                    buttonsByLevel[level] = child.gameObject;
                    if (template == null) template = child.gameObject;
                }
            }

            int highestLevel = buttonsByLevel.Count > 0 ? LastKey() : 1;
            if (template != null)
            {
                for (int buildIndex = 0; buildIndex < SceneManager.sceneCountInBuildSettings; buildIndex++)
                {
                    string sceneName = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(buildIndex));
                    int level;
                    if (!TryParseLevel(sceneName, LevelScenePrefix, out level) || buttonsByLevel.ContainsKey(level))
                    {
                        continue;
                    }

                    buttonsByLevel[level] = CreateButton(template, level, buildIndex);
                    highestLevel = Mathf.Max(highestLevel, level);
                }
            }

            // Keep sibling order equal to level order so the grid fills row by row.
            foreach (KeyValuePair<int, GameObject> entry in buttonsByLevel)
            {
                entry.Value.transform.SetAsLastSibling();
            }

            pageCount = Mathf.Max(1, Mathf.CeilToInt(highestLevel / (float)levelsPerPage));
        }

        private GameObject CreateButton(GameObject template, int level, int buildIndex)
        {
            GameObject clone = Instantiate(template, grid, false);
            clone.name = ButtonPrefix + level;
            foreach (TextMeshProUGUI text in clone.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.name.EndsWith("_Label"))
                {
                    text.name = ButtonPrefix + level + "_Label";
                    text.text = level.ToString();
                }
            }

            LevelSelectButton selectButton = clone.GetComponent<LevelSelectButton>();
            if (selectButton != null)
            {
                selectButton.Configure(buildIndex);
            }

            return clone;
        }

        private int LastKey()
        {
            int last = 0;
            foreach (int key in buttonsByLevel.Keys) last = key;
            return last;
        }

        private static void SetVisible(Button button, bool visible)
        {
            if (button != null) button.gameObject.SetActive(visible);
        }

        public static bool TryParseLevel(string name, string prefix, out int level)
        {
            level = 0;
            return !string.IsNullOrEmpty(name)
                && name.StartsWith(prefix)
                && int.TryParse(name.Substring(prefix.Length), out level)
                && level > 0;
        }
    }
}

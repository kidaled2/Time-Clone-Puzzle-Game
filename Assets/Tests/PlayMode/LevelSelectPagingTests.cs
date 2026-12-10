using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    public class LevelSelectPagingTests
    {
        private const int LevelsPerPage = 15;

        [UnityTest]
        public IEnumerator EveryBuildLevelHasAButtonOnItsPageAndArrowsMatchPageCount()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            MonoBehaviour menu = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "MainMenuManager");
            menu.SendMessage("OnLevelSelectPressed");
            yield return null;

            int highestLevel = 0;
            var levelBuildIndex = new System.Collections.Generic.Dictionary<int, int>();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (name.StartsWith("Level_") && int.TryParse(name.Substring(6), out int level))
                {
                    levelBuildIndex[level] = i;
                    highestLevel = Mathf.Max(highestLevel, level);
                }
            }

            int pageCount = Mathf.Max(1, Mathf.CeilToInt(highestLevel / (float)LevelsPerPage));
            GameObject next = FindInactive("NextPageButton");
            GameObject previous = FindInactive("PrevPageButton");
            Assert.That(next, Is.Not.Null);
            Assert.That(previous, Is.Not.Null);
            Assert.That(next.activeInHierarchy, Is.EqualTo(pageCount > 1), "Next arrow is shown only when a second page exists");

            foreach (var entry in levelBuildIndex)
            {
                menu.SendMessage("ShowLevelSelectPageFor", entry.Key);
                yield return null;
                GameObject button = GameObject.Find("LevelButton_" + entry.Key);
                Assert.That(button, Is.Not.Null, "Level " + entry.Key + " has a visible button on its page");
                Assert.That(button.GetComponent<Button>().interactable, Is.True);
                Component select = button.GetComponents<Component>().First(c => c.GetType().Name == "LevelSelectButton");
                int index = (int)select.GetType().GetProperty("LevelSceneIndex").GetValue(select);
                Assert.That(index, Is.EqualTo(entry.Value), "Level " + entry.Key + " loads its own scene");

                int page = (entry.Key - 1) / LevelsPerPage;
                int otherPageLevel = page == 0 ? LevelsPerPage + 1 : 1;
                Assert.That(GameObject.Find("LevelButton_" + otherPageLevel), Is.Null, "Only one page is shown at a time");
            }

            if (pageCount > 1)
            {
                menu.SendMessage("ShowLevelSelectPageFor", 1);
                yield return null;
                Assert.That(previous.GetComponent<Button>().interactable, Is.False);
                next.GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(GameObject.Find("LevelButton_1"), Is.Null);
                Assert.That(GameObject.Find("LevelButton_" + (LevelsPerPage + 1)), Is.Not.Null);
                previous.GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(GameObject.Find("LevelButton_1"), Is.Not.Null);
            }
            else
            {
                // A page request past the last level clamps to page 1 instead of emptying the grid.
                menu.SendMessage("ShowLevelSelectPageFor", LevelsPerPage + 1);
                yield return null;
                Assert.That(GameObject.Find("LevelButton_1"), Is.Not.Null);
            }
        }

        private static GameObject FindInactive(string name)
        {
            return Resources.FindObjectsOfTypeAll<GameObject>()
                .FirstOrDefault(g => g.name == name && g.scene.IsValid() && g.scene.name == "MainMenu");
        }
    }
}

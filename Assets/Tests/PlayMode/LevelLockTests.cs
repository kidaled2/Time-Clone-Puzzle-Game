using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>The released game opens the levels one by one; the editor and the test version open them all.</summary>
    public sealed class LevelLockTests
    {
        private static readonly PropertyInfo AllOpen = GameType("LevelLock").GetProperty("AllOpen");

        [SetUp]
        public void SetUp()
        {
            ProgressFileScope.StartEmpty();
        }

        [TearDown]
        public void TearDown()
        {
            AllOpen.SetValue(null, true);
            ProgressFileScope.StartEmpty();
        }

        [Test]
        public void TheEditorHasEveryLevelOpen()
        {
            Assert.That(AllOpen.GetValue(null), Is.True);
            Assert.That(IsOpen(40), Is.True);
        }

        [Test]
        public void CompletingALevelOpensOnlyTheNextOne()
        {
            AllOpen.SetValue(null, false);
            Assert.That(IsOpen(1), Is.True);
            Assert.That(IsOpen(2), Is.False);

            Complete("Level_1");
            Assert.That(IsOpen(2), Is.True);
            Assert.That(IsOpen(3), Is.False);
        }

        [Test]
        public void ACompletedLevelStaysOpen()
        {
            AllOpen.SetValue(null, false);
            Complete("Level_9");
            Assert.That(IsOpen(9), Is.True);
            Assert.That(IsOpen(10), Is.True);
            Assert.That(IsOpen(8), Is.False);
        }

        [UnityTest]
        public IEnumerator LockedButtonsAreShownButCannotBePressed()
        {
            AllOpen.SetValue(null, false);
            Complete("Level_1");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            GameObject.Find("SelectLevelButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(LevelButton(1).interactable, Is.True);
            Assert.That(LevelButton(2).interactable, Is.True);
            Assert.That(LevelButton(3).interactable, Is.False);
            Assert.That(LevelButton(15).interactable, Is.False);
        }

        [Test]
        public void ContinueNeverOpensALockedLevel()
        {
            // A save from a version without locks can end on any level.
            GameType("GameProgress").GetProperty("LastPlayedLevel").SetValue(null, 29);
            AllOpen.SetValue(null, false);
            Complete("Level_1");
            Type menu = Type.GetType("TimeClone.UI.MainMenuManager, Assembly-CSharp", true);
            Assert.That(menu.GetMethod("GetContinueLevel").Invoke(null, null), Is.EqualTo(2));
        }

        private static Button LevelButton(int level)
        {
            GameObject button = GameObject.Find("LevelButton_" + level);
            Assert.That(button, Is.Not.Null, "Level " + level + " must stay visible.");
            return button.GetComponent<Button>();
        }

        private static bool IsOpen(int level)
        {
            return (bool)GameType("LevelLock").GetMethod("IsOpen").Invoke(null, new object[] { level });
        }

        private static void Complete(string scene)
        {
            GameType("GameProgress").GetMethod("RecordCompletion").Invoke(null, new object[] { scene, 10f });
        }

        private static Type GameType(string name)
        {
            return Type.GetType("TimeClone.Level." + name + ", Assembly-CSharp", true);
        }
    }
}

using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    public class TutorialTests : CampaignInputTestFixture
    {
        private const string TutorialScene = "Level_Tutorial";
        private const string CompletedKey = "TemporalEcho.TutorialCompleted";

        private bool hadCompletedKey;
        private int originalCompleted;
        private GameObject player;
        private MonoBehaviour guide;

        [SetUp]
        public void RememberTutorialProgress()
        {
            // START continues from saved progress; every test here is a player without any.
            ProgressFileScope.StartEmpty();
            hadCompletedKey = PlayerPrefs.HasKey(CompletedKey);
            originalCompleted = PlayerPrefs.GetInt(CompletedKey, 0);
        }

        [TearDown]
        public void RestoreTutorialProgress()
        {
            if (hadCompletedKey)
            {
                PlayerPrefs.SetInt(CompletedKey, originalCompleted);
            }
            else
            {
                PlayerPrefs.DeleteKey(CompletedKey);
            }

            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator StartOpensTheTutorialUntilItIsCompleted()
        {
            PlayerPrefs.DeleteKey(CompletedKey);
            yield return PressMenu("OnStartPressed");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(TutorialScene));

            PlayerPrefs.SetInt(CompletedKey, 1);
            yield return PressMenu("OnStartPressed");
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator HowToPlayButtonOpensTheTutorial()
        {
            PlayerPrefs.SetInt(CompletedKey, 1);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var button = GameObject.Find("HowToPlayButton").GetComponent<Button>();
            Assert.That(button.interactable, Is.True);
            button.onClick.Invoke();
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(TutorialScene));
        }

        [UnityTest]
        public IEnumerator KeyboardHintsFollowTheLessonAndContinueToLevelOne()
        {
            yield return PlayTutorial(false);
        }

        [UnityTest]
        public IEnumerator TouchHintsFollowTheLessonAndContinueToLevelOne()
        {
            yield return PlayTutorial(true);
        }

        private IEnumerator PlayTutorial(bool useTouch)
        {
            PlayerPrefs.DeleteKey(CompletedKey);
            yield return SceneManager.LoadSceneAsync(TutorialScene);
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            guide = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "TutorialGuide");
            AssertCell(player, 0, -3);
            AssertStep("Move");
            if (!useTouch)
            {
                // Prompts follow the last input used; the virtual touchscreen only counts once it is touched.
                StringAssert.Contains("W A S D", HintText());
            }

            yield return Move(Key.A);
            AssertStep("ReachPlate");

            yield return Move(Key.A);
            yield return Move(Key.W, 2);
            AssertCell(player, -2, -1);
            yield return null;
            AssertStep("StepOff");

            yield return Move(Key.W);
            yield return null;
            AssertStep("MakeClone");
            StringAssert.Contains(useTouch ? "tap" : "press", HintText());

            yield return Move(Key.S);
            AssertCell(player, -2, -1);
            yield return StartCloneTurn();
            yield return new WaitForSeconds(0.2f);
            AssertStep("ReachExit");
            Assert.That(GameObject.Find("Clone_1"), Is.Not.Null);

            // The clone repeats the six recorded moves and parks on the plate; the player waits at the door.
            yield return Move(Key.W, 4);
            AssertCell(player, 0, 1);
            yield return new WaitForSeconds(1.6f);
            yield return Move(Key.W, 2);

            float deadline = Time.realtimeSinceStartup + 4f;
            while (SceneManager.GetActiveScene().name == TutorialScene && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1),
                "Finishing the tutorial continues to Level 1. Player: " + (player != null ? player.transform.position.ToString() : "gone"));
            Assert.That(PlayerPrefs.GetInt(CompletedKey, 0), Is.EqualTo(1));
        }

        private void AssertStep(string expected)
        {
            object step = guide.GetType().GetProperty("CurrentStep").GetValue(guide);
            Assert.That(step.ToString(), Is.EqualTo(expected));
        }

        private string HintText()
        {
            var field = guide.GetType().GetField("bodyLabel",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            object label = field.GetValue(guide);
            return (string)label.GetType().GetProperty("text").GetValue(label);
        }

        private static IEnumerator PressMenu(string method)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var menu = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "MainMenuManager");
            menu.SendMessage(method);
            yield return null;
            yield return null;
        }
    }
}

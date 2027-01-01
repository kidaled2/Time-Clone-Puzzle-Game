using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>The cards after a won or lost level wait for the player and lead where their buttons say.</summary>
    public sealed class ResultScreenTests
    {
        private const int Level = 5;
        private const float PastInputDelay = 0.6f;

        private GameInputScope inputScope;
        private Keyboard keyboard;

        [SetUp]
        public void SetUp()
        {
            inputScope = new GameInputScope(false);
        }

        [TearDown]
        public void TearDown()
        {
            if (keyboard != null)
            {
                InputSystem.RemoveDevice(keyboard);
                keyboard = null;
            }

            inputScope.Dispose();
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CompletionWaitsThenOpensTheChosenScene(
            [Values("NextLevelButton", "ReplayButton", "ResultMenuButton")] string button)
        {
            yield return Win(Level);
            yield return new WaitForSeconds(2f);
            Assert.That(GameObject.Find("LevelCompletePanel"), Is.Not.Null, "The card must wait for the player.");

            Press(button);
            yield return ExpectFreshScene(button == "NextLevelButton" ? Level + 1 : button == "ReplayButton" ? Level : 0);
        }

        [UnityTest]
        public IEnumerator TimeUpOpensTheChosenScene([Values("ReplayButton", "ResultMenuButton")] string button)
        {
            yield return Lose();
            Assert.That(GameObject.Find("NextLevelButton"), Is.Null, "A lost level has no next level.");
            Press(button);
            yield return ExpectFreshScene(button == "ReplayButton" ? Level : 0);
        }

        [UnityTest]
        public IEnumerator EnterTakesTheLeadingButton()
        {
            yield return Win(Level);
            yield return new WaitForSeconds(PastInputDelay);
            yield return Tap(Key.Enter);
            yield return ExpectFreshScene(Level + 1);
        }

        [UnityTest]
        public IEnumerator BackLeavesForTheMainMenu()
        {
            yield return Lose();
            yield return Tap(Key.Escape);
            yield return ExpectFreshScene(0);
        }

        [UnityTest]
        public IEnumerator APressMeantForTheBoardIsIgnored()
        {
            yield return Win(Level);
            Press("NextLevelButton");
            yield return new WaitForSeconds(1f);
            Assert.That(GameObject.Find("LevelCompletePanel"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator TheLastLevelOffersNoNextLevel()
        {
            yield return Win(41);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_40"));
            Assert.That(GameObject.Find("NextLevelButton"), Is.Null);
            Assert.That(GameObject.Find("ResultMenuButton"), Is.Not.Null);
        }

        private IEnumerator Win(int buildIndex)
        {
            yield return Load(buildIndex);
            GameObject player = GameObject.FindWithTag("Player");
            FindComponent("LevelExit").SendMessage("OnTriggerEnter", player.GetComponentInChildren<Collider>());
            yield return null;
            Assert.That(GameObject.Find("LevelCompletePanel"), Is.Not.Null);
        }

        private IEnumerator Lose()
        {
            yield return Load(Level);
            FindComponent("LevelResetManager").SendMessage("OnTurnTimerExpired");
            yield return new WaitForSeconds(PastInputDelay);
            Assert.That(GameObject.Find("TimeUpPanel"), Is.Not.Null);
        }

        private static IEnumerator ExpectFreshScene(int buildIndex)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            while (GameObject.Find("LevelCompletePanel") != null || GameObject.Find("TimeUpPanel") != null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "The card should lead somewhere.");
                yield return null;
            }

            yield return null;
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(buildIndex));
        }

        private static void Press(string button)
        {
            GameObject.Find(button).GetComponent<Button>().onClick.Invoke();
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static MonoBehaviour FindComponent(string typeName)
        {
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour.GetType().Name == typeName)
                {
                    return behaviour;
                }
            }

            Assert.Fail(typeName + " not found.");
            return null;
        }

        private IEnumerator Load(int buildIndex)
        {
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
            yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>();
        }
    }
}

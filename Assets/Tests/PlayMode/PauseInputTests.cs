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
    /// <summary>
    /// Pausing and resuming must not hand movement back to the player while the game itself
    /// still holds input off (turn transition, level completion).
    /// </summary>
    public class PauseInputTests
    {
        private const float StepInterval = 0.22f;
        private GameInputScope inputScope;
        private Keyboard keyboard;
        private GameObject player;

        [SetUp]
        public void RouteInputToGame()
        {
            inputScope = new GameInputScope(false);
        }

        [TearDown]
        public void RestoreInputAndTime()
        {
            Time.timeScale = 1f;
            if (keyboard != null)
            {
                InputSystem.RemoveDevice(keyboard);
            }

            inputScope.Dispose();
        }

        [UnityTest]
        public IEnumerator PauseResumeDuringCloneTransitionKeepsInputOff()
        {
            yield return LoadLevel(1);
            yield return Press(Key.W);
            yield return WaitFor(() => Cell(player) == new Vector2(0f, -2f), "The first move should finish.");

            // R starts the turn transition, which holds input off until the next turn starts.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(GameObject.Find("Clone_1"), Is.Null, "The transition should still be running.");

            ButtonNamed("PauseButton").onClick.Invoke();
            yield return null;
            ButtonNamed("ResumeButton").onClick.Invoke();

            Vector3 before = player.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.12f);
            Assert.That(GameObject.Find("Clone_1"), Is.Null, "The transition should still be running.");
            Assert.That(Vector3.Distance(player.transform.position, before), Is.LessThan(0.01f),
                "A key pressed after resuming inside the turn transition must not move the player.");

            // The next turn still starts normally and hands control back.
            yield return WaitFor(() => GameObject.Find("Clone_1") != null, "The clone turn should start.");
            yield return new WaitForSeconds(0.2f);
            Assert.That(Cell(player), Is.EqualTo(new Vector2(0f, -3f)));
            yield return Press(Key.W);
            yield return WaitFor(() => Cell(player) == new Vector2(0f, -2f), "Input should return when the turn starts.");
        }

        [UnityTest]
        public IEnumerator PauseResumeAfterReachingExitKeepsInputOff()
        {
            yield return LoadLevel(1);
            yield return Move(Key.W, 3);
            yield return Press(Key.R);
            yield return new WaitForSeconds(0.4f);
            yield return Move(Key.W, 5);
            yield return new WaitForSeconds(0.6f);
            yield return Move(Key.W, 2);
            // The last step reaches the exit; the completion card holds input off until the next scene loads.
            yield return new WaitForSeconds(0.1f);
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));

            ButtonNamed("PauseButton").onClick.Invoke();
            yield return null;
            ButtonNamed("ResumeButton").onClick.Invoke();

            Vector3 before = player.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.12f);
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
            Assert.That(Vector3.Distance(player.transform.position, before), Is.LessThan(0.01f),
                "A key pressed after resuming at the exit must not move the player.");

            yield return new WaitForSeconds(0.5f);
            ButtonNamed("NextLevelButton").onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().buildIndex == 2, "Completion should still load the next level.");
        }

        [UnityTest]
        public IEnumerator BackButtonClosesOneThingAtATimeInALevel()
        {
            yield return LoadLevel(1);
            GameObject panel = ButtonNamed("PauseButton").transform.root.Find("PauseMenuPanel").gameObject;
            yield return Back();
            Assert.That(panel.activeSelf, Is.True, "Back pauses the level");
            Assert.That(Time.timeScale, Is.Zero);

            GameObject audio = panel.transform.Find("PauseMenuCard/AudioSettingsPanel").gameObject;
            ButtonNamed("AudioButton").onClick.Invoke();
            Assert.That(audio.activeSelf, Is.True);
            yield return Back();
            Assert.That(audio.activeSelf, Is.False, "Back closes the audio panel first");
            Assert.That(panel.activeSelf, Is.True);
            yield return Back();
            Assert.That(panel.activeSelf, Is.False, "Back resumes the level");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator BackButtonLeavesTheLevelSelectScreen()
        {
            yield return LoadMenu();
            Transform canvas = ButtonNamed("SelectLevelButton").transform.root;
            ButtonNamed("SelectLevelButton").onClick.Invoke();
            Assert.That(canvas.Find("LevelSelectPanel").gameObject.activeSelf, Is.True);
            yield return Back();
            Assert.That(canvas.Find("LevelSelectPanel").gameObject.activeSelf, Is.False);
            Assert.That(canvas.Find("MainMenuPanel").gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator SwitchingToAnotherAppPausesTheLevel()
        {
            yield return LoadLevel(1);
            GameObject manager = GameObject.Find("LevelResetManager");
            manager.SendMessage("OnApplicationPause", true);
            Assert.That(Time.timeScale, Is.Zero);
            manager.SendMessage("OnApplicationPause", false);
            Assert.That(Time.timeScale, Is.Zero, "The player resumes when ready");
        }

        private IEnumerator LoadMenu()
        {
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
            yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private IEnumerator Back()
        {
            // Android's back gesture presses and releases inside one frame.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator LoadLevel(int buildIndex)
        {
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
            yield return null;
            keyboard = InputSystem.AddDevice<Keyboard>();
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(buildIndex));
            player = GameObject.FindWithTag("Player");
            Assert.That(player, Is.Not.Null);
        }

        private IEnumerator Move(Key key, int steps)
        {
            for (int step = 0; step < steps; step++)
            {
                yield return Press(key);
            }
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(StepInterval);
        }

        private static Button ButtonNamed(string name)
        {
            GameObject buttonObject = GameObject.Find(name);
            Assert.That(buttonObject, Is.Not.Null, $"Expected the scene button {name}.");
            Button button = buttonObject.GetComponent<Button>();
            Assert.That(button, Is.Not.Null);
            return button;
        }

        private static Vector2 Cell(GameObject actor)
        {
            Vector3 position = actor.transform.position;
            return new Vector2(position.x, position.z);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, string failureMessage)
        {
            float timeout = Time.realtimeSinceStartup + 5f;
            while (!condition() && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True, failureMessage);
        }
    }
}

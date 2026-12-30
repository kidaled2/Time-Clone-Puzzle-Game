using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// The level opens in a planning phase (timer frozen until the first move) and tells the player so;
    /// running out of time shows a failure card that waits for the player.
    /// </summary>
    public class PlanningAndTimeUpTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameInputScope inputScope;
        private Keyboard keyboard;

        [SetUp]
        public void RouteInputToGame()
        {
            inputScope = new GameInputScope();
        }

        [TearDown]
        public void RestoreInput()
        {
            Time.timeScale = 1f;
            if (keyboard != null)
            {
                InputSystem.RemoveDevice(keyboard);
                keyboard = null;
            }

            inputScope.Dispose();
        }

        [UnityTest]
        public IEnumerator PlanningCardShowsUntilTheFirstMoveStartsTheTimer()
        {
            yield return LoadLevel(1);
            MonoBehaviour manager = Find("LevelResetManager");
            MonoBehaviour timer = Find("TurnTimer");
            CanvasGroup card = GameObject.Find("PlanningCard").GetComponent<CanvasGroup>();
            Component label = GameObject.Find("TimerLabel").GetComponent("TextMeshProUGUI");

            yield return new WaitForSeconds(0.5f);
            Assert.That(Get<bool>(manager, "IsPlanning"), Is.True);
            Assert.That(Get<bool>(timer, "IsRunning"), Is.False, "The timer must wait for the first move.");
            float frozen = Get<float>(timer, "TimeRemaining");
            Assert.That(card.alpha, Is.GreaterThan(0.9f), "The planning card should be shown at level start.");
            Assert.That(Get<string>(label, "text"), Is.EqualTo("PLAN"));

            yield return new WaitForSeconds(0.5f);
            Assert.That(Get<float>(timer, "TimeRemaining"), Is.EqualTo(frozen), "No time passes while planning.");

            yield return Press(Key.W);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Get<bool>(manager, "IsPlanning"), Is.False);
            Assert.That(Get<bool>(timer, "IsRunning"), Is.True, "The first move starts the timer.");
            Assert.That(card.alpha, Is.LessThan(0.01f), "The planning card fades out after the first move.");
            Assert.That(Get<string>(label, "text"), Is.EqualTo("TIME"));
        }

        [UnityTest]
        public IEnumerator RunningOutOfTimeShowsTheFailureCardUntilRestartIsPressed()
        {
            yield return LoadLevel(1);
            yield return Press(Key.W);
            yield return new WaitForSeconds(0.3f);

            MonoBehaviour timer = Find("TurnTimer");
            timer.GetType().GetField("timeRemaining", Instance).SetValue(timer, 0.05f);
            yield return new WaitForSeconds(0.2f);

            MonoBehaviour banner = Find("TimeUpBanner");
            Assert.That(banner.gameObject.activeInHierarchy, Is.True, "Time's up should show the failure card.");
            Assert.That(Get<bool>(banner, "IsShown"), Is.True);
            Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));

            // Input is held off while the card is up.
            GameObject player = GameObject.FindWithTag("Player");
            Vector3 before = player.transform.position;
            yield return Press(Key.W);
            Assert.That(Vector3.Distance(player.transform.position, before), Is.LessThan(0.01f));

            yield return new WaitForSeconds(2f);
            Assert.That(Find("TimeUpBanner"), Is.SameAs(banner), "The card must wait for the player.");
            GameObject.Find("ReplayButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();

            float deadline = Time.time + 4f;
            while (Time.time < deadline && Find("TimeUpBanner").gameObject.activeInHierarchy)
            {
                yield return null;
            }

            yield return null;
            Assert.That(Find("TimeUpBanner").gameObject.activeInHierarchy, Is.False, "The level should restart.");
            Assert.That(Get<bool>(Find("LevelResetManager"), "IsPlanning"), Is.True, "The restart opens in planning.");
        }

        [UnityTest]
        public IEnumerator RunningOutOfTimeBetweenTwoTurnsShowsTheFailureCard()
        {
            yield return LoadLevel(1);
            yield return Press(Key.W);
            MonoBehaviour timer = Find("TurnTimer");
            timer.GetType().GetField("timeRemaining", Instance).SetValue(timer, 0.15f);
            yield return Press(Key.R);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Get<bool>(Find("TimeUpBanner"), "IsShown"), Is.True, "The level must not wait for a move that cannot win.");
        }

        private IEnumerator LoadLevel(int buildIndex)
        {
            yield return SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
            yield return null;
            if (keyboard == null)
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
            }
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.3f);
        }

        private static MonoBehaviour Find(string typeName)
        {
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour.GetType().Name == typeName)
                {
                    return behaviour;
                }
            }

            Assert.Fail(typeName + " not found.");
            return null;
        }

        private static T Get<T>(object target, string property)
        {
            return (T)target.GetType().GetProperty(property, Instance).GetValue(target);
        }
    }
}

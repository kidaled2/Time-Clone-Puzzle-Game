using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    public class ReplayRulesTests : CampaignInputTestFixture
    {
        [UnityTest]
        public IEnumerator BlockedCloneStepWaitsInsteadOfCrossingTheClosedDoor()
        {
            yield return Load("Level_3", false);
            yield return Move(Key.W, 3);
            yield return Move(Key.A, 3);
            yield return StartCloneTurn();

            yield return Move(Key.W, 2);
            yield return Move(Key.D, 3);
            yield return new WaitForSeconds(0.9f);
            yield return Move(Key.S, 2);
            yield return StartCloneTurn();

            // Keep the side door at (3,-2) closed: the first clone's plate no longer registers anyone.
            foreach (Collider plateCollider in Plate(-3, 0).GetComponentsInChildren<Collider>())
            {
                plateCollider.enabled = false;
            }

            Component exitPlate = Plate(3, -3);
            yield return Move(Key.W);

            float end = Time.time + 6f;
            while (Time.time < end)
            {
                GameObject secondClone = GameObject.Find("Clone_2");
                Assert.That(At(secondClone, 3, -2) || At(secondClone, 3, -3), Is.False,
                    "A blocked clone must not pass through the closed side door.");
                yield return null;
            }

            AssertCell(GameObject.Find("Clone_2"), 3, -1);
            Assert.That(IsActivated(exitPlate), Is.False, "The far plate stays released.");
        }

        [UnityTest]
        public IEnumerator ReachingTheExitStopsTheTimerAndKeepsTheCompletion()
        {
            yield return Load("Level_1", false);
            yield return Move(Key.W, 3);
            yield return StartCloneTurn();
            yield return Move(Key.W, 5);
            yield return new WaitForSeconds(0.6f);
            yield return Move(Key.W);

            MonoBehaviour timer = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "TurnTimer");
            timer.GetType().GetField("timeRemaining", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(timer, 0.5f);

            yield return Move(Key.W);
            Assert.That((bool)timer.GetType().GetProperty("IsRunning").GetValue(timer), Is.False,
                "The exit freezes the level timer.");

            float end = Time.realtimeSinceStartup + 4f;
            while (SceneManager.GetActiveScene().name == "Level_1" && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_2"),
                "Running out of time during the completion delay must not reload the level.");
        }

        [UnityTest]
        public IEnumerator SwipeStartingOnTheCloneButtonDoesNotMoveThePlayer()
        {
            yield return Load("Level_1", true);
            GameObject player = GameObject.FindWithTag("Player");
            Button cloneButton = GameObject.Find("CloneButton").GetComponent<Button>();

            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)cloneButton.transform;
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            yield return Swipe(center, center + Vector2.up * 100f);
            yield return new WaitForSeconds(0.5f);

            AssertCell(player, 0, -3);
            Assert.That(cloneButton.interactable, Is.False, "No move was recorded.");

            yield return Move(Key.W);
            AssertCell(player, 0, -2);
        }

        private IEnumerator Load(string scene, bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            CreateInputDevice(useTouch);
        }

        private static Component Plate(int x, int z)
        {
            Component plate = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(b => b.GetType().Name == "PressurePlate")
                .FirstOrDefault(b => Mathf.RoundToInt(b.transform.position.x) == x
                    && Mathf.RoundToInt(b.transform.position.z) == z);
            Assert.That(plate, Is.Not.Null, $"Expected a pressure plate at ({x},{z}).");
            return plate;
        }

        private static bool IsActivated(Component plate)
        {
            return (bool)plate.GetType().GetProperty("IsActivated").GetValue(plate);
        }
    }
}

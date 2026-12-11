using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelSixteenTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelSixteen()
        {
            yield return SelectFromMenu(16);
            AssertCell(GameObject.FindWithTag("Player"), 0, -2);
        }

        [UnityTest]
        public IEnumerator KeyboardWaitAtTheDoor()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchWaitAtTheDoor()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator RacingBackFromTheSwitchIsTooSlow()
        {
            yield return Load(false);
            yield return WalkToSwitch();
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);

            yield return RaceBackToTheDoor();
            float margin = Time.time - closeTime;
            Debug.Log("[LevelSixteenTests] Solo race reaches (1,-2) " + margin.ToString("F2") + " s after the door closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin), "The race must lose by a clear margin.");

            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            Assert.That(cyanDoor.enabled, Is.True, "The window is over; the door is shut.");
        }

        [UnityTest]
        public IEnumerator PressingTheSwitchYourselfInTurnTwoFails()
        {
            yield return Load(false);
            yield return WalkToSwitch();
            yield return StartCloneTurn();

            // The turn-one habit: walk to the switch again. The clone's window opens and closes on the way.
            yield return WalkToSwitch();
            yield return RaceBackToTheDoor();
            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            Assert.That(cyanDoor.enabled, Is.True, "The player's own press starts a window that is too short to reach the door.");
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_16");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, 0, -2);
            Assert.That(cyanDoor.enabled, Is.True);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
        }

        private IEnumerator WalkToSwitch()
        {
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 6);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 6);
            AssertCell(player, -3, 2);
            Assert.That(cyanDoor.enabled, Is.False, "The switch opens the door.");
        }

        private IEnumerator RaceBackToTheDoor()
        {
            yield return MoveAt(Key.D, 6, 0.15f);
            yield return MoveAt(Key.S, 2, 0.15f);
            yield return MoveAt(Key.A, 6, 0.15f);
            yield return MoveAt(Key.S, 2, 0.15f);
            yield return MoveAt(Key.D, 4, 0.15f);
            AssertCell(player, 1, -2);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return WalkToSwitch();
            yield return StartCloneTurn();
            AssertCell(player, 0, -2);
            Assert.That(cyanDoor.enabled, Is.True, "Turn reset closes the door.");

            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 7f);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelSixteenTests] Window left when the player steps into the door: " + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.D);
            AssertCell(player, 2, -2);
            yield return Move(Key.D);
            yield return TimedSwitchTestUtil.WaitForScene("Level_16", "Level_17");
        }
    }
}

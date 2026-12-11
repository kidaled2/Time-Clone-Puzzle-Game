using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelSeventeenTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelSeventeen()
        {
            yield return SelectFromMenu(17);
            AssertCell(GameObject.FindWithTag("Player"), -3, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardDelayTheClone()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchDelayTheClone()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PressingAtOnceClosesTheDoorTooEarly()
        {
            yield return Load(false);
            yield return Move(Key.D);
            yield return RecordedPressFailsInTurnTwo();
        }

        [UnityTest]
        public IEnumerator WaitingBeforeTheFirstMoveDoesNotDelayTheClone()
        {
            yield return Load(false);
            // The recording starts with the first move, so standing still first changes nothing.
            yield return new WaitForSeconds(4f);
            yield return Move(Key.D);
            yield return RecordedPressFailsInTurnTwo();
        }

        [UnityTest]
        public IEnumerator StandingOnTheSwitchDoesNotDelayTheClone()
        {
            yield return Load(false);
            yield return Move(Key.D);
            yield return new WaitForSeconds(4f);
            yield return Move(Key.A);
            AssertCell(player, -3, -3);
            yield return RecordedPressFailsInTurnTwo();
        }

        [UnityTest]
        public IEnumerator RacingFromTheSwitchIsTooSlow()
        {
            yield return Load(false);
            yield return Move(Key.D);
            AssertCell(player, -2, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);

            yield return MoveAt(Key.A, 1, 0.15f);
            yield return MoveAt(Key.W, 6, 0.15f);
            yield return MoveAt(Key.D, 6, 0.15f);
            yield return MoveAt(Key.S, 4, 0.15f);
            AssertCell(player, 3, -1);
            float margin = Time.time - closeTime;
            Debug.Log("[LevelSeventeenTests] Solo race reaches (3,-1) " + margin.ToString("F2") + " s after the door closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return MoveAt(Key.S, 1, 0.15f);
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_17");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator WalkToTheDoor()
        {
            yield return Move(Key.W, 6);
            yield return Move(Key.D, 6);
            yield return Move(Key.S, 4);
            AssertCell(player, 3, -1);
        }

        /// <summary>Turn 1 has just pressed the switch at once (recording time ~0); CLONE and walk the U.</summary>
        private IEnumerator RecordedPressFailsInTurnTwo()
        {
            yield return StartCloneTurn();
            float turnStart = Time.time;
            yield return WalkToTheDoor();
            float pressTime = TimedSwitchTestUtil.PressTime(cyanSwitch);
            Assert.That(pressTime, Is.GreaterThanOrEqualTo(0f), "The clone pressed the switch this turn.");
            Assert.That(pressTime - turnStart, Is.LessThan(0.6f), "The clone pressed right at the turn start.");
            float margin = Time.time - (pressTime + TimedSwitchTestUtil.OpenDuration(cyanSwitch));
            Debug.Log("[LevelSeventeenTests] The player reaches (3,-1) " + margin.ToString("F2") + " s after the early window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True, "The clone pressed too early; the door is shut again.");
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return Move(Key.W);
            yield return new WaitForSeconds(3.5f);
            yield return Move(Key.S);
            yield return Move(Key.D);
            AssertCell(player, -2, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
            AssertCell(player, -3, -3);

            yield return WalkToTheDoor();
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelSeventeenTests] Window left when the player steps into the door: " + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, -2);
            yield return Move(Key.S);
            yield return TimedSwitchTestUtil.WaitForScene("Level_17", "Level_18");
        }
    }
}

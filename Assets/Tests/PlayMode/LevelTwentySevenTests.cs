using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 27 "Zaman Kapisi": the mainland row z = -3 ends at pad A (0,-3); pad B (0,-1) is an island hub with the
    /// cyan timed switch T (-1,-1, N = 1.0 s) and the magenta plate (1,-1) as dead-end pockets. The magenta door (0,0)
    /// opens a ring path to the cyan door (3,0) and the exit (3,-1), 12 steps from B. A pad holds one actor, so the
    /// player must cross before the presser: whoever crosses after it is too late for the window.
    /// </summary>
    public class LevelTwentySevenTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private Collider cyanDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentySeven()
        {
            yield return SelectFromMenu(27);
            AssertCell(GameObject.FindWithTag("Player"), -3, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardTimeGate()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchTimeGate()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator FollowingThePresserIsTooLate()
        {
            yield return Load(false);
            yield return RecordPlate();
            yield return RecordLatePress();

            // Turn 3: wait on the mainland until clone 2 has pressed, then cross behind it.
            yield return Move(Key.D, 2);
            AssertCell(player, -1, -3);
            float deadline = Time.time + 6f;
            while (TimedSwitchTestUtil.PressTime(cyanSwitch) < 0f && Time.time < deadline) yield return null;
            Assert.That(TimedSwitchTestUtil.PressTime(cyanSwitch), Is.GreaterThanOrEqualTo(0f), "Clone 2 pressed the switch.");
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);
            yield return Move(Key.D);
            AssertCell(player, 0, -1);
            yield return WalkTheRing();
            float margin = Time.time - closeTime;
            Debug.Log("[LevelTwentySevenTests] Following the presser reaches (3,1) " + margin.ToString("F2")
                + " s after the window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, 1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator PresserWaitingOnThePadBlocksYou()
        {
            yield return Load(false);
            yield return RecordPlate();

            // Turn 2: cross early, then wait on pad B before pressing.
            yield return Move(Key.D, 2);
            yield return new WaitForSeconds(0.65f);
            yield return Move(Key.D);
            AssertCell(player, 0, -1);
            yield return new WaitForSeconds(3.1f);
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            yield return StartCloneTurn();

            // Turn 3: clone 2 stands on B, so the step onto A is refused and not recorded.
            GameObject clone2 = GameObject.Find("Clone_2");
            yield return Move(Key.D, 2);
            yield return new WaitForSeconds(1.2f);
            AssertCell(clone2, 0, -1);
            Assert.That(TeleporterTestUtil.State(TeleporterTestUtil.Pad("PadCircle_A")), Is.EqualTo("Closed"));
            yield return Move(Key.D);
            AssertCell(player, -1, -3);
            var recorded = TeleporterTestUtil.CurrentRecording(player);
            Vector3 last = recorded[recorded.Count - 1];
            Assert.That(Mathf.RoundToInt(last.x) == -1 && Mathf.RoundToInt(last.z) == -3, Is.True,
                "The refused step onto pad A is not recorded (last frame " + last + ").");
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator SoloRunThroughThePadIsTooSlow()
        {
            yield return Load(false);
            yield return RecordPlate();

            // Turn 2: once clone 1 is off pad B, press the switch and race through the pads alone.
            yield return MoveAt(Key.D, 2, 0.15f);
            yield return new WaitForSeconds(1.0f);
            yield return MoveAt(Key.D, 1, 0.15f);
            AssertCell(player, 0, -1);
            yield return MoveAt(Key.A, 1, 0.15f);
            AssertCell(player, -1, -1);
            Assert.That(cyanDoor.enabled, Is.False);
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);

            // Back through B to A, off the pad and onto it again, then the ring as fast as the input allows.
            yield return MoveAt(Key.D, 1, 0.15f);
            AssertCell(player, 0, -3);
            yield return MoveAt(Key.A, 1, 0.15f);
            yield return MoveAt(Key.D, 1, 0.15f);
            AssertCell(player, 0, -1);
            yield return MoveAt(Key.W, 2, 0.15f);
            yield return MoveAt(Key.A, 1, 0.15f);
            yield return MoveAt(Key.W, 2, 0.15f);
            yield return MoveAt(Key.D, 4, 0.15f);
            yield return MoveAt(Key.S, 2, 0.15f);
            AssertCell(player, 3, 1);
            float margin = Time.time - closeTime;
            Debug.Log("[LevelTwentySevenTests] The solo run reaches (3,1) " + margin.ToString("F2")
                + " s after the window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return MoveAt(Key.S, 1, 0.15f);
            AssertCell(player, 3, 1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_27");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled && magentaDoor.enabled, Is.True);
        }

        /// <summary>Turn 1: through the pads onto the magenta plate (1,-1). Ends with CLONE.</summary>
        private IEnumerator RecordPlate()
        {
            yield return Move(Key.D, 3);
            AssertCell(player, 0, -1);
            yield return Move(Key.D);
            AssertCell(player, 1, -1);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 2: wait on the mainland, cross, press the switch at once (p ~ 4.6 s). Ends with CLONE.</summary>
        private IEnumerator RecordLatePress()
        {
            yield return Move(Key.D, 2);
            yield return new WaitForSeconds(3.76f);
            yield return Move(Key.D);
            AssertCell(player, 0, -1);
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>From pad B through the magenta door and the ring to (3,1), in front of the cyan door.</summary>
        private IEnumerator WalkTheRing()
        {
            yield return Move(Key.W, 2);
            AssertCell(player, 0, 1);
            yield return Move(Key.A);
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 4);
            yield return Move(Key.S, 2);
            AssertCell(player, 3, 1);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordPlate();
            yield return RecordLatePress();

            // Turn 3: cross between clone 1 and clone 2, then meet the late window at the cyan door.
            GameObject clone1 = GameObject.Find("Clone_1");
            GameObject clone2 = GameObject.Find("Clone_2");
            var clone1OffPad = ConditionWatch.Start(() => At(clone1, 1, -1));
            var playerOffPad = ConditionWatch.Start(() => At(player, 0, 0));
            var clone2OnPad = ConditionWatch.Start(() => At(clone2, 0, -1));
            yield return Move(Key.D, 2);
            AssertCell(player, -1, -3);
            yield return new WaitForSeconds(0.8f);
            Assert.That(clone1OffPad.Fired, Is.True, "Clone 1 has left pad B.");
            float padMargin = Time.time - clone1OffPad.Time;
            Debug.Log("[LevelTwentySevenTests] The player steps onto pad A " + padMargin.ToString("F2")
                + " s after clone 1 left pad B.");
            Assert.That(padMargin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.D);
            AssertCell(player, 0, -1);
            yield return WalkTheRing();
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            Assert.That(playerOffPad.Fired && clone2OnPad.Fired, Is.True);
            Debug.Log("[LevelTwentySevenTests] Clone 2 reaches pad B " + (clone2OnPad.Time - playerOffPad.Time).ToString("F2")
                + " s after the player left it.");
            Assert.That(clone2OnPad.Time - playerOffPad.Time, Is.GreaterThanOrEqualTo(MinimumMargin));
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelTwentySevenTests] Window left when the player steps into the door: "
                + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, 0);
            yield return Move(Key.S);
            yield return TimedSwitchTestUtil.WaitForScene("Level_27", "Level_28");
        }
    }
}

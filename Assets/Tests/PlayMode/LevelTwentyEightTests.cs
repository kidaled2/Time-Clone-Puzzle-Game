using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 28 "Yikik Kopru": the island (cyan plate (-3,0), ramp (-3,2)) hangs on one collapsing tile X (-3,-1).
    /// The deck (-3..-1,3) ends over a gap above pad B (0,3); dropping through lands on B and rises at pad A (3,3)
    /// next to the magenta plate (3,2). Clone 1 holds the cyan plate while the others pass the cyan door, then drops
    /// to the magenta plate; clone 2 holds the amber plate (1,-1); the player leaves through amber and magenta.
    /// </summary>
    public class LevelTwentyEightTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private Collider cyanDoor;
        private Collider amberDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyEight()
        {
            yield return SelectFromMenu(28);
            AssertCell(GameObject.FindWithTag("Player"), -1, -4);
        }

        [UnityTest]
        public IEnumerator KeyboardBrokenBridge()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchBrokenBridge()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator StayingOnTheIslandPlateLeavesTheExitShut()
        {
            yield return Load(false);
            yield return CrossTheBridge();
            yield return StartCloneTurn();

            yield return RecordAmberHold();

            yield return PassCyanAndAmber();
            yield return new WaitForSeconds(1.5f);
            yield return Move(Key.W);
            AssertCell(player, 3, -2);
            Assert.That(magentaDoor.enabled, Is.True, "Nobody holds the magenta plate.");

            // The bridge is gone behind the clone: stepping back from the plate is refused.
            AssertCell(GameObject.Find("Clone_1"), -3, 0);
        }

        [UnityTest]
        public IEnumerator TwoClonesOnTheIslandLeaveAmberEmpty()
        {
            yield return Load(false);
            yield return RecordCycle();

            // Turn 2: follow clone 1 over the bridge and stay on the cyan plate.
            yield return CrossTheBridge();
            yield return StartCloneTurn();

            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return Move(Key.D, 2);
            AssertCell(player, 1, -3);
            yield return new WaitForSeconds(1.0f);
            yield return Move(Key.D);
            AssertCell(player, 1, -3);
            Assert.That(amberDoor.enabled, Is.True, "Nobody holds the amber plate.");
            AssertCell(GameObject.Find("Clone_2"), -3, 0);
        }

        [UnityTest]
        public IEnumerator WaitingOnTheArrivalPadStrandsTheClone()
        {
            yield return Load(false);
            yield return RecordCycle();

            // Turn 2: race clone 1 to the deck, drop first and wait on pad A.
            GameObject clone1 = GameObject.Find("Clone_1");
            var clone1Stranded = ConditionWatch.Start(() =>
                At(clone1, -1, 3) && TeleporterTestUtil.CloneFlag(clone1, "IsBlocked"));
            yield return CrossTheBridge();
            yield return Move(Key.W, 3);
            yield return Move(Key.D, 3);
            AssertCell(player, 3, 3);
            yield return clone1Stranded.WaitFired(4f, "Clone 1 should stop on the deck edge (-1,3).");
            AssertCell(player, 3, 3);
            Assert.That(TeleporterTestUtil.State(TeleporterTestUtil.Pad("PadCircle_B")), Is.EqualTo("Closed"));
            AssertCell(clone1, -1, 3);

            yield return RestartIsClean();
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_28");
            yield return null;
            CreateInputDevice(useTouch);
            FindObjects();
            AssertCell(player, -1, -4);
        }

        private void FindObjects()
        {
            player = GameObject.FindWithTag("Player");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
        }

        private IEnumerator RestartIsClean()
        {
            GameObject.Find("ResetButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_28"));
            FindObjects();
            AssertCell(player, -1, -4);
            Assert.That(GameObject.Find("Clone_1"), Is.Null);
            Assert.That(TeleporterTestUtil.State(TeleporterTestUtil.Pad("PadCircle_A")), Is.EqualTo("Ready"));
        }

        /// <summary>From the start over the bridge X onto the cyan plate (-3,0).</summary>
        private IEnumerator CrossTheBridge()
        {
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, -3, -2);
            yield return Move(Key.W, 2);
            AssertCell(player, -3, 0);
        }

        /// <summary>Turn 1: the cyan plate, a pause, the ramp, the deck and the drop through the gap to the magenta plate.</summary>
        private IEnumerator RecordCycle()
        {
            yield return CrossTheBridge();
            Assert.That(cyanDoor.enabled, Is.False);
            yield return new WaitForSeconds(0.78f);
            yield return Move(Key.W, 3);
            AssertCell(player, -3, 3);
            yield return Move(Key.D, 3);
            AssertCell(player, 3, 3);
            var recorded = TeleporterTestUtil.CurrentRecording(player);
            bool dropRecorded = false;
            foreach (Vector3 frame in recorded)
            {
                if (Mathf.RoundToInt(frame.x) == 0 && Mathf.RoundToInt(frame.z) == 3) dropRecorded = true;
            }

            Assert.That(dropRecorded, Is.True, "The drop is recorded with its target (0,3).");
            yield return Move(Key.S);
            AssertCell(player, 3, 2);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 2: through the cyan door while clone 1 holds it, onto the amber plate (1,-1). Ends with CLONE.</summary>
        private IEnumerator RecordAmberHold()
        {
            yield return Move(Key.W);
            AssertCell(player, -1, -3);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            // A step taken the frame the door opens could replay a frame early; keep the note's 0.15 s.
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.D);
            AssertCell(player, 0, -3);
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertCell(player, 1, -1);
            Assert.That(amberDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Last turn: through the cyan and amber doors to (3,-2), in front of the magenta door.</summary>
        private IEnumerator PassCyanAndAmber()
        {
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return Move(Key.D, 2);
            AssertCell(player, 1, -3);
            yield return TimedSwitchTestUtil.WaitUntilOpen(amberDoor, 3f);
            yield return Move(Key.D, 2);
            AssertCell(player, 3, -3);
            yield return Move(Key.W);
            AssertCell(player, 3, -2);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordCycle();
            yield return RecordAmberHold();

            // Turn 3: both holders replay; the cyan plate is released after the player has left the cyan door.
            GameObject clone1 = GameObject.Find("Clone_1");
            var plateReleased = ConditionWatch.Start(() => At(clone1, -3, 1));
            var playerThroughCyan = ConditionWatch.Start(() => At(player, 1, -3));
            var clone1OnMagenta = ConditionWatch.Start(() => At(clone1, 3, 2));
            yield return PassCyanAndAmber();
            yield return plateReleased.WaitFired(3f, "Clone 1 leaves the cyan plate for the ramp.");
            float cyanMargin = plateReleased.Time - playerThroughCyan.Time;
            Debug.Log("[LevelTwentyEightTests] Clone 1 leaves the cyan plate " + cyanMargin.ToString("F2")
                + " s after the player cleared the cyan door.");
            Assert.That(cyanMargin, Is.GreaterThanOrEqualTo(MinimumMargin));
            float waitStart = Time.time;
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 4f);
            yield return clone1OnMagenta.WaitFired(1f, "Clone 1 dropped through the gap and reached the magenta plate.");
            Debug.Log("[LevelTwentyEightTests] The player waited " + (Time.time - waitStart).ToString("F2")
                + " s at (3,-2) for the magenta door.");
            yield return Move(Key.W);
            AssertCell(player, 3, -1);
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_28", "Level_29");
        }
    }
}

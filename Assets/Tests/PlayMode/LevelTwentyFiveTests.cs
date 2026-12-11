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
    /// Level 25 "Ayna Hat": a one-lane strip (-2,-1)..(-2,1) crosses the cyan beam (-2,0) on the way to pad A (-2,2);
    /// pad B (3,3) lands on an island with the magenta plate (2,3) and the amber beam (2,1). Clone 1 holds the amber
    /// beam, clone 2 the plate; the box plugs the cyan beam, but only after both clones have used the strip. The exit
    /// column x = 0 runs magenta (0,0), amber (0,1), cyan (0,2), exit (0,3).
    /// </summary>
    public class LevelTwentyFiveTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private GameObject box;
        private Collider cyanDoor;
        private Collider magentaDoor;
        private Collider amberDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyFive()
        {
            yield return SelectFromMenu(25);
            AssertCell(GameObject.FindWithTag("Player"), 1, -2);
        }

        [UnityTest]
        public IEnumerator KeyboardMirrorLine()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchMirrorLine()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator TeleportedBoxLocksThePad()
        {
            yield return Load(false);
            yield return Move(Key.S);
            yield return Move(Key.A, 3);
            AssertCell(player, -2, -3);
            yield return Move(Key.W, 4);
            AssertCell(player, -2, 1);
            LaserGateTestUtil.AssertBox(box, 3, 3);
            Assert.That(TeleporterTestUtil.State(TeleporterTestUtil.Pad("PadCircle_A")), Is.EqualTo("Closed"));

            yield return Move(Key.W);
            AssertCell(player, -2, 1);
            LaserGateTestUtil.AssertBox(box, 3, 3);
            var recorded = TeleporterTestUtil.CurrentRecording(player);
            Vector3 last = recorded[recorded.Count - 1];
            Assert.That(Mathf.RoundToInt(last.x) == -2 && Mathf.RoundToInt(last.z) == 1, Is.True,
                "The refused step onto pad A is not recorded (last frame " + last + ").");
            Assert.That(amberDoor.enabled && magentaDoor.enabled && cyanDoor.enabled, Is.True);

            yield return RestartIsClean();
        }

        [UnityTest]
        public IEnumerator EarlyBoxIsShovedOntoThePad()
        {
            yield return Load(false);
            yield return RecordAmberHold();

            // Turn 2, late: the clone reaches the strip after the box will already be in it.
            yield return new WaitForSeconds(1.5f);
            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 3);
            AssertCell(player, 3, 3);
            yield return Move(Key.A);
            AssertCell(player, 2, 3);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 3, box pushed at once.
            GameObject clone2 = GameObject.Find("Clone_2");
            var clone2Blocked = ConditionWatch.Start(() =>
                At(clone2, -2, 1) && TeleporterTestUtil.CloneFlag(clone2, "IsBlocked"));
            yield return Move(Key.S);
            yield return Move(Key.A, 3);
            yield return new WaitForSeconds(0.5f);
            yield return Move(Key.W, 2);
            AssertCell(player, -2, -1);
            yield return Move(Key.D, 2);
            AssertCell(player, 0, -1);
            yield return clone2Blocked.WaitFired(3f, "Clone 2 should stop at (-2,1) in front of the closed pad.");
            LaserGateTestUtil.AssertBox(box, 3, 3);
            yield return Move(Key.W);
            AssertCell(player, 0, -1);
            Assert.That(magentaDoor.enabled, Is.True, "Clone 2 never reaches the plate.");
            AssertCell(clone2, -2, 1);

            yield return RestartIsClean();
        }

        [UnityTest]
        public IEnumerator CloneOnTheBeamLeavesThePlateEmpty()
        {
            yield return Load(false);
            yield return RecordAmberHold();

            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            yield return Move(Key.W);
            AssertCell(player, -2, 0);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();

            yield return Move(Key.W);
            yield return Move(Key.A);
            AssertCell(player, 0, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(amberDoor, 3f);
            Assert.That(cyanDoor.enabled, Is.False, "Clone 2 holds the cyan beam.");
            yield return Move(Key.W);
            AssertCell(player, 0, -1);
            Assert.That(magentaDoor.enabled, Is.True, "Nobody holds the plate.");
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_25");
            yield return null;
            CreateInputDevice(useTouch);
            FindObjects();
            AssertCell(player, 1, -2);
            LaserGateTestUtil.AssertBox(box, -2, -2);
        }

        private void FindObjects()
        {
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
        }

        /// <summary>The visible lock-up is undone by the Reset button: the scene reloads in its start state.</summary>
        private IEnumerator RestartIsClean()
        {
            GameObject.Find("ResetButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_25"));
            FindObjects();
            AssertCell(player, 1, -2);
            LaserGateTestUtil.AssertBox(box, -2, -2);
            Assert.That(TeleporterTestUtil.State(TeleporterTestUtil.Pad("PadCircle_A")), Is.EqualTo("Ready"));
            Assert.That(GameObject.Find("Clone_1"), Is.Null);
        }

        /// <summary>Turn 1: the strip, pad A to B, then the amber beam (2,1). Ends with CLONE.</summary>
        private IEnumerator RecordAmberHold()
        {
            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            AssertCell(player, -2, -1);
            yield return Move(Key.W, 3);
            AssertCell(player, 3, 3);
            yield return Move(Key.S);
            yield return Move(Key.A);
            yield return Move(Key.S);
            AssertCell(player, 2, 1);
            Assert.That(amberDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordAmberHold();

            // Turn 2: wait in front of pad A until clone 1 has left B, then hold the plate.
            GameObject clone1 = GameObject.Find("Clone_1");
            var clone1OffPad = ConditionWatch.Start(() => At(clone1, 3, 2));
            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 2);
            AssertCell(player, -2, 1);
            yield return new WaitForSeconds(0.8f);
            Assert.That(clone1OffPad.Fired, Is.True, "Clone 1 has left pad B.");
            float padMargin = Time.time - clone1OffPad.Time;
            Debug.Log("[LevelTwentyFiveTests] The player steps onto pad A " + padMargin.ToString("F2")
                + " s after clone 1 left pad B.");
            Assert.That(padMargin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.W);
            AssertCell(player, 3, 3);
            yield return Move(Key.A);
            AssertCell(player, 2, 3);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 3: let both clones through the strip, then plug the cyan beam with the box.
            GameObject clone2 = GameObject.Find("Clone_2");
            var clone2OffBeam = ConditionWatch.Start(() => At(clone2, -2, 1));
            var boxOnBeam = ConditionWatch.Start(() => LaserGateTestUtil.BoxAt(box, -2, 0));
            yield return Move(Key.S);
            yield return Move(Key.A, 3);
            AssertCell(player, -2, -3);
            yield return new WaitForSeconds(1.0f);
            yield return Move(Key.W, 2);
            AssertCell(player, -2, -1);
            LaserGateTestUtil.AssertBox(box, -2, 0);
            Assert.That(cyanDoor.enabled, Is.False);
            Assert.That(clone2OffBeam.Fired && boxOnBeam.Fired, Is.True);
            float boxMargin = boxOnBeam.Time - clone2OffBeam.Time;
            Debug.Log("[LevelTwentyFiveTests] The box enters the beam " + boxMargin.ToString("F2")
                + " s after clone 2 left it.");
            Assert.That(boxMargin, Is.GreaterThanOrEqualTo(MinimumMargin));

            yield return TimedSwitchTestUtil.WaitUntilOpen(amberDoor, 2f);
            var anyReclosed = ConditionWatch.Start(() => cyanDoor.enabled || amberDoor.enabled);
            yield return Move(Key.D, 2);
            AssertCell(player, 0, -1);
            float waitStart = Time.time;
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
            Debug.Log("[LevelTwentyFiveTests] The player waited " + (Time.time - waitStart).ToString("F2")
                + " s at (0,-1) for the magenta door.");
            var magentaReclosed = ConditionWatch.Start(() => magentaDoor.enabled);
            yield return Move(Key.W, 3);
            AssertCell(player, 0, 2);
            Assert.That(anyReclosed.Fired || magentaReclosed.Fired, Is.False, "No holder lets go while the player crosses.");
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_25", "Level_26");
        }
    }
}

using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 22 "Kesik Isin": the cyan beam (2,-2)-(2,-1) opens CyanDoor (-2,0); the magenta plate (-3,2) opens
    /// MagentaDoor (1,3) in front of the exit (2,3). The box (1,-2) is the permanent beam holder, the clone holds the
    /// plate. A clone on the beam leaves the plate empty; stepping off the beam shuts the door at once.
    /// </summary>
    public class LevelTwentyTwoTests : CampaignInputTestFixture
    {
        private GameObject player;
        private GameObject box;
        private MonoBehaviour cyanGate;
        private Collider cyanDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyTwo()
        {
            yield return SelectFromMenu(22);
            AssertCell(GameObject.FindWithTag("Player"), -3, -2);
        }

        [UnityTest]
        public IEnumerator KeyboardBoxHoldsTheBeam()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchBoxHoldsTheBeam()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator CloneOnTheBeamLeavesThePlateEmpty()
        {
            yield return Load(false);
            yield return Move(Key.W);
            yield return Move(Key.D, 5);
            AssertCell(player, 2, -1);
            yield return StartCloneTurn();

            yield return Move(Key.W);
            yield return Move(Key.D);
            AssertCell(player, -2, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.W, 3);
            AssertCell(player, -2, 2);
            yield return Move(Key.A);
            AssertCell(player, -3, 2);
            Assert.That(magentaDoor.enabled, Is.False, "The player on the plate opens the magenta door.");
            yield return Move(Key.W);
            yield return Move(Key.D, 3);
            AssertCell(player, 0, 3);
            yield return Move(Key.D);
            AssertCell(player, 0, 3);
            Assert.That(magentaDoor.enabled, Is.True, "Nobody holds the plate, so the magenta door is shut.");
            Assert.That(cyanDoor.enabled, Is.False, "The clone still holds the beam.");
            LaserGateTestUtil.AssertBox(box, 1, -2);
        }

        [UnityTest]
        public IEnumerator SteppingOffTheBeamClosesTheDoorAtOnce()
        {
            yield return Load(false);
            yield return Move(Key.W);
            yield return Move(Key.D, 5);
            AssertCell(player, 2, -1);
            Assert.That(cyanDoor.enabled, Is.False);

            var arrivedOff = ConditionWatch.Start(() => At(player, 1, -1));
            var closed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return Move(Key.A, 4);
            AssertCell(player, -2, -1);
            Assert.That(closed.Fired, Is.True);
            Assert.That(closed.Time, Is.LessThanOrEqualTo(arrivedOff.Time), "Closed before the first step off the beam lands.");
            yield return Move(Key.W);
            AssertCell(player, -2, -1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_22");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            cyanGate = LaserGateTestUtil.Find("CyanEmitter");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, -3, -2);
            LaserGateTestUtil.AssertBox(box, 1, -2);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);

            // Turn 1: box into the beam, through the cyan door, onto the plate.
            yield return Move(Key.D, 3);
            AssertCell(player, 0, -2);
            yield return Move(Key.D);
            LaserGateTestUtil.AssertBox(box, 2, -2);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            AssertCell(player, -2, -1);
            yield return Move(Key.W);
            AssertCell(player, -2, 0);
            yield return Move(Key.W);
            yield return Move(Key.A);
            yield return Move(Key.W);
            AssertCell(player, -3, 2);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 2: the clone pushes the box and climbs to the plate; both holders are permanent.
            yield return Move(Key.W);
            yield return Move(Key.D);
            AssertCell(player, -2, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            var cyanReclosed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.W, 4);
            AssertCell(player, -2, 3);
            yield return Move(Key.D, 2);
            AssertCell(player, 0, 3);
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
            var magentaReclosed = ConditionWatch.Start(() => magentaDoor.enabled);
            yield return new WaitForSeconds(0.15f);
            Assert.That(cyanReclosed.Fired, Is.False, "The box holds the beam for the whole turn.");
            Assert.That(LaserGateTestUtil.FirstCutIsBox(cyanGate), Is.True);
            yield return Move(Key.D, 2);
            Assert.That(magentaReclosed.Fired, Is.False, "The clone holds the plate until the player is out.");
            yield return TimedSwitchTestUtil.WaitForScene("Level_22", "Level_23");
        }
    }
}

using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 23 "Kimin Isi": the cyan beam runs along the one-lane corridor (-2..2, 0) and opens CyanDoor (2,2); the
    /// amber beam (3,-3)-(3,-2) sits in an open corner and opens AmberDoor (-2,3); the magenta plate (1,3) opens
    /// MagentaDoor (-1,3). Clone 1 holds the corridor beam (clones do not block), clone 2 the plate, the box the amber
    /// beam. A box in the corridor opens the cyan door but plugs the only way in.
    /// </summary>
    public class LevelTwentyThreeTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private GameObject box;
        private Collider cyanDoor;
        private Collider magentaDoor;
        private Collider amberDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyThree()
        {
            yield return SelectFromMenu(23);
            AssertCell(GameObject.FindWithTag("Player"), -3, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardWhoseJob()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchWhoseJob()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator BoxInTheCorridorBlocksTheWay()
        {
            yield return Load(false);
            yield return PlugTheCorridor(Step);
            AssertCell(player, -1, -1);
            LaserGateTestUtil.AssertBox(box, -1, 0);
            Assert.That(cyanDoor.enabled, Is.False, "The box in the beam opens the cyan door.");

            yield return Move(Key.W);
            AssertCell(player, -1, -1);
            LaserGateTestUtil.AssertBox(box, -1, 0);
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            yield return Move(Key.D);
            AssertCell(player, -1, -1);
            Assert.That(cyanDoor.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator TwoClonesOnBeamsLeaveThePlateEmpty()
        {
            yield return Load(false);
            yield return RecordCorridorHold();
            yield return Move(Key.D, 6);
            AssertCell(player, 3, -3);
            Assert.That(amberDoor.enabled, Is.False);
            yield return StartCloneTurn();

            yield return WalkTheCorridorToTheTopRow();
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 3);
            yield return Move(Key.A);
            AssertCell(player, 0, 3);
            Assert.That(magentaDoor.enabled, Is.True, "Nobody holds the plate.");
            Assert.That(amberDoor.enabled, Is.False, "Clone 2 holds the amber beam.");
            LaserGateTestUtil.AssertBox(box, 0, -2);
        }

        [UnityTest]
        public IEnumerator ForgettingTheBoxStopsAtTheAmberDoor()
        {
            yield return Load(false);
            yield return RecordCorridorHold();
            yield return RecordPlateHold();

            yield return WalkTheCorridorToTheTopRow();
            yield return Move(Key.A, 3);
            AssertCell(player, -1, 3);
            yield return Move(Key.A);
            AssertCell(player, -1, 3);
            Assert.That(amberDoor.enabled, Is.True, "The amber beam is whole, so its door is shut.");
            Assert.That(LaserGateTestUtil.IsCut(LaserGateTestUtil.Find("AmberEmitter")), Is.False);
        }

        /// <summary>Wrong attempt 1: the box pushed west, then north through the entry into the corridor beam.</summary>
        internal static IEnumerator PlugTheCorridor(System.Func<Key, int, IEnumerator> move)
        {
            yield return move(Key.D, 4);
            yield return move(Key.W, 1);
            yield return move(Key.A, 1);
            yield return move(Key.S, 1);
            yield return move(Key.A, 1);
            yield return move(Key.W, 2);
        }

        private IEnumerator Step(Key key, int count)
        {
            yield return Move(key, count);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_23");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
            AssertCell(player, -3, -3);
            LaserGateTestUtil.AssertBox(box, 0, -2);
        }

        private IEnumerator RecordCorridorHold()
        {
            yield return Move(Key.D, 2);
            yield return Move(Key.W, 3);
            AssertCell(player, -1, 0);
            yield return Move(Key.A);
            AssertCell(player, -2, 0);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        private IEnumerator RecordPlateHold()
        {
            GameObject clone1 = GameObject.Find("Clone_1");
            var cloneOnBeam = ConditionWatch.Start(() => At(clone1, -1, 0));
            var playerOff = ConditionWatch.Start(() => At(player, 2, 1));
            yield return Move(Key.D, 2);
            yield return Move(Key.W, 3);
            yield return Move(Key.D, 3);
            AssertCell(player, 2, 0);
            yield return Move(Key.W);
            AssertCell(player, 2, 1);
            Assert.That(cloneOnBeam.Fired, Is.True);
            float margin = playerOff.Time - cloneOnBeam.Time;
            Debug.Log("[LevelTwentyThreeTests] The player leaves the corridor beam " + margin.ToString("F2")
                + " s after clone 1 cut it.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.W, 2);
            AssertCell(player, 2, 3);
            yield return Move(Key.A);
            AssertCell(player, 1, 3);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        private IEnumerator WalkTheCorridorToTheTopRow()
        {
            yield return Move(Key.D, 2);
            yield return Move(Key.W, 3);
            AssertCell(player, -1, 0);
            yield return Move(Key.D, 3);
            yield return Move(Key.W, 3);
            AssertCell(player, 2, 3);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordCorridorHold();
            yield return RecordPlateHold();

            // Turn 3: the box into the amber beam, then the corridor, the cyan door and the top row.
            yield return Move(Key.W);
            yield return Move(Key.D, 2);
            AssertCell(player, -1, -2);
            yield return Move(Key.D, 3);
            AssertCell(player, 2, -2);
            LaserGateTestUtil.AssertBox(box, 3, -2);
            Assert.That(amberDoor.enabled, Is.False);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 2f);
            var anyReclosed = ConditionWatch.Start(() => amberDoor.enabled || cyanDoor.enabled);
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 2);
            AssertCell(player, -1, 0);
            yield return Move(Key.D, 3);
            yield return Move(Key.W, 3);
            AssertCell(player, 2, 3);
            Assert.That(cyanDoor.enabled, Is.False, "Clone 1 still holds the corridor beam.");
            Assert.That(magentaDoor.enabled, Is.False, "Clone 2 holds the plate.");
            yield return Move(Key.A, 5);
            Assert.That(anyReclosed.Fired, Is.False, "No holder lets go while the player crosses.");
            yield return TimedSwitchTestUtil.WaitForScene("Level_23", "Level_24");
        }
    }
}

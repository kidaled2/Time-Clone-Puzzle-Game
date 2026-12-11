using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 19 "Ote Yaka": circle pads A (-2,-1) on the mainland and B (0,1) on the island; the cyan plate (-3,3)
    /// is on the island, the cyan door (1,-2) and the exit (2,-1) on the mainland. Turn 1 crosses by pad and holds
    /// the plate; in turn 2 the clone holds it while the player walks through.
    /// </summary>
    public class LevelNineteenTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelNineteen()
        {
            yield return SelectFromMenu(19);
            AssertCell(GameObject.FindWithTag("Player"), 0, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardCloneHoldsTheIslandPlate()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchCloneHoldsTheIslandPlate()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator LeavingThePlateClosesTheDoor()
        {
            yield return Load(false);
            yield return RecordPlateRun();
            yield return Move(Key.D, 3);
            yield return Move(Key.S, 2);
            AssertCell(player, -2, -1);
            yield return Move(Key.D, 2);
            yield return Move(Key.S);
            AssertCell(player, 0, -2);
            yield return Move(Key.D);
            AssertCell(player, 0, -2);
            Assert.That(cyanDoor.enabled, Is.True, "Nobody holds the plate: the door is shut.");
        }

        [UnityTest]
        public IEnumerator WaitingOnTheArrivalPadStopsTheClone()
        {
            yield return Load(false);
            yield return Move(Key.W, 2);
            yield return Move(Key.A);
            yield return new WaitForSeconds(1.5f);
            yield return Move(Key.A);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 3);
            AssertCell(player, -3, 3);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            var blocked = ConditionWatch.Start(() => TeleporterTestUtil.CloneFlag(clone, "IsBlocked"));
            yield return Move(Key.W, 2);
            var onB = ConditionWatch.Start(() => At(player, 0, 1));
            yield return Move(Key.A, 2);
            yield return onB.WaitFired(1f, "The player reaches B.");
            yield return blocked.WaitFired(4f, "The clone's step onto A is refused.");
            float margin = blocked.Time - onB.Time;
            Debug.Log("[LevelNineteenTests] The player holds B " + margin.ToString("F2") + " s before the clone's pad step.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));

            yield return new WaitForSeconds(3f);
            AssertCell(clone, -1, -1);
            AssertCell(player, 0, 1);
            Assert.That(cyanDoor.enabled, Is.True, "The clone never reached the plate.");
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_19");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, 0, -3);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator RecordPlateRun()
        {
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 3);
            AssertCell(player, -3, 3);
            Assert.That(cyanDoor.enabled, Is.False, "The island plate opens the door.");
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordPlateRun();
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);

            yield return Move(Key.W);
            AssertCell(player, 0, -2);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 5f);
            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            yield return Move(Key.D);
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_19", "Level_20");
        }
    }
}

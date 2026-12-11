using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 20 "Kapiyi Tut": circle pads A (-3,-1) and B (-3,1); cyan plate Pc (-2,-1) beside A; one-use collapsing
    /// bridge K (-2,1); magenta plate Pm (-1,1); amber plate Pr (0,-1) behind the magenta door (1,-1); cyan door (1,1),
    /// amber door (3,1), exit (3,2). In turn 3 the player holds B so clone 1 is stopped on Pc, then holds Pm until
    /// clone 2 is through the magenta door.
    /// </summary>
    public class LevelTwentyTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private Collider cyanDoor;
        private Collider magentaDoor;
        private Collider amberDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwenty()
        {
            yield return SelectFromMenu(20);
            AssertCell(GameObject.FindWithTag("Player"), -3, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardHoldThePadAtTheRightTime()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchHoldThePadAtTheRightTime()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator DirectRouteNeverStepsOnThePlate()
        {
            yield return Load(false);
            yield return Move(Key.W, 2);
            AssertCell(player, -3, 1);
            yield return Move(Key.D, 2);
            AssertCell(player, -1, 1);
            yield return StartCloneTurn();
            yield return RecordAmberRun();

            GameObject clone1 = GameObject.Find("Clone_1");
            var cyanOpened = ConditionWatch.Start(() => !cyanDoor.enabled);
            var clone1OnPlate = ConditionWatch.Start(() => At(clone1, -2, -1));
            yield return Move(Key.W, 2);
            yield return new WaitForSeconds(2f);
            Assert.That(clone1OnPlate.Fired, Is.False, "Clone 1 never walks over the cyan plate.");
            Assert.That(cyanOpened.Fired, Is.False, "The cyan door stays shut in turn 3.");
        }

        [UnityTest]
        public IEnumerator RushingAcrossLetsTheCloneTeleport()
        {
            yield return Load(false);
            yield return RecordMagentaRun();
            yield return RecordAmberRun();

            GameObject clone1 = GameObject.Find("Clone_1");
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 2);
            AssertCell(player, -1, 1);
            yield return new WaitForSeconds(0.4f);
            AssertCell(clone1, -3, 1);
            Assert.That(cyanDoor.enabled, Is.True, "Clone 1 teleported off the cyan plate.");
        }

        [UnityTest]
        public IEnumerator LeavingTheMagentaPlateEarlyStrandsCloneTwo()
        {
            yield return Load(false);
            yield return RecordMagentaRun();
            yield return RecordAmberRun();

            GameObject clone2 = GameObject.Find("Clone_2");
            yield return HoldTheArrivalPad();
            yield return Move(Key.D, 2);
            yield return Move(Key.D, 2);
            AssertCell(player, 1, 1);
            var blocked = ConditionWatch.Start(() => TeleporterTestUtil.CloneFlag(clone2, "IsBlocked"));
            yield return blocked.WaitFired(3f, "Clone 2 meets the closed magenta door.");
            AssertCell(clone2, 2, -1);
            yield return Move(Key.D, 2);
            Assert.That(At(player, 2, 1), Is.True, "Player at " + player.transform.position + ", amber collider " + amberDoor.enabled);
            Assert.That(amberDoor.enabled, Is.True, "Nobody holds the amber plate.");
        }

        [UnityTest]
        public IEnumerator CollapsedBridgeStopsTheReturn()
        {
            yield return Load(false);
            yield return RecordMagentaRun(false);
            yield return new WaitForSeconds(0.2f);
            yield return Move(Key.A);
            AssertCell(player, -1, 1);
            MonoBehaviour tile = null;
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (b.GetType().Name == "CollapsingTile") tile = b;
            Assert.That(tile.GetType().GetProperty("State").GetValue(tile).ToString(), Is.EqualTo("Collapsed"));
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_20");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled && magentaDoor.enabled && amberDoor.enabled, Is.True);
        }

        private IEnumerator RecordMagentaRun(bool clone = true)
        {
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertCell(player, -2, -1);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return Move(Key.A);
            AssertCell(player, -3, 1);
            yield return Move(Key.D, 2);
            AssertCell(player, -1, 1);
            Assert.That(magentaDoor.enabled, Is.False);
            if (clone) yield return StartCloneTurn();
        }

        private IEnumerator RecordAmberRun()
        {
            yield return Move(Key.D, 6);
            yield return Move(Key.W, 2);
            yield return Move(Key.A);
            AssertCell(player, 2, -1);
            if (!magentaDoor.enabled)
            {
                yield return Move(Key.A, 2);
                AssertCell(player, 0, -1);
            }

            yield return StartCloneTurn();
        }

        /// <summary>Turn 3 opening: onto B at once and hold it until clone 1 is refused on Pc. Returns at once after.</summary>
        private float clone1BlockedTime;

        /// <summary>Turn 3 opening: onto B at once and hold it until clone 1 is refused on Pc.</summary>
        private IEnumerator HoldTheArrivalPad()
        {
            GameObject clone1 = GameObject.Find("Clone_1");
            var blocked = ConditionWatch.Start(() => TeleporterTestUtil.CloneFlag(clone1, "IsBlocked"));
            var onB = ConditionWatch.Start(() => At(player, -3, 1));
            yield return Move(Key.W, 2);
            AssertCell(player, -3, 1);
            yield return new WaitForSeconds(0.7f);
            yield return blocked.WaitFired(1f, "Clone 1's step onto A is refused.");
            float margin = blocked.Time - onB.Time;
            float after = Time.time - blocked.Time;
            Debug.Log("[LevelTwentyTests] The player holds B " + margin.ToString("F2") + " s before clone 1's pad step and leaves "
                + after.ToString("F2") + " s after it.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(after, Is.GreaterThanOrEqualTo(MinimumMargin));
            AssertCell(clone1, -2, -1);
            Assert.That(cyanDoor.enabled, Is.False, "Clone 1 holds the cyan plate.");
            clone1BlockedTime = blocked.Time;
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordMagentaRun();
            yield return RecordAmberRun();

            GameObject clone2 = GameObject.Find("Clone_2");
            var enters = ConditionWatch.Start(() => clone2.transform.position.z > -1.1f && clone2.transform.position.z < -0.9f
                && clone2.transform.position.x < 1.95f);
            var onPr = ConditionWatch.Start(() => At(clone2, 0, -1));
            yield return HoldTheArrivalPad();
            var magentaOpen = ConditionWatch.Start(() => !magentaDoor.enabled);
            yield return Move(Key.D, 2);
            AssertCell(player, -1, 1);
            yield return new WaitForSeconds(1.2f);
            yield return onPr.WaitFired(1f, "Clone 2 reaches the amber plate.");
            AssertCell(clone2, 0, -1);
            float leavePm = Time.time;
            Debug.Log("[LevelTwentyTests] Magenta door open " + (enters.Time - magentaOpen.Time).ToString("F2")
                + " s before clone 2 steps into it; the player leaves Pm " + (leavePm - enters.Time).ToString("F2")
                + " s after.");
            Assert.That(enters.Time - magentaOpen.Time, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(leavePm - enters.Time, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(clone1BlockedTime, Is.GreaterThan(0f));

            yield return Move(Key.D, 4);
            AssertCell(player, 3, 1);
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_20", "Level_21");
        }
    }
}

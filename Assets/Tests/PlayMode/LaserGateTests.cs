using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Laser gate rules on Level_22 (start (-3,-2), box (1,-2), cyan beam cells (2,-2) and (2,-1) between the emitter
    /// (2,-3) and the receiver (2,0), CyanDoor (-2,0)) and Level_23 (cyan corridor beam, amber corner beam).
    /// Anything in a beam cuts it and opens the door: the player, a clone or a box (a fallen box does not). The door
    /// closes as soon as the beam is whole, except over an occupant. The turn reset restores the gate.
    /// </summary>
    public class LaserGateTests : CampaignInputTestFixture
    {
        private GameObject player;
        private GameObject box;
        private MonoBehaviour cyanGate;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator PlayerOnBeamCutsIt()
        {
            yield return LoadLevelTwentyTwo();
            yield return WalkOntoTheBeam();
            Assert.That(LaserGateTestUtil.IsCut(cyanGate), Is.True);
            Assert.That(LaserGateTestUtil.FirstCutIndex(cyanGate), Is.EqualTo(LaserGateTestUtil.BeamIndex(cyanGate, 2, -1)));
            Assert.That(LaserGateTestUtil.FirstCutIsBox(cyanGate), Is.False);
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Cut"));
            Assert.That(cyanDoor.enabled, Is.False, "The cut beam opens the door.");
        }

        [UnityTest]
        public IEnumerator DoorClosesAtOnceWhenClear()
        {
            yield return LoadLevelTwentyTwo();
            yield return WalkOntoTheBeam();
            Assert.That(cyanDoor.enabled, Is.False);

            var arrived = ConditionWatch.Start(() => At(player, 1, -1));
            var closed = ConditionWatch.Start(() => cyanDoor.enabled && !LaserGateTestUtil.IsCut(cyanGate));
            yield return Move(Key.A);
            yield return closed.WaitFired(1f, "The door closes once the beam is whole.");
            Assert.That(arrived.Fired, Is.True);
            Assert.That(closed.Time, Is.LessThanOrEqualTo(arrived.Time),
                "The door is shut before the step off the beam even lands (no 0.15 s grace).");
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Intact"));
        }

        [UnityTest]
        public IEnumerator CloneCutsLikeThePlayer()
        {
            yield return LoadLevelTwentyTwo();
            yield return WalkOntoTheBeam();
            yield return StartCloneTurn();

            Assert.That(cyanDoor.enabled, Is.True, "The turn starts with a whole beam.");
            float turnStart = Time.time;
            var opened = ConditionWatch.Start(() => !cyanDoor.enabled);
            yield return opened.WaitFired(4f, "The clone's replayed step onto the beam opens the door.");
            Debug.Log("[LaserGateTests] The clone cut the beam " + (opened.Time - turnStart).ToString("F2") + " s into turn 2.");
            Assert.That(LaserGateTestUtil.ActorCutters(cyanGate), Is.EqualTo(1));

            var reclosed = ConditionWatch.Start(() => cyanDoor.enabled);
            float until = Time.time + 5f;
            while (Time.time < until) yield return null;
            Assert.That(reclosed.Fired, Is.False, "A clone that ends its replay on the beam holds it for the turn.");
            AssertCell(GameObject.Find("Clone_1"), 2, -1);
        }

        [UnityTest]
        public IEnumerator BoxCutsAndHoldsPermanently()
        {
            yield return LoadLevelTwentyTwo();
            yield return PushBoxIntoTheBeam();

            yield return Move(Key.W);
            yield return Move(Key.A, 3);
            AssertCell(player, -2, -1);
            var reclosed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return new WaitForSeconds(3f);
            Assert.That(reclosed.Fired, Is.False, "The box keeps the beam cut while the player walks away.");
            Assert.That(LaserGateTestUtil.FirstCutIsBox(cyanGate), Is.True);
            Assert.That(LaserGateTestUtil.FirstCutIndex(cyanGate), Is.EqualTo(LaserGateTestUtil.BeamIndex(cyanGate, 2, -2)));
        }

        [UnityTest]
        public IEnumerator SecondCutterKeepsItCut()
        {
            yield return LoadLevelTwentyTwo();
            yield return PushBoxIntoTheBeam();

            var reclosed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return Move(Key.W);
            AssertCell(player, 1, -1);
            yield return Move(Key.D);
            AssertCell(player, 2, -1);
            Assert.That(LaserGateTestUtil.ActorCutters(cyanGate), Is.EqualTo(1));
            yield return Move(Key.A);
            AssertCell(player, 1, -1);
            yield return new WaitForSeconds(0.3f);
            Assert.That(reclosed.Fired, Is.False, "The box holds the beam when the player steps off it.");
            Assert.That(LaserGateTestUtil.ActorCutters(cyanGate), Is.EqualTo(0));
            Assert.That(LaserGateTestUtil.FirstCutIndex(cyanGate), Is.EqualTo(LaserGateTestUtil.BeamIndex(cyanGate, 2, -2)));
        }

        [UnityTest]
        public IEnumerator FallenBoxStopsCutting()
        {
            yield return LoadLevelTwentyTwo();
            yield return PushBoxIntoTheBeam();
            yield return new WaitForSeconds(0.2f);

            Component pushable = box.GetComponent("PushableBox");
            pushable.GetType().GetMethod("DropBoxesAt").Invoke(null, new object[] { 2, -2, 1.2f });
            Assert.That((bool)pushable.GetType().GetProperty("HasFallen").GetValue(pushable), Is.True);
            var closed = ConditionWatch.Start(() => cyanDoor.enabled && !LaserGateTestUtil.IsCut(cyanGate));
            yield return closed.WaitFired(1f, "A fallen box no longer cuts the beam.");
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Intact"));
        }

        [UnityTest]
        public IEnumerator DoorWaitsForOccupant()
        {
            yield return LoadLevelTwentyTwo();
            yield return WalkOntoTheBeam();
            yield return new WaitForSeconds(2.5f);
            yield return Move(Key.A);
            AssertCell(player, 1, -1);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            yield return Move(Key.W);
            yield return Move(Key.D);
            AssertCell(player, -2, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.W);
            AssertCell(player, -2, 0);

            var whole = ConditionWatch.Start(() => !LaserGateTestUtil.IsCut(cyanGate));
            yield return whole.WaitFired(6f, "The clone steps off the beam.");
            yield return null;
            AssertCell(player, -2, 0);
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Holding"));
            Assert.That(cyanDoor.enabled, Is.False, "Nobody is crushed: the door waits for its cell to clear.");
            yield return new WaitForSeconds(1f);
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Holding"));
            Assert.That(cyanDoor.enabled, Is.False);

            float press = Time.time;
            var closed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return Move(Key.W);
            AssertCell(player, -2, 1);
            yield return closed.WaitFired(1f, "The door closes once its cell is clear.");
            Assert.That(closed.Time - press, Is.GreaterThanOrEqualTo(0.14f),
                "The door keeps the 0.15 s clearance after the occupant's leaving step.");
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Intact"));
            Assert.That(clone, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator TurnResetClearsTheGate()
        {
            yield return LoadLevelTwentyTwo();
            yield return PushBoxIntoTheBeam();
            Assert.That(LaserGateTestUtil.IsCut(cyanGate), Is.True);

            var reset = ConditionWatch.Start(() => LaserGateTestUtil.BoxAt(box, 1, -2)
                && !LaserGateTestUtil.IsCut(cyanGate) && cyanDoor.enabled);
            var reopened = ConditionWatch.Start(() => reset.Fired && !cyanDoor.enabled);
            yield return StartCloneTurn();
            yield return reset.WaitFired(1f, "The turn starts with the box home, a whole beam and a closed door.");
            yield return reopened.WaitFired(3f, "The clone's replayed push puts the box back in the beam.");
            Debug.Log("[LaserGateTests] The clone's push reopened the door " + (reopened.Time - reset.Time).ToString("F2")
                + " s after the reset.");
            LaserGateTestUtil.AssertBox(box, 2, -2);
        }

        [UnityTest]
        public IEnumerator BeamAndBlockedPushAreIndependent()
        {
            yield return SceneManager.LoadSceneAsync("Level_23");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            MonoBehaviour cyan = LaserGateTestUtil.Find("CyanEmitter");
            MonoBehaviour amber = LaserGateTestUtil.Find("AmberEmitter");
            Collider cyanCollider = GameObject.Find("CyanDoor").GetComponent<Collider>();
            Collider amberCollider = GameObject.Find("AmberDoor").GetComponent<Collider>();

            yield return LevelTwentyThreeTests.PlugTheCorridor(Step);
            AssertCell(player, -1, -1);
            LaserGateTestUtil.AssertBox(box, -1, 0);
            int recorded = TeleporterTestUtil.CurrentRecording(player).Count;

            yield return Move(Key.W);
            AssertCell(player, -1, -1);
            LaserGateTestUtil.AssertBox(box, -1, 0);
            Assert.That(TeleporterTestUtil.CurrentRecording(player).Count, Is.EqualTo(recorded), "The refused push is not recorded.");
            Assert.That(LaserGateTestUtil.IsCut(cyan), Is.True);
            Assert.That(LaserGateTestUtil.FirstCutIsBox(cyan), Is.True);
            Assert.That(cyanCollider.enabled, Is.False, "The box in the corridor opens the cyan door.");
            Assert.That(LaserGateTestUtil.IsCut(amber), Is.False);
            Assert.That(amberCollider.enabled, Is.True, "The amber beam is untouched.");
        }

        private IEnumerator Step(Key key, int count)
        {
            yield return Move(key, count);
        }

        private IEnumerator LoadLevelTwentyTwo()
        {
            yield return SceneManager.LoadSceneAsync("Level_22");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            cyanGate = LaserGateTestUtil.Find("CyanEmitter");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, -3, -2);
            LaserGateTestUtil.AssertBox(box, 1, -2);
            Assert.That(LaserGateTestUtil.State(cyanGate), Is.EqualTo("Intact"));
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator WalkOntoTheBeam()
        {
            yield return Move(Key.W);
            yield return Move(Key.D, 5);
            AssertCell(player, 2, -1);
        }

        private IEnumerator PushBoxIntoTheBeam()
        {
            yield return Move(Key.D, 3);
            AssertCell(player, 0, -2);
            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            LaserGateTestUtil.AssertBox(box, 2, -2);
            Assert.That(cyanDoor.enabled, Is.False, "The box in the beam opens the door.");
        }
    }
}

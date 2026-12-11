using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Teleporter pad rules on Level_19 (circle pads A (-2,-1) and B (0,1), cyan plate (-3,3), cyan door (1,-2)) and
    /// Level_21 (pads A (1,0) and B (0,2) under the walkway gap, box (1,-1)). A step onto a pad ends on the twin and the
    /// recording keeps the pad cell; a busy twin refuses the step for the player and the clone; a box pushed onto a pad
    /// lands on a free twin and is then locked; arrival does not teleport back; the turn reset clears occupancy.
    /// </summary>
    public class TeleporterTests : CampaignInputTestFixture
    {
        private GameObject player;
        private MonoBehaviour padA;
        private MonoBehaviour padB;

        [UnityTest]
        public IEnumerator PlayerTeleportsAndRecordsThePadCell()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            Assert.That(TeleporterTestUtil.State(padB), Is.EqualTo("Occupied"));
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Closed"));
            Assert.That(TeleporterTestUtil.Occupants(padB), Is.EqualTo(1));

            yield return StartCloneTurn();
            var frames = TeleporterTestUtil.RecordedPositions(0);
            Assert.That(frames.Count, Is.EqualTo(4));
            Assert.That(Mathf.RoundToInt(frames[3].x), Is.EqualTo(-2), "The recording keeps pad A, not the twin.");
            Assert.That(Mathf.RoundToInt(frames[3].z), Is.EqualTo(-1));
        }

        [UnityTest]
        public IEnumerator NoReTeleportOnArrival()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            yield return new WaitForSeconds(1f);
            AssertCell(player, 0, 1);
            yield return Move(Key.W);
            AssertCell(player, 0, 2);
            yield return Move(Key.S);
            AssertCell(player, -2, -1);
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Occupied"));
            Assert.That(TeleporterTestUtil.State(padB), Is.EqualTo("Closed"));
        }

        [UnityTest]
        public IEnumerator CloneTeleportsLikeThePlayer()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 3);
            AssertCell(player, -3, 3);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            var onB = ConditionWatch.Start(() => At(clone, 0, 1));
            var midway = ConditionWatch.Start(() => clone.transform.position.z > -0.6f && clone.transform.position.z < 0.6f);
            yield return onB.WaitFired(3f, "Clone 1 teleports to pad B.");
            var onPlate = ConditionWatch.Start(() => At(clone, -3, 3));
            yield return onPlate.WaitFired(3f, "Clone 1 walks on from B to the island plate.");
            Assert.That(midway.Fired, Is.False, "The clone never crosses the hole row: it is placed on B.");
        }

        [UnityTest]
        public IEnumerator PlayerStepBlockedWhenTwinOccupied()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            yield return Move(Key.W, 2);
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            yield return new WaitForSeconds(1f);
            AssertCell(clone, 0, 1);
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Closed"));
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            Assert.That(TeleporterTestUtil.CurrentRecording(player).Count, Is.EqualTo(3), "A refused step is not recorded.");
        }

        [UnityTest]
        public IEnumerator CloneStepBlockedWhenTwinOccupied()
        {
            yield return Load("Level_19", 0, -3);
            Collider door = GameObject.Find("CyanDoor").GetComponent<Collider>();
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
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            yield return blocked.WaitFired(4f, "Clone 1's step onto A is refused while the player holds B.");
            AssertCell(clone, -1, -1);

            float deadline = Time.time + 6f;
            while (!TeleporterTestUtil.CloneFlag(clone, "IsFinished") && Time.time < deadline) yield return null;
            Assert.That(TeleporterTestUtil.CloneFlag(clone, "IsFinished"), Is.True);
            AssertCell(clone, -1, -1);
            Assert.That(door.enabled, Is.True, "Nobody reached the plate.");

            yield return Move(Key.W);
            AssertCell(player, 0, 2);
            yield return new WaitForSeconds(0.5f);
            AssertCell(clone, -1, -1);
        }

        [UnityTest]
        public IEnumerator BoxTeleportsToAFreeTwin()
        {
            yield return Load("Level_21", 0, -3);
            GameObject box = GameObject.Find("Box");
            yield return PushBoxThroughThePads(box);
        }

        [UnityTest]
        public IEnumerator BoxPushRefusedWhenTwinOccupied()
        {
            yield return Load("Level_21", 0, -3);
            GameObject box = GameObject.Find("Box");
            yield return Move(Key.D, 2);
            yield return Move(Key.W, 3);
            yield return Move(Key.A);
            AssertCell(player, 0, 2);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            yield return new WaitForSeconds(2f);
            AssertCell(clone, 0, 2);
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertCell(player, 1, -2);
            Vector3 logical = TeleporterTestUtil.BoxLogical(box);
            Assert.That(Mathf.RoundToInt(logical.x), Is.EqualTo(1));
            Assert.That(Mathf.RoundToInt(logical.z), Is.EqualTo(-1));
            Assert.That(At(box, 1, -1), Is.True);
            Assert.That(TeleporterTestUtil.CurrentRecording(player).Count, Is.EqualTo(2), "The refused push is not recorded.");
        }

        [UnityTest]
        public IEnumerator BoxOnPadLocksItAndBlocksActors()
        {
            yield return Load("Level_21", 0, -3);
            GameObject box = GameObject.Find("Box");
            yield return PushBoxThroughThePads(box);
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 2, 0);
            yield return Move(Key.A);
            AssertCell(player, 2, 0);
            Assert.That(TeleporterTestUtil.Occupants(padB), Is.EqualTo(0));
            Assert.That(At(box, 0, 2), Is.True, "The box stays locked on B.");
        }

        [UnityTest]
        public IEnumerator DropOntoAPadTeleports()
        {
            yield return Load("Level_21", 0, -3);
            yield return Move(Key.D, 3);
            AssertCell(player, 3, -3);
            yield return StartCloneTurn();

            yield return Move(Key.A, 3);
            yield return Move(Key.W, 5);
            AssertCell(player, -3, 2);
            Assert.That(player.transform.position.y, Is.GreaterThan(1.4f), "On the upper walkway.");
            yield return Move(Key.D, 2);
            AssertCell(player, -1, 2);
            yield return Move(Key.D);
            AssertCell(player, 1, 0);
            Assert.That(player.transform.position.y, Is.LessThan(0.7f), "The drop onto B is a ground step: it teleports to A.");
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Occupied"));
        }

        [UnityTest]
        public IEnumerator TurnResetClearsOccupancy()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 1);
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Ready"));
            Assert.That(TeleporterTestUtil.State(padB), Is.EqualTo("Ready"));
            Assert.That(TeleporterTestUtil.Occupants(padA), Is.EqualTo(0));
            Assert.That(TeleporterTestUtil.Occupants(padB), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator TeleportClearsTheTrail()
        {
            yield return Load("Level_19", 0, -3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A);
            AssertCell(player, -1, -1);
            yield return new WaitForSeconds(0.6f);

            IList points = TeleporterTestUtil.TrailPoints(player);
            var arrived = ConditionWatch.Start(() => At(player, 0, 1));
            yield return Move(Key.A);
            float end = Time.time + 0.4f;
            bool streak = false;
            int pointsOnArrival = -1;
            while (Time.time < end)
            {
                foreach (object p in points)
                {
                    float z = ((Vector3)p).z;
                    if (z > -0.6f && z < 0.6f) streak = true;
                }

                if (arrived.Fired && pointsOnArrival < 0) pointsOnArrival = points.Count;
                yield return null;
            }

            AssertCell(player, 0, 1);
            Assert.That(streak, Is.False, "No trail point between A and B.");
            Assert.That(pointsOnArrival, Is.InRange(0, 1), "The trail is cleared at the teleport.");
        }

        private IEnumerator PushBoxThroughThePads(GameObject box)
        {
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertCell(player, 1, -1);
            Vector3 logical = TeleporterTestUtil.BoxLogical(box);
            Assert.That(Mathf.RoundToInt(logical.x), Is.EqualTo(0));
            Assert.That(Mathf.RoundToInt(logical.z), Is.EqualTo(2));
            yield return new WaitForSeconds(0.3f);
            Assert.That(At(box, 0, 2), Is.True, "The box is placed on B after its slide onto A.");
            Assert.That(TeleporterTestUtil.State(padB), Is.EqualTo("Occupied"));
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Closed"));
        }

        private IEnumerator Load(string scene, int x, int z)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            padA = TeleporterTestUtil.Pad("PadCircle_A");
            padB = TeleporterTestUtil.Pad("PadCircle_B");
            AssertCell(player, x, z);
            Assert.That(TeleporterTestUtil.State(padA), Is.EqualTo("Ready"));
            Assert.That(TeleporterTestUtil.State(padB), Is.EqualTo("Ready"));
        }
    }
}

using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 21 "Kargo": circle pads A (1,0) and B (0,2), B on the ground under the walkway gap; box (1,-1); the
    /// magenta plate Pm (0,1) shares the pocket with B and opens the upper magenta door (2,2); the cyan plate (3,-3)
    /// opens the ramp door (-3,0). Passenger first (clone 1 through the pads to Pm), then cargo (the box to B as a
    /// bridge) once clone 1 has left B.
    /// </summary>
    public class LevelTwentyOneTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private GameObject box;
        private MonoBehaviour padB;
        private Collider cyanDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyOne()
        {
            yield return SelectFromMenu(21);
            AssertCell(GameObject.FindWithTag("Player"), 0, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardPassengerThenCargo()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchPassengerThenCargo()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator BoxFirstBlocksYourOwnTeleport()
        {
            yield return Load(false);
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertBox(0, 2);
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 2, 0);
            yield return Move(Key.A);
            AssertCell(player, 2, 0);
            Assert.That(magentaDoor.enabled, Is.True, "Nobody can reach the magenta plate.");
        }

        [UnityTest]
        public IEnumerator PushingTooEarlyStrandsCloneOne()
        {
            yield return Load(false);
            yield return RecordPassenger();
            yield return RecordCyanHold();

            GameObject clone1 = GameObject.Find("Clone_1");
            var pushed = ConditionWatch.Start(() => Mathf.RoundToInt(TeleporterTestUtil.BoxLogical(box).z) == 2);
            var blocked = ConditionWatch.Start(() => TeleporterTestUtil.CloneFlag(clone1, "IsBlocked"));
            yield return Move(Key.D);
            yield return Move(Key.W, 2);
            AssertBox(0, 2);
            yield return new WaitForSeconds(2f);
            Assert.That(blocked.Fired, Is.True, "Clone 1's step onto A is refused.");
            float margin = blocked.Time - pushed.Time;
            Debug.Log("[LevelTwentyOneTests] The early box lands on B " + margin.ToString("F2") + " s before clone 1's pad step.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            AssertCell(clone1, 2, 0);
            Assert.That(magentaDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator WalkwayWithoutBoxDropsOntoThePad()
        {
            yield return Load(false);
            yield return Move(Key.D, 3);
            AssertCell(player, 3, -3);
            yield return StartCloneTurn();
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 5);
            AssertCell(player, -3, 2);
            yield return Move(Key.D, 3);
            AssertCell(player, 1, 0);
            Assert.That(player.transform.position.y, Is.LessThan(0.7f));
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_21");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            padB = TeleporterTestUtil.Pad("PadCircle_B");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, 0, -3);
            AssertBox(1, -1);
        }

        private void AssertBox(int x, int z)
        {
            Vector3 logical = TeleporterTestUtil.BoxLogical(box);
            Assert.That(Mathf.RoundToInt(logical.x) == x && Mathf.RoundToInt(logical.z) == z, Is.True,
                "Box should be at (" + x + "," + z + ") but is at " + logical + ".");
        }

        private IEnumerator RecordPassenger()
        {
            yield return Move(Key.D, 2);
            yield return Move(Key.W, 3);
            AssertCell(player, 2, 0);
            yield return Move(Key.A);
            AssertCell(player, 0, 2);
            yield return Move(Key.S);
            AssertCell(player, 0, 1);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        private IEnumerator RecordCyanHold()
        {
            yield return Move(Key.D, 3);
            AssertCell(player, 3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordPassenger();
            yield return RecordCyanHold();

            GameObject clone1 = GameObject.Find("Clone_1");
            var bFree = ConditionWatch.Start(() => At(clone1, 0, 1));
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 1, -2);
            yield return new WaitForSeconds(1.6f);
            AssertCell(clone1, 0, 1);
            float push = Time.time;
            yield return Move(Key.W);
            AssertCell(player, 1, -1);
            AssertBox(0, 2);
            // Clone 1 leaves B when its step to Pm is accepted, one step duration before it stands on Pm.
            float margin = push - (bFree.Time - 0.125f);
            Debug.Log("[LevelTwentyOneTests] The box is pushed " + margin.ToString("F2") + " s after clone 1 left B.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));

            yield return Move(Key.A, 4);
            yield return Move(Key.W, 3);
            AssertCell(player, -3, 2);
            yield return Move(Key.D, 2);
            yield return Move(Key.D);
            AssertCell(player, 0, 2);
            Assert.That(player.transform.position.y, Is.GreaterThanOrEqualTo(1.2f), "On the box, not teleported.");
            Assert.That(TeleporterTestUtil.Occupants(padB), Is.EqualTo(0));
            yield return Move(Key.D, 3);
            yield return TimedSwitchTestUtil.WaitForScene("Level_21", "Level_22");
        }
    }
}

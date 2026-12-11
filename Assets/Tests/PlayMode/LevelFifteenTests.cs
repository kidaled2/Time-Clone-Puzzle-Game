using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelFifteenTests : CampaignInputTestFixture
    {
        private GameObject player;
        private GameObject box;
        private MonoBehaviour tile;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelFifteen()
        {
            yield return SelectFromMenu(15);
            AssertCell(GameObject.FindWithTag("Player"), 0, -3);
            AssertCell(GameObject.Find("Box"), 0, -1);
        }

        [UnityTest]
        public IEnumerator KeyboardPushThroughTheWindow()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchPushThroughTheWindow()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PushingTheBoxEarlyLetsTheCloneShoveIt()
        {
            yield return Load(false);
            yield return RecordPlateRun();

            // The old habit: shove the box straight away. The third push hits the closed door.
            yield return Move(Key.W, 3);
            AssertCell(box, 0, 0);
            AssertCell(player, 0, -1);

            // The clone steps onto X with the box in its path and pushes it onto the plate; the edge wall stops
            // the next push, so the clone waits on X and the plate stays empty.
            yield return new WaitForSeconds(4f);
            AssertCell(GameObject.Find("Clone_1"), 0, 0);
            AssertCell(box, 1, 0);
            Assert.That(BoxFallen(), Is.False);
            Assert.That(cyanDoor.enabled, Is.True, "A box does not press the plate, so the door stays shut.");
        }

        [UnityTest]
        public IEnumerator ACrackedTileDropsTheBox()
        {
            yield return Load(false);
            yield return RecordPlateRun();

            yield return Move(Key.W);
            yield return WaitForCloneOnPlate();
            yield return Move(Key.W);
            AssertCell(box, 0, 0);
            Assert.That(TileState(), Is.EqualTo("Cracked"));

            // Parking the box on the cracked tile does not hold it up.
            yield return new WaitForSeconds(1.2f);
            Assert.That(TileState(), Is.EqualTo("Collapsed"));
            Assert.That(BoxFallen(), Is.True, "The box falls with the tile.");
            yield return Move(Key.W);
            AssertCell(player, 0, -1);
        }

        [UnityTest]
        public IEnumerator PushingAfterTheTileFallsIsRefused()
        {
            yield return Load(false);
            yield return RecordPlateRun();

            yield return Move(Key.W);
            yield return new WaitForSeconds(4f);
            Assert.That(TileState(), Is.EqualTo("Collapsed"));
            Assert.That(cyanDoor.enabled, Is.False, "The clone holds the door open, but too late.");

            yield return Move(Key.W);
            AssertCell(box, 0, -1);
            AssertCell(player, 0, -2);
            Assert.That(BoxFallen(), Is.False);
        }

        [UnityTest]
        public IEnumerator RecordingTheBoxFirstNeverReachesThePlate()
        {
            yield return Load(false);
            yield return Move(Key.W, 2);
            yield return Move(Key.S, 2);
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 3);
            yield return Move(Key.D, 4);
            AssertCell(player, 0, 0);
            AssertCell(box, 1, 0);
            Assert.That(cyanDoor.enabled, Is.True, "The edge wall keeps the box on the plate cell; the player cannot.");
        }

        [UnityTest]
        public IEnumerator FollowingTheCloneWithoutTheBoxLeavesTheBridgeEmpty()
        {
            yield return Load(false);
            yield return RecordPlateRun();

            // The L13/L14 habit: follow the clone across X and through the door, leaving the box behind.
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 3);
            yield return Move(Key.D, 3);
            AssertCell(player, 0, 0);
            yield return WaitUntilOpen(3f);
            yield return Move(Key.W, 3);
            AssertCell(player, 0, 3);

            // The gap is empty: the upper exit cannot be reached from the ground.
            yield return Move(Key.A);
            AssertCell(player, 0, 3);

            // Nor through the ramp and the upper floor: stepping west off it lands in the empty gap.
            yield return Move(Key.S);
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 1, 3);
            yield return Move(Key.A, 2);
            yield return new WaitForSeconds(0.5f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_15"));
            Assert.That(At(player, -1, 3), Is.False, "The exit needs the box as a bridge.");
            AssertCell(box, 0, -1);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_15");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            tile = GameObject.Find("CollapsingTile_0_0").GetComponents<MonoBehaviour>()
                .First(b => b.GetType().Name == "CollapsingTile");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, 0, -3);
            AssertCell(box, 0, -1);
            Assert.That(TileState(), Is.EqualTo("Intact"));
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator RecordPlateRun()
        {
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 3);
            yield return Move(Key.D, 4);
            AssertCell(player, 1, 0);
            Assert.That(cyanDoor.enabled, Is.False, "The plate opens the door.");
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);
            AssertCell(box, 0, -1);
            Assert.That(TileState(), Is.EqualTo("Intact"));
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordPlateRun();

            yield return Move(Key.W);
            AssertCell(player, 0, -2);
            yield return WaitForCloneOnPlate();
            Assert.That(cyanDoor.enabled, Is.False);

            // The window: the clone has crossed X and the door is open, so push the box across before X falls.
            yield return Move(Key.W);
            AssertCell(box, 0, 0);
            yield return Move(Key.W);
            AssertCell(box, 0, 1);
            AssertCell(player, 0, 0);

            // Bridge: push it into the gap on the upper path, then climb the ramp and walk over it.
            yield return Move(Key.W, 2);
            AssertCell(box, 0, 3);
            AssertCell(player, 0, 2);
            Assert.That(BoxFallen(), Is.False);
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 1, 3);
            yield return Move(Key.A, 2);

            float deadline = Time.realtimeSinceStartup + 4f;
            while (SceneManager.GetActiveScene().name == "Level_15" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_16"));
        }

        private string TileState()
        {
            return tile.GetType().GetProperty("State").GetValue(tile).ToString();
        }

        private bool BoxFallen()
        {
            MonoBehaviour component = box.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "PushableBox");
            return (bool)component.GetType().GetProperty("HasFallen").GetValue(component);
        }

        private static IEnumerator WaitForCloneOnPlate()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!At(GameObject.Find("Clone_1"), 1, 0) && Time.realtimeSinceStartup < deadline)
                yield return null;
            AssertCell(GameObject.Find("Clone_1"), 1, 0);
        }

        private IEnumerator WaitUntilOpen(float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (cyanDoor.enabled && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(cyanDoor.enabled, Is.False, "The clone reaches the plate and opens the door.");
        }
    }
}

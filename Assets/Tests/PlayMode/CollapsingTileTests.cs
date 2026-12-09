using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>Collapsing tile rules, exercised on Level 13's three-tile path (0,-1), (0,0), (0,1).</summary>
    public class CollapsingTileTests : CampaignInputTestFixture
    {
        private GameObject player;

        [UnityTest]
        public IEnumerator PlayerLeavingTileCollapsesAfterGraceAndBlocksTheStepBack()
        {
            yield return Load();
            yield return Move(Key.W, 3);
            AssertCell(player, 0, 0);
            Assert.That(State(0, -1), Is.EqualTo("Cracked"));

            // (0,-1) was left about one step ago: still standing before the 1 s grace runs out.
            yield return new WaitForSeconds(0.5f);
            Assert.That(State(0, -1), Is.EqualTo("Cracked"), "The tile waits for its grace period.");
            yield return new WaitForSeconds(0.8f);
            Assert.That(State(0, -1), Is.EqualTo("Collapsed"));
            Assert.That(Blocker(0, -1).enabled, Is.True, "A collapsed tile opens its Wall blocker.");

            yield return Move(Key.S);
            AssertCell(player, 0, 0);
        }

        [UnityTest]
        public IEnumerator OccupiedTileDoesNotFall()
        {
            yield return Load();
            yield return Move(Key.W, 2);
            AssertCell(player, 0, -1);
            yield return new WaitForSeconds(3f);
            Assert.That(State(0, -1), Is.EqualTo("Cracked"));
            Assert.That(Blocker(0, -1).enabled, Is.False);
            Assert.That(State(0, 0), Is.EqualTo("Intact"), "Tiles nobody stepped on stay intact.");
        }

        [UnityTest]
        public IEnumerator BlockedStepIsNotRecordedSoTheCloneEndsOnTheTile()
        {
            yield return Load();
            yield return Move(Key.W, 3);
            yield return new WaitForSeconds(1.3f);
            Assert.That(State(0, -1), Is.EqualTo("Collapsed"));
            yield return Move(Key.S);
            AssertCell(player, 0, 0);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            yield return new WaitForSeconds(1.5f);
            AssertCell(clone, 0, 0);
            Assert.That(CloneBool(clone, "IsBlocked"), Is.False, "The refused step was never recorded.");
            Assert.That(CloneBool(clone, "IsFinished"), Is.True);
        }

        [UnityTest]
        public IEnumerator CloneReplayCollapsesTheTileBehindIt()
        {
            yield return Load();
            yield return Move(Key.W, 6);
            yield return Move(Key.D, 3);
            yield return Move(Key.S, 4);
            AssertCell(player, 3, -1);
            yield return StartCloneTurn();

            // The player stays at the start while the clone crosses; its path falls behind it.
            yield return new WaitForSeconds(2.2f);
            Assert.That(State(0, -1), Is.EqualTo("Collapsed"));
            Assert.That(State(0, 0), Is.EqualTo("Collapsed"));
            yield return Move(Key.W, 2);
            AssertCell(player, 0, -2);
        }

        [UnityTest]
        public IEnumerator CloneBlockedByHoleWaitsAtTheEdge()
        {
            yield return Load();
            // A slow recording: the clone hesitates three seconds before entering the path.
            yield return Move(Key.W);
            yield return new WaitForSeconds(3f);
            yield return Move(Key.W, 5);
            yield return Move(Key.D, 3);
            yield return Move(Key.S, 4);
            AssertCell(player, 3, -1);
            yield return StartCloneTurn();

            // The player runs ahead, so the path collapses before the clone arrives.
            yield return Move(Key.W, 6);
            AssertCell(player, 0, 3);
            GameObject clone = GameObject.Find("Clone_1");
            Component plate = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "PressurePlate");
            Collider door = GameObject.Find("ExitGate").GetComponent<Collider>();

            // The recording still runs (its last step is ~6 s into the turn), so the clone shows the blocked state.
            float checkBlockedAt = Time.time + 3f;
            bool sawBlocked = false;
            float end = Time.time + 6f;
            while (Time.time < end)
            {
                Assert.That(clone.transform.position.z, Is.LessThan(-1.5f),
                    "A clone never steps into or across a collapsed tile.");
                if (!sawBlocked && Time.time >= checkBlockedAt)
                {
                    sawBlocked = true;
                    Assert.That(CloneBool(clone, "IsBlocked"), Is.True, "The clone waits at the hole's edge.");
                }

                yield return null;
            }

            AssertCell(clone, 0, -2);
            Assert.That((bool)plate.GetType().GetProperty("IsActivated").GetValue(plate), Is.False);
            Assert.That(door.enabled, Is.True, "The door stays closed.");
        }

        [UnityTest]
        public IEnumerator BoxOnCrackedTileHoldsItAndDoesNotCrackIntactTiles()
        {
            yield return Load();
            GameObject idleBox = CreateBox(new Vector3(0f, 0.5f, 1f));
            yield return Move(Key.W, 3);
            AssertCell(player, 0, 0);
            GameObject holdingBox = CreateBox(new Vector3(0f, 0.5f, -1f));

            yield return new WaitForSeconds(1.6f);
            Assert.That(State(0, -1), Is.EqualTo("Cracked"), "A box on a cracked tile keeps it up.");
            Assert.That(State(0, 1), Is.EqualTo("Intact"), "A box does not crack a tile.");

            holdingBox.transform.position = new Vector3(-3f, 0.5f, -3f);
            yield return new WaitForSeconds(0.6f);
            Assert.That(State(0, -1), Is.EqualTo("Cracked"), "The countdown restarts when the box leaves.");
            yield return new WaitForSeconds(0.7f);
            Assert.That(State(0, -1), Is.EqualTo("Collapsed"));
            Object.Destroy(idleBox);
            Object.Destroy(holdingBox);
        }

        [UnityTest]
        public IEnumerator TurnResetRestoresEveryTile()
        {
            yield return Load();
            yield return Move(Key.W, 6);
            yield return new WaitForSeconds(1.3f);
            Assert.That(State(0, -1), Is.EqualTo("Collapsed"));
            Assert.That(State(0, 0), Is.EqualTo("Collapsed"));
            Assert.That(State(0, 1), Is.EqualTo("Collapsed"));

            yield return StartCloneTurn();
            foreach (int z in new[] { -1, 0, 1 })
            {
                Assert.That(State(0, z), Is.Not.EqualTo("Collapsed"), $"(0,{z}) is restored at turn start.");
                Assert.That(Blocker(0, z).enabled, Is.False);
            }

            Assert.That(State(0, 1), Is.EqualTo("Intact"));
        }

        private IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Level_13");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            AssertCell(player, 0, -3);
        }

        private static MonoBehaviour Tile(int x, int z)
        {
            GameObject go = GameObject.Find($"CollapsingTile_{x}_{z}");
            Assert.That(go, Is.Not.Null, $"Expected a collapsing tile at ({x},{z}).");
            return go.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "CollapsingTile");
        }

        private static string State(int x, int z)
        {
            MonoBehaviour tile = Tile(x, z);
            return tile.GetType().GetProperty("State").GetValue(tile).ToString();
        }

        private static Collider Blocker(int x, int z)
        {
            return Tile(x, z).transform.Find("HoleBlocker").GetComponent<Collider>();
        }

        private static bool CloneBool(GameObject clone, string property)
        {
            Assert.That(clone, Is.Not.Null);
            MonoBehaviour controller = clone.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "CloneController");
            return (bool)controller.GetType().GetProperty(property).GetValue(controller);
        }

        private static GameObject CreateBox(Vector3 position)
        {
            var box = new GameObject("TestBox");
            box.layer = LayerMask.NameToLayer("Wall");
            box.transform.position = position;
            box.AddComponent<BoxCollider>();
            System.Type boxType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("PushableBox")).First(t => t != null);
            box.AddComponent(boxType);
            Physics.SyncTransforms();
            return box;
        }
    }
}

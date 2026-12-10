using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelThirteenTests : CampaignInputTestFixture
    {
        private GameObject player;
        private Collider exitGate;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelThirteen()
        {
            yield return SelectFromMenu(13);
            AssertCell(GameObject.FindWithTag("Player"), 0, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardFollowTheCloneAcrossTheCollapsingPath()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchFollowTheCloneAcrossTheCollapsingPath()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator WaitingForTheDoorLosesThePath()
        {
            yield return Load(false);
            yield return RecordPlateRun();

            // The habit from earlier levels: wait until the door opens, then go.
            float deadline = Time.realtimeSinceStartup + 6f;
            while (exitGate.enabled && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(exitGate.enabled, Is.False, "The clone reaches the plate and opens the door.");

            yield return Move(Key.W, 2);
            AssertCell(player, 0, -2);
            yield return Move(Key.W, 4);
            AssertCell(player, 0, -2);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_13");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            exitGate = GameObject.Find("ExitGate").GetComponent<Collider>();
            AssertCell(player, 0, -3);
            Assert.That(exitGate.enabled, Is.True);
        }

        private IEnumerator RecordPlateRun()
        {
            yield return Move(Key.W, 6);
            yield return Move(Key.D, 3);
            yield return Move(Key.S, 4);
            AssertCell(player, 3, -1);
            Assert.That(exitGate.enabled, Is.False, "The plate opens the exit door.");
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordPlateRun();

            // Follow the clone straight away, before the tiles behind it fall.
            yield return new WaitForSeconds(0.3f);
            yield return Move(Key.W, 6);
            AssertCell(player, 0, 3);
            yield return Move(Key.A);
            AssertCell(player, -1, 3);
            yield return new WaitForSeconds(1.5f);
            Assert.That(exitGate.enabled, Is.False, "The clone holds the plate.");
            yield return Move(Key.A, 2);

            float deadline = Time.realtimeSinceStartup + 4f;
            while (SceneManager.GetActiveScene().name == "Level_13" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_14"));
        }
    }
}

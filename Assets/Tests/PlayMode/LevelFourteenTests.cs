using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelFourteenTests : CampaignInputTestFixture
    {
        private GameObject player;
        private Collider cyanDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelFourteen()
        {
            yield return SelectFromMenu(14);
            AssertCell(GameObject.FindWithTag("Player"), 0, -3);
        }

        [UnityTest]
        public IEnumerator KeyboardCrossWithTheFirstClone()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchCrossWithTheFirstClone()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator RecordingThePocketFirstHitsTheCyanDoor()
        {
            yield return Load(false);
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 3);
            AssertCell(player, 1, -1);
            Assert.That(cyanDoor.enabled, Is.True, "Nobody holds the cyan plate yet.");
        }

        [UnityTest]
        public IEnumerator WaitingForTheMagentaDoorLosesTheBridge()
        {
            yield return Load(false);
            yield return RecordCyanPlateRun();
            yield return RecordMagentaPlateRun();

            // The habit from earlier levels: wait for the door, then cross. The bridge is gone by then.
            yield return WaitUntilOpen(magentaDoor, 6f);
            yield return Move(Key.W, 6);
            AssertCell(player, 0, -1);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_14");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, 0, -3);
            Assert.That(cyanDoor.enabled, Is.True);
            Assert.That(magentaDoor.enabled, Is.True);
        }

        private IEnumerator RecordCyanPlateRun()
        {
            yield return Move(Key.W, 6);
            yield return Move(Key.A, 3);
            yield return Move(Key.S, 3);
            AssertCell(player, -3, 0);
            Assert.That(cyanDoor.enabled, Is.False, "The cyan plate opens the pocket door.");
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);
        }

        private IEnumerator RecordMagentaPlateRun()
        {
            // Wait in the pocket entrance until the first clone opens the cyan door.
            yield return new WaitForSeconds(0.3f);
            yield return Move(Key.W, 2);
            yield return Move(Key.D);
            AssertCell(player, 1, -1);
            yield return WaitUntilOpen(cyanDoor, 5f);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.D, 2);
            AssertCell(player, 3, -1);
            Assert.That(magentaDoor.enabled, Is.False, "The magenta plate opens the exit door.");
            yield return StartCloneTurn();
            AssertCell(player, 0, -3);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordCyanPlateRun();
            yield return RecordMagentaPlateRun();

            // Follow the first clone across the bridge before it falls, then wait at the far door.
            yield return new WaitForSeconds(0.3f);
            yield return Move(Key.W, 6);
            AssertCell(player, 0, 3);
            yield return Move(Key.D);
            AssertCell(player, 1, 3);
            yield return WaitUntilOpen(magentaDoor, 5f);
            yield return Move(Key.D, 2);

            float deadline = Time.realtimeSinceStartup + 4f;
            while (SceneManager.GetActiveScene().name == "Level_14" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_15"));
        }

        private static IEnumerator WaitUntilOpen(Collider door, float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (door.enabled && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(door.enabled, Is.False, door.name + " should open.");
        }
    }
}

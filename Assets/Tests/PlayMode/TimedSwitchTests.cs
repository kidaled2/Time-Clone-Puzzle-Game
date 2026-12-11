using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Timed switch rules on Level_16 (switch T at (-3,2), CyanDoor at (2,-2), window 2.0 s) and Level_18.
    /// Counting starts at the press; standing on the switch does not extend it; a new press restarts it; an occupied
    /// door cell holds the door; the turn reset clears it; a refused step is not recorded and a clone that meets a
    /// closed timed door waits.
    /// </summary>
    public class TimedSwitchTests : CampaignInputTestFixture
    {
        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator CloneStepOnSwitchOpensTheDoor()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            yield return StartCloneTurn();

            float pressTime = 0f;
            yield return WaitForClonePress(t => pressTime = t);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Open"));
            Assert.That(cyanDoor.enabled, Is.False, "The door opens in the frame of the clone's press.");
            Assert.That(pressTime, Is.EqualTo(Time.time).Within(0.05f), "Seen within a frame of the press.");
        }

        [UnityTest]
        public IEnumerator DoorClosesAfterTheWindow()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            yield return StartCloneTurn();

            float pressTime = 0f;
            yield return WaitForClonePress(t => pressTime = t);
            while (Time.time < pressTime + 1.6f) yield return null;
            Assert.That(cyanDoor.enabled, Is.False, "Still open 1.6 s after the press.");
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Open"));
            while (Time.time < pressTime + 2.4f) yield return null;
            Assert.That(cyanDoor.enabled, Is.True, "Closed 2.4 s after the press.");
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
        }

        [UnityTest]
        public IEnumerator StandingOnTheSwitchDoesNotExtendIt()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            float pressTime = TimedSwitchTestUtil.PressTime(cyanSwitch);
            while (Time.time < pressTime + 2.4f) yield return null;
            AssertCell(player, -3, 2);
            Assert.That(cyanDoor.enabled, Is.True, "The window counts from the press, not from leaving the switch.");
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
            yield return new WaitForSeconds(0.6f);
            AssertCell(player, -3, 2);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator RePressRestartsTheWindow()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            float firstPress = TimedSwitchTestUtil.PressTime(cyanSwitch);

            yield return Move(Key.D);
            AssertCell(player, -2, 2);
            yield return new WaitForSeconds(1f);
            yield return Move(Key.A);
            AssertCell(player, -3, 2);
            float secondPress = TimedSwitchTestUtil.PressTime(cyanSwitch);
            Assert.That(secondPress, Is.GreaterThan(firstPress + 1f));

            while (Time.time < firstPress + 2.6f) yield return null;
            Assert.That(cyanDoor.enabled, Is.False, "The second press restarted the window.");
            while (Time.time < secondPress + 2.4f) yield return null;
            Assert.That(cyanDoor.enabled, Is.True, "The restarted window ends 2.0 s after the second press.");
        }

        [UnityTest]
        public IEnumerator OccupiedDoorStaysOpenUntilClear()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            yield return StartCloneTurn();

            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 7f);
            yield return Move(Key.D);
            AssertCell(player, 2, -2);
            yield return new WaitForSeconds(3f);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Holding"));
            Assert.That(cyanDoor.enabled, Is.False, "Nobody is crushed: the door waits for its cell to clear.");

            yield return MoveAt(Key.A, 1, 0.1f);
            Assert.That(cyanDoor.enabled, Is.False, "Still open while the leaving step plays.");
            yield return new WaitForSeconds(0.3f);
            AssertCell(player, 1, -2);
            Assert.That(cyanDoor.enabled, Is.True, "Closed once the cell is clear.");
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
        }

        [UnityTest]
        public IEnumerator TurnResetClearsTheSwitch()
        {
            yield return LoadLevelSixteen();
            yield return RecordToSwitch();
            yield return StartCloneTurn();

            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
            Assert.That(TimedSwitchTestUtil.Remaining(cyanSwitch), Is.EqualTo(2f).Within(0.0001f));
            Assert.That(cyanDoor.enabled, Is.True, "A new turn starts with the door shut.");
            yield return new WaitForSeconds(3f);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"), "Nothing presses before the clone does.");
            Assert.That(cyanDoor.enabled, Is.True);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 4f);
        }

        [UnityTest]
        public IEnumerator BumpAtClosedDoorIsNotRecorded()
        {
            yield return LoadLevelSixteen();
            yield return Move(Key.D, 2);
            AssertCell(player, 1, -2);
            Assert.That(cyanDoor.enabled, Is.True);

            yield return Move(Key.A, 4);
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 6);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 6);
            AssertCell(player, -3, 2);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            bool enteredDoor = false;
            float deadline = Time.realtimeSinceStartup + 9f;
            while (!At(clone, -3, 2) && Time.realtimeSinceStartup < deadline)
            {
                if (At(clone, 2, -2)) enteredDoor = true;
                yield return null;
            }

            Assert.That(enteredDoor, Is.False, "The refused step was never recorded.");
            AssertCell(clone, -3, 2);
            Assert.That(cyanDoor.enabled, Is.False, "The clone follows the rest of the recording onto the switch.");
        }

        [UnityTest]
        public IEnumerator CloneStepIntoClosedTimedDoorIsSkipped()
        {
            yield return SceneManager.LoadSceneAsync("Level_18");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();

            // Turns 1 and 2 as in the Level_18 solution.
            yield return Move(Key.A, 6);
            yield return Move(Key.S, 2);
            yield return Move(Key.D, 6);
            AssertCell(player, 3, -3);
            yield return StartCloneTurn();
            yield return Move(Key.A, 3);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 5f);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.W, 2);
            AssertCell(player, 0, 1);
            yield return new WaitForSeconds(3f);
            yield return Move(Key.A);
            AssertCell(player, -1, 1);
            yield return StartCloneTurn();

            // A 0.05 s window closes before clone 2 reaches the door at its recorded time.
            TimedSwitchTestUtil.SetOpenDuration(cyanSwitch, 0.05f);
            yield return new WaitForSeconds(8f);
            AssertCell(GameObject.Find("Clone_1"), 3, -3);
            AssertCell(GameObject.Find("Clone_2"), 0, -1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator LoadLevelSixteen()
        {
            yield return SceneManager.LoadSceneAsync("Level_16");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, 0, -2);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Idle"));
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator RecordToSwitch()
        {
            yield return Move(Key.A, 3);
            yield return Move(Key.W, 2);
            yield return Move(Key.D, 6);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 6);
            AssertCell(player, -3, 2);
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Open"));
            Assert.That(cyanDoor.enabled, Is.False);
        }

        private IEnumerator WaitForClonePress(System.Action<float> onPress)
        {
            float deadline = Time.realtimeSinceStartup + 7f;
            while (TimedSwitchTestUtil.State(cyanSwitch) == "Idle" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(TimedSwitchTestUtil.State(cyanSwitch), Is.EqualTo("Open"), "The clone presses the switch.");
            GameObject clone = GameObject.Find("Clone_1");
            Vector3 position = clone.transform.position;
            Assert.That(Vector2.Distance(new Vector2(position.x, position.z), new Vector2(-3f, 2f)), Is.LessThanOrEqualTo(1.01f),
                "The press comes from the clone's step onto the switch.");
            onPress(TimedSwitchTestUtil.PressTime(cyanSwitch));
        }
    }
}

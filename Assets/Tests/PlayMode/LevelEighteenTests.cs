using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class LevelEighteenTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private MonoBehaviour magentaSwitch;
        private Collider cyanDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelEighteen()
        {
            yield return SelectFromMenu(18);
            AssertCell(GameObject.FindWithTag("Player"), 3, -1);
        }

        [UnityTest]
        public IEnumerator KeyboardRelayTheWindows()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchRelayTheWindows()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PressingMagentaAtOnceMissesThePlayer()
        {
            yield return Load(false);
            yield return RecordCyanRun();
            yield return RecordMagentaPress(0f);
            yield return RunTurnThreeToTheMagentaDoor();

            float margin = Time.time - (TimedSwitchTestUtil.PressTime(magentaSwitch) + TimedSwitchTestUtil.OpenDuration(magentaSwitch));
            Debug.Log("[LevelEighteenTests] The player reaches (-3,3) " + margin.ToString("F2") + " s after the early magenta window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, -3, 3);
            Assert.That(magentaDoor.enabled, Is.True, "Clone 2 pressed magenta too early for the player.");
        }

        [UnityTest]
        public IEnumerator MagentaFirstHitsTheCyanDoor()
        {
            yield return Load(false);
            yield return Move(Key.A, 3);
            yield return Move(Key.W);
            AssertCell(player, 0, -1);
            Assert.That(cyanDoor.enabled, Is.True, "Nothing opened the cyan door in turn one.");
        }

        [UnityTest]
        public IEnumerator TwoTurnsAreNotEnough()
        {
            yield return Load(false);
            yield return RecordCyanRun();
            yield return PassTheCyanDoor();
            yield return Move(Key.A);
            AssertCell(player, -1, 1);
            Assert.That(magentaDoor.enabled, Is.False);

            yield return MoveAt(Key.D, 4, 0.15f);
            yield return MoveAt(Key.W, 2, 0.15f);
            yield return MoveAt(Key.A, 6, 0.15f);
            AssertCell(player, -3, 3);
            yield return MoveAt(Key.S, 1, 0.15f);
            AssertCell(player, -3, 3);
            Assert.That(magentaDoor.enabled, Is.True, "A 1.0 s window is too short to run from M to the magenta door.");
        }

        [UnityTest]
        public IEnumerator LateInTurnThreeMissesTheCyanWindow()
        {
            yield return Load(false);
            yield return RecordCyanRun();
            yield return RecordMagentaPress(3f);

            yield return new WaitForSeconds(5f);
            yield return Move(Key.A, 3);
            yield return Move(Key.W);
            AssertCell(player, 0, -1);
            Assert.That(cyanDoor.enabled, Is.True, "Clone 1 presses cyan only once; its window is over.");
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_18");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            magentaSwitch = TimedSwitchTestUtil.Find("MagentaSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True);
            Assert.That(magentaDoor.enabled, Is.True);
        }

        private IEnumerator RecordCyanRun()
        {
            yield return Move(Key.A, 6);
            yield return Move(Key.S, 2);
            yield return Move(Key.D, 6);
            AssertCell(player, 3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
            AssertCell(player, 3, -1);
        }

        /// <summary>Waits at (0,-1) for clone 1's cyan window and walks through to (0,1).</summary>
        private IEnumerator PassTheCyanDoor()
        {
            yield return Move(Key.A, 3);
            AssertCell(player, 0, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 5f);
            yield return new WaitForSeconds(0.15f);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelEighteenTests] Cyan window left when the player steps into the door: " + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.W, 2);
            AssertCell(player, 0, 1);
        }

        private IEnumerator RecordMagentaPress(float delay)
        {
            yield return PassTheCyanDoor();
            if (delay > 0f) yield return new WaitForSeconds(delay);
            yield return Move(Key.A);
            AssertCell(player, -1, 1);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
            AssertCell(player, 3, -1);
        }

        private IEnumerator RunTurnThreeToTheMagentaDoor()
        {
            yield return PassTheCyanDoor();
            yield return Move(Key.D, 3);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 6);
            AssertCell(player, -3, 3);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordCyanRun();
            yield return RecordMagentaPress(3f);
            yield return RunTurnThreeToTheMagentaDoor();

            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
            float remaining = TimedSwitchTestUtil.Remaining(magentaSwitch);
            Debug.Log("[LevelEighteenTests] Magenta window left when the player steps into the door: " + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, -3, 2);
            yield return Move(Key.S);
            yield return TimedSwitchTestUtil.WaitForScene("Level_18", "Level_19");
        }
    }
}

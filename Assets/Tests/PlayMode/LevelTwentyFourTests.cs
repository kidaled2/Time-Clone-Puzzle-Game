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
    /// Level 24 "Son Saniye": the start lane (-1..1,-2) reaches the U path only over the collapsing tile X (-2,-2).
    /// The cyan timed switch (-3,-3, N = 1.5 s) sits in a dead-end pocket beyond the bridge; CyanDoor (3,-2) is 17
    /// steps away. The clone must cross the bridge first and wait after it, so the player crosses with it and still
    /// meets a late window.
    /// </summary>
    public class LevelTwentyFourTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private MonoBehaviour bridge;
        private Collider cyanDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyFour()
        {
            yield return SelectFromMenu(24);
            AssertCell(GameObject.FindWithTag("Player"), 1, -2);
        }

        [UnityTest]
        public IEnumerator KeyboardLastSecond()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchLastSecond()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PressingAtOnceClosesTheWindowEarly()
        {
            yield return Load(false);
            yield return Move(Key.A, 4);
            yield return Move(Key.S);
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();

            yield return Move(Key.A, 4);
            yield return WalkTheU();
            float pressTime = TimedSwitchTestUtil.PressTime(cyanSwitch);
            Assert.That(pressTime, Is.GreaterThanOrEqualTo(0f), "The clone pressed the switch this turn.");
            float margin = Time.time - (pressTime + TimedSwitchTestUtil.OpenDuration(cyanSwitch));
            Debug.Log("[LevelTwentyFourTests] The player reaches (3,-1) " + margin.ToString("F2")
                + " s after the early window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator WaitingBeforeTheBridgeStrandsTheClone()
        {
            yield return Load(false);
            yield return Move(Key.A);
            yield return new WaitForSeconds(3.5f);
            yield return Move(Key.A, 3);
            yield return Move(Key.S);
            AssertCell(player, -3, -3);
            yield return StartCloneTurn();

            GameObject clone = GameObject.Find("Clone_1");
            var collapsed = ConditionWatch.Start(() => TileState() == "Collapsed");
            var cloneBlocked = ConditionWatch.Start(() =>
                At(clone, -1, -2) && TeleporterTestUtil.CloneFlag(clone, "IsBlocked"));
            yield return Move(Key.A, 4);
            yield return WalkTheU();
            yield return cloneBlocked.WaitFired(3f, "Clone 1 should be stopped by the hole at (-1,-2).");
            Assert.That(collapsed.Fired, Is.True);
            float margin = cloneBlocked.Time - collapsed.Time;
            Debug.Log("[LevelTwentyFourTests] The bridge fell " + margin.ToString("F2")
                + " s before the clone's blocked step.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(TimedSwitchTestUtil.PressTime(cyanSwitch), Is.LessThan(0f), "Nobody pressed the switch.");
            yield return Move(Key.S);
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True);
            AssertCell(clone, -1, -2);
        }

        [UnityTest]
        public IEnumerator RacingFromTheSwitchIsTooSlow()
        {
            yield return Load(false);
            yield return Move(Key.A, 4);
            yield return Move(Key.S);
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);

            yield return MoveAt(Key.W, 6, 0.15f);
            yield return MoveAt(Key.D, 6, 0.15f);
            yield return MoveAt(Key.S, 4, 0.15f);
            AssertCell(player, 3, -1);
            float margin = Time.time - closeTime;
            Debug.Log("[LevelTwentyFourTests] Solo race reaches (3,-1) " + margin.ToString("F2")
                + " s after the door closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return MoveAt(Key.S, 1, 0.15f);
            AssertCell(player, 3, -1);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_24");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            bridge = GameObject.Find("CollapsingTile_-2_-2").GetComponents<MonoBehaviour>()
                .First(b => b.GetType().Name == "CollapsingTile");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            AssertCell(player, 1, -2);
            Assert.That(cyanDoor.enabled, Is.True);
            Assert.That(TileState(), Is.EqualTo("Intact"));
        }

        /// <summary>From the island (-3,-2) along the U to (3,-1), in front of the door.</summary>
        private IEnumerator WalkTheU()
        {
            AssertCell(player, -3, -2);
            yield return Move(Key.W, 5);
            yield return Move(Key.D, 6);
            yield return Move(Key.S, 4);
            AssertCell(player, 3, -1);
        }

        private string TileState()
        {
            return bridge.GetType().GetProperty("State").GetValue(bridge).ToString();
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);

            // Turn 1: cross the bridge (it falls behind), wait on the island, then press late.
            yield return Move(Key.A, 4);
            AssertCell(player, -3, -2);
            yield return new WaitForSeconds(3.5f);
            yield return Move(Key.S);
            AssertCell(player, -3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 2: cross with the clone, walk the U, step through while the late window is open.
            GameObject clone = GameObject.Find("Clone_1");
            var cloneOffBridge = ConditionWatch.Start(() => At(clone, -3, -2));
            var playerOnBridge = ConditionWatch.Start(() => At(player, -2, -2));
            yield return Move(Key.A, 4);
            yield return WalkTheU();
            Assert.That(cloneOffBridge.Fired && playerOnBridge.Fired, Is.True);
            float collapseDelay = (float)bridge.GetType().GetProperty("CollapseDelay").GetValue(bridge);
            float bridgeMargin = cloneOffBridge.Time + collapseDelay - playerOnBridge.Time;
            Debug.Log("[LevelTwentyFourTests] The player reaches the bridge " + bridgeMargin.ToString("F2")
                + " s before it would fall behind the clone.");
            Assert.That(bridgeMargin, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(TileState(), Is.EqualTo("Collapsed"));

            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelTwentyFourTests] Window left when the player steps into the door: "
                + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.S);
            AssertCell(player, 3, -2);
            yield return Move(Key.S);
            yield return TimedSwitchTestUtil.WaitForScene("Level_24", "Level_25");
        }
    }
}

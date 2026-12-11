using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 30 "Yanki", the finale: a one-chord resonance lock (rings R1 (-3,3), R2 (3,3), R3 (3,0)) guards the exit
    /// (0,3). The box holds the amber beam (-2,-2) so clone 1 reaches R1 through the amber door; clone 2 rides pad A
    /// (1,-2) to R2; clone 3 waits on the 0.05 s collapsing tile (2,-3) and presses the cyan timed switch (3,-3,
    /// N = 1.5 s) late; the player taps R3 behind the cyan door, which completes the chord, and steps back out
    /// before the window closes. The lock stays open, the timed door does not.
    /// </summary>
    public class LevelThirtyTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private GameObject box;
        private MonoBehaviour cyanSwitch;
        private Component resonanceLock;
        private Collider cyanDoor;
        private Collider amberDoor;
        private Collider gate;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelThirty()
        {
            yield return SelectFromMenu(30);
            AssertCell(GameObject.FindWithTag("Player"), 0, -4);
        }

        [UnityTest]
        public IEnumerator KeyboardEcho()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchEcho()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PressingAtOnceLocksYouBehindTheTimedDoor()
        {
            yield return Load(false);
            yield return RecordBoxAndFirstRing();
            yield return RecordSecondRing();

            // Turn 3: press at once.
            yield return Move(Key.W);
            yield return Move(Key.D, 2);
            AssertCell(player, 2, -3);
            yield return Move(Key.D);
            AssertCell(player, 3, -3);
            yield return StartCloneTurn();

            // Turn 4: the early window lets the player reach R3, but the chord needs clone 1 on R1 much later.
            yield return Move(Key.W, 4);
            yield return Move(Key.D);
            AssertCell(player, 1, 0);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return Move(Key.D, 2);
            AssertCell(player, 3, 0);
            Assert.That(CompletedChords(), Is.EqualTo(0), "R1 is still empty.");
            float closeTime = TimedSwitchTestUtil.PressTime(cyanSwitch) + TimedSwitchTestUtil.OpenDuration(cyanSwitch);
            yield return TimedSwitchTestUtil.WaitUntilOpen(gate, 5f);
            float margin = Time.time - closeTime;
            Debug.Log("[LevelThirtyTests] The chord completes " + margin.ToString("F2")
                + " s after the early window closed.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            Assert.That(CompletedChords(), Is.EqualTo(1));
            Assert.That(cyanDoor.enabled, Is.True, "The player is locked behind the timed door.");
            yield return Move(Key.A);
            AssertCell(player, 3, 0);

            yield return RestartIsClean();
        }

        [UnityTest]
        public IEnumerator StayingOnTheLastRingLocksYouIn()
        {
            yield return Load(false);
            yield return RecordBoxAndFirstRing();
            yield return RecordSecondRing();
            yield return RecordLatePress();

            yield return ReachTheLastRing();
            yield return new WaitForSeconds(0.2f);
            Assert.That(gate.enabled, Is.False, "The chord is complete.");
            float deadline = Time.time + 3f;
            while (!cyanDoor.enabled && Time.time < deadline) yield return null;
            Assert.That(cyanDoor.enabled, Is.True, "The timed door shuts while the player waits on R3.");
            Assert.That(gate.enabled, Is.False, "The lock stays open.");
            yield return Move(Key.A);
            AssertCell(player, 3, 0);

            yield return RestartIsClean();
        }

        [UnityTest]
        public IEnumerator OverpushedBoxClosesTheBeamDoor()
        {
            yield return Load(false);
            yield return Move(Key.A, 2);
            yield return Move(Key.W);
            LaserGateTestUtil.AssertBox(box, -2, -2);
            Assert.That(amberDoor.enabled, Is.False);
            yield return Move(Key.W);
            LaserGateTestUtil.AssertBox(box, -2, -1);
            AssertCell(player, -2, -2);
            yield return Move(Key.S);
            AssertCell(player, -2, -3);
            float deadline = Time.time + 0.5f;
            while (!amberDoor.enabled && Time.time < deadline) yield return null;
            Assert.That(amberDoor.enabled, Is.True, "The beam is whole again.");

            yield return RestartIsClean();
        }

        [UnityTest]
        public IEnumerator ChordCannotFormBeforeTheLastTurn()
        {
            yield return Load(false);
            yield return RecordBoxAndFirstRing();
            yield return RecordSecondRing();

            // Turn 3: two clones hold R1 and R2; nobody can reach R3.
            GameObject clone1 = GameObject.Find("Clone_1");
            var clone1OnRing = ConditionWatch.Start(() => At(clone1, -3, 3));
            yield return Move(Key.W, 4);
            yield return Move(Key.D);
            AssertCell(player, 1, 0);
            yield return clone1OnRing.WaitFired(5f, "Clone 1 reaches R1.");
            yield return new WaitForSeconds(0.3f);
            Assert.That(CompletedChords(), Is.EqualTo(0));
            Assert.That(ScoreText(), Does.Contain("2/3"));
            Assert.That(ScoreText(), Does.Not.Contain("Triangles"), "A one-chord lock shows no shape list.");
            yield return Move(Key.D);
            AssertCell(player, 1, 0);
            Assert.That(gate.enabled && cyanDoor.enabled, Is.True);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_30");
            yield return null;
            CreateInputDevice(useTouch);
            FindObjects();
            AssertCell(player, 0, -4);
            LaserGateTestUtil.AssertBox(box, -2, -3);
            Assert.That(gate.enabled && cyanDoor.enabled && amberDoor.enabled, Is.True);
        }

        private void FindObjects()
        {
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            resonanceLock = GameObject.Find("ResonanceLock").GetComponent("ResonanceLock");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
            gate = GameObject.Find("ResonanceGate").GetComponent<Collider>();
        }

        private int CompletedChords()
        {
            return (int)resonanceLock.GetType().GetProperty("CompletedChords").GetValue(resonanceLock);
        }

        private string ScoreText()
        {
            Component score = GameObject.Find("ChordScore").GetComponent("TextMeshProUGUI");
            return (string)score.GetType().GetProperty("text").GetValue(score);
        }

        private IEnumerator RestartIsClean()
        {
            GameObject.Find("ResetButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_30"));
            FindObjects();
            AssertCell(player, 0, -4);
            LaserGateTestUtil.AssertBox(box, -2, -3);
            Assert.That(GameObject.Find("Clone_1"), Is.Null);
            Assert.That(CompletedChords(), Is.EqualTo(0));
            Assert.That(gate.enabled, Is.True);
        }

        /// <summary>Turn 1: push the box into the beam, go round the centre and through the amber door to R1.</summary>
        private IEnumerator RecordBoxAndFirstRing()
        {
            yield return Move(Key.A, 2);
            yield return Move(Key.W);
            LaserGateTestUtil.AssertBox(box, -2, -2);
            Assert.That(amberDoor.enabled, Is.False);
            yield return Move(Key.S);
            yield return Move(Key.D, 2);
            AssertCell(player, 0, -4);
            yield return Move(Key.W, 4);
            yield return Move(Key.A, 3);
            AssertCell(player, -3, 0);
            yield return Move(Key.W, 3);
            AssertCell(player, -3, 3);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 2: pad A to B, then R2.</summary>
        private IEnumerator RecordSecondRing()
        {
            yield return Move(Key.W, 2);
            yield return Move(Key.D);
            AssertCell(player, 3, 2);
            yield return Move(Key.W);
            AssertCell(player, 3, 3);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 3: wait on the collapsing tile, then press late (p ~ 4.6 s); the tile falls behind.</summary>
        private IEnumerator RecordLatePress()
        {
            yield return Move(Key.W);
            yield return Move(Key.D, 2);
            AssertCell(player, 2, -3);
            yield return new WaitForSeconds(3.76f);
            yield return Move(Key.D);
            AssertCell(player, 3, -3);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 4: to (1,0), then through the cyan door in the window onto R3.</summary>
        private IEnumerator ReachTheLastRing()
        {
            yield return Move(Key.W, 4);
            yield return Move(Key.D);
            AssertCell(player, 1, 0);
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 5f);
            yield return Move(Key.D);
            AssertCell(player, 2, 0);
            yield return Move(Key.D);
            AssertCell(player, 3, 0);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordBoxAndFirstRing();
            yield return RecordSecondRing();
            yield return RecordLatePress();

            GameObject clone1 = GameObject.Find("Clone_1");
            GameObject clone3 = GameObject.Find("Clone_3");
            var clone1OnRing = ConditionWatch.Start(() => At(clone1, -3, 3));
            var playerOnRing = ConditionWatch.Start(() => At(player, 3, 0));
            yield return ReachTheLastRing();
            yield return new WaitForSeconds(0.2f);
            Assert.That(gate.enabled, Is.False, "The chord is complete and the lock opens.");
            Assert.That(clone1OnRing.Fired && playerOnRing.Fired, Is.True);
            float ringMargin = playerOnRing.Time - clone1OnRing.Time;
            Debug.Log("[LevelThirtyTests] The player taps R3 " + ringMargin.ToString("F2") + " s after clone 1 reached R1.");
            Assert.That(ringMargin, Is.GreaterThanOrEqualTo(MinimumMargin));
            AssertCell(clone3, 3, -3);

            var gateReclosed = ConditionWatch.Start(() => gate.enabled);
            yield return Move(Key.A);
            AssertCell(player, 2, 0);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelThirtyTests] Window left when the player is back in the cyan door: "
                + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.A, 2);
            AssertCell(player, 0, 0);
            yield return Move(Key.W, 2);
            AssertCell(player, 0, 2);
            Assert.That(gateReclosed.Fired, Is.False, "The lock never closes once open.");
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_30", "MainMenu");
        }
    }
}

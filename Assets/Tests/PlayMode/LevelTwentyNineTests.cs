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
    /// Level 29 "Uclu", the first 3-clone / 4-turn level: clone 1 presses the cyan timed switch (-3,-4, N = 1.0 s)
    /// late, clone 2 passes the cyan door (-2,-2) in the window, rides pad A (-3,-2) to B (-2,1) and holds the amber
    /// beam (-2,2), clone 3 passes the amber door (1,-1) and holds the magenta plate (1,1), and the player leaves
    /// through the magenta door (3,-1).
    /// </summary>
    public class LevelTwentyNineTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private MonoBehaviour cyanSwitch;
        private Collider cyanDoor;
        private Collider amberDoor;
        private Collider magentaDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentyNine()
        {
            yield return SelectFromMenu(29);
            AssertCell(GameObject.FindWithTag("Player"), -2, -4);
            Assert.That(MaxTurns(), Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator KeyboardTriple()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchTriple()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator PressingAtOnceMissesTheWindow()
        {
            yield return Load(false);
            yield return Move(Key.A);
            AssertCell(player, -3, -4);
            yield return StartCloneTurn();

            yield return WalkToCyanDoor();
            float pressTime = TimedSwitchTestUtil.PressTime(cyanSwitch);
            Assert.That(pressTime, Is.GreaterThanOrEqualTo(0f), "Clone 1 pressed the switch this turn.");
            float margin = Time.time - (pressTime + TimedSwitchTestUtil.OpenDuration(cyanSwitch));
            Debug.Log("[LevelTwentyNineTests] The early window closed " + margin.ToString("F2")
                + " s before the player reached the cyan door.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.A);
            AssertCell(player, -1, -2);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator BeamFirstCannotPassTheTimedDoor()
        {
            yield return Load(false);
            yield return WalkToCyanDoor();
            yield return Move(Key.A);
            AssertCell(player, -1, -2);
            Assert.That(cyanDoor.enabled, Is.True);
            yield return Move(Key.D, 2);
            AssertCell(player, 1, -2);
            yield return Move(Key.W);
            AssertCell(player, 1, -2);
            Assert.That(amberDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator PassingThroughTheBeamOnlyFlashesTheDoor()
        {
            yield return Load(false);
            yield return RecordLatePress();

            // Turn 2: cut the beam, then step back onto pad B (back to A).
            yield return WalkToCyanDoor();
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            yield return new WaitForSeconds(0.15f);
            yield return Move(Key.A, 2);
            AssertCell(player, -2, 1);
            yield return Move(Key.W);
            AssertCell(player, -2, 2);
            Assert.That(amberDoor.enabled, Is.False);
            yield return Move(Key.S);
            AssertCell(player, -3, -2);
            Assert.That(amberDoor.enabled, Is.True, "The amber door closes once the beam is whole again.");
            yield return StartCloneTurn();

            // Turn 3: by the time the player is at the amber door, clone 2 has let the beam go.
            GameObject clone2 = GameObject.Find("Clone_2");
            var clone2OnBeam = ConditionWatch.Start(() => At(clone2, -2, 2));
            yield return WalkToAmberDoor();
            yield return clone2OnBeam.WaitFired(4f, "Clone 2 reaches the beam.");
            var clone2Back = ConditionWatch.Start(() => At(clone2, -3, -2));
            yield return clone2Back.WaitFired(2f, "Clone 2 steps back through the pads.");
            yield return new WaitForSeconds(0.1f);
            yield return Move(Key.W);
            AssertCell(player, 1, -2);
            Assert.That(amberDoor.enabled, Is.True, "Beam " + LaserGateTestUtil.State(LaserGateTestUtil.Find("AmberEmitter"))
                + ", clone 2 at " + clone2.transform.position + ", clone 1 at " + GameObject.Find("Clone_1").transform.position + ".");
        }

        [UnityTest]
        public IEnumerator FourthTurnIsAvailable()
        {
            yield return Load(false);
            Button cloneButton = GameObject.Find("CloneButton").GetComponent<Button>();
            for (int turn = 1; turn <= 3; turn++)
            {
                yield return Move(Key.D);
                Assert.That(cloneButton.interactable, Is.True, "CLONE is available in turn " + turn + ".");
                yield return StartCloneTurn();
            }

            yield return Move(Key.D);
            Assert.That(cloneButton.interactable, Is.False, "No fourth clone.");
            Assert.That(GameObject.Find("Clone_3"), Is.Not.Null);
            Assert.That(GameObject.Find("Clone_4"), Is.Null);

            Transform iconRow = GameObject.Find("CloneCounterPanel").transform.Find("IconRow");
            Assert.That(iconRow.childCount, Is.EqualTo(3), "The HUD shows three clone pips.");
            Color first = iconRow.GetChild(0).GetComponent<Image>().color;
            for (int i = 1; i < iconRow.childCount; i++)
            {
                Assert.That(iconRow.GetChild(i).GetComponent<Image>().color, Is.EqualTo(first), "All three pips are used.");
            }

            // Clone 3 has its own look: its ring and body material slots are not clone 2's.
            Material ring1 = RingMaterial(GameObject.Find("Clone_1"));
            Material ring2 = RingMaterial(GameObject.Find("Clone_2"));
            Material ring3 = RingMaterial(GameObject.Find("Clone_3"));
            Assert.That(ring3, Is.Not.SameAs(ring2));
            Assert.That(ring3.GetFloat("_Shape"), Is.EqualTo(ring2.GetFloat("_Shape")), "Clone 3 ring is a square like clone 2.");
            Assert.That(ring3.GetColor("_Color"), Is.EqualTo(ring1.GetColor("_Color")), "Clone 3 ring reuses clone 1's colour.");
            Assert.That(BodyMaterial(GameObject.Find("Clone_3")), Is.Not.SameAs(BodyMaterial(GameObject.Find("Clone_2"))));
            Assert.That(BodyMaterial(GameObject.Find("Clone_3")), Is.Not.SameAs(BodyMaterial(GameObject.Find("Clone_1"))));
        }

        private static Material RingMaterial(GameObject clone)
        {
            Component ring = null;
            foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour.GetType().Name == "CloneStatusRing") ring = behaviour;
            }

            Assert.That(ring, Is.Not.Null, clone.name + " has a status ring.");
            return ring.GetComponent<MeshRenderer>().sharedMaterial;
        }

        private static Material BodyMaterial(GameObject clone)
        {
            Component controller = clone.GetComponent("CloneController");
            var field = controller.GetType().GetField("bodyRuntimeMaterial",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return (Material)field.GetValue(controller);
        }

        private static int MaxTurns()
        {
            MonoBehaviour manager = null;
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour.GetType().Name == "LevelResetManager") manager = behaviour;
            }

            object config = manager.GetType().GetField("levelConfig",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(manager);
            return (int)config.GetType().GetField("maxTurns").GetValue(config);
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_29");
            yield return null;
            CreateInputDevice(useTouch);
            player = GameObject.FindWithTag("Player");
            cyanSwitch = TimedSwitchTestUtil.Find("CyanSwitch");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            AssertCell(player, -2, -4);
            Assert.That(cyanDoor.enabled && amberDoor.enabled && magentaDoor.enabled, Is.True);
        }

        /// <summary>Turn 1: one step out (the recording starts), back, wait, press late (p ~ 3.0 s). Ends with CLONE.</summary>
        private IEnumerator RecordLatePress()
        {
            yield return Move(Key.D);
            yield return Move(Key.A);
            AssertCell(player, -2, -4);
            yield return new WaitForSeconds(2.46f);
            yield return Move(Key.A);
            AssertCell(player, -3, -4);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Along the snake path to (-1,-2), in front of the cyan door.</summary>
        private IEnumerator WalkToCyanDoor()
        {
            yield return Move(Key.D, 5);
            yield return Move(Key.W, 2);
            AssertCell(player, 3, -2);
            yield return Move(Key.A, 4);
            AssertCell(player, -1, -2);
        }

        /// <summary>Along the snake path to (1,-2), in front of the amber door.</summary>
        private IEnumerator WalkToAmberDoor()
        {
            yield return Move(Key.D, 5);
            yield return Move(Key.W, 2);
            yield return Move(Key.A, 2);
            AssertCell(player, 1, -2);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordLatePress();

            // Turn 2: through the cyan door in the window, pad A to B, hold the amber beam.
            yield return WalkToCyanDoor();
            yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 3f);
            // Step in 0.15 s after the door opens, so the replay never meets a door that opens a frame late.
            yield return new WaitForSeconds(0.15f);
            float remaining = TimedSwitchTestUtil.Remaining(cyanSwitch);
            Debug.Log("[LevelTwentyNineTests] Window left when the player steps into the cyan door: "
                + remaining.ToString("F2") + " s.");
            Assert.That(remaining, Is.GreaterThanOrEqualTo(MinimumMargin));
            yield return Move(Key.A);
            AssertCell(player, -2, -2);
            yield return Move(Key.A);
            AssertCell(player, -2, 1);
            yield return Move(Key.W);
            AssertCell(player, -2, 2);
            Assert.That(amberDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 3: through the amber door once clone 2 holds the beam, onto the magenta plate.
            GameObject clone2 = GameObject.Find("Clone_2");
            var clone2OnBeam = ConditionWatch.Start(() => At(clone2, -2, 2));
            yield return WalkToAmberDoor();
            yield return TimedSwitchTestUtil.WaitUntilOpen(amberDoor, 3f);
            yield return new WaitForSeconds(0.15f);
            yield return clone2OnBeam.WaitFired(1f, "Clone 2 replays the window and the pad to the beam.");
            yield return Move(Key.W, 3);
            AssertCell(player, 1, 1);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();

            // Turn 4: all three clones replay; the player leaves through the magenta door.
            GameObject clone3 = GameObject.Find("Clone_3");
            Assert.That(clone3, Is.Not.Null);
            yield return Move(Key.D, 5);
            yield return Move(Key.W, 2);
            AssertCell(player, 3, -2);
            float waitStart = Time.time;
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 4f);
            Debug.Log("[LevelTwentyNineTests] The player waited " + (Time.time - waitStart).ToString("F2")
                + " s at (3,-2) for clone 3.");
            var clone3OnPlate = ConditionWatch.Start(() => At(clone3, 1, 1));
            yield return clone3OnPlate.WaitFired(1f, "Clone 3 holds the magenta plate.");
            Assert.That(amberDoor.enabled, Is.False, "Clone 2 still holds the beam.");
            yield return Move(Key.W);
            AssertCell(player, 3, -1);
            yield return Move(Key.W);
            yield return TimedSwitchTestUtil.WaitForScene("Level_29", "Level_30");
        }
    }
}

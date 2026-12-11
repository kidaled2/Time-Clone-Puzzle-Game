using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Level 26 "Dusen Tutucu": the cyan beam runs along z = 0 from (-3,0) to (3,0); its middle cell X (0,0) is a
    /// collapsing tile (0.6 s) and the only way into the north pocket with the magenta plate (-3,1). The amber plate
    /// is at (-3,-4). Clone 1 cracks X on its way to the magenta plate, so the box has to hold the beam from a solid
    /// beam cell; on X it falls with the tile. Exit corridor x = 3: amber (3,-1), magenta (3,-2), cyan (3,-4), exit (2,-4).
    /// </summary>
    public class LevelTwentySixTests : CampaignInputTestFixture
    {
        private const float MinimumMargin = 0.4f;

        private GameObject player;
        private GameObject box;
        private MonoBehaviour tile;
        private Collider cyanDoor;
        private Collider magentaDoor;
        private Collider amberDoor;

        [UnityTest]
        public IEnumerator MenuSelectionLoadsLevelTwentySix()
        {
            yield return SelectFromMenu(26);
            AssertCell(GameObject.FindWithTag("Player"), -1, -4);
        }

        [UnityTest]
        public IEnumerator KeyboardFallenHolder()
        {
            yield return Solve(false);
        }

        [UnityTest]
        public IEnumerator TouchFallenHolder()
        {
            yield return Solve(true);
        }

        [UnityTest]
        public IEnumerator BoxOnTheCrackedTileFalls()
        {
            yield return Load(false);
            yield return RecordMagentaHold();
            yield return RecordAmberHold();

            // Turn 3: the box goes onto X while clone 1 is crossing it.
            var boxOnTile = ConditionWatch.Start(() => LaserGateTestUtil.BoxAt(box, 0, 0));
            var collapsed = ConditionWatch.Start(() => TileState() == "Collapsed");
            yield return Move(Key.D);
            yield return Move(Key.W);
            AssertCell(player, 0, -3);
            float deadline = Time.time + 3f;
            while (TileState() != "Cracked" && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(TileState(), Is.EqualTo("Cracked"), "Clone 1 cracks X.");
            yield return Move(Key.W, 2);
            AssertCell(player, 0, -1);
            Assert.That(boxOnTile.Fired, Is.True, "The box reached X before it fell.");
            yield return collapsed.WaitFired(2f, "X collapses behind clone 1.");
            float margin = collapsed.Time - boxOnTile.Time;
            Debug.Log("[LevelTwentySixTests] X collapses " + margin.ToString("F2") + " s after the box reached it.");
            Assert.That(margin, Is.GreaterThanOrEqualTo(MinimumMargin));
            // The gate re-evaluates in its own Update; give it a frame or two after the collapse.
            yield return new WaitForSeconds(0.1f);
            Assert.That(BoxHasFallen(), Is.True);
            Assert.That(LaserGateTestUtil.IsCut(LaserGateTestUtil.Find("CyanEmitter")), Is.False);
            Assert.That(cyanDoor.enabled, Is.True, "The beam is whole again, so the cyan door is shut.");

            yield return Move(Key.D, 3);
            AssertCell(player, 3, -1);
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
            yield return Move(Key.S, 2);
            AssertCell(player, 3, -3);
            yield return Move(Key.S);
            AssertCell(player, 3, -3);
            Assert.That(cyanDoor.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator BoxBeforeTheCloneIsPushedIntoThePocket()
        {
            yield return Load(false);
            yield return Move(Key.D);
            yield return Move(Key.W, 3);
            AssertCell(player, 0, -1);
            LaserGateTestUtil.AssertBox(box, 0, 0);
            Assert.That(cyanDoor.enabled, Is.False, "The box on X cuts the beam.");

            yield return Move(Key.W, 3);
            AssertCell(player, 0, 2);
            LaserGateTestUtil.AssertBox(box, 0, 3);
            yield return Move(Key.W);
            AssertCell(player, 0, 2);
            LaserGateTestUtil.AssertBox(box, 0, 3);
            yield return Move(Key.A);
            AssertCell(player, 0, 2);
            Assert.That(magentaDoor.enabled, Is.True, "The magenta plate is out of reach.");

            GameObject.Find("ResetButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_26"));
            FindObjects();
            AssertCell(player, -1, -4);
            LaserGateTestUtil.AssertBox(box, 0, -2);
            Assert.That(TileState(), Is.EqualTo("Intact"));
            Assert.That(GameObject.Find("Clone_1"), Is.Null);
        }

        [UnityTest]
        public IEnumerator CloneOnTheBeamLeavesTheAmberPlateEmpty()
        {
            yield return Load(false);
            yield return RecordMagentaHold();

            yield return Move(Key.W, 4);
            AssertCell(player, -1, 0);
            Assert.That(cyanDoor.enabled, Is.False);
            yield return StartCloneTurn();

            yield return PlaceBoxOnSolidBeamCell();
            yield return Move(Key.D);
            AssertCell(player, 2, -1);
            yield return Move(Key.D);
            AssertCell(player, 2, -1);
            Assert.That(amberDoor.enabled, Is.True, "Nobody holds the amber plate.");
        }

        private IEnumerator Load(bool useTouch)
        {
            yield return SceneManager.LoadSceneAsync("Level_26");
            yield return null;
            CreateInputDevice(useTouch);
            FindObjects();
            AssertCell(player, -1, -4);
            LaserGateTestUtil.AssertBox(box, 0, -2);
            Assert.That(TileState(), Is.EqualTo("Intact"));
        }

        private void FindObjects()
        {
            player = GameObject.FindWithTag("Player");
            box = GameObject.Find("Box");
            tile = GameObject.Find("CollapsingTile_0_0").GetComponents<MonoBehaviour>()
                .First(b => b.GetType().Name == "CollapsingTile");
            cyanDoor = GameObject.Find("CyanDoor").GetComponent<Collider>();
            magentaDoor = GameObject.Find("MagentaDoor").GetComponent<Collider>();
            amberDoor = GameObject.Find("AmberDoor").GetComponent<Collider>();
        }

        private string TileState()
        {
            return tile.GetType().GetProperty("State").GetValue(tile).ToString();
        }

        private bool BoxHasFallen()
        {
            Component component = box.GetComponent("PushableBox");
            return (bool)component.GetType().GetProperty("HasFallen").GetValue(component);
        }

        /// <summary>Turn 1: over X into the pocket, onto the magenta plate (-3,1). Ends with CLONE.</summary>
        private IEnumerator RecordMagentaHold()
        {
            yield return Move(Key.W, 3);
            yield return Move(Key.D);
            AssertCell(player, 0, -1);
            yield return Move(Key.W);
            AssertCell(player, 0, 0);
            yield return Move(Key.W, 3);
            yield return Move(Key.A, 3);
            yield return Move(Key.S, 2);
            AssertCell(player, -3, 1);
            Assert.That(magentaDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>Turn 2: onto the amber plate (-3,-4). Ends with CLONE.</summary>
        private IEnumerator RecordAmberHold()
        {
            yield return Move(Key.A, 2);
            AssertCell(player, -3, -4);
            Assert.That(amberDoor.enabled, Is.False);
            yield return StartCloneTurn();
        }

        /// <summary>The box east to (1,-2), then north onto the solid beam cell (1,0). Ends at (1,-1).</summary>
        private IEnumerator PlaceBoxOnSolidBeamCell()
        {
            yield return Move(Key.W, 2);
            yield return Move(Key.D);
            AssertCell(player, 0, -2);
            LaserGateTestUtil.AssertBox(box, 1, -2);
            yield return Move(Key.S);
            yield return Move(Key.D);
            AssertCell(player, 1, -3);
            yield return Move(Key.W, 2);
            AssertCell(player, 1, -1);
            LaserGateTestUtil.AssertBox(box, 1, 0);
        }

        private IEnumerator Solve(bool useTouch)
        {
            yield return Load(useTouch);
            yield return RecordMagentaHold();
            yield return RecordAmberHold();

            // Turn 3: the box onto the solid beam cell (1,0), then the corridor.
            yield return PlaceBoxOnSolidBeamCell();
            Assert.That(cyanDoor.enabled, Is.False);
            var cyanReclosed = ConditionWatch.Start(() => cyanDoor.enabled);
            yield return Move(Key.D, 2);
            AssertCell(player, 3, -1);
            float waitStart = Time.time;
            yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
            Debug.Log("[LevelTwentySixTests] The player waited " + (Time.time - waitStart).ToString("F2")
                + " s in the amber door for the magenta door.");
            yield return Move(Key.S);
            AssertCell(player, 3, -2);
            yield return Move(Key.S, 2);
            AssertCell(player, 3, -4);
            Assert.That(TileState(), Is.EqualTo("Collapsed"), "X fell behind clone 1; the box on (1,0) did not care.");
            Assert.That(cyanReclosed.Fired, Is.False, "The box keeps the cyan door open.");
            yield return Move(Key.A);
            yield return TimedSwitchTestUtil.WaitForScene("Level_26", "MainMenu");
        }
    }
}

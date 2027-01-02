using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    public class MenuBackdropTests
    {
        [UnityTest]
        public IEnumerator TheMenuLinksToThePrivacyPolicy()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Component links = GameObject.Find("PrivacyLinks").GetComponent("PrivacyLinks");
            Transform policy = links.transform.Find("PolicyLink");
            Assert.That(policy.gameObject.activeInHierarchy, Is.True);
            var pressed = policy.GetComponent<UnityEngine.UI.Button>().onClick;
            Assert.That(pressed.GetPersistentEventCount(), Is.EqualTo(1));
            Assert.That(pressed.GetPersistentTarget(0), Is.SameAs(links));
            Assert.That(pressed.GetPersistentMethodName(0), Is.EqualTo("OnPolicyPressed"));

            var address = (string)links.GetType().Assembly.GetType("TimeClone.Ads.AdIds").GetField("PrivacyPolicyUrl").GetValue(null);
            Assert.That(address, Is.EqualTo("https://kidaled2.github.io/privacy.html"));
        }

        [UnityTest]
        public IEnumerator EchoesRepeatTheRecordedStepsAndOpenTheWayToTheExit()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Transform root = GameObject.Find("Menu3D").transform;
            Component show = root.Find("Show").GetComponent("MenuBackdropShow");
            var turnProperty = show.GetType().GetProperty("Turn");
            var rewindProperty = show.GetType().GetProperty("IsRewinding");
            Transform robot = root.Find("Show/Robot");
            Transform[] echoes = { root.Find("Show/Echo_1"), root.Find("Show/Echo_2") };
            Transform[] actors = { robot, echoes[0], echoes[1] };
            Transform[] barriers = root.Cast<Transform>().Where(t => t.name.StartsWith("Door_")).Select(t => t.Find("Barrier")).ToArray();
            Assert.That(barriers.Length, Is.EqualTo(2));
            Vector3 exit = root.Find("Exit").position;

            // Cells the robot visits in turn n must be the cells echo n visits in the last turn.
            var recorded = new[] { new List<Vector2Int>(), new List<Vector2Int>() };
            var repeated = new[] { new List<Vector2Int>(), new List<Vector2Int>() };
            float moving = 0f;
            float total = 0f;
            bool reachedExit = false;
            Vector3 previous = robot.position;
            for (float time = 0f; time < 30f && !reachedExit; time += Time.deltaTime)
            {
                yield return null;
                int turn = (int)turnProperty.GetValue(show);
                bool rewinding = (bool)rewindProperty.GetValue(show);
                Assert.That(echoes.Count(e => e.gameObject.activeSelf), Is.InRange(turn, rewinding ? turn + 1 : turn), "One echo per finished turn");
                if (!rewinding)
                {
                    total += Time.deltaTime;
                    moving += (robot.position - previous).sqrMagnitude > 1e-8f ? Time.deltaTime : 0f;
                    if (turn < 2)
                    {
                        Visit(recorded[turn], robot);
                    }
                    else
                    {
                        Visit(repeated[0], echoes[0]);
                        Visit(repeated[1], echoes[1]);
                    }

                    foreach (Transform barrier in barriers)
                    {
                        foreach (Transform actor in actors.Where(a => a.gameObject.activeSelf))
                        {
                            Vector3 gap = actor.position - barrier.position;
                            gap.y = 0f;
                            Assert.That(gap.magnitude > 0.45f || barrier.localScale.y < 0.2f, actor.name + " walks through " + barrier.parent.name);
                        }
                    }
                }

                previous = robot.position;
                Vector3 left = exit - robot.position;
                left.y = 0f;
                reachedExit = left.magnitude < 0.05f;
            }

            Assert.That(reachedExit, Is.True, "The robot reaches the exit in turn three");
            Assert.That(recorded[0].Count, Is.EqualTo(4));
            Assert.That(recorded[1].Count, Is.EqualTo(7));
            Assert.That(repeated[0], Is.EqualTo(recorded[0]), "Echo 1 repeats turn one");
            Assert.That(repeated[1], Is.EqualTo(recorded[1]), "Echo 2 repeats turn two");
            Assert.That(moving / total, Is.LessThan(0.6f), "The robot steps from tile to tile and rests between steps");
        }

        private static void Visit(List<Vector2Int> cells, Transform actor)
        {
            var cell = new Vector2Int(Mathf.RoundToInt(actor.position.x), Mathf.RoundToInt(actor.position.z));
            if (cells.Count == 0 || cells[cells.Count - 1] != cell)
            {
                cells.Add(cell);
            }
        }

        [UnityTest]
        public IEnumerator OneEnvironmentIsShownAndTheMenuStaysOnScreen()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return null;
            Transform root = GameObject.Find("Menu3D").transform;
            Assert.That(root.Cast<Transform>().Count(t => t.name.StartsWith("Theme_") && t.gameObject.activeSelf), Is.EqualTo(1));

            var corners = new Vector3[4];
            foreach (string name in new[] { "Logo", "StartButton", "HowToPlayButton", "SelectLevelButton", "SettingsButton" })
            {
                ((RectTransform)GameObject.Find(name).transform).GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Assert.That(corner.x, Is.InRange(0f, Screen.width), name + " fits horizontally");
                    Assert.That(corner.y, Is.InRange(0f, Screen.height), name + " fits vertically");
                }
            }
        }

        [UnityTest]
        public IEnumerator TheButtonsFitOnAFourByThreeTablet()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Camera camera = Camera.main;
            camera.aspect = 4f / 3f;
            yield return null;
            yield return null;
            // The size of the menu's canvas on a 1440 x 1080 screen.
            var canvas = new Vector2(1663f, 1247f);
            Component layout = camera.GetComponent("MenuLayout");
            layout.GetType().GetMethod("Apply", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(layout, new object[] { canvas, camera.orthographicSize });
            foreach (string name in new[] { "StartButton", "HowToPlayButton", "SelectLevelButton", "SettingsButton" })
            {
                var button = (RectTransform)GameObject.Find(name).transform;
                var panel = (RectTransform)button.parent;
                float middle = panel.anchoredPosition.x + button.anchoredPosition.x * panel.localScale.x;
                float half = button.rect.width * 0.5f * panel.localScale.x;
                Assert.That(Mathf.Abs(middle) + half, Is.LessThan(canvas.x * 0.5f), name + " fits horizontally");
            }
        }
    }
}

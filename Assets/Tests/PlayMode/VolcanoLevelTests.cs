using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Levels 31-40, the volcano. Every level needs both clones: the solver behind docs/LEVELS_31_40.md searched every
    /// one-clone run and found none that reaches the exit. Each solution is written as one string per turn: a letter is a
    /// step, a dot waits for one beat, and a beat is long enough for a relaxed player.
    /// </summary>
    public class VolcanoLevelTests : CampaignInputTestFixture
    {
        private const float Beat = 0.33f;
        private const int First = 31;
        private const int Last = 40;

        private static readonly string[][] Solutions =
        {
            new[] { "AA...SAAA.WDDD", "..AASAAASS..SDDSDDD", "..AASAAASS.SDDSDDDDWWW" }, // 31
            new[] { "WWWAAWAAADSSSD", ".............WWW", "...........WWWDWWAA" }, // 32
            new[] { "WA...ASSDSSS", "....WAASSDS..SSDDD", "..WAASSDSSSDDDDWWWAWW" }, // 33
            new[] { "AAWAWWAAASSS", ".......AAWAWWDDWWW", ".......AAWAWWAAASSSDD" }, // 34
            new[] { "DW.......WA", "...DWWA...AWWDAD", "..DWWAAWWDWWWDWWWAA" }, // 35
            new[] { "WWWWDWAD.....SSA", "....WWWWWAAAASSDDS", "...WWWWWAAAASSDDSSSSD" }, // 36
            new[] { "S.SDD..AAW", "..SSDSA..AAWWW", "......SSDDDSSSAAA" }, // 37
            new[] { "AWAAWWWDDDSS", ".....AWAAWWWSSSD", "...AWAAWWWDDAAAWWDDWSD" }, // 38
            new[] { "A.....DWW....WS...SSA", "..SDDW.WWWWWDDDAS", "..SDDW.....WWWWWADSSSSSSAAWAAWWW" }, // 39
            new[] { "SAAWWWD", "......SASSWSA.A.DDWSWWD", "........SASSWSADWSWWWAAASS" }, // 40
        };

        private static int[] Levels => Enumerable.Range(First, Last - First + 1).ToArray();

        [UnityTest]
        public IEnumerator TheMenuOpensEveryVolcanoLevel()
        {
            foreach (int level in Levels)
            {
                yield return SelectFromMenu(level);
                Assert.That(Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Any(b => b.GetType().Name == "LevelExit"), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator KeyboardSolutionLeadsToTheNextLevel([ValueSource(nameof(Levels))] int level)
        {
            yield return PlayToTheEnd(level, false);
        }

        [UnityTest]
        public IEnumerator SwipesSolveTheFirstAndTheLastLevel([Values(First, Last)] int level)
        {
            yield return PlayToTheEnd(level, true);
        }

        /// <summary>The same last run does not reach the exit when the second clone was never recorded.</summary>
        [UnityTest]
        public IEnumerator TheLastTurnFailsWithOnlyTheFirstClone([ValueSource(nameof(Levels))] int level)
        {
            string[] turns = Solutions[level - First];
            yield return Play(level, false, turns[0], turns[2]);
            yield return new WaitForSeconds(1f);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Level_" + level));
            Assert.That(ResetManagerField("isLevelComplete"), Is.False, "One clone must not be enough.");
        }

        private IEnumerator PlayToTheEnd(int level, bool useTouch)
        {
            yield return Play(level, useTouch, Solutions[level - First]);
            yield return TimedSwitchTestUtil.WaitForScene("Level_" + level, level == Last ? "MainMenu" : "Level_" + (level + 1));
        }

        private IEnumerator Play(int level, bool useTouch, params string[] turns)
        {
            yield return SceneManager.LoadSceneAsync("Level_" + level);
            yield return null;
            CreateInputDevice(useTouch);
            for (int turn = 0; turn < turns.Length; turn++)
            {
                if (turn > 0)
                {
                    yield return new WaitForSeconds(Beat);
                    yield return StartCloneTurn();
                }

                yield return PlayTurn(turns[turn], turn > 0 ? (float)ResetManagerField("turnRecordingStartTime") : Time.time);
            }
        }

        /// <summary>Steps follow one clock per turn, so input latency never adds up between the actors.</summary>
        private IEnumerator PlayTurn(string steps, float start)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] == '.')
                {
                    continue;
                }

                // Later turns begin with two quiet beats: StartCloneTurn needs them to see the board rewind.
                float due = start + i * Beat;
                while (Time.time < due)
                {
                    yield return null;
                }

                yield return Step((Key)Enum.Parse(typeof(Key), steps[i].ToString()));
            }
        }

        private static object ResetManagerField(string field)
        {
            MonoBehaviour manager = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "LevelResetManager");
            return manager.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
        }
    }
}

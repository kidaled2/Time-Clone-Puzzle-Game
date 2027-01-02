using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    /// <summary>Swipe directions, the frame rate rule, saved progress, CONTINUE and the settings screen.</summary>
    public sealed class MobileControlsAndProgressTests
    {
        private const string MusicKey = "MusicVolume";
        private const string EffectsKey = "EffectsVolume";
        private float savedMusic;
        private float savedEffects;
        private int savedVibration;
        private int savedBatterySaver;

        [SetUp]
        public void SetUp()
        {
            savedMusic = PlayerPrefs.GetFloat(MusicKey, -1f);
            savedEffects = PlayerPrefs.GetFloat(EffectsKey, -1f);
            savedVibration = PlayerPrefs.GetInt("Vibration", 1);
            savedBatterySaver = PlayerPrefs.GetInt("BatterySaver", 0);
            ProgressFileScope.StartEmpty();
        }

        [TearDown]
        public void TearDown()
        {
            Restore(MusicKey, savedMusic);
            Restore(EffectsKey, savedEffects);
            PlayerPrefs.SetInt("Vibration", savedVibration);
            PlayerPrefs.SetInt("BatterySaver", savedBatterySaver);
            ProgressFileScope.StartEmpty();
        }

        // Angles are degrees counter-clockwise from screen right. The tiles run at 35 degrees on screen.
        [TestCase(35f, 0f, 1f)]
        [TestCase(145f, -1f, 0f)]
        [TestCase(215f, 0f, -1f)]
        [TestCase(325f, 1f, 0f)]
        [TestCase(15f, 0f, 1f)]
        [TestCase(75f, 0f, 1f)]
        [TestCase(195f, 0f, -1f)]
        [TestCase(300f, 1f, 0f)]
        // Straight swipes keep the arrow key meaning, also when they drift a little.
        [TestCase(0f, 1f, 0f)]
        [TestCase(5f, 1f, 0f)]
        [TestCase(355f, 1f, 0f)]
        [TestCase(90f, 0f, 1f)]
        [TestCase(95f, 0f, 1f)]
        [TestCase(180f, -1f, 0f)]
        [TestCase(185f, -1f, 0f)]
        [TestCase(270f, 0f, -1f)]
        [TestCase(275f, 0f, -1f)]
        public void SwipeMovesAlongTheTilesOnScreen(float degrees, float x, float y)
        {
            object[] arguments = { Swipe(degrees, 100f), Vector2.zero };
            Assert.That(CallSwipe(arguments), Is.True);
            Assert.That((Vector2)arguments[1], Is.EqualTo(new Vector2(x, y)));
        }

        [Test]
        public void ShortTouchIsNotASwipe()
        {
            Assert.That(CallSwipe(new object[] { Swipe(35f, 20f), Vector2.zero }), Is.False);
        }

        [Test]
        public void CameraShowsTheTileDirectionsWhereTheSwipesExpectThem()
        {
            // The camera rule for every level: 45 degrees pitch, -45 degrees yaw.
            Quaternion camera = Quaternion.Inverse(Quaternion.Euler(45f, -45f, 0f));
            foreach (Vector2 move in new[] { Vector2.up, Vector2.left, Vector2.down, Vector2.right })
            {
                Vector3 onScreen = camera * new Vector3(move.x, 0f, move.y);
                object[] arguments = { new Vector2(onScreen.x, onScreen.y).normalized * 100f, Vector2.zero };
                Assert.That(CallSwipe(arguments), Is.True);
                Assert.That((Vector2)arguments[1], Is.EqualTo(move));
            }
        }

        [TestCase(60.000004, 60)]
        [TestCase(59.94, 60)]
        [TestCase(90.0, 90)]
        [TestCase(120.0, 60)]
        [TestCase(144.0, 72)]
        [TestCase(165.0, 83)]
        [TestCase(0.0, 60)]
        public void FrameRateDividesTheScreenRefreshRate(double refreshRate, int frameRate)
        {
            MethodInfo method = GameType("FrameRateBootstrap").GetMethod("FrameRateFor");
            Assert.That(method.Invoke(null, new object[] { refreshRate }), Is.EqualTo(frameRate));
        }

        [Test]
        public void ProgressSurvivesARestartAndKeepsTheBestTime()
        {
            Assert.That(Record("Level_3", 20f), Is.False, "A first time is not a new record.");
            Assert.That(Record("Level_3", 25f), Is.False);
            Assert.That(Record("Level_3", 12.5f), Is.True);
            Record("Level_4", -1f);
            ProgressFileScope.Reload();

            Assert.That(Completed("Level_3") && Completed("Level_4"), Is.True);
            Assert.That(Completed("Level_5"), Is.False);
            object[] best = { "Level_3", 0f };
            Assert.That(ProgressFileScope.Call("TryGetBestTime", best), Is.True);
            Assert.That((float)best[1], Is.EqualTo(12.5f).Within(0.001f));
            Assert.That(ProgressFileScope.Call("TryGetBestTime", "Level_4", 0f), Is.False);
        }

        [Test]
        public void ADamagedSaveFallsBackToTheBackup()
        {
            Record("Level_1", 10f);
            Record("Level_2", 10f);
            File.WriteAllText(ProgressFileScope.TestFile, "{ \"levels\": [ {");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not read"));
            ProgressFileScope.Reload();
            Assert.That(Completed("Level_1"), Is.True);
        }

        [Test]
        public void ContinueOpensTheNextUnfinishedLevel()
        {
            Assert.That(ContinueLevel(), Is.EqualTo(1));
            SetLastPlayed(3);
            Assert.That(ContinueLevel(), Is.EqualTo(3), "A level left halfway is opened again.");
            Record("Level_3", 10f);
            Assert.That(ContinueLevel(), Is.EqualTo(4));
            SetLastPlayed(40);
            Record("Level_40", 10f);
            Assert.That(ContinueLevel(), Is.EqualTo(1), "Skipped levels come after the last one.");
            for (int level = 1; level <= 40; level++)
            {
                Record("Level_" + level, 10f);
            }

            Assert.That(ContinueLevel(), Is.EqualTo(1), "Everything completed: start over.");
        }

        [UnityTest]
        public IEnumerator MenuShowsContinueAndSavedTimes()
        {
            Record("Level_1", 9.5f);
            SetLastPlayed(1);
            ProgressFileScope.Reload();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Assert.That(Text(Find("StartButton_Label")), Is.EqualTo("CONTINUE"));

            Find("SelectLevelButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            string label = string.Empty;
            foreach (Component text in Find("LevelButton_1").GetComponentsInChildren(TextType(), true))
            {
                label += Text(text.gameObject) + "|";
            }

            Assert.That(label, Does.Contain("BEST").And.Contain("9.5s"));
        }

        [UnityTest]
        public IEnumerator SettingsChangeAndKeepTheirValues([Values("MainMenu", "Level_9")] string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            if (scene != "MainMenu")
            {
                Find("PauseButton").GetComponent<Button>().onClick.Invoke();
            }

            Find("SettingsButton").GetComponent<Button>().onClick.Invoke();
            yield return null;
            var music = Find("MusicVolumeSlider").GetComponent<Slider>();
            var effects = Find("EffectsVolumeSlider").GetComponent<Slider>();
            Assert.That(music.gameObject.activeInHierarchy && effects.gameObject.activeInHierarchy, Is.True);
            music.value = 0.3f;
            effects.value = 0.6f;
            Assert.That(PlayerPrefs.GetFloat(MusicKey), Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(PlayerPrefs.GetFloat(EffectsKey), Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(Text(Find("ValueLabel")), Is.EqualTo("30%"));
            Assert.That(Text(Find("EffectsValueLabel")), Is.EqualTo("60%"));

            foreach (string key in new[] { "Vibration", "BatterySaver" })
            {
                var toggle = Find(key + "Toggle").GetComponent<Toggle>();
                var knob = (RectTransform)toggle.transform.Find("Track/Knob");
                bool before = toggle.isOn;
                float side = knob.anchoredPosition.x;
                toggle.isOn = !before;
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(before ? 0 : 1));
                Assert.That(knob.anchoredPosition.x, Is.EqualTo(-side).Within(0.01f), "The knob moves to the other side.");
            }

            GameObject panel = Find("SettingsPanel");
            panel.transform.Find("Card/BackButton").GetComponent<Button>().onClick.Invoke();
            Assert.That(panel.activeSelf, Is.False);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator ResettingProgressAsksFirstAndClearsEverything()
        {
            Record("Level_1", 9.5f);
            SetLastPlayed(2);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press("SettingsButton");
            Press("ResetProgressButton");
            Assert.That(Find("ResetConfirmation").activeInHierarchy, Is.True);
            Press("CancelResetButton");
            Assert.That(Find("ResetConfirmation").activeSelf, Is.False);
            Assert.That(Completed("Level_1"), Is.True, "Cancelling keeps the progress.");

            Press("ResetProgressButton");
            Press("ConfirmResetButton");
            yield return null;
            yield return null;
            Assert.That(Completed("Level_1"), Is.False);
            Assert.That(Text(Find("StartButton_Label")), Is.EqualTo("START"));
            Assert.That(Find("SettingsPanel").activeSelf, Is.False);
            ProgressFileScope.Reload();
            Assert.That(Completed("Level_1"), Is.False, "The old progress does not come back after a restart.");
        }

        private static void Press(string button)
        {
            Find(button).GetComponent<Button>().onClick.Invoke();
        }

        private static Vector2 Swipe(float degrees, float length)
        {
            return new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * length;
        }

        private static bool CallSwipe(object[] arguments)
        {
            Type type = GameType("TimeClone.Player.PlayerInputHandler");
            var holder = new GameObject("SwipeTest");
            try
            {
                return (bool)type.GetMethod("TryGetSwipeDirection", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(holder.AddComponent(type), arguments);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        private static bool Record(string scene, float seconds)
        {
            return (bool)ProgressFileScope.Call("RecordCompletion", scene, seconds);
        }

        private static bool Completed(string scene)
        {
            return (bool)ProgressFileScope.Call("IsCompleted", scene);
        }

        private static void SetLastPlayed(int level)
        {
            GameType("TimeClone.Level.GameProgress").GetProperty("LastPlayedLevel").SetValue(null, level);
        }

        private static int ContinueLevel()
        {
            return (int)GameType("TimeClone.UI.MainMenuManager").GetMethod("GetContinueLevel").Invoke(null, null);
        }

        private static GameObject Find(string name)
        {
            foreach (Transform transform in UnityEngine.Object.FindObjectsByType<Transform>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (transform.name == name)
                {
                    return transform.gameObject;
                }
            }

            Assert.Fail(name + " is missing.");
            return null;
        }

        private static string Text(GameObject target)
        {
            Component text = target.GetComponent(TextType());
            return (string)text.GetType().GetProperty("text").GetValue(text);
        }

        private static Type TextType()
        {
            return Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro", true);
        }

        private static Type GameType(string name)
        {
            return Type.GetType(name + ", Assembly-CSharp", true);
        }

        private static void Restore(string key, float value)
        {
            if (value < 0f)
            {
                PlayerPrefs.DeleteKey(key);
            }
            else
            {
                PlayerPrefs.SetFloat(key, value);
            }

            PlayerPrefs.Save();
        }
    }
}

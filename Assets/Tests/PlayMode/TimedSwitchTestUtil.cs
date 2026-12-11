using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TemporalEcho.Tests
{
    /// <summary>Reflection access to the TimedSwitch component (the test assembly cannot see Assembly-CSharp).</summary>
    internal static class TimedSwitchTestUtil
    {
        public static MonoBehaviour Find(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            Assert.That(go, Is.Not.Null, objectName + " is missing.");
            return go.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "TimedSwitch");
        }

        public static string State(MonoBehaviour timedSwitch)
        {
            return timedSwitch.GetType().GetProperty("State").GetValue(timedSwitch).ToString();
        }

        public static float Remaining(MonoBehaviour timedSwitch)
        {
            return (float)timedSwitch.GetType().GetProperty("Remaining").GetValue(timedSwitch);
        }

        public static float OpenDuration(MonoBehaviour timedSwitch)
        {
            return (float)timedSwitch.GetType().GetProperty("OpenDuration").GetValue(timedSwitch);
        }

        /// <summary>Game time of the latest press this turn (negative before any press).</summary>
        public static float PressTime(MonoBehaviour timedSwitch)
        {
            float since = (float)timedSwitch.GetType().GetProperty("TimeSincePress").GetValue(timedSwitch);
            return since < 0f ? -1f : Time.time - since;
        }

        public static void SetOpenDuration(MonoBehaviour timedSwitch, float seconds)
        {
            timedSwitch.GetType().GetField("openDuration", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(timedSwitch, seconds);
        }

        public static IEnumerator WaitUntilOpen(Collider door, float timeout)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (door.enabled && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(door.enabled, Is.False, door.name + " should open within " + timeout + " s.");
        }

        public static IEnumerator WaitForScene(string currentScene, string expectedScene, float timeout = 4f)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (SceneManager.GetActiveScene().name == currentScene && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(expectedScene));
        }
    }
}

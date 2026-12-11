using System.Collections;
using NUnit.Framework;
using UnityEngine;

namespace TemporalEcho.Tests
{
    /// <summary>Records the game time at which a condition first holds, checked every frame.</summary>
    public sealed class ConditionWatch : MonoBehaviour
    {
        private System.Func<bool> condition;

        public float Time { get; private set; } = -1f;

        public static ConditionWatch Start(System.Func<bool> condition)
        {
            var watch = new GameObject("ConditionWatch").AddComponent<ConditionWatch>();
            watch.condition = condition;
            watch.Check();
            return watch;
        }

        public bool Fired => Time >= 0f;

        public IEnumerator WaitFired(float timeout, string message)
        {
            float deadline = UnityEngine.Time.time + timeout;
            while (!Fired && UnityEngine.Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(Fired, Is.True, message);
        }

        private void Update()
        {
            Check();
        }

        private void Check()
        {
            if (Time < 0f && condition != null)
            {
                try
                {
                    if (condition())
                    {
                        Time = UnityEngine.Time.time;
                    }
                }
                catch (System.Exception)
                {
                    // The watched object may be gone after a scene change.
                }
            }
        }
    }
}

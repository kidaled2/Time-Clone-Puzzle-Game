using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TemporalEcho.Tests
{
    /// <summary>Reflection access to the LaserGate component (the test assembly cannot see Assembly-CSharp).</summary>
    internal static class LaserGateTestUtil
    {
        /// <summary>The gate on an emitter post, e.g. "CyanEmitter".</summary>
        public static MonoBehaviour Find(string emitterName)
        {
            GameObject go = GameObject.Find(emitterName);
            Assert.That(go, Is.Not.Null, emitterName + " is missing.");
            return go.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "LaserGate");
        }

        public static bool IsCut(MonoBehaviour gate)
        {
            return (bool)gate.GetType().GetProperty("IsCut").GetValue(gate);
        }

        public static string State(MonoBehaviour gate)
        {
            return gate.GetType().GetProperty("State").GetValue(gate).ToString();
        }

        public static int FirstCutIndex(MonoBehaviour gate)
        {
            return (int)gate.GetType().GetProperty("FirstCutIndex").GetValue(gate);
        }

        public static bool FirstCutIsBox(MonoBehaviour gate)
        {
            return (bool)gate.GetType().GetProperty("FirstCutIsBox").GetValue(gate);
        }

        public static int ActorCutters(MonoBehaviour gate)
        {
            return (int)gate.GetType().GetProperty("ActorCutterCount").GetValue(gate);
        }

        /// <summary>Index of beam cell (x, z), or -1.</summary>
        public static int BeamIndex(MonoBehaviour gate, int x, int z)
        {
            int count = (int)gate.GetType().GetProperty("BeamCellCount").GetValue(gate);
            var method = gate.GetType().GetMethod("GetBeamCell");
            for (int i = 0; i < count; i++)
            {
                var cell = (Vector2Int)method.Invoke(gate, new object[] { i });
                if (cell.x == x && cell.y == z)
                {
                    return i;
                }
            }

            return -1;
        }

        public static bool BoxAt(GameObject box, int x, int z)
        {
            Vector3 logical = TeleporterTestUtil.BoxLogical(box);
            return Mathf.RoundToInt(logical.x) == x && Mathf.RoundToInt(logical.z) == z;
        }

        public static void AssertBox(GameObject box, int x, int z)
        {
            Assert.That(BoxAt(box, x, z), Is.True,
                "Box should be at (" + x + "," + z + ") but is at " + TeleporterTestUtil.BoxLogical(box) + ".");
        }
    }
}

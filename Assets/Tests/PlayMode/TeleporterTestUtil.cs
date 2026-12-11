using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace TemporalEcho.Tests
{
    /// <summary>Reflection access to teleporter pads, boxes, clones and recordings (the test assembly cannot see Assembly-CSharp).</summary>
    internal static class TeleporterTestUtil
    {
        public static MonoBehaviour Pad(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            Assert.That(go, Is.Not.Null, objectName + " is missing.");
            return go.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "TeleporterPad");
        }

        public static string State(MonoBehaviour pad)
        {
            return pad.GetType().GetProperty("State").GetValue(pad).ToString();
        }

        public static int Occupants(MonoBehaviour pad)
        {
            return (int)pad.GetType().GetProperty("OccupantCount").GetValue(pad);
        }

        public static Vector3 BoxLogical(GameObject box)
        {
            Component component = box.GetComponent("PushableBox");
            return (Vector3)component.GetType().GetProperty("LogicalPosition").GetValue(component);
        }

        public static bool CloneFlag(GameObject clone, string property)
        {
            Component component = clone.GetComponent("CloneController");
            return (bool)component.GetType().GetProperty(property).GetValue(component);
        }

        /// <summary>Recorded frames of a finished turn (0-based), as (input, worldPosition) pairs.</summary>
        public static List<Vector3> RecordedPositions(int turn)
        {
            MonoBehaviour manager = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(b => b.GetType().Name == "LevelResetManager");
            var recordings = (IList)manager.GetType().GetField("allRecordings", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(manager);
            return Positions((IList)recordings[turn]);
        }

        /// <summary>Frames recorded so far in the current turn (turns with clones record from the turn start).</summary>
        public static List<Vector3> CurrentRecording(GameObject player)
        {
            MonoBehaviour recorder = player.GetComponents<MonoBehaviour>().First(b => b.GetType().Name == "MovementRecorder");
            return Positions((IList)recorder.GetType().GetMethod("GetRecordedFrames").Invoke(recorder, null));
        }

        public static IList TrailPoints(GameObject actor)
        {
            Component trail = actor.GetComponent("PlayerMovementTrailController");
            return (IList)trail.GetType().GetField("points", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(trail);
        }

        private static List<Vector3> Positions(IList frames)
        {
            var result = new List<Vector3>();
            foreach (object frame in frames)
            {
                result.Add((Vector3)frame.GetType().GetField("worldPosition").GetValue(frame));
            }

            return result;
        }
    }
}

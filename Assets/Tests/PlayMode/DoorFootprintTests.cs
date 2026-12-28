using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>A closed door blocks its own cell and never a neighbouring one, in every level of the build.</summary>
    public class DoorFootprintTests
    {
        // Same probe as the step code of the player, the clones and the box.
        private static readonly Vector3 ProbeHalfExtents = new Vector3(0.35f, 0.5f, 0.35f);
        private const float ProbeHeight = 0.3f;

        [UnityTest]
        public IEnumerator ClosedDoorsBlockOnlyTheirOwnCell()
        {
            int doorCount = 0;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string level = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (!level.StartsWith("Level_"))
                {
                    continue;
                }

                yield return SceneManager.LoadSceneAsync(i);
                Physics.SyncTransforms();
                foreach (MonoBehaviour door in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .Where(b => b.GetType().Name == "SlidingDoor"))
                {
                    doorCount++;
                    var doorCollider = door.GetComponent<BoxCollider>();
                    string label = level + " " + door.name;
                    Assert.That(doorCollider.enabled, Is.True, label + " starts closed.");
                    Assert.That(Blocks(doorCollider, Vector3.zero), Is.True, label + " blocks its own cell.");
                    foreach (Vector3 side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        Assert.That(Blocks(doorCollider, side), Is.False, label + " leaves the cell at " + side + " free.");
                    }
                }
            }

            Assert.That(doorCount, Is.GreaterThan(0));
        }

        private static bool Blocks(BoxCollider door, Vector3 offset)
        {
            Vector3 centre = door.transform.position + offset + Vector3.up * ProbeHeight;
            return Physics.OverlapBox(centre, ProbeHalfExtents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Contains(door);
        }
    }
}

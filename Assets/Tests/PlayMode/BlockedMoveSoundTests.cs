using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// A refused move plays a bump. Level_16 starts at (0,-2) with the board edge below, a gap above and a
    /// closed door at (2,-2).
    /// </summary>
    public class BlockedMoveSoundTests : CampaignInputTestFixture
    {
        private GameObject player;
        private AudioSource source;
        private Component controller;

        [UnityTest]
        public IEnumerator BoardEdgeGapAndClosedDoorPlayTheBump()
        {
            yield return Load();
            Assert.That(source.isPlaying, Is.False, "Nothing plays before the first input.");

            foreach (Key key in new[] { Key.S, Key.W })
            {
                yield return ExpectBump(key, 0);
            }

            yield return Move(Key.D);
            AssertCell(player, 1, -2);
            yield return ExpectBump(Key.D, 1);
        }

        [UnityTest]
        public IEnumerator BumpIsAboutAsLoudAsAStep()
        {
            yield return Load();
            // The bump is shorter and lower than a step, so it needs a slightly higher peak to sound as loud.
            float ratio = Loudest("bumpClips") * Field<float>("bumpVolume") / (Loudest("walkClips") * Field<float>("walkVolume"));
            Assert.That(ratio, Is.InRange(0.8f, 1.8f));
        }

        [UnityTest]
        public IEnumerator RepeatedBumpsLeaveTheRobotOnItsCell()
        {
            yield return Load();
            Transform visual = Field<Transform>("visualTransform");
            Vector3 rest = visual.localPosition;
            yield return MoveAt(Key.S, 6, 0.03f);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(visual.localPosition, rest), Is.LessThan(0.001f), "The robot drifted off its cell.");
        }

        [UnityTest]
        public IEnumerator ABumpRecoilsAwayFromTheObstacleWhicheverWayTheRobotFaces()
        {
            yield return Load();
            yield return Move(Key.D);
            Transform visual = Field<Transform>("visualTransform");
            Vector3 rest = visual.position;
            Vector3 furthest = Vector3.zero;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.D));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            float deadline = Time.time + 0.3f;
            while (Time.time < deadline)
            {
                Vector3 offset = visual.position - rest;
                if (offset.sqrMagnitude > furthest.sqrMagnitude) furthest = offset;
                yield return null;
            }

            Assert.That(furthest.x, Is.LessThan(-0.005f), "The door is to the right, so the recoil goes left.");
            Assert.That(Mathf.Abs(furthest.z), Is.LessThan(0.002f));
        }

        private IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Level_16");
            yield return null;
            CreateInputDevice(false);
            player = GameObject.FindWithTag("Player");
            source = player.GetComponent<AudioSource>();
            controller = player.GetComponent("PlayerMovementController");
        }

        private IEnumerator ExpectBump(Key key, int column)
        {
            source.Stop();
            yield return null;
            yield return MoveAt(key, 1, 0.05f);
            Assert.That(source.isPlaying, Is.True, key + " is refused and should be heard.");
            Assert.That(Field<int>("lastBumpClipIndex"), Is.GreaterThanOrEqualTo(0));
            yield return new WaitForSeconds(0.2f);
            AssertCell(player, column, -2);
        }

        private T Field<T>(string name)
        {
            FieldInfo field = controller.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return (T)field.GetValue(controller);
        }

        private float Loudest(string clips)
        {
            float peak = 0f;
            foreach (AudioClip clip in Field<AudioClip[]>(clips))
            {
                Assert.That(clip, Is.Not.Null, clips);
                var samples = new float[clip.samples * clip.channels];
                Assert.That(clip.GetData(samples, 0), Is.True);
                foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            Assert.That(peak, Is.GreaterThan(0.01f), clips + " should not be silent.");
            return peak;
        }
    }
}

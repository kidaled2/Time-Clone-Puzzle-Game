using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>
    /// The main menu tells the game's rule in three turns on a small board. The robot steps tile by tile and leaves a
    /// chevron for every recorded step; time rewinds, an echo appears and repeats exactly those steps, and by standing on
    /// its plate it opens the door the robot needs next. The robot reaches the exit in turn three, then the next level
    /// environment takes over. Positions are a pure function of the recorded track and the time, like a replay.
    /// </summary>
    public sealed class MenuBackdropShow : MonoBehaviour
    {
        /// <summary>
        /// One character per beat: W +z, S -z, A -x, D +x, '.' waits. Track n is walked live in turn n and by echo n
        /// afterwards. All start on the cell at this object's position.
        /// </summary>
        private static readonly string[] Tracks =
        {
            ".AAA..",          // to the cyan plate
            "..DDDWWW..",      // through the cyan door to the magenta plate
            "...WWW....WWWW."  // up to the magenta door, wait for the second echo, then to the exit
        };

        [Header("Environments")]
        [SerializeField] private Camera menuCamera;
        [SerializeField] private GameObject[] themes;
        [SerializeField] private Color[] clearColors;
        [SerializeField] private Image fade;
        [SerializeField, Min(0.05f)] private float fadeSeconds = 0.6f;

        [Header("Actors")]
        [SerializeField] private Transform robot;
        [SerializeField] private Transform[] echoes;
        [SerializeField] private Color[] echoColors;
        [Tooltip("One chevron per recorded step: all of track 1, then all of track 2.")]
        [SerializeField] private Transform[] marks;
        [SerializeField] private PressurePlate[] plates;
        [SerializeField] private SlidingDoor[] doors;

        [Header("Timing")]
        [SerializeField, Min(0.1f)] private float beatSeconds = 0.42f;
        [SerializeField, Min(0.05f)] private float stepSeconds = 0.16f;
        [SerializeField, Min(0.1f)] private float rewindSeconds = 1.1f;
        [SerializeField, Min(0f)] private float echoAppearSeconds = 0.5f;
        [SerializeField, Min(0f)] private float finishSeconds = 1.4f;
        [SerializeField, Min(0f)] private float turnDegreesPerSecond = 900f;

        private const float ActorY = 0.5f;
        private const float MarkY = 0.075f;
        private const float MarkPulseSeconds = 0.35f;

        private ActorSquashStretch[] squash;
        private PlayerMovementTrailController[] trails;
        private float[] markPulse;
        private bool[] markShown;
        private int[] firstMark;

        /// <summary>Index of the environment on screen: 0 lab, 1 city, 2 rainforest.</summary>
        public int ShownTheme { get; private set; }

        /// <summary>Turn being played, from 0; as many echoes are on the board.</summary>
        public int Turn { get; private set; }

        public bool IsRewinding { get; private set; }

        private void Start()
        {
            squash = new ActorSquashStretch[echoes.Length + 1];
            trails = new PlayerMovementTrailController[echoes.Length + 1];
            for (int i = 0; i < squash.Length; i++)
            {
                Transform actor = i < echoes.Length ? echoes[i] : robot;
                squash[i] = actor.GetComponent<ActorSquashStretch>();
                trails[i] = actor.GetComponent<PlayerMovementTrailController>();
            }

            PlaceMarks();
            int level = TimeClone.Level.GameProgress.LastPlayedLevel;
            ShowTheme(level > 0 ? Mathf.Clamp((level - 1) / 10, 0, themes.Length - 1) : 0);
            SetFade(0f);
            StartCoroutine(Run());
        }

        private void PlaceMarks()
        {
            markPulse = new float[marks.Length];
            markShown = new bool[marks.Length];
            firstMark = new int[echoes.Length];
            int next = 0;
            for (int k = 0; k < echoes.Length; k++)
            {
                firstMark[k] = next;
                Vector3 cell = Vector3.zero;
                foreach (char move in Tracks[k])
                {
                    Vector3 step = Direction(move);
                    if (step != Vector3.zero)
                    {
                        // On the seam between two slabs, so plates and doors stay clear.
                        marks[next].localPosition = cell + step * 0.5f + Vector3.up * MarkY;
                        marks[next].localRotation = Quaternion.LookRotation(step, Vector3.up);
                        cell += step;
                        next++;
                    }
                }
            }
        }

        private IEnumerator Run()
        {
            while (true)
            {
                ResetStory();
                for (int turn = 0; turn < Tracks.Length; turn++)
                {
                    Turn = turn;
                    yield return PlayTurn(turn);
                    if (turn < echoes.Length)
                    {
                        yield return Rewind(turn);
                    }
                }

                if (VFXManager.Instance != null)
                {
                    VFXManager.Instance.PlayLevelComplete(robot.position);
                }

                yield return Hold(finishSeconds);
                yield return FadeTo(1f);
                ShowTheme((ShownTheme + 1) % themes.Length);
                ResetStory();
                yield return FadeTo(0f);
            }
        }

        private void ResetStory()
        {
            Turn = 0;
            foreach (Transform echo in echoes)
            {
                echo.gameObject.SetActive(false);
            }

            for (int i = 0; i < marks.Length; i++)
            {
                markShown[i] = false;
            }

            PoseAll(0, 0f, true);
            trails[echoes.Length].ClearTrail();
            foreach (PressurePlate plate in plates)
            {
                plate.ResetPlate();
            }

            foreach (SlidingDoor door in doors)
            {
                door.Close();
            }
        }

        private IEnumerator PlayTurn(int turn)
        {
            float length = Tracks[turn].Length * beatSeconds;
            int beat = -1;
            for (float time = 0f; time < length; time += Time.deltaTime)
            {
                while (beat < (int)(time / beatSeconds))
                {
                    beat++;
                    for (int k = 0; k < turn; k++)
                    {
                        BeginStep(k, k, beat);
                    }

                    BeginStep(echoes.Length, turn, beat);
                }

                PoseAll(turn, time, false);
                yield return null;
            }

            PoseAll(turn, length, false);
        }

        private void BeginStep(int actor, int track, int beat)
        {
            string moves = Tracks[track];
            if (beat >= moves.Length || Direction(moves[beat]) == Vector3.zero)
            {
                return;
            }

            squash[actor].PlayStep(stepSeconds);
            if (track < echoes.Length)
            {
                int mark = firstMark[track];
                for (int i = 0; i < beat; i++)
                {
                    mark += Direction(moves[i]) != Vector3.zero ? 1 : 0;
                }

                // Shown when the live robot records the step, flashes again each time the echo repeats it.
                markShown[mark] = true;
                markPulse[mark] = Time.time;
            }
        }

        /// <summary>Runs the whole turn backwards at speed, then the echo steps out of the robot on the start cell.</summary>
        private IEnumerator Rewind(int turn)
        {
            IsRewinding = true;
            float length = Tracks[turn].Length * beatSeconds;
            for (float elapsed = 0f; elapsed < rewindSeconds; elapsed += Time.deltaTime)
            {
                PoseAll(turn, length * (1f - elapsed / rewindSeconds), false);
                yield return null;
            }

            PoseAll(turn, 0f, false);
            Transform echo = echoes[turn];
            echo.gameObject.SetActive(true);
            Pose(echo, turn, 0f, true);
            trails[turn].SetColor(echoColors[turn]);
            trails[turn].ClearTrail();
            squash[turn].PlayAppear();
            for (int i = 0; i < marks.Length; i++)
            {
                if (markShown[i] && i >= firstMark[turn])
                {
                    markPulse[i] = Time.time;
                }
            }

            if (VFXManager.Instance != null)
            {
                VFXManager.Instance.PlayCloneSpawn(echo.position, echoColors[turn]);
            }

            yield return Hold(echoAppearSeconds);
            IsRewinding = false;
        }

        private static IEnumerator Hold(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
            {
                yield return null;
            }
        }

        private void PoseAll(int turn, float time, bool snap)
        {
            for (int k = 0; k < turn; k++)
            {
                Pose(echoes[k], k, time, snap);
            }

            Pose(robot, turn, time, snap);
        }

        private void Pose(Transform actor, int track, float time, bool snap)
        {
            string moves = Tracks[track];
            Vector3 position = Vector3.up * ActorY;
            Vector3 facing = Vector3.zero;
            for (int beat = 0; beat < moves.Length; beat++)
            {
                Vector3 step = Direction(moves[beat]);
                if (step == Vector3.zero)
                {
                    continue;
                }

                float progress = (time - beat * beatSeconds) / stepSeconds;
                if (progress > 0f || facing == Vector3.zero)
                {
                    facing = step;
                }

                if (progress <= 0f)
                {
                    break;
                }

                position += step * Mathf.SmoothStep(0f, 1f, progress);
            }

            actor.localPosition = position;
            Transform visual = actor.GetChild(0);
            Quaternion rotation = Quaternion.LookRotation(facing, Vector3.up);
            visual.localRotation = snap
                ? rotation
                : Quaternion.RotateTowards(visual.localRotation, rotation, turnDegreesPerSecond * Time.deltaTime);
        }

        private static Vector3 Direction(char move)
        {
            switch (move)
            {
                case 'W': return Vector3.forward;
                case 'S': return Vector3.back;
                case 'A': return Vector3.left;
                case 'D': return Vector3.right;
                default: return Vector3.zero;
            }
        }

        private void LateUpdate()
        {
            for (int i = 0; i < marks.Length; i++)
            {
                float scale = 0f;
                if (markShown[i])
                {
                    float t = Mathf.Clamp01((Time.time - markPulse[i]) / MarkPulseSeconds);
                    scale = 1f + 0.7f * Mathf.Sin(Mathf.PI * t);
                }

                marks[i].localScale = Vector3.one * scale;
            }
        }

        private IEnumerator FadeTo(float target)
        {
            float start = fade.color.a;
            for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.deltaTime)
            {
                SetFade(Mathf.SmoothStep(start, target, elapsed / fadeSeconds));
                yield return null;
            }

            SetFade(target);
        }

        private void SetFade(float alpha)
        {
            Color color = fade.color;
            color.a = alpha;
            fade.color = color;
            fade.enabled = alpha > 0f;
        }

        private void ShowTheme(int index)
        {
            ShownTheme = index;
            for (int i = 0; i < themes.Length; i++)
            {
                themes[i].SetActive(i == index);
            }

            menuCamera.backgroundColor = clearColors[index];
        }
    }
}

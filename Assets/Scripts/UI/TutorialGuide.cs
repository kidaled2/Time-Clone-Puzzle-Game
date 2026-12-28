using TMPro;
using TimeClone.Player;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TimeClone.UI
{
    /// <summary>
    /// Step-by-step hints for the tutorial level. Each hint advances when the player does what it asks
    /// (first move, stepping on and off the plate, making a clone, reaching the exit), and the key names
    /// follow the input the player last used: keyboard keys on desktop, swipes and buttons on touch screens.
    /// The hint card sits along the bottom of the safe area, beside or above the CLONE button.
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        public const string CompletedPrefKey = "TemporalEcho.TutorialCompleted";

        public enum Step
        {
            Move,
            ReachPlate,
            StepOff,
            MakeClone,
            ReachExit,
            Complete,
        }

        private const int HintCount = 5;
        private const string Key = "<color=#40E6FF><b>";
        private const string Plate = "<color=#40E6FF><b>";
        private const string Exit = "<color=#59FF8C><b>";
        private const string Accent = "<color=#FFFFFF><b>";
        private const string End = "</b></color>";

        [Header("Gameplay")]
        [SerializeField] private PlayerMovementController player;
        [SerializeField] private PressurePlate plate;

        [Header("Hint Card")]
        [SerializeField] private RectTransform card;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI stepLabel;
        [SerializeField] private TextMeshProUGUI bodyLabel;
        [Tooltip("The card stays clear of this button: beside it on wide screens, above it on narrow ones.")]
        [SerializeField] private RectTransform cloneButton;

        [Header("Layout")]
        [SerializeField, Min(200f)] private float maxCardWidth = 1000f;
        [SerializeField, Min(0f)] private float margin = 16f;
        [SerializeField] private Vector2 textPadding = new Vector2(50f, 36f);
        [SerializeField, Min(0.01f)] private float revealDuration = 0.25f;

        private bool useTouchPrompts;
        private float shownAt = -1f;
        private Vector2 laidOutParentSize;

        public Step CurrentStep { get; private set; } = Step.Move;

        public static bool IsCompleted => PlayerPrefs.GetInt(CompletedPrefKey, 0) == 1;

        public static void MarkCompleted()
        {
            PlayerPrefs.SetInt(CompletedPrefKey, 1);
            PlayerPrefs.Save();
        }

        private void Awake()
        {
            useTouchPrompts = DetectTouchPreferred();
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerMovementController>();
            }

            if (plate == null)
            {
                plate = FindFirstObjectByType<PressurePlate>();
            }
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.OnMoveConfirmed += HandleMoveConfirmed;
            }

            LevelExit.LevelCompleted += HandleLevelCompleted;
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.OnMoveConfirmed -= HandleMoveConfirmed;
            }

            LevelExit.LevelCompleted -= HandleLevelCompleted;
        }

        private void Start()
        {
            ShowStep(Step.Move);
        }

        private void Update()
        {
            if (UpdateInputMode())
            {
                Refresh();
            }

            switch (CurrentStep)
            {
                case Step.ReachPlate:
                    if (CloneExists())
                    {
                        ShowStep(Step.ReachExit);
                    }
                    else if (plate != null && plate.IsActivated)
                    {
                        ShowStep(Step.StepOff);
                    }

                    break;
                case Step.StepOff:
                    if (CloneExists())
                    {
                        ShowStep(Step.ReachExit);
                    }
                    else if (plate != null && !plate.IsActivated)
                    {
                        ShowStep(Step.MakeClone);
                    }

                    break;
                case Step.MakeClone:
                    if (CloneExists())
                    {
                        ShowStep(Step.ReachExit);
                    }

                    break;
            }

            if (card != null && card.parent is RectTransform parent && parent.rect.size != laidOutParentSize)
            {
                Layout();
            }

            if (shownAt >= 0f && canvasGroup != null)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - shownAt) / revealDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                canvasGroup.alpha = eased;
                card.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, eased);
            }
        }

        private void HandleMoveConfirmed(Vector2 direction, Vector3 target)
        {
            if (CurrentStep == Step.Move)
            {
                ShowStep(Step.ReachPlate);
            }
        }

        private void HandleLevelCompleted()
        {
            MarkCompleted();
            CurrentStep = Step.Complete;
            if (card != null)
            {
                // The level-complete card takes over; keep the screen uncluttered.
                card.gameObject.SetActive(false);
            }
        }

        private void ShowStep(Step step)
        {
            CurrentStep = step;
            shownAt = Time.unscaledTime;
            Refresh();
        }

        private void Refresh()
        {
            if (card == null || CurrentStep == Step.Complete)
            {
                return;
            }

            if (stepLabel != null)
            {
                stepLabel.text = "TUTORIAL  " + ((int)CurrentStep + 1) + "/" + HintCount;
            }

            if (bodyLabel != null)
            {
                bodyLabel.text = GetHint(CurrentStep, useTouchPrompts);
            }

            Layout();
        }

        /// <summary>Hint text for a step, worded for touch or keyboard controls.</summary>
        public static string GetHint(Step step, bool touch)
        {
            switch (step)
            {
                case Step.Move:
                    return touch
                        ? Key + "SWIPE" + End + " diagonally, along the tiles, to move one tile."
                        : "Move one tile at a time with " + Key + "W A S D" + End + " or the " + Key + "ARROW KEYS" + End + ".";
                case Step.ReachPlate:
                    return "Your first move started the " + Accent + "RECORDING" + End + " and the " + Accent + "TIMER" + End +
                        " (top left). Walk onto the glowing " + Plate + "PLATE" + End + ".";
                case Step.StepOff:
                    return "The plate opens the " + Plate + "DOOR" + End +
                        ", but only while someone stands on it. Step off and watch it close.";
                case Step.MakeClone:
                    return "You can't hold the plate and walk through. Stand on it again, then " +
                        (touch ? "tap " + Key + "CLONE" + End : "press " + Key + "R" + End + " (or tap " + Key + "CLONE" + End + ")") +
                        ": time rewinds and this turn becomes a " + Accent + "CLONE" + End + ".";
                case Step.ReachExit:
                    return "Your clone repeats your moves with the same timing. Walk to the " + Exit + "EXIT" + End +
                        " while it holds the plate. Stuck? " + Key + "RESET" + End + " and " + Key + "PAUSE" + End + " are top right.";
                default:
                    return string.Empty;
            }
        }

        private static bool CloneExists()
        {
            return FindFirstObjectByType<CloneController>() != null;
        }

        private static bool DetectTouchPreferred()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null && Touchscreen.current != null)
            {
                return true;
            }
#endif
            return Application.isMobilePlatform;
        }

        /// <summary>Switches prompts to whichever input was used last. Returns true when the mode changed.</summary>
        private bool UpdateInputMode()
        {
            bool touch = useTouchPrompts;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            {
                touch = false;
            }
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                touch = true;
            }
#endif
            if (touch == useTouchPrompts)
            {
                return false;
            }

            useTouchPrompts = touch;
            return true;
        }

        private void Layout()
        {
            if (card == null || !(card.parent is RectTransform parent))
            {
                return;
            }

            Rect area = parent.rect;
            laidOutParentSize = area.size;
            if (area.width <= 0f || area.height <= 0f)
            {
                return;
            }

            // Clone button extents in the parent's space (it is anchored to the bottom-right corner).
            float buttonLeft = area.xMax;
            float buttonTop = area.yMin;
            if (cloneButton != null && cloneButton.gameObject.activeInHierarchy)
            {
                Vector3[] corners = new Vector3[4];
                cloneButton.GetWorldCorners(corners);
                Vector3 min = parent.InverseTransformPoint(corners[0]);
                Vector3 max = parent.InverseTransformPoint(corners[2]);
                buttonLeft = min.x;
                buttonTop = max.y;
            }

            // Centred card that fits between the screen edge and the clone button, or a full-width card above it.
            float besideWidth = 2f * Mathf.Min(buttonLeft - area.center.x, area.center.x - area.xMin) - 2f * margin;
            bool beside = besideWidth >= Mathf.Min(maxCardWidth, 520f);
            float width = beside
                ? Mathf.Min(maxCardWidth, besideWidth)
                : Mathf.Min(maxCardWidth, area.width - 2f * margin);
            float bottom = beside ? margin : (buttonTop - area.yMin) + margin;

            float textWidth = width - 2f * textPadding.x;
            float headerHeight = stepLabel != null ? stepLabel.fontSize * 1.3f : 0f;
            float bodyHeight = bodyLabel != null ? bodyLabel.GetPreferredValues(bodyLabel.text, textWidth, 0f).y : 0f;

            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0f);
            card.pivot = new Vector2(0.5f, 0f);
            card.anchoredPosition = new Vector2(0f, bottom);
            card.sizeDelta = new Vector2(width, headerHeight + bodyHeight + 2f * textPadding.y + 6f);

            if (stepLabel != null)
            {
                var header = (RectTransform)stepLabel.transform;
                header.anchorMin = new Vector2(0f, 1f);
                header.anchorMax = new Vector2(1f, 1f);
                header.pivot = new Vector2(0.5f, 1f);
                header.anchoredPosition = new Vector2(0f, -textPadding.y);
                header.sizeDelta = new Vector2(-2f * textPadding.x, headerHeight);
            }

            if (bodyLabel != null)
            {
                var body = (RectTransform)bodyLabel.transform;
                body.anchorMin = Vector2.zero;
                body.anchorMax = Vector2.one;
                body.pivot = new Vector2(0.5f, 0.5f);
                body.offsetMin = new Vector2(textPadding.x, textPadding.y);
                body.offsetMax = new Vector2(-textPadding.x, -(textPadding.y + headerHeight + 6f));
            }
        }
    }
}

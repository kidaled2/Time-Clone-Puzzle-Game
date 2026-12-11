using TimeClone.Player;
using UnityEngine;

/// <summary>
/// Facial animation for the player robot: random blinks while playing, a short wide-eyed look when a move
/// is blocked, and happy "^ ^" arcs from level completion until the next scene loads. Purely visual; it
/// only scales the eye meshes and swaps them for the happy arcs.
/// </summary>
public sealed class PlayerEyeExpressions : MonoBehaviour
{
    [SerializeField] private Transform leftEye;
    [SerializeField] private Transform rightEye;
    [SerializeField] private Renderer leftHappyEye;
    [SerializeField] private Renderer rightHappyEye;

    [Header("Blink")]
    [SerializeField] private Vector2 blinkInterval = new Vector2(2.5f, 5.5f);
    [SerializeField, Range(0f, 1f)] private float doubleBlinkChance = 0.2f;
    [SerializeField, Min(0.02f)] private float blinkDuration = 0.16f;
    [SerializeField, Range(0.02f, 1f)] private float closedScale = 0.1f;

    [Header("Surprise")]
    [SerializeField, Min(0.05f)] private float surpriseDuration = 0.4f;
    [SerializeField, Min(1f)] private float surpriseScale = 1.35f;

    [Header("Happy")]
    [SerializeField, Min(0f)] private float happyBounceSpeed = 9f;
    [SerializeField, Range(0f, 0.5f)] private float happyBounceAmount = 0.12f;

    private PlayerMovementController movement;
    private Vector3 leftRestScale;
    private Vector3 rightRestScale;
    private Vector3 happyRestScale;
    private float nextBlinkTime;
    private float blinkStartTime = -1f;
    private bool pendingDoubleBlink;
    private float surpriseStartTime = -1f;
    private float happyStartTime = -1f;

    public bool IsHappy => happyStartTime >= 0f;

    private void Awake()
    {
        movement = GetComponent<PlayerMovementController>();
        if (leftEye != null)
        {
            leftRestScale = leftEye.localScale;
        }

        if (rightEye != null)
        {
            rightRestScale = rightEye.localScale;
        }

        if (leftHappyEye != null)
        {
            happyRestScale = leftHappyEye.transform.localScale;
        }

        SetHappyVisible(false);
        ScheduleBlink();
    }

    private void OnEnable()
    {
        if (movement != null)
        {
            movement.OnMoveBlocked += PlaySurprise;
        }
    }

    private void OnDisable()
    {
        if (movement != null)
        {
            movement.OnMoveBlocked -= PlaySurprise;
        }
    }

    /// <summary>Wide eyes for a moment, e.g. after bumping into a wall.</summary>
    public void PlaySurprise()
    {
        if (!IsHappy)
        {
            surpriseStartTime = Time.time;
            blinkStartTime = -1f;
        }
    }

    /// <summary>Switches to happy arcs; they stay until the scene changes.</summary>
    public void PlayHappy()
    {
        happyStartTime = Time.time;
        SetHappyVisible(true);
    }

    private void Update()
    {
        float time = Time.time;
        if (IsHappy)
        {
            float bounce = 1f + Mathf.Abs(Mathf.Sin((time - happyStartTime) * happyBounceSpeed)) * happyBounceAmount;
            Vector3 scale = new Vector3(happyRestScale.x, happyRestScale.y * bounce, happyRestScale.z);
            if (leftHappyEye != null)
            {
                leftHappyEye.transform.localScale = scale;
            }

            if (rightHappyEye != null)
            {
                rightHappyEye.transform.localScale = scale;
            }

            return;
        }

        float openness = 1f;
        float widen = 1f;

        if (surpriseStartTime >= 0f)
        {
            float t = (time - surpriseStartTime) / surpriseDuration;
            if (t >= 1f)
            {
                surpriseStartTime = -1f;
                ScheduleBlink();
            }
            else
            {
                // Pop open quickly, then ease back.
                widen = 1f + (surpriseScale - 1f) * (t < 0.2f ? t / 0.2f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f));
            }
        }
        else if (blinkStartTime >= 0f)
        {
            float t = (time - blinkStartTime) / blinkDuration;
            if (t >= 1f)
            {
                blinkStartTime = -1f;
                if (pendingDoubleBlink)
                {
                    pendingDoubleBlink = false;
                    nextBlinkTime = time + 0.08f;
                }
                else
                {
                    ScheduleBlink();
                }
            }
            else
            {
                // Close faster than open, like a real blink.
                float closed = t < 0.4f ? t / 0.4f : 1f - (t - 0.4f) / 0.6f;
                openness = Mathf.Lerp(1f, closedScale, Mathf.SmoothStep(0f, 1f, closed));
            }
        }
        else if (time >= nextBlinkTime)
        {
            blinkStartTime = time;
            if (nextBlinkTime > 0f && !pendingDoubleBlink && Random.value < doubleBlinkChance)
            {
                pendingDoubleBlink = true;
            }
        }

        ApplyEyeScale(leftEye, leftRestScale, openness, widen);
        ApplyEyeScale(rightEye, rightRestScale, openness, widen);
    }

    private static void ApplyEyeScale(Transform eye, Vector3 rest, float openness, float widen)
    {
        if (eye != null)
        {
            eye.localScale = new Vector3(rest.x * widen, rest.y * openness * widen, rest.z);
        }
    }

    private void ScheduleBlink()
    {
        nextBlinkTime = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
    }

    private void SetHappyVisible(bool happy)
    {
        SetEyeVisible(leftEye, !happy);
        SetEyeVisible(rightEye, !happy);
        if (leftHappyEye != null)
        {
            leftHappyEye.enabled = happy;
        }

        if (rightHappyEye != null)
        {
            rightHappyEye.enabled = happy;
        }
    }

    private static void SetEyeVisible(Transform eye, bool visible)
    {
        if (eye == null)
        {
            return;
        }

        // Merged eyes (MergedPartsMesh on the head) have no renderer of their own: an inactive part is hidden.
        Renderer renderer = eye.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.enabled = visible;
        }
        else if (eye.gameObject.activeSelf != visible)
        {
            eye.gameObject.SetActive(visible);
        }
    }
}

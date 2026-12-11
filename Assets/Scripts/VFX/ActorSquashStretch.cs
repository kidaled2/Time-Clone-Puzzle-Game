using UnityEngine;

/// <summary>
/// Scale-only motion for the player and clones: a stretch on take-off and a squash on landing for each grid
/// step, and a slow breathe while idle. Only the visual root's scale changes, so position-based bumps,
/// rotation and colliders are unaffected. Volume is roughly preserved (x/z shrink as y grows).
/// </summary>
public class ActorSquashStretch : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;
    [SerializeField, Range(0f, 0.3f)] private float stretchAmount = 0.1f;
    [SerializeField, Range(0f, 0.3f)] private float squashAmount = 0.09f;
    [SerializeField, Range(0.1f, 0.9f)] private float takeOffPortion = 0.6f;
    [SerializeField, Range(0f, 0.1f)] private float breatheAmount = 0.018f;
    [SerializeField] private float breatheSpeed = 2.4f;
    [Tooltip("Very fast steps still get a readable squash: the effect never runs shorter than this.")]
    [SerializeField, Min(0.05f)] private float minimumStepDuration = 0.16f;

    private Vector3 restScale = Vector3.one;
    private float stepStartTime = -1f;
    private float stepDuration;
    private float appearStartTime = -1f;

    /// <summary>Seconds of the teleport arrival pulse (scale 0.6 to 1).</summary>
    public const float AppearDuration = 0.15f;
    private const float AppearStartScale = 0.6f;
    private float breathePhase;

    private void Awake()
    {
        if (visualRoot == null)
        {
            visualRoot = transform.Find("Character_Root");
        }

        if (visualRoot != null)
        {
            restScale = visualRoot.localScale;
        }

        // Clones spawn on the same cell; a per-instance phase keeps them from breathing in lockstep.
        breathePhase = Random.value * Mathf.PI * 2f;
    }

    private void OnDisable()
    {
        stepStartTime = -1f;
        appearStartTime = -1f;
        if (visualRoot != null)
        {
            visualRoot.localScale = restScale;
        }
    }

    /// <summary>Plays the teleport arrival: the visual grows from 0.6 to full size over 0.15 s. Input is not locked.</summary>
    public void PlayAppear()
    {
        appearStartTime = Time.time;
    }

    /// <summary>Plays one step's stretch-then-squash over the step duration (seconds).</summary>
    public void PlayStep(float duration)
    {
        stepStartTime = Time.time;
        stepDuration = Mathf.Max(minimumStepDuration, duration);
    }

    private void LateUpdate()
    {
        if (visualRoot == null)
        {
            return;
        }

        float stretch;
        if (stepStartTime >= 0f && Time.time - stepStartTime < stepDuration)
        {
            float t = (Time.time - stepStartTime) / stepDuration;
            stretch = t < takeOffPortion
                ? Mathf.Sin(Mathf.PI * t / takeOffPortion) * stretchAmount
                : -Mathf.Sin(Mathf.PI * (t - takeOffPortion) / (1f - takeOffPortion)) * squashAmount;
        }
        else
        {
            stepStartTime = -1f;
            stretch = Mathf.Sin(Time.time * breatheSpeed + breathePhase) * breatheAmount;
        }

        float appear = 1f;
        if (appearStartTime >= 0f)
        {
            float t = (Time.time - appearStartTime) / AppearDuration;
            if (t >= 1f)
            {
                appearStartTime = -1f;
            }
            else
            {
                appear = Mathf.Lerp(AppearStartScale, 1f, 1f - (1f - t) * (1f - t));
            }
        }

        float y = 1f + stretch;
        float xz = 1f / Mathf.Sqrt(y);
        visualRoot.localScale = new Vector3(restScale.x * xz, restScale.y * y, restScale.z * xz) * appear;
    }
}

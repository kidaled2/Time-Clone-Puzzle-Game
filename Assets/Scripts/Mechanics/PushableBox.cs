using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PushableBox : MonoBehaviour
{
    // Every enabled box, so a collapsing tile can find the box on its cell without a physics query.
    private static readonly List<PushableBox> ActiveBoxes = new List<PushableBox>(8);

    [Header("Settings")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private LayerMask wallLayerMask;
    [SerializeField] private Vector3 obstacleCheckHalfExtents = new Vector3(0.35f, 0.5f, 0.35f);
    [SerializeField] private float obstacleCheckVerticalOffset = 0.3f;

    [Header("Fall")]
    [Tooltip("Seconds the box takes to sink into a collapsed tile's hole before it leaves play.")]
    [SerializeField, Min(0.01f)] private float fallDuration = 0.3f;
    [SerializeField] private float fallDistance = 1f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] pushClips;
    [SerializeField, Min(0f)] private float pushVolume = 1f;

    [Header("Teleport")]
    [Tooltip("Seconds the box takes to appear on the twin pad after sliding onto a teleporter pad.")]
    [SerializeField, Min(0.01f)] private float appearDuration = 0.15f;

    private Vector3 originPosition;
    private Vector3 originScale;
    private Vector3 logicalPosition;
    private bool isMoving;
    private bool hasFallen;
    private Coroutine moveRoutine;
    private Coroutine fallRoutine;
    private int lastPushClipIndex = -1;
    private Collider[] colliders;
    private Renderer[] renderers;

    public float TopSurfaceY => transform.position.y + 0.5f;
    public float StandingY => transform.position.y + 1.0f;

    /// <summary>True once the box fell into a collapsed tile; it is out of play until the next turn reset.</summary>
    public bool HasFallen => hasFallen;

    /// <summary>
    /// Grid position the box occupies logically: the push target from the moment a push is accepted,
    /// so a box sliding onto a tile counts as on it for the whole slide (deterministic under replay).
    /// </summary>
    public Vector3 LogicalPosition => logicalPosition;

    private void Awake()
    {
        Vector3 position = transform.position;
        transform.position = new Vector3(
            Mathf.Round(position.x),
            position.y,
            Mathf.Round(position.z));

        originPosition = transform.position;
        originScale = transform.localScale;
        logicalPosition = originPosition;
        // Only parts enabled at spawn are toggled, so a reset never switches on something authored off.
        colliders = System.Array.FindAll(GetComponentsInChildren<Collider>(true), c => c.enabled);
        renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.enabled);
        TryAssignWallLayerIfUnset();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
    }

    private void OnEnable()
    {
        if (!ActiveBoxes.Contains(this))
        {
            ActiveBoxes.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveBoxes.Remove(this);
    }

    /// <summary>
    /// True when an in-play box's logical cell is (x, z) on the ground floor. Read-only, allocation-free.
    /// Used by <see cref="TimedSwitch"/> so a box in a timed door's cell keeps the door open.
    /// </summary>
    public static bool IsBoxAt(int x, int z, float maxY)
    {
        for (int i = 0; i < ActiveBoxes.Count; i++)
        {
            PushableBox box = ActiveBoxes[i];
            Vector3 logical = box.logicalPosition;
            if (!box.hasFallen
                && logical.y < maxY
                && Mathf.RoundToInt(logical.x) == x
                && Mathf.RoundToInt(logical.z) == z)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Drops every in-play box whose logical cell is (x, z) on the ground floor into the hole below it.
    /// Called by <see cref="CollapsingTile"/> at the moment it collapses.
    /// </summary>
    public static void DropBoxesAt(int x, int z, float groundFloorMaxY)
    {
        for (int i = 0; i < ActiveBoxes.Count; i++)
        {
            PushableBox box = ActiveBoxes[i];
            Vector3 logical = box.logicalPosition;
            if (!box.hasFallen
                && logical.y < groundFloorMaxY
                && Mathf.RoundToInt(logical.x) == x
                && Mathf.RoundToInt(logical.z) == z)
            {
                box.FallIntoHole();
            }
        }
    }

    /// <summary>
    /// Attempts to push the box one grid unit in the given world direction.
    /// Returns true if the push succeeded, false if blocked.
    /// </summary>
    public bool TryPush(Vector3 worldDirection)
    {
        if (isMoving || hasFallen)
        {
            return false;
        }

        // A box resting on a teleporter pad is locked there for the rest of the turn.
        if (logicalPosition.y < TeleporterPad.GroundFloorMaxY
            && TeleporterPad.IsPadCell(Mathf.RoundToInt(logicalPosition.x), Mathf.RoundToInt(logicalPosition.z)))
        {
            return false;
        }

        Vector3 targetPosition = new Vector3(
            Mathf.Round(transform.position.x + worldDirection.x),
            transform.position.y,
            Mathf.Round(transform.position.z + worldDirection.z));

        // A collapsed tile is a hole: the box cannot be pushed onto it (also checked logically, independent of
        // whether the tile's blocker collider was enabled earlier in this frame).
        if (CollapsingTile.IsHoleAt(targetPosition) || IsBlocked(targetPosition))
        {
            return false;
        }

        // A box pushed onto a pad lands on the twin; a busy twin refuses the push (and so the pusher's step).
        TeleportResult teleport = TeleporterPad.Resolve(targetPosition, out Vector3 destination);
        if (teleport == TeleportResult.Blocked)
        {
            return false;
        }

        Vector3 finalPosition = teleport == TeleportResult.Teleport ? destination : targetPosition;

        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
        }

        logicalPosition = finalPosition;
        if (teleport == TeleportResult.Teleport)
        {
            TeleporterPad.NotifyBoxTeleport(targetPosition);
        }

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayBoxPush(transform.position, worldDirection);
        }

        moveRoutine = StartCoroutine(MoveRoutine(targetPosition, finalPosition));
        PlayPushSound();
        return true;
    }

    /// <summary>
    /// Resets the box to its original spawn position. Called on turn/level reset.
    /// </summary>
    public void ResetBox()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        if (fallRoutine != null)
        {
            StopCoroutine(fallRoutine);
            fallRoutine = null;
        }

        isMoving = false;
        hasFallen = false;
        StopPushAudio();
        transform.position = originPosition;
        transform.localScale = originScale;
        logicalPosition = originPosition;
        SetInPlay(true);
        TeleporterPad.MarkDirty();
    }

    private void FallIntoHole()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        isMoving = false;
        hasFallen = true;

        // Out of play at once: no collider, so it neither blocks nor can be pushed or walked on.
        SetColliders(false);
        fallRoutine = StartCoroutine(FallRoutine());
    }

    private IEnumerator FallRoutine()
    {
        Vector3 start = transform.position;
        Vector3 end = new Vector3(logicalPosition.x, logicalPosition.y - fallDistance, logicalPosition.z);
        float elapsed = 0f;

        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            float eased = t * t;
            transform.position = Vector3.LerpUnclamped(start, end, eased);
            transform.localScale = originScale * (1f - 0.25f * eased);
            yield return null;
        }

        transform.position = end;
        SetRenderers(false);
        fallRoutine = null;
    }

    private void SetInPlay(bool inPlay)
    {
        SetColliders(inPlay);
        SetRenderers(inPlay);
    }

    private void SetColliders(bool enabled)
    {
        if (colliders == null)
        {
            return;
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = enabled;
            }
        }
    }

    private void SetRenderers(bool enabled)
    {
        if (renderers == null)
        {
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = enabled;
            }
        }
    }

    private IEnumerator MoveRoutine(Vector3 targetPosition, Vector3 finalPosition)
    {
        isMoving = true;

        float elapsed = 0f;
        float duration = 1f / moveSpeed;
        Vector3 start = transform.position;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(start, targetPosition, smoothT);
            yield return null;
        }

        transform.position = targetPosition;

        if (finalPosition != targetPosition)
        {
            // Teleported: placed on the twin, then grows back to size. The logical cell was the twin all along.
            transform.position = finalPosition;
            Physics.SyncTransforms();
            if (VFXManager.Instance != null)
            {
                VFXManager.Instance.PlayTeleport(finalPosition);
            }

            elapsed = 0f;
            while (elapsed < appearDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / appearDuration);
                transform.localScale = originScale * Mathf.Lerp(0.6f, 1f, 1f - (1f - t) * (1f - t));
                yield return null;
            }

            transform.localScale = originScale;
        }

        isMoving = false;
        moveRoutine = null;
    }

    private bool IsBlocked(Vector3 targetPosition)
    {
        Vector3 checkCenter = targetPosition + (Vector3.up * obstacleCheckVerticalOffset);
        return Physics.CheckBox(
            checkCenter,
            obstacleCheckHalfExtents,
            Quaternion.identity,
            wallLayerMask,
            QueryTriggerInteraction.Ignore);
    }

    private void TryAssignWallLayerIfUnset()
    {
        if (wallLayerMask.value != 0)
        {
            return;
        }

        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            wallLayerMask = 1 << wallLayer;
        }
    }

    private void PlayPushSound()
    {
        AudioClip clip = GetNextPushClip();
        if (audioSource == null || clip == null)
        {
            return;
        }

        audioSource.PlayOneShot(clip, pushVolume * TimeClone.Audio.SoundSettings.EffectsVolume);
    }

    private AudioClip GetNextPushClip()
    {
        if (pushClips == null || pushClips.Length == 0)
        {
            return null;
        }

        int clipIndex = 0;
        if (pushClips.Length > 1)
        {
            clipIndex = Random.Range(0, pushClips.Length);
            if (clipIndex == lastPushClipIndex)
            {
                clipIndex = (clipIndex + 1 + Random.Range(0, pushClips.Length - 1)) % pushClips.Length;
            }
        }

        lastPushClipIndex = clipIndex;
        return pushClips[clipIndex];
    }

    private void StopPushAudio()
    {
        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.8f, 0.5f, 0.2f, 0.5f);
        Gizmos.DrawCube(transform.position + (Vector3.up * 0.5f), Vector3.one * 0.9f);
        Gizmos.color = new Color(0.8f, 0.5f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(transform.position + (Vector3.up * 0.5f), Vector3.one * 0.9f);
    }
#endif
}

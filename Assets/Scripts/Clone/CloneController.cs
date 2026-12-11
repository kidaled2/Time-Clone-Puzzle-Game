using System.Collections;
using System.Collections.Generic;
using TimeClone.Recording;
using UnityEngine;

#if DOTWEEN
using DG.Tweening;
#endif

public class CloneController : MonoBehaviour, IActorTag
{
    [SerializeField] private MeshRenderer visualRenderer;
    [SerializeField] private MeshRenderer rimRenderer;
    [SerializeField] private MeshRenderer[] additionalBodyRenderers;
    [Tooltip("Glowing parts (eyes, antenna tip) that take the clone's rim colour.")]
    [SerializeField] private MeshRenderer[] glowRenderers;
    [SerializeField] private LayerMask wallLayerMask;
    [SerializeField] private Vector3 obstacleCheckHalfExtents = new Vector3(0.35f, 0.5f, 0.35f);
    [SerializeField, Min(0f)] private float obstacleCheckVerticalOffset = 0.3f;
    [SerializeField] private LayerMask groundLayerMask;
    [SerializeField] private float groundFloorY = 0.5f;
    [SerializeField] private float upperFloorY = 1.6f;
    [SerializeField] private float upperFloorThresholdY = 1.5f;

    [Header("Visual Polish")]
    [SerializeField] private float spawnOvershootScale = 1.15f;
    [SerializeField] private float spawnGrowDuration = 0.15f;
    [SerializeField] private float spawnSettleDuration = 0.1f;
    [SerializeField] private Color stepFlashColor = Color.cyan;
    [SerializeField] private float stepFlashDuration = 0.1f;

    // Shared overlap buffer: clone replay runs on the main thread, so one buffer serves every clone.
    private static readonly Collider[] OverlapHits = new Collider[16];

    private string actorId = "Clone_1";
    private List<MovementFrame> frames;
    private bool isReplaying;
    private float moveSpeed = 8f;

    // Replay state read by the status ring (CloneStatusRing). Plain fields: reading them allocates nothing.
    private float replayStartTime = -1f;
    private float replayDuration;
    private bool isStepping;
    private bool lastStepBlocked;
    private Vector3 blockedDirection;
    private bool replayFinished;
    private Material bodyRuntimeMaterial;
    private Vector3 spawnRestScale = Vector3.one;
    private Coroutine spawnRoutine;
    private float flashStartTime = -1f;
    private PlayerMovementTrailController movementTrail;
    private ActorSquashStretch squashStretch;

#if DOTWEEN
    private Tween spawnTween;
    private Tween flashTween;
#endif

    public string ActorId => actorId;

    /// <summary>Replay progress 0-1: 0 before the replay starts, 1 once the last recorded step has ended.</summary>
    public float Progress
    {
        get
        {
            if (replayFinished)
            {
                return 1f;
            }

            if (replayStartTime < 0f || replayDuration <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01((Time.time - replayStartTime) / replayDuration);
        }
    }

    /// <summary>True while the replay coroutine runs (including waits between recorded steps).</summary>
    public bool IsReplaying => isReplaying;

    /// <summary>True while a recorded step is being tweened.</summary>
    public bool IsStepping => isStepping;

    /// <summary>True while the replay waits after its last recorded step was skipped (wall, closed door, stuck box or off-route).</summary>
    public bool IsBlocked => isReplaying && !isStepping && lastStepBlocked;

    /// <summary>True once every recorded frame has been processed. The clone stays in place.</summary>
    public bool IsFinished => replayFinished;

    /// <summary>World direction of the last skipped step.</summary>
    public Vector3 BlockedDirection => blockedDirection;

    private void Awake()
    {
        TryAssignWallLayerIfUnset();
        TryAssignGroundLayerIfUnset();
        spawnRestScale = transform.localScale;
        squashStretch = GetComponent<ActorSquashStretch>();
        movementTrail = GetComponent<PlayerMovementTrailController>();
        if (movementTrail == null)
        {
            movementTrail = gameObject.AddComponent<PlayerMovementTrailController>();
        }
    }

    private void Start()
    {
        PlaySpawnAnimation();
    }

    private void OnDisable()
    {
        StopVisualTweens();
    }

    /// <summary>
    /// Initializes this clone with identity, frame data, visuals, and movement speed.
    /// </summary>
    public void Initialize(string actorId, List<MovementFrame> frames, Material bodyMat, Material rimMat, float moveSpeed)
    {
        this.actorId = actorId;
        this.frames = frames;
        this.moveSpeed = Mathf.Max(0.01f, moveSpeed);

        if (bodyMat != null)
        {
            movementTrail.SetColor(bodyMat.color);
        }

        // bodyMat is owned by LevelResetManager (one per clone slot), so renderers share it
        // instead of creating per-renderer copies on every spawn.
        if (bodyMat != null)
        {
            bodyRuntimeMaterial = bodyMat;

            if (visualRenderer != null)
            {
                visualRenderer.sharedMaterial = bodyMat;
            }

            if (additionalBodyRenderers != null)
            {
                for (int i = 0; i < additionalBodyRenderers.Length; i++)
                {
                    if (additionalBodyRenderers[i] != null)
                    {
                        additionalBodyRenderers[i].sharedMaterial = bodyMat;
                    }
                }
            }
        }

        if (rimMat != null)
        {
            // The hologram shader draws the rim itself; the rim material still supplies the step flash colour.
            if (rimRenderer != null)
            {
                rimRenderer.sharedMaterial = rimMat;
            }

            if (glowRenderers != null)
            {
                for (int i = 0; i < glowRenderers.Length; i++)
                {
                    if (glowRenderers[i] != null)
                    {
                        glowRenderers[i].sharedMaterial = rimMat;
                    }
                }
            }

            stepFlashColor = rimMat.HasProperty("_EmissionColor")
                ? rimMat.GetColor("_EmissionColor")
                : rimMat.color;
        }
    }

    /// <summary>
    /// Starts replaying the recorded movement frames for this clone.
    /// </summary>
    public void StartReplay()
    {
        if (isReplaying || frames == null || frames.Count == 0)
        {
            return;
        }

        StartCoroutine(ReplayCoroutine());
    }

    /// <summary>
    /// Stops replaying movement for this clone.
    /// </summary>
    public void StopReplay()
    {
        StopAllCoroutines();
        isReplaying = false;
        isStepping = false;
    }

    private IEnumerator ReplayCoroutine()
    {
        isReplaying = true;
        replayFinished = false;
        lastStepBlocked = false;
        replayStartTime = Time.time;
        replayDuration = frames[frames.Count - 1].timestamp + 1f / moveSpeed;

        for (int i = 0; i < frames.Count; i++)
        {
            MovementFrame frame = frames[i];

            float waitUntil = replayStartTime + frame.timestamp;
            while (Time.time < waitUntil)
            {
                yield return null;
            }

            Vector3 isoDirection = GetIsometricDirection(frame.inputDirection);
            if (isoDirection == Vector3.zero)
            {
                continue;
            }

            Vector3 target = frame.worldPosition;

            // A clone only takes the recorded step when it starts from the recorded previous cell.
            // After a blocked step the clone waits in place instead of jumping across the obstacle.
            if (!IsOneStepAway(target, isoDirection))
            {
                MarkStepBlocked(isoDirection);
                continue;
            }

            PushableBox box = GetBoxAt(target);
            if (box != null)
            {
                if (!CanWalkAcrossBox(box))
                {
                    bool pushed = box.TryPush(isoDirection);
                    if (!pushed)
                    {
                        MarkStepBlocked(isoDirection);
                        continue;
                    }
                }
            }
            else if (IsTargetBlocked(target))
            {
                MarkStepBlocked(isoDirection);
                continue;
            }

            // Same teleporter rule as the player: the recorded target is the pad, the twin is resolved here.
            Vector3 finalPosition = target;
            if (box == null)
            {
                TeleportResult teleport = TeleporterPad.Resolve(target, out Vector3 destination);
                if (teleport == TeleportResult.Blocked)
                {
                    MarkStepBlocked(isoDirection);
                    continue;
                }

                if (teleport == TeleportResult.Teleport)
                {
                    finalPosition = destination;
                }
            }

            lastStepBlocked = false;
            isStepping = true;
            CollapsingTile.NotifyActorStep(this, transform.position, finalPosition);
            TimedSwitch.NotifyActorStep(this, transform.position, finalPosition);
            LaserGate.NotifyActorStep(this, transform.position, finalPosition);
            TeleporterPad.NotifyActorStep(this, transform.position, finalPosition);

            PlayStepFlash();
            if (squashStretch != null)
            {
                squashStretch.PlayStep(1f / moveSpeed);
            }

            // The step is tweened inline (not a nested coroutine) so replay allocates nothing per step.
            float elapsed = 0f;
            float duration = 1f / moveSpeed;
            Vector3 start = transform.position;

            Vector3 direction = target - start;
            direction.y = 0f;
            if (direction != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                transform.position = Vector3.Lerp(start, target, smoothT);
                yield return null;
            }

            transform.position = target;
            if (finalPosition != target)
            {
                transform.position = finalPosition;
                Physics.SyncTransforms();
                movementTrail.ClearTrail();
                if (squashStretch != null)
                {
                    squashStretch.PlayAppear();
                }

                if (VFXManager.Instance != null)
                {
                    VFXManager.Instance.PlayTeleport(finalPosition);
                }
            }

            isStepping = false;
        }

        isReplaying = false;
        replayFinished = true;
    }

    private void MarkStepBlocked(Vector3 isoDirection)
    {
        lastStepBlocked = true;
        blockedDirection = isoDirection;
    }

    private bool IsOneStepAway(Vector3 target, Vector3 isoDirection)
    {
        Vector3 current = transform.position;
        return Mathf.RoundToInt(current.x) + Mathf.RoundToInt(isoDirection.x) == Mathf.RoundToInt(target.x)
            && Mathf.RoundToInt(current.z) + Mathf.RoundToInt(isoDirection.z) == Mathf.RoundToInt(target.z);
    }

    private Vector3 GetIsometricDirection(Vector2 input)
    {
        if (input == Vector2.up) return new Vector3(0f, 0f, 1f);
        if (input == Vector2.down) return new Vector3(0f, 0f, -1f);
        if (input == Vector2.left) return new Vector3(-1f, 0f, 0f);
        if (input == Vector2.right) return new Vector3(1f, 0f, 0f);
        return Vector3.zero;
    }

    private PushableBox GetBoxAt(Vector3 position)
    {
        Vector3 checkCenter = new Vector3(
            Mathf.Round(position.x),
            groundFloorY + obstacleCheckVerticalOffset,
            Mathf.Round(position.z));
        int hitCount = Physics.OverlapBoxNonAlloc(
            checkCenter,
            obstacleCheckHalfExtents,
            OverlapHits,
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            // TryGetComponent: a failed GetComponent allocates a placeholder in the Editor.
            if (!OverlapHits[i].TryGetComponent(out PushableBox box))
            {
                box = OverlapHits[i].GetComponentInParent<PushableBox>();
            }

            if (box != null)
            {
                return box;
            }
        }

        return null;
    }

    private bool CanWalkAcrossBox(PushableBox box)
    {
        return box != null
            && transform.position.y >= upperFloorThresholdY
            && GetBoxTopStandingY(box) > groundFloorY;
    }

    private float GetBoxTopStandingY(PushableBox box)
    {
        return box.StandingY;
    }

    /// <summary>
    /// Checks if there is a RampTile at the given position and input direction.
    /// Returns the ramp component if found and usable, null otherwise.
    /// </summary>
    private RampTile GetRampAt(Vector3 position, Vector2 inputDirection)
    {
        Collider[] hits = Physics.OverlapBox(
            position + (Vector3.up * 0.1f),
            new Vector3(0.4f, 0.3f, 0.4f),
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < hits.Length; i++)
        {
            RampTile ramp = hits[i].GetComponent<RampTile>();
            if (ramp == null)
            {
                ramp = hits[i].GetComponentInParent<RampTile>();
            }

            if (ramp != null && ramp.CanUse(inputDirection))
            {
                return ramp;
            }
        }

        return null;
    }

    /// <summary>
    /// Checks available floor tiles at target X/Z and resolves the correct target Y level.
    /// </summary>
    private float GetTargetFloorY(Vector3 targetXZ)
    {
        Vector3 upperCheck = new Vector3(targetXZ.x, upperFloorY + 0.1f, targetXZ.z);
        bool hasUpperTile = Physics.CheckBox(
            upperCheck,
            new Vector3(0.4f, 0.2f, 0.4f),
            Quaternion.identity,
            groundLayerMask,
            QueryTriggerInteraction.Ignore);

        if (hasUpperTile && transform.position.y >= upperFloorThresholdY)
        {
            return upperFloorY;
        }

        Vector3 groundCheck = new Vector3(targetXZ.x, 0.1f, targetXZ.z);
        bool hasGroundTile = Physics.CheckBox(
            groundCheck,
            new Vector3(0.4f, 0.2f, 0.4f),
            Quaternion.identity,
            groundLayerMask,
            QueryTriggerInteraction.Ignore);

        if (hasGroundTile)
        {
            return groundFloorY;
        }

        return transform.position.y;
    }

    private bool IsTargetBlocked(Vector3 targetPosition)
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

    private void TryAssignGroundLayerIfUnset()
    {
        if (groundLayerMask.value != 0)
        {
            return;
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer >= 0)
        {
            groundLayerMask = 1 << groundLayer;
        }
    }

    private void PlaySpawnAnimation()
    {
        StopSpawnAnimation();

#if DOTWEEN
        transform.localScale = Vector3.zero;
        spawnTween = DOTween.Sequence()
            .Append(transform.DOScale(spawnRestScale * spawnOvershootScale, spawnGrowDuration).SetEase(Ease.OutBack))
            .Append(transform.DOScale(spawnRestScale, spawnSettleDuration).SetEase(Ease.OutSine))
            .OnComplete(() => spawnTween = null);
#else
        spawnRoutine = StartCoroutine(SpawnRoutine());
#endif
    }

    private void PlayStepFlash()
    {
        if (bodyRuntimeMaterial == null)
        {
            return;
        }

#if DOTWEEN
        if (flashTween != null && flashTween.IsActive())
        {
            flashTween.Kill();
        }

        SetEmission(stepFlashColor);
        flashTween = DOTween.To(
                () => stepFlashColor,
                SetEmission,
                Color.black,
                stepFlashDuration)
            .SetEase(Ease.OutSine)
            .OnComplete(() => flashTween = null);
#else
        // Evaluated in LateUpdate rather than a coroutine, so a step flash allocates nothing.
        flashStartTime = Time.time;
        SetEmission(stepFlashColor);
#endif
    }

#if !DOTWEEN
    private void LateUpdate()
    {
        if (flashStartTime < 0f)
        {
            return;
        }

        float t = (Time.time - flashStartTime) / Mathf.Max(0.001f, stepFlashDuration);
        if (t >= 1f)
        {
            flashStartTime = -1f;
            SetEmission(Color.black);
            return;
        }

        SetEmission(Color.Lerp(stepFlashColor, Color.black, t));
    }
#endif

    private void SetEmission(Color color)
    {
        SetMaterialEmission(bodyRuntimeMaterial, color);
    }

    private static void SetMaterialEmission(Material material, Color color)
    {
        if (material == null)
        {
            return;
        }

        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color);
    }

    private void StopVisualTweens()
    {
        StopSpawnAnimation();

#if DOTWEEN
        if (flashTween != null && flashTween.IsActive())
        {
            flashTween.Kill();
            flashTween = null;
        }
#else
        flashStartTime = -1f;
#endif

        SetEmission(Color.black);
    }

    private void StopSpawnAnimation()
    {
#if DOTWEEN
        if (spawnTween != null && spawnTween.IsActive())
        {
            spawnTween.Kill();
            spawnTween = null;
        }
#else
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }
#endif
    }

#if !DOTWEEN
    private IEnumerator SpawnRoutine()
    {
        transform.localScale = Vector3.zero;
        yield return ScaleRoutine(Vector3.zero, spawnRestScale * spawnOvershootScale, spawnGrowDuration);
        yield return ScaleRoutine(transform.localScale, spawnRestScale, spawnSettleDuration);
        spawnRoutine = null;
    }

    private IEnumerator ScaleRoutine(Vector3 start, Vector3 target, float duration)
    {
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.001f, duration);

        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            transform.localScale = Vector3.LerpUnclamped(start, target, eased);
            yield return null;
        }

        transform.localScale = target;
    }
#endif
}







using System;
using System.Collections;
using UnityEngine;

#if DOTWEEN
using DG.Tweening;
#endif

namespace TimeClone.Player
{
    public sealed class PlayerMovementController : MonoBehaviour, IActorTag
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler inputHandler;
        [SerializeField] private Transform visualTransform;

        [Header("Movement")]
        [SerializeField, Min(0.01f)] private float gridStepDistance = 1f;
        [SerializeField, Min(0.01f)] private float movementSpeed = 8f;
        [SerializeField, Min(1f)] private float rotationSpeedDegreesPerSecond = 720f;
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField] private AudioSource movementAudioSource;
        [SerializeField] private AudioClip[] walkClips;
        [SerializeField, Min(0f)] private float walkVolume = 1f;

        [Header("Collision")]
        [SerializeField] private LayerMask wallLayerMask;
        [SerializeField] private Vector3 obstacleCheckHalfExtents = new Vector3(0.35f, 0.5f, 0.35f);
        [SerializeField, Min(0f)] private float obstacleCheckVerticalOffset = 0.3f;
        [SerializeField] private LayerMask groundLayerMask;
        [SerializeField] private float groundFloorY = 0.5f;
        [SerializeField] private float upperFloorY = 1.6f;
        [SerializeField] private float upperFloorThresholdY = 1.5f;

        [Header("Ramp Stand Correction")]
        [SerializeField, Min(0.01f)] private float rampMountDuration = 0.2f;


        [Header("Blocked Feedback")]
        [SerializeField] private bool playBlockedBump = true;
        [SerializeField, Min(0f)] private float bumpDistance = 0.08f;
        [SerializeField, Min(0.01f)] private float bumpDuration = 0.1f;
        [SerializeField] private AudioClip[] bumpClips;
        [Tooltip("Kept well below the walk volume: a refused move is a hint, not an event.")]
        [SerializeField, Range(0f, 1f)] private float bumpVolume = 0.72f;

        private bool isMoving;
        private Coroutine moveRoutine;
        private Coroutine bumpRoutine;
        private Coroutine rampCorrectionRoutine;

        private Rigidbody rb;
        private int lastWalkClipIndex = -1;
        private int lastBumpClipIndex = -1;

        public string ActorId => "Player";
        public event Action<Vector2, Vector3> OnMoveConfirmed;

        /// <summary>Raised when a move is refused by a wall, closed door or other blocker.</summary>
        public event Action OnMoveBlocked;

        /// <summary>Seconds one grid step takes.</summary>
        public float StepDuration => movementSpeed > 0f ? gridStepDistance / movementSpeed : 0f;

#if DOTWEEN
        private Tween movementTween;
        private Tween rotationTween;
        private Tween bumpTween;
#endif

        private void Awake()
        {
            SnapToGrid();

            if (inputHandler == null)
            {
                inputHandler = GetComponent<PlayerInputHandler>();
            }

            if (visualTransform == null)
            {
                visualTransform = transform;
            }

            rb = GetComponent<Rigidbody>();
            TryAssignWallLayerIfUnset();
            TryAssignGroundLayerIfUnset();

            if (movementAudioSource == null)
            {
                movementAudioSource = GetComponent<AudioSource>();
            }
        }

        private void OnEnable()
        {
            if (inputHandler != null)
            {
                inputHandler.OnMoveInput += HandleMoveInput;
            }
        }

        private void OnDisable()
        {
            if (inputHandler != null)
            {
                inputHandler.OnMoveInput -= HandleMoveInput;
            }

            StopMovement();
            StopBump();
            StopRampCorrection();
            StopMovementAudio();
            isMoving = false;
        }

        /// <summary>
        /// Sets the input handler source used for movement events.
        /// </summary>
        /// <param name="handler">The input handler that emits move directions.</param>
        public void SetInputHandler(PlayerInputHandler handler)
        {
            if (inputHandler == handler)
            {
                return;
            }

            if (isActiveAndEnabled && inputHandler != null)
            {
                inputHandler.OnMoveInput -= HandleMoveInput;
            }

            inputHandler = handler;

            if (isActiveAndEnabled && inputHandler != null)
            {
                inputHandler.OnMoveInput += HandleMoveInput;
            }
        }

        
        /// <summary>
        /// Starts a smooth root-height correction when entering a ramp tile.
        /// </summary>
        public void OnEnterRamp(float rampSurfaceY)
        {
            StopRampCorrection();
            rampCorrectionRoutine = StartCoroutine(SmoothYCorrection(rampSurfaceY, rampMountDuration, false));
        }

        /// <summary>
        /// Starts a smooth root-height correction when leaving a ramp tile toward ground level.
        /// </summary>
        public void OnExitRamp(float entryY)
        {
            StopRampCorrection();
            rampCorrectionRoutine = StartCoroutine(SmoothYCorrection(entryY, rampMountDuration, true));
        }

        /// <summary>
        /// Stops any active ramp correction and snaps the player root back to ground height.
        /// </summary>
        public void ResetRampCorrection()
        {
            StopRampCorrection();

            Vector3 position = GetCurrentPosition();
            MoveToPosition(new Vector3(position.x, groundFloorY, position.z));
        }

        /// <summary>
        /// Stops all active movement-related coroutines and clears the moving state.
        /// </summary>
        public void StopAllPlayerCoroutines()
        {
            StopMovement();
            StopBump();
            StopRampCorrection();
            isMoving = false;
        }

        /// <summary>
        /// Teleports the player to the given position and synchronizes both transform and rigidbody state.
        /// </summary>
        public void TeleportTo(Vector3 position)
        {
            StopAllPlayerCoroutines();
            StopMovementAudio();

            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                rb.position = position;
                rb.rotation = Quaternion.identity;
            }

            transform.position = position;
            transform.rotation = Quaternion.identity;
            if (TryGetComponent(out PlayerMovementTrailController movementTrail))
            {
                movementTrail.ClearTrail();
            }
        }

        private void HandleMoveInput(Vector2 inputDirection)
        {
            if (isMoving)
            {
                return;
            }

            Vector3 worldDirection = GetIsometricDirection(inputDirection);
            if (worldDirection.sqrMagnitude < Mathf.Epsilon)
            {
                return;
            }

            if (movementSpeed <= 0f || gridStepDistance <= 0f)
            {
                return;
            }

            Vector3 currentPosition = GetCurrentPosition();
            Vector3 targetPosition = currentPosition + (worldDirection * gridStepDistance);
            targetPosition = new Vector3(
                Mathf.Round(targetPosition.x),
                currentPosition.y,
                Mathf.Round(targetPosition.z));

            RampTile currentRamp = GetRampAtPosition(currentPosition);
            RampTile targetRamp = GetRampAtPosition(targetPosition);
            if (currentRamp != null && currentRamp.CanUse(inputDirection))
            {
                targetPosition.y = currentRamp.ExitY;
            }
            else if (currentRamp != null)
            {
                targetPosition.y = currentRamp.EntryY;
            }
            else if (targetRamp != null)
            {
                targetPosition.y = targetRamp.RampSurfaceY;
            }
            else
            {
                targetPosition.y = GetFloorYAtTarget(new Vector3(targetPosition.x, 0f, targetPosition.z), currentPosition.y);
            }

            PushableBox box = GetBoxAt(targetPosition);
            if (box != null)
            {
                if (CanWalkAcrossBox(box))
                {
                    targetPosition.y = GetBoxTopStandingY(box);
                }
                else
                {
                    bool pushed = box.TryPush(worldDirection);
                    if (!pushed)
                    {
                        TryPlayBlockedBump(worldDirection);
                        return;
                    }
                }
            }
            else if (IsBlocked(targetPosition))
            {
                TryPlayBlockedBump(worldDirection);
                return;
            }

            if (moveRoutine != null)
            {
                StopCoroutine(moveRoutine);
            }

            // A step onto a teleporter pad ends on its twin; a busy twin refuses the step like a closed door.
            Vector3 finalPosition = targetPosition;
            if (box == null)
            {
                TeleportResult teleport = TeleporterPad.Resolve(targetPosition, out Vector3 destination);
                if (teleport == TeleportResult.Blocked)
                {
                    TryPlayBlockedBump(worldDirection);
                    return;
                }

                if (teleport == TeleportResult.Teleport)
                {
                    finalPosition = destination;
                }
            }

            CollapsingTile.NotifyActorStep(this, currentPosition, finalPosition);
            TimedSwitch.NotifyActorStep(this, currentPosition, finalPosition);
            LaserGate.NotifyActorStep(this, currentPosition, finalPosition);
            TeleporterPad.NotifyActorStep(this, currentPosition, finalPosition);

            // The recording keeps the pad cell; a replaying clone resolves the twin itself.
            OnMoveConfirmed?.Invoke(inputDirection, targetPosition);
            StartMovement(targetPosition, worldDirection, finalPosition);
        }

        /// <summary>
        /// Returns a PushableBox at the given world position, or null if none found.
        /// </summary>
        private PushableBox GetBoxAt(Vector3 position)
        {
            Vector3 checkCenter = new Vector3(
                Mathf.Round(position.x),
                groundFloorY + obstacleCheckVerticalOffset,
                Mathf.Round(position.z));
            Collider[] hits = Physics.OverlapBox(
                checkCenter,
                obstacleCheckHalfExtents,
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                PushableBox box = hits[i].GetComponent<PushableBox>();
                if (box == null)
                {
                    box = hits[i].GetComponentInParent<PushableBox>();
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
            return box != null && GetCurrentPosition().y >= upperFloorThresholdY;
        }

        private float GetBoxTopStandingY(PushableBox box)
        {
            return box.StandingY;
        }


        private void StartMovement(Vector3 targetPosition, Vector3 worldDirection, Vector3 finalPosition)
        {
            if (movementSpeed <= 0f || gridStepDistance <= 0f)
            {
                return;
            }

            isMoving = true;
            PlayClip(walkClips, ref lastWalkClipIndex, walkVolume);

#if DOTWEEN
            StopMovement();

            float moveDuration = gridStepDistance / movementSpeed;
            Quaternion targetRotation = Quaternion.LookRotation(worldDirection, Vector3.up);

            if (rb != null)
            {
                movementTween = rb
                    .DOMove(targetPosition, moveDuration)
                    .SetEase(Ease.InOutSine)
                    .SetUpdate(useUnscaledTime)
                    .OnComplete(() =>
                    {
                        rb.MovePosition(targetPosition);
                        isMoving = false;
                        movementTween = null;
                    })
                    .OnKill(() => movementTween = null);
            }
            else
            {
                movementTween = transform
                    .DOMove(targetPosition, moveDuration)
                    .SetEase(Ease.InOutSine)
                    .SetUpdate(useUnscaledTime)
                    .OnComplete(() =>
                    {
                        transform.position = targetPosition;
                        isMoving = false;
                        movementTween = null;
                    })
                    .OnKill(() => movementTween = null);
            }

            StartRotationTween(targetRotation);
#else
            moveRoutine = StartCoroutine(MoveRoutine(targetPosition, worldDirection, finalPosition));
#endif
        }

        private IEnumerator MoveRoutine(Vector3 targetPosition, Vector3 worldDirection, Vector3 finalPosition)
        {
            Quaternion targetRotation = Quaternion.LookRotation(worldDirection, Vector3.up);
            FaceDirection(worldDirection);

            float elapsed = 0f;
            float duration = gridStepDistance / movementSpeed;
            Vector3 startPosition = GetCurrentPosition();

            while (elapsed < duration)
            {
                float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                Vector3 nextPosition = Vector3.Lerp(startPosition, targetPosition, smoothT);
                MoveToPosition(nextPosition);
                FaceDirection(worldDirection);

                yield return null;
            }

            if (finalPosition != targetPosition)
            {
                SnapTo(finalPosition);
            }
            else
            {
                MoveToPosition(targetPosition);
            }

            if (visualTransform != null)
            {
                visualTransform.rotation = targetRotation;
            }

            isMoving = false;
            moveRoutine = null;
        }

        /// <summary>
        /// Places the player on a teleport destination at the end of the step without stopping its routines:
        /// rigidbody and transform together (a pending MovePosition is redirected too), synced physics, no trail
        /// streak, and a short appear pulse on the visual.
        /// </summary>
        private void SnapTo(Vector3 position)
        {
            if (rb != null)
            {
                rb.position = position;
                rb.MovePosition(position);
            }

            transform.position = position;
            Physics.SyncTransforms();

            if (TryGetComponent(out PlayerMovementTrailController movementTrail))
            {
                movementTrail.ClearTrail();
            }

            if (TryGetComponent(out ActorSquashStretch squashStretch))
            {
                squashStretch.PlayAppear();
            }

            if (VFXManager.Instance != null)
            {
                VFXManager.Instance.PlayTeleport(position);
            }
        }

#if DOTWEEN
        private void StartRotationTween(Quaternion targetRotation)
        {
            if (visualTransform == null)
            {
                return;
            }

            if (rotationTween != null && rotationTween.IsActive())
            {
                rotationTween.Kill();
                rotationTween = null;
            }

            float angle = Quaternion.Angle(visualTransform.rotation, targetRotation);
            if (angle <= Mathf.Epsilon)
            {
                visualTransform.rotation = targetRotation;
                return;
            }

            float rotationDuration = Mathf.Max(0.01f, angle / rotationSpeedDegreesPerSecond);
            rotationTween = visualTransform
                .DORotateQuaternion(targetRotation, rotationDuration)
                .SetEase(Ease.OutSine)
                .SetUpdate(useUnscaledTime)
                .OnComplete(() => rotationTween = null)
                .OnKill(() => rotationTween = null);
        }
#endif

        /// <summary>
        /// Checks if there is a usable RampTile at the actor's CURRENT position.
        /// </summary>
        private RampTile GetRampAtPosition(Vector3 position)
        {
            Vector3 checkCenter = new Vector3(Mathf.Round(position.x), groundFloorY, Mathf.Round(position.z)) + (Vector3.up * 0.2f);
            Collider[] hits = Physics.OverlapBox(
                checkCenter,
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

                if (ramp != null)
                {
                    return ramp;
                }
            }

            return null;
        }

        /// <summary>
        /// Checks if there is a usable RampTile at the actor's CURRENT position.
        /// </summary>
        private RampTile GetRampAtCurrentPosition(Vector2 inputDirection)
        {
            RampTile ramp = GetRampAtPosition(GetCurrentPosition());
            if (ramp != null && ramp.CanUse(inputDirection))
            {
                return ramp;
            }

            return null;
        }

        /// <summary>
        /// When on upper floor, checks if there is an upper tile at the target x/z.
        /// If not, the actor drops to ground floor.
        /// </summary>
        private float GetFloorYAtTarget(Vector3 targetXZ, float currentY)
        {
            if (currentY >= upperFloorThresholdY)
            {
                PushableBox boxAtTarget = GetBoxAt(targetXZ);
                if (boxAtTarget != null)
                {
                    return GetBoxTopStandingY(boxAtTarget);
                }

                bool hasUpperTile = Physics.CheckBox(
                    new Vector3(targetXZ.x, (upperFloorY - groundFloorY) + 0.1f, targetXZ.z),
                    new Vector3(0.4f, 0.15f, 0.4f),
                    Quaternion.identity,
                    groundLayerMask,
                    QueryTriggerInteraction.Ignore);

                if (hasUpperTile)
                {
                    return upperFloorY;
                }

                bool hasGroundTile = Physics.CheckBox(
                    new Vector3(targetXZ.x, 0.1f, targetXZ.z),
                    new Vector3(0.4f, 0.15f, 0.4f),
                    Quaternion.identity,
                    groundLayerMask,
                    QueryTriggerInteraction.Ignore);

                if (hasGroundTile)
                {
                    return groundFloorY;
                }
            }

            return currentY;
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

        private Vector3 GetCurrentPosition()
        {
            return rb != null ? rb.position : transform.position;
        }

        private void MoveToPosition(Vector3 position)
        {
            if (rb != null)
            {
                rb.MovePosition(position);
                return;
            }

            transform.position = position;
        }

        private void FaceDirection(Vector3 worldDirection)
        {
            if (worldDirection == Vector3.zero || visualTransform == null)
            {
                return;
            }

            Quaternion targetRotation = Quaternion.LookRotation(worldDirection, Vector3.up);
            float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float maxDegrees = rotationSpeedDegreesPerSecond * deltaTime;
            visualTransform.rotation = Quaternion.RotateTowards(visualTransform.rotation, targetRotation, maxDegrees);
        }

        private Vector3 GetIsometricDirection(Vector2 input)
        {
            if (input == Vector2.up) return new Vector3(0f, 0f, 1f);
            if (input == Vector2.down) return new Vector3(0f, 0f, -1f);
            if (input == Vector2.left) return new Vector3(-1f, 0f, 0f);
            if (input == Vector2.right) return new Vector3(1f, 0f, 0f);
            return Vector3.zero;
        }

        private void SnapToGrid()
        {
            Vector3 pos = transform.position;
            transform.position = new Vector3(
                Mathf.Round(pos.x),
                pos.y,
                Mathf.Round(pos.z));
        }

        private void TryPlayBlockedBump(Vector3 worldDirection)
        {
            OnMoveBlocked?.Invoke();
            PlayClip(bumpClips, ref lastBumpClipIndex, bumpVolume);

            if (!playBlockedBump || bumpDistance <= 0f || visualTransform == null || visualTransform == transform)
            {
                return;
            }

            StartBlockedBump(worldDirection);
        }

        private void StartBlockedBump(Vector3 worldDirection)
        {
#if DOTWEEN
            StopBump();

            Vector3 startLocalPosition = visualTransform.localPosition;
            Vector3 localBumpOffset = visualTransform.InverseTransformDirection(-worldDirection).normalized * bumpDistance;
            Vector3 peakLocalPosition = startLocalPosition + localBumpOffset;
            float halfDuration = bumpDuration * 0.5f;

            bumpTween = DOTween.Sequence()
                .SetUpdate(useUnscaledTime)
                .Append(visualTransform.DOLocalMove(peakLocalPosition, halfDuration).SetEase(Ease.OutSine))
                .Append(visualTransform.DOLocalMove(startLocalPosition, halfDuration).SetEase(Ease.InSine))
                .OnComplete(() => bumpTween = null)
                .OnKill(() =>
                {
                    if (visualTransform != null)
                    {
                        visualTransform.localPosition = startLocalPosition;
                    }

                    bumpTween = null;
                });
#else
            if (bumpRoutine != null)
            {
                StopCoroutine(bumpRoutine);
            }

            bumpRoutine = StartCoroutine(BumpRoutine(worldDirection));
#endif
        }

        private IEnumerator BumpRoutine(Vector3 worldDirection)
        {
            Vector3 startLocalPosition = visualTransform.localPosition;
            Vector3 localBumpOffset = visualTransform.InverseTransformDirection(-worldDirection) * bumpDistance;
            Vector3 peakLocalPosition = startLocalPosition + localBumpOffset;

            float halfDuration = bumpDuration * 0.5f;
            float bumpSpeed = bumpDistance / Mathf.Max(halfDuration, 0.0001f);

            float elapsed = 0f;
            while (elapsed < halfDuration)
            {
                float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += deltaTime;
                float maxDistanceDelta = bumpSpeed * deltaTime;
                visualTransform.localPosition = Vector3.MoveTowards(visualTransform.localPosition, peakLocalPosition, maxDistanceDelta);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += deltaTime;
                float maxDistanceDelta = bumpSpeed * deltaTime;
                visualTransform.localPosition = Vector3.MoveTowards(visualTransform.localPosition, startLocalPosition, maxDistanceDelta);
                yield return null;
            }

            visualTransform.localPosition = startLocalPosition;
            bumpRoutine = null;
        }

        private void StopMovement()
        {
#if DOTWEEN
            if (movementTween != null && movementTween.IsActive())
            {
                movementTween.Kill();
            }

            if (rotationTween != null && rotationTween.IsActive())
            {
                rotationTween.Kill();
            }
#endif

            if (moveRoutine != null)
            {
                StopCoroutine(moveRoutine);
                moveRoutine = null;
            }
        }

        private void StopBump()
        {
#if DOTWEEN
            if (bumpTween != null && bumpTween.IsActive())
            {
                bumpTween.Kill();
            }
#endif

            if (bumpRoutine != null)
            {
                StopCoroutine(bumpRoutine);
                bumpRoutine = null;
            }
        }


        
        private void StopRampCorrection()
        {
            if (rampCorrectionRoutine != null)
            {
                StopCoroutine(rampCorrectionRoutine);
                rampCorrectionRoutine = null;
            }
        }

        private IEnumerator SmoothYCorrection(float targetY, float duration, bool skipIfAscending)
        {
            while (isMoving)
            {
                yield return null;
            }

            float startY = GetCurrentPosition().y;
            if (skipIfAscending && startY >= upperFloorThresholdY)
            {
                rampCorrectionRoutine = null;
                yield break;
            }

            if (Mathf.Approximately(startY, targetY))
            {
                rampCorrectionRoutine = null;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

                Vector3 position = GetCurrentPosition();
                MoveToPosition(new Vector3(position.x, Mathf.Lerp(startY, targetY, t), position.z));
                yield return null;
            }

            Vector3 finalPosition = GetCurrentPosition();
            MoveToPosition(new Vector3(finalPosition.x, targetY, finalPosition.z));
            rampCorrectionRoutine = null;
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

        /// <summary>Plays a random take, never the same one twice in a row.</summary>
        private void PlayClip(AudioClip[] clips, ref int lastIndex, float volume)
        {
            if (movementAudioSource == null || clips == null || clips.Length == 0)
            {
                return;
            }

            int index = 0;
            if (clips.Length > 1)
            {
                index = UnityEngine.Random.Range(0, clips.Length);
                if (index == lastIndex)
                {
                    index = (index + 1 + UnityEngine.Random.Range(0, clips.Length - 1)) % clips.Length;
                }
            }

            lastIndex = index;
            if (clips[index] != null)
            {
                movementAudioSource.PlayOneShot(clips[index], volume * TimeClone.Audio.SoundSettings.EffectsVolume);
            }
        }

        private void StopMovementAudio()
        {
            if (movementAudioSource != null)
            {
                movementAudioSource.Stop();
            }
        }
    }
}













using System;
using System.Collections;
using UnityEngine;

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
        private Vector3 visualRestPosition;
        private int lastWalkClipIndex = -1;
        private int lastBumpClipIndex = -1;

        public string ActorId => "Player";
        public event Action<Vector2, Vector3> OnMoveConfirmed;

        /// <summary>Raised when a move is refused by a wall, closed door or other blocker.</summary>
        public event Action OnMoveBlocked;

        /// <summary>Seconds one grid step takes.</summary>
        public float StepDuration => movementSpeed > 0f ? gridStepDistance / movementSpeed : 0f;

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

            visualRestPosition = visualTransform.localPosition;

            rb = GetComponent<Rigidbody>();
            wallLayerMask = ActorStep.MaskOrLayer(wallLayerMask, "Wall");
            groundLayerMask = ActorStep.MaskOrLayer(groundLayerMask, "Ground");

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

            Vector3 worldDirection = ActorStep.ToWorldDirection(inputDirection);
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

            RampTile currentRamp = ActorStep.FindRamp(currentPosition, groundFloorY);
            RampTile targetRamp = ActorStep.FindRamp(targetPosition, groundFloorY);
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

            PushableBox box = ActorStep.FindBox(targetPosition, groundFloorY + obstacleCheckVerticalOffset, obstacleCheckHalfExtents);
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
            else if (ActorStep.IsBlocked(targetPosition, obstacleCheckVerticalOffset, obstacleCheckHalfExtents, wallLayerMask))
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

            ActorStep.Notify(this, currentPosition, finalPosition);

            // The recording keeps the pad cell; a replaying clone resolves the twin itself.
            OnMoveConfirmed?.Invoke(inputDirection, targetPosition);
            StartMovement(targetPosition, worldDirection, finalPosition);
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

            moveRoutine = StartCoroutine(MoveRoutine(targetPosition, worldDirection, finalPosition));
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

        /// <summary>
        /// When on upper floor, checks if there is an upper tile at the target x/z.
        /// If not, the actor drops to ground floor.
        /// </summary>
        private float GetFloorYAtTarget(Vector3 targetXZ, float currentY)
        {
            if (currentY >= upperFloorThresholdY)
            {
                PushableBox boxAtTarget = ActorStep.FindBox(targetXZ, groundFloorY + obstacleCheckVerticalOffset, obstacleCheckHalfExtents);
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
            Haptics.Tap();
            PlayClip(bumpClips, ref lastBumpClipIndex, bumpVolume);

            if (!playBlockedBump || bumpDistance <= 0f || visualTransform == null || visualTransform == transform)
            {
                return;
            }

            StartBlockedBump(worldDirection);
        }

        private void StartBlockedBump(Vector3 worldDirection)
        {
            StopBump();

            bumpRoutine = StartCoroutine(BumpRoutine(worldDirection));
        }

        private IEnumerator BumpRoutine(Vector3 worldDirection)
        {
            // The offset lives in the parent's space, so the recoil points away from the obstacle whichever way the robot faces.
            Vector3 recoil = visualTransform.parent.InverseTransformDirection(-worldDirection) * bumpDistance;
            Vector3 peakLocalPosition = visualRestPosition + recoil;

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
                visualTransform.localPosition = Vector3.MoveTowards(visualTransform.localPosition, visualRestPosition, maxDistanceDelta);
                yield return null;
            }

            visualTransform.localPosition = visualRestPosition;
            bumpRoutine = null;
        }

        private void StopMovement()
        {
            if (moveRoutine != null)
            {
                StopCoroutine(moveRoutine);
                moveRoutine = null;
            }
        }

        private void StopBump()
        {
            if (bumpRoutine != null)
            {
                StopCoroutine(bumpRoutine);
                bumpRoutine = null;
                visualTransform.localPosition = visualRestPosition;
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


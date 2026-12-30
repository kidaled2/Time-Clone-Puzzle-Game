using System.Collections.Generic;
using TimeClone.Player;
using UnityEngine;

namespace TimeClone.Recording
{
    public sealed class MovementRecorder : MonoBehaviour
    {
        [SerializeField] private PlayerMovementController movementController;

        private readonly List<MovementFrame> recordedFrames = new List<MovementFrame>();
        private bool isRecording;
        private float recordingStartTime;

        /// <summary>True between StartRecording and StopRecording.</summary>
        public bool IsRecording => isRecording;

        private void Awake()
        {
            if (movementController == null)
            {
                movementController = GetComponent<PlayerMovementController>();
            }
        }

        private void OnEnable()
        {
            if (movementController != null)
            {
                movementController.OnMoveConfirmed += RecordFrame;
            }
        }

        private void OnDisable()
        {
            if (movementController != null)
            {
                movementController.OnMoveConfirmed -= RecordFrame;
            }
        }

        /// <summary>
        /// Starts recording movement frames.
        /// </summary>
        public void StartRecording()
        {
            recordedFrames.Clear();
            recordingStartTime = Time.time;
            isRecording = true;
        }

        /// <summary>
        /// Stops recording movement frames.
        /// </summary>
        public void StopRecording()
        {
            isRecording = false;
        }

        /// <summary>
        /// Clears all recorded movement frames.
        /// </summary>
        public void ClearRecording()
        {
            recordedFrames.Clear();
        }

        /// <summary>
        /// Returns a copy of all recorded movement frames.
        /// </summary>
        /// <returns>A new list containing all recorded frames.</returns>
        public List<MovementFrame> GetRecordedFrames()
        {
            return new List<MovementFrame>(recordedFrames);
        }

        private void RecordFrame(Vector2 inputDirection, Vector3 targetPosition)
        {
            if (!isRecording)
            {
                return;
            }

            recordedFrames.Add(new MovementFrame(Time.time - recordingStartTime, inputDirection, targetPosition));
        }
    }
}


using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TimeClone.Player
{
    public sealed class PlayerInputHandler : MonoBehaviour
    {
        [Header("Input Sources")]
        [SerializeField] private bool allowKeyboardInput = true;
        [SerializeField] private bool allowTouchInput = true;

        [Header("Touch")]
        [SerializeField, Min(1f)] private float minSwipeDistancePixels = 50f;
        [Tooltip("How far a straight sideways or up/down swipe may drift and still count as that arrow key.")]
        [SerializeField, Range(0f, 30f)] private float straightSwipeToleranceDegrees = 10f;

        [Header("State")]
        [SerializeField] private bool inputEnabled = true;

        // Pause owns its own block so resuming never re-enables input that gameplay
        // (turn transition, level completion) is still holding off.
        private bool inputPaused;
        private Vector2 touchStartPosition;
        private bool isTrackingSwipe;
        private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

        public event Action<Vector2> OnMoveInput;

        private void Update()
        {
            if (!inputEnabled || inputPaused)
            {
                return;
            }

            if (allowKeyboardInput && TryGetKeyboardDirection(out Vector2 keyboardDirection))
            {
                EmitMoveInput(keyboardDirection);
                return;
            }

            if (allowTouchInput)
            {
                ProcessTouchInput();
            }
        }

        /// <summary>
        /// Enables or disables move input dispatching.
        /// </summary>
        /// <param name="enabled">True to allow input, false to ignore input.</param>
        public void SetInputEnabled(bool enabled)
        {
            inputEnabled = enabled;
            if (!enabled)
            {
                isTrackingSwipe = false;
            }
        }

        /// <summary>
        /// Blocks or releases move input for the pause menu without changing the gameplay-owned enabled state.
        /// </summary>
        /// <param name="paused">True while the pause menu is open.</param>
        public void SetInputPaused(bool paused)
        {
            inputPaused = paused;
            if (paused)
            {
                isTrackingSwipe = false;
            }
        }

        private bool TryGetKeyboardDirection(out Vector2 direction)
        {
#if ENABLE_INPUT_SYSTEM
            if (TryGetInputSystemKeyboardDirection(out direction))
            {
                return true;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (TryGetLegacyKeyboardDirection(out direction))
            {
                return true;
            }
#endif

            direction = Vector2.zero;
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        private static bool TryGetInputSystemKeyboardDirection(out Vector2 direction)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                direction = Vector2.zero;
                return false;
            }

            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
            {
                direction = Vector2.up;
                return true;
            }

            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
            {
                direction = Vector2.down;
                return true;
            }

            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                direction = Vector2.left;
                return true;
            }

            if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                direction = Vector2.right;
                return true;
            }

            direction = Vector2.zero;
            return false;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        private static bool TryGetLegacyKeyboardDirection(out Vector2 direction)
        {
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                direction = Vector2.up;
                return true;
            }

            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                direction = Vector2.down;
                return true;
            }

            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                direction = Vector2.left;
                return true;
            }

            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                direction = Vector2.right;
                return true;
            }

            direction = Vector2.zero;
            return false;
        }
#endif

        private void ProcessTouchInput()
        {
#if ENABLE_INPUT_SYSTEM
            if (TryProcessInputSystemTouch())
            {
                return;
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            ProcessLegacyTouchInput();
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private bool TryProcessInputSystemTouch()
        {
            Touchscreen touchScreen = Touchscreen.current;
            if (touchScreen == null)
            {
                return false;
            }

            UnityEngine.InputSystem.Controls.TouchControl touch = touchScreen.primaryTouch;
            if (touch.press.wasPressedThisFrame)
            {
                touchStartPosition = touch.position.ReadValue();
                isTrackingSwipe = !IsOverInteractiveUI(touchStartPosition);
            }

            if (touch.press.wasReleasedThisFrame)
            {
                if (!isTrackingSwipe)
                {
                    return true;
                }

                isTrackingSwipe = false;
                Vector2 delta = touch.position.ReadValue() - touchStartPosition;
                if (TryGetSwipeDirection(delta, out Vector2 swipeDirection))
                {
                    EmitMoveInput(swipeDirection);
                }
            }

            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        private void ProcessLegacyTouchInput()
        {
            if (Input.touchCount == 0)
            {
                return;
            }

            Touch touch = Input.GetTouch(0);
            switch (touch.phase)
            {
                case UnityEngine.TouchPhase.Began:
                    touchStartPosition = touch.position;
                    isTrackingSwipe = !IsOverInteractiveUI(touchStartPosition);
                    break;
                case UnityEngine.TouchPhase.Ended:
                case UnityEngine.TouchPhase.Canceled:
                    if (!isTrackingSwipe)
                    {
                        break;
                    }

                    isTrackingSwipe = false;
                    Vector2 delta = touch.position - touchStartPosition;
                    if (!TryGetSwipeDirection(delta, out Vector2 swipeDirection))
                    {
                        break;
                    }

                    EmitMoveInput(swipeDirection);
                    break;
            }
        }
#endif

        /// <summary>
        /// The board is seen from its corner, so its four directions run diagonally on screen: up-right is W,
        /// up-left A, down-left S and down-right D. The player moves the way the finger moved. A straight swipe
        /// lies between two of them and keeps the arrow key meaning (up W, left A, down S, right D).
        /// </summary>
        private bool TryGetSwipeDirection(Vector2 swipeDelta, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (swipeDelta.magnitude < minSwipeDistancePixels)
            {
                return false;
            }

            float angle = Mathf.Atan2(swipeDelta.y, swipeDelta.x) * Mathf.Rad2Deg;
            int quarter = Mathf.FloorToInt(Mathf.Repeat(angle - straightSwipeToleranceDegrees, 360f) / 90f);
            switch (quarter)
            {
                case 0: direction = Vector2.up; break;
                case 1: direction = Vector2.left; break;
                case 2: direction = Vector2.down; break;
                default: direction = Vector2.right; break;
            }

            return true;
        }

        /// <summary>
        /// A touch that starts on a button belongs to the UI, so dragging off it never moves the player.
        /// </summary>
        private bool IsOverInteractiveUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            uiRaycastResults.Clear();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = screenPosition }, uiRaycastResults);
            for (int i = 0; i < uiRaycastResults.Count; i++)
            {
                GameObject hit = uiRaycastResults[i].gameObject;
                if (hit != null && hit.GetComponentInParent<Selectable>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void EmitMoveInput(Vector2 direction)
        {
            if (direction.sqrMagnitude < Mathf.Epsilon)
            {
                return;
            }

            OnMoveInput?.Invoke(direction);
        }
    }
}

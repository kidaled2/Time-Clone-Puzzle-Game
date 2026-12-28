using UnityEngine.InputSystem;

namespace TimeClone.UI
{
    /// <summary>
    /// Escape, which is also Android's back button. An action also sees a press and release inside one frame, as
    /// Android's back gesture sends them; Keyboard.escapeKey.wasPressedThisFrame misses those.
    /// </summary>
    public static class BackButton
    {
        private static InputAction action;

        public static bool WasPressedThisFrame
        {
            get
            {
                if (action == null)
                {
                    action = new InputAction("Back", InputActionType.Button, "<Keyboard>/escape");
                }

                if (!action.enabled)
                {
                    action.Enable();
                }

                return action.WasPressedThisFrame();
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TemporalEcho.Tests
{
    internal sealed class GameInputScope : IDisposable
    {
        private readonly InputSettings original;
        private readonly InputSettings.BackgroundBehavior originalBackgroundBehavior;
        private readonly InputSettings.EditorInputBehaviorInPlayMode originalEditorBehavior;

        private readonly GameObject resultPresser;

        /// <param name="continueAfterCompletion">
        /// Presses NEXT LEVEL (or MAIN MENU after the last level) on the completion card, as a player going on would.
        /// </param>
        public GameInputScope(bool continueAfterCompletion = true)
        {
            if (continueAfterCompletion)
            {
                resultPresser = new GameObject("ResultPresser", typeof(ResultPresser));
                UnityEngine.Object.DontDestroyOnLoad(resultPresser);
            }

            original = InputSystem.settings;
            originalBackgroundBehavior = original.backgroundBehavior;
            originalEditorBehavior = original.editorInputBehaviorInPlayMode;
            // Batch mode has no focused Game View. Route synthetic devices to the game anyway.
            // Keep the same settings object: Unity's reload snapshot can retain a temporary
            // clone after it is destroyed, breaking InputSystem initialization on the next run.
            original.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            original.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        public void Dispose()
        {
            if (resultPresser != null)
            {
                UnityEngine.Object.Destroy(resultPresser);
            }

            original.backgroundBehavior = originalBackgroundBehavior;
            original.editorInputBehaviorInPlayMode = originalEditorBehavior;
            InputSystem.settings = original;
        }
    }

    internal sealed class ResultPresser : MonoBehaviour
    {
        private void Update()
        {
            if (GameObject.Find("LevelCompletePanel") == null)
            {
                return;
            }

            GameObject button = GameObject.Find("NextLevelButton");
            if (button == null)
            {
                button = GameObject.Find("ResultMenuButton");
            }

            button.GetComponent<Button>().onClick.Invoke();
        }
    }
}

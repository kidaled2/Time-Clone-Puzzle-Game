using TMPro;
using TimeClone.Audio;
using TimeClone.Level;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>
    /// The settings screen of the main menu and the pause menu: two volumes, vibration, battery saver and, in the main
    /// menu only, resetting the progress after a confirmation. Every change applies and is kept at once.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TextMeshProUGUI valueLabel;
        [SerializeField] private Slider effectsSlider;
        [SerializeField] private TextMeshProUGUI effectsValueLabel;
        [SerializeField] private Toggle vibrationToggle;
        [SerializeField] private Toggle batterySaverToggle;
        [SerializeField] private TextMeshProUGUI versionLabel;
        [Tooltip("Asks before the progress is deleted. Empty in the pause menu.")]
        [SerializeField] private GameObject resetConfirmation;

        public bool IsOpen => panelRoot != null && panelRoot.activeInHierarchy;

        private void Awake()
        {
            if (panelRoot == null)
            {
                panelRoot = gameObject;
            }

            Bind(volumeSlider, OnMusicChanged);
            Bind(effectsSlider, OnEffectsChanged);
            vibrationToggle.onValueChanged.AddListener(OnVibrationChanged);
            batterySaverToggle.onValueChanged.AddListener(OnBatterySaverChanged);
            versionLabel.text = "VERSION " + Application.version;

            // Both are about phones; a computer has neither.
            bool isPhone = Application.isMobilePlatform || Application.isEditor;
            vibrationToggle.gameObject.SetActive(isPhone);
            batterySaverToggle.gameObject.SetActive(isPhone);
        }

        private void OnEnable()
        {
            SetConfirmationVisible(false);
            Display(volumeSlider, valueLabel, SoundSettings.MusicVolume);
            Display(effectsSlider, effectsValueLabel, SoundSettings.EffectsVolume);
            vibrationToggle.GetComponent<ToggleSwitch>().Show(DeviceSettings.Vibration);
            batterySaverToggle.GetComponent<ToggleSwitch>().Show(DeviceSettings.BatterySaver);
        }

        private void OnDisable()
        {
            PlayerPrefs.Save();
        }

        public void Show()
        {
            panelRoot.SetActive(true);
        }

        public void Hide()
        {
            panelRoot.SetActive(false);
        }

        /// <summary>The back button leaves the question first, then the screen.</summary>
        public void GoBack()
        {
            if (resetConfirmation != null && resetConfirmation.activeSelf)
            {
                SetConfirmationVisible(false);
            }
            else
            {
                Hide();
            }
        }

        public void OnResetPressed()
        {
            SetConfirmationVisible(true);
        }

        public void OnResetCancelled()
        {
            SetConfirmationVisible(false);
        }

        /// <summary>Deletes the completed levels and best times and reloads the menu, which shows both.</summary>
        public void OnResetConfirmed()
        {
            GameProgress.Clear();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetConfirmationVisible(bool visible)
        {
            if (resetConfirmation != null)
            {
                resetConfirmation.SetActive(visible);
            }
        }

        private void OnMusicChanged(float value)
        {
            SoundSettings.MusicVolume = value;
            MusicManager.RefreshVolume();
            Display(volumeSlider, valueLabel, value);
        }

        private void OnEffectsChanged(float value)
        {
            SoundSettings.EffectsVolume = value;
            Display(effectsSlider, effectsValueLabel, value);
        }

        private static void OnVibrationChanged(bool isOn)
        {
            DeviceSettings.Vibration = isOn;
            // Lets the player feel what was turned on.
            Haptics.Strong();
        }

        private static void OnBatterySaverChanged(bool isOn)
        {
            DeviceSettings.BatterySaver = isOn;
        }

        private static void Bind(Slider slider, UnityEngine.Events.UnityAction<float> changed)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(changed);
        }

        private static void Display(Slider slider, TextMeshProUGUI label, float value)
        {
            slider.SetValueWithoutNotify(value);
            label.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }
    }
}

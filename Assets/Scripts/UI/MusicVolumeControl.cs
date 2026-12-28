using TMPro;
using TimeClone.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>Opens and closes the audio panel and binds its music and effects sliders to the saved volumes.</summary>
    public sealed class MusicVolumeControl : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TextMeshProUGUI valueLabel;
        [SerializeField] private Slider effectsSlider;
        [SerializeField] private TextMeshProUGUI effectsValueLabel;

        public bool IsOpen => panelRoot != null && panelRoot.activeInHierarchy;

        private void Awake()
        {
            if (panelRoot == null)
            {
                panelRoot = gameObject;
            }

            Bind(volumeSlider, OnMusicChanged);
            Bind(effectsSlider, OnEffectsChanged);
        }

        private void OnEnable()
        {
            ShowSavedVolumes();
        }

        private void OnDisable()
        {
            SoundSettings.Save();
        }

        private void OnDestroy()
        {
            Unbind(volumeSlider, OnMusicChanged);
            Unbind(effectsSlider, OnEffectsChanged);
        }

        public void Show()
        {
            ShowSavedVolumes();
            SetPanelVisible(true);
        }

        public void Hide()
        {
            SetPanelVisible(false);
            SoundSettings.Save();
        }

        public void Toggle()
        {
            if (panelRoot == null || !panelRoot.activeSelf)
            {
                Show();
            }
            else
            {
                Hide();
            }
        }

        private void ShowSavedVolumes()
        {
            Display(volumeSlider, valueLabel, SoundSettings.MusicVolume);
            Display(effectsSlider, effectsValueLabel, SoundSettings.EffectsVolume);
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

        private static void Bind(Slider slider, UnityEngine.Events.UnityAction<float> changed)
        {
            if (slider != null)
            {
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.wholeNumbers = false;
                slider.onValueChanged.AddListener(changed);
            }
        }

        private static void Unbind(Slider slider, UnityEngine.Events.UnityAction<float> changed)
        {
            if (slider != null)
            {
                slider.onValueChanged.RemoveListener(changed);
            }
        }

        private static void Display(Slider slider, TextMeshProUGUI label, float value)
        {
            if (slider != null)
            {
                slider.SetValueWithoutNotify(value);
            }

            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        private void SetPanelVisible(bool visible)
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(visible);
            }
        }
    }
}

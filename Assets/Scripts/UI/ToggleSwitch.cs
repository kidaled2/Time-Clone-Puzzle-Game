using UnityEngine;
using UnityEngine.UI;

namespace TimeClone.UI
{
    /// <summary>Draws a Toggle as a sliding switch: the knob sits right on a coloured track when on, left when off.</summary>
    [RequireComponent(typeof(Toggle))]
    public sealed class ToggleSwitch : MonoBehaviour
    {
        [SerializeField] private Image track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Color onColor = Color.white;
        [SerializeField] private Color offColor = Color.gray;
        [SerializeField, Min(0f)] private float knobOffset = 24f;

        private void Awake()
        {
            GetComponent<Toggle>().onValueChanged.AddListener(Draw);
        }

        /// <summary>Shows a saved value without reporting a change.</summary>
        public void Show(bool isOn)
        {
            GetComponent<Toggle>().SetIsOnWithoutNotify(isOn);
            Draw(isOn);
        }

        private void Draw(bool isOn)
        {
            track.color = isOn ? onColor : offColor;
            knob.anchoredPosition = new Vector2(isOn ? knobOffset : -knobOffset, 0f);
        }
    }
}

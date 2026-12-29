using TimeClone.Ads;
using UnityEngine;

namespace TimeClone.UI
{
    /// <summary>
    /// The main menu's small links: the privacy policy, and the ad consent choices in countries that require them.
    /// </summary>
    public sealed class PrivacyLinks : MonoBehaviour
    {
        [SerializeField] private GameObject policyLink;
        [SerializeField] private GameObject adChoicesLink;

        private void Start()
        {
            Refresh();
            // Whether consent applies is only known once Google has answered.
            InvokeRepeating(nameof(Refresh), 1f, 1f);
        }

        private void Refresh()
        {
            SetVisible(policyLink, !string.IsNullOrEmpty(AdIds.PrivacyPolicyUrl));
            SetVisible(adChoicesLink, InterstitialAds.ConsentCanBeChanged);
        }

        public void OnPolicyPressed()
        {
            Application.OpenURL(AdIds.PrivacyPolicyUrl);
        }

        public void OnAdChoicesPressed()
        {
            InterstitialAds.ShowConsentOptions();
        }

        private static void SetVisible(GameObject link, bool visible)
        {
            if (link != null && link.activeSelf != visible)
            {
                link.SetActive(visible);
            }
        }
    }
}

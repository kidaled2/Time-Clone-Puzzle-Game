using System;
using System.Collections;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using TimeClone.UI;
using UnityEngine;

namespace TimeClone.Ads
{
    /// <summary>
    /// Asks for ad consent where the law requires it, keeps one interstitial ready and shows it after result screens when
    /// <see cref="InterstitialSchedule"/> allows. Without a connection the game simply continues.
    /// </summary>
    public sealed class InterstitialAds : MonoBehaviour
    {
        private const string CompletedLevelsKey = "LevelsSinceAd";
        private const float OpenTimeoutSeconds = 4f;
        private const float RetrySeconds = 60f;
        private const float AdLifetimeSeconds = 3300f; // Google discards loaded ads after an hour.

        private static InterstitialAds instance;

        private InterstitialSchedule schedule;
        private InterstitialAd ad;
        private float loadedAt;
        private bool started;
        private bool loading;
        private bool consentPending = true;
        private bool opened;
        private bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null || !Application.isMobilePlatform || Application.isEditor)
            {
                return;
            }

            var go = new GameObject("InterstitialAds");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<InterstitialAds>();
        }

        /// <summary>True where players must be able to change their ad consent later.</summary>
        public static bool ConsentCanBeChanged
        {
            get
            {
                return instance != null && ConsentInformation.PrivacyOptionsRequirementStatus
                    == PrivacyOptionsRequirementStatus.Required;
            }
        }

        /// <summary>True while consent or an ad is being fetched, which takes time from the game.</summary>
        public static bool IsLoading
        {
            get { return instance != null && instance.loading; }
        }

        public static void ShowConsentOptions()
        {
            if (instance != null)
            {
                ConsentForm.ShowPrivacyOptionsForm(error => LogError("Consent options", error));
            }
        }

        public static void CountCompletedLevel(string sceneName)
        {
            if (instance != null)
            {
                instance.schedule.CompleteLevel(LevelNumber(sceneName));
                instance.SaveSchedule();
            }
        }

        /// <summary>When an ad is due after the level's result screen and ready, shows it until it is closed.</summary>
        public static IEnumerator ShowIfDue(string sceneName)
        {
            if (instance != null
                && instance.schedule.IsDue(LevelNumber(sceneName), Time.realtimeSinceStartup)
                && instance.HasAd)
            {
                yield return instance.Show();
            }
        }

        private static int LevelNumber(string sceneName)
        {
            int level;
            LevelSelectPager.TryParseLevel(sceneName, LevelSelectPager.LevelScenePrefix, out level);
            return level;
        }

        private bool HasAd
        {
            get { return ad != null && Time.realtimeSinceStartup - loadedAt < AdLifetimeSeconds && ad.CanShowAd(); }
        }

        private void Awake()
        {
            // The consent answers arrive before MobileAds.Initialize would start the event queue.
            MobileAdsEventExecutor.Initialize();
            schedule = new InterstitialSchedule(Time.realtimeSinceStartup, PlayerPrefs.GetInt(CompletedLevelsKey, 0));
        }

        private void Start()
        {
            loading = true;
            ConsentInformation.Update(new ConsentRequestParameters(), updateError => MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                LogError("Consent update", updateError);
                if (updateError != null)
                {
                    consentPending = false;
                    StartAdsIfAllowed();
                    return;
                }

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                {
                    LogError("Consent form", formError);
                    consentPending = false;
                    StartAdsIfAllowed();
                }));
            }));

            // Players who already answered in an earlier session need not wait for the update.
            StartAdsIfAllowed();
        }

        private void StartAdsIfAllowed()
        {
            if (started)
            {
                return;
            }

            if (!ConsentInformation.CanRequestAds())
            {
                loading = consentPending;
                return;
            }

            started = true;
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.G });
            MobileAds.Initialize(status => MobileAdsEventExecutor.ExecuteInUpdate(Load));
        }

        private void Load()
        {
            Discard();
            loading = true;
            InterstitialAd.Load(AdIds.Interstitial, new AdRequest(), (loaded, error) => MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                loading = false;
                if (error != null || loaded == null)
                {
                    Debug.Log("Interstitial not loaded: " + (error != null ? error.GetMessage() : "no ad"));
                    Invoke(nameof(Load), RetrySeconds);
                    return;
                }

                Debug.Log("Interstitial ready");
                ad = loaded;
                loadedAt = Time.realtimeSinceStartup;
                Invoke(nameof(Load), AdLifetimeSeconds);
                loaded.OnAdFullScreenContentOpened += () => MobileAdsEventExecutor.ExecuteInUpdate(() => opened = true);
                loaded.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(() => opened = finished = true);
                loaded.OnAdFullScreenContentFailed += adError => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                {
                    Debug.Log("Interstitial not shown: " + adError.GetMessage());
                    finished = true;
                });
            }));
        }

        private IEnumerator Show()
        {
            CancelInvoke(nameof(Load));
            opened = finished = false;
            AudioListener.pause = true;
            ad.Show();

            // The game is suspended while the ad covers it; the timeout only guards against an ad that never opens.
            float deadline = Time.unscaledTime + OpenTimeoutSeconds;
            while (!finished && (opened || Time.unscaledTime < deadline))
            {
                yield return null;
            }

            AudioListener.pause = false;
            if (opened)
            {
                schedule.AdShown(Time.realtimeSinceStartup);
                SaveSchedule();
            }

            Load();
        }

        private void SaveSchedule()
        {
            PlayerPrefs.SetInt(CompletedLevelsKey, schedule.CompletedLevels);
        }

        private void Discard()
        {
            CancelInvoke(nameof(Load));
            if (ad != null)
            {
                ad.Destroy();
                ad = null;
            }
        }

        private static void LogError(string step, FormError error)
        {
            if (error != null)
            {
                Debug.Log(step + ": " + error.Message);
            }
        }
    }
}

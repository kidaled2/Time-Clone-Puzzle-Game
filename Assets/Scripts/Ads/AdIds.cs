namespace TimeClone.Ads
{
    /// <summary>
    /// AdMob identifiers. Every build uses Google's public test ads unless it is made with
    /// Temporal Echo/Release/Build Release (live ads); clicking live ads during development can get the account banned.
    /// </summary>
    public static class AdIds
    {
        public const string TestApp = "ca-app-pub-3940256099942544~3347511713";
        public const string TestInterstitial = "ca-app-pub-3940256099942544/1033173712";

        // From the AdMob console. The app id contains "~", the ad unit id contains "/".
        public const string LiveApp = "";
        public const string LiveInterstitial = "";

        /// <summary>Public address of the privacy policy. The menu link stays hidden while this is empty.</summary>
        public const string PrivacyPolicyUrl = "https://kidaled2.github.io/privacy.html";

#if TEMPORAL_ECHO_LIVE_ADS
        public const string Interstitial = LiveInterstitial;
#else
        public const string Interstitial = TestInterstitial;
#endif
    }
}

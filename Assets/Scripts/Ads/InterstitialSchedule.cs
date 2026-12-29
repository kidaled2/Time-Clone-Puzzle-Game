namespace TimeClone.Ads
{
    /// <summary>
    /// Decides when a completed level may be followed by a full-screen ad. Retries, the tutorial and the first levels
    /// never trigger one.
    /// </summary>
    public sealed class InterstitialSchedule
    {
        public const int FirstLevelsWithoutAds = 3;
        public const int LevelsBetweenAds = 3;
        public const float MinimumSecondsBetweenAds = 150f;

        private float lastAdTime;

        /// <summary>Levels completed since the last ad.</summary>
        public int CompletedLevels { get; private set; }

        /// <summary>Starting the game counts as an ad, so a session never opens with one.</summary>
        public InterstitialSchedule(float now, int completedLevels)
        {
            lastAdTime = now;
            CompletedLevels = completedLevels;
        }

        /// <summary>Counts a completed level (0 for the tutorial) and returns true when an ad is due after it.</summary>
        public bool CompleteLevel(int level, float now)
        {
            if (level <= FirstLevelsWithoutAds)
            {
                return false;
            }

            CompletedLevels++;
            return CompletedLevels >= LevelsBetweenAds && now - lastAdTime >= MinimumSecondsBetweenAds;
        }

        /// <summary>Only an ad that was really shown starts a new wait.</summary>
        public void AdShown(float now)
        {
            CompletedLevels = 0;
            lastAdTime = now;
        }
    }
}

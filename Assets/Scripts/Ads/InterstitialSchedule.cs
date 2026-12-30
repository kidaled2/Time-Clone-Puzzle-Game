namespace TimeClone.Ads
{
    /// <summary>
    /// Decides when the press that leaves a result screen may be followed by a full-screen ad. Only completed levels
    /// count towards one; the tutorial and the first levels never show one.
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

        /// <summary>Counts a completed level; 0 is the tutorial.</summary>
        public void CompleteLevel(int level)
        {
            if (level > FirstLevelsWithoutAds)
            {
                CompletedLevels++;
            }
        }

        /// <summary>True when an ad may follow the result screen of the given level.</summary>
        public bool IsDue(int level, float now)
        {
            return level > FirstLevelsWithoutAds && CompletedLevels >= LevelsBetweenAds && now - lastAdTime >= MinimumSecondsBetweenAds;
        }

        /// <summary>Only an ad that was really shown starts a new wait.</summary>
        public void AdShown(float now)
        {
            CompletedLevels = 0;
            lastAdTime = now;
        }
    }
}

using TimeClone.UI;
using UnityEngine;

namespace TimeClone.Level
{
    /// <summary>
    /// Players open the levels one by one. The editor and the test version (Temporal Echo/Release/Build Test Version)
    /// have every level open.
    /// </summary>
    public static class LevelLock
    {
#if UNITY_EDITOR || TEMPORAL_ECHO_TEST_VERSION
        private const bool OpenByDefault = true;
#else
        private const bool OpenByDefault = false;
#endif

        public static bool AllOpen { get; set; } = OpenByDefault;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllOpen = OpenByDefault;
        }

        /// <summary>A level opens when the one before it is completed, and stays open once completed itself.</summary>
        public static bool IsOpen(int level)
        {
            return AllOpen || level <= 1 || IsCompleted(level - 1) || IsCompleted(level);
        }

        private static bool IsCompleted(int level)
        {
            return GameProgress.IsCompleted(LevelSelectPager.LevelScenePrefix + level);
        }
    }
}

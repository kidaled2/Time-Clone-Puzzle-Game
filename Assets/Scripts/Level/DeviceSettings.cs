using UnityEngine;

namespace TimeClone.Level
{
    /// <summary>The player's saved choices about the phone itself: vibration and the battery saver.</summary>
    public static class DeviceSettings
    {
        private const string VibrationKey = "Vibration";
        private const string BatterySaverKey = "BatterySaver";

        public static bool Vibration
        {
            get { return PlayerPrefs.GetInt(VibrationKey, 1) == 1; }
            set { PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); }
        }

        /// <summary>Runs the game at half its normal frame rate.</summary>
        public static bool BatterySaver
        {
            get { return PlayerPrefs.GetInt(BatterySaverKey, 0) == 1; }
            set
            {
                PlayerPrefs.SetInt(BatterySaverKey, value ? 1 : 0);
                FrameRateBootstrap.Refresh();
            }
        }
    }
}

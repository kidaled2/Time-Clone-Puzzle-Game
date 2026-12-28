using UnityEngine;

namespace TimeClone.Audio
{
    /// <summary>
    /// The player's saved volume choices. Every gameplay and button sound multiplies its own level by
    /// <see cref="EffectsVolume"/>; <see cref="MusicManager"/> does the same with <see cref="MusicVolume"/>.
    /// Setters only store the value, so dragging a slider never writes to disk; call <see cref="Save"/> when done.
    /// </summary>
    public static class SoundSettings
    {
        private const string MusicVolumeKey = "MusicVolume";
        private const string EffectsVolumeKey = "EffectsVolume";
        private const float DefaultMusicVolume = 0.7f;
        private const float DefaultEffectsVolume = 1f;

        public static float MusicVolume
        {
            get { return Read(MusicVolumeKey, DefaultMusicVolume); }
            set { PlayerPrefs.SetFloat(MusicVolumeKey, Mathf.Clamp01(value)); }
        }

        public static float EffectsVolume
        {
            get { return Read(EffectsVolumeKey, DefaultEffectsVolume); }
            set { PlayerPrefs.SetFloat(EffectsVolumeKey, Mathf.Clamp01(value)); }
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        private static float Read(string key, float fallback)
        {
            return Mathf.Clamp01(PlayerPrefs.GetFloat(key, fallback));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TimeClone.Level
{
    /// <summary>
    /// The player's saved progress: completed levels, best times and the level played last. Kept as JSON in the
    /// app's data folder and keyed by scene name, so adding levels to the build never moves a record.
    /// </summary>
    public static class GameProgress
    {
        private const string FileName = "progress.json";

        [Serializable]
        private sealed class LevelRecord
        {
            public string scene;
            public bool completed;
            public float bestSeconds = -1f;
        }

        [Serializable]
        private sealed class SaveData
        {
            public int version = 1;
            public int lastPlayedLevel;
            public List<LevelRecord> levels = new List<LevelRecord>();
        }

        private static string filePath;
        private static SaveData data;

        /// <summary>Number of the last Level_N scene the player opened, or 0.</summary>
        public static int LastPlayedLevel
        {
            get { return Data.lastPlayedLevel; }
            set
            {
                if (Data.lastPlayedLevel != value)
                {
                    Data.lastPlayedLevel = value;
                    Write();
                }
            }
        }

        private static SaveData Data
        {
            get
            {
                if (data == null)
                {
                    data = Read(FilePath) ?? Read(FilePath + ".bak") ?? new SaveData();
                }

                return data;
            }
        }

        private static string FilePath
        {
            get { return filePath ?? (filePath = Path.Combine(Application.persistentDataPath, FileName)); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            filePath = null;
            data = null;
        }

        /// <summary>Reads and writes another file from now on (tests); null returns to the player's own file.</summary>
        public static void UseFile(string path)
        {
            filePath = path;
            data = null;
        }

        public static bool IsCompleted(string sceneName)
        {
            LevelRecord record = Find(sceneName);
            return record != null && record.completed;
        }

        public static bool TryGetBestTime(string sceneName, out float bestSeconds)
        {
            LevelRecord record = Find(sceneName);
            bestSeconds = record != null ? record.bestSeconds : -1f;
            return bestSeconds >= 0f;
        }

        public static bool TryGetBestTime(int buildIndex, out float bestSeconds)
        {
            return TryGetBestTime(
                Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(buildIndex)),
                out bestSeconds);
        }

        /// <summary>
        /// Marks the level completed and keeps the shorter time; a negative time only marks it. Returns true when
        /// an earlier best time was beaten.
        /// </summary>
        public static bool RecordCompletion(string sceneName, float elapsedSeconds)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                return false;
            }

            LevelRecord record = Find(sceneName);
            if (record == null)
            {
                record = new LevelRecord { scene = sceneName };
                Data.levels.Add(record);
            }

            bool hadBest = record.bestSeconds >= 0f;
            bool isFaster = elapsedSeconds >= 0f && (!hadBest || elapsedSeconds < record.bestSeconds);
            if (record.completed && !isFaster)
            {
                return false;
            }

            record.completed = true;
            if (isFaster)
            {
                record.bestSeconds = elapsedSeconds;
            }

            Write();
            return isFaster && hadBest;
        }

        /// <summary>Starts over: no completed levels, no best times and nothing to continue.</summary>
        public static void Clear()
        {
            data = new SaveData();
            Write();
            // The backup still holds the old progress and would bring it back after a read error.
            File.Delete(FilePath + ".bak");
        }

        private static LevelRecord Find(string sceneName)
        {
            foreach (LevelRecord record in Data.levels)
            {
                if (record.scene == sceneName)
                {
                    return record;
                }
            }

            return null;
        }

        private static SaveData Read(string path)
        {
            try
            {
                SaveData loaded = File.Exists(path) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(path)) : null;
                return loaded != null && loaded.levels != null ? loaded : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameProgress] Could not read " + path + ": " + exception.Message);
                return null;
            }
        }

        // Written beside the real file and swapped in, so a crash or a full disk never leaves a half-written save.
        private static void Write()
        {
            try
            {
                string temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(Data));
                if (File.Exists(FilePath))
                {
                    File.Copy(FilePath, FilePath + ".bak", true);
                    File.Delete(FilePath);
                }

                File.Move(temporary, FilePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GameProgress] Could not save progress: " + exception.Message);
            }
        }
    }
}

// GameProgress.cs - saved player progress: stars / best times / unlocks per level and the sound
// toggle.  Storage is abstracted behind ISaveBackend (Unity: PlayerPrefs; tests: in-memory).
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    /// <summary>Key/value integer storage (Unity: PlayerPrefs; tests: in-memory).</summary>
    public interface ISaveBackend
    {
        int GetInt(string key, int defaultValue);
        void SetInt(string key, int value);
        void Flush();
    }

    public sealed class MemorySaveBackend : ISaveBackend
    {
        readonly System.Collections.Generic.Dictionary<string, int> data = new System.Collections.Generic.Dictionary<string, int>();
        public bool Dirty;
        public int GetInt(string key, int defaultValue) { int v; return data.TryGetValue(key, out v) ? v : defaultValue; }
        public void SetInt(string key, int value) { data[key] = value; Dirty = true; }
        public void Flush() { Dirty = false; }
    }

    public sealed class GameProgress
    {
        readonly ISaveBackend backend;

        /// <summary>Number of levels in the loaded pack (Levels.Count).</summary>
        public int LevelCount { get { return Levels.Count; } }

        public GameProgress(ISaveBackend backend)
        {
            this.backend = backend;
        }

        public int LevelCountTotal { get { return Levels.Count; } }

        public int GetStars(int level)
        {
            return MathUtil.Clamp(backend.GetInt("level." + level + ".stars", 0), 0, 3);
        }

        public int GetBestTime(int level)
        {
            return backend.GetInt("level." + level + ".time", 0);
        }

        public bool IsCompleted(int level)
        {
            return backend.GetInt("level." + level + ".done", 0) != 0;
        }

        public bool IsUnlocked(int level)
        {
            if (level <= 0) return true;
            if (level >= Levels.Count) return false;
            // A level opens when any previous one is completed; the next one after the last
            // completed level is always open.
            for (int i = 0; i < level; i++)
            {
                if (IsCompleted(i)) return true;
            }
            return false;
        }

        public void Complete(int level, int stars, float timeSeconds)
        {
            bool changed = false;
            if (stars > GetStars(level)) { backend.SetInt("level." + level + ".stars", stars); changed = true; }
            if (!IsCompleted(level)) { backend.SetInt("level." + level + ".done", 1); changed = true; }
            int t = (int)(timeSeconds + 0.5f);
            int best = GetBestTime(level);
            if (t > 0 && (best == 0 || t < best)) { backend.SetInt("level." + level + ".time", t); changed = true; }
            if (changed) backend.Flush();
        }

        public int FirstUnfinishedLevel()
        {
            int n = Levels.Count;
            for (int i = 0; i < n; i++)
            {
                if (!IsCompleted(i)) return i;
            }
            return n - 1;
        }

        public int LastPlayedLevel
        {
            get { return MathUtil.Clamp(backend.GetInt("lastLevel", 0), 0, Math.Max(0, Levels.Count - 1)); }
            set { backend.SetInt("lastLevel", value); backend.Flush(); }
        }

        public int TotalStars()
        {
            int sum = 0;
            for (int i = 0; i < Levels.Count; i++) sum += GetStars(i);
            return sum;
        }

        public int CompletedCount()
        {
            int n = 0;
            for (int i = 0; i < Levels.Count; i++) if (IsCompleted(i)) n++;
            return n;
        }

        public bool SoundOn
        {
            get { return backend.GetInt("soundOn", 1) != 0; }
            set { backend.SetInt("soundOn", value ? 1 : 0); backend.Flush(); }
        }

        public void ResetAll()
        {
            for (int i = 0; i < Levels.Count; i++)
            {
                backend.SetInt("level." + i + ".stars", 0);
                backend.SetInt("level." + i + ".done", 0);
                backend.SetInt("level." + i + ".time", 0);
            }
            backend.SetInt("lastLevel", 0);
            backend.Flush();
        }
    }
}

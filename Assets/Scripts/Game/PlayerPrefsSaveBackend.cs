// PlayerPrefsSaveBackend.cs - PlayerPrefs-backed save storage for Swompi.Core.GameProgress.
using UnityEngine;
using Swompi.Core;

namespace Swompi.Game
{
    public sealed class PlayerPrefsSaveBackend : ISaveBackend
    {
        readonly string prefix;

        public PlayerPrefsSaveBackend(string prefix = "")
        {
            this.prefix = prefix ?? "";
        }

        public int GetInt(string key, int defaultValue) { return PlayerPrefs.GetInt(prefix + key, defaultValue); }
        public void SetInt(string key, int value) { PlayerPrefs.SetInt(prefix + key, value); }
        public void Flush() { PlayerPrefs.Save(); }
    }
}

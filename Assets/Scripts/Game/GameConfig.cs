// GameConfig.cs - tunable settings of the Unity host, stored as a ScriptableObject asset
// (Assets/Resources/Config/GameConfig.asset) so designers can edit them in the Inspector
// without touching code.  Pure data: the Swompi.Core game never reads this directly.
using UnityEngine;

namespace Swompi.Game
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Swompi/Game Config", order = 1)]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Frame & window")]
        [Tooltip("Target frame rate the host asks for (0 = platform default).")]
        public int targetFrameRate = 60;
        [Tooltip("Vertical sync count (0 = off, 1 = on).")]
        public int vSyncCount = 1;
        [Tooltip("Background colour of the letterboxed viewport.")]
        public Color backdropColor = new Color(0.035f, 0.09f, 0.12f, 1f);

        [Header("Audio")]
        [Tooltip("Music volume (0..1).")]
        [Range(0f, 1f)] public float musicVolume = 0.22f;
        [Tooltip("Sound effect volume (0..1).")]
        [Range(0f, 1f)] public float sfxVolume = 0.7f;

        [Header("Resources")]
        [Tooltip("Resources path of the baked font blob (without extension).")]
        public string fontsResourcePath = "Fonts/fonts";
        [Tooltip("Resources path of the baked crocodile sprite atlas (without extension).")]
        public string crocAtlasResourcePath = "Sprites/croc";
        [Tooltip("Resources path of the bundled level pack (without extension).")]
        public string levelsResourcePath = "Levels";

        [Header("Save")]
        [Tooltip("PlayerPrefs key prefix for the save data.")]
        public string saveKeyPrefix = "";
    }
}

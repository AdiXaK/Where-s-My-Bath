// HorrorConfig.cs - designer-facing tuning of the progressive horror layer
// (Assets/Resources/Config/HorrorConfig.asset).  At boot the host copies these
// values into Swompi.Core.Horror (SetLevelDread / SetMultipliers), so the pure
// core stays free of UnityEngine while the difficulty curve is an asset.
using UnityEngine;

namespace Swompi.Game
{
    [CreateAssetMenu(fileName = "HorrorConfig", menuName = "Swompi/Horror Config", order = 2)]
    public sealed class HorrorConfig : ScriptableObject
    {
        [Header("Dread per level (index 0 = first level)")]
        [Tooltip("0 = the level looks like the bright, friendly game. 1 = full horror. " +
                 "Levels past the end of this list keep escalating gently.")]
        public float[] levelDread = { 0f, 0f, 0.35f, 0.70f, 1.00f };

        [Header("Effect multipliers (1 = default, 0 = off)")]
        [Range(0f, 2f)] public float vignette = 1f;
        [Range(0f, 2f)] public float grain = 1f;
        [Range(0f, 2f)] public float flicker = 1f;
        [Range(0f, 2f)] public float eyes = 1f;
        [Range(0f, 2f)] public float whisper = 1f;
        [Range(0f, 2f)] public float glitch = 1f;

        /// <summary>Pushes this asset's values into the pure-C# Horror module.</summary>
        public void Apply()
        {
            Swompi.Core.Horror.Reset();
            Swompi.Core.Horror.SetLevelDread(levelDread);
            Swompi.Core.Horror.SetMultipliers(vignette, grain, flicker, eyes, whisper, glitch);
        }
    }
}

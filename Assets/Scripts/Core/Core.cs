// Core.cs - shared value types, the colour/layout theme and saved progress.
// Pure C# (no UnityEngine) so the headless harness can run the same game.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    // =====================================================================
    //  Primitives.cs
    // =====================================================================


    /// <summary>2D vector with single precision, used both for physics and for layout.</summary>
    [Serializable]
    public struct Vec2
    {
        public float X;
        public float Y;

        public Vec2(float x, float y) { X = x; Y = y; }

        public static Vec2 operator +(Vec2 a, Vec2 b) { return new Vec2(a.X + b.X, a.Y + b.Y); }
        public static Vec2 operator -(Vec2 a, Vec2 b) { return new Vec2(a.X - b.X, a.Y - b.Y); }
        public static Vec2 operator *(Vec2 a, float s) { return new Vec2(a.X * s, a.Y * s); }
        public static Vec2 operator *(float s, Vec2 a) { return new Vec2(a.X * s, a.Y * s); }

        public float SqrLength { get { return X * X + Y * Y; } }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y); } }

        public Vec2 Normalized()
        {
            float len = Length;
            if (len < 1e-6f) return new Vec2(0f, 0f);
            return new Vec2(X / len, Y / len);
        }

        public static float Dot(Vec2 a, Vec2 b) { return a.X * b.X + a.Y * b.Y; }
        public static float Distance(Vec2 a, Vec2 b) { return (a - b).Length; }

        public override string ToString() { return "(" + X.ToString("0.###") + ", " + Y.ToString("0.###") + ")"; }
    }

    /// <summary>RGBA colour with components in 0..1 range.</summary>
    [Serializable]
    public struct Rgba
    {
        public float R;
        public float G;
        public float B;
        public float A;

        public Rgba(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        /// <summary>Linear blend between two colours.</summary>
        public static Rgba Lerp(Rgba a, Rgba b, float t)
        {
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return new Rgba(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
        }
    }

    /// <summary>Axis aligned rectangle described by its centre and half sizes (simulation space, y up).</summary>
    public struct Box
    {
        public float Cx, Cy, Hw, Hh;
        public Box(float cx, float cy, float hw, float hh) { Cx = cx; Cy = cy; Hw = hw; Hh = hh; }
        public float MinX { get { return Cx - Hw; } }
        public float MaxX { get { return Cx + Hw; } }
        public float MinY { get { return Cy - Hh; } }
        public float MaxY { get { return Cy + Hh; } }
        public bool Contains(float x, float y) { return x >= Cx - Hw && x <= Cx + Hw && y >= Cy - Hh && y <= Cy + Hh; }
    }

    /// <summary>Small deterministic pseudo random generator (xorshift32).</summary>
    public sealed class Rng
    {
        uint state;

        public Rng(uint seed)
        {
            state = seed == 0 ? 0x9E3779B9u : seed;
        }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float Next01() { return (NextUInt() & 0xFFFFFF) / 16777216f; }

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) { return min + (max - min) * Next01(); }

        public int RangeInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
    }

    public static class MathUtil
    {
        public const float Pi = 3.14159265358979f;

        public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
        public static int Clamp(int v, int min, int max) { return v < min ? min : (v > max ? max : v); }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static int Min(int a, int b) { return a < b ? a : b; }
        public static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float InvLerp(float a, float b, float v) { return Math.Abs(b - a) < 1e-6f ? 0f : Clamp01((v - a) / (b - a)); }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Abs(float v) { return v < 0f ? -v : v; }
        public static float Sqrt(float v) { return (float)Math.Sqrt(v); }
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public static float Cos(float v) { return (float)Math.Cos(v); }

        /// <summary>smoothstep interpolation (0..1).</summary>
        public static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Smooth curve that eases in and out (used for pulsing).</summary>
        public static float EaseInOut(float t)
        {
            t = Clamp01(t);
            return t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t);
        }

        /// <summary>Exponential damping factor that is frame-rate independent.</summary>
        public static float Damp(float rate, float dt) { return 1f - (float)Math.Exp(-rate * dt); }
    }

    // =====================================================================
    //  Theme.cs
    // =====================================================================


    public static class Theme
    {
        // Virtual screen (16:9). Everything is laid out in these units and
        // scaled to the real window with letterboxing.
        public const int VW = 1280;
        public const int VH = 720;

        // The play field is a portrait column in the middle of the screen, like the
        // original mobile game (2:3). It holds the cellular-automaton world grid:
        // 120 x 180 cells of 4 x 4 px = 480 x 720.
        public const int FieldX = 400;
        public const int FieldY = 0;
        public const int FieldW = 480;
        public const int FieldH = 720;

        // Background
        public static readonly Rgba BgTop = new Rgba(0.075f, 0.22f, 0.27f);
        public static readonly Rgba BgBottom = new Rgba(0.035f, 0.09f, 0.115f);
        public static readonly Rgba FieldBorder = new Rgba(0.03f, 0.07f, 0.09f);
        public static readonly Rgba Bubble = new Rgba(0.45f, 0.85f, 0.95f, 0.07f);

        // Walls & dirt
        public static readonly Rgba Brick = new Rgba(0.17f, 0.24f, 0.32f);
        public static readonly Rgba BrickDark = new Rgba(0.09f, 0.135f, 0.19f);
        public static readonly Rgba BrickLight = new Rgba(0.27f, 0.37f, 0.47f);
        public static readonly Rgba Dirt1 = new Rgba(0.71f, 0.42f, 0.21f);
        public static readonly Rgba DirtDark = new Rgba(0.55f, 0.32f, 0.15f);
        public static readonly Rgba DirtLight = new Rgba(0.79f, 0.50f, 0.29f);
        public static readonly Rgba DirtRim = new Rgba(0.93f, 0.80f, 0.56f);
        public static readonly Rgba Cave1 = new Rgba(0.085f, 0.065f, 0.06f);
        public static readonly Rgba Cave2 = new Rgba(0.045f, 0.035f, 0.03f);
        public static readonly Rgba Shadow = new Rgba(0f, 0f, 0f, 0.38f);

        // Rock (the purple undiggable stone) and cistern bricks
        public static readonly Rgba Rock1 = new Rgba(0.482f, 0.424f, 0.682f);
        public static readonly Rgba RockDark = new Rgba(0.388f, 0.333f, 0.576f);
        public static readonly Rgba RockLight = new Rgba(0.71f, 0.66f, 0.88f);
        public static readonly Rgba RockOutline = new Rgba(0.24f, 0.17f, 0.43f);
        public static readonly Rgba Cistern1 = new Rgba(0.075f, 0.25f, 0.247f);
        public static readonly Rgba CisternDark = new Rgba(0.035f, 0.16f, 0.16f);
        public static readonly Rgba CisternLight = new Rgba(0.13f, 0.36f, 0.35f);

        // Liquids
        public static readonly Rgba WaterTop = new Rgba(0.34f, 0.95f, 1.0f);
        public static readonly Rgba WaterBottom = new Rgba(0.07f, 0.72f, 0.90f);
        public static readonly Rgba WaterGlow = new Rgba(0.8f, 0.97f, 1.0f, 0.85f);
        public static readonly Rgba PoisonTop = new Rgba(0.8f, 0.45f, 1.0f);
        public static readonly Rgba PoisonBottom = new Rgba(0.42f, 0.12f, 0.7f);
        public static readonly Rgba PoisonBubble = new Rgba(0.95f, 0.8f, 1.0f, 0.75f);

        // Bathroom
        public static readonly Rgba RoomGrout = new Rgba(0.78f, 0.86f, 0.85f);
        public static readonly Rgba RoomFloor = new Rgba(0.55f, 0.78f, 0.82f);
        public static readonly Rgba RoomWallTop = new Rgba(0.92f, 0.76f, 0.40f);
        public static readonly Rgba RoomWallBottom = new Rgba(0.87f, 0.62f, 0.31f);
        public static readonly Rgba RoomDoor = new Rgba(0.77f, 0.52f, 0.29f);
        public static readonly Rgba RoomRing = new Rgba(0.10f, 0.51f, 0.47f);
        public static readonly Rgba RoomRingLight = new Rgba(0.21f, 0.69f, 0.62f);
        public static readonly Rgba RoomRingDark = new Rgba(0.03f, 0.25f, 0.28f);
        public static readonly Rgba Tub = new Rgba(0.90f, 0.86f, 0.67f);
        public static readonly Rgba TubShade = new Rgba(0.68f, 0.62f, 0.40f);
        public static readonly Rgba Metal = new Rgba(0.55f, 0.65f, 0.75f);
        public static readonly Rgba MetalDark = new Rgba(0.22f, 0.29f, 0.36f);
        public static readonly Rgba MetalLight = new Rgba(0.78f, 0.86f, 0.93f);
        public static readonly Rgba Bucket = new Rgba(0.055f, 0.29f, 0.28f);
        public static readonly Rgba BucketLight = new Rgba(0.12f, 0.42f, 0.40f);
        public static readonly Rgba BucketRim = new Rgba(0.80f, 0.92f, 0.92f);
        public static readonly Rgba Pipe = new Rgba(0.74f, 0.86f, 0.88f);
        public static readonly Rgba PipeDark = new Rgba(0.10f, 0.25f, 0.31f);
        public static readonly Rgba HintPanel = new Rgba(0.37f, 0.23f, 0.125f);

        // Characters
        public static readonly Rgba CrocBase = new Rgba(0.53f, 0.70f, 0.16f);
        public static readonly Rgba CrocDark = new Rgba(0.38f, 0.54f, 0.12f);
        public static readonly Rgba CrocBelly = new Rgba(0.74f, 0.87f, 0.40f);
        public static readonly Rgba CrocOutline = new Rgba(0.13f, 0.25f, 0.08f);
        public static readonly Rgba CrocPink = new Rgba(1.0f, 0.6f, 0.65f);
        public static readonly Rgba DuckYellow = new Rgba(1.0f, 0.84f, 0.22f);
        public static readonly Rgba DuckDark = new Rgba(0.84f, 0.6f, 0.08f);
        public static readonly Rgba DuckOutline = new Rgba(0.44f, 0.3f, 0.03f);
        public static readonly Rgba Beak = new Rgba(1.0f, 0.55f, 0.16f);
        public static readonly Rgba BeakDark = new Rgba(0.75f, 0.34f, 0.06f);
        // pink rubber ducks
        public static readonly Rgba PinkDuck = new Rgba(0.94f, 0.64f, 0.72f);
        public static readonly Rgba PinkDuckLight = new Rgba(1.0f, 0.80f, 0.85f);
        public static readonly Rgba PinkDuckDark = new Rgba(0.68f, 0.34f, 0.44f);
        public static readonly Rgba PinkDuckOutline = new Rgba(0.34f, 0.10f, 0.18f);
        public static readonly Rgba PocketTeal = new Rgba(0.06f, 0.36f, 0.36f);
        public static readonly Rgba PocketTealLight = new Rgba(0.16f, 0.56f, 0.52f);

        // UI
        public static readonly Rgba Panel = new Rgba(0.985f, 0.965f, 0.91f);
        public static readonly Rgba PanelShade = new Rgba(0.9f, 0.87f, 0.79f);
        public static readonly Rgba PanelBorder = new Rgba(0.13f, 0.22f, 0.28f);
        public static readonly Rgba PanelShadow = new Rgba(0f, 0f, 0f, 0.35f);
        public static readonly Rgba TextDark = new Rgba(0.13f, 0.21f, 0.27f);
        public static readonly Rgba TextSoft = new Rgba(0.38f, 0.46f, 0.52f);
        public static readonly Rgba TextLight = new Rgba(1f, 1f, 1f);
        public static readonly Rgba BtnGreen = new Rgba(0.33f, 0.76f, 0.38f);
        public static readonly Rgba BtnGreenDark = new Rgba(0.19f, 0.56f, 0.27f);
        public static readonly Rgba BtnBlue = new Rgba(0.3f, 0.62f, 0.86f);
        public static readonly Rgba BtnBlueDark = new Rgba(0.16f, 0.44f, 0.68f);
        public static readonly Rgba BtnCyan = new Rgba(0.10f, 0.72f, 0.86f);
        public static readonly Rgba BtnCyanDark = new Rgba(0.03f, 0.45f, 0.60f);
        public static readonly Rgba BtnRed = new Rgba(0.92f, 0.4f, 0.36f);
        public static readonly Rgba BtnRedDark = new Rgba(0.72f, 0.22f, 0.2f);
        public static readonly Rgba BtnYellow = new Rgba(0.98f, 0.78f, 0.24f);
        public static readonly Rgba BtnYellowDark = new Rgba(0.82f, 0.56f, 0.08f);
        public static readonly Rgba BtnGrey = new Rgba(0.62f, 0.7f, 0.76f);
        public static readonly Rgba BtnGreyDark = new Rgba(0.42f, 0.5f, 0.57f);
        public static readonly Rgba BtnOutline = new Rgba(0.1f, 0.2f, 0.26f);
        public static readonly Rgba StarGold = new Rgba(1.0f, 0.82f, 0.22f);
        public static readonly Rgba StarGoldDark = new Rgba(0.74f, 0.5f, 0.05f);
        public static readonly Rgba StarEmpty = new Rgba(0.22f, 0.3f, 0.36f);
        public static readonly Rgba Overlay = new Rgba(0.02f, 0.06f, 0.09f, 0.68f);
        public static readonly Rgba Amber = new Rgba(0.98f, 0.72f, 0.14f);
        public static readonly Rgba AmberDark = new Rgba(0.78f, 0.48f, 0.05f);
        public static readonly Rgba AmberLight = new Rgba(1.0f, 0.88f, 0.5f);
        public static readonly Rgba LockGrey = new Rgba(0.55f, 0.62f, 0.68f);

        // Results (victory) screen, measured from the original game
        public static readonly Rgba ResWood = new Rgba(0.65f, 0.40f, 0.12f);
        public static readonly Rgba ResWoodDark = new Rgba(0.50f, 0.29f, 0.08f);
        public static readonly Rgba ResCurtain = new Rgba(0.075f, 0.28f, 0.35f);
        public static readonly Rgba ResCurtainLight = new Rgba(0.10f, 0.36f, 0.44f);
        public static readonly Rgba ResCurtainDark = new Rgba(0.045f, 0.20f, 0.27f);
        public static readonly Rgba ResPurple = new Rgba(0.33f, 0.18f, 0.40f);
        public static readonly Rgba ResPanel = new Rgba(0.74f, 0.84f, 0.81f);
        public static readonly Rgba ResPanelDark = new Rgba(0.64f, 0.76f, 0.74f);
        public static readonly Rgba ResPanelLight = new Rgba(0.81f, 0.89f, 0.86f);
        public static readonly Rgba ResTeal = new Rgba(0.16f, 0.57f, 0.60f);
    }

    public enum ButtonStyle { Green = 0, Blue = 1, Red = 2, Yellow = 3, Grey = 4, Dark = 5, Cyan = 6 }

    // =====================================================================
    //  GameProgress.cs
    // =====================================================================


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
        public const int LevelCount = 1;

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

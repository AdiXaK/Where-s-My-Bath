// Pure C# core types. No UnityEngine dependency so the logic can be unit-tested
// outside of Unity (see the headless harness used during development).
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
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
}

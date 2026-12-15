// Horror.cs - the progressive dread layer (pure C#, no UnityEngine).
//
// The first levels look exactly like the bright, friendly puzzle they always were.
// From the third level on the game slowly turns unsettling: the picture is graded
// darker and colder, a vignette closes in, film grain crawls over the frame, the
// light flickers and - deeper in - pairs of eyes open in the dark panels beside the
// play field, something whispers there and whole scanlines slip sideways.
//
// Everything here is a pure function of (dread 0..1, time), so the headless harness
// renders the same frames as Unity and level 1/2 produce byte-identical output
// (dread == 0 short-circuits every effect).

using System;

namespace Swompi.Core
{
    public static class Horror
    {
        // ------------------------------------------------------------------
        //  Dread table: level index -> dread 0..1.  Index 0 and 1 are the calm
        //  prologue; every following level escalates.  A Unity host may replace
        //  the table from a ScriptableObject (HorrorConfig.asset) at startup.
        // ------------------------------------------------------------------
        static readonly float[] defaultDread = { 0f, 0f, 0.35f, 0.70f, 1.00f };
        static float[] levelDread = defaultDread;

        // Global strength multipliers (also configurable from the host config).
        static float vignetteMul = 1f;
        static float grainMul = 1f;
        static float flickerMul = 1f;
        static float eyesMul = 1f;
        static float whisperMul = 1f;
        static float glitchMul = 1f;

        /// <summary>Last dread value handed to Apply (for tests / tools).</summary>
        public static float LastDread { get; private set; }

        public static void Reset()
        {
            levelDread = defaultDread;
            vignetteMul = grainMul = flickerMul = eyesMul = whisperMul = glitchMul = 1f;
            LastDread = 0f;
        }

        /// <summary>Installs a per-level dread table (clamped to 0..1, may be shorter than the pack).</summary>
        public static void SetLevelDread(float[] dreadPerLevel)
        {
            if (dreadPerLevel == null || dreadPerLevel.Length == 0) { levelDread = defaultDread; return; }
            var copy = new float[dreadPerLevel.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = MathUtil.Clamp01(dreadPerLevel[i]);
            levelDread = copy;
        }

        /// <summary>Installs the effect strength multipliers (1 = default, 0 = off).</summary>
        public static void SetMultipliers(float vignette, float grain, float flicker, float eyes, float whisper, float glitch)
        {
            vignetteMul = MathUtil.Clamp(vignette, 0f, 2f);
            grainMul = MathUtil.Clamp(grain, 0f, 2f);
            flickerMul = MathUtil.Clamp(flicker, 0f, 2f);
            eyesMul = MathUtil.Clamp(eyes, 0f, 2f);
            whisperMul = MathUtil.Clamp(whisper, 0f, 2f);
            glitchMul = MathUtil.Clamp(glitch, 0f, 2f);
        }

        /// <summary>Dread of a level by index: 0 for the calm prologue, up to 1 for the last one.</summary>
        public static float DreadFor(int levelIndex)
        {
            if (levelIndex <= 0) return 0f;
            if (levelIndex < levelDread.Length) return levelDread[levelIndex];
            // Beyond the table: keep escalating gently up to a hard ceiling.
            float last = levelDread[levelDread.Length - 1];
            int over = levelIndex - (levelDread.Length - 1);
            return MathUtil.Clamp01(last + over * 0.12f);
        }

        /// <summary>True when the level index has any horror at all.</summary>
        public static bool IsHaunted(int levelIndex) { return DreadFor(levelIndex) > 0.001f; }

        // ------------------------------------------------------------------
        //  Ambient sound events (driven by the app while playing)
        // ------------------------------------------------------------------
        static float ambientTimer = -1f;

        public static void ResetAmbient() { ambientTimer = -1f; }

        /// <summary>Seconds until the next ambient scare; -1 when nothing is scheduled.</summary>
        public static float AmbientCountdown { get { return ambientTimer; } }

        /// <summary>
        /// Advances the ambient scare timer.  Returns an SfxId to play when one is due
        /// (Heartbeat / Creak / Whisper), otherwise SfxId.Click is never returned - the
        /// caller checks the return against the sentinel (-1 cast trick not available,
        /// so use TryAmbient below).
        /// </summary>
        public static bool TryAmbient(float dt, float dread, out SfxId sound)
        {
            sound = SfxId.Heartbeat;
            if (dread <= 0.08f) { ambientTimer = -1f; return false; }
            if (ambientTimer < 0f) ambientTimer = NextInterval(dread, 0f);
            ambientTimer -= dt;
            if (ambientTimer > 0f) return false;
            float roll = Noise.Hash((int)(dread * 1000f), (int)(ambientTimer * -100f) + 17, 631);
            if (dread >= 0.65f && roll > 0.72f) sound = SfxId.Whisper;
            else if (dread >= 0.6f && roll > 0.45f) sound = SfxId.Creak;
            else sound = SfxId.Heartbeat;
            ambientTimer = NextInterval(dread, roll);
            return true;
        }

        static float NextInterval(float dread, float roll)
        {
            // deeper dread -> sooner the next scare, with a little jitter
            float baseT = MathUtil.Lerp(8.5f, 3.2f, dread);
            float jitter = roll * (1.6f - dread * 0.6f);
            return baseT + jitter;
        }

        // ------------------------------------------------------------------
        //  Post-processing
        // ------------------------------------------------------------------

        /// <summary>
        /// Applies the dread post-processing to a finished frame.  `redPulse` (0..1) adds a
        /// pulse of blood-red vignette (poison in the bath / losing).
        /// </summary>
        public static void Apply(Canvas c, float dread, float time, float redPulse = 0f)
        {
            dread = MathUtil.Clamp01(dread);
            LastDread = dread;
            if (dread <= 0.001f && redPulse <= 0.001f) return;

            float vig = vignetteMul;
            float gr = grainMul;
            float fl = flickerMul;
            float ey = eyesMul;
            float wh = whisperMul;
            float gl = glitchMul;

            int W = c.W, H = c.H;
            byte[] px = c.Px;

            // ---- 1) grade + vignette on the play field column ----------------
            if (vig > 0.001f)
            {
                int fx0 = Theme.FieldX, fx1 = Theme.FieldX + Theme.FieldW;
                if (fx0 < 0) fx0 = 0;
                if (fx1 > W) fx1 = W;
                float fcx = (fx0 + fx1) * 0.5f, fcy = H * 0.5f;
                float invHw = 2f / Math.Max(1, fx1 - fx0), invHh = 2f / Math.Max(1, H);
                float desat = 0.52f * dread * vig;
                float redK = dread * dread * vig;          // blood cast grows faster than linear
                int redAdd = (int)(58f * redK);
                float gMulBase = 1f - 0.14f * dread * vig;
                float bMulBase = 1f - 0.20f * dread * vig;
                for (int y = 0; y < H; y++)
                {
                    float dy = (y + 0.5f - fcy) * invHh;
                    float dy2 = dy * dy;
                    int row = y * W * 4;
                    for (int x = fx0; x < fx1; x++)
                    {
                        float dx = (x + 0.5f - fcx) * invHw;
                        float d = dx * dx + dy2;
                        float v = MathUtil.Clamp01((d - 0.35f) / 1.35f);   // 0 centre .. 1 corners
                        int o = row + x * 4;
                        int r = px[o], g = px[o + 1], b = px[o + 2];
                        int lum = (r * 77 + g * 150 + b * 29) >> 8;
                        r = r + (int)((lum - r) * desat);
                        g = g + (int)((lum - g) * desat);
                        b = b + (int)((lum - b) * desat);
                        // centre dims a little, corners dim a lot
                        float k = 1f - dread * vig * (0.08f + 0.52f * v);
                        float gk = k * (gMulBase + (1f - gMulBase) * (1f - v));
                        float bk = k * (bMulBase + (1f - bMulBase) * (1f - v));
                        r = (int)(r * k) + (int)(redAdd * v);
                        g = (int)(g * gk);
                        b = (int)(b * bk);
                        px[o] = ClampByte(r);
                        px[o + 1] = ClampByte(g);
                        px[o + 2] = ClampByte(b);
                    }
                }
            }

            // ---- 2) screen-wide darkness + breathing flicker ------------------
            float breathe = 0.5f + 0.5f * MathUtil.Sin(time * 0.85f);
            float flick = 0f;
            if (fl > 0.001f)
            {
                int fr = (int)(time * 13f);
                float h1 = Noise.Hash(fr, 7, 517);
                if (h1 > 0.90f)
                {
                    // a sudden dip of the light: decays inside its 1/13 s slot
                    float inSlot = time * 13f - fr;
                    flick = (h1 - 0.90f) / 0.10f * (1f - inSlot) * flickerMul;
                }
            }
            float dimA = dread * vig * (0.085f + 0.035f * breathe) + dread * fl * 0.24f * flick;
            if (dimA > 0.002f)
            {
                Rgba black = new Rgba(0f, 0f, 0f, MathUtil.Clamp01(dimA));
                c.FastRectGradient(0, 0, W, H, black, black);
            }

            // ---- 3) edge vignette strips (whole frame) ------------------------
            if (vig > 0.001f)
            {
                float edge = dread * vig;
                // left / right strips fade the panels into darkness (soft, never pure black
                // until the very last level and only at the outer corners)
                int stripW = 420;
                Rgba dark = new Rgba(0f, 0f, 0f, MathUtil.Clamp01(0.34f * edge));
                Rgba clear = new Rgba(0f, 0f, 0f, 0f);
                c.BlendRectGradientH(0, 0, stripW, H, dark, clear);
                c.BlendRectGradientH(W - stripW, 0, W, H, clear, dark);
                // top / bottom strips
                int stripH = 110;
                Rgba darkV = new Rgba(0f, 0f, 0f, MathUtil.Clamp01(0.22f * edge));
                c.FastRectGradient(0, 0, W, stripH, darkV, clear);
                c.FastRectGradient(0, H - stripH, W, H, clear, darkV);
            }

            // ---- 4) grain -----------------------------------------------------
            if (gr > 0.001f && dread > 0.05f)
            {
                int frame = (int)(time * 24f);
                int dots = (int)(dread * 520f * grainMul);
                for (int i = 0; i < dots; i++)
                {
                    int x = (int)(Noise.Hash(i, frame, 541) * W);
                    int y = (int)(Noise.Hash(i, frame, 547) * H);
                    if (x < 0) x = 0; else if (x >= W) x = W - 1;
                    if (y < 0) y = 0; else if (y >= H) y = H - 1;
                    int o = (y * W + x) * 4;
                    bool bright = Noise.Hash(i, frame, 557) > 0.55f;
                    int delta = bright ? 26 : -22;
                    px[o] = ClampByte(px[o] + delta);
                    px[o + 1] = ClampByte(px[o + 1] + delta);
                    px[o + 2] = ClampByte(px[o + 2] + delta);
                }
            }

            // ---- 5) glitch: scanline slips at high dread -----------------------
            if (gl > 0.001f && dread >= 0.55f)
            {
                int frame = (int)(time * 30f);
                float gk = (dread - 0.55f) / 0.45f * gl;
                int bands = 1 + (int)(gk * 2.4f);
                for (int b = 0; b < bands; b++)
                {
                    if (Noise.Hash(b, frame, 701) > 0.80f - gk * 0.18f)
                    {
                        int y0 = (int)(Noise.Hash(b, frame, 703) * H);
                        int bh = 2 + (int)(Noise.Hash(b, frame, 707) * 9f * gk);
                        int dx = (int)((Noise.Hash(b, frame, 709) - 0.5f) * 56f * gk);
                        if (dx == 0) continue;
                        ShiftBand(c, y0, bh, dx);
                    }
                }
            }

            // ---- 6) eyes in the dark side panels -------------------------------
            if (ey > 0.001f && dread >= 0.40f) DrawEyes(c, dread * Math.Min(1f, ey), time);

            // ---- 7) whispers -----------------------------------------------------
            if (wh > 0.001f && dread >= 0.62f) DrawWhispers(c, dread, time, Math.Min(1f, wh));

            // ---- 8) blood pulse on danger ----------------------------------------
            if (redPulse > 0.01f)
            {
                float ra = MathUtil.Clamp01(redPulse) * 0.34f;
                Rgba red = new Rgba(0.62f, 0.03f, 0.05f, ra);
                Rgba clear = new Rgba(0.62f, 0.03f, 0.05f, 0f);
                c.FastRectGradient(0, 0, W, (int)(H * 0.22f), red, clear);
                c.FastRectGradient(0, (int)(H * 0.78f), W, H, clear, red);
                c.BlendRectGradientH(0, 0, (int)(W * 0.16f), H, red, clear);
                c.BlendRectGradientH((int)(W * 0.84f), 0, W, H, clear, red);
            }
        }

        static byte ClampByte(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return (byte)v;
        }

        static byte[] shiftTmp;
        static void ShiftBand(Canvas c, int y0, int h, int dx)
        {
            int W = c.W, H = c.H;
            if (y0 < 0) y0 = 0;
            if (y0 + h > H) h = H - y0;
            if (h <= 0) return;
            int rowBytes = W * 4;
            if (shiftTmp == null) shiftTmp = new byte[rowBytes];
            for (int y = y0; y < y0 + h; y++)
            {
                int row = y * rowBytes;
                Buffer.BlockCopy(c.Px, row, shiftTmp, 0, rowBytes);
                Buffer.BlockCopy(shiftTmp, 0, c.Px, row, rowBytes);
                if (dx > 0)
                {
                    // every pixel moves right by dx: [x-dx] <- [x]
                    Buffer.BlockCopy(shiftTmp, 0, c.Px, row + dx * 4, rowBytes - dx * 4);
                }
                else
                {
                    int ad = -dx;
                    Buffer.BlockCopy(shiftTmp, ad * 4, c.Px, row, rowBytes - ad * 4);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Eyes
        // ------------------------------------------------------------------
        static readonly string[] whisperLines =
        {
            "где вода…", "он ждёт…", "ещё…", "не оборачивайся…", "темно…", "я слышу тебя…"
        };

        static void DrawEyes(Canvas c, float d, float time)
        {
            int W = c.W, H = c.H;
            int pairs = 1 + (int)(d * 3.2f);           // 1..4 pairs
            if (pairs > 5) pairs = 5;
            float fieldCx = Theme.FieldX + Theme.FieldW * 0.5f;
            for (int k = 0; k < pairs; k++)
            {
                float need = (k + 1f) / 6.2f;          // each pair unlocks with more dread
                if (d < need) continue;
                bool right = (k & 1) == 1;
                float bx = right
                    ? 950f + Noise.Hash(k, 1, 601) * 250f
                    : 80f + Noise.Hash(k, 1, 601) * 250f;
                float by = 150f + Noise.Hash(k, 2, 601) * 420f;
                // cycles: fade in, watch for a while, blink, fade out
                float period = 8.5f + k * 1.7f;
                float ph = time / period + Noise.Hash(k, 3, 601);
                ph -= (float)Math.Floor(ph);
                float vis = 0f;
                if (ph < 0.42f)
                {
                    float u = ph / 0.42f;
                    vis = MathUtil.Smooth(u < 0.25f ? u / 0.25f : (u > 0.8f ? (1f - u) / 0.2f : 1f));
                }
                if (vis <= 0.01f) continue;
                // blink every ~3.3 s for 0.13 s
                float bl = time / 3.3f + k * 0.37f;
                bl -= (float)Math.Floor(bl);
                float open = bl < 0.04f ? MathUtil.Clamp01(Math.Abs(bl - 0.02f) / 0.02f) : 1f;
                if (open <= 0.05f) continue;
                float sep = 15f + Noise.Hash(k, 4, 601) * 8f;
                float ry = (4.4f + Noise.Hash(k, 5, 601) * 2.4f) * open;
                float rx = 7.5f + Noise.Hash(k, 5, 601) * 2.5f;
                float a = vis * (0.55f + 0.45f * d);
                // dark socket smudge
                c.FillEllipse(bx, by, sep + rx + 22f, ry + 16f, new Rgba(0f, 0f, 0f, 0.30f * a));
                Rgba glow = new Rgba(0.72f, 0.95f, 0.55f, 0.16f * a);
                Rgba eye = new Rgba(0.86f, 0.98f, 0.62f, 0.92f * a);
                Rgba pupil = new Rgba(0.03f, 0.06f, 0.02f, 0.95f * a);
                for (int e = -1; e <= 1; e += 2)
                {
                    float ex = bx + e * sep;
                    c.FillGlow(ex, by, rx * 2.6f, glow, 1.8f);
                    c.FillEllipse(ex, by, rx, ry, eye);
                    // pupil looks toward the play field
                    float lookX = ex + (fieldCx > ex ? 1f : -1f) * rx * 0.25f;
                    c.FillEllipse(lookX, by, rx * 0.38f, ry * 0.85f, pupil);
                    c.FillCircle(ex - rx * 0.28f, by - ry * 0.35f, 1.3f, new Rgba(1f, 1f, 1f, 0.7f * a));
                }
                // occasional blink "eyelid" line on the bottom
                if (open < 0.99f)
                {
                    for (int e = -1; e <= 1; e += 2)
                        c.FillEllipse(bx + e * sep, by + ry * 0.9f, rx * 1.05f, 1.6f, new Rgba(0f, 0f, 0f, 0.75f * a * (1f - open)));
                }
            }
        }

        // ------------------------------------------------------------------
        //  Whispers (faint text drifting through the side panels)
        // ------------------------------------------------------------------
        static void DrawWhispers(Canvas c, float d, float time, float mul)
        {
            int count = 2 + (int)(d * 2f);
            if (count > whisperLines.Length) count = whisperLines.Length;
            for (int k = 0; k < count; k++)
            {
                float need = 0.62f + k * 0.07f;
                if (d < need) continue;
                float period = 12f + k * 2.4f;
                float ph = time / period + Noise.Hash(k, 11, 661);
                ph -= (float)Math.Floor(ph);
                float window = 0.34f;
                if (ph > window) continue;
                float u = ph / window;
                float env = MathUtil.Sin(u * MathUtil.Pi);
                env = env * env;
                float a = env * mul * (0.30f + 0.28f * d);
                if (a <= 0.005f) continue;
                bool right = (k & 1) == 1;
                float cx = right ? 1080f : 200f;
                float cy = 170f + k * 118f + MathUtil.Sin(time * 0.6f + k) * 8f;
                string line = whisperLines[k % whisperLines.Length];
                Rgba col = Rgba.Lerp(new Rgba(0.78f, 0.9f, 0.92f), new Rgba(0.86f, 0.42f, 0.42f), d * 0.7f);
                col = new Rgba(col.R, col.G, col.B, a);
                TextDraw.Draw(c, Fonts.Text, line, cx, cy, col, 0.62f, TextAlign.Center, 0.5f * a, 2f);
            }
        }
    }
}

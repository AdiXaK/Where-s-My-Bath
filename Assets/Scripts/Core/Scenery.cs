// Scenery for the cellular-automaton world: the portrait field (one map character
// = one cell, 4 px each, 480x720 inside the 1280x720 virtual screen) is painted
// from the cell grid itself.  Nothing here knows about tiles: dirt, rock, brick,
// water/poison basins are continuous raster shapes, and every decoration is
// clipped by per-material masks taken from the cell grid (not from colours).
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Scenery
    {
        // Measured level-1 palette (from the reference art); other levels fall back to Theme.
        static readonly Rgba DirtBase = new Rgba(0.713f, 0.420f, 0.216f);
        static readonly Rgba DirtDeep = new Rgba(0.686f, 0.400f, 0.200f);
        static readonly Rgba DirtDood = new Rgba(0.600f, 0.340f, 0.160f);
        static readonly Rgba DirtCream = new Rgba(0.945f, 0.800f, 0.500f);
        static readonly Rgba Crev = new Rgba(0.575f, 0.318f, 0.148f);
        static readonly Rgba RockCol = new Rgba(0.482f, 0.424f, 0.682f);
        static readonly Rgba RockLow = new Rgba(0.388f, 0.333f, 0.576f);
        static readonly Rgba RockRim = new Rgba(0.71f, 0.66f, 0.88f);
        static readonly Rgba RockLine = new Rgba(0.24f, 0.17f, 0.43f);
        static readonly Rgba CisBase = new Rgba(0.075f, 0.25f, 0.245f);
        static readonly Rgba CisDark = new Rgba(0.02f, 0.13f, 0.135f);
        static readonly Rgba CisLight = new Rgba(0.15f, 0.37f, 0.36f);
        static readonly Rgba Cav1 = new Rgba(0.085f, 0.065f, 0.06f);
        static readonly Rgba Cav2 = new Rgba(0.045f, 0.035f, 0.03f);

        static byte B(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 1f) return 255;
            return (byte)(v * 255f + 0.5f);
        }

        /// <summary>Paints the static scenery of a level into c (FieldW x FieldH).</summary>
        public static void BuildTerrain(Canvas c, Simulation sim)
        {
            int W = sim.Width, H = sim.Height;
            int px = W > 0 ? c.W / W : 1; if (px < 1) px = 1;
            int py = H > 0 ? c.H / H : 1; if (py < 1) py = 1;
            int Cw = c.W, Ch = c.H;
            byte[] dst = c.Px;
            byte[] mat = sim.Mat;
            byte[] sp = sim.Special;
            byte[] zone = sim.Zone;

            int n = W * H, dirtCount = 0, waterCount = 0;
            for (int i = 0; i < n; i++)
            {
                if (mat[i] == (byte)MatId.Dirt) dirtCount++;
                else if (mat[i] == (byte)MatId.Water) waterCount++;
            }
            bool measured = waterCount > 300 && H * py == 720 && W * px == 480;
            Rgba dirtBase = measured ? DirtBase : new Rgba(0.62f, 0.42f, 0.26f);
            Rgba dirtDeep = measured ? DirtDeep : new Rgba(0.55f, 0.34f, 0.20f);
            Rgba dirtDood = measured ? DirtDood : Theme.DirtDark;
            Rgba dirtCream = measured ? DirtCream : Theme.DirtRim;
            Rgba crev = measured ? Crev : Theme.DirtDark;
            Rgba rockCol = measured ? RockCol : Theme.Rock1;
            Rgba rockLow = measured ? RockLow : Theme.RockDark;
            Rgba rockRim = measured ? RockRim : Theme.RockLight;
            Rgba rockLine = measured ? RockLine : Theme.RockOutline;
            Rgba cisBase = measured ? CisBase : Theme.Brick;
            Rgba cisDark = measured ? CisDark : Theme.BrickDark;
            Rgba cisLight = measured ? CisLight : Theme.BrickLight;
            Rgba cav1 = measured ? Cav1 : Theme.Cave1;
            Rgba cav2 = measured ? Cav2 : Theme.Cave2;

            // ---- per-pixel class masks from the cell grid ----------------
            byte[] cls = new byte[Cw * Ch];   // 0 air/cave, 1 dirt, 2 rock, 3 brick, 4 room-behind, 5 other
            for (int y = 0; y < Ch; y++)
            {
                int cy = (Ch - 1 - y) / py;
                if (cy < 0 || cy >= H) continue;
                int cRow = cy * W;
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    int cx = x / px;
                    int i = cRow + cx;
                    byte m = mat[i];
                    byte k;
                    if (sp[i] == (byte)SpecialId.Room || zone[i] == 2) k = 4;
                    else if (m == (byte)MatId.Dirt) k = 1;
                    else if (m == (byte)MatId.Rock) k = 2;
                    else if (m == (byte)MatId.Brick) k = 3;
                    else if (m == (byte)MatId.Air || m == (byte)MatId.Water || m == (byte)MatId.Poison)
                    {
                        if (sp[i] != 0) k = 5;                 // faucet / drain / source markers
                        else if (zone[i] == 1) k = 5;          // duck pocket painted live
                        else k = 0;
                    }
                    else k = 5;
                    cls[row + x] = k;
                }
            }

            // ---- 1) base fills ---------------------------------------------
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                float ty = (float)y / Ch;
                float rockDepth = ty * ty * (3f - 2f * ty);
                float cavT = ty;
                for (int x = 0; x < Cw; x++)
                {
                    byte k = cls[row + x];
                    int o = (row + x) * 4;
                    float grainD = (Noise.Hash(x >> 2, y >> 2, 71) - 0.5f) * 0.016f + (Noise.Fbm(x * 0.03f, y * 0.03f, 73, 2) - 0.5f) * 0.03f;
                    if (k == 1)
                    {
                        float v = Noise.Fbm(x * 0.045f, y * 0.045f, 77, 2);
                        float t = v * 0.35f + 0.35f;
                        dst[o] = B(dirtBase.R + (dirtDeep.R - dirtBase.R) * (1f - t) + grainD);
                        dst[o + 1] = B(dirtBase.G + (dirtDeep.G - dirtBase.G) * (1f - t) + grainD * 0.8f);
                        dst[o + 2] = B(dirtBase.B + (dirtDeep.B - dirtBase.B) * (1f - t) + grainD * 0.6f);
                        dst[o + 3] = 255;
                    }
                    else if (k == 2 || k == 4)
                    {
                        float grain = (Noise.Hash(x >> 1, y >> 1, 79) - 0.5f) * 0.03f;
                        dst[o] = B(rockCol.R + (rockLow.R - rockCol.R) * rockDepth + grain);
                        dst[o + 1] = B(rockCol.G + (rockLow.G - rockCol.G) * rockDepth + grain);
                        dst[o + 2] = B(rockCol.B + (rockLow.B - rockCol.B) * rockDepth + grain);
                        dst[o + 3] = 255;
                    }
                    else if (k == 3)
                    {
                        float grain = (Noise.Hash(x >> 1, y >> 1, 83) - 0.5f) * 0.03f;
                        dst[o] = B(cisBase.R + grain); dst[o + 1] = B(cisBase.G + grain); dst[o + 2] = B(cisBase.B + grain); dst[o + 3] = 255;
                    }
                    else
                    {
                        float g2 = (Noise.Hash(x >> 1, y >> 1, 89) - 0.5f) * 0.02f;
                        dst[o] = B(cav1.R + (cav2.R - cav1.R) * cavT + g2);
                        dst[o + 1] = B(cav1.G + (cav2.G - cav1.G) * cavT + g2);
                        dst[o + 2] = B(cav1.B + (cav2.B - cav1.B) * cavT + g2);
                        dst[o + 3] = 255;
                    }
                }
            }

            // ---- 2) dirt decor: strata lines, pebbles, cream lit rims --------
            DirtDecor(c, cls, dirtBase, dirtDeep, dirtDood, dirtCream, crev);
            DirtRims(c, cls, dirtCream, dirtDood);

            // ---- 3) rock shading: outline + rim + pock marks ----------------
            RockShading(c, cls, rockRim, rockLine);

            // ---- 4) brick joints --------------------------------------------
            BrickJoints(c, cls, cisDark, cisLight);

            // ---- 5) the pipe from the faucet bucket (static, painted on the rock) ----
            if (measured) PaintPipe(c);
        }

        // ------------------------------------------------------------------
        //  Dirt decor
        // ------------------------------------------------------------------

        static bool InMask(byte[] cls, int W, int H, int x, int y, byte want)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return false;
            return cls[y * W + x] == want;
        }

        static void DirtDecor(Canvas c, byte[] cls, Rgba baseC, Rgba deepC, Rgba doodC, Rgba cream, Rgba crev)
        {
            int W = c.W, H = c.H;
            // faint cream strata lines (traced from the reference: three long curves in the upper dirt)
            WavyLine(c, cls, 8f, 226f, 292f, 190f, 0.0090f, 5.0f, 1.5f, cream, 0.55f, 3f, 61);
            WavyLine(c, cls, 285f, 250f, 478f, 208f, 0.0080f, 5.5f, 1.6f, cream, 0.52f, 3f, 67);
            WavyLine(c, cls, 54f, 152f, 250f, 128f, 0.0100f, 4.5f, 1.5f, cream, 0.42f, 3f, 71);
            // darker crevice lines just below them (engraved look)
            WavyLine(c, cls, 8f, 230f, 292f, 194f, 0.0090f, 5.0f, 2.2f, crev, 0.42f, 3f, 61);
            WavyLine(c, cls, 285f, 254f, 478f, 212f, 0.0080f, 5.5f, 2.2f, crev, 0.42f, 3f, 67);
            // soft dark "doodle" pits (little bean-shaped dents, like the original dirt)
            float[][] dents =
            {
                new float[] { 396f, 56f, 16f, 9f, 0.3f }, new float[] { 452f, 98f, 12f, 8f, -0.4f }, new float[] { 424f, 128f, 11f, 7f, 0.6f },
                new float[] { 62f, 60f, 15f, 9f, 0.2f }, new float[] { 26f, 120f, 12f, 8f, -0.2f }, new float[] { 336f, 78f, 10f, 7f, 0.5f },
                new float[] { 420f, 262f, 13f, 8f, 0.1f }, new float[] { 462f, 300f, 11f, 7f, -0.5f }, new float[] { 118f, 60f, 12f, 8f, 0.4f },
                new float[] { 258f, 44f, 13f, 8f, -0.3f }, new float[] { 112f, 180f, 12f, 8f, 0.2f }, new float[] { 300f, 232f, 12f, 8f, 0.7f },
            };
            for (int k = 0; k < dents.Length; k++)
                Dent(c, cls, dents[k][0], dents[k][1], dents[k][2], dents[k][3], dents[k][4], doodC, cream);
        }

        static void WavyLine(Canvas c, byte[] cls, float x0, float y0, float x1, float y1, float wave, float sw, float w, Rgba col, float alpha, float freq, int seed)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1f) return;
            float nx = -dy / len, ny = dx / len;
            int steps = (int)(len * 2f);
            int W = c.W, H = c.H;
            float rad = 2.0f + w * 0.5f;
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                float ph = t * len * freq + seed * 0.37f;
                float off = (float)Math.Sin(ph) * wave * 30f + (float)Math.Sin(ph * 2.3f + 1.3f) * wave * 12f;
                float fx = x0 + dx * t + nx * off;
                float fy = y0 + dy * t + ny * off;
                int ix0 = (int)(fx - rad - 1), ix1 = (int)(fx + rad + 1), iy0 = (int)(fy - rad - 1), iy1 = (int)(fy + rad + 1);
                for (int y = iy0; y <= iy1; y++)
                {
                    if (y < 0 || y >= H) continue;
                    for (int x = ix0; x <= ix1; x++)
                    {
                        if (x < 0 || x >= W) continue;
                        if (cls[y * W + x] != 1) continue;
                        float ddx = x - fx, ddy = y - fy;
                        float d = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                        if (d > rad) continue;
                        float cov = 1f - d / rad;
                        c.Blend(x, y, col, cov * cov * alpha * 0.85f);
                    }
                }
            }
        }

        static void Dent(Canvas c, byte[] cls, float cx, float cy, float rx, float ry, float rot, Rgba doodC, Rgba cream)
        {
            int W = c.W, H = c.H;
            float cr = (float)Math.Cos(rot), sr = (float)Math.Sin(rot);
            int x0 = (int)(cx - rx - 3), x1 = (int)(cx + rx + 3), y0 = (int)(cy - ry - 3), y1 = (int)(cy + ry + 3);
            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= H) continue;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= W) continue;
                    if (cls[y * W + x] != 1) continue;
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * cr + dy * sr, ly = -dx * sr + dy * cr;
                    float d = (lx / rx) * (lx / rx) + (ly / ry) * (ly / ry);
                    if (d > 1f) continue;
                    float k = 1f - d;
                    // soft dip (darker, upper-left) with a thin lit lip (lower-right)
                    if (ly < ry * 0.10f) c.Blend(x, y, doodC, 0.30f * k);
                    else c.Blend(x, y, cream, 0.34f * k);
                }
            }
        }

        static void DirtRims(Canvas c, byte[] cls, Rgba cream, Rgba doodC)
        {
            // cream lit rim on dirt pixels that border air; a soft shadow just above edges
            int W = c.W, H = c.H;
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    if (cls[row + x] != 1) continue;
                    bool down = y + 1 >= H || cls[row + W + x] != 1;
                    bool up = y == 0 || cls[row - W + x] != 1;
                    bool left = x == 0 || cls[row + x - 1] != 1;
                    bool right = x == W - 1 || cls[row + x + 1] != 1;
                    if (down || left || right)
                    {
                        c.Blend(x, y, cream, 0.90f);
                        continue;
                    }
                    if (up) { c.Blend(x, y, doodC, 0.35f); continue; }
                    // 2-3 px inner glow below a lit edge
                    if (y + 2 < H && cls[row + 2 * W + x] != 1 && cls[row + W + x] == 1) { c.Blend(x, y, cream, 0.45f); continue; }
                    if (x + 2 < W && cls[row + x + 2] != 1 && cls[row + x + 1] == 1) { c.Blend(x, y, cream, 0.45f); continue; }
                    if (x - 2 >= 0 && cls[row + x - 2] != 1 && cls[row + x - 1] == 1) { c.Blend(x, y, cream, 0.45f); continue; }
                    if (y + 3 < H && cls[row + 3 * W + x] != 1 && cls[row + 2 * W + x] == 1) { c.Blend(x, y, cream, 0.20f); continue; }
                    if (x + 3 < W && cls[row + x + 3] != 1 && cls[row + x + 2] == 1) { c.Blend(x, y, cream, 0.20f); continue; }
                    if (x - 3 >= 0 && cls[row + x - 3] != 1 && cls[row + x - 2] == 1) { c.Blend(x, y, cream, 0.20f); continue; }
                    if (y >= 2 && cls[row - 2 * W + x] != 1 && cls[row - W + x] == 1) { c.Blend(x, y, doodC, 0.30f); }
                }
            }
        }

        // ------------------------------------------------------------------
        //  Rock
        // ------------------------------------------------------------------

        static void RockShading(Canvas c, byte[] cls, Rgba rim, Rgba line)
        {
            int Cw = c.W, Ch = c.H;
            byte[] isRock = new byte[Cw * Ch];
            for (int i = 0; i < cls.Length; i++) isRock[i] = cls[i] == 2 ? (byte)1 : (byte)0;
            int[] dist = new int[Cw * Ch];
            for (int i = 0; i < dist.Length; i++) dist[i] = isRock[i] == 0 ? 0 : 99;
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    if (isRock[row + x] == 0) continue;
                    if (x == 0 || y == 0) { dist[row + x] = 1; continue; }
                    int d = dist[row + x];
                    int d1 = dist[row + x - 1] + 1, d2 = dist[row - Cw + x] + 1, d3 = dist[row - Cw + x - 1] + 1;
                    if (d1 < d) d = d1; if (d2 < d) d = d2; if (d3 < d) d = d3;
                    if (d > 8) d = 8;
                    dist[row + x] = d;
                }
            }
            for (int y = Ch - 1; y >= 0; y--)
            {
                int row = y * Cw;
                for (int x = Cw - 1; x >= 0; x--)
                {
                    if (isRock[row + x] == 0) continue;
                    if (x == Cw - 1 || y == Ch - 1) { dist[row + x] = 1; continue; }
                    int d = dist[row + x];
                    int d1 = dist[row + x + 1] + 1, d2 = dist[row + Cw + x] + 1, d3 = dist[row + Cw + x + 1] + 1;
                    if (d1 < d) d = d1; if (d2 < d) d = d2; if (d3 < d) d = d3;
                    if (d > 8) d = 8;
                    dist[row + x] = d;
                }
            }
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    if (isRock[row + x] == 0) continue;
                    int d = dist[row + x];
                    if (d <= 1) c.Blend(x, y, line, 0.80f);
                    else if (d == 2) c.Blend(x, y, rim, 0.60f);
                    else if (d == 3) c.Blend(x, y, rim, 0.36f);
                    else if (d == 4) c.Blend(x, y, rim, 0.18f);
                }
            }
            // craters: dark discs with a light crescent on the upper-left, like the original rock
            int pocks = Cw * Ch / 1100;
            for (int i = 0; i < pocks; i++)
            {
                float fx = Noise.Hash(i, 1, 211) * Cw;
                float fy = Noise.Hash(i, 2, 211) * Ch;
                int ix = (int)fx, iy = (int)fy;
                if (ix < 0 || iy < 0 || ix >= Cw || iy >= Ch) continue;
                if (isRock[iy * Cw + ix] == 0 || dist[iy * Cw + ix] < 8) continue;
                bool small = Noise.Hash(i, 4, 211) > 0.72f;
                float r = small ? 2.2f + Noise.Hash(i, 3, 211) * 2.2f : 5.0f + Noise.Hash(i, 3, 211) * 6.0f;
                float ang = Noise.Hash(i, 5, 211) * 6.283f;
                float ax = (float)Math.Cos(ang), ay = (float)Math.Sin(ang);
                int x0 = (int)(fx - r - 3), x1 = (int)(fx + r + 3), y0 = (int)(fy - r - 3), y1 = (int)(fy + r + 3);
                for (int y = y0; y <= y1; y++)
                {
                    if (y < 0 || y >= Ch) continue;
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x < 0 || x >= Cw) continue;
                        if (isRock[y * Cw + x] == 0) continue;
                        float dx = x - fx, dy = y - fy;
                        float d2 = dx * dx + dy * dy;
                        float rr = r * r;
                        if (d2 <= rr)
                        {
                            float k = 1f - d2 / rr;
                            c.Blend(x, y, new Rgba(0.33f, 0.28f, 0.52f), (small ? 0.34f : 0.34f) * (0.55f + 0.45f * k));
                        }
                        else if (!small && d2 <= rr * 1.9f)
                        {
                            float d = (float)Math.Sqrt(d2);
                            float nx = dx / d, ny = dy / d;
                            float side = nx * ax + ny * ay;
                            if (side < -0.25f)
                            {
                                float band = 1f - (d - r) / (r * 0.30f);
                                if (band > 0f) c.Blend(x, y, rim, 0.42f * band);
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        //  Brick joints (cistern)
        // ------------------------------------------------------------------

        static void BrickJoints(Canvas c, byte[] cls, Rgba dark, Rgba light)
        {
            int Cw = c.W, Ch = c.H;
            int bh = 20, bw = 38;
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                int by = y % bh;
                bool hmortar = by == 0 || by == bh - 1;
                int shift = ((y / bh) & 1) == 0 ? 0 : bw / 2;
                for (int x = 0; x < Cw; x++)
                {
                    if (cls[row + x] != 3) continue;
                    bool vm = ((x + shift) % bw) == 0 || ((x + shift) % bw) == 1;
                    if (hmortar || vm) { c.Blend(x, y, dark, 0.80f); continue; }
                    if (by == 1 || ((x + shift) % bw) == 2) c.Blend(x, y, light, 0.35f);
                    else if (by == bh - 2) c.Blend(x, y, dark, 0.25f);
                }
            }
            // dark outline around the brick silhouette
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    if (cls[row + x] != 3) continue;
                    bool edge = x == 0 || y == 0 || x == Cw - 1 || y == Ch - 1 ||
                                cls[row + x - 1] != 3 || cls[row + x + 1] != 3 ||
                                cls[row - Cw + x] != 3 || cls[row + Cw + x] != 3;
                    if (edge) c.Blend(x, y, new Rgba(0.02f, 0.10f, 0.10f), 0.85f);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Pipe (plumbing drawn on top of the rock)
        // ------------------------------------------------------------------

        static void PaintPipe(Canvas c)
        {
            // Traced from the reference art (field pixels = orig * 1.5): the pipe leaves the
            // bucket collar, runs up-right to a fat elbow hood and then plunges down-right off the field.
            Vec2 p0 = new Vec2(312f, 378f);
            Vec2 p1 = new Vec2(396f, 354f);
            Vec2 p2 = new Vec2(424f, 343f);
            Vec2 p3 = new Vec2(470f, 462f);
            float w = 11f;
            Rgba body = new Rgba(0.62f, 0.76f, 0.76f);
            Rgba bodyHi = new Rgba(0.86f, 0.94f, 0.93f);
            Rgba bodyLo = new Rgba(0.46f, 0.62f, 0.64f);
            Rgba edge = new Rgba(0.09f, 0.19f, 0.26f);
            // outline
            c.StrokeLine(p0.X, p0.Y, p1.X, p1.Y, w + 5.5f, edge);
            c.StrokeLine(p1.X, p1.Y, p2.X, p2.Y, w + 5.5f, edge);
            c.StrokeLine(p2.X, p2.Y, p3.X, p3.Y, w + 5.5f, edge);
            // shadow side
            c.StrokeLine(p0.X + 1f, p0.Y + 3f, p1.X + 1f, p1.Y + 3f, w + 1f, bodyLo);
            c.StrokeLine(p1.X + 1f, p1.Y + 3f, p2.X + 1f, p2.Y + 3f, w + 1f, bodyLo);
            c.StrokeLine(p2.X + 2f, p2.Y + 3f, p3.X + 2f, p3.Y + 3f, w + 1f, bodyLo);
            // body
            c.StrokeLine(p0.X, p0.Y, p1.X, p1.Y, w, body);
            c.StrokeLine(p1.X, p1.Y, p2.X, p2.Y, w, body);
            c.StrokeLine(p2.X, p2.Y, p3.X, p3.Y, w, body);
            // top highlight
            c.StrokeLine(p0.X, p0.Y - 2.6f, p1.X, p1.Y - 2.6f, w * 0.30f, bodyHi);
            c.StrokeLine(p1.X, p1.Y - 2.6f, p2.X, p2.Y - 2.6f, w * 0.30f, bodyHi);
            c.StrokeLine(p2.X - 2.4f, p2.Y + 1f, p3.X - 2.4f, p3.Y + 1f, w * 0.28f, bodyHi);
            // fat elbow hood at the bend (rounded cap over the corner)
            c.FillCircle(p2.X + 3f, p2.Y + 4f, 21f, edge);
            c.FillCircle(p2.X + 3f, p2.Y + 4f, 17f, bodyLo);
            c.FillCircle(p2.X + 2f, p2.Y + 2f, 15f, body);
            c.FillEllipse(p2.X - 2f, p2.Y - 3f, 10f, 6f, bodyHi);
            c.FillCircle(p2.X + 5f, p2.Y + 8f, 4.5f, new Rgba(0.30f, 0.44f, 0.48f));
            // collar ring where the pipe meets the bucket
            c.FillCircle(p0.X, p0.Y, 15.5f, edge);
            c.FillCircle(p0.X, p0.Y, 12.5f, bodyLo);
            c.FillCircle(p0.X - 1f, p0.Y - 2f, 10.5f, body);
            c.FillEllipse(p0.X - 3f, p0.Y - 5f, 6.5f, 4f, bodyHi);
            c.FillCircle(p0.X + 1f, p0.Y + 3f, 4f, new Rgba(0.30f, 0.44f, 0.48f));
            // vertical stub from the bucket down to the porthole (field-local x~243, y 452..512)
            float sx = 243f;
            c.FillRect(sx - 15f, 446f, sx + 15f, 460f, edge);
            c.FillRect(sx - 11f, 449f, sx + 11f, 457f, body);
            c.FillRect(sx - 11f, 458f, sx + 11f, 498f, edge);
            c.FillRect(sx - 7f, 460f, sx + 7f, 496f, body);
            c.FillRect(sx - 6f, 460f, sx - 2f, 496f, bodyHi);
            c.FillRect(sx - 6f, 488f, sx + 6f, 496f, bodyLo);
            c.FillRect(sx - 14f, 496f, sx + 14f, 508f, edge);
            c.FillRect(sx - 10f, 499f, sx + 10f, 505f, body);
            c.FillRect(sx - 8f, 500f, sx + 8f, 502f, bodyHi);
        }
    }
}


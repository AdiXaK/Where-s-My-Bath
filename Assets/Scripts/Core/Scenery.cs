// Scenery for the cellular-automaton world: the portrait field (one map character
// = one cell, 4 px each, 480x720 inside the 1280x720 virtual screen) is painted
// from the cell grid itself.  Nothing here knows about tiles: dirt, rock, brick are
// continuous raster shapes, and every decoration is clipped by per-material masks
// taken from the cell grid (not from colours).  Palette and shapes are traced from
// the original 1-1 artwork.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Scenery
    {
        // ---- measured 1-1 palette (field pixels = orig * 1.5) -------------------------
        static readonly Rgba DirtLight = new Rgba(0.745f, 0.459f, 0.259f);   // #be7542
        static readonly Rgba DirtDark = new Rgba(0.710f, 0.408f, 0.192f);    // #b56831
        static readonly Rgba DirtLow = new Rgba(0.667f, 0.380f, 0.172f);     // #aa612c
        static readonly Rgba DirtDoodle = new Rgba(0.620f, 0.345f, 0.155f);  // #9e5827
        static readonly Rgba DirtCream = new Rgba(0.957f, 0.812f, 0.588f);   // #f4cfa0
        static readonly Rgba RockBase = new Rgba(0.482f, 0.424f, 0.678f);    // #7b6cad
        static readonly Rgba RockDeep = new Rgba(0.388f, 0.333f, 0.576f);    // #635593
        static readonly Rgba RockBevel = new Rgba(0.647f, 0.612f, 0.788f);   // #a59cc9
        static readonly Rgba RockLine = new Rgba(0.227f, 0.161f, 0.416f);    // #3a296a
        static readonly Rgba CraterDark = new Rgba(0.384f, 0.329f, 0.560f);  // #62548f
        static readonly Rgba CraterLight = new Rgba(0.616f, 0.580f, 0.816f); // #9d94d0
        static readonly Rgba BrickBase = new Rgba(0.063f, 0.231f, 0.224f);   // #103b39
        static readonly Rgba BrickDark = new Rgba(0.031f, 0.165f, 0.165f);   // #082a2a
        static readonly Rgba BrickLight = new Rgba(0.114f, 0.333f, 0.310f);  // #1d554f
        static readonly Rgba BrickMortar = new Rgba(0.016f, 0.110f, 0.110f); // #041c1c
        static readonly Rgba Cav1 = new Rgba(0.085f, 0.065f, 0.06f);
        static readonly Rgba Cav2 = new Rgba(0.045f, 0.035f, 0.03f);
        // plumbing
        static readonly Rgba PipeBody = new Rgba(0.498f, 0.639f, 0.678f);
        static readonly Rgba PipeHi = new Rgba(0.725f, 0.851f, 0.871f);
        static readonly Rgba PipeLo = new Rgba(0.310f, 0.478f, 0.518f);
        static readonly Rgba PipeEdge = new Rgba(0.063f, 0.165f, 0.200f);
        static readonly Rgba HoodBody = new Rgba(0.435f, 0.600f, 0.561f);
        static readonly Rgba HoodHi = new Rgba(0.655f, 0.788f, 0.753f);
        static readonly Rgba HoodLo = new Rgba(0.239f, 0.416f, 0.408f);
        static readonly Rgba BucketBody = new Rgba(0.067f, 0.314f, 0.306f);
        static readonly Rgba BucketHi = new Rgba(0.110f, 0.388f, 0.376f);
        static readonly Rgba BucketLo = new Rgba(0.039f, 0.227f, 0.227f);
        static readonly Rgba BucketEdge = new Rgba(0.027f, 0.165f, 0.176f);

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

            int n = W * H, waterCount = 0;
            for (int i = 0; i < n; i++)
                if (mat[i] == (byte)MatId.Water) waterCount++;
            bool measured = waterCount > 300 && H * py == 720 && W * px == 480;
            // The traced 1-1 plumbing sprite sits at fixed design coordinates — only valid when the
            // faucet cells are exactly where the reference level puts them.
            {
                int fMinX = int.MaxValue, fMaxX = -1, fMinY = int.MaxValue, fMaxY = -1;
                for (int cy = 0; cy < H; cy++)
                    for (int cx = 0; cx < W; cx++)
                        if (sp[cy * W + cx] == (byte)SpecialId.Faucet)
                        {
                            if (cx < fMinX) fMinX = cx; if (cx > fMaxX) fMaxX = cx;
                            if (cy < fMinY) fMinY = cy; if (cy > fMaxY) fMaxY = cy;
                        }
                LastTerrainMeasured = measured && fMinX == 57 && fMaxX == 73 && fMinY == 68 && fMaxY == 85;
            }

            // cells hugging the porthole zone: the map's 'b' shape is a coarse circle, so the
            // cells that fill the gaps around it must read as rock, never as dirt or cave.
            // A one-cell ring is enough: the drawn porthole silhouette (radius = the 'b'
            // bounding box half-width) covers the zone itself, so the halo only has to hide
            // the coarse cell steps right at the outline.
            byte[] roomHalo = new byte[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (zone[y * W + x] != 2 && sp[y * W + x] != (byte)SpecialId.Room) continue;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int nx = x + ox, ny = y + oy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            roomHalo[ny * W + nx] = 1;
                        }
                }

            // The porthole sprite paints a true circle; the coarse 'b' cells of the map leave small
            // pockets of dirt/air under that circle's rim.  Measure the room circle (same bbox as
            // RenderLevel.RoomBounds) and force every cell under it to plain rock.
            {
                int rMinX = int.MaxValue, rMaxX = -1, rMinY = int.MaxValue, rMaxY = -1;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (sp[y * W + x] == (byte)SpecialId.Room)
                        {
                            if (x < rMinX) rMinX = x; if (x > rMaxX) rMaxX = x;
                            if (y < rMinY) rMinY = y; if (y > rMaxY) rMaxY = y;
                        }
                if (rMaxX >= 0)
                {
                    float rcx = (rMinX + rMaxX + 1) * 0.5f * px;                  // field px from left
                    float rcyBottom = (rMinY + rMaxY + 1) * 0.5f * py;            // px from the bottom
                    float rw = (rMaxX - rMinX + 1) * 0.5f * px, rh = (rMaxY - rMinY + 1) * 0.5f * py;
                    float rr = rw < rh ? rw : rh;
                    float lim = rr + 16f;                                          // covers the sprite halo + cell corners
                    for (int cy = 0; cy < H; cy++)
                    {
                        float dy = (cy + 0.5f) * py - rcyBottom;
                        for (int cx = 0; cx < W; cx++)
                        {
                            float dx = (cx + 0.5f) * px - rcx;
                            if (dx * dx + dy * dy <= lim * lim) roomHalo[cy * W + cx] = 1;
                        }
                    }
                }
            }

            // ---- per-pixel class masks from the cell grid ----------------
            //  0 air/cave, 1 dirt, 2 rock, 3 brick, 4 room-behind, 5 other, 6 water
            byte[] cls = new byte[Cw * Ch];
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
                    // The porthole zone (the 'b' cells plus the 1-2 cell halo of rock/dirt around
                    // them) is drawn as plain rock: the room picture covers its centre, and any
                    // leftover ring around it must never show dirt/cave colours.
                    byte k;
                    if (sp[i] == (byte)SpecialId.Room || zone[i] == 2 || roomHalo[i] != 0) k = 4;
                    else if (m == (byte)MatId.Rock) k = 2;
                    else if (m == (byte)MatId.Brick) k = 3;
                    else if (m == (byte)MatId.Water) k = 6;
                    else if (m == (byte)MatId.Air)
                    {
                        if (sp[i] == (byte)SpecialId.Faucet) k = 5;
                        else if (zone[i] == 1) k = 1;      // duck nest: dirt base, the nest sprite goes on top
                        else k = 0;
                    }
                    else if (m == (byte)MatId.Dirt) k = 1;
                    else k = 5;
                    cls[row + x] = k;
                }
            }

            // ---- 1) base fills ---------------------------------------------
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    byte k = cls[row + x];
                    int o = (row + x) * 4;
                    if (k == 1)
                    {
                        // dirt: light base with a soft darker tone towards the bottom
                        float ty = (float)y / Ch;
                        dst[o] = B(DirtLight.R + (DirtDark.R - DirtLight.R) * (ty * 0.8f));
                        dst[o + 1] = B(DirtLight.G + (DirtDark.G - DirtLight.G) * (ty * 0.8f));
                        dst[o + 2] = B(DirtLight.B + (DirtDark.B - DirtLight.B) * (ty * 0.8f));
                        dst[o + 3] = 255;
                    }
                    else if (k == 2 || k == 4)
                    {
                        // rock: flat lavender #7b6cad; the bottom zone is the darker #635593 with a
                        // blocky stepped upper edge (traced from the reference)
                        float edgeY = measured ? RockDeepEdge(x) : Ch * 0.86f;
                        float t = MathUtil.Clamp01((y - edgeY) / 4f + 0.5f);
                        float dither = (Noise.Hash(x, y, 403) - 0.5f) * 0.012f;
                        dst[o] = B(RockBase.R + (RockDeep.R - RockBase.R) * t + dither);
                        dst[o + 1] = B(RockBase.G + (RockDeep.G - RockBase.G) * t + dither);
                        dst[o + 2] = B(RockBase.B + (RockDeep.B - RockBase.B) * t + dither);
                        dst[o + 3] = 255;
                    }
                    else if (k == 3)
                    {
                        dst[o] = B(BrickBase.R); dst[o + 1] = B(BrickBase.G); dst[o + 2] = B(BrickBase.B); dst[o + 3] = 255;
                    }
                    else
                    {
                        // open air / faucet cells: the brick back wall
                        Canvas wall = WallCanvas;
                        int wx = x < wall.W ? x : wall.W - 1, wy = y < wall.H ? y : wall.H - 1;
                        int wi = (wy * wall.W + wx) * 4;
                        dst[o] = wall.Px[wi]; dst[o + 1] = wall.Px[wi + 1]; dst[o + 2] = wall.Px[wi + 2]; dst[o + 3] = 255;
                    }
                }
            }

            // ---- 2) dirt decor (strata bands, doodle arcs, pits) -------------
            DirtDecor(c, cls);
            // ---- 3) rock (craters, bevel rim, outline) -----------------------
            RockShading(c, cls);
            // ---- 4) dirt edges (cream rim next to water, soft highlight next to air)
            DirtRims(c, cls);
            // ---- 5) cistern bricks (rounded bricks, mortar, drips into the water)
            BrickJoints(c, cls);
            // ---- 6) damp stain on the rock under the bucket (the pipe assembly itself is a
            //         separate baked sprite, see PlumbingSprite) ------------------------
            if (measured) PaintStain(c);
        }

        // ------------------------------------------------------------------
        //  Dirt decor
        // ------------------------------------------------------------------

        static void DirtDecor(Canvas c, byte[] cls)
        {
            int W = c.W, H = c.H;
            // broad soft strata bands: long gentle waves that split the dirt into lighter and darker layers
            for (int pass = 0; pass < 4; pass++)
            {
                float yBase, amp, freq, ph, halfH, alpha;
                Rgba col;
                if (pass == 0) { yBase = 160f; amp = 34f; freq = 0.010f; ph = 0.4f; halfH = 26f; alpha = 0.42f; col = DirtDark; }
                else if (pass == 1) { yBase = 300f; amp = 26f; freq = 0.013f; ph = 2.1f; halfH = 20f; alpha = 0.36f; col = DirtDark; }
                else if (pass == 2) { yBase = 420f; amp = 30f; freq = 0.011f; ph = 4.0f; halfH = 24f; alpha = 0.40f; col = DirtDark; }
                else { yBase = 520f; amp = 22f; freq = 0.014f; ph = 5.2f; halfH = 18f; alpha = 0.30f; col = DirtLow; }
                for (int y = 0; y < H; y++)
                {
                    int row = y * W;
                    for (int x = 0; x < W; x++)
                    {
                        if (cls[row + x] != 1) continue;
                        float cyx = yBase + (float)Math.Sin(x * freq + ph) * amp + (float)Math.Sin(x * freq * 2.3f + ph * 1.7f) * amp * 0.35f;
                        float d = Math.Abs(y - cyx);
                        if (d > halfH) continue;
                        float k = 1f - d / halfH;
                        c.Blend(x, y, col, alpha * k * k);
                    }
                }
            }
            // thin engraved lines: cream crest with a dark crevice right under it
            StrataLine(c, cls, 12f, 86f, 300f, 44f, 16f, 0.011f, 0.6f, 2.2f, DirtCream, 0.55f);
            StrataLine(c, cls, 12f, 91f, 300f, 49f, 16f, 0.011f, 0.6f, 2.6f, DirtDoodle, 0.42f);
            StrataLine(c, cls, 260f, 250f, 478f, 206f, 14f, 0.012f, 2.4f, 2.2f, DirtCream, 0.50f);
            StrataLine(c, cls, 260f, 255f, 478f, 211f, 14f, 0.012f, 2.4f, 2.6f, DirtDoodle, 0.40f);
            StrataLine(c, cls, 40f, 420f, 330f, 372f, 18f, 0.010f, 4.2f, 2.2f, DirtCream, 0.45f);
            StrataLine(c, cls, 40f, 425f, 330f, 377f, 18f, 0.010f, 4.2f, 2.6f, DirtDoodle, 0.36f);
            StrataLine(c, cls, 110f, 520f, 420f, 470f, 15f, 0.013f, 1.3f, 2.0f, DirtCream, 0.38f);

            // doodle arcs: plenty of small "c"/"u" strokes scattered over the dirt like in the reference
            int count = (int)(W * H / 1050f);
            for (int i = 0; i < count; i++)
            {
                float fx = Noise.Hash(i, 11, 311) * W;
                float fy = Noise.Hash(i, 12, 311) * H;
                int ix = (int)fx, iy = (int)fy;
                if (ix < 0 || iy < 0 || ix >= W || iy >= H || cls[iy * W + ix] != 1) continue;
                float r = 4.5f + Noise.Hash(i, 13, 311) * 6.0f;
                float a0 = Noise.Hash(i, 14, 311) * 6.283f;
                float span = 1.5f + Noise.Hash(i, 15, 311) * 1.1f;
                DoodleArc(c, cls, fx, fy, r, a0, span, DirtDoodle, 0.34f);
            }
            // little round pits (darker dip with a lit lip below) — the "pebble" texture of the original
            int pits = (int)(W * H / 5200f);
            for (int i = 0; i < pits; i++)
            {
                float fx = Noise.Hash(i, 21, 313) * W;
                float fy = Noise.Hash(i, 22, 313) * H;
                int ix = (int)fx, iy = (int)fy;
                if (ix < 0 || iy < 0 || ix >= W || iy >= H || cls[iy * W + ix] != 1) continue;
                float rx = 6.5f + Noise.Hash(i, 23, 313) * 9.0f;
                float ry = rx * (0.62f + Noise.Hash(i, 24, 313) * 0.25f);
                Pit(c, cls, fx, fy, rx, ry, DirtDoodle, DirtCream);
            }
        }

        static void StrataLine(Canvas c, byte[] cls, float x0, float y0, float x1, float y1, float amp, float freq, float ph, float w, Rgba col, float alpha)
        {
            int W = c.W, H = c.H;
            float dx = x1 - x0;
            float len = (float)Math.Abs(dx);
            int steps = (int)(len);
            if (steps < 1) return;
            float rad = w * 0.5f + 0.9f;
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                float fx = x0 + dx * t;
                float fy = y0 + (y1 - y0) * t + (float)Math.Sin(fx * freq + ph) * amp + (float)Math.Sin(fx * freq * 2.1f + ph * 0.7f) * amp * 0.45f;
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
                        c.Blend(x, y, col, cov * alpha);
                    }
                }
            }
        }

        static void DoodleArc(Canvas c, byte[] cls, float cx, float cy, float r, float a0, float span, Rgba col, float alpha)
        {
            int W = c.W, H = c.H;
            int steps = (int)(r * span * 2.2f) + 4;
            float th = 1.5f;                        // half thickness
            for (int s = 0; s <= steps; s++)
            {
                float a = a0 + span * s / steps;
                float fx = cx + (float)Math.Cos(a) * r;
                float fy = cy + (float)Math.Sin(a) * r * 0.72f;
                int ix0 = (int)(fx - th - 1), ix1 = (int)(fx + th + 1), iy0 = (int)(fy - th - 1), iy1 = (int)(fy + th + 1);
                for (int y = iy0; y <= iy1; y++)
                {
                    if (y < 0 || y >= H) continue;
                    for (int x = ix0; x <= ix1; x++)
                    {
                        if (x < 0 || x >= W) continue;
                        if (cls[y * W + x] != 1) continue;
                        float ddx = x - fx, ddy = y - fy;
                        float d = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                        if (d > th + 0.8f) continue;
                        c.Blend(x, y, col, alpha * MathUtil.Clamp01(1f - d / (th + 0.8f)));
                    }
                }
            }
        }

        static void Pit(Canvas c, byte[] cls, float cx, float cy, float rx, float ry, Rgba dood, Rgba cream)
        {
            int W = c.W, H = c.H;
            int x0 = (int)(cx - rx - 3), x1 = (int)(cx + rx + 3), y0 = (int)(cy - ry - 5), y1 = (int)(cy + ry + 5);
            for (int y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= H) continue;
                for (int x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= W) continue;
                    if (cls[y * W + x] != 1) continue;
                    float dx = (x - cx) / rx, dy = (y - cy) / ry;
                    float d = dx * dx + dy * dy;
                    if (d < 1f)
                    {
                        float k = 1f - d;
                        c.Blend(x, y, dood, 0.30f * k);
                    }
                    else if (d < 1.55f && dy > 0.35f)
                    {
                        c.Blend(x, y, cream, 0.26f * (1.55f - d) / 0.55f);
                    }
                }
            }
        }

        static void DirtRims(Canvas c, byte[] cls)
        {
            // cream rim along dirt next to water (the bowl border of the original), softer highlight next to air
            int W = c.W, H = c.H;
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    if (cls[row + x] != 1) continue;
                    bool waterNear = false, airNear = false;
                    for (int oy = -3; oy <= 3; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= H) continue;
                        for (int ox = -3; ox <= 3; ox++)
                        {
                            int nx = x + ox;
                            if (nx < 0 || nx >= W) continue;
                            int dd = ox * ox + oy * oy;
                            if (dd > 10) continue;
                            byte k = cls[ny * W + nx];
                            if (k == 6) waterNear = true;
                            else if (k == 0) airNear = true;
                        }
                    }
                    if (waterNear)
                    {
                        // 3 px cream ring hugging the water
                        bool tight = false;
                        for (int oy = -2; oy <= 2 && !tight; oy++)
                            for (int ox = -2; ox <= 2; ox++)
                            {
                                int ny = y + oy, nx = x + ox;
                                if (ny < 0 || ny >= H || nx < 0 || nx >= W) continue;
                                if (ox * ox + oy * oy <= 5 && cls[ny * W + nx] == 6) { tight = true; break; }
                            }
                        if (tight) c.Blend(x, y, DirtCream, 0.92f);
                        else c.Blend(x, y, DirtCream, 0.35f);
                    }
                    else if (airNear)
                    {
                        bool edge = false;
                        for (int oy = -1; oy <= 1 && !edge; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                int ny = y + oy, nx = x + ox;
                                if (ny < 0 || ny >= H || nx < 0 || nx >= W) continue;
                                byte k = cls[ny * W + nx];
                                if (k == 0 || k == 5) { edge = true; break; }
                            }
                        if (edge) c.Blend(x, y, DirtCream, 0.42f);
                        else c.Blend(x, y, DirtCream, 0.16f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        //  Rock
        // ------------------------------------------------------------------

        // Stepped upper edge of the darker bottom rock zone (orig pixels * 1.5): a "chip" profile
        // with flat terraces and short ramps, measured from the reference.
        static float RockDeepEdge(int x)
        {
            // breakpoints (field px) traced from the reference mask: x -> y of the step
            // left part: 0..135, middle dip around the porthole 120..360, right rise 345..480
            float[] xs = { 0f, 30f, 42f, 53f, 63f, 84f, 95f, 119f, 122f, 134f, 136f, 142f, 186f, 297f, 300f, 315f, 333f, 351f, 359f, 372f, 375f, 392f, 402f, 417f, 447f, 456f, 471f, 480f };
            float[] ys = { 643f, 643f, 661f, 661f, 686f, 686f, 668f, 668f, 696f, 696f, 706f, 706f, 708f, 702f, 692f, 692f, 675f, 675f, 668f, 668f, 650f, 650f, 611f, 611f, 625f, 625f, 703f, 703f };
            int n = xs.Length;
            if (x <= xs[0]) return ys[0];
            if (x >= xs[n - 1]) return ys[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                if (x >= xs[i] && x <= xs[i + 1])
                {
                    float t = (x - xs[i]) / Math.Max(1f, xs[i + 1] - xs[i]);
                    // terraces are flat: use a sharp sigmoid so steps look chipped, not sloped
                    float st = MathUtil.Clamp01((t - 0.72f) / 0.28f);
                    float e = st * st * (3f - 2f * st);
                    return ys[i] + (ys[i + 1] - ys[i]) * e;
                }
            }
            return ys[n - 1];
        }

        static void RockShading(Canvas c, byte[] cls)
        {
            int Cw = c.W, Ch = c.H;
            byte[] isRock = new byte[Cw * Ch];
            // the porthole zone and its halo are painted as rock too: they must not carve a
            // bevel/outline ring around the room (the room sprite brings its own round silhouette)
            for (int i = 0; i < cls.Length; i++) isRock[i] = (cls[i] == 2 || cls[i] == 4) ? (byte)1 : (byte)0;
            // distance (px) from the rock boundary; boundary = anything not rock
            int[] dist = new int[Cw * Ch];
            for (int i = 0; i < dist.Length; i++) dist[i] = isRock[i] == 0 ? 0 : 99;
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    if (isRock[row + x] == 0) continue;
                    // the screen edges are not rock borders (the reference has no outline there)
                    int d = dist[row + x];
                    if (x > 0)
                    {
                        int d1 = dist[row + x - 1] + 1;
                        if (d1 < d) d = d1;
                        if (y > 0) { int d3 = dist[row - Cw + x - 1] + 1; if (d3 < d) d = d3; }
                    }
                    if (y > 0) { int d2 = dist[row - Cw + x] + 1; if (d2 < d) d = d2; }
                    if (d > 12) d = 12;
                    dist[row + x] = d;
                }
            }
            for (int y = Ch - 1; y >= 0; y--)
            {
                int row = y * Cw;
                for (int x = Cw - 1; x >= 0; x--)
                {
                    if (isRock[row + x] == 0) continue;
                    int d2b = dist[row + x];
                    if (x < Cw - 1)
                    {
                        int d1 = dist[row + x + 1] + 1;
                        if (d1 < d2b) d2b = d1;
                        if (y < Ch - 1) { int d3 = dist[row + Cw + x + 1] + 1; if (d3 < d2b) d2b = d3; }
                    }
                    if (y < Ch - 1) { int d2 = dist[row + Cw + x] + 1; if (d2 < d2b) d2b = d2; }
                    if (d2b > 12) d2b = 12;
                    dist[row + x] = d2b;
                }
            }
            // craters: dark discs (#62548f) with a pale crescent on the upper-left side (#9d94d0);
            // density and size traced from the reference rock face
            int pocks = Cw * Ch / 900;
            for (int i = 0; i < pocks; i++)
            {
                float fx = Noise.Hash(i, 1, 211) * Cw;
                float fy = Noise.Hash(i, 2, 211) * Ch;
                int ix = (int)fx, iy = (int)fy;
                if (ix < 0 || iy < 0 || ix >= Cw || iy >= Ch) continue;
                if (isRock[iy * Cw + ix] == 0 || dist[iy * Cw + ix] < 7) continue;
                float pick = Noise.Hash(i, 4, 211);
                bool arcOnly = pick > 0.62f;             // crescent-only little groove
                float r = arcOnly ? 5.0f + Noise.Hash(i, 3, 211) * 4.5f : 3.2f + Noise.Hash(i, 3, 211) * 4.4f;
                float ang = 2.2f + Noise.Hash(i, 5, 211) * 1.9f;   // upper-left crescent (y-down canvas)
                float ax = (float)Math.Cos(ang), ay = (float)Math.Sin(ang);
                int x0 = (int)(fx - r - 4), x1 = (int)(fx + r + 4), y0 = (int)(fy - r - 4), y1 = (int)(fy + r + 4);
                for (int y = y0; y <= y1; y++)
                {
                    if (y < 0 || y >= Ch) continue;
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x < 0 || x >= Cw) continue;
                        if (isRock[y * Cw + x] == 0 || dist[y * Cw + x] < 6) continue;
                        float dx = x - fx, dy = y - fy;
                        float d2 = dx * dx + dy * dy;
                        float rr = r * r;
                        if (d2 <= rr)
                        {
                            if (!arcOnly)
                            {
                                float k = 0.5f + 0.5f * (1f - d2 / rr);
                                c.Blend(x, y, CraterDark, 0.88f * k);
                            }
                            else
                            {
                                // shallow groove: only the shadowed crescent inside the disc
                                float d = (float)Math.Sqrt(d2);
                                float side = (dx * ax + dy * ay) / (d + 0.001f);
                                if (side > -0.05f) c.Blend(x, y, CraterDark, 0.55f * (1f - d / r));
                            }
                        }
                        else if (d2 <= rr * 1.9f && !arcOnly)
                        {
                            float d = (float)Math.Sqrt(d2);
                            float nx = dx / d, ny = dy / d;
                            float side = nx * ax + ny * ay;
                            if (side < -0.05f)
                            {
                                float band = 1f - (d - r) / (r * 0.36f);
                                if (band > 0f) c.Blend(x, y, CraterLight, 0.85f * band);
                            }
                        }
                    }
                }
            }
            // silhouette: dark-purple outline (2 px) + pale bevel band (~9 px) inside the rock
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                for (int x = 0; x < Cw; x++)
                {
                    if (isRock[row + x] == 0) continue;
                    int d = dist[row + x];
                    if (d <= 1) c.Blend(x, y, RockLine, 0.95f);
                    else if (d == 2) c.Blend(x, y, RockLine, 0.55f);
                    else if (d == 3) c.Blend(x, y, RockBevel, 0.92f);
                    else if (d <= 8) c.Blend(x, y, RockBevel, 0.92f);
                    else if (d == 9) c.Blend(x, y, RockBevel, 0.55f);
                    else if (d == 10) c.Blend(x, y, RockBevel, 0.25f);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Cistern bricks
        // ------------------------------------------------------------------

        static void BrickJoints(Canvas c, byte[] cls)
        {
            int Cw = c.W, Ch = c.H;
            // bottom edge of the brick body per column (for the drips that hang into the water)
            int[] bottom = new int[Cw];
            int leftX = Cw, rightX = -1;
            for (int x = 0; x < Cw; x++)
            {
                bottom[x] = -1;
                for (int y = Ch - 1; y >= 0; y--)
                {
                    if (cls[y * Cw + x] == 3) { bottom[x] = y; break; }
                }
                if (bottom[x] >= 0) { if (x < leftX) leftX = x; if (x > rightX) rightX = x; }
            }
            if (rightX < leftX) return;

            // drip scallops hanging from the brick bottom into the water basin
            int period = 30;
            for (int x = leftX; x <= rightX; x++)
            {
                int y0 = bottom[x];
                if (y0 < 0) continue;
                float ph = ((x - leftX) % period) - period * 0.5f;
                float h = 10f * MathUtil.Sqrt(MathUtil.Clamp01(1f - (ph / (period * 0.5f)) * (ph / (period * 0.5f))));
                for (int y = y0 + 1; y <= y0 + (int)h + 1 && y < Ch; y++)
                {
                    if (cls[y * Cw + x] != 6) continue;      // only over water
                    float t = (float)(y - y0) / (h + 0.001f);
                    c.Blend(x, y, BrickDark, 0.92f * MathUtil.Clamp01(1f - t * 0.35f));
                }
            }

            // rounded bricks in staggered rows
            int bh = 15, bw = 42, gap = 3;
            for (int y = 0; y < Ch; y++)
            {
                int row = y * Cw;
                int r = y / bh;
                int ly = y - r * bh;
                int shift = (r & 1) == 0 ? 0 : bw / 2;
                for (int x = 0; x < Cw; x++)
                {
                    if (cls[row + x] != 3) continue;
                    int lx = (x + shift) % bw;
                    // mortar cross
                    if (ly < gap || lx < gap) { c.Blend(x, y, BrickMortar, 0.90f); continue; }
                    // rounded corners of each brick face
                    int rx = lx < bw - gap ? (gap + 4 - lx) : 0;
                    int ry = 0;
                    if (ly < gap + 3) ry = gap + 3 - ly;
                    if (ly > bh - gap - 4) ry = ly - (bh - gap - 4);
                    if ((lx == gap || lx == bw - 1) && (ly == gap || ly == bh - 1)) { c.Blend(x, y, BrickMortar, 0.9f); continue; }
                    if (rx > 0 && ry > 0 && rx * rx + ry * ry > 16) { c.Blend(x, y, BrickMortar, 0.75f); continue; }
                    // face colour: slight per-brick variation, lit top edge, shaded bottom
                    int bx = (x + shift) / bw;
                    float hv = Noise.Hash(bx, r, 431);
                    if (ly >= gap && ly < gap + 2) c.Blend(x, y, BrickLight, 0.55f + 0.25f * hv);
                    else if (ly >= bh - 3) c.Blend(x, y, BrickDark, 0.65f);
                    else if (lx >= gap && lx < gap + 2) c.Blend(x, y, BrickLight, 0.28f);
                    else if (lx >= bw - 3) c.Blend(x, y, BrickDark, 0.35f);
                    else if (hv > 0.72f) c.Blend(x, y, BrickLight, 0.16f + 0.18f * (hv - 0.72f) / 0.28f);
                    else if (hv < 0.22f) c.Blend(x, y, BrickDark, 0.22f);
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
                    if (edge) c.Blend(x, y, new Rgba(0.01f, 0.07f, 0.08f), 0.92f);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Plumbing: bucket, collar, pipe, elbow hood, stub, drip stain
        //  (all coordinates traced from the reference, field px = orig * 1.5)
        // ------------------------------------------------------------------

        static void RotRoundRect(Canvas c, float cx, float cy, float hw, float hh, float rad, float ang, Rgba col, float cov)
        {
            float ca = (float)Math.Cos(ang), sa = (float)Math.Sin(ang);
            float bound = (float)Math.Sqrt(hw * hw + hh * hh) + 2f;
            int x0 = (int)(cx - bound), x1 = (int)(cx + bound), y0 = (int)(cy - bound), y1 = (int)(cy + bound);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float lx = dx * ca + dy * sa, ly = -dx * sa + dy * ca;
                    float qx = Math.Abs(lx) - (hw - rad), qy = Math.Abs(ly) - (hh - rad);
                    float ax = qx > 0f ? qx : 0f, ay = qy > 0f ? qy : 0f;
                    float outside = (float)Math.Sqrt(ax * ax + ay * ay);
                    float inside = Math.Min(Math.Max(qx, qy), 0f);
                    float d = outside + inside - rad;
                    float a = MathUtil.Clamp01(0.5f - d) * cov;
                    if (a > 0f) c.Blend(x, y, col, a);
                }
            }
        }

        static void ThickLine(Canvas c, float x0, float y0, float x1, float y1, float w, Rgba col)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len2 = dx * dx + dy * dy;
            float r = w * 0.5f;
            int ix0 = (int)(Math.Min(x0, x1) - r - 2), ix1 = (int)(Math.Max(x0, x1) + r + 2);
            int iy0 = (int)(Math.Min(y0, y1) - r - 2), iy1 = (int)(Math.Max(y0, y1) + r + 2);
            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f - x0, py = y + 0.5f - y0;
                    float t = len2 > 0.0001f ? MathUtil.Clamp01((px * dx + py * dy) / len2) : 0f;
                    float qx = px - dx * t, qy = py - dy * t;
                    float d = (float)Math.Sqrt(qx * qx + qy * qy) - r;
                    float a = MathUtil.Clamp01(0.5f - d);
                    if (a > 0f) c.Blend(x, y, col, a);
                }
            }
        }

        // ---- plumbing helpers: coordinates are the 320x480 design space of the reference ----
        // (canvas px = design px * 1.5 because the reference is a 320 px-wide phone screenshot
        //  and the field is 480 px wide; room art uses the same design space.)

        static void DLine(Canvas c, float x0, float y0, float x1, float y1, float w, Rgba col)
        {
            ThickLine(c, x0 * 1.5f, y0 * 1.5f, x1 * 1.5f, y1 * 1.5f, w * 1.5f, col);
        }

        static void DDot(Canvas c, float x, float y, float r, Rgba col)
        {
            c.FillCircle(x * 1.5f, y * 1.5f, r * 1.5f, col);
        }

        static void DRect(Canvas c, float x0, float y0, float x1, float y1, Rgba col)
        {
            c.FillRect(x0 * 1.5f, y0 * 1.5f, x1 * 1.5f, y1 * 1.5f, col);
        }

        static void DRound(Canvas c, float cx, float cy, float hw, float hh, float rad, float ang, Rgba col, float cov)
        {
            RotRoundRect(c, cx * 1.5f, cy * 1.5f, hw * 1.5f, hh * 1.5f, rad * 1.5f, ang, col, cov);
        }

        // A shaded pipe segment in design space: dark edge, body, soft highlight on the upper side.
        static void DPipe(Canvas c, float x0, float y0, float x1, float y1, float w, Rgba edge, Rgba body, Rgba hi, Rgba lo)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) return;
            float nx = -dy / len, ny = dx / len;           // normal (unit)
            if (ny > 0f) { nx = -nx; ny = -ny; }           // keep the normal pointing "up"
            DLine(c, x0, y0, x1, y1, w, edge);
            DLine(c, x0 + nx * 0.6f, y0 + ny * 0.6f, x1 + nx * 0.6f, y1 + ny * 0.6f, w - 2.0f, lo);
            DLine(c, x0 - nx * 0.6f, y0 - ny * 0.6f, x1 - nx * 0.6f, y1 - ny * 0.6f, w - 2.4f, body);
            DLine(c, x0 - nx * w * 0.24f, y0 - ny * w * 0.24f, x1 - nx * w * 0.24f, y1 - ny * w * 0.24f, w * 0.28f, hi);
        }

        /// <summary>True when the last BuildTerrain painted the traced 1-1 layout (fixed plumbing
        /// coordinates apply); custom levels place the plumbing sprite on their own faucet cells.</summary>
        public static bool LastTerrainMeasured;

        // ------------------------------------------------------------------
        //  Back wall: the dark teal brick wall that shows through the cut dirt
        //  (and in open air).  Baked once as a field-sized layer; RenderLevel
        //  copies pixels from it for every dug cell instead of the old black cave.
        // ------------------------------------------------------------------
        static Canvas wallCanvas;

        public static Canvas WallCanvas
        {
            get
            {
                if (wallCanvas == null) wallCanvas = BuildWall(Theme.FieldW, Theme.FieldH);
                return wallCanvas;
            }
        }

        static Canvas BuildWall(int W, int H)
        {
            var c = new Canvas(W, H);
            byte[] d = c.Px;
            const int BH = 19, BW = 52, GAP = 2;       // brick row height / length / mortar width (field px)
            // palette sampled from the 1-1 reference back wall (mean #174a4e, mortar #032d2c)
            Rgba[] tones =
            {
                new Rgba(0.038f, 0.262f, 0.278f),   // teal
                new Rgba(0.050f, 0.300f, 0.310f),   // lighter teal
                new Rgba(0.028f, 0.215f, 0.230f),   // dark
                new Rgba(0.045f, 0.290f, 0.355f),   // blue accent
                new Rgba(0.034f, 0.240f, 0.255f),
                new Rgba(0.070f, 0.330f, 0.325f),   // green-teal
            };
            Rgba mortar = new Rgba(0.006f, 0.115f, 0.120f);
            Rgba lit = new Rgba(0.115f, 0.430f, 0.430f);
            Rgba shade = new Rgba(0.010f, 0.140f, 0.150f);
            for (int y = 0; y < H; y++)
            {
                int r = y / BH;
                int ly = y - r * BH;
                int shift = (r & 1) == 0 ? 0 : BW / 2;
                for (int x = 0; x < W; x++)
                {
                    int lx = (x + shift) % BW;
                    int bx = (x + shift) / BW;
                    float hv = Noise.Hash(bx, r, 517);
                    float tone = Noise.Hash(bx, r, 521);
                    Rgba face = tones[(int)(tone * tones.Length) % tones.Length];
                    bool isMortar = ly < GAP || lx < GAP;
                    if (!isMortar)
                    {
                        // softly rounded brick corners
                        if (lx < GAP + 2 && ly < GAP + 2) { int qx = GAP + 2 - lx, qy = GAP + 2 - ly; if (qx * qx + qy * qy > 5) isMortar = true; }
                        else if (lx < GAP + 2 && ly >= BH - 2) { int qx = GAP + 2 - lx, qy = ly - (BH - 2) + 1; if (qx * qx + qy * qy > 5) isMortar = true; }
                    }
                    float rr, gg, bb;
                    if (isMortar)
                    {
                        rr = mortar.R; gg = mortar.G; bb = mortar.B;
                    }
                    else
                    {
                        rr = face.R; gg = face.G; bb = face.B;
                        float k;
                        if (ly < GAP + 2) { k = 0.50f; rr += (lit.R - rr) * k; gg += (lit.G - gg) * k; bb += (lit.B - bb) * k; }
                        else if (ly >= BH - 4) { k = 0.42f; rr += (shade.R - rr) * k; gg += (shade.G - gg) * k; bb += (shade.B - bb) * k; }
                        else if (lx < GAP + 2) { k = 0.20f; rr += (lit.R - rr) * k; gg += (lit.G - gg) * k; bb += (lit.B - bb) * k; }
                        else if (lx >= BW - 3) { k = 0.28f; rr += (shade.R - rr) * k; gg += (shade.G - gg) * k; bb += (shade.B - bb) * k; }
                        // per-brick variation: a few bright accent bricks and a few sunken dark ones
                        if (hv > 0.84f) { k = 0.30f; rr += (lit.R - rr) * k; gg += (lit.G - gg) * k; bb += (lit.B - bb) * k; }
                        else if (hv < 0.14f) { k = 0.25f; rr += (shade.R - rr) * k; gg += (shade.G - gg) * k; bb += (shade.B - bb) * k; }
                        float grain = (Noise.Hash(x, y, 523) - 0.5f) * 0.022f;
                        rr += grain; gg += grain; bb += grain;
                    }
                    int o = (y * W + x) * 4;
                    d[o] = B(rr); d[o + 1] = B(gg); d[o + 2] = B(bb); d[o + 3] = 255;
                }
            }
            return c;
        }

        static Canvas plumbingSprite;
        static int pbx, pby, pbw, pbh;

        /// <summary>The whole pipe assembly (bucket, collar, pipe run, elbow hood, stub, flanges)
        /// baked once into one transparent 480x720 sprite in the traced 1-1 design coordinates.</summary>
        public static Canvas PlumbingSprite
        {
            get
            {
                if (plumbingSprite == null)
                {
                    plumbingSprite = new Canvas(Theme.FieldW, Theme.FieldH);
                    PaintPlumbing(plumbingSprite);
                    // tight bounding box of the opaque pixels so the per-frame blit stays small
                    int minX = plumbingSprite.W, minY = plumbingSprite.H, maxX = -1, maxY = -1;
                    byte[] px = plumbingSprite.Px;
                    for (int y = 0; y < plumbingSprite.H; y++)
                        for (int x = 0; x < plumbingSprite.W; x++)
                            if (px[(y * plumbingSprite.W + x) * 4 + 3] != 0)
                            {
                                if (x < minX) minX = x; if (x > maxX) maxX = x;
                                if (y < minY) minY = y; if (y > maxY) maxY = y;
                            }
                    if (maxX < 0) { pbx = pby = pbw = pbh = 0; }
                    else { pbx = minX; pby = minY; pbw = maxX - minX + 1; pbh = maxY - minY + 1; }
                }
                return plumbingSprite;
            }
        }

        /// <summary>Bounding box of PlumbingSprite in sprite pixels.</summary>
        public static void PlumbingBounds(out int x, out int y, out int w, out int h)
        {
            Canvas _ = PlumbingSprite;     // make sure the sprite is baked
            x = pbx; y = pby; w = pbw; h = pbh;
        }

        static void PaintStain(Canvas c)
        {
            // --- soft damp stain on the rock under the bucket (design 190..265 x 292..345) ---
            c.FillEllipse(226f * 1.5f, 318f * 1.5f, 34f * 1.5f, 27f * 1.5f, new Rgba(0.475f, 0.510f, 0.557f, 0.34f));
            c.FillEllipse(236f * 1.5f, 326f * 1.5f, 24f * 1.5f, 18f * 1.5f, new Rgba(0.475f, 0.510f, 0.557f, 0.26f));
            c.FillEllipse(214f * 1.5f, 306f * 1.5f, 16f * 1.5f, 12f * 1.5f, new Rgba(0.50f, 0.53f, 0.58f, 0.22f));
        }

        static void PaintPlumbing(Canvas c)
        {
            // --- main pipe: collar (190,262) -> bend (216,249) -> (246,244) -> hood (270,232)
            //     and hood exit (300,236) -> (316,262) -> off the right edge at (319,272)
            Rgba edge = PipeEdge, body = PipeBody, hi = PipeHi, lo = PipeLo;
            DPipe(c, 191f, 263f, 214f, 250f, 10.5f, edge, body, hi, lo);
            DPipe(c, 214f, 250f, 247f, 244.5f, 10.5f, edge, body, hi, lo);
            DPipe(c, 247f, 244.5f, 270f, 233f, 10.5f, edge, body, hi, lo);
            DPipe(c, 297f, 233f, 309f, 248f, 10.5f, edge, body, hi, lo);
            DPipe(c, 309f, 248f, 319f, 271f, 10.5f, edge, body, hi, lo);

            // --- elbow hood ("cobra"): a rounded cap bolted over the bend (design 270..302 x 224..252)
            DRound(c, 286f, 238f, 15.5f, 12.5f, 9f, -0.42f, edge, 1f);
            DRound(c, 286f, 237.5f, 13.2f, 10.2f, 8f, -0.42f, HoodLo, 1f);
            DRound(c, 285f, 235.5f, 11.4f, 8.2f, 7f, -0.42f, HoodBody, 1f);
            DRound(c, 283f, 231.5f, 8.5f, 3.2f, 2.4f, -0.42f, HoodHi, 0.9f);
            // dark mouth of the hood where the pipe exits
            DDot(c, 297.5f, 246f, 4.2f, new Rgba(0.12f, 0.22f, 0.24f, 0.85f));
            DRound(c, 300f, 241f, 4.6f, 2.4f, 1.8f, 0.85f, edge, 0.9f);

            // --- collar ring where the pipe meets the bucket (design 190,262) ---
            DDot(c, 190f, 262.5f, 8.2f, edge);
            DDot(c, 190f, 262.5f, 6.6f, PipeLo);
            DDot(c, 189.6f, 261.8f, 5.4f, PipeBody);
            c.FillEllipse(188.4f * 1.5f, 259f * 1.5f, 3.0f * 1.5f, 1.8f * 1.5f, PipeHi);
            DDot(c, 191f, 264f, 2.4f, new Rgba(0.16f, 0.30f, 0.32f));
            // rib ring just right of the collar
            DRound(c, 201f, 257f, 2.6f, 6.4f, 1.8f, -0.42f, edge, 1f);
            DRound(c, 201f, 257f, 1.8f, 5.4f, 1.4f, -0.42f, PipeLo, 1f);
            DRound(c, 202.2f, 256.2f, 0.9f, 4.2f, 0.9f, -0.42f, PipeHi, 0.8f);

            // --- bucket: tilted dark-teal rounded box (design 152..200 x 256..296), with its
            //     spout / intake opening at the upper right and the paler faucet ring bottom-left
            DRound(c, 174f, 279f, 25f, 17f, 7f, -0.20f, BucketEdge, 1f);
            DRound(c, 174f, 278.5f, 22.5f, 14.5f, 6f, -0.20f, BucketLo, 1f);
            DRound(c, 172.5f, 274f, 20.5f, 10.5f, 5f, -0.20f, BucketBody, 1f);
            DRound(c, 169f, 268f, 14f, 4.2f, 3f, -0.20f, BucketHi, 0.85f);
            // faceted lower-right shade of the bucket
            DRound(c, 180f, 286.5f, 15f, 4.4f, 3f, -0.20f, new Rgba(0.02f, 0.14f, 0.15f, 0.7f), 1f);
            // intake window: bright pale-teal patch on the top-right cheek
            c.FillEllipse(180f * 1.5f, 268f * 1.5f, 6.4f * 1.5f, 4.4f * 1.5f, new Rgba(0.80f, 0.94f, 0.95f, 0.95f));
            c.FillEllipse(181.5f * 1.5f, 269.5f * 1.5f, 4.6f * 1.5f, 2.8f * 1.5f, new Rgba(0.43f, 0.74f, 0.77f, 0.95f));
            // water glint in the intake
            c.FillEllipse(179f * 1.5f, 266.5f * 1.5f, 2.6f * 1.5f, 1.4f * 1.5f, new Rgba(0.86f, 0.98f, 1f, 0.9f));

            // --- faucet mouth ring at the bucket's bottom-left (design 152..172 x 282..300) ---
            DDot(c, 161f, 291f, 9.2f, BucketEdge);
            DDot(c, 161f, 291f, 7.6f, new Rgba(0.42f, 0.62f, 0.66f));
            c.FillEllipse(160.5f * 1.5f, 289.5f * 1.5f, 6.2f, 4.2f, new Rgba(0.72f, 0.88f, 0.90f));
            c.FillEllipse(159f * 1.5f, 288f * 1.5f, 4.0f, 2.4f, new Rgba(0.86f, 0.95f, 0.96f, 0.9f));

            // --- stub pipe down to the porthole (design x 154..170, y 297..335) ---
            // top flange
            DRect(c, 154f, 296.5f, 170f, 301f, edge);
            DRect(c, 155.5f, 297.5f, 168.5f, 300.5f, new Rgba(0.56f, 0.70f, 0.72f));
            DRect(c, 157f, 298f, 164f, 299.5f, PipeHi);
            // tube
            DRect(c, 157.5f, 301f, 166.5f, 326f, edge);
            DRect(c, 159f, 301f, 165f, 326f, PipeLo);
            DRect(c, 159.5f, 301f, 162.5f, 326f, PipeBody);
            DRect(c, 160f, 301f, 161.2f, 325f, PipeHi);
            // bottom flange (where it meets the room ring)
            DRect(c, 153.5f, 326f, 170.5f, 334f, edge);
            DRect(c, 155f, 327f, 169f, 332.5f, new Rgba(0.50f, 0.66f, 0.68f));
            DRect(c, 156.5f, 328f, 167.5f, 330.5f, PipeBody);
            DRect(c, 157f, 328.5f, 163f, 329.5f, PipeHi);
        }
    }
}

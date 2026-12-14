// Procedural artwork: everything the player sees is painted with code.
// All functions draw in "world pixels" relative to a tile origin (tile = TileSize px, y down).
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Art
    {
        public const int TileSize = 50;

        // ------------------------------------------------------------------
        //  Dirt / cave / brick tiles
        // ------------------------------------------------------------------

        public static void DrawDirtTile(Canvas c, int px, int py, int tx, int ty, int size, float time)
        {
            float h = Noise.Hash(tx, ty, 11);
            float h2 = Noise.Hash(tx, ty, 23);
            Rgba baseC = Rgba.Lerp(Theme.DirtDark, Theme.Dirt1, 0.35f + 0.45f * h);
            Rgba top = Rgba.Lerp(baseC, Theme.DirtLight, 0.22f + 0.1f * h2);
            Rgba bot = Rgba.Lerp(baseC, Theme.DirtDark, 0.35f);
            c.FastRectGradient(px, py, px + size, py + size, top, bot);

            // soft speckles
            int speck = 3 + (int)(h2 * 4f);
            for (int i = 0; i < speck; i++)
            {
                float fx = Noise.Hash(tx * 7 + i, ty * 13 + i, 5);
                float fy = Noise.Hash(tx * 11 + i, ty * 3 + i, 9);
                float r = 1.4f + Noise.Hash(tx + i, ty - i, 17) * 2.2f;
                bool light = (i & 1) == 0;
                c.FillCircle(px + fx * size, py + fy * size, r, light ? new Rgba(Theme.DirtLight.R, Theme.DirtLight.G, Theme.DirtLight.B, 0.35f) : new Rgba(Theme.DirtDark.R, Theme.DirtDark.G, Theme.DirtDark.B, 0.4f));
            }
            // a couple of little pebble highlights
            if (h > 0.55f)
            {
                float fx = 0.25f + 0.5f * Noise.Hash(tx, ty, 31);
                float fy = 0.3f + 0.4f * Noise.Hash(tx, ty, 37);
                c.FillEllipse(px + fx * size, py + fy * size, 3.2f, 2.2f, new Rgba(0.83f, 0.68f, 0.5f, 0.35f));
            }
        }

        /// <summary>Shading of a dug/cave cell based on neighbours (dirt cells expose a darker top rim).</summary>
        public static void DrawDugTile(Canvas c, int px, int py, int tx, int ty, int size, float time)
        {
            float shade = Noise.Hash(tx, ty, 41) * 0.05f;
            Rgba top = new Rgba(Theme.Cave1.R + shade, Theme.Cave1.G + shade, Theme.Cave1.B + shade);
            c.FastRectGradient(px, py, px + size, py + size, top, Theme.Cave2);
            // subtle radial light in the middle of the cell
            c.FillGlow(px + size * 0.5f, py + size * 0.5f, size * 0.75f, new Rgba(0.35f, 0.6f, 0.72f, 0.05f), 1.6f);
        }

        public static void DrawWallTile(Canvas c, int px, int py, int tx, int ty, int size)
        {
            c.FastRectGradient(px, py, px + size, py + size, Theme.BrickLight, Theme.Brick);
            // brick pattern: 2 rows, offset joints
            int row = ty & 1;
            float hline = size * 0.5f;
            int bw = size;
            int offset = row == 0 ? 0 : size / 2;
            Rgba dark = Theme.BrickDark;
            // horizontal joints
            c.FillRect(px, py, px + size, py + 2f, dark);
            c.FillRect(px, py + hline, px + size, py + hline + 2f, dark);
            // vertical joints
            c.FillRect(px + offset, py, px + offset + 2f, py + hline, dark);
            int vx = (px + offset + bw / 2) % bw;
            c.FillRect(px + offset + bw / 2, py, px + offset + bw / 2 + 2f, py + hline, dark);
            float d2 = offset == 0 ? size / 2f : size / 2f;
            if (d2 < size - 1) c.FillRect(px + d2, py + hline, px + d2 + 2f, py + size, dark);
            // top highlight
            c.FillRect(px, py + 2f, px + size, py + 3.5f, new Rgba(0.42f, 0.55f, 0.68f, 0.35f));
            if (row == 0) c.FillRect(px, py + hline + 2f, px + size, py + hline + 3.5f, new Rgba(0.42f, 0.55f, 0.68f, 0.22f));
        }

        public static void DrawWallTileBorder(Canvas c, int px, int py, int tx, int ty, int size)
        {
            // Inner bevel hint: lighter at the top, darker at the bottom
            c.FastRectGradient(px, py, px + size, py + 3, new Rgba(0.5f, 0.66f, 0.82f, 0.55f), new Rgba(0.5f, 0.66f, 0.82f, 0.0f));
            c.FastRectGradient(px, py + size - 4, px + size, py + size, new Rgba(0f, 0f, 0f, 0f), new Rgba(0f, 0f, 0f, 0.35f));
        }

        // ------------------------------------------------------------------
        //  Plumbing: pipes, gates, switch, drain, bubbles
        // ------------------------------------------------------------------

        public static void DrawPipeTile(Canvas c, int px, int py, int size, bool left, bool right, bool up, bool down, bool source, bool glowBlue, float time)
        {
            float cx = px + size * 0.5f, cy = py + size * 0.5f;
            float r = size * 0.36f;
            float rIn = size * 0.22f;
            Rgba body = Theme.Metal;
            Rgba dark = Theme.MetalDark;
            Rgba light = Theme.MetalLight;
            // arms
            if (left) DrawPipeArm(c, px, cy, px + size * 0.5f, cy, r, body, dark, light, true);
            if (right) DrawPipeArm(c, px + size * 0.5f, cy, px + size, cy, r, body, dark, light, true);
            if (up) DrawPipeArm(c, cx, py, cx, py + size * 0.5f, r, body, dark, light, false);
            if (down) DrawPipeArm(c, cx, py + size * 0.5f, cx, py + size, r, body, dark, light, false);
            // elbow / centre
            c.FillCircle(cx, cy, r, dark);
            c.FillCircle(cx, cy, r - 2f, body);
            c.FillCircle(cx - r * 0.25f, cy - r * 0.25f, r * 0.45f, new Rgba(1f, 1f, 1f, 0.16f));
            c.FillCircle(cx, cy, rIn, dark);
            if (glowBlue)
            {
                float pulse = 0.5f + 0.5f * MathUtil.Sin(time * 3f);
                c.FillCircle(cx, cy, rIn * 0.85f, new Rgba(Theme.WaterTop.R, Theme.WaterTop.G, Theme.WaterTop.B, 0.55f + 0.25f * pulse));
            }
            if (source)
            {
                // brass collar + spout
                c.FillCircle(cx, cy, r + 3f, Theme.AmberDark);
                c.FillCircle(cx, cy, r + 1f, Theme.Amber);
                c.FillCircle(cx - r * 0.3f, cy - r * 0.3f, r * 0.4f, Theme.AmberLight);
                c.FillCircle(cx, cy, rIn + 2f, Theme.MetalDark);
            }
        }

        static void DrawPipeArm(Canvas c, float x0, float y0, float x1, float y1, float r, Rgba body, Rgba dark, Rgba light, bool horizontal)
        {
            if (horizontal)
            {
                c.FillRect(x0, y0 - r, x1, y1 + r, dark);
                c.FillRect(x0, y0 - r + 2f, x1, y1 + r - 2f, body);
                c.FillRect(x0, y0 - r + 2f, x1, y0 - r + 5f, new Rgba(1f, 1f, 1f, 0.22f));
                c.FillRect(x0, y0 + r - 5f, x1, y0 + r - 2f, new Rgba(0f, 0f, 0f, 0.22f));
            }
            else
            {
                c.FillRect(x0 - r, y0, x1 + r, y1, dark);
                c.FillRect(x0 - r + 2f, y0, x1 + r - 2f, y1, body);
                c.FillRect(x0 - r + 2f, y0, x0 - r + 5f, y1, new Rgba(1f, 1f, 1f, 0.22f));
                c.FillRect(x0 + r - 5f, y0, x0 + r - 2f, y1, new Rgba(0f, 0f, 0f, 0.22f));
            }
        }

        public static void DrawGateTile(Canvas c, float cx, float cy, float size, float openAmount, float time)
        {
            float w = size * 0.42f, h = size * 0.44f;
            float shift = openAmount * size * 0.42f;
            // frame
            c.FillRoundedRect(cx, cy, w + 5f, h + 5f, 9f, Theme.MetalDark);
            c.FillRoundedRect(cx, cy, w + 3f, h + 3f, 7f, Theme.Metal);
            // two sliding bars
            Rgba bar = new Rgba(0.86f, 0.9f, 0.94f);
            Rgba barShade = new Rgba(0.58f, 0.66f, 0.75f);
            float bw = w - 4f, bh = h - 4f;
            float oy = 1f + shift;
            for (int s = -1; s <= 1; s += 2)
            {
                float by = cy + s * (bh * 0.5f + oy - 2f);
                if (Math.Abs(s) == 1 && oy > bh * 0.8f) continue;
                c.FillRoundedRect(cx, by, bw, bh * 0.42f, 4f, barShade);
                c.FillRoundedRect(cx, by - 1.5f, bw - 3f, bh * 0.36f, 3f, bar);
                c.FillRoundedRect(cx, by - 4f, bw * 0.45f, 2.5f, 2f, new Rgba(1f, 1f, 1f, 0.55f));
            }
            // hazard stripes on the frame posts
            c.FillRoundedRect(cx - w - 2f, cy, 4f, h + 2f, 2f, openAmount > 0.5f ? Theme.BtnGreen : Theme.Amber);
            c.FillRoundedRect(cx + w + 2f, cy, 4f, h + 2f, 2f, openAmount > 0.5f ? Theme.BtnGreen : Theme.Amber);
            // light
            float pulse = 0.65f + 0.35f * MathUtil.Sin(time * 6f);
            Rgba lightC = openAmount > 0.5f ? new Rgba(0.4f, 1f, 0.5f, 0.9f * pulse) : new Rgba(1f, 0.35f, 0.3f, 0.9f * pulse);
            c.FillCircle(cx, cy - h - 1f, 4.5f, lightC);
            c.FillCircle(cx, cy - h - 1f, 2.2f, new Rgba(1f, 1f, 1f, 0.8f));
        }

        public static void DrawSwitchTile(Canvas c, float cx, float cy, float size, bool pressed, float pressAnim, float time)
        {
            float w = size * 0.34f, h = size * 0.14f;
            // base plate
            c.FillRoundedRect(cx, cy + h + 2f, w + 4f, h * 0.9f, 5f, Theme.MetalDark);
            c.FillRoundedRect(cx, cy + h + 1f, w + 2f, h * 0.7f, 4f, Theme.Metal);
            float down = pressed ? (1f - pressAnim) * h * 0.8f : 0f;
            // button
            Rgba top = pressed ? Theme.BtnGreen : Theme.Amber;
            Rgba bottom = pressed ? Theme.BtnGreenDark : Theme.AmberDark;
            float hh = h * (pressed ? 0.62f : 1f);
            float yy = cy + h - hh + down;
            Rgba rim = new Rgba(0.12f, 0.16f, 0.2f);
            c.FillRoundedRect(cx, yy, w, hh + 2f, 6f, rim);
            c.FillRoundedRectGradient(cx, yy, w - 2.5f, hh, 5f, top, bottom);
            c.FillRoundedRect(cx, yy - hh * 0.45f, w * 0.55f, hh * 0.3f, 2.5f, new Rgba(1f, 1f, 1f, 0.45f));
            if (!pressed)
            {
                float pulse = 0.5f + 0.5f * MathUtil.Sin(time * 4f);
                c.FillGlow(cx, yy, w * 1.5f, new Rgba(1f, 0.8f, 0.3f, 0.13f + 0.1f * pulse), 1.5f);
            }
        }

        public static void DrawToggleBlockTile(Canvas c, float cx, float cy, float size, bool solid, float fade, float time)
        {
            float hw = size * 0.46f, hh = size * 0.46f;
            if (solid)
            {
                c.FillRoundedRect(cx, cy, hw, hh, 6f, new Rgba(0.34f, 0.22f, 0.04f));
                c.FillRoundedRectGradient(cx, cy, hw - 3f, hh - 3f, 4f, Theme.AmberLight, Theme.Amber);
                // rivets
                float o = hw - 11f;
                Rgba rivet = new Rgba(0.55f, 0.36f, 0.05f);
                c.FillCircle(cx - o, cy - o, 3.2f, rivet);
                c.FillCircle(cx + o, cy - o, 3.2f, rivet);
                c.FillCircle(cx - o, cy + o, 3.2f, rivet);
                c.FillCircle(cx + o, cy + o, 3.2f, rivet);
                // inner panel + arrow marks
                c.FillRoundedRect(cx, cy, hw - 12f, hh - 12f, 4f, new Rgba(1f, 0.93f, 0.68f, 0.55f));
                // hazard stripes
                c.FillRect(cx - hw + 6f, cy - 2.5f, cx + hw - 6f, cy + 2.5f, new Rgba(Theme.AmberDark.R, Theme.AmberDark.G, Theme.AmberDark.B, 0.45f));
            }
            else
            {
                // ghost outline while "dissolved"
                float a = 0.35f + 0.2f * MathUtil.Sin(time * 5f);
                Rgba ghost = new Rgba(Theme.Amber.R, Theme.Amber.G, Theme.Amber.B, a);
                float g = hw - 3f;
                // dashed frame (4 segments)
                float seg = g * 0.62f;
                c.FillRoundedRect(cx - g + seg * 0.5f, cy - g, seg * 0.5f, 2.2f, 1.5f, ghost);
                c.FillRoundedRect(cx + g - seg * 0.5f, cy - g, seg * 0.5f, 2.2f, 1.5f, ghost);
                c.FillRoundedRect(cx - g + seg * 0.5f, cy + g, seg * 0.5f, 2.2f, 1.5f, ghost);
                c.FillRoundedRect(cx + g - seg * 0.5f, cy + g, seg * 0.5f, 2.2f, 1.5f, ghost);
                c.FillRoundedRect(cx - g, cy - g + seg * 0.5f, 2.2f, seg * 0.5f, 1.5f, ghost);
                c.FillRoundedRect(cx + g, cy - g + seg * 0.5f, 2.2f, seg * 0.5f, 1.5f, ghost);
                c.FillRoundedRect(cx - g, cy + g - seg * 0.5f, 2.2f, seg * 0.5f, 1.5f, ghost);
                c.FillRoundedRect(cx + g, cy + g - seg * 0.5f, 2.2f, seg * 0.5f, 1.5f, ghost);
            }
        }

        public static void DrawDrainTile(Canvas c, float cx, float cy, float size, float flow, float time)
        {
            float hw = size * 0.36f, hh = size * 0.36f;
            c.FillRoundedRect(cx, cy, hw + 3f, hh + 3f, 7f, Theme.MetalDark);
            c.FillRoundedRect(cx, cy, hw, hh, 5f, Theme.Metal);
            // hole
            c.FillCircle(cx, cy, hw * 0.66f, new Rgba(0.03f, 0.05f, 0.07f));
            // rotating swirl when something is being swallowed
            float rot = time * (1.5f + flow * 6f);
            for (int i = 0; i < 3; i++)
            {
                float a = rot + i * (MathUtil.Pi * 2f / 3f);
                float r0 = hw * 0.15f, r1 = hw * 0.6f;
                c.StrokeArc(cx, cy, hw * 0.38f, 3f, a, a + MathUtil.Pi * 0.8f, new Rgba(0.6f, 0.75f, 0.85f, 0.35f + 0.45f * flow));
            }
            // grille bars
            c.FillRect(cx - hw + 4f, cy - 2f, cx + hw - 4f, cy + 2f, Theme.MetalDark);
            c.FillRect(cx - 2f, cy - hh + 4f, cx + 2f, cy + hh - 4f, Theme.MetalDark);
            if (flow > 0.05f)
            {
                c.FillGlow(cx, cy, hw * 1.4f, new Rgba(0.7f, 0.85f, 1f, 0.16f * flow), 1.6f);
            }
        }

        // ------------------------------------------------------------------
        //  Duck collectible
        // ------------------------------------------------------------------

        public static float rnd01_1(int i) { return Noise.Hash(i, 0, 77); }

        /// <summary>Draws a rubber duck. size is roughly the tile size; y points down (canvas space).</summary>
        public static void DrawDuck(Canvas c, float cx, float cy, float size, float fill01, float time, float bob, float alpha = 1f, bool showFill = true)
        {
            float s = size / 50f;
            float y = cy + bob;
            float wobble = MathUtil.Sin(time * 2.2f + cx * 0.03f) * 0.05f;
            Rgba body, bodyDark, outline;
            if (fill01 >= 0.999f)
            {
                // full of water: cool blue-ish duck with sparkle
                body = Rgba.Lerp(Theme.DuckYellow, new Rgba(0.75f, 0.95f, 1f), 0.25f);
                bodyDark = Theme.DuckDark;
                outline = Theme.DuckOutline;
            }
            else if (fill01 <= 0.001f)
            {
                body = Theme.DuckYellow;
                bodyDark = Theme.DuckDark;
                outline = Theme.DuckOutline;
            }
            else
            {
                body = Rgba.Lerp(Theme.DuckYellow, new Rgba(0.8f, 0.95f, 1f), fill01 * 0.5f);
                bodyDark = Theme.DuckDark;
                outline = Theme.DuckOutline;
            }
            float a0 = outline.A;
            if (alpha < 1f)
            {
                body.A *= alpha; bodyDark.A *= alpha; outline.A *= alpha;
            }
            // shadow on the ground
            c.FillEllipse(cx, cy + 17f * s, 17f * s, 4.5f * s, new Rgba(0f, 0f, 0f, 0.25f * alpha));
            // tail
            Vec2[] tail = { new Vec2(cx - 13f * s, y + 2f * s), new Vec2(cx - 27f * s, y - 9f * s), new Vec2(cx - 16f * s, y + 10f * s) };
            c.FillPolygon(tail, outline);
            Vec2[] tail2 = { new Vec2(cx - 13f * s, y + 3f * s), new Vec2(cx - 24f * s, y - 6f * s), new Vec2(cx - 16f * s, y + 8f * s) };
            c.FillPolygon(tail2, body);
            // body (outline pass, then gradient fill)
            c.FillEllipse(cx, y + 5f * s, 22f * s, 16f * s, outline);
            c.FillEllipseGradient(cx, y + 5f * s, 20f * s, 14f * s, body, bodyDark);
            // belly highlight
            c.FillEllipse(cx - 3f * s, y + 8f * s, 11f * s, 6f * s, new Rgba(1f, 1f, 0.85f, 0.3f * alpha));
            // wing
            c.FillEllipseRotated(cx - 3f * s, y + 3f * s, 9f * s, 6f * s, 0.25f, new Rgba(1f, 0.93f, 0.55f, 0.85f * alpha));
            c.StrokeArc(cx - 3f * s, y + 3f * s, 8.2f * s, 1.8f * s, 0.4f, 2.6f, new Rgba(Theme.DuckDark.R, Theme.DuckDark.G, Theme.DuckDark.B, 0.5f * alpha));
            // head
            float hx = cx + 11f * s + wobble * 10f * s, hy = y - 12f * s + wobble * 4f * s;
            c.FillCircle(hx, hy, 11.5f * s, outline);
            c.FillCircle(hx, hy, 10f * s, bodyDark);
            c.FillCircle(hx, hy - 1.2f * s, 9.6f * s, body);
            // beak
            c.FillEllipse(hx + 10f * s, hy + 2f * s, 8.5f * s, 4.6f * s, new Rgba(Theme.BeakDark.R, Theme.BeakDark.G, Theme.BeakDark.B, alpha));
            c.FillEllipse(hx + 10f * s, hy + 1f * s, 7.6f * s, 3.6f * s, new Rgba(Theme.Beak.R, Theme.Beak.G, Theme.Beak.B, alpha));
            c.StrokeLine(hx + 3f * s, hy + 2.4f * s, hx + 16f * s, hy + 2.2f * s, 1.2f * s, new Rgba(Theme.BeakDark.R, Theme.BeakDark.G, Theme.BeakDark.B, 0.7f * alpha));
            // eye
            bool blink = MathUtil.Sin(time * 1.3f + cx * 0.05f) > 0.97f;
            if (blink)
            {
                c.StrokeLine(hx + 2f * s, hy - 3f * s, hx + 8f * s, hy - 3f * s, 1.8f * s, new Rgba(0.1f, 0.1f, 0.15f, alpha));
            }
            else
            {
                c.FillCircle(hx + 4.5f * s, hy - 3.5f * s, 3.2f * s, new Rgba(0.08f, 0.08f, 0.12f, alpha));
                c.FillCircle(hx + 5.6f * s, hy - 4.6f * s, 1.1f * s, new Rgba(1f, 1f, 1f, 0.9f * alpha));
            }
            // fill gauge: water rising inside
            if (showFill && fill01 > 0.01f && fill01 < 0.999f)
            {
                float lvl = MathUtil.Clamp01(fill01);
                Rgba wc = new Rgba(0.3f, 0.75f, 1f, 0.85f * alpha);
                c.StrokeArc(cx, cy + 18f * s, 12f * s, 4f * s, MathUtil.Pi, MathUtil.Pi + MathUtil.Pi * lvl, wc);
            }
            if (fill01 >= 0.999f)
            {
                // sparkle
                float tw = 0.5f + 0.5f * MathUtil.Sin(time * 5f + cx * 0.1f);
                c.FillGlow(hx + 6f * s, hy - 8f * s, 10f * s, new Rgba(1f, 1f, 0.8f, 0.35f * tw * alpha), 1.5f);
                DrawSparkle(c, hx + 8f * s, hy - 10f * s, 4.5f * s * (0.6f + 0.4f * tw), new Rgba(1f, 1f, 1f, 0.9f * alpha));
            }
            body.A = 1f; bodyDark.A = 1f; outline.A = a0;
        }

        public static void DrawSparkle(Canvas c, float cx, float cy, float r, Rgba col)
        {
            Vec2[] pts = new Vec2[8];
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Pi / 4f;
                float rr = (i & 1) == 0 ? r : r * 0.32f;
                pts[i] = new Vec2(cx + MathUtil.Cos(a) * rr, cy + MathUtil.Sin(a) * rr);
            }
            c.FillPolygon(pts, col);
        }

        /// <summary>Buried collectible (golden gear / wrench gem). Drawn only once dug out.</summary>
        public static void DrawItem(Canvas c, float cx, float cy, float size, float time, float appear01)
        {
            float s = size / 50f * (0.6f + 0.4f * appear01);
            // glow
            float tw = 0.5f + 0.5f * MathUtil.Sin(time * 3f + cx * 0.03f);
            c.FillGlow(cx, cy, 22f * s, new Rgba(1f, 0.85f, 0.3f, 0.35f + 0.2f * tw), 1.6f);
            // gear body (8 teeth)
            Rgba gold = new Rgba(1f, 0.84f, 0.25f);
            Rgba goldDark = new Rgba(0.8f, 0.55f, 0.08f);
            Rgba outline = new Rgba(0.36f, 0.22f, 0.02f);
            c.FillCircle(cx, cy, 13f * s, outline);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Pi / 4f + time * 0.5f;
                float tx = cx + MathUtil.Cos(a) * 13f * s, ty = cy + MathUtil.Sin(a) * 13f * s;
                c.FillCircle(tx, ty, 4.3f * s, outline);
            }
            c.FillCircle(cx, cy, 12f * s, goldDark);
            c.FillCircle(cx, cy - 1f * s, 11f * s, gold);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Pi / 4f + time * 0.5f;
                float tx = cx + MathUtil.Cos(a) * 13f * s, ty = cy + MathUtil.Sin(a) * 13f * s - 1f * s;
                c.FillCircle(tx, ty, 3.2f * s, gold);
            }
            c.FillCircle(cx, cy - 1f * s, 5.5f * s, outline);
            c.FillCircle(cx, cy - 1f * s, 4f * s, new Rgba(0.12f, 0.16f, 0.2f));
            c.StrokeArc(cx, cy, 8.5f * s, 1.6f * s, 3.6f, 5.2f, new Rgba(1f, 1f, 0.85f, 0.75f));
        }

        // ------------------------------------------------------------------
        //  Bathroom & Swompi
        // ------------------------------------------------------------------

        public static void DrawBathroomTile(Canvas c, int px, int py, int size, int lx, int ly, int roomW, int roomH, float fill01, float bubbleT, float time, bool splash)
        {
            // wall tiles (interior 'b' cells): 4x4 checker of tiles
            int ts = size / 2;
            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    bool even = ((lx * 2 + tx + ly * 2 + ty) & 1) == 0;
                    Rgba t = even ? Theme.RoomTile : new Rgba(0.84f, 0.91f, 0.9f);
                    c.FillRect(px + tx * ts, py + ty * ts, px + tx * ts + ts, py + ty * ts + ts, t);
                }
            }
            // grout lines
            Rgba grout = Theme.RoomGrout;
            c.FillRect(px, py, px + size, py + 1.5f, grout);
            c.FillRect(px, py + ts, px + size, py + ts + 1.5f, grout);
            c.FillRect(px, py, px + 1.5f, py + size, grout);
            c.FillRect(px + ts, py, px + ts + 1.5f, py + size, grout);
            // floor line at the bottom row of the room
            if (ly == 0)
            {
                c.FillRectGradient(px, py + size - 14f, px + size, py + size, new Rgba(Theme.RoomFloor.R, Theme.RoomFloor.G, Theme.RoomFloor.B, 0f), Theme.RoomFloor);
                c.FillRect(px, py + size - 4f, px + size, py + size, new Rgba(0.34f, 0.58f, 0.64f));
            }
        }

        /// <summary>Swompi the crocodile, sitting in his tub. Delegates to ArtActors.</summary>
        public static void DrawSwompi(Canvas c, float cx, float cy, float scale, float fill01, float time, float joy, float sad, bool bubbles, float bubbleT)
        {
            ArtActors.DrawSwompi(c, cx, cy, scale, fill01, time, joy, sad, bubbles, bubbleT);
        }
    }
}

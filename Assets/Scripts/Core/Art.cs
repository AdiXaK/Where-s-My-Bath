// Procedural artwork: everything the player sees is painted with code.
// All functions draw in virtual-screen pixels of the 1280x720 canvas (y down).
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Art
    {
        /// <summary>Shading of a dug/cave cell based on neighbours (dirt cells expose a darker top rim).</summary>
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

        // ------------------------------------------------------------------
        //  Duck collectible
        // ------------------------------------------------------------------

        public static float rnd01_1(int i) { return Noise.Hash(i, 0, 77); }

        /// <summary>Draws the classic yellow rubber duck. size is the overall width in pixels; y points down (canvas space).</summary>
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


        // ------------------------------------------------------------------
        //  Pink rubber duck (the original game's collectible)
        // ------------------------------------------------------------------

        /// <summary>Draws the pink rubber duck of the original game. size = overall width in pixels.</summary>
        public static void DrawPinkDuck(Canvas c, float cx, float cy, float size, float fill01, float time, float alpha = 1f)
        {
            float s = size / 52f;
            float y = cy;
            Rgba body = Theme.PinkDuck;
            Rgba light = Theme.PinkDuckLight;
            Rgba dark = Theme.PinkDuckDark;
            Rgba outline = Theme.PinkDuckOutline;
            if (fill01 >= 0.999f)
            {
                body = Rgba.Lerp(Theme.PinkDuck, new Rgba(0.75f, 0.95f, 1f), 0.22f);
            }
            if (alpha < 1f)
            {
                body.A *= alpha; light.A *= alpha; dark.A *= alpha; outline.A *= alpha;
            }
            // tail
            Vec2[] tail = { new Vec2(cx - 12f * s, y + 4f * s), new Vec2(cx - 27f * s, y - 6f * s), new Vec2(cx - 15f * s, y + 12f * s) };
            c.FillPolygon(tail, outline);
            Vec2[] tail2 = { new Vec2(cx - 12f * s, y + 5f * s), new Vec2(cx - 23f * s, y - 3f * s), new Vec2(cx - 15f * s, y + 10f * s) };
            c.FillPolygon(tail2, body);
            // body
            c.FillEllipse(cx, y + 7f * s, 22.5f * s, 16.5f * s, outline);
            c.FillEllipseGradient(cx, y + 7f * s, 20.5f * s, 14.5f * s, body, dark);
            // belly oval ring (wing shape of the original duck)
            c.FillEllipse(cx - 1f * s, y + 10f * s, 12.5f * s, 8.5f * s, new Rgba(dark.R, dark.G, dark.B, 0.55f * alpha));
            c.FillEllipse(cx - 1f * s, y + 9.5f * s, 10.5f * s, 6.8f * s, new Rgba(light.R, light.G, light.B, 0.9f * alpha));
            c.FillEllipse(cx - 3f * s, y + 9f * s, 6.5f * s, 3.8f * s, new Rgba(1f, 1f, 1f, 0.35f * alpha));
            // head
            float hx = cx + 8f * s, hy = y - 11f * s;
            c.FillCircle(hx, hy, 12.5f * s, outline);
            c.FillCircle(hx, hy, 11f * s, dark);
            c.FillCircle(hx, hy - 1.2f * s, 10.4f * s, body);
            // beak
            c.FillEllipse(hx + 11.5f * s, hy + 2f * s, 8.5f * s, 4.8f * s, outline);
            c.FillEllipse(hx + 11.5f * s, hy + 1.6f * s, 7.4f * s, 3.7f * s, new Rgba(0.78f, 0.36f, 0.46f, alpha));
            // eye (rings)
            c.FillCircle(hx + 3f * s, hy - 2.4f * s, 6.4f * s, new Rgba(light.R, light.G, light.B, alpha));
            c.FillCircle(hx + 3.6f * s, hy - 2.2f * s, 3.9f * s, new Rgba(0.30f, 0.09f, 0.16f, alpha));
            c.FillCircle(hx + 4.6f * s, hy - 3.4f * s, 1.5f * s, new Rgba(1f, 1f, 1f, 0.95f * alpha));
            if (fill01 >= 0.999f)
            {
                float tw = 0.5f + 0.5f * MathUtil.Sin(time * 5f + cx * 0.1f);
                c.FillGlow(hx + 6f * s, hy - 8f * s, 10f * s, new Rgba(1f, 1f, 0.85f, 0.35f * tw * alpha), 1.5f);
                DrawSparkle(c, hx + 8f * s, hy - 10f * s, 4.5f * s * (0.6f + 0.4f * tw), new Rgba(1f, 1f, 1f, 0.9f * alpha));
            }
            if (fill01 > 0.01f && fill01 < 0.999f)
            {
                // rising water inside the belly
                float lvl = MathUtil.Clamp01(fill01);
                float top = y + 17f * s - 17f * s * lvl;
                c.FillRect(cx - 9f * s, top, cx + 7f * s, y + 17.5f * s, new Rgba(0.45f, 0.9f, 1f, 0.5f * alpha));
            }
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

        /// <summary>Swompi the crocodile, sitting in his tub. Delegates to ArtActors.</summary>
        public static void DrawSwompi(Canvas c, float cx, float cy, float scale, float fill01, float time, float joy, float sad, bool bubbles, float bubbleT)
        {
            ArtActors.DrawSwompi(c, cx, cy, scale, fill01, time, joy, sad, bubbles, bubbleT);
        }
    }
}

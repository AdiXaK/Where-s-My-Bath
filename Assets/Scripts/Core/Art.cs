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

        /// <summary>
        /// Draws the pink rubber duck of the original game, facing LEFT: a curled head with a
        /// ring eye, a feather curl on the beak side, a rounded breast and a heart-shaped wing.
        /// size = overall width in pixels.  palette: #d59093 body, #e1bf9c light, #8e4a5e dark,
        /// #4a2038 outline (traced from the 1-1 artwork).
        /// </summary>
        public static void DrawPinkDuck(Canvas c, float cx, float cy, float size, float fill01, float time, float alpha = 1f)
        {
            float s = size / 56f;
            Rgba body = new Rgba(0.855f, 0.565f, 0.600f);      // #da9099
            Rgba light = new Rgba(0.953f, 0.784f, 0.796f);     // #f3c8cb
            Rgba dark = new Rgba(0.596f, 0.322f, 0.404f);      // #985267
            Rgba outline = new Rgba(0.310f, 0.125f, 0.231f);   // #4f203b
            if (fill01 >= 0.999f) body = Rgba.Lerp(body, new Rgba(0.80f, 0.93f, 1f), 0.18f);
            PaintDuck(c, cx, cy, s, body, light, dark, outline, alpha, true);
            if (fill01 >= 0.999f)
            {
                float tw = 0.5f + 0.5f * MathUtil.Sin(time * 5f + cx * 0.1f);
                c.FillGlow(cx - 6f * s, cy - 22f * s, 10f * s, new Rgba(1f, 1f, 0.85f, 0.35f * tw * alpha), 1.5f);
                DrawSparkle(c, cx - 8f * s, cy - 24f * s, 4.5f * s * (0.6f + 0.4f * tw), new Rgba(1f, 1f, 1f, 0.9f * alpha));
            }
            if (fill01 > 0.01f && fill01 < 0.999f)
            {
                // water rising inside the belly
                float lvl = MathUtil.Clamp01(fill01);
                float y = cy;
                float top = y + 19f * s - 18f * s * lvl;
                c.FillEllipse(cx + 2f * s, (top + y + 18f * s) * 0.5f, 10f * s, (y + 18f * s - top) * 0.5f, new Rgba(0.45f, 0.9f, 1f, 0.5f * alpha));
            }
        }

        /// <summary>Small outlined duck for the HUD counter (the original draws tiny line-art ducks).</summary>
        public static void DrawHudDuck(Canvas c, float cx, float cy, float width, float alpha, int state)
        {
            float s = width / 56f;
            Rgba body, light, dark, outline;
            if (state == 0)      // waiting: soft mauve pink
            {
                body = new Rgba(0.855f, 0.612f, 0.663f);
                light = new Rgba(0.933f, 0.765f, 0.800f);
                dark = new Rgba(0.643f, 0.365f, 0.443f);
                outline = new Rgba(0.341f, 0.129f, 0.239f);
            }
            else if (state == 1) // rescued: bright pink
            {
                body = new Rgba(0.945f, 0.647f, 0.702f);
                light = new Rgba(1f, 0.816f, 0.843f);
                dark = new Rgba(0.694f, 0.373f, 0.463f);
                outline = new Rgba(0.361f, 0.122f, 0.235f);
            }
            else                 // ruined: grey lock
            {
                body = new Rgba(0.55f, 0.50f, 0.56f);
                light = new Rgba(0.72f, 0.68f, 0.74f);
                dark = new Rgba(0.38f, 0.33f, 0.40f);
                outline = new Rgba(0.22f, 0.16f, 0.26f);
            }
            PaintDuck(c, cx, cy, s, body, light, dark, outline, alpha, false);
        }

        /// <summary>Shared duck painter (in units of s = width / 56, facing left).</summary>
        static void PaintDuck(Canvas c, float cx, float cy, float s, Rgba body, Rgba light, Rgba dark, Rgba outline, float alpha, bool detail)
        {
            float y = cy;
            if (alpha < 1f) { body.A *= alpha; light.A *= alpha; dark.A *= alpha; outline.A *= alpha; }
            Rgba bodyA = body, lightA = light, darkA = dark, outA = outline;

            // tail nub (upper right, behind the body)
            c.FillCircle(cx + 19f * s, y - 5f * s, 8f * s, outA);
            c.FillCircle(cx + 18.5f * s, y - 5f * s, 6f * s, bodyA);
            // body: big rounded bottom-left mass
            c.FillEllipse(cx - 1f * s, y + 9f * s, 23f * s, 18.5f * s, outA);
            c.FillEllipseGradient(cx - 1f * s, y + 9f * s, 20.8f * s, 16.3f * s, bodyA, darkA);
            // breast: light pink highlight on the lower-left
            c.FillEllipse(cx - 6f * s, y + 12f * s, 13f * s, 10f * s, new Rgba(lightA.R, lightA.G, lightA.B, 0.75f * alpha));
            // heart-shaped wing outline (drawn with a thick stroke, then a light fill)
            DrawHeartWing(c, cx + 2f * s, y + 8f * s, 13f * s, outA, 4.6f * s);
            DrawHeartWing(c, cx + 2f * s, y + 8.5f * s, 11.2f * s, new Rgba(MathUtil.Min(1f, lightA.R + 0.03f), MathUtil.Min(1f, lightA.G + 0.02f), MathUtil.Min(1f, lightA.B + 0.02f), alpha), 3.0f * s);
            if (detail)
            {
                // soft shadow inside the wing
                c.FillEllipse(cx + 3f * s, y + 9.5f * s, 5.5f * s, 4.5f * s, new Rgba(darkA.R, darkA.G, darkA.B, 0.30f * alpha));
            }
            // head: round, upper-left, tilted down like it is looking at the water
            float hx = cx - 4f * s, hy = y - 12f * s;
            c.FillCircle(hx, hy, 14f * s, outA);
            c.FillCircle(hx, hy, 12f * s, bodyA);
            c.FillCircle(hx - 2f * s, hy - 2f * s, 8.5f * s, new Rgba(lightA.R, lightA.G, lightA.B, 0.85f * alpha));
            // ring eye
            c.FillCircle(hx - 1.5f * s, hy - 0.5f * s, 6.4f * s, darkA);
            c.FillCircle(hx - 1.5f * s, hy - 0.5f * s, 4.6f * s, lightA);
            c.FillCircle(hx - 2.2f * s, hy - 0.5f * s, 2.0f * s, outA);
            if (detail)
            {
                c.FillCircle(hx - 2.7f * s, hy - 1.1f * s, 0.7f * s, new Rgba(1f, 1f, 1f, 0.9f * alpha));
            }
            // beak: flat pink bill pointing left, with a little curl above it
            c.FillEllipse(hx - 14f * s, hy + 5f * s, 9.5f * s, 5.2f * s, outA);
            c.FillEllipse(hx - 14.5f * s, hy + 4.4f * s, 8f * s, 3.8f * s, new Rgba(darkA.R + 0.14f, darkA.G + 0.08f, darkA.B + 0.07f, alpha));
            c.FillEllipse(hx - 17f * s, hy - 2.5f * s, 4.2f * s, 3.4f * s, outA);
            c.FillEllipse(hx - 17.5f * s, hy - 2.5f * s, 2.8f * s, 2.1f * s, bodyA);
        }

        static void DrawHeartWing(Canvas c, float cx, float cy, float r, Rgba col, float w)
        {
            // a heart-like "wing" outline: two lobes on top, a rounded point at the bottom
            Vec2[] pts = new Vec2[26];
            for (int i = 0; i < 26; i++)
            {
                float t = i / 25f * MathUtil.Pi * 2f;
                // heart curve
                float hx = 16f * MathUtil.Sin(t) * MathUtil.Sin(t) * MathUtil.Sin(t);
                float hy = -(13f * MathUtil.Cos(t) - 5f * MathUtil.Cos(2f * t) - 2f * MathUtil.Cos(3f * t) - MathUtil.Cos(4f * t));
                pts[i] = new Vec2(cx + hx / 16f * r, cy + hy / 16f * r);
            }
            c.StrokePolyline(pts, w, col, true);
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

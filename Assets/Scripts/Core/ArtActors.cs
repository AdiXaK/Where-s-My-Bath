// Swompi the crocodile in his bathtub + bathroom props.
using System;

namespace Swompi.Core
{
    public static class ArtActors
    {
        /// <summary>
        /// Draws Swompi sitting in his bathtub. (cx, cy) is the tub centre, scale 1 = ~200 px wide tub.
        /// fill01 0..1 = how full the tub is, joy 0..1 = celebrating, sad 0..1 = upset.
        /// </summary>
        public static void DrawSwompi(Canvas c, float cx, float cy, float scale, float fill01, float time, float joy, float sad, bool bubbles, float bubbleT)
        {
            float s = scale;
            float wl = MathUtil.Clamp01(fill01);
            bool happy = joy > 0.01f;
            bool isSad = sad > 0.01f;
            float happyK = MathUtil.Clamp01(joy);
            float sadK = MathUtil.Clamp01(sad);

            // ---------- 1. tub back (rim + cavity) ----------
            float rimRx = 98f * s, rimRy = 34f * s;
            float cavRx = 86f * s, cavRy = 26f * s;
            float cavCy = cy + 1f * s;

            // shadow under the tub
            c.FillEllipse(cx, cy + 36f * s, rimRx * 1.02f, 11f * s, new Rgba(0f, 0f, 0f, 0.22f));
            // back rim (full ellipse, bright porcelain)
            c.FillEllipseGradient(cx, cy, rimRx, rimRy, new Rgba(1f, 1f, 1f), new Rgba(0.84f, 0.92f, 0.98f));
            // cavity
            c.FillEllipseGradient(cx, cavCy, cavRx, cavRy, new Rgba(0.34f, 0.52f, 0.68f), new Rgba(0.66f, 0.82f, 0.93f));

            // ---------- 2. Swompi (behind the water & front rim) ----------
            DrawSwompiBody(c, cx, cy, s, wl, time, happy, happyK, isSad, sadK, bubbles, bubbleT);

            // ---------- 3. water inside the tub ----------
            if (wl > 0.02f)
            {
                float bottom = cavCy + cavRy;
                float waterTop = cavCy + 18f * s - 34f * s * wl; // from just below the rim (low) up to near the top
                if (waterTop < cavCy - cavRy + 4f * s) waterTop = cavCy - cavRy + 4f * s;
                float wob = MathUtil.Sin(time * 3.4f) * 1.6f * s * wl;
                float wy = waterTop + wob;
                float midY = (wy + bottom) * 0.5f;
                float ry = MathUtil.Max(2f * s, (bottom - wy) * 0.5f);
                float rx = cavRx - 2f * s;
                c.FillEllipseGradient(cx, midY, rx, ry, new Rgba(0.5f, 0.86f, 1f, 0.62f), new Rgba(0.1f, 0.52f, 0.88f, 0.78f));
                // bright surface line
                c.FillEllipse(cx, wy, rx * 0.97f, 3.6f * s + 1.6f * s * wl, new Rgba(0.86f, 0.98f, 1f, 0.88f));
                c.FillEllipse(cx - rx * 0.32f, wy + 1f * s, rx * 0.28f, 2.2f * s, new Rgba(1f, 1f, 1f, 0.65f));
                // sparkles on the surface
                if (wl > 0.5f)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float tw = 0.5f + 0.5f * MathUtil.Sin(time * 4f + i * 2.1f);
                        float sx = cx + (i - 1) * rx * 0.5f + MathUtil.Sin(time * 1.7f + i) * 5f * s;
                        if (tw > 0.55f) Art.DrawSparkle(c, sx, wy, 3.2f * s * tw, new Rgba(1f, 1f, 1f, 0.8f * (tw - 0.55f) / 0.45f));
                    }
                }
            }

            // bubbles rising when the bath is full
            if (bubbles)
            {
                for (int i = 0; i < 9; i++)
                {
                    float ph = bubbleT * 0.35f + i * 0.37f;
                    float f = ph - (float)Math.Floor(ph);
                    float bx = cx - rimRx * 0.78f + Noise.Hash(i, 3, 9) * rimRx * 1.56f;
                    float by = cy - 6f * s - f * 64f * s;
                    float br = (3.4f + Noise.Hash(i, 7, 9) * 4.6f) * s * (0.55f + 0.45f * (1f - f * 0.5f));
                    float a = 0.7f * (1f - f) * MathUtil.Clamp01(f * 8f);
                    c.StrokeCircle(bx + MathUtil.Sin(time * 2f + i * 1.3f) * 5f * s, by, br, 1.6f * s, new Rgba(1f, 1f, 1f, a));
                    c.FillCircle(bx + MathUtil.Sin(time * 2f + i * 1.3f) * 5f * s - br * 0.3f, by - br * 0.3f, br * 0.25f, new Rgba(1f, 1f, 1f, a * 0.8f));
                }
            }

            // ---------- 4. tub front rim (half-ellipse band) ----------
            c.FillEllipseRingClipped(cx, cy + 2f * s, rimRx, rimRy, cavRx, cavRy, new Rgba(0.72f, 0.83f, 0.92f), cy + 1.5f * s, cy + rimRy + 4f * s);
            c.FillEllipseRingClipped(cx, cy, rimRx, rimRy, cavRx - 1f * s, cavRy - 1f * s, new Rgba(0.97f, 0.99f, 1f), cy + 0.5f * s, cy + rimRy + 4f * s);
            // rim highlight (front-left) drawn as a partial ellipse ring
            c.FillEllipseRingClipped(cx - rimRx * 0.1f, cy + 1f * s, rimRx * 0.84f, rimRy * 0.9f, rimRx * 0.80f, rimRy * 0.78f, new Rgba(1f, 1f, 1f, 0.9f), cy + 6f * s, cy + rimRy + 3f * s);
            // soft shade on the front-right
            c.FillEllipseRingClipped(cx + rimRx * 0.14f, cy + 2f * s, rimRx, rimRy, rimRx * 0.93f, rimRy * 0.86f, new Rgba(0.55f, 0.68f, 0.82f, 0.5f), cy + 12f * s, cy + rimRy + 3f * s);
            // tub belly (lower bulge)
            c.FillEllipseClipped(cx, cy + 18f * s, rimRx * 0.88f, rimRy * 0.92f, new Rgba(0.86f, 0.93f, 0.98f), cy + rimRy - 6f * s, cy + rimRy + 22f * s);
            // feet
            c.FillRoundedRect(cx - 62f * s, cy + rimRy + 12f * s, 10f * s, 8f * s, 4f * s, new Rgba(0.5f, 0.62f, 0.74f));
            c.FillRoundedRect(cx + 62f * s, cy + rimRy + 12f * s, 10f * s, 8f * s, 4f * s, new Rgba(0.5f, 0.62f, 0.74f));

            // ---------- 5. handheld shower & streams when the tub is full ----------
            if (wl > 0.96f)
            {
                float sx = cx - rimRx * 0.80f, sy = cy - rimRy * 0.42f;
                float wob2 = MathUtil.Sin(time * 2.2f) * 2f * s;
                // arm holding the shower
                c.StrokeLine(cx - bodyRx(cx, s) * 0.62f, cy - 6f * s, sx + 6f * s, sy + 12f * s + wob2, 7f * s, Theme.CrocOutline);
                c.StrokeLine(cx - bodyRx(cx, s) * 0.62f, cy - 6f * s, sx + 6f * s, sy + 12f * s + wob2, 4f * s, Theme.CrocBase);
                // handle + head tilted towards Swompi
                float ang = -0.62f;
                float hx = sx + MathUtil.Cos(ang) * 16f * s, hy = sy + MathUtil.Sin(ang) * 16f * s;
                c.StrokeLine(sx + 8f * s, sy + 16f * s + wob2, hx, hy, 6f * s, new Rgba(0.2f, 0.28f, 0.36f));
                c.StrokeLine(sx + 8f * s, sy + 16f * s + wob2, hx, hy, 3.4f * s, new Rgba(0.74f, 0.84f, 0.93f));
                c.FillEllipseRotated(hx, hy, 13f * s, 9f * s, ang, new Rgba(0.2f, 0.28f, 0.36f));
                c.FillEllipseRotated(hx, hy, 10.8f * s, 6.8f * s, ang, new Rgba(0.84f, 0.9f, 0.96f));
                c.FillEllipseRotated(hx - 2f * s, hy - 2f * s, 5f * s, 2f * s, ang, new Rgba(1f, 1f, 1f, 0.7f));
                // streams falling onto Swompi
                for (int i = 0; i < 14; i++)
                {
                    float ph = time * 1.9f + i * 0.173f;
                    float f = ph - (float)Math.Floor(ph);
                    float spread = (Noise.Hash(i, 5, 3) - 0.5f) * 20f * s;
                    float px = hx + 10f * s + spread + f * (24f * s + spread * 0.6f);
                    float py = hy + 4f * s + f * f * (rimRy * 0.95f) + f * 16f * s;
                    c.FillEllipse(px, py, 1.6f * s, 4.4f * s + f * 3.4f * s, new Rgba(0.68f, 0.92f, 1f, 0.62f * (1f - f * 0.5f)));
                }
            }
        }

        static float bodyRx(float cx, float s) { return 58f * s; }

        static void DrawSwompiBody(Canvas c, float cx, float cy, float s, float wl, float time, bool happy, float happyK, bool isSad, float sadK, bool bubbles, float bubbleT)
        {
            float breathe = MathUtil.Sin(time * 2.1f) * 1.4f * s;
            float hop = happy ? -MathUtil.Abs(MathUtil.Sin(time * 8.5f)) * 6f * s * happyK : 0f;
            float slump = isSad ? 9f * s * sadK : 0f;

            float bodyY = cy - 30f * s + breathe * 0.5f + hop + slump * 0.6f;
            float bodyRx = 58f * s, bodyRy = 46f * s;
            Rgba outline = Theme.CrocOutline;

            // --- back spikes ---
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                float a = (-MathUtil.Pi * 0.5f) + i * 0.30f;
                float bx = cx + MathUtil.Cos(a) * bodyRx * 0.94f;
                float by = bodyY + MathUtil.Sin(a) * bodyRy * 0.94f;
                float angS = a + MathUtil.Pi * 0.5f;
                Vec2 tip = new Vec2(bx + MathUtil.Cos(a) * 13f * s, by + MathUtil.Sin(a) * 13f * s);
                Vec2 left = new Vec2(bx + MathUtil.Cos(angS) * 8f * s, by + MathUtil.Sin(angS) * 8f * s);
                Vec2 right = new Vec2(bx - MathUtil.Cos(angS) * 8f * s, by - MathUtil.Sin(angS) * 8f * s);
                c.FillPolygon(new Vec2[] { left, tip, right }, outline);
                Vec2 t2 = new Vec2(bx + MathUtil.Cos(a) * 8f * s, by + MathUtil.Sin(a) * 8f * s);
                Vec2 l2 = new Vec2(bx + MathUtil.Cos(angS) * 4.6f * s, by + MathUtil.Sin(angS) * 4.6f * s);
                Vec2 r2 = new Vec2(bx - MathUtil.Cos(angS) * 4.6f * s, by - MathUtil.Sin(angS) * 4.6f * s);
                c.FillPolygon(new Vec2[] { l2, t2, r2 }, Theme.CrocBase);
            }

            // --- body ---
            c.FillEllipse(cx, bodyY, bodyRx + 4f * s, bodyRy + 4f * s, outline);
            c.FillEllipseGradient(cx, bodyY, bodyRx, bodyRy, new Rgba(0.44f, 0.82f, 0.4f), new Rgba(0.26f, 0.62f, 0.3f));
            // back stripes
            for (int i = -2; i <= 2; i++)
            {
                c.FillEllipseRotated(cx + i * 17f * s, bodyY - 26f * s - Math.Abs(i) * 3f * s, 5f * s, 9f * s, i * 0.22f, new Rgba(0.2f, 0.52f, 0.24f, 0.55f));
            }
            // belly
            c.FillEllipse(cx, bodyY + 12f * s, 38f * s, 30f * s, Theme.CrocBelly);
            c.FillEllipse(cx, bodyY + 14f * s, 33f * s, 25f * s, new Rgba(0.86f, 0.96f, 0.72f));
            for (int i = -1; i <= 1; i++)
            {
                c.StrokeArc(cx, bodyY + 10f * s + i * 11f * s, 20f * s - Math.Abs(i) * 3f * s, 1.7f * s, 0.3f, MathUtil.Pi - 0.3f, new Rgba(0.62f, 0.8f, 0.46f, 0.65f));
            }

            // --- arms ---
            float armWave = happy ? MathUtil.Sin(time * 8.5f) * 0.55f : 0f;
            // left arm resting on the rim
            float lx = cx - bodyRx * 0.82f, ly = cy - 10f * s + hop * 0.5f + slump * 0.4f;
            c.FillEllipseRotated(lx, ly, 19f * s, 12f * s, -0.55f, outline);
            c.FillEllipseRotated(lx, ly, 16f * s, 9.4f * s, -0.55f, Theme.CrocBase);
            // little fingers
            for (int i = -1; i <= 1; i++)
                c.FillCircle(lx - 14f * s + i * 2f * s, ly + 8f * s + i * 4.5f * s, 2.6f * s, outline);

            // right arm: raises the scrubber when happy
            float ra = happy ? -1.15f - MathUtil.Sin(time * 8.5f) * 0.4f : 0.35f;
            float rcx = cx + bodyRx * 0.8f, rcy = cy - 14f * s + hop * 0.5f + slump * 0.4f;
            c.FillEllipseRotated(rcx, rcy, 20f * s, 12f * s, ra, outline);
            c.FillEllipseRotated(rcx, rcy, 17f * s, 9.4f * s, ra, Theme.CrocBase);
            float hx = rcx + MathUtil.Cos(ra) * 23f * s, hy = rcy + MathUtil.Sin(ra) * 23f * s;
            float ang = ra + (happy ? 0.25f : -1.05f);
            float ex = hx + MathUtil.Cos(ang) * 25f * s, ey = hy + MathUtil.Sin(ang) * 25f * s;
            c.StrokeLine(hx, hy, ex, ey, 6.5f * s, outline);
            c.StrokeLine(hx, hy, ex, ey, 3.6f * s, new Rgba(0.86f, 0.7f, 0.46f));
            // scrubber brush
            float bAng = ang + MathUtil.Pi * 0.5f;
            c.FillEllipseRotated(ex, ey, 13f * s, 9f * s, bAng, outline);
            c.FillEllipseRotated(ex, ey, 10.6f * s, 6.6f * s, bAng, new Rgba(1f, 0.9f, 0.55f));
            for (int i = -2; i <= 2; i++)
            {
                float bx2 = ex + MathUtil.Cos(bAng) * i * 3.6f * s + MathUtil.Cos(ang) * 5f * s;
                float by2 = ey + MathUtil.Sin(bAng) * i * 3.6f * s + MathUtil.Sin(ang) * 5f * s;
                c.FillCircle(bx2, by2, 2.1f * s, new Rgba(0.86f, 0.66f, 0.3f));
            }

            // --- head ---
            float headX = cx + 20f * s;
            float headY = bodyY - 44f * s - hop * 0.2f + (isSad ? 8f * s * sadK : 0f);
            float tilt = happy ? -0.08f : (isSad ? 0.1f : 0f);

            // head base
            c.FillEllipseRotated(headX, headY, 34f * s, 30f * s, tilt, outline);
            c.FillEllipseRotated(headX, headY, 31f * s, 27f * s, tilt, Theme.CrocBase);
            c.FillEllipseRotated(headX - 4f * s, headY - 6f * s, 22f * s, 16f * s, tilt, new Rgba(0.5f, 0.86f, 0.44f, 0.55f));

            // snout (extends right)
            float snoutX = headX + 30f * s, snoutY = headY + 4f * s + (isSad ? 5f * s * sadK : 0f);
            c.FillEllipseRotated(snoutX, snoutY, 38f * s, 18f * s, 0.04f + tilt, outline);
            c.FillEllipseRotated(snoutX, snoutY, 35f * s, 15f * s, 0.04f + tilt, Theme.CrocBase);
            c.FillEllipseRotated(snoutX - 2f * s, snoutY - 5f * s, 28f * s, 7f * s, 0.04f + tilt, new Rgba(0.54f, 0.88f, 0.46f, 0.7f));
            // nostrils
            c.FillEllipse(snoutX + 26f * s, snoutY - 7f * s, 4.6f * s, 3f * s, outline);
            c.FillEllipse(snoutX + 26f * s, snoutY - 7.5f * s, 2.6f * s, 1.5f * s, new Rgba(0.05f, 0.16f, 0.09f));
            c.FillEllipse(snoutX + 14f * s, snoutY - 8f * s, 4.2f * s, 2.8f * s, outline);
            c.FillEllipse(snoutX + 14f * s, snoutY - 8.5f * s, 2.4f * s, 1.4f * s, new Rgba(0.05f, 0.16f, 0.09f));

            // mouth
            if (happy)
            {
                // big open smile with tongue
                c.FillEllipseRotated(snoutX + 4f * s, snoutY + 11f * s, 26f * s, 10f * s, 0.04f + tilt, new Rgba(0.18f, 0.08f, 0.1f));
                c.FillEllipseRotated(snoutX + 4f * s, snoutY + 11f * s, 24f * s, 8.4f * s, 0.04f + tilt, new Rgba(0.62f, 0.18f, 0.22f));
                c.FillEllipseRotated(snoutX - 2f * s, snoutY + 14f * s, 13f * s, 4.6f * s, 0.04f + tilt, Theme.CrocPink);
                // teeth (upper row pointing down)
                for (int i = 0; i < 6; i++)
                {
                    float tx = snoutX - 16f * s + i * 8.4f * s;
                    float ty = snoutY + 2f * s + i * 0.4f * s;
                    c.FillPolygon(new Vec2[] { new Vec2(tx - 3f * s, ty), new Vec2(tx, ty + 6f * s), new Vec2(tx + 3f * s, ty) }, new Rgba(1f, 1f, 0.96f));
                }
            }
            else if (isSad)
            {
                // drooping frown
                c.StrokeArc(snoutX + 6f * s, snoutY + 24f * s, 26f * s, 3f * s, -MathUtil.Pi * 0.72f, -MathUtil.Pi * 0.28f, outline);
                for (int i = 0; i < 4; i++)
                {
                    float tx = snoutX - 6f * s + i * 8f * s;
                    float ty = snoutY + 10f * s + Math.Abs(i - 1.5f) * 1.6f * s;
                    c.FillPolygon(new Vec2[] { new Vec2(tx - 2.6f * s, ty), new Vec2(tx, ty + 5f * s), new Vec2(tx + 2.6f * s, ty) }, new Rgba(1f, 1f, 0.96f));
                }
            }
            else
            {
                // calm closed smile
                c.StrokeArc(snoutX - 2f * s, snoutY - 4f * s, 28f * s, 3f * s, 0.28f, 1.28f, outline);
                for (int i = 0; i < 5; i++)
                {
                    float tx = snoutX - 14f * s + i * 8.4f * s;
                    float ty = snoutY + 4f * s + i * 0.5f * s;
                    c.FillPolygon(new Vec2[] { new Vec2(tx - 2.6f * s, ty), new Vec2(tx, ty + 5.2f * s), new Vec2(tx + 2.6f * s, ty) }, new Rgba(1f, 1f, 0.96f));
                }
            }

            // cheek blush
            c.FillEllipse(headX + 2f * s, headY + 10f * s, 8f * s, 5f * s, new Rgba(Theme.CrocPink.R, Theme.CrocPink.G, Theme.CrocPink.B, 0.5f));

            // --- eye (big, on top of the head) ---
            float eyeX = headX - 6f * s, eyeY = headY - 16f * s;
            // eyelid ridge
            c.FillCircle(eyeX, eyeY, 15.5f * s, outline);
            c.FillCircle(eyeX, eyeY, 13f * s, Theme.CrocBase);
            c.FillCircle(eyeX, eyeY, 10.6f * s, new Rgba(1f, 1f, 1f));
            if (isSad)
            {
                // half-closed eye + tear
                c.FillEllipse(eyeX, eyeY - 4f * s, 11.4f * s, 8f * s, Theme.CrocBase);
                c.FillEllipse(eyeX, eyeY + 3.4f * s, 5f * s, 5.2f * s, new Rgba(0.08f, 0.1f, 0.15f));
                c.FillCircle(eyeX - 1.8f * s, eyeY + 2f * s, 1.7f * s, new Rgba(1f, 1f, 1f, 0.9f));
                float tear = (time * 0.75f) % 1f;
                c.FillEllipse(eyeX - 4f * s, eyeY + 10f * s + tear * 22f * s, 3.4f * s, 5.4f * s, new Rgba(0.5f, 0.82f, 1f, 0.85f * (1f - tear)));
            }
            else if (happy)
            {
                // happy closed arc eye  ^
                c.StrokeArc(eyeX, eyeY + 3f * s, 6.6f * s, 3.2f * s, MathUtil.Pi + 0.45f, MathUtil.Pi * 2f - 0.45f, new Rgba(0.06f, 0.2f, 0.12f));
            }
            else
            {
                // open eye looking around
                float look = MathUtil.Sin(time * 1.3f) * 2.2f * s;
                float lookY = MathUtil.Sin(time * 0.9f + 1f) * 1.2f * s;
                c.FillCircle(eyeX + look, eyeY + 1f * s + lookY, 5.6f * s, new Rgba(0.07f, 0.1f, 0.14f));
                c.FillCircle(eyeX + look - 1.9f * s, eyeY - 0.8f * s + lookY, 2.1f * s, new Rgba(1f, 1f, 1f, 0.95f));
                c.FillCircle(eyeX + look + 1.8f * s, eyeY + 2.8f * s + lookY, 0.9f * s, new Rgba(1f, 1f, 1f, 0.6f));
            }
        }

        // ------------------------------------------------------------------
        //  Bathroom props (drawn behind the tub)
        // ------------------------------------------------------------------

        public static void DrawRoomProps(Canvas c, float roomX, float roomY, float roomW, float roomH, float time)
        {
            // small mirror on the left wall
            float mx = roomX + roomW * 0.13f, my = roomY + roomH * 0.3f;
            float mw = roomW * 0.085f, mh = roomH * 0.19f;
            c.FillRoundedRect(mx, my, mw + 4f, mh + 4f, 7f, new Rgba(0.42f, 0.34f, 0.24f));
            c.FillRoundedRectGradient(mx, my, mw, mh, 5f, new Rgba(0.78f, 0.92f, 0.98f), new Rgba(0.55f, 0.76f, 0.9f));
            c.StrokeLine(mx - mw * 0.4f, my + mh * 0.35f, mx + mw * 0.1f, my - mh * 0.35f, 2.2f, new Rgba(1f, 1f, 1f, 0.7f));
            c.StrokeLine(mx - mw * 0.05f, my + mh * 0.45f, mx + mw * 0.4f, my - mh * 0.15f, 1.8f, new Rgba(1f, 1f, 1f, 0.45f));

            // shelf with two bottles on the right wall
            float sx = roomX + roomW * 0.86f, sy = roomY + roomH * 0.34f;
            c.FillRoundedRect(sx, sy, roomW * 0.075f, 3.5f, 2f, new Rgba(0.42f, 0.34f, 0.24f));
            DrawBottle(c, sx - 10f, sy - 14f, 8f, 13f, new Rgba(0.35f, 0.72f, 0.95f));
            DrawBottle(c, sx + 8f, sy - 11f, 6.5f, 10f, new Rgba(0.98f, 0.62f, 0.45f));
            DrawBottle(c, sx - 0.5f, sy - 12f, 5.5f, 11f, new Rgba(0.65f, 0.85f, 0.5f));

            // rubber duck shelf ornament (mini)
            c.FillRoundedRect(roomX + roomW * 0.5f - 6f, roomY + 5f, 12f, 2.2f, 1.5f, new Rgba(0.42f, 0.34f, 0.24f));
        }

        static void DrawBottle(Canvas c, float cx, float cy, float w, float h, Rgba col)
        {
            c.FillRoundedRect(cx, cy, w * 0.5f, h * 0.5f, w * 0.3f, new Rgba(0.16f, 0.22f, 0.28f));
            c.FillRoundedRectGradient(cx, cy, w * 0.5f - 1.5f, h * 0.5f - 1.5f, w * 0.28f, col, new Rgba(col.R * 0.7f, col.G * 0.7f, col.B * 0.75f));
            c.FillRoundedRect(cx, cy - h * 0.5f - 2f, w * 0.2f, 3f, 1.5f, new Rgba(0.2f, 0.28f, 0.34f));
            c.FillRoundedRect(cx - w * 0.16f, cy - h * 0.15f, w * 0.1f, h * 0.22f, 1.5f, new Rgba(1f, 1f, 1f, 0.45f));
        }
    }
}

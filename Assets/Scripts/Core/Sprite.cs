// Sprite.cs - ALL procedural artwork of the game in one place.
//
//   Art       : rubber ducks (pink collectible, HUD icon, yellow bonus), pickups, sparkles,
//               the crocodile + tub used on the menu / splash / how-to screens.
//   RoomArt   : the porthole bathroom of the level (ring of teal bricks, ochre wall, door,
//               shower, bathtub, crocodile) painted in the 320x480 "design space" of the
//               original reference and scaled to the field.
//   Scenery.cs paints the terrain (dirt, rock, bricks, plumbing); this file paints the
//   characters and props.  Every sprite is a plain function of (Canvas, position, size):
//   tweak the numbers in design space and the picture follows everywhere it is used.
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

    // ------------------------------------------------------------------
    //  Pink rubber duck (traced from the 1-1 reference, faces LEFT).
    //  The artwork lives in its own 56x56 design space (origin at the centre, y down),
    //  so the proportions stay identical at any size: porthole duck, HUD icon, results.
    // ------------------------------------------------------------------

    static readonly Rgba DuckBody = new Rgba(0.875f, 0.612f, 0.643f);    // #df9ca4
    static readonly Rgba DuckLite = new Rgba(0.961f, 0.784f, 0.812f);   // #f5c8cf
    static readonly Rgba DuckMid = new Rgba(0.757f, 0.455f, 0.518f);    // #c17484
    static readonly Rgba DuckLine = new Rgba(0.384f, 0.153f, 0.278f);   // #622747

    static void DuckShapes(Canvas c, float cx, float cy, float k, Rgba body, Rgba lite, Rgba mid, Rgba line,
                           float headDy = 0f, float tailDy = 0f, bool blink = false)
    {
        // --- tail: little curl on the upper right, tip pointing up-right
        float tx = cx + k * 16f + tailDy * k * 0.5f, ty = cy - k * 4f + tailDy * k;
        c.StrokeLine(tx - k * 3f, ty + k * 5f, tx + k * 4f, ty - k * 5f, k * 6.5f, line);
        c.StrokeLine(tx - k * 3f, ty + k * 5f, tx + k * 4f, ty - k * 5f, k * 3.6f, body);
        c.FillCircle(tx + k * 4f, ty - k * 5.5f, k * 3.4f, line);
        c.FillCircle(tx + k * 4f, ty - k * 5.5f, k * 1.9f, lite);

        // --- body: fat teardrop with the breast on the lower left
        c.FillEllipse(cx + k * 1.5f, cy + k * 9f, k * 20.5f, k * 16f, line);
        c.FillEllipseGradient(cx + k * 1.5f, cy + k * 9f, k * 17.6f, k * 13.2f, body, mid);
        // breast highlight (lower left, pale)
        c.FillEllipse(cx - k * 6f, cy + k * 10f, k * 11.5f, k * 9f, new Rgba(lite.R, lite.G, lite.B, 0.85f));
        // belly shadow along the bottom right
        c.StrokeArc(cx + k * 1.5f, cy + k * 10f, k * 16f, k * 2.4f, MathUtil.Pi * 0.05f, MathUtil.Pi * 0.60f, new Rgba(mid.R, mid.G, mid.B, 0.45f));

        // --- wing: heart-shaped curl in the middle of the body
        Vec2[] heart = HeartPts(cx + k * 3.5f, cy + k * 8.5f, k * 10.5f, 0.35f);
        c.StrokePolyline(heart, k * 3.4f, line, true);
        c.StrokePolyline(heart, k * 1.5f, new Rgba(mid.R + 0.10f, mid.G + 0.08f, mid.B + 0.08f, 1f), true);
        c.FillEllipse(cx + k * 4f, cy + k * 8f, k * 7f, k * 6f, new Rgba(lite.R, lite.G, lite.B, 0.55f));

        // --- head: round, sitting on the left shoulder, slightly tilted forward
        float hx = cx - k * 5.5f, hy = cy - k * 11f + headDy * k;
        c.FillCircle(hx, hy, k * 13.4f, line);
        c.FillCircle(hx, hy, k * 10.8f, body);
        c.FillEllipse(hx - k * 2.5f, hy - k * 3f, k * 8f, k * 7f, new Rgba(lite.R, lite.G, lite.B, 0.9f));
        // ring eye: dark socket, pale sclera, spiral pupil (or a closed lid when blinking)
        if (blink)
        {
            c.StrokeLine(hx - k * 7.2f, hy - k * 0.4f, hx + k * 3.8f, hy - k * 0.4f, k * 2.6f, line);
            c.StrokeArc(hx - k * 1.7f, hy - k * 1.0f, k * 5.0f, k * 1.6f, 0.2f, MathUtil.Pi - 0.2f, line);
        }
        else
        {
            c.FillCircle(hx - k * 1.5f, hy - k * 0.5f, k * 6.6f, line);
            c.FillCircle(hx - k * 1.5f, hy - k * 0.5f, k * 4.7f, lite);
            c.FillCircle(hx - k * 2f, hy - k * 0.5f, k * 2.5f, line);
            c.FillCircle(hx - k * 2f, hy - k * 0.5f, k * 1.05f, lite);
        }

        // --- beak: flat bill to the left with a small curl above it (the feather tuft)
        c.FillEllipseRotated(hx - k * 12.5f, hy + k * 4.5f, k * 8.6f, k * 4.6f, 0.12f, line);
        c.FillEllipseRotated(hx - k * 13f, hy + k * 4f, k * 6.9f, k * 3.1f, 0.12f, mid);
        c.FillEllipseRotated(hx - k * 14f, hy + k * 3.2f, k * 4.2f, k * 1.3f, 0.12f, new Rgba(lite.R, lite.G, lite.B, 0.75f));
        // tuft curl (the little wing of hair over the beak)
        c.StrokeArc(hx - k * 13.6f, hy - k * 4.4f, k * 3.6f, k * 3.0f, MathUtil.Pi * 1.05f, MathUtil.Pi * 2.05f, line);
        c.FillCircle(hx - k * 15.6f, hy - k * 3.4f, k * 2.2f, body);
    }

    static Vec2[] HeartPts(float cx, float cy, float r, float rot)
    {
        // heart curve with a small rotation (angle in radians)
        Vec2[] pts = new Vec2[28];
        float cs = MathUtil.Cos(rot), sn = MathUtil.Sin(rot);
        for (int i = 0; i < 28; i++)
        {
            float t = i / 27f * MathUtil.Pi * 2f;
            float hx = 16f * MathUtil.Sin(t) * MathUtil.Sin(t) * MathUtil.Sin(t);
            float hy = -(13f * MathUtil.Cos(t) - 5f * MathUtil.Cos(2f * t) - 2f * MathUtil.Cos(3f * t) - MathUtil.Cos(4f * t));
            hx = hx / 17f * r; hy = hy / 17f * r;
            pts[i] = new Vec2(cx + hx * cs - hy * sn, cy + hx * sn + hy * cs);
        }
        return pts;
    }

    /// <summary>Draws the pink rubber duck of the original game (faces LEFT). size = overall width in px.
    /// The duck is a single sprite function: its whole idle cycle lives here — bobbing in the water,
    /// a slow head nod + tail sway, an occasional blink, a chirp hop when it is happy (joy) and a
    /// drained/soaked look while ruined (sad).</summary>
    public static void DrawPinkDuck(Canvas c, float cx, float cy, float size, float fill01, float time, float alpha = 1f,
                                    float joy = 0f, float sad = 0f, float bobK = 1f)
    {
        float k = size / 56f;
        Rgba body = DuckBody, lite = DuckLite, mid = DuckMid, line = DuckLine;
        if (fill01 >= 0.999f) body = Rgba.Lerp(body, new Rgba(0.85f, 0.95f, 1f), 0.25f);
        if (sad > 0.01f)
        {
            // soaked / poisoned: greyed out and slumped
            Rgba grey = new Rgba(0.56f, 0.52f, 0.58f);
            body = Rgba.Lerp(body, grey, sad * 0.8f); lite = Rgba.Lerp(lite, grey, sad * 0.75f);
            mid = Rgba.Lerp(mid, new Rgba(0.42f, 0.38f, 0.46f), sad * 0.8f); line = Rgba.Lerp(line, new Rgba(0.24f, 0.20f, 0.30f), sad * 0.7f);
        }
        if (alpha < 1f) { body.A *= alpha; lite.A *= alpha; mid.A *= alpha; line.A *= alpha; }

        // idle motion: slow bob (head lags slightly), tail sway, hasty chill shake when happy
        float bob = MathUtil.Sin(time * 2.4f + cx * 0.02f) * 1.4f * k * bobK;
        float headDy = MathUtil.Sin(time * 1.9f + 0.6f) * 1.1f * k * bobK;
        float tailDy = MathUtil.Sin(time * 3.1f) * 1.2f * k;
        bool blink = MathUtil.Sin(time * 1.1f + cx * 0.05f) > 0.965f;
        if (joy > 0.01f)
        {
            float hop = -MathUtil.Abs(MathUtil.Sin(time * 9f)) * 5f * k * joy;
            bob += hop;
            headDy += MathUtil.Sin(time * 12f) * 0.6f * k * joy;
            tailDy += MathUtil.Sin(time * 14f) * 1.6f * k * joy;
        }
        if (sad > 0.01f) { headDy += 2.4f * k * sad; tailDy += 1.6f * k * sad; }

        // soft contact shadow / water ring so the duck reads as sitting in the nest water
        c.FillEllipse(cx, cy + 24f * k, 20f * k, 5f * k, new Rgba(0.02f, 0.10f, 0.10f, 0.35f * alpha));
        DuckShapes(c, cx, cy + bob, k, body, lite, mid, line, headDy, tailDy, blink);
        if (fill01 >= 0.999f)
        {
            float tw = 0.5f + 0.5f * MathUtil.Sin(time * 5f + cx * 0.1f);
            c.FillGlow(cx - 8f * k, cy - 22f * k + bob, 12f * k, new Rgba(1f, 1f, 0.85f, 0.35f * tw * alpha), 1.5f);
            DrawSparkle(c, cx - 10f * k, cy - 24f * k + bob, 5f * k * (0.6f + 0.4f * tw), new Rgba(1f, 1f, 1f, 0.9f * alpha));
        }
        else if (fill01 > 0.02f)
        {
            // water rising inside the belly (a little blue pool at the bottom)
            float lvl = MathUtil.Clamp01(fill01);
            float bottom = cy + 22f * k + bob;
            float top = bottom - 24f * k * lvl;
            c.FillEllipse(cx + 1.5f * k, (top + bottom) * 0.5f, 15f * k, (bottom - top) * 0.5f, new Rgba(0.45f, 0.9f, 1f, 0.5f * alpha));
            c.FillEllipse(cx + 1.5f * k, top, 14f * k, 1.8f * k, new Rgba(0.78f, 0.98f, 1f, 0.85f * alpha));
        }
    }

    /// <summary>Small outlined duck for the HUD counter (state 0 waiting, 1 rescued, 2 ruined).</summary>
    public static void DrawHudDuck(Canvas c, float cx, float cy, float width, float alpha, int state, float time = 0f)
    {
        float k = width / 56f;
        Rgba body, lite, mid, line;
        if (state == 0)      { body = new Rgba(0.851f, 0.616f, 0.663f); lite = new Rgba(0.929f, 0.769f, 0.804f); mid = new Rgba(0.671f, 0.392f, 0.467f); line = new Rgba(0.365f, 0.145f, 0.271f); }
        else if (state == 1) { body = new Rgba(0.945f, 0.651f, 0.706f); lite = new Rgba(0.984f, 0.827f, 0.855f); mid = new Rgba(0.702f, 0.384f, 0.475f); line = new Rgba(0.373f, 0.133f, 0.255f); }
        else                 { body = new Rgba(0.561f, 0.506f, 0.569f); lite = new Rgba(0.729f, 0.690f, 0.749f); mid = new Rgba(0.400f, 0.345f, 0.420f); line = new Rgba(0.224f, 0.165f, 0.263f); }
        if (alpha < 1f) { body.A *= alpha; lite.A *= alpha; mid.A *= alpha; line.A *= alpha; }
        // HUD icon animation: waiting ducks breathe (tiny nod), rescued ones chirp (hop + happy tilt),
        // ruined ones hang their head (slump + closed eye).  All in the same sprite function.
        float headDy = 0f, bob = 0f;
        bool blink = false;
        if (state == 0) { headDy = MathUtil.Sin(time * 2.2f + cx * 0.02f) * 0.9f; }
        else if (state == 1) { bob = -MathUtil.Abs(MathUtil.Sin(time * 8f + cx * 0.03f)) * 4.0f; headDy = MathUtil.Sin(time * 10f) * 0.7f; }
        else { headDy = 2.6f; blink = true; }
        DuckShapes(c, cx, cy + bob * k, k, body, lite, mid, line, headDy, state == 2 ? 1.5f : 0f, blink);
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
        DrawSwompiFull(c, cx, cy, scale, fill01, time, joy, sad, bubbles, bubbleT);
    }


        // ==================================================================
        //  Crocodile + tub for menus (splash / menu / how-to); the in-level
        //  picture is RoomArt below.
        // ==================================================================

    /// <summary>
    /// Draws Swompi sitting in his bathtub. (cx, cy) is the tub centre, scale 1 = ~200 px wide tub.
    /// fill01 0..1 = how full the tub is, joy 0..1 = celebrating, sad 0..1 = upset.
    /// </summary>
    public static void DrawSwompiFull(Canvas c, float cx, float cy, float scale, float fill01, float time, float joy, float sad, bool bubbles, float bubbleT)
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

    /// <summary>The porthole bathroom illustration (design space: 320x480 reference grid).</summary>
    public static class RoomArt
    {
    // ---- design-space constants (measured from the reference) ----
    public const float Cx = 161.5f, Cy = 400.5f;
    public const float OuterR = 68.5f;       // navy silhouette radius
    public const float BrickOuter = 66.6f;    // brick ring outer radius
    public const float BrickInner = 54.4f;    // brick ring inner radius
    public const float WallR = 52.2f;         // visible wall (inside the dark lip)

    static float ox, oy, k;                   // design -> canvas:  X = ox + (x-Cx)*k

    static float X(float x) { return ox + (x - Cx) * k; }
    static float Y(float y) { return oy + (y - Cy) * k; }

    // interior pass is painted on a reusable scratch canvas (clipped to the wall circle)
    static Canvas scratch;
    static int scratchSize;

    // ---- palette (sampled from the reference) ----
    static readonly Rgba Halo = new Rgba(0.235f, 0.165f, 0.395f, 0.50f);
    static readonly Rgba OutlineNavy = new Rgba(0.043f, 0.129f, 0.251f);
    static readonly Rgba RingDark = new Rgba(0.024f, 0.149f, 0.173f);
    static readonly Rgba LipDark = new Rgba(0.035f, 0.196f, 0.184f);
    static readonly Rgba WallTop = new Rgba(0.894f, 0.706f, 0.325f);
    static readonly Rgba WallMid = new Rgba(0.886f, 0.722f, 0.341f);
    static readonly Rgba WallLow = new Rgba(0.835f, 0.827f, 0.506f);
    static readonly Rgba WallRimLit = new Rgba(0.996f, 0.933f, 0.690f);
    static readonly Rgba WallRimWarm = new Rgba(0.886f, 0.827f, 0.478f);
    static readonly Rgba DoorFrame = new Rgba(0.973f, 0.894f, 0.663f);
    static readonly Rgba DoorFrameLit = new Rgba(0.992f, 0.929f, 0.710f);
    static readonly Rgba DoorLeafTop = new Rgba(0.694f, 0.470f, 0.255f);
    static readonly Rgba DoorLeafMid = new Rgba(0.788f, 0.529f, 0.302f);
    static readonly Rgba DoorLeafBot = new Rgba(0.694f, 0.447f, 0.239f);
    static readonly Rgba PipeInk = new Rgba(0.118f, 0.231f, 0.275f);
    static readonly Rgba PipeBody = new Rgba(0.490f, 0.631f, 0.706f);
    static readonly Rgba PipeHi = new Rgba(0.729f, 0.835f, 0.867f);
    static readonly Rgba TubInk = new Rgba(0.235f, 0.235f, 0.075f);
    static readonly Rgba TubCream = new Rgba(0.878f, 0.851f, 0.553f);
    static readonly Rgba TubCav = new Rgba(0.949f, 0.949f, 0.831f);
    static readonly Rgba TubLine = new Rgba(0.290f, 0.298f, 0.110f);
    static readonly Rgba CrocInk = new Rgba(0.149f, 0.251f, 0.039f);
    static readonly Rgba CrocBase = new Rgba(0.647f, 0.824f, 0.235f);
    static readonly Rgba CrocLight = new Rgba(0.757f, 0.902f, 0.365f);
    static readonly Rgba CrocShade = new Rgba(0.494f, 0.682f, 0.196f);
    static readonly Rgba CrocDark = new Rgba(0.369f, 0.541f, 0.137f);
    static readonly Rgba CrocSpike = new Rgba(0.298f, 0.310f, 0.561f);
    static readonly Rgba CrocBrow = new Rgba(0.278f, 0.161f, 0.071f);
    static readonly Rgba White = new Rgba(0.984f, 0.984f, 0.878f);
    static readonly Rgba RustL = new Rgba(0.698f, 0.325f, 0.157f);
    static readonly Rgba RustD = new Rgba(0.557f, 0.227f, 0.102f);
    static readonly Rgba RustR = new Rgba(0.804f, 0.463f, 0.247f);
    static readonly Rgba TapInk = new Rgba(0.086f, 0.204f, 0.294f);
    static readonly Rgba TapMid = new Rgba(0.286f, 0.471f, 0.596f);
    static readonly Rgba TapHi = new Rgba(0.663f, 0.812f, 0.875f);

    // ---- drawing helpers in design coordinates ----
    static void Circ(Canvas c, float x, float y, float r, Rgba col) { c.FillCircle(X(x), Y(y), r * k, col); }
    static void Ell(Canvas c, float x, float y, float rx, float ry, float ang, Rgba col) { c.FillEllipseRotated(X(x), Y(y), rx * k, ry * k, ang, col); }
    static void Line(Canvas c, float x0, float y0, float x1, float y1, float w, Rgba col) { c.StrokeLine(X(x0), Y(y0), X(x1), Y(y1), w * k, col); }
    static void Arc(Canvas c, float x, float y, float r, float w, float a0, float a1, Rgba col) { c.StrokeArc(X(x), Y(y), r * k, w * k, a0, a1, col); }
    static void RR(Canvas c, float x, float y, float hw, float hh, float rad, float ang, Rgba col)
    {
        float ca = MathUtil.Cos(ang), sa = MathUtil.Sin(ang);
        float bound = (float)Math.Sqrt(hw * hw + hh * hh) + 2f;
        int x0 = (int)(X(x) - bound * k), x1 = (int)(X(x) + bound * k), y0 = (int)(Y(y) - bound * k), y1 = (int)(Y(y) + bound * k);
        for (int py = y0; py <= y1; py++)
        {
            float dy = (py + 0.5f - Y(y)) / k;
            for (int px = x0; px <= x1; px++)
            {
                float dx = (px + 0.5f - X(x)) / k;
                float lx = dx * ca + dy * sa, ly = -dx * sa + dy * ca;
                float qx = Math.Abs(lx) - (hw - rad), qy = Math.Abs(ly) - (hh - rad);
                float ax = qx > 0f ? qx : 0f, ay = qy > 0f ? qy : 0f;
                float outside = (float)Math.Sqrt(ax * ax + ay * ay);
                float inside = Math.Min(Math.Max(qx, qy), 0f);
                float d = (outside + inside - rad) * k;
                float cov = MathUtil.Clamp01(0.5f - d);
                if (cov > 0f) c.Blend(px, py, col, cov);
            }
        }
    }
    static void Poly(Canvas c, Rgba col, params float[] xy)
    {
        Vec2[] pts = new Vec2[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vec2(X(xy[i * 2]), Y(xy[i * 2 + 1]));
        c.FillPolygon(pts, col);
    }
    static void PipeLine(Canvas c, Rgba col, float w, params float[] xy)
    {
        for (int i = 0; i + 3 < xy.Length; i += 2)
            Line(c, xy[i], xy[i + 1], xy[i + 2], xy[i + 3], w, col);
        for (int i = 2; i + 3 <= xy.Length; i += 2)
            Circ(c, xy[i], xy[i + 1], w * 0.5f, col);
    }

    // Arch (rounded top, square bottom) with a 3-stop vertical gradient; filled per pixel so the
    // outline stays crisp at any scale.
    static void Arch(Canvas c, float x0, float x1, float ytop, float ybot, float rad, Rgba cTop, Rgba cMid, Rgba cBot)
    {
        float cxd = (x0 + x1) * 0.5f, hw = (x1 - x0) * 0.5f;
        float cyc = ytop + rad;
        int ix0 = (int)Math.Floor(X(x0) - 1), ix1 = (int)Math.Ceiling(X(x1) + 1);
        int iy0 = (int)Math.Floor(Y(ytop) - 1), iy1 = (int)Math.Ceiling(Y(ybot) + 1);
        for (int py = iy0; py <= iy1; py++)
        {
            float dy = (py + 0.5f - Y(cyc)) / k;
            float t = MathUtil.Clamp01((py + 0.5f - Y(ytop)) / (Y(ybot) - Y(ytop)));
            Rgba col = t < 0.5f ? Rgba.Lerp(cTop, cMid, t * 2f) : Rgba.Lerp(cMid, cBot, (t - 0.5f) * 2f);
            for (int px = ix0; px <= ix1; px++)
            {
                float dx = (px + 0.5f - X(cxd)) / k;
                float cov;
                if (dy < 0f)
                {
                    float d = (float)Math.Sqrt(dx * dx + dy * dy) - rad;
                    cov = MathUtil.Clamp01(0.5f - d * k);
                }
                else
                {
                    float dTop = Math.Abs(dx) - hw;
                    float dBot = (py + 0.5f - Y(ybot)) / k;
                    float d = Math.Max(dTop, dBot);
                    cov = MathUtil.Clamp01(0.5f - d * k);
                }
                if (cov > 0f) c.Blend(px, py, col, cov);
            }
        }
    }

    /// <summary>Paints the crocodile's house as one animated sprite: porthole ring of bricks, ochre
    /// wall, door, shower, tub with rising bath water and Swompi himself.
    /// (cx, cy) = porthole centre on the canvas, scale = design px -> canvas px.
    /// fill01 = how full the bath is (0..1), joy/sad = winning/losing mood, bath = recent water
    /// activity (splash + shower drops).</summary>
    public static void Draw(Canvas c, float cx, float cy, float scale, float fill01, float joy, float sad, float t, float bath = 0f)
    {
        k = scale;
        float R = WallR * k + 2f;
        int S = (int)Math.Ceiling(R * 2f) + 4;
        if (S < 8) S = 8;
        if (scratch == null || scratchSize != S) { scratch = new Canvas(S, S); scratchSize = S; }
        scratch.Clear();

        // ================= interior on the scratch canvas =================
        ox = S * 0.5f; oy = S * 0.5f;

        // wall
        c2(scratch, WallTop, WallMid, WallLow);
        // gently lit upper-right + cooler yellow-green floor bounce
        cEll(scratch, Cx + 9f, Cy - 15f, 30f, 25f, new Rgba(0.93f, 0.76f, 0.38f, 0.35f));
        cEll(scratch, Cx - 1f, Cy + 38f, 42f, 14f, new Rgba(0.84f, 0.85f, 0.55f, 0.55f));
        cEll(scratch, Cx - 26f, Cy - 4f, 16f, 26f, new Rgba(0.86f, 0.68f, 0.31f, 0.35f));
        // bright rim light just inside the wall border (stronger top-right, warm elsewhere)
        Arc(scratch, Cx, Cy, 51.4f, 1.7f, 0f, MathUtil.Pi * 2f, new Rgba(WallRimWarm.R, WallRimWarm.G, WallRimWarm.B, 0.75f));
        Arc(scratch, Cx, Cy, 51.3f, 1.5f, -1.35f, 0.45f, new Rgba(WallRimLit.R, WallRimLit.G, WallRimLit.B, 0.90f));
        Arc(scratch, Cx, Cy, 51.2f, 1.3f, 1.95f, 2.75f, new Rgba(0.98f, 0.92f, 0.66f, 0.70f));

        // bright teal ledge under the tub (bottom of the porthole, design y 446..455)
        Arc(scratch, Cx, Cy, 50.4f, 7.2f, MathUtil.Pi * 0.36f, MathUtil.Pi * 0.64f, new Rgba(0.035f, 0.36f, 0.30f));
        Arc(scratch, Cx, Cy, 50.2f, 5.4f, MathUtil.Pi * 0.365f, MathUtil.Pi * 0.635f, new Rgba(0.055f, 0.68f, 0.60f));
        Arc(scratch, Cx, Cy, 49.4f, 1.8f, MathUtil.Pi * 0.40f, MathUtil.Pi * 0.60f, new Rgba(0.20f, 0.80f, 0.70f, 0.85f));

        // wall pipes: vertical on the left, branch to the tap
        PipeLine(scratch, PipeInk, 5.6f, 117.6f, 366.5f, 117.6f, 401.8f, 132.6f, 402.2f);
        PipeLine(scratch, PipeBody, 3.6f, 117.6f, 366.5f, 117.6f, 401.8f, 132.6f, 402.2f);
        PipeLine(scratch, PipeHi, 1.3f, 117.0f, 366.5f, 117.0f, 401.1f, 131.0f, 402.0f);
        // shower stem
        Line(scratch, 148.4f, 343.5f, 141.6f, 355.5f, 4.6f, PipeInk);
        Line(scratch, 148.4f, 343.5f, 141.6f, 355.5f, 2.4f, PipeBody);
        Line(scratch, 147.9f, 343.8f, 141.1f, 355.5f, 0.9f, PipeHi);

        // door
        Arch(scratch, 180.8f, 213.4f, 363.0f, 440f, 16.4f, new Rgba(0.925f, 0.855f, 0.600f), DoorFrame, new Rgba(0.918f, 0.839f, 0.573f));
        Arch(scratch, 185.2f, 209.0f, 369.0f, 440f, 12.0f, DoorLeafTop, DoorLeafMid, DoorLeafBot);
        // lit inner edges of the frame
        Arc(scratch, 197.1f, 381.0f, 11.9f, 1.5f, MathUtil.Pi * 0.62f, MathUtil.Pi * 1.63f, new Rgba(DoorFrameLit.R, DoorFrameLit.G, DoorFrameLit.B, 0.9f));
        Line(scratch, 186.1f, 381f, 186.1f, 432f, 1.4f, new Rgba(DoorFrameLit.R, DoorFrameLit.G, DoorFrameLit.B, 0.85f));
        Line(scratch, 208.1f, 381f, 208.1f, 432f, 1.3f, new Rgba(DoorFrameLit.R, DoorFrameLit.G, DoorFrameLit.B, 0.75f));
        // soft shade at the top inside the arch
        cEll(scratch, 197.1f, 371.5f, 10.5f, 3.2f, new Rgba(0.42f, 0.28f, 0.14f, 0.30f));
        // knob
        Circ(scratch, 198.8f, 399.8f, 3.4f, new Rgba(0.42f, 0.30f, 0.14f));
        Circ(scratch, 198.8f, 399.8f, 2.5f, new Rgba(0.95f, 0.84f, 0.52f));
        Circ(scratch, 198.2f, 399.1f, 0.9f, new Rgba(1f, 0.96f, 0.78f, 0.9f));

        // shower head: tilted fan / bell
        {
            Vec2[] fan =
            {
                V(141.8f, 354.2f), V(131.0f, 364.4f), V(129.4f, 368.2f), V(132.6f, 370.3f),
                V(138.6f, 369.8f), V(144.4f, 366.6f), V(147.9f, 361.4f)
            };
            Vec2[] fanIn =
            {
                V(141.9f, 356.8f), V(133.2f, 364.6f), V(132.0f, 367.2f), V(134.4f, 368.6f),
                V(138.8f, 368.2f), V(143.4f, 365.6f), V(146.0f, 361.4f)
            };
            scratch.FillPolygon(fan, new Rgba(0.102f, 0.216f, 0.278f));
            scratch.FillPolygon(fanIn, new Rgba(0.333f, 0.478f, 0.612f));
            // lit band near the mouth
            PipeLine(scratch, new Rgba(0.573f, 0.714f, 0.812f, 0.85f), 1.3f, 133.4f, 365.8f, 133.0f, 367.6f);
            // nozzle dots
            Circ(scratch, 135.4f, 366.4f, 0.85f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
            Circ(scratch, 137.8f, 365.9f, 0.85f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
            Circ(scratch, 140.4f, 365.0f, 0.85f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
            Circ(scratch, 135.6f, 368.0f, 0.8f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
            Circ(scratch, 138.4f, 367.6f, 0.8f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
            Circ(scratch, 141.4f, 366.8f, 0.8f, new Rgba(0.13f, 0.24f, 0.34f, 0.9f));
        }

        // ---- tub base: silhouette, cream body, pale cavity ----
        Poly(scratch, TubInk,
            107.6f, 414.0f, 107.4f, 421.6f, 109.4f, 429.4f, 114.2f, 436.2f, 121.8f, 441.9f, 132.4f, 445.7f, 146.0f, 447.6f, 163.0f, 448.0f,
            180.0f, 447.3f, 194.0f, 444.4f, 203.6f, 439.5f, 210.0f, 432.0f, 213.4f, 423.2f, 213.0f, 414.0f, 204.0f, 406.5f, 111.0f, 406.5f);
        Poly(scratch, TubCream,
            109.6f, 414.0f, 109.4f, 421.3f, 111.2f, 428.4f, 115.8f, 434.8f, 123.2f, 440.2f, 133.4f, 443.8f, 146.5f, 445.5f, 163.0f, 445.9f,
            179.5f, 445.2f, 193.0f, 442.5f, 202.4f, 437.8f, 207.8f, 430.9f, 210.9f, 422.7f, 210.6f, 414.5f, 203.0f, 409.5f, 112.0f, 409.5f);
        Poly(scratch, TubCav,
            116.6f, 410.5f, 116.2f, 424.2f, 120.6f, 431.6f, 129.6f, 436.8f, 143.2f, 439.0f, 164.0f, 439.4f, 185.0f, 438.6f,
            195.4f, 435.4f, 202.2f, 428.4f, 205.6f, 419.8f, 204.2f, 410.5f);
        cEll(scratch, 121.5f, 424.5f, 4.2f, 10.2f, new Rgba(0.76f, 0.78f, 0.64f, 0.42f));
        cEll(scratch, 199.4f, 422.5f, 4.4f, 8.6f, new Rgba(0.76f, 0.78f, 0.64f, 0.38f));
        cEll(scratch, 161.0f, 436.8f, 30f, 3.2f, new Rgba(0.42f, 0.44f, 0.22f, 0.30f));

        // ---- bath water inside the tub: level rises with fill01, surface wobbles ----
        float wl = MathUtil.Clamp01(fill01);
        float bathK = MathUtil.Clamp01(bath);
        if (wl > 0.02f)
        {
            float bowlBot = 441.0f;
            float bowlTop = 438.6f - 26.0f * wl;                 // rises from the tub floor to near the rim
            float wob = MathUtil.Sin(t * 3.1f) * (0.9f + 1.4f * bathK);
            float wy = bowlTop + wob;
            float midY = (wy + bowlBot) * 0.5f;
            float ryW = MathUtil.Max(1.4f, (bowlBot - wy) * 0.5f);
            cEll2(scratch, 161.0f, midY, 44.0f, ryW, new Rgba(0.46f, 0.86f, 1f, 0.62f), new Rgba(0.08f, 0.52f, 0.86f, 0.80f));
            // bright surface line + drifting highlight
            cEll(scratch, 161.0f, wy, 43.0f, 1.9f + 0.8f * bathK, new Rgba(0.85f, 0.98f, 1f, 0.90f));
            float hl = MathUtil.Sin(t * 1.6f) * 12f;
            cEll(scratch, 158.0f + hl, wy + 0.9f, 11.0f, 1.1f, new Rgba(1f, 1f, 1f, 0.65f));
            // ripples while water is pouring in
            if (bathK > 0.05f)
            {
                for (int i = 0; i < 3; i++)
                {
                    float ph = t * 2.6f + i * 0.9f;
                    float fr = ph - (float)Math.Floor(ph);
                    float rx = 4f + fr * 26f;
                    Arc(scratch, 167.0f + i * 6f - 6f, wy + 1.0f, rx, 1.3f, 0.15f, MathUtil.Pi - 0.15f, new Rgba(0.86f, 0.99f, 1f, (1f - fr) * 0.7f * bathK));
                }
                // splash droplets above the surface
                for (int i = 0; i < 7; i++)
                {
                    float ph = t * 3.4f + i * 0.37f;
                    float fr = ph - (float)Math.Floor(ph);
                    float dx = 161f + (Noise.Hash(i, 3, 47) - 0.5f) * 34f + MathUtil.Sin(ph * 9f) * 2.5f;
                    float dy = wy - MathUtil.Sin(fr * MathUtil.Pi) * (8f + 6f * Noise.Hash(i, 5, 47));
                    cEll(scratch, dx, dy, 1.0f + 0.5f * (1f - fr), 1.5f + 0.8f * (1f - fr), new Rgba(0.78f, 0.97f, 1f, (1f - fr) * 0.85f * bathK));
                }
            }
        }
        // ---- shower: drops falling from the shower head into the tub (always, faster when filling) ----
        {
            int drops = 4 + (bathK > 0.05f ? 3 : 0);
            for (int i = 0; i < drops; i++)
            {
                float ph = t * (1.15f + 0.9f * bathK) + i * 0.31f;
                float fr = ph - (float)Math.Floor(ph);
                float sx = 134.4f + i * 2.2f + fr * (5.5f + i * 0.5f);
                float sy = 369.6f + fr * fr * (30f - 8f * wl) + fr * 22f;
                if (sy > 436f) continue;
                cEll(scratch, sx, sy, 0.9f, 1.9f + fr * 1.5f, new Rgba(0.72f, 0.94f, 1f, 0.62f * (1f - fr * 0.45f)));
            }
        }

        // ---- crocodile ----
        DrawCroc(scratch, t, joy, sad);

        // ---- water veil in front of the crocodile's belly so he reads as sitting IN the bath ----
        if (wl > 0.05f)
        {
            float bowlBot2 = 441.0f;
            float bowlTop2 = 438.6f - 26.0f * wl;
            float wob2 = MathUtil.Sin(t * 3.1f + 0.8f) * (0.9f + 1.4f * bathK);
            float wy2 = bowlTop2 + wob2;
            float midY2 = (wy2 + bowlBot2) * 0.5f;
            float ryW2 = MathUtil.Max(1.4f, (bowlBot2 - wy2) * 0.5f);
            cEll(scratch, 161.0f, midY2, 44.0f, ryW2, new Rgba(0.42f, 0.86f, 1f, 0.30f));
            cEll(scratch, 161.0f, wy2, 42.5f, 1.6f, new Rgba(0.88f, 0.99f, 1f, 0.75f));
        }

        // ---- tub front rim, scrolls and rust brackets ----
        // dark inner contour of the tub bottom (behind the crocodile)
        PipeLine(scratch, new Rgba(0.42f, 0.28f, 0.12f, 0.9f), 2.5f, 123.4f, 431.6f, 132.4f, 436.8f, 146.0f, 439.0f, 164.0f, 439.4f, 185.0f, 438.7f, 196.4f, 434.6f, 203.6f, 428.4f);
        PipeLine(scratch, TubLine, 1.5f, 124.4f, 432.2f, 132.6f, 437.2f, 146.0f, 439.4f, 164.0f, 439.8f, 185.0f, 439.1f, 196.6f, 435.2f, 204.0f, 428.8f);
        // front band: ink, cream, lit core
        float[] rim = { 111.8f, 421.0f, 112.6f, 428.2f, 117.4f, 435.8f, 125.4f, 441.8f, 137.0f, 445.4f, 152.0f, 446.8f, 168.0f, 446.6f, 182.0f, 445.0f, 193.0f, 441.6f, 201.4f, 436.4f, 207.2f, 429.6f, 210.0f, 421.6f };
        PipeLine(scratch, TubInk, 8.4f, rim);
        PipeLine(scratch, TubCream, 5.8f, rim);
        PipeLine(scratch, new Rgba(0.964f, 0.945f, 0.749f), 1.7f, 112.6f, 420.6f, 113.4f, 427.8f, 118.2f, 435.0f, 126.0f, 440.8f, 137.2f, 444.2f, 152.0f, 445.6f, 168.0f, 445.4f, 182.0f, 443.8f, 192.4f, 440.6f, 200.4f, 435.6f, 206.0f, 429.0f, 208.8f, 421.6f);
        // scroll ends
        Scroll(scratch, 111.6f, 412.0f, 9.0f, 1f);
        Scroll(scratch, 203.2f, 410.6f, 9.0f, -1f);
        // rust brackets under the scrolls
        PipeLine(scratch, RustL, 4.6f, 112.8f, 431.0f, 115.6f, 438.6f, 121.6f, 443.6f, 128.4f, 446.2f);
        PipeLine(scratch, RustD, 1.2f, 111.6f, 430.6f, 114.6f, 439.0f, 121.0f, 444.4f);
        PipeLine(scratch, RustR, 4.8f, 210.4f, 421.8f, 208.6f, 428.8f, 204.8f, 434.4f, 199.0f, 438.6f);
        PipeLine(scratch, RustD, 1.2f, 211.6f, 422.2f, 209.6f, 429.6f, 205.6f, 435.6f, 199.6f, 440.2f);

        // ================= main canvas: ring, lip, composite =================
        ox = cx; oy = cy;
        // navy silhouette, dark ring base (the soft halo is a very subtle wide glow, not a ring)
        Circ(c, Cx, Cy, OuterR + 4.0f, new Rgba(Halo.R, Halo.G, Halo.B, 0.16f));
        Circ(c, Cx, Cy, OuterR + 1.6f, new Rgba(Halo.R, Halo.G, Halo.B, 0.28f));
        Circ(c, Cx, Cy, OuterR, OutlineNavy);
        Circ(c, Cx, Cy, BrickOuter + 0.4f, RingDark);
        // dark inner lip between the wall and the bricks
        Circ(c, Cx, Cy, BrickInner + 0.3f, LipDark);

        // composite the clipped interior (radius WallR)
        float lim = WallR * k;
        float limIn = lim - 0.6f;
        int half = (int)Math.Ceiling(lim) + 1;
        int ccx = (int)Math.Round(cx), ccy = (int)Math.Round(cy);
        float fx = cx - ccx, fy = cy - ccy;
        for (int dy = -half; dy <= half; dy++)
        {
            int ty = ccy + dy;
            if (ty < 0 || ty >= c.H) continue;
            int sy = (int)(dy + S * 0.5f - (int)(S * 0.5f) + (S / 2));
            sy = dy + S / 2;
            if (sy < 0 || sy >= S) continue;
            for (int dx = -half; dx <= half; dx++)
            {
                int tx = ccx + dx;
                if (tx < 0 || tx >= c.W) continue;
                float ddx = dx - fx, ddy = dy - fy;
                float rr = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                if (rr > lim + 0.4f) continue;
                int sx = dx + S / 2;
                if (sx < 0 || sx >= S) continue;
                int si = (sy * S + sx) * 4;
                byte a = scratch.Px[si + 3];
                if (a == 0) continue;
                float cov = MathUtil.Clamp01(limIn + 1.0f - rr) * (a * (1f / 255f));
                if (cov <= 0f) continue;
                c.Blend(tx, ty, new Rgba(scratch.Px[si] * (1f / 255f), scratch.Px[si + 1] * (1f / 255f), scratch.Px[si + 2] * (1f / 255f)), cov);
            }
        }

        // ---- bricks: radial teal stones sitting inside the navy ring with dark gaps ----
        Rgba[] tones =
        {
            new Rgba(0.075f, 0.490f, 0.470f),   // teal
            new Rgba(0.110f, 0.600f, 0.540f),   // greener
            new Rgba(0.060f, 0.420f, 0.410f),   // dark
            new Rgba(0.045f, 0.520f, 0.580f),   // blue-teal
            new Rgba(0.090f, 0.540f, 0.470f),
            new Rgba(0.070f, 0.500f, 0.540f),
        };
        int n = 14;
        float midR = (BrickInner + BrickOuter) * 0.5f;             // 60.5
        float halfT = (BrickOuter - BrickInner) * 0.5f - 1.7f;     // radial half-size (clear gap)
        float halfW = (float)(Math.PI * midR / n) - 1.35f;         // tangential half-size
        for (int i = 0; i < n; i++)
        {
            float th = -MathUtil.Pi * 0.5f + (i + 0.5f) * (MathUtil.Pi * 2f / n) + 0.16f;
            float bx = Cx + MathUtil.Cos(th) * midR, by = Cy + MathUtil.Sin(th) * midR;
            float tangent = th + MathUtil.Pi * 0.5f;
            float hv = Noise.Hash(i, 7, 911);
            Rgba tone = tones[(int)(hv * tones.Length) % tones.Length];
            // stone body (rounded rectangle in the ring's local frame)
            RR(c, bx, by, halfW, halfT, 2.4f, tangent, tone);
            // lit outer shoulder (thin pale line near the outer radius)
            float lr = midR + halfT - 1.25f;
            RR(c, Cx + MathUtil.Cos(th) * lr, Cy + MathUtil.Sin(th) * lr, halfW - 1.9f, 0.95f, 0.9f, tangent, new Rgba(0.66f, 0.94f, 0.86f, 0.34f));
            // darkest inner foot
            float dr = midR - halfT + 1.35f;
            RR(c, Cx + MathUtil.Cos(th) * dr, Cy + MathUtil.Sin(th) * dr, halfW - 1.9f, 1.15f, 0.9f, tangent, new Rgba(0.008f, 0.118f, 0.133f, 0.42f));
            // soft mid highlight
            float mr = midR + halfT * 0.20f;
            RR(c, Cx + MathUtil.Cos(th) * mr, Cy + MathUtil.Sin(th) * mr, halfW - 2.4f, halfT * 0.42f, 1.3f, tangent, new Rgba(0.32f, 0.76f, 0.70f, 0.16f));
        }
        // re-assert the outline ring under the bricks (thin navy rim at the silhouette)
        Arc(c, Cx, Cy, OuterR - 0.8f, 1.3f, 0f, MathUtil.Pi * 2f, OutlineNavy);

        // tiny victory sparkles when the bath is full
        if (fill01 > 0.985f && joy > 0.05f)
        {
            for (int i = 0; i < 4; i++)
            {
                float tw = 0.5f + 0.5f * MathUtil.Sin(t * 4.2f + i * 1.7f);
                if (tw < 0.35f) continue;
                float sx = 133f + i * 16f, sy = 419f - (i % 2) * 7f;
                Art.DrawSparkle(c, X(sx), Y(sy), 3.4f * k * tw, new Rgba(1f, 1f, 0.9f, 0.8f * (tw - 0.35f) / 0.65f));
            }
        }
    }

    static void c2(Canvas c, Rgba top, Rgba mid, Rgba low)
    {
        // wall disc with a vertical gradient (top colour at the top of the porthole)
        int x0 = (int)(X(Cx) - (WallR + 1f) * k), x1 = (int)(X(Cx) + (WallR + 1f) * k);
        int y0 = (int)(Y(Cy) - (WallR + 1f) * k), y1 = (int)(Y(Cy) + (WallR + 1f) * k);
        float yy0 = Y(Cy - WallR), yy1 = Y(Cy + WallR);
        float cxv = X(Cx), cyv = Y(Cy);
        for (int y = y0; y <= y1; y++)
        {
            float t = MathUtil.Clamp01((y + 0.5f - yy0) / (yy1 - yy0));
            Rgba col = t < 0.55f ? Rgba.Lerp(top, mid, t / 0.55f) : Rgba.Lerp(mid, low, (t - 0.55f) / 0.45f);
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cxv, dy = y + 0.5f - cyv;
                float d = (float)Math.Sqrt(dx * dx + dy * dy) - WallR * k;
                float cov = MathUtil.Clamp01(0.5f - d);
                if (cov > 0f) c.Blend(x, y, col, cov);
            }
        }
    }
    static void cEll(Canvas c, float x, float y, float rx, float ry, Rgba col) { c.FillEllipse(X(x), Y(y), rx * k, ry * k, col); }
    static void cEll2(Canvas c, float x, float y, float rx, float ry, Rgba top, Rgba bot) { c.FillEllipseGradient(X(x), Y(y), rx * k, ry * k, top, bot); }
    static Vec2 V(float x, float y) { return new Vec2(X(x), Y(y)); }

    static void Scroll(Canvas c, float x, float y, float r, float dir)
    {
        Circ(c, x, y, r, TubInk);
        Circ(c, x, y, r - 1.8f, new Rgba(0.906f, 0.875f, 0.596f));
        c.FillEllipse(X(x - r * 0.22f), Y(y - r * 0.26f), r * 0.44f * k, r * 0.36f * k, new Rgba(1f, 0.98f, 0.82f, 0.55f));
        float a0 = dir > 0 ? 0.25f : MathUtil.Pi - 0.25f;
        float a1 = a0 + dir * 4.5f;
        Arc(c, x, y, r * 0.46f, 1.7f, Math.Min(a0, a1), Math.Max(a0, a1), new Rgba(TubLine.R, TubLine.G, TubLine.B, 0.92f));
        Circ(c, x + dir * r * 0.12f, y + 0.2f, 1.4f, new Rgba(0.906f, 0.875f, 0.596f));
    }

    // ------------------------------------------------------------------
    //  Crocodile: baked sprite frames (CrocSprites) with a procedural
    //  fallback when Assets/Resources/Sprites/croc.bytes is not loaded.
    //  Frames: idle0/idle1 (breathing), blink, happy0/happy1 (laugh/cheer),
    //  sad0/sad1 (droop/tear).  All frames face LEFT and share one anchor
    //  (feet baseline centre) so the character stays put between frames.
    // ------------------------------------------------------------------
    static void DrawCroc(Canvas c, float t, float joy, float sad)
    {
        if (!CrocSprites.Ready) { DrawCrocProcedural(c, t, joy, sad); return; }

        int frame;
        float bob;
        if (joy > 0.05f)
        {
            // happy: laugh <-> cheer, quick two-frame dance with a little hop
            float ph = t * 4.4f;
            frame = (((int)ph) & 1) == 0 ? CrocSprites.Happy0 : CrocSprites.Happy1;
            bob = -MathUtil.Abs(MathUtil.Sin(t * 7.5f)) * 1.1f * joy;
        }
        else if (sad > 0.05f)
        {
            // sad: droop, then a tear rolls down and the cycle repeats
            float ph = t * 0.5f;
            float fr = ph - (float)Math.Floor(ph);
            frame = fr > 0.58f ? CrocSprites.Sad1 : CrocSprites.Sad0;
            bob = sad * 0.6f;
        }
        else
        {
            // idle: slow breathing between two poses + an occasional blink
            float br = MathUtil.Sin(t * 1.9f);
            frame = br > 0f ? CrocSprites.Idle1 : CrocSprites.Idle0;
            float bl = t - (float)Math.Floor(t / 3.6f) * 3.6f;
            if (bl < 0.14f) frame = CrocSprites.Blink;
            bob = MathUtil.Sin(t * 2.2f) * 0.25f;
        }

        // design-space anchor: frame pixel (Fx, Fy) lands on design (Ax, Ay);
        // frame px -> design px factor Ds keeps the sprite the same size as the trace
        // (the original pose: hunched, snout down-left, hand reaching the tap at x~121).
        const float Ax = 160.5f, Ay = 434.5f;     // feet baseline centre (design px)
        const float Fx = 100.0f, Fy = 160.0f;     // same point inside the sprite cell (183x169)
        const float Ds = 0.4067f;                 // design px per sprite px
        float sc = Ds * k;                        // canvas px per sprite px
        float dx = X(Ax) - Fx * sc;
        float dy = Y(Ay + bob) - Fy * sc;
        CrocSprites.Draw(c, frame, dx, dy, sc);
    }

    // ------------------------------------------------------------------
    //  Crocodile (traced on the 2 px grid of the reference, faces LEFT) —
    //  fallback used only when the baked sprite atlas is missing.
    // ------------------------------------------------------------------
    static void DrawCrocProcedural(Canvas c, float t, float joy, float sad)
    {
        float breathe = MathUtil.Sin(t * 2.2f) * 0.28f;      // gentle idle motion (design px)
        float bob = joy > 0.05f ? -MathUtil.Abs(MathUtil.Sin(t * 7.5f)) * 0.8f * joy : 0f;
        float dy = breathe + bob + sad * 0.6f;

        // ---------- tail: thick S behind the body, tip curls up to the right scroll ----------
        float[] tailMid = { 167.5f, 430.6f + dy, 176.0f, 431.8f + dy, 184.0f, 432.6f + dy, 190.6f, 430.0f + dy, 194.2f, 424.6f + dy, 195.2f, 418.4f + dy, 193.4f, 413.2f + dy, 189.6f, 409.8f + dy };
        // outline: variable thickness via overlapping circles
        for (int pass = 0; pass < 2; pass++)
        {
            Rgba col = pass == 0 ? CrocInk : CrocBase;
            float extra = pass == 0 ? 2.9f : 0f;
            for (int i = 0; i + 3 < tailMid.Length; i += 2)
            {
                float sx = tailMid[i], sy = tailMid[i + 1], ex = tailMid[i + 2], ey = tailMid[i + 3];
                float w0 = 8.0f - i * 0.42f + extra;
                Line(c, sx, sy, ex, ey, w0, col);
                Circ(c, sx, sy, w0 * 0.5f, col);
            }
            Circ(c, tailMid[tailMid.Length - 2], tailMid[tailMid.Length - 1], (8.0f - 14 * 0.42f + extra) * 0.5f, col);
        }
        // lit upper side of the tail and the belly-side shade
        PipeLine(c, CrocLight, 1.5f, 168.0f, 427.6f + dy, 176.0f, 428.8f + dy, 184.0f, 429.6f + dy, 189.6f, 427.4f + dy, 192.6f, 423.0f + dy, 193.4f, 417.8f + dy, 191.6f, 413.2f + dy);
        PipeLine(c, new Rgba(CrocShade.R, CrocShade.G, CrocShade.B, 0.85f), 1.5f, 170.0f, 433.6f + dy, 178.0f, 434.6f + dy, 185.4f, 435.0f + dy, 191.4f, 432.4f + dy, 195.6f, 426.6f + dy, 197.2f, 419.4f + dy, 195.6f, 413.2f + dy);
        // violet ridge bumps on the outer edge of the tail
        Poly(c, CrocSpike, 194.2f, 423.4f + dy, 199.6f, 421.6f + dy, 196.6f, 426.2f + dy);
        Poly(c, CrocSpike, 195.8f, 417.6f + dy, 200.8f, 415.4f + dy, 198.0f, 420.6f + dy);
        Poly(c, CrocSpike, 193.8f, 412.4f + dy, 198.6f, 408.8f + dy, 196.2f, 414.4f + dy);
        Poly(c, CrocSpike, 188.8f, 408.0f + dy, 191.8f, 404.2f + dy, 191.6f, 409.6f + dy);

        // ---------- body ----------
        Ell(c, 161.6f, 417.6f + dy, 13.4f, 19.4f, -0.05f, CrocInk);
        Ell(c, 161.6f, 417.6f + dy, 11.7f, 17.5f, -0.05f, CrocBase);
        // back (right) side shaded, deepest at the lower right
        Ell(c, 168.4f, 421.6f + dy, 7.0f, 13.4f, -0.05f, new Rgba(CrocShade.R, CrocShade.G, CrocShade.B, 0.85f));
        Ell(c, 170.8f, 424.4f + dy, 4.6f, 10.6f, -0.05f, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.50f));
        // back ridge lines
        PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.70f), 1.35f, 156.6f, 400.6f + dy, 164.6f, 401.8f + dy, 171.6f, 409.0f + dy, 174.6f, 420.6f + dy);
        PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.42f), 1.15f, 159.8f, 406.0f + dy, 166.6f, 409.6f + dy, 169.6f, 419.8f + dy);
        // belly (pale, facing left/front) with soft horizontal fold stripes
        Ell(c, 153.8f, 420.8f + dy, 7.4f, 14.2f, -0.04f, CrocLight);
        Ell(c, 152.2f, 410.4f + dy, 5.6f, 5.0f, -0.04f, new Rgba(0.831f, 0.945f, 0.443f, 0.80f));
        for (int i = 0; i < 4; i++)
        {
            float sy = 414.6f + i * 5.1f + dy;
            PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.60f), 1.2f, 147.4f, sy + 0.9f, 152.4f, sy, 157.8f, sy - 1.0f);
        }
        // round knee / haunch at the bottom left
        Ell(c, 150.4f, 430.6f + dy, 7.8f, 4.8f, -0.12f, CrocInk);
        Ell(c, 150.4f, 430.4f + dy, 6.2f, 3.4f, -0.12f, new Rgba(0.812f, 0.937f, 0.443f));

        // ---------- tap + arms ----------
        float ty2 = dy * 0.55f;
        // tap: pale head on top, darker sleeve below
        Circ(c, 133.6f, 402.0f, 3.2f, TapInk);
        Circ(c, 133.6f, 401.8f, 2.3f, new Rgba(0.545f, 0.647f, 0.784f));
        Circ(c, 132.9f, 401.0f, 1.0f, new Rgba(0.78f, 0.86f, 0.94f));
        Circ(c, 134.6f, 406.4f + ty2, 2.9f, TapInk);
        Circ(c, 134.6f, 406.4f + ty2, 2.0f, new Rgba(0.235f, 0.388f, 0.545f));
        Circ(c, 134.0f, 405.7f + ty2, 0.8f, TapHi);
        // far arm: from the chest to the tap top
        PipeLine(c, CrocInk, 5.8f, 150.6f, 402.4f + dy, 143.0f, 402.4f + dy, 137.6f, 401.6f + dy);
        PipeLine(c, new Rgba(CrocShade.R, CrocShade.G, CrocShade.B, 1f), 3.6f, 150.6f, 402.4f + dy, 143.0f, 402.4f + dy, 137.6f, 401.6f + dy);
        // near arm: shoulder -> elbow -> hand on the tap
        PipeLine(c, CrocInk, 6.6f, 155.0f, 406.6f + dy, 148.6f, 407.6f + dy, 142.6f, 408.4f + dy, 137.8f, 406.0f + dy);
        PipeLine(c, CrocBase, 4.4f, 155.0f, 406.6f + dy, 148.6f, 407.6f + dy, 142.6f, 408.4f + dy, 137.8f, 406.0f + dy);
        PipeLine(c, CrocLight, 1.5f, 154.0f, 405.2f + dy, 148.4f, 406.2f + dy, 142.8f, 407.0f + dy, 138.4f, 405.0f + dy);
        PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.70f), 1.15f, 149.6f, 404.4f + dy, 148.2f, 410.2f + dy);
        // fingers wrapping the tap
        Circ(c, 137.0f, 408.8f + dy * 0.6f, 2.3f, CrocInk);
        Circ(c, 137.0f, 408.8f + dy * 0.6f, 1.4f, CrocLight);
        Circ(c, 136.0f, 404.4f + ty2, 2.1f, CrocInk);
        Circ(c, 136.0f, 404.4f + ty2, 1.25f, CrocBase);

        // ---------- head: big skull, long snout angled down-left, grin, big eyes ----------
        float hy = dy * 1.12f;
        // neck: a thick tapered column from the body up into the skull
        Ell(c, 154.0f, 397.0f + hy, 10.6f, 9.0f, -0.55f, CrocInk);
        Ell(c, 154.0f, 397.0f + hy, 8.8f, 7.2f, -0.55f, CrocBase);
        Ell(c, 151.6f, 393.6f + hy, 6.6f, 5.4f, -0.55f, CrocInk);
        Ell(c, 151.6f, 393.6f + hy, 5.0f, 3.8f, -0.55f, CrocBase);
        // snout: tapered tube built from overlapping ellipses (wide base -> round tip)
        float snAx = 137.2f, snAy = 390.6f + hy;     // snout tip centre
        float snBx = 148.6f, snBy = 383.2f + hy;     // snout root
        for (int i = 0; i <= 5; i++)
        {
            float tt = i / 5f;
            float px2 = snAx + (snBx - snAx) * tt, py2 = snAy + (snBy - snAy) * tt;
            float rx = 3.5f + 2.9f * tt;
            Ell(c, px2, py2, rx, rx * 0.86f, 0.55f, CrocInk);
        }
        for (int i = 0; i <= 5; i++)
        {
            float tt = i / 5f;
            float px2 = snAx + (snBx - snAx) * tt, py2 = snAy + (snBy - snAy) * tt - 0.2f;
            float rx = 2.5f + 2.1f * tt;
            Ell(c, px2, py2, rx, rx * 0.80f, 0.55f, CrocBase);
        }
        // lit top of the snout
        PipeLine(c, new Rgba(CrocLight.R, CrocLight.G, CrocLight.B, 0.75f), 1.2f, 138.6f, 387.8f + hy, 142.0f, 384.6f + hy, 145.8f, 381.6f + hy);
        // nostril bump
        Circ(c, 135.6f, 391.6f + hy, 3.0f, CrocInk);
        Circ(c, 135.6f, 391.6f + hy, 2.1f, CrocBase);
        Circ(c, 135.1f, 392.3f + hy, 0.85f, new Rgba(0.13f, 0.22f, 0.05f));
        // lower jaw: pale wedge under the snout
        Ell(c, 138.4f, 394.4f + hy, 7.0f, 2.6f, -0.42f, CrocInk);
        Ell(c, 138.6f, 394.2f + hy, 5.9f, 1.9f, -0.42f, new Rgba(CrocLight.R, CrocLight.G, CrocLight.B, 0.98f));
        // grin line along the jaw, curling up into the cheek
        PipeLine(c, CrocInk, 1.3f, 133.4f, 393.8f + hy, 137.4f, 395.2f + hy, 142.4f, 394.8f + hy, 146.2f, 392.4f + hy, 148.6f, 389.4f + hy);
        // skull
        Ell(c, 148.2f, 381.6f + hy, 10.4f, 8.4f, -0.26f, CrocInk);
        Ell(c, 148.2f, 381.6f + hy, 8.8f, 6.8f, -0.26f, CrocBase);
        Ell(c, 149.8f, 378.0f + hy, 5.6f, 2.2f, -0.26f, new Rgba(CrocLight.R, CrocLight.G, CrocLight.B, 0.72f));
        // cheek folds
        PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.58f), 1.2f, 151.4f, 386.2f + hy, 154.6f, 388.4f + hy, 158.0f, 389.2f + hy);
        PipeLine(c, new Rgba(CrocDark.R, CrocDark.G, CrocDark.B, 0.44f), 1.1f, 150.4f, 380.6f + hy, 154.2f, 381.6f + hy, 157.4f, 380.6f + hy);

        // eyes: far (small, on the snout root) + near (big oval)
        Ell(c, 140.6f, 385.4f + hy, 2.4f, 3.0f, -0.18f, CrocInk);
        Ell(c, 140.6f, 385.2f + hy, 1.75f, 2.4f, -0.18f, White);
        Circ(c, 140.9f, 386.5f + hy, 1.05f, new Rgba(0.09f, 0.14f, 0.05f));
        Ell(c, 146.4f, 383.8f + hy, 4.7f, 3.1f, -0.24f, CrocInk);
        Ell(c, 146.4f, 383.6f + hy, 3.8f, 2.35f, -0.24f, White);
        Circ(c, 145.8f, 384.6f + hy, 1.7f, new Rgba(0.08f, 0.13f, 0.05f));
        Circ(c, 146.4f, 382.6f + hy, 0.78f, new Rgba(1f, 1f, 1f, 0.95f));
        Circ(c, 144.6f, 382.7f + hy, 0.88f, new Rgba(0.62f, 0.70f, 0.86f, 0.85f));

        // brow tuft (dark brown crest hovering over the eyes)
        PipeLine(c, CrocBrow, 2.8f, 141.6f, 373.6f + hy, 145.6f, 372.6f + hy, 149.8f, 373.8f + hy, 152.4f, 376.4f + hy);
        PipeLine(c, CrocBrow, 1.9f, 152.4f, 376.4f + hy, 153.8f, 379.6f + hy);
        Circ(c, 141.4f, 373.4f + hy, 1.6f, CrocBrow);
    }

    }

    /// <summary>The duck nest: one self-contained animated sprite — a rounded diamond cut into the
    /// dirt with dark teal water, pale swirling currents and a cream frame.  Water swirls drift with
    /// time, the frame breathes a little, a waiting nest drinks water (fill), a rescued nest glows
    /// calm, and a poisoned nest turns sickly violet.</summary>
    public static class NestArt
    {
        // palette traced from the 1-1 reference nest
        static readonly Rgba FrameLit = new Rgba(0.976f, 0.855f, 0.635f);     // #f9daa2 cream rim
        static readonly Rgba FrameLow = new Rgba(0.906f, 0.769f, 0.545f);     // #e7c48b lower cream
        static readonly Rgba Seam = new Rgba(0.42f, 0.25f, 0.13f);            // dark seam outside the rim
        static readonly Rgba WaterDeep = new Rgba(0.035f, 0.22f, 0.22f);
        static readonly Rgba WaterHi = new Rgba(0.545f, 0.99f, 0.87f);
        static readonly Rgba PoisonDeep = new Rgba(0.22f, 0.08f, 0.36f);
        static readonly Rgba PoisonHi = new Rgba(0.90f, 0.62f, 1f);

        static byte N(float v) { if (v <= 0f) return 0; if (v >= 1f) return 255; return (byte)(v * 255f + 0.5f); }

        /// <summary>Draws the nest centred at (cx, cy) — canvas px — with radius R = the pocket radius in px.
        /// state: 0 waiting, 1 rescued, 2 ruined.  fill 0..1 = water progress (waiting ducks).</summary>
        public static void Draw(Canvas c, float cx, float cy, float R, float t, int state, float fill)
        {
            if (R < 3f) return;
            // A thin dark seam + cream frame reach R; the water pool lives inside ~0.70 R
            // (ratios measured on the 1-1 reference nest: pool 0.70, rim 0.70..0.86, seam 0.86..1.0).
            float outer = R;
            int x0 = (int)Math.Floor(cx - outer - 1f), x1 = (int)Math.Ceiling(cx + outer + 1f);
            int y0 = (int)Math.Floor(cy - outer - 1f), y1 = (int)Math.Ceiling(cy + outer + 1f);
            if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0;
            if (x1 > c.W - 1) x1 = c.W - 1; if (y1 > c.H - 1) y1 = c.H - 1;
            const float PP = 1.35f, INV_P = 1f / 1.35f;
            float breathe = 1f + MathUtil.Sin(t * 1.8f) * 0.018f;
            bool poisoned = state == 2;
            float calm = state == 1 ? 1f : 0f;
            byte[] px = c.Px;
            int CW = c.W;
            // dark seam ring + cream frame + water, painted only inside the rounded diamond
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f - cy);
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx);
                    float ax = Math.Abs(dx) / (R * breathe), ay = Math.Abs(dy) / (R * breathe);
                    float m = (float)Math.Pow(Math.Pow(ax, PP) + Math.Pow(ay, PP), INV_P);   // 1 at nest outer edge
                    if (m > 1.0f) continue;
                    int o = (y * CW + x) * 4;
                    if (m > 0.86f)
                    {
                        // dark seam hugging the frame outside (soft outer edge)
                        float k = MathUtil.Clamp01((m - 0.86f) / 0.14f);
                        c.Blend(x, y, Seam, 0.62f * k);
                        continue;
                    }
                    if (m > 0.70f)
                    {
                        // cream frame (deeper towards the bottom)
                        float k = MathUtil.Clamp01((m - 0.70f) / 0.16f);
                        float vert = MathUtil.Clamp01(dy / R * 0.5f + 0.5f);
                        float rr = FrameLit.R + (FrameLow.R - FrameLit.R) * (k * 0.5f + 0.5f * vert);
                        float gg = FrameLit.G + (FrameLow.G - FrameLit.G) * (k * 0.5f + 0.5f * vert);
                        float bb = FrameLit.B + (FrameLow.B - FrameLit.B) * (k * 0.5f + 0.5f * vert);
                        float kk = MathUtil.Clamp01((m - 0.86f) < 0.03f ? (0.86f - m) / 0.03f : 1f);
                        c.Blend(x, y, new Rgba(rr, gg, bb, 1f), kk);
                        continue;
                    }
                    // dark teal water with drifting pale swirls (phases animate with t)
                    float px01 = x + 0.5f, py01 = y + 0.5f;
                    float n = Noise.Fbm(px01 * 0.055f + t * 0.20f, py01 * 0.055f - t * 0.12f, 131, 2);
                    float swirl = Noise.Value(px01 * 0.095f + n * 4.2f - t * 0.35f, py01 * 0.095f + n * 1.5f + t * 0.22f, 139);
                    float sw2 = Noise.Value(px01 * 0.050f - swirl * 2.6f + t * 0.18f, py01 * 0.050f + 3.1f - t * 0.10f, 149);
                    float v = swirl * 0.55f + sw2 * 0.45f;
                    v = v * (0.80f + 0.20f * calm);                    // calmer swirls when the duck is rescued
                    if (poisoned) v *= 0.75f;
                    Rgba deep = poisoned ? PoisonDeep : WaterDeep;
                    Rgba hi = poisoned ? PoisonHi : WaterHi;
                    float rim = MathUtil.Clamp01((m - 0.56f) / 0.14f);
                    float edge = 1f - rim * 0.45f;
                    float rr2 = (deep.R + (hi.R - deep.R) * v * v) * edge;
                    float gg2 = (deep.G + (hi.G - deep.G) * v * v) * edge;
                    float bb2 = (deep.B + (hi.B - deep.B) * v * v) * edge;
                    // rescued nests get a gentle bright inner ring
                    if (calm > 0f)
                    {
                        float ring = MathUtil.Clamp01(1f - Math.Abs(m - 0.60f) / 0.09f) * (0.30f + 0.12f * MathUtil.Sin(t * 3f));
                        rr2 += (0.80f - rr2) * ring; gg2 += (1f - gg2) * ring; bb2 += (1f - bb2) * ring;
                    }
                    // waiting nest: a rising water level line inside the pool (fill 0..1)
                    if (state == 0 && fill > 0.02f && fill < 0.98f)
                    {
                        float lvlY = cy + R * 0.70f - fill * R * 1.40f;
                        float wob = MathUtil.Sin(px01 * 0.22f + t * 3.2f) * 1.6f;
                        if (y + 0.5f > lvlY + wob)
                        {
                            rr2 += (0.30f - rr2) * 0.28f; gg2 += (0.88f - gg2) * 0.24f; bb2 += (1f - bb2) * 0.22f;
                        }
                        float lineK = MathUtil.Clamp01(1f - Math.Abs(y + 0.5f - (lvlY + wob)) / 1.7f);
                        rr2 += (0.86f - rr2) * lineK * 0.85f; gg2 += (0.99f - gg2) * lineK * 0.85f; bb2 += (1f - bb2) * lineK * 0.85f;
                    }
                    // soft anti-aliased inner edge where water meets the frame
                    float inK = MathUtil.Clamp01((0.70f - m) / 0.045f);
                    c.Blend(x, y, new Rgba(rr2, gg2, bb2, 1f), inK);
                }
            }
        }
    }
}

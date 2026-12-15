// Ui.cs - reusable UI drawing widgets: icons, glossy 3D buttons, panels, stars, droplets and
// small helper shapes shared by the menu, level select, HUD and the level editor.
using System;

namespace Swompi.Core
{
    public enum IconId
    {
        None = 0, Play, Star, Clock, Lock, Back, Restart, SoundOn, SoundOff, Duck, Gear, Droplet, Check, Pause, Cross, Heart, MenuList
    }

    public struct UiButton
    {
        public float X, Y, W, H;
        public int Id;
        public int Param;
        public ButtonStyle Style;
        public string Label;
        public IconId Icon;
        public bool Enabled;
        public float LabelScale;
    }

    public static class Ui
    {
        public static Rgba A(Rgba c, float a) { return new Rgba(c.R, c.G, c.B, a); }
        public static Rgba Mul(Rgba c, float k) { return new Rgba(c.R * k, c.G * k, c.B * k, c.A); }
        public static Rgba Lighten(Rgba c, float t) { return new Rgba(c.R + (1f - c.R) * t, c.G + (1f - c.G) * t, c.B + (1f - c.B) * t, c.A); }
        public static Rgba Darken(Rgba c, float t) { return new Rgba(c.R * (1f - t), c.G * (1f - t), c.B * (1f - t), c.A); }

        public static void StyleColors(ButtonStyle style, out Rgba top, out Rgba bottom, out Rgba lip, out Rgba text)
        {
            switch (style)
            {
                case ButtonStyle.Green: top = Ui.Lighten(Theme.BtnGreen, 0.22f); bottom = Theme.BtnGreen; lip = Theme.BtnGreenDark; text = Theme.TextLight; break;
                case ButtonStyle.Blue: top = Ui.Lighten(Theme.BtnBlue, 0.22f); bottom = Theme.BtnBlue; lip = Theme.BtnBlueDark; text = Theme.TextLight; break;
                case ButtonStyle.Red: top = Ui.Lighten(Theme.BtnRed, 0.22f); bottom = Theme.BtnRed; lip = Theme.BtnRedDark; text = Theme.TextLight; break;
                case ButtonStyle.Yellow: top = Ui.Lighten(Theme.BtnYellow, 0.3f); bottom = Theme.BtnYellow; lip = Theme.BtnYellowDark; text = Theme.TextDark; break;
                case ButtonStyle.Cyan: top = Ui.Lighten(Theme.BtnCyan, 0.42f); bottom = Theme.BtnCyan; lip = Theme.BtnCyanDark; text = Theme.TextLight; break;
                case ButtonStyle.Grey: top = Ui.Lighten(Theme.BtnGrey, 0.2f); bottom = Theme.BtnGrey; lip = Theme.BtnGreyDark; text = Theme.TextLight; break;
                default: top = new Rgba(0.22f, 0.32f, 0.4f); bottom = new Rgba(0.14f, 0.22f, 0.29f); lip = new Rgba(0.07f, 0.12f, 0.16f); text = Theme.TextLight; break;
            }
        }

        /// <summary>Rounded button with a 3D lip. press01 shifts it down and removes the lip.</summary>
        public static void DrawButton(Canvas c, UiButton b, float hover, float press, float time, float alpha = 1f)
        {
            Rgba top, bottom, lip, textC;
            StyleColors(b.Style, out top, out bottom, out lip, out textC);
            if (!b.Enabled)
            {
                top = new Rgba(0.55f, 0.6f, 0.64f); bottom = new Rgba(0.45f, 0.5f, 0.54f); lip = new Rgba(0.32f, 0.36f, 0.4f); textC = new Rgba(0.85f, 0.88f, 0.9f);
            }
            float lipH = b.H * 0.11f;
            float cx = b.X + b.W * 0.5f;
            float cy = b.Y + b.H * 0.5f;
            float lift = hover * 2f - press * (lipH + 1f);
            float hw = b.W * 0.5f, hh = b.H * 0.5f - lipH * 0.5f;
            float rad = MathUtil.Min(hh, 18f);
            cy -= lipH * 0.5f;
            float a = alpha;
            // shadow
            c.FillRoundedRect(cx, cy + lipH * 0.9f + 4f, hw, hh, rad, new Rgba(0f, 0f, 0f, 0.28f * a));
            // lip
            if (press < 0.95f)
                c.FillRoundedRect(cx, cy + lipH * (1f - press) + lift, hw, hh, rad, A(lip, a));
            // outline
            Rgba outline = b.Enabled ? Theme.BtnOutline : new Rgba(0.2f, 0.24f, 0.28f);
            c.FillRoundedRect(cx, cy + lift, hw + 2.5f, hh + 2.5f, rad + 2.5f, A(outline, a));
            // face
            if (hover > 0.01f && b.Enabled)
            {
                top = Lighten(top, 0.12f * hover);
                bottom = Lighten(bottom, 0.08f * hover);
            }
            c.FillRoundedRectGradient(cx, cy + lift, hw, hh, rad, A(top, a), A(bottom, a));
            // gloss
            c.FillRoundedRect(cx, cy + lift - hh * 0.42f, hw - 8f, hh * 0.34f, rad * 0.6f, new Rgba(1f, 1f, 1f, 0.22f * a));
            // label + icon
            float scale = b.LabelScale > 0f ? b.LabelScale : MathUtil.Clamp(b.H / 95f, 0.46f, 0.82f);
            FontFace f = Fonts.Bold;
            string label = b.Label ?? "";
            int tw = textC.A > 0 ? f.MeasureWidth(label, scale) : 0;
            float iconS = hh * 1.05f;
            bool hasIcon = b.Icon != IconId.None;
            float gap = (hasIcon && tw > 0) ? iconS * 0.45f : 0f;
            float total = tw + (hasIcon ? iconS + gap : 0f);
            float startX = cx - total * 0.5f;
            float ty = cy + lift - f.LineHeight * scale * 0.5f + 1f;
            if (hasIcon)
            {
                DrawIcon(c, b.Icon, startX + iconS * 0.5f, cy + lift - 1f, iconS, textC, time, a);
                startX += iconS + gap;
            }
            if (tw > 0)
            {
                TextDraw.Draw(c, f, label, startX, ty, A(textC, a), scale, TextAlign.Left, 0.28f * a, 1.6f);
            }
        }

        public static void DrawIconButton(Canvas c, float cx, float cy, float r, IconId icon, float hover, float press, float time, float alpha = 1f)
        {
            float lift = hover * 1.5f - press * 3f;
            c.FillRoundedRect(cx, cy + 4f, r, r, r * 0.42f, new Rgba(0f, 0f, 0f, 0.3f * alpha));
            c.FillRoundedRect(cx, cy + 2f + lift, r, r, r * 0.42f, A(new Rgba(0.05f, 0.1f, 0.14f), alpha));
            if (press < 0.95f) c.FillRoundedRect(cx, cy + 2f + lift, r, r, r * 0.42f, A(new Rgba(0.05f, 0.1f, 0.14f), alpha));
            c.FillRoundedRect(cx, cy + lift, r + 2f, r + 2f, r * 0.42f + 2f, A(new Rgba(0.06f, 0.11f, 0.15f), alpha));
            Rgba top = Lighten(new Rgba(0.26f, 0.38f, 0.47f), 0.18f * hover);
            Rgba bottom = Lighten(new Rgba(0.16f, 0.25f, 0.32f), 0.08f * hover);
            c.FillRoundedRectGradient(cx, cy + lift, r, r, r * 0.42f, A(top, alpha), A(bottom, alpha));
            c.FillRoundedRect(cx, cy + lift - r * 0.45f, r - 5f, r * 0.3f, r * 0.25f, new Rgba(1f, 1f, 1f, 0.14f * alpha));
            DrawIcon(c, icon, cx, cy + lift, r * 1.15f, Theme.TextLight, time, alpha);
        }

        public static void DrawPanel(Canvas c, float cx, float cy, float hw, float hh, float radius = 26f, float alpha = 1f, Rgba? borderColor = null)
        {
            // drop shadow
            c.FillRoundedRect(cx, cy + 10f, hw + 6f, hh + 6f, radius + 6f, new Rgba(0f, 0f, 0f, 0.32f * alpha));
            Rgba bc = borderColor ?? Theme.PanelBorder;
            c.FillRoundedRect(cx, cy, hw + 5f, hh + 5f, radius + 5f, A(bc, alpha));
            c.FillRoundedRectGradient(cx, cy, hw, hh, radius, A(Theme.Panel, alpha), A(Theme.PanelShade, alpha));
            // inner gloss line
            c.FillRoundedRect(cx, cy - hh + 10f, hw - 14f, 5f, 5f, new Rgba(1f, 1f, 1f, 0.55f * alpha));
        }

        public static void DrawRoundedOutline(Canvas c, float cx, float cy, float hw, float hh, float r, float w, Rgba col)
        {
            float hwd = w * 0.5f;
            // straight sides
            c.FillRect(cx - hw + r, cy - hh - hwd, cx + hw - r, cy - hh + hwd, col);
            c.FillRect(cx - hw + r, cy + hh - hwd, cx + hw - r, cy + hh + hwd, col);
            c.FillRect(cx - hw - hwd, cy - hh + r, cx - hw + hwd, cy + hh - r, col);
            c.FillRect(cx + hw - hwd, cy - hh + r, cx + hw + hwd, cy + hh - r, col);
            // corner arcs: top-left centre (cx-hw+r, cy-hh+r), angles from pi to 1.5pi etc (y down)
            float tl = MathUtil.Pi, tr = MathUtil.Pi * 1.5f, br = 0f, bl = MathUtil.Pi * 0.5f;
            c.StrokeArc(cx - hw + r, cy - hh + r, r, w, tl, tl + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx + hw - r, cy - hh + r, r, w, tr, tr + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx + hw - r, cy + hh - r, r, w, br, br + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx - hw + r, cy + hh - r, r, w, bl, bl + MathUtil.Pi * 0.5f, col);
        }

        static Vec2[] starBuf = new Vec2[10];

        /// <summary>Five-pointed star. pop in 0..1 scales it in with a bounce.</summary>
        public static void DrawStar(Canvas c, float cx, float cy, float r, bool filled, float time, float pop = 1f, float alpha = 1f)
        {
            if (pop <= 0.001f) return;
            float sc = pop < 1f ? (1f - (1f - pop) * (1f - pop)) * (1f + 0.25f * MathUtil.Sin(pop * MathUtil.Pi)) : 1f;
            float rr = r * sc;
            float rot = -MathUtil.Pi * 0.5f;
            for (int i = 0; i < 10; i++)
            {
                float rad = (i & 1) == 0 ? rr : rr * 0.48f;
                float a = rot + i * MathUtil.Pi / 5f;
                starBuf[i] = new Vec2(cx + MathUtil.Cos(a) * rad, cy + MathUtil.Sin(a) * rad);
            }
            if (filled)
            {
                if (pop > 0.6f) c.FillGlow(cx, cy, rr * 2.1f, new Rgba(1f, 0.85f, 0.3f, 0.22f * alpha), 1.6f);
                // outline (bigger star behind)
                Vec2[] outer = new Vec2[10];
                for (int i = 0; i < 10; i++) outer[i] = new Vec2(cx + (starBuf[i].X - cx) * 1.14f, cy + (starBuf[i].Y - cy) * 1.14f);
                c.FillPolygon(outer, A(Theme.StarGoldDark, alpha));
                c.FillPolygon(starBuf, A(Theme.StarGold, alpha));
                // highlight facet
                Vec2[] hi = { new Vec2(cx, cy), starBuf[0], new Vec2(cx + rr * 0.42f, cy - rr * 0.2f) };
                c.FillPolygon(hi, new Rgba(1f, 1f, 0.8f, 0.55f * alpha));
            }
            else
            {
                Vec2[] outer = new Vec2[10];
                for (int i = 0; i < 10; i++) outer[i] = new Vec2(cx + (starBuf[i].X - cx) * 1.1f, cy + (starBuf[i].Y - cy) * 1.1f);
                c.FillPolygon(outer, A(Theme.StarEmpty, alpha));
                Vec2[] inner = new Vec2[10];
                for (int i = 0; i < 10; i++) inner[i] = new Vec2(cx + (starBuf[i].X - cx) * 0.82f, cy + (starBuf[i].Y - cy) * 0.82f);
                c.FillPolygon(inner, A(Ui.Darken(Theme.StarEmpty, 0.35f), alpha));
            }
        }

        public static void DrawIcon(Canvas c, IconId icon, float cx, float cy, float s, Rgba col, float time, float alpha = 1f)
        {
            Rgba k = A(col, alpha);
            float r = s * 0.5f;
            switch (icon)
            {
                case IconId.Play:
                {
                    Vec2[] p = { new Vec2(cx - r * 0.55f, cy - r * 0.75f), new Vec2(cx + r * 0.8f, cy), new Vec2(cx - r * 0.55f, cy + r * 0.75f) };
                    c.FillPolygon(p, k);
                    break;
                }
                case IconId.Back:
                {
                    float w = s * 0.15f;
                    c.StrokeLine(cx + r * 0.55f, cy, cx - r * 0.5f, cy, w, k);
                    c.StrokeLine(cx - r * 0.5f, cy, cx - r * 0.02f, cy - r * 0.5f, w, k);
                    c.StrokeLine(cx - r * 0.5f, cy, cx - r * 0.02f, cy + r * 0.5f, w, k);
                    break;
                }
                case IconId.Restart:
                {
                    float w = s * 0.14f;
                    c.StrokeArc(cx, cy, r * 0.62f, w, -MathUtil.Pi * 0.35f, MathUtil.Pi * 1.25f, k);
                    // arrow head at the arc start (top right)
                    float ax = cx + MathUtil.Cos(-MathUtil.Pi * 0.35f) * r * 0.62f;
                    float ay = cy + MathUtil.Sin(-MathUtil.Pi * 0.35f) * r * 0.62f;
                    Vec2[] head = { new Vec2(ax - r * 0.42f, ay - r * 0.08f), new Vec2(ax + r * 0.2f, ay - r * 0.42f), new Vec2(ax + r * 0.22f, ay + r * 0.22f) };
                    c.FillPolygon(head, k);
                    break;
                }
                case IconId.SoundOn:
                case IconId.SoundOff:
                {
                    Vec2[] sp = { new Vec2(cx - r * 0.8f, cy - r * 0.28f), new Vec2(cx - r * 0.42f, cy - r * 0.28f), new Vec2(cx + r * 0.05f, cy - r * 0.72f), new Vec2(cx + r * 0.05f, cy + r * 0.72f), new Vec2(cx - r * 0.42f, cy + r * 0.28f), new Vec2(cx - r * 0.8f, cy + r * 0.28f) };
                    c.FillPolygon(sp, k);
                    if (icon == IconId.SoundOn)
                    {
                        c.StrokeArc(cx + r * 0.1f, cy, r * 0.45f, s * 0.11f, -0.75f, 0.75f, k);
                        c.StrokeArc(cx + r * 0.1f, cy, r * 0.8f, s * 0.11f, -0.7f, 0.7f, k);
                    }
                    else
                    {
                        c.StrokeLine(cx + r * 0.25f, cy - r * 0.32f, cx + r * 0.8f, cy + r * 0.32f, s * 0.13f, k);
                        c.StrokeLine(cx + r * 0.8f, cy - r * 0.32f, cx + r * 0.25f, cy + r * 0.32f, s * 0.13f, k);
                    }
                    break;
                }
                case IconId.Clock:
                {
                    c.StrokeCircle(cx, cy, r * 0.72f, s * 0.13f, k);
                    c.StrokeLine(cx, cy, cx, cy - r * 0.48f, s * 0.12f, k);
                    c.StrokeLine(cx, cy, cx + r * 0.36f, cy + r * 0.15f, s * 0.12f, k);
                    break;
                }
                case IconId.Lock:
                {
                    c.FillRoundedRect(cx, cy + r * 0.25f, r * 0.72f, r * 0.58f, r * 0.16f, k);
                    c.StrokeArc(cx, cy - r * 0.28f, r * 0.42f, s * 0.15f, MathUtil.Pi, MathUtil.Pi * 2f, k);
                    c.FillCircle(cx, cy + r * 0.22f, r * 0.16f, new Rgba(0.25f, 0.32f, 0.38f, 0.8f * alpha));
                    break;
                }
                case IconId.Check:
                {
                    c.StrokeLine(cx - r * 0.6f, cy + r * 0.05f, cx - r * 0.15f, cy + r * 0.5f, s * 0.17f, k);
                    c.StrokeLine(cx - r * 0.15f, cy + r * 0.5f, cx + r * 0.65f, cy - r * 0.45f, s * 0.17f, k);
                    break;
                }
                case IconId.Cross:
                {
                    c.StrokeLine(cx - r * 0.55f, cy - r * 0.55f, cx + r * 0.55f, cy + r * 0.55f, s * 0.17f, k);
                    c.StrokeLine(cx + r * 0.55f, cy - r * 0.55f, cx - r * 0.55f, cy + r * 0.55f, s * 0.17f, k);
                    break;
                }
                case IconId.Pause:
                {
                    c.FillRoundedRect(cx - r * 0.36f, cy, r * 0.2f, r * 0.68f, r * 0.08f, k);
                    c.FillRoundedRect(cx + r * 0.36f, cy, r * 0.2f, r * 0.68f, r * 0.08f, k);
                    break;
                }
                case IconId.MenuList:
                {
                    for (int i = -1; i <= 1; i++) c.FillRoundedRect(cx, cy + i * r * 0.5f, r * 0.68f, r * 0.1f, r * 0.08f, k);
                    break;
                }
                case IconId.Star:
                {
                    DrawStar(c, cx, cy, r * 0.95f, true, time, 1f, alpha);
                    break;
                }
                case IconId.Droplet:
                {
                    DrawDroplet(c, cx, cy, s * 1.05f, k);
                    break;
                }
                case IconId.Duck:
                {
                    DrawMiniDuck(c, cx, cy, s * 1.2f, k);
                    break;
                }
                case IconId.Gear:
                {
                    DrawMiniGear(c, cx, cy, s * 0.95f, k);
                    break;
                }
                case IconId.Heart:
                {
                    c.FillCircle(cx - r * 0.34f, cy - r * 0.2f, r * 0.42f, k);
                    c.FillCircle(cx + r * 0.34f, cy - r * 0.2f, r * 0.42f, k);
                    Vec2[] h = { new Vec2(cx - r * 0.74f, cy - r * 0.02f), new Vec2(cx + r * 0.74f, cy - r * 0.02f), new Vec2(cx, cy + r * 0.82f) };
                    c.FillPolygon(h, k);
                    break;
                }
            }
        }

        public static void DrawDroplet(Canvas c, float cx, float cy, float s, Rgba col)
        {
            float r = s * 0.36f;
            c.FillCircle(cx, cy + s * 0.16f, r, col);
            Vec2[] p = { new Vec2(cx, cy - s * 0.52f), new Vec2(cx - r * 0.94f, cy + s * 0.08f), new Vec2(cx + r * 0.94f, cy + s * 0.08f) };
            c.FillPolygon(p, col);
            c.FillEllipse(cx - r * 0.35f, cy + s * 0.1f, r * 0.22f, r * 0.36f, new Rgba(1f, 1f, 1f, 0.5f * col.A));
        }

        public static void DrawMiniDuck(Canvas c, float cx, float cy, float s, Rgba col)
        {
            // silhouette duck
            c.FillEllipse(cx - s * 0.08f, cy + s * 0.14f, s * 0.4f, s * 0.27f, col);
            c.FillCircle(cx + s * 0.2f, cy - s * 0.2f, s * 0.23f, col);
            Vec2[] tail = { new Vec2(cx - s * 0.36f, cy + s * 0.08f), new Vec2(cx - s * 0.62f, cy - s * 0.16f), new Vec2(cx - s * 0.3f, cy + s * 0.3f) };
            c.FillPolygon(tail, col);
            c.FillEllipse(cx + s * 0.44f, cy - s * 0.17f, s * 0.14f, s * 0.07f, col);
            c.FillCircle(cx + s * 0.26f, cy - s * 0.25f, s * 0.04f, new Rgba(0.05f, 0.08f, 0.12f, 0.8f * col.A));
        }

        public static void DrawMiniGear(Canvas c, float cx, float cy, float s, Rgba col)
        {
            float r = s * 0.34f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Pi / 4f;
                c.FillCircle(cx + MathUtil.Cos(a) * r, cy + MathUtil.Sin(a) * r, s * 0.11f, col);
            }
            c.FillCircle(cx, cy, r, col);
            c.FillCircle(cx, cy, r * 0.42f, new Rgba(0.09f, 0.14f, 0.18f, col.A));
        }

        /// <summary>Star counter used in the level select and menu.</summary>
        public static void DrawStarIcons(Canvas c, float x, float cy, float r, float gap, int filledCount, float time, float alpha = 1f, float pop = 1f)
        {
            for (int i = 0; i < 3; i++)
                DrawStar(c, x + r + i * (2f * r + gap), cy, r, i < filledCount, time, i < filledCount ? pop : 1f, alpha);
        }

        // ------------------------------------------------------------
        //  Small helpers used in several places
        // ------------------------------------------------------------

        public static void DrawDrip(Canvas c, float x, float y, float t, float period, float fallLen, Rgba col)
        {
            float ph = t / period;
            float f = ph - (float)Math.Floor(ph);
            float grow = MathUtil.Clamp01(f / 0.35f);
            float y0 = y;
            float d = grow * 4f;
            c.FillEllipse(x, y0 + d, 2.2f + grow * 1.5f, 2.6f + grow * 2f, col);
            if (f > 0.35f)
            {
                float ff = (f - 0.35f) / 0.65f;
                float yy = y0 + 6f + ff * ff * fallLen;
                float a = col.A * (1f - ff * 0.8f);
                c.FillEllipse(x, yy, 2.6f, 5.5f + ff * 3f, new Rgba(col.R, col.G, col.B, a));
            }
        }
    }
}

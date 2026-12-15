// MenuRenderer.cs - the main menu of the game: a night-time cave diorama built around
// the porthole bathroom (the same RoomArt the levels use), framed by dark rock, a
// brick cistern and a long pipe, with the title up top, the play/levels/how-to/editor
// buttons and a live look at the player's stars below.
//
// Pure C# (no UnityEngine): drawn into the same 1280x720 Canvas as the rest of the game.
// All layout numbers here are virtual pixels; button rects must match the ones App's
// UpdateMenu creates (ids 1..5) - keep them in sync.

using System;

namespace Swompi.Core
{
    public static class MenuRenderer
    {
        // ---- shared layout constants (also used by App.UpdateMenu) -----------
        public const float PlayX = 618f, PlayY = 430f, PlayW = 360f, PlayH = 96f;
        public const float LevelsX = 568f, LevelsY = 546f, LevelsW = 220f, LevelsH = 68f;
        public const float HowToX = 808f, HowToY = 546f, HowToW = 220f, HowToH = 68f;
        public const float SoundX = 1148f, SoundY = 30f, SoundW = 96f, SoundH = 60f;
        public const float EditorX = 36f, EditorY = 30f, EditorW = 236f, EditorH = 60f;

        // the porthole window on the left of the menu
        const float RoomCx = 232f, RoomCy = 384f, RoomR = 196f;

        // cached static scenery layers (rock + cistern + pipe + backdrop)
        static Canvas layers;
        static int layersW, layersH;

        /// <summary>Drops the cached scenery (tests / resolution change).</summary>
        public static void Reset() { layers = null; }

        // ------------------------------------------------------------------
        //  Background: night cave wall, brick cistern and the long pipe
        // ------------------------------------------------------------------

        static void EnsureLayers()
        {
            if (layers != null && layersW == Theme.VW && layersH == Theme.VH) return;
            layersW = Theme.VW; layersH = Theme.VH;
            layers = new Canvas(layersW, layersH);
            PaintLayers(layers);
        }

        static void PaintLayers(Canvas c)
        {
            int W = c.W, H = c.H;
            // base: deep teal night gradient (the classic palette, darker)
            c.FastRectGradient(0, 0, W, H, new Rgba(0.055f, 0.150f, 0.185f), new Rgba(0.022f, 0.060f, 0.078f));

            // big soft pool of light behind the porthole
            c.FillGlow(RoomCx, RoomCy, 430f, new Rgba(0.16f, 0.42f, 0.46f, 0.34f), 1.6f);
            c.FillGlow(RoomCx, RoomCy, 300f, new Rgba(0.20f, 0.50f, 0.50f, 0.20f), 1.9f);

            // rock strata on the left: three stepped silhouettes getting darker towards the corner
            RockMass(c, -40f, 520f, new Rgba(0.075f, 0.115f, 0.230f));
            RockMass(c, -10f, 600f, new Rgba(0.052f, 0.080f, 0.170f));

            // brick cistern at the top: dark teal bricks with mortar and a few drips
            Cistern(c, 150f, -24f, 396f, 120f, new Rgba(0.055f, 0.20f, 0.20f), new Rgba(0.030f, 0.125f, 0.125f), new Rgba(0.020f, 0.075f, 0.080f));

            // rock mass on the right, darker toward the edge
            RockMassRight(c, W + 20f, 520f, new Rgba(0.070f, 0.108f, 0.215f));

            // the long pipe: cistern -> down -> elbow -> porthole (dark mettallic, teal shading)
            Pipe(c);

            // vignette: darken the far corners
            Rgba black = new Rgba(0f, 0f, 0f, 0.42f);
            Rgba clear = new Rgba(0f, 0f, 0f, 0f);
            c.BlendRectGradientH(0, 0, 300, H, black, clear);
            c.BlendRectGradientH(W - 300, 0, W, H, clear, black);
            c.FastRectGradient(0, 0, W, 90, new Rgba(0f, 0f, 0f, 0.30f), new Rgba(0f, 0f, 0f, 0f));
            c.FastRectGradient(0, H - 130, W, H, new Rgba(0f, 0f, 0f, 0f), new Rgba(0f, 0f, 0f, 0.42f));
        }

        /// <summary>A jagged rock silhouette growing from the bottom-left corner.</summary>
        static void RockMass(Canvas c, float x0, float yTop, Rgba col)
        {
            int H = c.H, W = c.W;
            int seed = (int)(col.B * 1000f) + 31;
            int yStart = (int)(H - yTop);
            for (int y = yStart; y < H; y++)
            {
                float t = (y - yStart) / yTop;                       // 0 at the top of the mass .. 1 at the bottom
                float edge = 300f * (float)Math.Pow(t, 0.72f);
                edge += (Noise.Value(y * 0.09f, 1.7f, seed) - 0.5f) * 70f * t;
                edge += (Noise.Value(y * 0.024f, 9.3f, seed + 3) - 0.5f) * 110f * t;
                edge = (float)Math.Floor(edge / 14f) * 14f + (Noise.Value(y * 0.21f, 5.5f, seed + 5) - 0.5f) * 10f;
                int xe = (int)(x0 + edge);
                if (xe <= 0) continue;
                if (xe > W) xe = W;
                int row = y * W * 4;
                for (int x = 0; x < xe; x++)
                {
                    int o = row + x * 4;
                    float d = Noise.Value(x * 0.045f, y * 0.05f, seed + 7);
                    float k = 0.86f + d * 0.28f;
                    c.Px[o] = B(col.R * k); c.Px[o + 1] = B(col.G * k); c.Px[o + 2] = B(col.B * k); c.Px[o + 3] = 255;
                }
                // lit edge on the contour
                for (int q = 0; q < 5; q++)
                {
                    int xx = xe - 1 - q;
                    if (xx < 0 || xx >= W) continue;
                    int o = (y * W + xx) * 4;
                    float a = (1f - q / 5f) * 0.34f * (0.3f + 0.7f * t);
                    c.Px[o] = B(col.R + (0.42f - col.R) * a);
                    c.Px[o + 1] = B(col.G + (0.62f - col.G) * a);
                    c.Px[o + 2] = B(col.B + (0.70f - col.B) * a);
                }
            }
        }

        /// <summary>Rock silhouette on the right side of the screen, rising from the bottom-right.</summary>
        static void RockMassRight(Canvas c, float xEdge, float yTop, Rgba col)
        {
            int H = c.H, W = c.W;
            int seed = 83;
            int yStart = (int)(H - yTop);
            for (int y = yStart; y < H; y++)
            {
                float t = (y - yStart) / yTop;
                float edge = 265f * (float)Math.Pow(t, 0.78f);
                edge += (Noise.Value(y * 0.09f, 4.1f, seed) - 0.5f) * 64f * t;
                edge += (Noise.Value(y * 0.024f, 7.7f, seed + 3) - 0.5f) * 100f * t;
                edge = (float)Math.Floor(edge / 14f) * 14f + (Noise.Value(y * 0.21f, 2.5f, seed + 5) - 0.5f) * 10f;
                int xs = (int)(xEdge - edge);
                if (xs >= W) continue;
                if (xs < 0) xs = 0;
                int row = y * W * 4;
                for (int x = xs; x < W; x++)
                {
                    int o = row + x * 4;
                    float d = Noise.Value(x * 0.045f, y * 0.05f, seed + 11);
                    float k = 0.85f + d * 0.26f;
                    c.Px[o] = B(col.R * k); c.Px[o + 1] = B(col.G * k); c.Px[o + 2] = B(col.B * k); c.Px[o + 3] = 255;
                }
                for (int q = 0; q < 5; q++)
                {
                    int xx = xs + q;
                    if (xx < 0 || xx >= W) continue;
                    int o = (y * W + xx) * 4;
                    float a = (1f - q / 5f) * 0.30f * (0.3f + 0.7f * t);
                    c.Px[o] = B(col.R + (0.38f - col.R) * a);
                    c.Px[o + 1] = B(col.G + (0.58f - col.G) * a);
                    c.Px[o + 2] = B(col.B + (0.68f - col.B) * a);
                }
            }
        }

        /// <summary>A block of dark teal bricks (the cistern wall at the top of the menu).</summary>
        static void Cistern(Canvas c, float x, float y, float w, float h, Rgba brick, Rgba brickDark, Rgba mortar)
        {
            c.FillRoundedRect(x + w * 0.5f, y + h * 0.5f, w * 0.5f + 6f, h * 0.5f + 6f, 18f, mortar);
            float bw = 58f, bh = 26f, gap = 4f;
            int rows = (int)Math.Ceiling(h / bh) + 1;
            int cols = (int)Math.Ceiling(w / bw) + 2;
            for (int r = 0; r < rows; r++)
            {
                for (int k = -1; k < cols; k++)
                {
                    float bx = x + k * bw + ((r & 1) == 1 ? bw * 0.5f : 0f);
                    float by = y + r * bh;
                    float bx0 = Math.Max(x, bx + gap * 0.5f), bx1 = Math.Min(x + w, bx + bw - gap * 0.5f);
                    float by0 = Math.Max(y, by + gap * 0.5f), by1 = Math.Min(y + h, by + bh - gap * 0.5f);
                    if (bx1 <= bx0 || by1 <= by0) continue;
                    float hsh = Noise.Hash(k + 17, r, 4021);
                    Rgba body = Rgba.Lerp(brickDark, brick, 0.35f + hsh * 0.65f);
                    c.FillRoundedRect((bx0 + bx1) * 0.5f, (by0 + by1) * 0.5f, (bx1 - bx0) * 0.5f, (by1 - by0) * 0.5f, 5f, body);
                    // top highlight
                    c.FillRoundedRect((bx0 + bx1) * 0.5f, by0 + 4f, (bx1 - bx0) * 0.5f - 3f, 2.2f, 2f, new Rgba(1f, 1f, 1f, 0.07f + hsh * 0.05f));
                    // bottom shade
                    c.FillRoundedRect((bx0 + bx1) * 0.5f, by1 - 3.5f, (bx1 - bx0) * 0.5f - 2f, 1.8f, 1.5f, new Rgba(0f, 0f, 0f, 0.22f));
                }
            }
            // pale moss / drip highlights along the bottom edge of the cistern
            for (int i = 0; i < 14; i++)
            {
                float dx = x + 14f + Noise.Hash(i, 3, 8821) * (w - 28f);
                float len = 8f + Noise.Hash(i, 5, 8821) * 26f;
                c.FillRoundedRect(dx, y + h + len * 0.5f - 2f, 2.4f, len * 0.5f, 2f, new Rgba(0.10f, 0.34f, 0.33f, 0.75f));
            }
        }

        /// <summary>The plumbing run: cistern outlet -> straight down -> into the porthole ring.</summary>
        static void Pipe(Canvas c)
        {
            Rgba edge = new Rgba(0.030f, 0.085f, 0.110f);
            Rgba body = new Rgba(0.190f, 0.320f, 0.355f);
            Rgba hi = new Rgba(0.420f, 0.590f, 0.620f);
            Rgba lo = new Rgba(0.110f, 0.205f, 0.235f);

            float px = 292f, py0 = 74f, py1 = 214f, pw = 13f;
            // soft shadow to the right of the pipe
            c.FillRect(px - pw, py0 + 6f, px + pw + 9f, py1 + 6f, new Rgba(0f, 0f, 0f, 0.18f));
            c.FillRect(px - pw - 3f, py0, px + pw + 3f, py1, edge);
            c.FillRect(px - pw, py0, px + pw, py1, body);
            c.FillRect(px - pw, py0, px - pw + 5f, py1, hi);
            c.FillRect(px + pw - 6f, py0, px + pw, py1, lo);
            // rib rings
            for (int i = 0; i < 3; i++)
            {
                float ry = py0 + 26f + i * 34f;
                c.FillRoundedRect(px, ry, pw + 6f, 5f, 3f, edge);
                c.FillRoundedRect(px, ry - 1f, pw + 3f, 2.6f, 2f, new Rgba(0.34f, 0.50f, 0.53f));
            }
            // coupling collar where the pipe meets the cistern
            c.FillRoundedRect(px, py0 + 2f, pw + 12f, 9f, 5f, edge);
            c.FillRoundedRect(px, py0 + 1f, pw + 9f, 6f, 4f, new Rgba(0.26f, 0.42f, 0.46f));
            c.FillRoundedRect(px, py0 - 1f, pw + 5f, 2.2f, 2f, new Rgba(0.52f, 0.68f, 0.70f, 0.7f));
        }

        static byte B(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 1f) return 255;
            return (byte)(v * 255f + 0.5f);
        }

        // ------------------------------------------------------------------
        //  Per-frame render
        // ------------------------------------------------------------------

        /// <summary>Draws the whole menu screen (background is already painted by App).</summary>
        public static void Render(Canvas c, float t, int stars, int totalStars, System.Collections.Generic.IReadOnlyList<UiButton> buttons, int hoverId, bool prevHeld, Func<UiButton, bool> pointerDownOn, float screenT)
        {
            EnsureLayers();
            c.CopyFrom(layers);

            // ---- animated bits behind the porthole: drifting dust motes ----------------
            for (int i = 0; i < 16; i++)
            {
                float mx = 40f + Noise.Hash(i, 1, 733) * 420f;
                float ph = t * (0.035f + Noise.Hash(i, 2, 733) * 0.03f) + Noise.Hash(i, 3, 733);
                ph -= (float)Math.Floor(ph);
                float my = 560f - ph * 520f;
                float a = MathUtil.Sin(ph * MathUtil.Pi) * 0.30f;
                float sz = 1.4f + Noise.Hash(i, 4, 733) * 2.2f;
                c.FillCircle(mx + MathUtil.Sin(t * 0.7f + i) * 10f, my, sz, new Rgba(0.62f, 0.9f, 0.92f, a));
            }

            // ---- the porthole bathroom (reuses the in-level RoomArt) --------------------
            float pop = MathUtil.Clamp01(screenT / 0.45f);
            float ease = 1f - (1f - pop) * (1f - pop);
            float glow = 0.86f + 0.14f * MathUtil.Sin(t * 1.3f);
            c.FillGlow(RoomCx, RoomCy, RoomR * 2.25f, new Rgba(0.30f, 0.72f, 0.66f, 0.20f * glow * ease), 1.7f);
            c.FillGlow(RoomCx, RoomCy, RoomR * 1.55f, new Rgba(0.55f, 0.90f, 0.72f, 0.16f * glow * ease), 1.9f);
            float roomScale = (RoomR / RoomArt.OuterR) * (0.94f + 0.06f * ease);
            float fill = 0.74f + 0.06f * MathUtil.Sin(t * 1.1f);
            float joy = 0.35f + 0.30f * MathUtil.Sin(t * 1.9f);
            RoomArt.Draw(c, RoomCx, RoomCy, roomScale, fill, joy, 0f, t, 0f);

            // warm light spilling out from the porthole onto the surrounding rock
            c.FillGlow(RoomCx, RoomCy - RoomR * 0.1f, RoomR * 1.12f, new Rgba(0.98f, 0.86f, 0.55f, 0.08f * ease), 2.4f);

            // ---- title -------------------------------------------------------------------
            string title = "ГДЕ МОЯ ВОДА?";
            float cx = 798f;
            float bob = MathUtil.Sin(t * 1.5f) * 3f;
            float ty = 34f + bob;
            // soft teal glow behind the letters
            Rgba glowC = new Rgba(0.38f, 0.86f, 0.88f, 0.20f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * MathUtil.Pi / 4f;
                TextDraw.Draw(c, Fonts.Title, title, cx + MathUtil.Cos(ang) * 5f, ty + 6f + MathUtil.Sin(ang) * 5f, glowC, 0.98f, TextAlign.Center);
            }
            // drop shadow, dark outline, cream face
            TextDraw.Draw(c, Fonts.Title, title, cx + 6f, ty + 8f, new Rgba(0f, 0f, 0f, 0.55f), 0.98f, TextAlign.Center);
            Rgba outline = new Rgba(0.03f, 0.11f, 0.15f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * MathUtil.Pi / 4f;
                TextDraw.Draw(c, Fonts.Title, title, cx + MathUtil.Cos(ang) * 4.5f, ty + MathUtil.Sin(ang) * 4.5f, outline, 0.98f, TextAlign.Center);
            }
            Rgba face = new Rgba(1f, 0.93f, 0.66f);
            TextDraw.Draw(c, Fonts.Title, title, cx, ty, face, 0.98f, TextAlign.Center);

            // subtitle pill
            string sub = "Приключения крокодильчика";
            int sw = Fonts.Bold.MeasureWidth(sub, 0.50f);
            c.FillRoundedRect(cx, 158f, sw * 0.5f + 30f, 22f, 22f, new Rgba(0.03f, 0.10f, 0.13f, 0.62f));
            c.FillRoundedRect(cx, 155f, sw * 0.5f + 27f, 19f, 19f, new Rgba(0.08f, 0.25f, 0.30f, 0.85f));
            TextDraw.Draw(c, Fonts.Bold, sub, cx, 142f, new Rgba(0.80f, 0.96f, 1f), 0.50f, TextAlign.Center, 0.4f, 1.2f);

            // ---- buttons -------------------------------------------------------------------
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                float press = (prevHeld && hoverId == b.Id && hoverId != 0 && pointerDownOn(b)) ? 1f : 0f;
                if (b.Id == 1)
                {
                    // hero play button: bigger, with a soft pulsing halo
                    float pulse = 0.5f + 0.5f * MathUtil.Sin(t * 2.4f);
                    c.FillGlow(b.X + b.W * 0.5f, b.Y + b.H * 0.5f, b.W * 0.62f, new Rgba(0.45f, 0.95f, 0.55f, 0.16f + 0.08f * pulse), 1.8f);
                    Ui.DrawButton(c, b, hov, press, t);
                    // little shine sweep across the face
                    float swp = t * 0.45f;
                    swp -= (float)Math.Floor(swp);
                    float sx = b.X + swp * b.W;
                    if (swp > 0.05f && swp < 0.45f)
                    {
                        float sa = MathUtil.Sin((swp - 0.05f) / 0.4f * MathUtil.Pi) * 0.10f;
                        c.FillRoundedRect(sx, b.Y + b.H * 0.5f - 6f, 26f, b.H * 0.5f - 16f, 16f, new Rgba(1f, 1f, 1f, sa));
                    }
                }
                else if (b.Id == 4)
                {
                    // round-ish dark sound button
                    float hov2 = hoverId == b.Id ? 1f : 0f;
                    float bx = b.X + b.W * 0.5f, by = b.Y + b.H * 0.5f;
                    float r = b.H * 0.5f;
                    c.FillRoundedRect(bx, by + 5f, r, r, r * 0.42f, new Rgba(0f, 0f, 0f, 0.30f));
                    c.FillRoundedRect(bx, by + 2f, r + 2f, r + 2f, r * 0.42f + 2f, new Rgba(0.03f, 0.08f, 0.11f));
                    Rgba top = Ui.Lighten(new Rgba(0.20f, 0.31f, 0.39f), 0.18f * hov2);
                    Rgba bot = Ui.Lighten(new Rgba(0.12f, 0.20f, 0.26f), 0.08f * hov2);
                    c.FillRoundedRectGradient(bx, by, r - 1f, r - 1f, r * 0.40f, top, bot);
                    c.FillRoundedRect(bx, by - r * 0.45f, r - 6f, r * 0.28f, r * 0.22f, new Rgba(1f, 1f, 1f, 0.14f));
                    Ui.DrawIcon(c, b.Icon, bx, by, r * 1.1f, Theme.TextLight, t);
                }
                else if (b.Id == 5)
                {
                    // editor: quiet dark pill top-left
                    Ui.DrawButton(c, b, hoverId == b.Id ? 1f : 0f, 0f, t);
                }
                else
                {
                    Ui.DrawButton(c, b, hov, press, t);
                }
            }

            // ---- stars pill ----------------------------------------------------------------
            float pillY = 644f, pillX = cx;
            Ui.DrawPanel(c, pillX, pillY, 152f, 20f, 18f, 0.95f);
            Ui.DrawStar(c, pillX - 126f, pillY, 15f, true, t);
            TextDraw.Draw(c, Fonts.Bold, stars + " / " + totalStars, pillX - 100f, pillY - 13f, Theme.TextDark, 0.48f, TextAlign.Left);
            TextDraw.Draw(c, Fonts.Text, "звёзд собрано", pillX + 128f, pillY - 10f, Theme.TextSoft, 0.42f, TextAlign.Right);

            // tiny hint at the bottom-right
            TextDraw.Draw(c, Fonts.Text, "Enter — играть · стрелки — выбор · Esc — назад", cx, 690f, new Rgba(0.52f, 0.72f, 0.76f, 0.75f), 0.36f, TextAlign.Center);
        }
    }
}

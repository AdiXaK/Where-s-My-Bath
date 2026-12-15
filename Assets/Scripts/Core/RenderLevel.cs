// In-game renderer: paints the cellular-automaton world, actors and HUD into the
// 1280x720 virtual canvas. Pure C# (no UnityEngine), shared by Unity and the harness.
//
// The level is a grid of cells (one map character = one cell, 4x4 virtual pixels,
// field = 480x720 portrait column at x=400).  Liquid, dirt, rock, brick are read
// straight from Simulation.Mat every frame; the static scenery (painted dirt, rock,
// crystal bricks, pipe, faucet) is cached once per level as one 480x720 picture.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public sealed class Particle
    {
        public float X, Y, Vx, Vy, Life, MaxLife, Size;
        public byte Kind;   // 0 drop, 1 poison drop, 2 sparkle, 3 dust, 4 star bit
        public float Rot;
    }

    public struct FloatText
    {
        public string Text;
        public float X, Y, Life, MaxLife;
        public Rgba Color;
    }

    /// <summary>Visual state for one level session: terrain cache, particles, HUD counters.</summary>
    public sealed class LevelView
    {
        public const int FieldX = Theme.FieldX;
        public const int FieldY = Theme.FieldY;
        public const int FieldW = Theme.FieldW;
        public const int FieldH = Theme.FieldH;

        public Simulation Sim;
        public LevelDef Def;
        public int LevelIndex;

        public readonly List<Particle> Particles = new List<Particle>(256);
        public readonly List<FloatText> Texts = new List<FloatText>(16);

        public float AnimTime;
        public float WinTimer = -1f;
        public float LoseTimer = -1f;
        public float Shake;
        public float DuckFlash;
        public float IconBump;
        public float DigDustTimer;
        public float BathSplash;
        public float PoisonFlash;
        public float HintAlpha = 1f;
        public float Bowls;
        public float ClickRipple;
        public float ClickX, ClickY;
        public bool ShowHint = true;

        // Static scenery picture (480x720) painted once per level, plus the dirt mask of the
        // initial layout so dug cells fall back to the dark cave colour.
        Canvas terrain;
        int terrainW, terrainH;
        byte[] initialDirt;        // 1 where the map had dirt (cells)

        public Canvas TerrainCanvas { get { return terrain; } }

        public void Reset(Simulation sim, LevelDef def)
        {
            Sim = sim; Def = def;
            Particles.Clear();
            Texts.Clear();
            AnimTime = 0f;
            WinTimer = -1f; LoseTimer = -1f;
            Shake = 0f; DuckFlash = 0f; IconBump = 0f;
            BathSplash = 0f; PoisonFlash = 0f; HintAlpha = 1f; Bowls = 0f;
            ClickRipple = 0f;
            terrain = null;
            terrainW = 0; terrainH = 0;
            initialDirt = new byte[sim.CellCount];
            for (int i = 0; i < sim.CellCount; i++)
                initialDirt[i] = sim.Mat[i] == (byte)MatId.Dirt ? (byte)1 : (byte)0;
        }

        public void SpawnDust(float x, float y, int count)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                p.X = x + (Noise.Hash(i, (int)(x * 7), 3) - 0.5f) * 3.0f;
                p.Y = y + (Noise.Hash(i, (int)(y * 7), 5) - 0.5f) * 3.0f;
                p.Vx = (Noise.Hash(i, 1, 7) - 0.5f) * 7.0f;
                p.Vy = -3.0f - Noise.Hash(i, 2, 7) * 7.0f;
                p.MaxLife = 0.35f + Noise.Hash(i, 4, 7) * 0.35f;
                p.Life = p.MaxLife;
                p.Size = 0.7f + Noise.Hash(i, 6, 7) * 1.1f;
                p.Kind = 3;
                Particles.Add(p);
            }
        }

        public void SpawnSplash(float x, float y, int count, bool poison)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                p.X = x + (Noise.Hash(i, (int)(x * 13), 11) - 0.5f) * 4.0f;
                p.Y = y + (Noise.Hash(i, (int)(y * 13), 13) - 0.5f) * 3.0f;
                p.Vx = (Noise.Hash(i, 3, 17) - 0.5f) * 22f;
                p.Vy = -8f - Noise.Hash(i, 5, 17) * 16f;
                p.MaxLife = 0.45f + Noise.Hash(i, 8, 17) * 0.4f;
                p.Life = p.MaxLife;
                p.Size = 0.8f + Noise.Hash(i, 9, 17) * 1.0f;
                p.Kind = (byte)(poison ? 1 : 0);
                Particles.Add(p);
            }
        }

        public void SpawnSparkles(float x, float y, int count, Rgba? col = null)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                float ang = (float)(i * 2.399963) + x * 0.1f;
                float sp = 10f + Noise.Hash(i, 3, 23) * 16f;
                p.X = x; p.Y = y;
                p.Vx = MathUtil.Cos(ang) * sp;
                p.Vy = MathUtil.Sin(ang) * sp - 6f;
                p.MaxLife = 0.5f + Noise.Hash(i, 5, 23) * 0.5f;
                p.Life = p.MaxLife;
                p.Size = 1.4f + Noise.Hash(i, 7, 23) * 1.8f;
                p.Kind = 2;
                p.Rot = Noise.Hash(i, 9, 23) * 6.28f;
                Particles.Add(p);
            }
        }

        public void AddText(string text, float x, float y, Rgba color)
        {
            var t = new FloatText();
            t.Text = text; t.X = x; t.Y = y; t.MaxLife = 1.1f; t.Life = t.MaxLife; t.Color = color;
            Texts.Add(t);
        }

        // cell coords -> virtual canvas coords
        public float CellToPxX(float cx) { return FieldX + cx * Simulation.CellPx; }
        public float CellToPxY(float cy) { return FieldY + FieldH - cy * Simulation.CellPx; }

        public void ConsumeEvents(bool soundOn, Action<SfxId> playSound)
        {
            var events = Sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent ev = events[i];
                switch (ev.Type)
                {
                    case SimEventType.Dig:
                        if (soundOn && Sim.Steps % 5 == 0) playSound(SfxId.Dig);
                        break;
                    case SimEventType.DigItem:
                        SpawnSparkles(CellToPxX(ev.X), CellToPxY(ev.Y), 14);
                        IconBump = 1f;
                        if (soundOn) playSound(SfxId.Item);
                        break;
                    case SimEventType.WaterCollected:
                        BathSplash = MathUtil.Min(1f, BathSplash + 0.5f + ev.Value);
                        SpawnSplash(CellToPxX(ev.X), CellToPxY(ev.Y), 3, false);
                        if (soundOn && Sim.Steps % 6 == 0) playSound(SfxId.WaterCollected);
                        break;
                    case SimEventType.DuckCollected:
                        SpawnSparkles(CellToPxX(ev.X), CellToPxY(ev.Y), 18);
                        DuckFlash = 1f;
                        IconBump = 1f;
                        if (soundOn) playSound(SfxId.Duck);
                        break;
                    case SimEventType.DuckRuined:
                        SpawnSplash(CellToPxX(ev.X), CellToPxY(ev.Y), 8, true);
                        if (soundOn) playSound(SfxId.Poison);
                        break;
                    case SimEventType.PoisonInBath:
                        PoisonFlash = 1f;
                        Shake = 1f;
                        if (soundOn) playSound(SfxId.Poison);
                        break;
                    case SimEventType.DrainWater:
                        if (soundOn) playSound(SfxId.Drop);
                        break;
                    case SimEventType.Win:
                        WinTimer = 0f;
                        if (soundOn) playSound(SfxId.Win);
                        break;
                    case SimEventType.Lose:
                        LoseTimer = 0f;
                        Shake = 1f;
                        if (soundOn) playSound(Sim.LoseReason == LoseReason.PoisonInBath ? SfxId.Poison : SfxId.Lose);
                        break;
                }
            }
            events.Clear();

            if (Sim.DugPending > 0)
            {
                DigDustTimer -= 1f;
                int puffs = MathUtil.Min(4, 1 + Sim.DugPending / 8);
                float dx = Sim.LastDugX, dy = Sim.LastDugY;
                // digging brush works in cell coordinates; place dust across the brush area
                if ((Sim.Steps % 2) == 0 || Sim.DugPending > 12) SpawnDust(CellToPxX(dx), CellToPxY(dy), puffs);
                Sim.DugPending = 0;
            }
        }

        public void Update(float dt, bool soundOn, Action<SfxId> playSound)
        {
            AnimTime += dt;
            if (DuckFlash > 0f) DuckFlash = MathUtil.Max(0f, DuckFlash - dt * 2.5f);
            if (IconBump > 0f) IconBump = MathUtil.Max(0f, IconBump - dt * 3.5f);
            if (Shake > 0f) Shake = MathUtil.Max(0f, Shake - dt * 2.2f);
            if (BathSplash > 0f) BathSplash = MathUtil.Max(0f, BathSplash - dt * 2.5f);
            if (PoisonFlash > 0f) PoisonFlash = MathUtil.Max(0f, PoisonFlash - dt * 1.4f);
            if (ClickRipple > 0f) ClickRipple = MathUtil.Max(0f, ClickRipple - dt * 3.5f);
            float poison01 = MathUtil.Clamp01(Sim.BathPoison / Simulation.BathPoisonTolerance);
            Bowls = MathUtil.Max(Bowls * (1f - dt * 4f), poison01);

            if (Sim.State == SimState.Playing && Sim.Time > 6f && ShowHint)
            {
                HintAlpha = MathUtil.Max(0f, HintAlpha - dt * 0.5f);
            }

            if (WinTimer >= 0f) WinTimer += dt;
            if (LoseTimer >= 0f) LoseTimer += dt;

            // particles (coordinates are virtual pixels)
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f) { Particles.RemoveAt(i); continue; }
                p.Vy += (p.Kind == 2 ? -60f : 520f) * dt;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                if (p.Kind == 3) { p.Vx *= (1f - dt * 2f); }
                if (p.Kind == 2) { p.Vx *= (1f - dt * 2.5f); p.Rot += dt * 4f; }
            }
            for (int i = Texts.Count - 1; i >= 0; i--)
            {
                FloatText t = Texts[i];
                t.Life -= dt;
                t.Y -= dt * 34f;
                if (t.Life <= 0f) Texts.RemoveAt(i);
                else Texts[i] = t;
            }
        }

        // ------------------------------------------------------------------
        //  Drawing
        // ------------------------------------------------------------------

        public void Render(Canvas c, float time, bool touchMode, bool paused)
        {
            float shakeX = 0f, shakeY = 0f;
            if (Shake > 0.01f)
            {
                float amp = Shake * 6f * Shake;
                shakeX = MathUtil.Sin(time * 71f) * amp;
                shakeY = MathUtil.Cos(time * 63f) * amp * 0.7f;
            }

            DrawFieldBackdrop(c);
            DrawFieldContent(c, shakeX, shakeY);
            DrawParticles(c, shakeX, shakeY);
            DrawHud(c, time, touchMode, paused);
        }

        void DrawFieldBackdrop(Canvas c)
        {
            // portrait column frame (the original app fills the whole phone screen; on 16:9 the
            // field sits in the middle with dark water panels left and right)
            c.FillRect(FieldX - 6f, 0f, FieldX + FieldW + 6f, FieldH, new Rgba(0.02f, 0.06f, 0.08f, 1f));
        }

        void DrawFieldContent(Canvas c, float shakeX, float shakeY)
        {
            float ox = FieldX + shakeX, oy = FieldY + shakeY;
            int ix = (int)Math.Round(ox), iy = (int)Math.Round(oy);

            // 1) static scenery from the cached picture
            EnsureTerrain();
            DrawnTerrain(c, ix, iy);

            // 2) live cell layer: liquids + dug cells show the brick back wall
            DrawCells(c, ix, iy);

            // 3) crocodile's house: one animated porthole sprite
            DrawRoom(c, ix, iy);

            // 4) pipe assembly (one baked sprite) and duck nests + ducks (animated sprites)
            DrawPipe(c, ix, iy);
            DrawDucksLive(c, ix, iy);

            // 5) click ripple
            if (ClickRipple > 0.01f)
            {
                float rr = (1f - ClickRipple) * 34f + 8f;
                c.StrokeCircle(ClickX, ClickY, rr, 3f, new Rgba(1f, 1f, 1f, 0.55f * ClickRipple));
            }

            // 6) floating texts
            for (int i = 0; i < Texts.Count; i++)
            {
                FloatText ft = Texts[i];
                float a = MathUtil.Clamp01(ft.Life / ft.MaxLife * 1.6f);
                TextDraw.Draw(c, Fonts.Bold, ft.Text, ft.X, ft.Y - 14f, new Rgba(ft.Color.R, ft.Color.G, ft.Color.B, a), 0.4f, TextAlign.Center, 0.5f * a, 1.2f);
            }

            // 7) feedback tints
            if (PoisonFlash > 0.01f)
            {
                Rgba pc = new Rgba(0.75f, 0.3f, 1f, 0.35f * PoisonFlash);
                c.FillRectGradient(FieldX, FieldY, FieldX + FieldW, FieldY + 40f, pc, new Rgba(0.75f, 0.3f, 1f, 0f));
                c.FillRectGradient(FieldX, FieldY + FieldH - 40f, FieldX + FieldW, FieldY + FieldH, new Rgba(0.75f, 0.3f, 1f, 0f), pc);
            }
            if (Bowls > 0.01f)
            {
                Rgba red = new Rgba(0.9f, 0.15f, 0.35f, 0.4f * Bowls);
                c.FillRectGradient(FieldX, FieldY, FieldX + FieldW, FieldY + 90f, red, new Rgba(red.R, red.G, red.B, 0f));
                c.FillRectGradient(FieldX, FieldY + FieldH - 90f, FieldX + FieldW, FieldY + FieldH, new Rgba(red.R, red.G, red.B, 0f), red);
            }
        }

        void DrawnTerrain(Canvas c, int ix, int iy)
        {
            // terrain is exactly FieldW x FieldH and aligned with the field column
            c.Blit(terrain, ix, iy);
        }

        // ------------------------------------------------------------------
        //  Live cell layer
        // ------------------------------------------------------------------

        void DrawCells(Canvas c, int ix, int iy)
        {
            int W = Sim.Width, H = Sim.Height;
            int cp = Simulation.CellPx;
            byte[] mat = Sim.Mat;
            byte[] zone = Sim.Zone;
            byte[] initDirt = initialDirt;
            byte[] dst = c.Px;
            int CW = c.W, CH = c.H;
            int shimmer = (int)(AnimTime * 5f);

            for (int cy = 0; cy < H; cy++)
            {
                int row = cy * W;
                int yTop = iy + (H - 1 - cy) * cp;
                if (yTop + cp <= 0 || yTop >= CH) continue;
                for (int cx = 0; cx < W; cx++)
                {
                    int i = row + cx;
                    byte m = mat[i];
                    int x0 = ix + cx * cp;
                    if (x0 + cp <= 0 || x0 >= CW) continue;

                    if (m == (byte)MatId.Water || m == (byte)MatId.Poison)
                    {
                        // ---- pretty liquid ------------------------------------------------
                        // One continuous body for the whole pool: bright aqua at the top,
                        // deeper blue towards the basin floor.  The free surface is a row
                        // of soft domes (each top cell bulges up in the middle and dips at
                        // its sides) with a white-hot rim.  Inside deep still water there
                        // are pale "ice blocks" with lit top-left bevels and bright seams,
                        // like the glassy cistern of the original.  Caustic ribbons drift
                        // slowly and sparse glints twinkle.  Position-based, so pools of
                        // any shape look continuous (no visible cell grid).
                        bool poison = m == (byte)MatId.Poison;
                        bool surf = cy + 1 >= H || mat[row + W + cx] != m;   // top of a liquid column
                        int depth = 0;
                        for (int k = 1; k <= 40 && cy + k < H; k++)
                        {
                            if (mat[row + k * W + cx] != m) break;
                            depth = k;
                        }
                        bool wetBottom = !(cy > 0 && cy - 1 < H && mat[row - W + cx] == m) || cy == 0;
                        float fx = (float)(x0 - FieldX), fyBase = (float)(yTop - FieldY);
                        for (int py = 0; py < cp; py++)
                        {
                            int yy = yTop + py;
                            if (yy < 0 || yy >= CH) continue;
                            float fy = fyBase + py;
                            int o = (yy * CW + x0) * 4;
                            for (int pxi = 0; pxi < cp; pxi++)
                            {
                                int xx = x0 + pxi;
                                if (xx < 0 || xx >= CW) { o += 4; continue; }
                                float px = fx + pxi;
                                float red, grn, blu;
                                if (poison)
                                {
                                    float dpt = MathUtil.Clamp01((depth + 0.5f) / 7.0f);
                                    red = 0.80f + (0.40f - 0.80f) * dpt;
                                    grn = 0.42f + (0.10f - 0.42f) * dpt;
                                    blu = 1.00f + (0.72f - 1.00f) * dpt;
                                    float bub = Noise.Value(px * 0.16f + AnimTime * 0.5f, fy * 0.16f - AnimTime * 0.8f, 811);
                                    if (bub > 0.88f)
                                    {
                                        float ba = MathUtil.Clamp01((bub - 0.88f) / 0.06f) * 0.65f;
                                        red += (0.98f - red) * ba; grn += (0.86f - grn) * ba; blu += (1f - blu) * ba;
                                    }
                                    if (surf)
                                    {
                                        float topBand = MathUtil.Clamp01(1f - (py + 0.3f) / 1.8f);
                                        red += (0.94f - red) * topBand * 0.55f;
                                        grn += (0.68f - grn) * topBand * 0.55f;
                                        blu += (1.00f - blu) * topBand * 0.55f;
                                    }
                                    if (wetBottom && py >= cp - 1) { red *= 0.74f; grn *= 0.74f; blu *= 0.84f; }
                                }
                                else if (surf)
                                {
                                    // top cell of a liquid column: scalloped crest
                                    float u = (pxi + 0.5f) / cp;                    // 0..1 inside the cell
                                    float dome = MathUtil.Sin(u * MathUtil.Pi);     // 1 centre, 0 edges
                                    float edgeU = Math.Abs(u - 0.5f) * 2f;          // 0 centre, 1 edge
                                    float wobble = MathUtil.Sin(px * 0.11f + AnimTime * 2.3f) * 0.35f
                                                 + MathUtil.Sin(px * 0.27f - AnimTime * 1.6f) * 0.18f;
                                    float dip = (1f - dome) * 3.4f + wobble;
                                    float topY = fyBase + Math.Max(0f, dip);        // where water starts
                                    float dy = fy - topY;
                                    if (dy < 0f) { o += 4; continue; }              // above crest: background
                                    float h01 = MathUtil.Clamp01(dy / 2.4f);
                                    red = 0.26f + 0.12f * h01; grn = 0.91f + 0.03f * h01; blu = 1.00f;
                                    float rimW = 1.2f + 1.6f * dome;
                                    float rim = MathUtil.Clamp01(1f - dy / rimW);
                                    rim *= rim;
                                    red += (0.99f - red) * rim; grn += (1.00f - grn) * rim; blu += (1.00f - blu) * rim;
                                    float lip = MathUtil.Clamp01(1f - Math.Abs(dy - rimW - 1.0f) / 1.9f) * 0.42f;
                                    red -= 0.13f * lip; grn -= 0.03f * lip; blu -= 0.01f * lip;
                                    float hinge = MathUtil.Clamp01((edgeU - 0.74f) / 0.26f);
                                    red -= 0.16f * hinge * h01; grn -= 0.07f * hinge * h01; blu -= 0.03f * hinge * h01;
                                }
                                else
                                {
                                    // body of the pool
                                    float dpt = MathUtil.Clamp01((depth + (py + 0.5f) / cp) / 6.5f);
                                    red = 0.30f + (0.045f - 0.30f) * dpt;
                                    grn = 0.92f + (0.72f - 0.92f) * dpt;
                                    blu = 1.00f + (0.89f - 1.00f) * dpt;
                                    // caustic ribbons: two drifting soft noise layers
                                    float ca = Noise.Value(px * 0.034f + AnimTime * 0.33f, fy * 0.060f - AnimTime * 0.20f, 741);
                                    float cb = Noise.Value(px * 0.017f - AnimTime * 0.16f + 7.3f, fy * 0.030f + AnimTime * 0.10f, 743);
                                    float caust = ca * 0.55f + cb * 0.45f;
                                    float ck = (caust - 0.50f) * 0.38f * (1f - dpt * 0.45f);
                                    red += ck * 0.55f; grn += ck * 0.60f; blu += ck * 0.45f;
                                    // pale glassy "ice blocks" in deep still water
                                    if (depth >= 2)
                                    {
                                        const float BH = 3.4f;                  // block height in cells
                                        const float BW = 10.0f;                 // block width in cells
                                        // gentle organic warp so the seams are not ruler-straight
                                        float warpY = (Noise.Value(px * 0.045f, depth * 0.37f + 3.1f, 881) - 0.5f) * 0.55f;
                                        float warpX = (Noise.Value(px * 0.030f + 5.7f, depth * 0.41f, 883) - 0.5f) * 0.9f;
                                        float rowF = (depth + (py + 0.5f) / cp) / BH + warpY;
                                        float rowId = (float)Math.Floor(rowF);
                                        float lx = px / (cp * BW) + rowId * 0.47f + warpX;
                                        float colId = (float)Math.Floor(lx);
                                        float bx = lx - colId;                  // 0 left .. 1 right
                                        float by = rowF - rowId;                // 0 top .. 1 bottom
                                        float gapX = Math.Min(bx, 1f - bx);
                                        float gapY = Math.Min(by, 1f - by);
                                        // soft wide seams between the glassy blocks
                                        float seam = MathUtil.Clamp01(1f - gapX * 9f) + MathUtil.Clamp01(1f - gapY * 12f);
                                        seam = MathUtil.Clamp01(seam) * (1f - dpt * 0.30f);
                                        float lit = MathUtil.Clamp01((0.18f - by) * 7f) + MathUtil.Clamp01((0.12f - bx) * 7f);
                                        float shade = MathUtil.Clamp01((by - 0.82f) * 7f) + MathUtil.Clamp01((bx - 0.88f) * 7f);
                                        lit = MathUtil.Clamp01(lit) * 0.26f * (1f - dpt * 0.35f);
                                        shade = MathUtil.Clamp01(shade) * 0.16f * (1f - dpt * 0.35f);
                                        // block face is just a touch paler than the water around it
                                        red += (0.50f - red) * 0.07f * (1f - dpt * 0.4f);
                                        grn += (0.96f - grn) * 0.07f * (1f - dpt * 0.4f);
                                        blu += (1.00f - blu) * 0.07f * (1f - dpt * 0.4f);
                                        red += (0.78f - red) * seam * 0.14f; grn += (1.00f - grn) * seam * 0.11f;
                                        red += lit * 0.30f; grn += lit * 0.10f; blu += lit * 0.05f;
                                        red -= shade * 0.08f; grn -= shade * 0.08f; blu -= shade * 0.05f;
                                    }
                                    // sparse twinkling glints
                                    float gl = Noise.Value(px * 0.27f + AnimTime * 0.85f, fy * 0.35f - AnimTime * 0.55f, 751);
                                    if (gl > 0.93f)
                                    {
                                        float ga = MathUtil.Clamp01((gl - 0.93f) / 0.06f) * 0.55f * (1f - dpt * 0.35f);
                                        red += (1f - red) * ga; grn += (1f - grn) * ga; blu += (1f - blu) * ga;
                                    }
                                }
                                if (wetBottom && py >= cp - 1)
                                {
                                    red *= 0.70f; grn *= 0.80f; blu *= 0.88f;    // wet rim at the basin floor
                                }
                                dst[o] = ToB(red); dst[o + 1] = ToB(grn); dst[o + 2] = ToB(blu); dst[o + 3] = 255;
                                o += 4;
                            }
                        }
                    }
                    else if (m == (byte)MatId.Air)
                    {
                        if (zone[i] == 1)
                        {
                            // duck nest: the nest itself is a whole sprite (NestArt.Draw in DrawDucksLive),
                            // so the cell layer stops here and the terrain cache shows dirt underneath.
                            continue;
                        }
                        else if (initDirt[i] != 0 && Sim.Special[i] == 0)
                        {
                            // a dirt cell dug by the player -> the brick back wall shows through
                            float wx = x0 - FieldX, wy = yTop - FieldY;
                            Canvas wall = Scenery.WallCanvas;
                            for (int py = 0; py < cp; py++)
                            {
                                int yy = yTop + py;
                                if (yy < 0 || yy >= CH) continue;
                                int wyy = (int)wy + py;
                                if (wyy < 0) wyy = 0; else if (wyy >= wall.H) wyy = wall.H - 1;
                                int o = (yy * CW + x0) * 4;
                                int wo = (wyy * wall.W) * 4;
                                for (int pxi = 0; pxi < cp; pxi++)
                                {
                                    int xx = x0 + pxi;
                                    if (xx < 0 || xx >= CW) { o += 4; continue; }
                                    int wxx = (int)wx + pxi;
                                    if (wxx < 0) wxx = 0; else if (wxx >= wall.W) wxx = wall.W - 1;
                                    int wi = wo + wxx * 4;
                                    dst[o] = wall.Px[wi]; dst[o + 1] = wall.Px[wi + 1]; dst[o + 2] = wall.Px[wi + 2]; dst[o + 3] = 255;
                                    o += 4;
                                }
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        //  Terrain cache
        // ------------------------------------------------------------------

        void EnsureTerrain()
        {
            if (terrain != null && terrainW == Sim.Width && terrainH == Sim.Height) return;
            terrainW = Sim.Width; terrainH = Sim.Height;
            terrain = new Canvas(FieldW, FieldH);
            Scenery.BuildTerrain(terrain, Sim);
        }

        // ------------------------------------------------------------------
        //  Porthole room (bath)
        // ------------------------------------------------------------------

        void RoomBounds(out float x0, out float y0, out float x1, out float y1)
        {
            int W = Sim.Width, H = Sim.Height;
            int minX = int.MaxValue, maxX = -1, minY = int.MaxValue, maxY = -1;
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    if (Sim.Special[y * W + x] != (byte)SpecialId.Room) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            }
            float cp = Simulation.CellPx;
            if (maxX < 0) { x0 = y0 = x1 = y1 = 0f; return; }
            x0 = FieldX + minX * cp;
            x1 = FieldX + (maxX + 1) * cp;
            y1 = FieldY + FieldH - minY * cp;
            y0 = FieldY + FieldH - (maxY + 1) * cp;
        }

        void DrawRoom(Canvas c, int ix, int iy)
        {
            float x0, y0, x1, y1;
            RoomBounds(out x0, out y0, out x1, out y1);
            if (x1 <= x0) return;
            // the room is a circle (the porthole): centre/size from its zone bounding box
            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float R = (x1 - x0) * 0.5f;
            float Rv = (y1 - y0) * 0.5f;
            if (Rv < R) R = Rv;
            float t = AnimTime;
            float fill01 = Sim != null ? Sim.BathFill() : 0f;
            float joy = 0f, sad = 0f;
            float bath = 0f;
            if (Sim != null)
            {
                if (Sim.State == SimState.Won) joy = 1f;
                else if (Sim.State == SimState.Lost) sad = 1f;
                else if (Sim.TimeSinceBathWater < 1.2f) joy = 1f - Sim.TimeSinceBathWater / 1.2f;
                if (Sim.CollectedWater >= Sim.NeedWater * 0.999f && Sim.State != SimState.Lost) joy = 1f;
                bath = MathUtil.Clamp01(Sim.BathActivity);
            }
            RoomArt.Draw(c, cx, cy, R / RoomArt.OuterR, fill01, joy, sad, t, bath);
        }

        void DrawPipe(Canvas c, int ix, int iy)
        {
            // The traced 1-1 layout has the whole pipe assembly (bucket, collar, pipe run, elbow hood,
            // stub pipe to the porthole) baked as ONE sprite at its design coordinates.  A custom level
            // scales the same sprite so that its bucket sits on the level's faucet cells.
            if (Scenery.LastTerrainMeasured)
            {
                int bx, by, bw, bh;
                Scenery.PlumbingBounds(out bx, out by, out bw, out bh);
                if (bw <= 0 || bh <= 0) return;
                c.BlitBlendRegion(Scenery.PlumbingSprite, bx, by, bw, bh, ix + bx, iy + by);
                return;
            }
            int W = Sim.Width, H = Sim.Height;
            int minX = int.MaxValue, maxX = -1, minY = int.MaxValue, maxY = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (Sim.Special[y * W + x] != (byte)SpecialId.Faucet) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            if (maxX < 0) return;
            // custom level: the same pipe sprite scaled so its bucket covers the faucet cells
            // (field-local coordinates, then offset by the field origin + shake)
            float cp = Simulation.CellPx;
            float fx0 = minX * cp, fy1 = FieldH - minY * cp;
            float sc = MathUtil.Clamp(MathUtil.Min((maxX - minX + 1) * cp, FieldW) / (62f * 1.5f), 0.4f, 2.0f);
            int bx2, by2, bw2, bh2;
            Scenery.PlumbingBounds(out bx2, out by2, out bw2, out bh2);
            if (bw2 <= 0) return;
            // the design collar (190,262) anchors on the faucet's top-right corner
            float pivX = ix + fx0 + (maxX - minX + 1) * cp * 0.62f - 190f * 1.5f * sc;
            float pivY = iy + fy1 + (maxY - minY + 1) * cp * 0.30f - 262f * 1.5f * sc;
            c.BlitBlendScaled(Scenery.PlumbingSprite, pivX, pivY, sc, 1f);
        }

        void DrawDucksLive(Canvas c, int ix, int iy)
        {
            float cp = Simulation.CellPx;
            for (int k = 0; k < Sim.Ducks.Count; k++)
            {
                Duck d = Sim.Ducks[k];
                float px = FieldX + (d.Cx + 0.5f) * cp;
                float py = FieldY + FieldH - (d.Cy + 0.5f) * cp;
                float radPx = d.Radius * cp;
                // whole nest sprite (rounded diamond cut-out + dark teal water + cream frame),
                // then the duck sprite inside it — both animate on their own
                NestArt.Draw(c, px, py, radPx, AnimTime + k * 0.7f, d.State, d.Fill);
                float size = (d.Radius - 2.3f) * cp * 2.0f;
                if (d.State == 0)
                {
                    Art.DrawPinkDuck(c, px, py, size, d.Fill, AnimTime + k * 0.9f, 1f, 0f, 0f, 1f);
                    if (d.Fill > 0.03f && d.Fill < 0.97f)
                    {
                        // little water gauge ring filling around the nest
                        c.StrokeArc(px, py, radPx * 1.05f, 3.2f, MathUtil.Pi * 0.5f, MathUtil.Pi * 0.5f + MathUtil.Pi * 2f * d.Fill, new Rgba(0.55f, 0.95f, 1f, 0.9f));
                    }
                }
                else if (d.State == 1)
                {
                    Art.DrawPinkDuck(c, px, py - 1f, size, 1f, AnimTime + k * 0.9f, 1f, 1f, 0f, 0.5f);
                }
                else
                {
                    Art.DrawPinkDuck(c, px, py + 1.5f, size, 1f, AnimTime + k * 0.9f, 1f, 0f, 1f, 0f);
                    Ui.DrawIcon(c, IconId.Cross, px + size * 0.20f, py - size * 0.22f, size * 0.52f, new Rgba(1f, 0.6f, 0.9f, 0.95f), AnimTime);
                }
            }
        }

        void DrawParticles(Canvas c, float shakeX, float shakeY)
        {
            for (int i = 0; i < Particles.Count; i++)
            {
                Particle p = Particles[i];
                float a = MathUtil.Clamp01(p.Life / p.MaxLife * 1.5f);
                float px = p.X + shakeX;
                float py = p.Y + shakeY;
                float sz = p.Size;
                switch (p.Kind)
                {
                    case 0: c.FillEllipse(px, py, sz, sz * 1.3f, new Rgba(Theme.WaterTop.R, Theme.WaterTop.G, Theme.WaterTop.B, a * 0.9f)); break;
                    case 1: c.FillEllipse(px, py, sz, sz * 1.3f, new Rgba(Theme.PoisonTop.R, Theme.PoisonTop.G, Theme.PoisonTop.B, a * 0.9f)); break;
                    case 2: Art.DrawSparkle(c, px, py, sz * 1.8f, new Rgba(1f, 0.93f, 0.45f, a)); break;
                    case 3: c.FillCircle(px, py, sz * a, new Rgba(0.8f, 0.62f, 0.42f, a * 0.75f)); break;
                }
            }
        }

        // ------------------------------------------------------------------
        //  HUD (drawn in the original game's style): three pink duck icons on the
        //  left, a round restart button and a "Pause" pill on the right.
        // ------------------------------------------------------------------

        void DrawHud(Canvas c, float time, bool touchMode, bool paused)
        {
            // (App draws the clickable buttons; the view draws the duck status icons.)
            // three small outlined ducks, measured from the original: centres at orig
            // (24,22) (55,22) (88,24) -> field (36,33) (82,33) (132,36), width ~38
            for (int k = 0; k < 3; k++)
            {
                float px = FieldX + 36f + k * 47f + (k == 2 ? 2f : 0f);
                float py = 34f + (k == 2 ? 2f : 0f);
                bool has = k < Sim.Ducks.Count;
                int state = has ? Sim.Ducks[k].State : 0;
                float bump = 1f + 0.18f * IconBump * MathUtil.Sin(IconBump * MathUtil.Pi) * (has ? 1f : 0f);
                if (!has)
                {
                    Art.DrawHudDuck(c, px, py, 38f, 0.35f, 0, time);
                }
                else if (state == 1)
                {
                    float tw = 0.5f + 0.5f * MathUtil.Sin(time * 5f + k);
                    c.FillGlow(px, py, 26f, new Rgba(1f, 0.9f, 0.6f, 0.30f * tw), 1.5f);
                    Art.DrawHudDuck(c, px, py, 40f * bump, 1f, 1, time);
                }
                else if (state == 2)
                {
                    Art.DrawHudDuck(c, px, py, 36f, 0.5f, 2, time);
                    Ui.DrawIcon(c, IconId.Cross, px + 12f, py - 10f, 18f, new Rgba(1f, 0.45f, 0.6f, 0.95f), time);
                }
                else
                {
                    Art.DrawHudDuck(c, px, py, 40f * bump, 1f, 0, time);
                }
            }
        }

        static byte ToB(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 1f) return 255;
            return (byte)(v * 255f + 0.5f);
        }
    }

}

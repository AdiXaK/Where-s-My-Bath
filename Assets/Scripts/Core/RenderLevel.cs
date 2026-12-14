// In-game renderer: draws the level field, liquids, actors and the HUD into a
// virtual 1280x720 canvas. Pure C#, shared by Unity and the preview harness.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public sealed class Particle
    {
        public float X, Y, Vx, Vy, Life, MaxLife, Size;
        public byte Kind;   // 0 drop, 1 poison drop, 2 sparkle, 3 dust, 4 star bit, 5 text? (unused)
        public float Rot;
    }

    public struct FloatText
    {
        public string Text;
        public float X, Y, Life, MaxLife;
        public Rgba Color;
    }

    /// <summary>Visual state for one level session: particles, animations, HUD counters.</summary>
    public sealed class LevelView
    {
        public const int FieldX = Theme.FieldX;
        public const int FieldY = Theme.FieldY;
        public const int FieldW = Theme.FieldW;
        public const int FieldH = Theme.FieldH;
        public const int Tile = Theme.Tile;

        public Simulation Sim;
        public LevelDef Def;
        public int LevelIndex;

        public readonly List<Particle> Particles = new List<Particle>(256);
        public readonly List<FloatText> Texts = new List<FloatText>(16);

        public float AnimTime;
        public float GateOpenAnim;      // 0..1
        public float SwitchPressAnim = 1f;
        public float WinTimer = -1f;
        public float LoseTimer = -1f;
        public float Shake;
        public float DuckFlash;
        public float IconBump;          // counter bump when collecting something
        public float StarPop;           // win panel stars pop-in
        public float StarSoundTimer;
        public int StarsShown;
        public float DigDustTimer;
        public float BathSplash;
        public float PoisonFlash;
        public float HintAlpha = 1f;
        public float Bowls;             // thin "poison in bath" red vignette
        public float ClickRipple;       // 0..1 when the player presses
        public float ClickX, ClickY;
        public bool ShowHint = true;

        // cached switch cell for the press animation
        public int SwitchX = -1, SwitchY = -1;

        // terrain cache: static picture (cave backdrop, brick walls, soil cells) in field size (1056x624).
        // It is rasterised once per level; when the digging brush clears a soil tile its patch is repainted.
        Canvas terrain;
        int terrainW, terrainH;

        public void Reset(Simulation sim, LevelDef def)
        {
            Sim = sim; Def = def;
            Particles.Clear();
            Texts.Clear();
            AnimTime = 0f;
            GateOpenAnim = 0f;
            SwitchPressAnim = 1f;
            WinTimer = -1f; LoseTimer = -1f;
            Shake = 0f; DuckFlash = 0f; IconBump = 0f; StarPop = 0f; StarsShown = 0; StarSoundTimer = 0f;
            BathSplash = 0f; PoisonFlash = 0f; HintAlpha = 1f; Bowls = 0f;
            ClickRipple = 0f;
            terrain = null;
            for (int y = 0; y < sim.Height; y++)
            {
                for (int x = 0; x < sim.Width; x++)
                {
                    if (sim.Base[y * sim.Width + x] == CellBase.Switch) { SwitchX = x; SwitchY = y; }
                }
            }
        }

        public void SpawnDust(float x, float y, int count)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                p.X = x + (Noise.Hash(i, (int)(x * 7), 3) - 0.5f) * 0.6f;
                p.Y = y + (Noise.Hash(i, (int)(y * 7), 5) - 0.5f) * 0.6f;
                p.Vx = (Noise.Hash(i, 1, 7) - 0.5f) * 1.6f;
                p.Vy = -0.3f - Noise.Hash(i, 2, 7) * 1.4f;
                p.MaxLife = 0.35f + Noise.Hash(i, 4, 7) * 0.35f;
                p.Life = p.MaxLife;
                p.Size = 0.06f + Noise.Hash(i, 6, 7) * 0.08f;
                p.Kind = 3;
                Particles.Add(p);
            }
        }

        public void SpawnSplash(float x, float y, int count, bool poison)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                p.X = x + (Noise.Hash(i, (int)(x * 13), 11) - 0.5f) * 0.5f;
                p.Y = y + (Noise.Hash(i, (int)(y * 13), 13) - 0.5f) * 0.3f;
                p.Vx = (Noise.Hash(i, 3, 17) - 0.5f) * 3.2f;
                p.Vy = -1.2f - Noise.Hash(i, 5, 17) * 2.2f;
                p.MaxLife = 0.45f + Noise.Hash(i, 8, 17) * 0.4f;
                p.Life = p.MaxLife;
                p.Size = 0.05f + Noise.Hash(i, 9, 17) * 0.07f;
                p.Kind = (byte)(poison ? 1 : 0);
                Particles.Add(p);
            }
        }

        public void SpawnSparkles(float x, float y, int count, Rgba? col = null)
        {
            for (int i = 0; i < count && Particles.Count < 400; i++)
            {
                var p = new Particle();
                float ang = (float)(i * 2.399963) + x * 3f;
                float sp = 1.2f + Noise.Hash(i, 3, 23) * 1.8f;
                p.X = x; p.Y = y;
                p.Vx = MathUtil.Cos(ang) * sp;
                p.Vy = MathUtil.Sin(ang) * sp - 0.8f;
                p.MaxLife = 0.5f + Noise.Hash(i, 5, 23) * 0.5f;
                p.Life = p.MaxLife;
                p.Size = 0.1f + Noise.Hash(i, 7, 23) * 0.12f;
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

        public void ConsumeEvents(bool soundOn, Action<SfxId> playSound)
        {
            var events = Sim.Events;
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent ev = events[i];
                switch (ev.Type)
                {
                    case SimEventType.Dig:
                        // the soil tile was cleared completely: repaint its patch (plus the rims)
                        EraseTerrainTile((int)ev.X, (int)ev.Y);
                        break;
                    case SimEventType.DigItem:
                        SpawnSparkles(ev.X, ev.Y, 14);
                        AddText("+1 самоцвет", ev.X, ev.Y - 0.4f, Theme.StarGold);
                        IconBump = 1f;
                        if (soundOn) playSound(SfxId.Item);
                        break;
                    case SimEventType.WaterCollected:
                        BathSplash = MathUtil.Min(1f, BathSplash + 0.5f + ev.Value);
                        SpawnSplash(ev.X + 0.5f, ev.Y, 3, false);
                        if (soundOn && Sim.Steps % 6 == 0) playSound(SfxId.WaterCollected);
                        break;
                    case SimEventType.DuckCollected:
                        SpawnSparkles(ev.X, ev.Y, 18);
                        AddText("Кря!", ev.X, ev.Y - 0.4f, new Rgba(1f, 0.92f, 0.4f));
                        DuckFlash = 1f;
                        IconBump = 1f;
                        if (soundOn) playSound(SfxId.Duck);
                        break;
                    case SimEventType.DuckRuined:
                        SpawnSplash(ev.X, ev.Y, 8, true);
                        if (soundOn) playSound(SfxId.Poison);
                        break;
                    case SimEventType.SwitchOn:
                        SwitchPressAnim = 0f;
                        SpawnSparkles(ev.X, ev.Y, 10);
                        if (soundOn) { playSound(SfxId.Switch); playSound(SfxId.Gate); }
                        break;
                    case SimEventType.PoisonInBath:
                        PoisonFlash = 1f;
                        Shake = 1f;
                        SpawnSplash(ev.X + 0.5f, ev.Y, 10, true);
                        if (soundOn) playSound(SfxId.Poison);
                        break;
                    case SimEventType.DrainWater:
                        if (soundOn) playSound(SfxId.Drop);
                        break;
                    case SimEventType.Win:
                        WinTimer = 0f;
                        StarPop = 0f; StarsShown = 0; StarSoundTimer = 0.35f;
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

            // digging feedback: dust puffs and a soft crunch while the brush removes cells
            if (Sim.DugPending > 0)
            {
                DigDustTimer -= 1f;
                int puffs = MathUtil.Min(4, 1 + Sim.DugPending / 10);
                if ((Sim.Steps % 2) == 0 || Sim.DugPending > 12) SpawnDust(Sim.LastDugX, Sim.LastDugY, puffs);
                if (soundOn && Sim.Steps % 5 == 0) playSound(SfxId.Dig);
                Sim.DugPending = 0;
            }
        }

        public void Update(float dt, bool soundOn, Action<SfxId> playSound)
        {
            AnimTime += dt;
            // timers
            if (Sim.GateOpen && GateOpenAnim < 1f) GateOpenAnim = MathUtil.Min(1f, GateOpenAnim + dt * 2.4f);
            if (!Sim.GateOpen) GateOpenAnim = MathUtil.Max(0f, GateOpenAnim - dt * 3f);
            if (SwitchPressAnim < 1f) SwitchPressAnim = MathUtil.Min(1f, SwitchPressAnim + dt * 2.8f);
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

            if (Sim.Steps % 12 == 0 && Sim.AnyWaterSourceActive())
            {
                // little drops from the source (visual only)
                for (int y = 0; y < Sim.Height; y++)
                {
                    for (int x = 0; x < Sim.Width; x++)
                    {
                        int idx = y * Sim.Width + x;
                        if (Sim.Base[idx] == CellBase.WaterSource && Sim.SourceBudget(idx) > 0f)
                        {
                            if (Particles.Count < 260)
                            {
                                var p = new Particle();
                                p.X = x + 0.5f + (Noise.Hash(Sim.Steps, x, 5) - 0.5f) * 0.3f;
                                p.Y = y + 0.15f;
                                p.Vx = (Noise.Hash(Sim.Steps, y, 6) - 0.5f) * 0.5f;
                                p.Vy = 0.5f;
                                p.MaxLife = 0.45f; p.Life = 0.45f;
                                p.Size = 0.07f + Noise.Hash(Sim.Steps, x + y, 9) * 0.04f;
                                p.Kind = 0;
                                Particles.Add(p);
                            }
                        }
                        else if (Sim.Base[idx] == CellBase.PoisonSource && Sim.SourceBudget(idx) > 0f)
                        {
                            if (Particles.Count < 260)
                            {
                                var p = new Particle();
                                p.X = x + 0.5f + (Noise.Hash(Sim.Steps, x, 15) - 0.5f) * 0.3f;
                                p.Y = y + 0.15f;
                                p.Vx = (Noise.Hash(Sim.Steps, y, 16) - 0.5f) * 0.5f;
                                p.Vy = 0.5f;
                                p.MaxLife = 0.45f; p.Life = 0.45f;
                                p.Size = 0.07f + Noise.Hash(Sim.Steps, x + y, 19) * 0.04f;
                                p.Kind = 1;
                                Particles.Add(p);
                            }
                        }
                    }
                }
            }

            // win / lose sequences
            if (WinTimer >= 0f)
            {
                WinTimer += dt;
                if (StarsShown < Sim.GetStars() && WinTimer > 0.55f + StarsShown * 0.38f)
                {
                    StarsShown++;
                    if (soundOn) playSound(SfxId.Star);
                }
            }
            if (LoseTimer >= 0f) LoseTimer += dt;

            // particles
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f) { Particles.RemoveAt(i); continue; }
                p.Vy += (p.Kind == 2 ? -0.6f : 5.5f) * dt;
                if (p.Kind == 0 || p.Kind == 1)
                {
                    // drops fall and die on solid cells
                    int cx = (int)Math.Floor(p.X), cy = (int)Math.Floor(p.Y);
                    if (Sim.InBounds(cx, cy) && Sim.IsSolid(cx, cy) && p.Vy > -0.2f)
                    {
                        p.Life = MathUtil.Min(p.Life, 0.08f);
                        p.Vy *= -0.25f; p.Vx *= 0.4f;
                    }
                }
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                if (p.Kind == 3) { p.Vx *= (1f - dt * 2f); }
                if (p.Kind == 2) { p.Vx *= (1f - dt * 2.5f); p.Rot += dt * 4f; }
            }
            for (int i = Texts.Count - 1; i >= 0; i--)
            {
                FloatText t = Texts[i];
                t.Life -= dt;
                t.Y += dt * 0.9f;
                if (t.Life <= 0f) Texts.RemoveAt(i);
                else Texts[i] = t;
            }
        }

        // ------------------------------------------------------------------
        //  Drawing
        // ------------------------------------------------------------------

        public void Render(Canvas c, float time, bool touchMode, bool paused)
        {
            // background already drawn by caller (App renders sky)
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
            // frame around the play field
            c.FillRoundedRect(FieldX + FieldW * 0.5f, FieldY + FieldH * 0.5f, FieldW * 0.5f + 12f, FieldH * 0.5f + 12f, 22f, new Rgba(0f, 0f, 0f, 0.35f));
            c.FillRoundedRect(FieldX + FieldW * 0.5f, FieldY + FieldH * 0.5f, FieldW * 0.5f + 9f, FieldH * 0.5f + 9f, 20f, Theme.FieldBorder);
            c.FillRoundedRect(FieldX + FieldW * 0.5f, FieldY + FieldH * 0.5f, FieldW * 0.5f + 5f, FieldH * 0.5f + 5f, 17f, new Rgba(0.2f, 0.32f, 0.4f));
            c.FillRect(FieldX, FieldY, FieldX + FieldW, FieldY + FieldH, new Rgba(0.05f, 0.09f, 0.12f));
        }

        void DrawFieldContent(Canvas c, float shakeX, float shakeY)
        {
            int W = Sim.Width, H = Sim.Height;
            float ts = Tile;
            float ox = FieldX + shakeX, oy = FieldY + shakeY;
            float t = AnimTime;

            // 1) static terrain (cave, brick walls, soil) from the cached field picture
            EnsureTerrain();
            int tdx = (int)Math.Round(ox), tdy = (int)Math.Round(oy);
            c.Blit(terrain, tdx, tdy);

            // 2) bathroom room cells
            int roomMinX = int.MaxValue, roomMaxX = -1, roomMinY = int.MaxValue, roomMaxY = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (Sim.Base[y * W + x] == CellBase.Bath) { }
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    // interior tiles are not part of the simulation base; we detect them by level def char 'b'
                    if (Def.TileAt(x, y) != 'b') continue;
                    if (x < roomMinX) roomMinX = x; if (x > roomMaxX) roomMaxX = x;
                    if (y < roomMinY) roomMinY = y; if (y > roomMaxY) roomMaxY = y;
                }
            }
            float roomX = 0, roomY = 0, roomW = 0, roomH = 0;
            if (roomMaxX >= roomMinX)
            {
                roomX = ox + roomMinX * ts;
                roomY = oy + (H - 1 - roomMaxY) * ts;
                roomW = (roomMaxX - roomMinX + 1) * ts;
                roomH = (roomMaxY - roomMinY + 1) * ts;
                for (int y = roomMinY; y <= roomMaxY; y++)
                {
                    for (int x = roomMinX; x <= roomMaxX; x++)
                    {
                        if (Def.TileAt(x, y) != 'b') continue;
                        int px = (int)(ox + x * ts), py = (int)(oy + (H - 1 - y) * ts);
                        Art.DrawBathroomTile(c, px, py, (int)ts, x - roomMinX, y - roomMinY, roomMaxX - roomMinX + 1, roomMaxY - roomMinY + 1, 0f, 0f, t, false);
                    }
                }
                // warm light inside the room
                c.FillGlow(roomX + roomW * 0.5f, roomY + roomH * 0.35f, roomW * 0.75f, new Rgba(1f, 0.92f, 0.7f, 0.22f), 1.5f);
                ArtActors.DrawRoomProps(c, roomX, roomY, roomW, roomH, t);
            }

            // 3) crocodile in the tub inside the room
            if (roomMaxX >= roomMinX)
            {
                float tubCx = roomX + roomW * 0.5f;
                float tubCy = roomY + roomH * 0.58f;
                float scale = MathUtil.Min(roomW / 205f, roomH / 150f) * 1.0f;
                float fill01 = Sim.BathFill();
                float sadAmt = 0f;
                float joy = 0f;
                if (Sim.State == SimState.Lost)
                {
                    sadAmt = MathUtil.Clamp01(LoseTimer * 2f);
                }
                else if (Sim.State == SimState.Won)
                {
                    joy = MathUtil.Clamp01(WinTimer * 2.5f);
                }
                else
                {
                    if (Sim.TimeSinceBathWater < 1.2f) joy = 1f - Sim.TimeSinceBathWater / 1.2f;
                    if (Sim.CollectedWater >= Sim.NeedWater * 0.999f) joy = 1f;
                }
                bool bubbles = fill01 > 0.98f && Sim.State != SimState.Lost;
                Art.DrawSwompi(c, tubCx, tubCy, scale, fill01, t, joy, sadAmt, bubbles, t);
            }

            // 4) fixtures: pipes/sources/switch/gate/drain
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    CellBase b = Sim.Base[i];
                    float cx = ox + (x + 0.5f) * ts, cy = oy + (H - 1 - y + 0.5f) * ts;
                    if (b == CellBase.WaterSource || b == CellBase.PoisonSource)
                    {
                        bool water = b == CellBase.WaterSource;
                        bool budgetLeft = Sim.SourceBudget(i) > 0.001f;
                        Art.DrawPipeTile(c, (int)(ox + x * ts), (int)(oy + (H - 1 - y) * ts), (int)ts, true, false, false, false, true, budgetLeft, t);
                        float pulse = 0.5f + 0.5f * MathUtil.Sin(t * 3f);
                        Rgba glowC = water ? Theme.WaterTop : Theme.PoisonTop;
                        if (budgetLeft)
                        {
                            c.FillGlow(cx, cy, ts * 0.9f, new Rgba(glowC.R, glowC.G, glowC.B, 0.18f + 0.1f * pulse), 1.8f);
                            // tap handle
                            c.FillRoundedRect(cx - ts * 0.1f, cy - ts * 0.34f, ts * 0.2f, ts * 0.06f, 3f, Theme.AmberDark);
                            c.FillCircle(cx, cy - ts * 0.34f, ts * 0.13f, Theme.AmberDark);
                            c.FillCircle(cx, cy - ts * 0.34f, ts * 0.095f, Theme.Amber);
                            c.FillCircle(cx - ts * 0.025f, cy - ts * 0.365f, ts * 0.03f, Theme.AmberLight);
                        }
                        else
                        {
                            // empty tank indicator
                            c.StrokeCircle(cx, cy, ts * 0.2f, 2.4f, new Rgba(1f, 1f, 1f, 0.35f));
                        }
                    }
                    else if (b == CellBase.Switch)
                    {
                        Art.DrawSwitchTile(c, cx, cy, ts, Sim.IsSwitchUsed(x, y), Sim.IsSwitchUsed(x, y) ? MathUtil.Max(SwitchPressAnim, 0.999f) : 1f, t);
                    }
                    else if (b == CellBase.Gate)
                    {
                        Art.DrawGateTile(c, cx, cy, ts, GateOpenAnim, t);
                    }
                    else if (b == CellBase.Drain)
                    {
                        float flow = MathUtil.Clamp01(Sim.TileFluid(i));
                        Art.DrawDrainTile(c, cx, cy, ts, flow, t);
                    }
                }
            }

            // 5) toggle blocks
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (Sim.Base[i] != CellBase.ToggleBlock) continue;
                    float cx = ox + (x + 0.5f) * ts, cy = oy + (H - 1 - y + 0.5f) * ts;
                    Art.DrawToggleBlockTile(c, cx, cy, ts, Sim.ToggleBlocksSolid, 0f, t);
                }
            }

            // 6) collectibles: items, ducks and the bath mouth
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    CellBase b = Sim.Base[i];
                    float cx = ox + (x + 0.5f) * ts, cy = oy + (H - 1 - y + 0.5f) * ts;
                    if (b == CellBase.DirtItem)
                    {
                        if (Sim.ItemTaken[i])
                        {
                            float age = 1f;
                            Art.DrawItem(c, cx, cy, ts * 0.95f, t, age);
                        }
                        else
                        {
                            // faint glint hint
                            float tw = 0.5f + 0.5f * MathUtil.Sin(t * 1.8f + x * 1.7f + y * 2.3f);
                            if (tw > 0.82f) c.FillGlow(cx, cy, ts * 0.4f, new Rgba(1f, 0.9f, 0.5f, 0.25f * (tw - 0.82f) / 0.18f), 2f);
                        }
                    }
                    else if (b == CellBase.Duck)
                    {
                        byte ds = Sim.DuckState[i];
                        float bob = MathUtil.Sin(t * 2.0f + x * 1.3f) * 2.5f;
                        float fill = Sim.DuckFill[i];
                        Art.DrawDuck(c, cx, cy + 2f, ts * 0.94f, fill, t, bob, 1f, true);
                        if (ds == 2)
                        {
                            // ruined: purple cross
                            c.FillCircle(cx, cy, ts * 0.3f, new Rgba(0.3f, 0.1f, 0.4f, 0.55f));
                            Ui.DrawIcon(c, IconId.Cross, cx, cy, ts * 0.55f, new Rgba(1f, 0.6f, 0.9f, 0.95f), t);
                        }
                        if (ds == 0 && fill > 0.02f && fill < 0.99f)
                        {
                            // thin progress ring around the duck
                            c.StrokeArc(cx, cy, ts * 0.44f, 4.5f, 0f, 0.0001f, new Rgba(0, 0, 0, 0.25f));
                        }
                    }
                    else if (b == CellBase.Bath)
                    {
                        // mouth of the bath: add a little funnel / pipe rim
                        c.FillRoundedRect(cx, cy, ts * 0.42f, ts * 0.3f, 8f, Theme.MetalDark);
                        c.FillRoundedRect(cx, cy - ts * 0.05f, ts * 0.34f, ts * 0.22f, 6f, Theme.Metal);
                        c.FillEllipse(cx, cy - ts * 0.08f, ts * 0.24f, ts * 0.1f, new Rgba(0.04f, 0.07f, 0.1f));
                        float pulse = 0.5f + 0.5f * MathUtil.Sin(t * 2.5f);
                        // indicator arrow above the mouth
                        float ar = 0.75f + 0.25f * pulse;
                        if (Sim.State == SimState.Playing)
                        {
                            Vec2[] arrow = { new Vec2(cx - ts * 0.16f, cy - ts * 0.72f), new Vec2(cx + ts * 0.16f, cy - ts * 0.72f), new Vec2(cx, cy - ts * 0.5f) };
                            c.FillPolygon(arrow, new Rgba(Theme.WaterTop.R, Theme.WaterTop.G, Theme.WaterTop.B, 0.55f * ar));
                        }
                    }
                }
            }

            // 7) liquids straight from the cellular-automaton grid
            DrawLiquids(c, ox, oy, ts, t);

            // 8) click ripple
            if (ClickRipple > 0.01f)
            {
                float rr = (1f - ClickRipple) * 34f + 8f;
                c.StrokeCircle(ClickX, ClickY, rr, 3f, new Rgba(1f, 1f, 1f, 0.55f * ClickRipple));
            }

            // 9) floating texts
            for (int i = 0; i < Texts.Count; i++)
            {
                FloatText ft = Texts[i];
                float a = MathUtil.Clamp01(ft.Life / ft.MaxLife * 1.6f);
                float px = ox + ft.X * ts;
                float py = oy + (H - ft.Y) * ts;
                TextDraw.Draw(c, Fonts.Bold, ft.Text, px, py - 16f, new Rgba(ft.Color.R, ft.Color.G, ft.Color.B, a), 0.5f, TextAlign.Center, 0.5f * a, 1.6f);
            }

            // 10) field border highlights
            if (PoisonFlash > 0.01f)
            {
                c.StrokeCircle(FieldX + FieldW * 0.5f, FieldY + FieldH * 0.5f, 1f, 1f, new Rgba(0, 0, 0, 0));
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

        // ------------------------------------------------------------------
        //  Terrain cache: cave + brick walls + soil painted once per level.
        //  Soil is stored per cell (4x4 px) and patched where the brush digs.
        // ------------------------------------------------------------------

        void EnsureTerrain()
        {
            if (terrain != null && terrainW == Sim.Width && terrainH == Sim.Height) return;
            terrainW = Sim.Width; terrainH = Sim.Height;
            terrain = new Canvas(Sim.Width * Tile, Sim.Height * Tile);
            int W = Sim.Width, H = Sim.Height;
            float ts = Tile;
            int cw = Sim.CellW, ch = Sim.CellH;

            // 1) cave backdrop: one continuous vertical gradient with a faint grain
            int tw = terrain.W, th = terrain.H;
            byte[] px = terrain.Px;
            for (int yy = 0; yy < th; yy++)
            {
                float g = (float)yy / th;
                float r0 = Theme.Cave1.R + (Theme.Cave2.R - Theme.Cave1.R) * g;
                float g0 = Theme.Cave1.G + (Theme.Cave2.G - Theme.Cave1.G) * g;
                float b0 = Theme.Cave1.B + (Theme.Cave2.B - Theme.Cave1.B) * g;
                int row = yy * tw;
                for (int xx = 0; xx < tw; xx++)
                {
                    float n = (Noise.Hash(xx >> 1, yy >> 1, 131) - 0.5f) * 0.02f;
                    int o = (row + xx) * 4;
                    px[o] = ToB(r0 + n); px[o + 1] = ToB(g0 + n); px[o + 2] = ToB(b0 + n); px[o + 3] = 255;
                }
            }

            // 2) brick walls
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    if (Sim.Base[y * W + x] != CellBase.Wall) continue;
                    Art.DrawWallTile(terrain, x * (int)ts, (H - 1 - y) * (int)ts, x, H - 1 - y, (int)ts);
                }
            }
            // 3) wall lighting & outlines where a wall meets open space
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    if (Sim.Base[y * W + x] != CellBase.Wall) continue;
                    int wpx = x * (int)ts, wpy = (H - 1 - y) * (int)ts;
                    bool openUp = y + 1 < H && !IsWallTile(x, y + 1);
                    bool openDown = y - 1 < 0 || !IsWallTile(x, y - 1);
                    bool openLeft = x == 0 || !IsWallTile(x - 1, y);
                    bool openRight = x == W - 1 || !IsWallTile(x + 1, y);
                    if (openUp && y + 1 < H) terrain.FillRectGradient(wpx, wpy, wpx + ts, wpy + 10f, new Rgba(0.5f, 0.68f, 0.84f, 0.5f), new Rgba(0.5f, 0.68f, 0.84f, 0f));
                    if (openDown && y > 0) terrain.FillRectGradient(wpx, wpy + ts - 12f, wpx + ts, wpy + ts, new Rgba(0f, 0f, 0f, 0f), new Rgba(0f, 0f, 0f, 0.5f));
                    if (openLeft) terrain.FillRect(wpx, wpy, wpx + 2.5f, wpy + ts, new Rgba(0.04f, 0.08f, 0.11f, 0.8f));
                    if (openRight) terrain.FillRect(wpx + ts - 2.5f, wpy, wpx + ts, wpy + ts, new Rgba(0.04f, 0.08f, 0.11f, 0.8f));
                }
            }

            // 4) soil cells (Mat == Dirt) painted one by one
            for (int cy = 0; cy < ch; cy++)
            {
                for (int cx = 0; cx < cw; cx++)
                {
                    if (Sim.Mat[cy * cw + cx] == (byte)MatId.Dirt) PaintSoilCell(cx, cy);
                }
            }
        }

        bool IsWallTile(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Sim.Width || y >= Sim.Height) return true;
            return Sim.Base[y * Sim.Width + x] == CellBase.Wall;
        }

        /// <summary>Repaints one cell of the terrain picture: soil grain or the cave background.</summary>
        void PaintSoilCell(int cx, int cy)
        {
            if (terrain == null) return;
            int n = Simulation.CellsPerTile;
            int tx = cx / n, ty = cy / n;
            CellBase tile = Sim.Base[ty * Sim.Width + tx];
            if (tile == CellBase.Wall) return;                       // brick walls stay untouched
            int cw = Sim.CellW, ch = Sim.CellH;
            int cp = Simulation.CellPx;
            byte[] px = terrain.Px;
            int tw = terrain.W, th = terrain.H;
            int x0 = cx * cp, y0 = th - (cy + 1) * cp;
            byte[] m = Sim.Mat;
            bool soil = m[cy * cw + cx] == (byte)MatId.Dirt;
            bool up = cy + 1 < ch && m[(cy + 1) * cw + cx] == (byte)MatId.Dirt;
            bool down = cy > 0 && m[(cy - 1) * cw + cx] == (byte)MatId.Dirt;
            bool left = cx > 0 && m[cy * cw + cx - 1] == (byte)MatId.Dirt;
            bool right = cx + 1 < cw && m[cy * cw + cx + 1] == (byte)MatId.Dirt;
            // deeper soil is a bit darker, the topsoil lighter
            float depth = (float)cy / ch;
            float ton = 0.55f + 0.35f * (1f - depth);
            float cellNoise = Noise.Hash(cx, cy, 223);
            for (int py = 0; py < cp; py++)
            {
                int yy = y0 + py;
                if (yy < 0 || yy >= th) continue;
                float fy = (float)py / cp;
                int row = yy * tw;
                for (int pxi = 0; pxi < cp; pxi++)
                {
                    int xx = x0 + pxi;
                    if (xx < 0 || xx >= tw) continue;
                    int o = (row + xx) * 4;
                    if (!soil)
                    {
                        // cave background: same gradient as the backdrop + faint grain
                        float g = (float)yy / th;
                        float nz = (Noise.Hash(xx >> 1, yy >> 1, 131) - 0.5f) * 0.02f;
                        px[o] = ToB(Theme.Cave1.R + (Theme.Cave2.R - Theme.Cave1.R) * g + nz);
                        px[o + 1] = ToB(Theme.Cave1.G + (Theme.Cave2.G - Theme.Cave1.G) * g + nz);
                        px[o + 2] = ToB(Theme.Cave1.B + (Theme.Cave2.B - Theme.Cave1.B) * g + nz);
                        px[o + 3] = 255;
                        continue;
                    }
                    float grain = Noise.Hash(cx * 4 + pxi, cy * 4 + py, 211) * 0.16f + cellNoise * 0.22f;
                    float k = ton * 0.78f + grain;
                    float rr = Theme.DirtDark.R + (Theme.DirtLight.R - Theme.DirtDark.R) * k;
                    float rg = Theme.DirtDark.G + (Theme.DirtLight.G - Theme.DirtDark.G) * k;
                    float rb = Theme.DirtDark.B + (Theme.DirtLight.B - Theme.DirtDark.B) * k;
                    float fx = (float)pxi / cp;
                    // shaded / lit rims where the soil is exposed
                    if (!up) { float e = 1f - fy; e *= e; rr += 0.18f * e; rg += 0.14f * e; rb += 0.08f * e; }
                    if (!down) { float e = fy; e *= e; rr *= 1f - 0.45f * e; rg *= 1f - 0.45f * e; rb *= 1f - 0.45f * e; }
                    if (!left) { float e = 1f - fx; e *= e; rr *= 1f - 0.32f * e; rg *= 1f - 0.32f * e; rb *= 1f - 0.32f * e; }
                    if (!right) { float e = fx; e *= e; rr *= 1f - 0.32f * e; rg *= 1f - 0.32f * e; rb *= 1f - 0.32f * e; }
                    px[o] = ToB(rr); px[o + 1] = ToB(rg); px[o + 2] = ToB(rb); px[o + 3] = 255;
                }
            }
        }

        static byte ToB(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 1f) return 255;
            return (byte)(v * 255f + 0.5f);
        }

        /// <summary>Repaints a whole tile patch of the terrain picture (after that tile was dug out).</summary>
        void EraseTerrainTile(int tx, int ty)
        {
            if (terrain == null) return;
            int n = Simulation.CellsPerTile;
            int cx0 = tx * n, cy0 = ty * n;
            for (int cy = cy0 - 1; cy <= cy0 + n; cy++)
            {
                if (cy < 0 || cy >= Sim.CellH) continue;
                for (int cx = cx0 - 1; cx <= cx0 + n; cx++)
                {
                    if (cx < 0 || cx >= Sim.CellW) continue;
                    PaintSoilCell(cx, cy);
                }
            }
        }

        // ------------------------------------------------------------------
        //  Liquids: drawn straight from the cellular-automaton grid
        // ------------------------------------------------------------------

        void DrawLiquids(Canvas c, float ox, float oy, float ts, float t)
        {
            int cw = Sim.CellW, ch = Sim.CellH;
            int cp = Simulation.CellPx;
            int ix = (int)Math.Round(ox), iy = (int)Math.Round(oy);
            byte[] m = Sim.Mat;
            byte[] dst = c.Px;
            int W = c.W, H = c.H;
            int shimmer = (int)(t * 5f);
            for (int cy = 0; cy < ch; cy++)
            {
                int row = cy * cw;
                int yTop = iy + (ch - 1 - cy) * cp;
                if (yTop < 0 || yTop + cp > H) continue;
                for (int cx = 0; cx < cw; cx++)
                {
                    byte v = m[row + cx];
                    if (v != (byte)MatId.Water && v != (byte)MatId.Poison) continue;
                    int x0 = ix + cx * cp;
                    if (x0 < 0 || x0 + cp > W) continue;
                    bool poison = v == (byte)MatId.Poison;
                    bool open = cy + 1 >= ch || m[row + cw + cx] == 0;
                    float n = Noise.Hash(cx + shimmer, cy, poison ? 311 : 307);
                    float lift = open ? 0.32f : 0.04f + 0.10f * n;
                    Rgba top = poison ? Theme.PoisonTop : Theme.WaterTop;
                    Rgba bot = poison ? Theme.PoisonBottom : Theme.WaterBottom;
                    float rr = bot.R + (top.R - bot.R) * lift;
                    float rg = bot.G + (top.G - bot.G) * lift;
                    float rb = bot.B + (top.B - bot.B) * lift;
                    byte br = ToB(rr), bg = ToB(rg), bb = ToB(rb);
                    for (int py = 0; py < cp; py++)
                    {
                        int yy = yTop + py;
                        int o = (yy * W + x0) * 4;
                        byte r = br, g = bg, b2 = bb;
                        if (open && py == 0)
                        {
                            // bright surface line
                            r = ToB(MathUtil.Min(1f, rr + 0.3f)); g = ToB(MathUtil.Min(1f, rg + 0.3f)); b2 = ToB(MathUtil.Min(1f, rb + 0.3f));
                        }
                        else if (py == cp - 1)
                        {
                            r = ToB(MathUtil.Max(0f, rr - 0.07f)); g = ToB(MathUtil.Max(0f, rg - 0.07f)); b2 = ToB(MathUtil.Max(0f, rb - 0.07f));
                        }
                        else if (py == 0)
                        {
                            r = ToB(MathUtil.Min(1f, rr + 0.06f)); g = ToB(MathUtil.Min(1f, rg + 0.06f)); b2 = ToB(MathUtil.Min(1f, rb + 0.06f));
                        }
                        for (int pxi = 0; pxi < cp; pxi++)
                        {
                            dst[o] = r; dst[o + 1] = g; dst[o + 2] = b2; dst[o + 3] = 255;
                            o += 4;
                        }
                    }
                }
            }
        }

        void DrawParticles(Canvas c, float shakeX, float shakeY)
        {
            int H = Sim.Height;
            float ts = Tile;
            for (int i = 0; i < Particles.Count; i++)
            {
                Particle p = Particles[i];
                float a = MathUtil.Clamp01(p.Life / p.MaxLife * 1.5f);
                float px = FieldX + shakeX + p.X * ts;
                float py = FieldY + shakeY + (H - p.Y) * ts;
                float sz = p.Size * ts;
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
        //  HUD
        // ------------------------------------------------------------------

        void DrawHud(Canvas c, float time, bool touchMode, bool paused)
        {
            float barY = 31f;
            // --- left: water gauge ---
            DrawGauge(c, FieldX + 14f, barY, 236f, 22f, time);
            // level name next to the gauge
            string title = Def.Name;
            float tx = FieldX + 14f + 236f + 30f;
            c.FillRoundedRect(tx + 102f, barY, 112f, 21f, 11f, new Rgba(0f, 0f, 0f, 0.3f));
            c.FillRoundedRect(tx + 100f, barY - 1f, 110f, 20f, 10f, new Rgba(0.1f, 0.2f, 0.27f, 0.94f));
            TextDraw.Draw(c, Fonts.Bold, title, tx + 100f, barY - 15f, Theme.TextLight, 0.52f, TextAlign.Center, 0.3f, 1.4f);

            // --- right: collectible counters, placed left of the HUD buttons ---
            float rightEdge = FieldX + FieldW - 146f;   // 146 px reserved for the two round HUD buttons
            float bump = 1f + 0.28f * IconBump * MathUtil.Sin(IconBump * MathUtil.Pi);
            float cur = rightEdge;
            if (Sim.DucksTotal > 0)
            {
                string dtxt = Sim.DucksCollected + "/" + Sim.DucksTotal;
                int tw = Fonts.Bold.MeasureWidth(dtxt, 0.58f);
                TextDraw.Draw(c, Fonts.Bold, dtxt, cur, barY - 15f, Theme.TextLight, 0.58f, TextAlign.Right, 0.4f, 1.6f);
                cur -= tw + 22f;
                Ui.DrawIcon(c, IconId.Duck, cur, barY, 32f * bump, Sim.DucksCollected > 0 ? new Rgba(1f, 0.86f, 0.25f) : new Rgba(0.78f, 0.83f, 0.87f), time);
                cur -= 46f;
            }
            if (Sim.ItemsTotal > 0)
            {
                string itxt = Sim.ItemsCollected + "/" + Sim.ItemsTotal;
                int tw = Fonts.Bold.MeasureWidth(itxt, 0.58f);
                TextDraw.Draw(c, Fonts.Bold, itxt, cur, barY - 15f, Theme.TextLight, 0.58f, TextAlign.Right, 0.4f, 1.6f);
                cur -= tw + 22f;
                Ui.DrawIcon(c, IconId.Gear, cur, barY, 32f * bump, new Rgba(1f, 0.84f, 0.25f), time);
                cur -= 46f;
            }
            // time counter
            string tt = App.FormatTime(Sim.Time);
            TextDraw.Draw(c, Fonts.Bold, tt, cur, barY - 15f, new Rgba(0.82f, 0.92f, 0.98f, 0.95f), 0.56f, TextAlign.Right, 0.4f, 1.6f);
        }

        void DrawGauge(Canvas c, float x, float y, float w, float h, float time)
        {
            // water in bath gauge
            float fill01 = Sim.BathFill();
            c.FillRoundedRect(x + w * 0.5f, y + 2f, w * 0.5f + 4f, h * 0.5f + 4f, h * 0.5f + 2f, new Rgba(0f, 0f, 0f, 0.35f));
            c.FillRoundedRect(x + w * 0.5f, y + 1f, w * 0.5f + 2.5f, h * 0.5f + 2.5f, h * 0.5f + 2f, new Rgba(0.05f, 0.1f, 0.14f));
            c.FillRoundedRect(x + w * 0.5f, y, w * 0.5f, h * 0.5f, h * 0.5f, new Rgba(0.11f, 0.2f, 0.28f));
            float innerW = (w - 6f) * fill01;
            if (innerW > 2f)
            {
                float hw = innerW * 0.5f;
                c.FillRoundedRect(x + 3f + hw, y, hw, h * 0.5f - 3f, h * 0.5f - 2f, Theme.WaterBottom);
                c.FillRoundedRect(x + 3f + hw, y - 2.5f, MathUtil.Max(0f, hw - 1f), h * 0.5f - 7f, h * 0.5f - 4f, Theme.WaterTop);
                // wave shimmer
                float sx = x + 3f + innerW - 18f + MathUtil.Sin(time * 3f) * 4f;
                c.FillRoundedRect(sx, y - 2f, 8f, 2.2f, 2f, new Rgba(1f, 1f, 1f, 0.55f));
            }
            // droplet icon
            Ui.DrawIcon(c, IconId.Droplet, x - 2f, y, 30f, Theme.WaterTop, time);
            // text value
            string txt = ((int)MathUtil.Min(Sim.CollectedWater, Sim.NeedWater + 99f)) + " / " + (int)Sim.NeedWater;
            TextDraw.Draw(c, Fonts.Bold, txt, x + w - 6f, y - 14f, new Rgba(1f, 1f, 1f, 0.95f), 0.5f, TextAlign.Right, 0.75f, 1.6f);
            // poison contamination marker
            if (Sim.BathPoison > 0.001f)
            {
                float pa = MathUtil.Min(1f, Sim.BathPoison / Simulation.BathPoisonTolerance);
                c.FillRoundedRect(x + w * 0.5f, y + h * 0.5f + 3f, w * 0.5f + 1f, 2f, 1.5f, new Rgba(0.6f, 0.15f, 0.9f, 0.3f + 0.5f * pa));
            }
            // hint text underneath while visible
            if (ShowHint && HintAlpha > 0.02f && !string.IsNullOrEmpty(Def.Hint))
            {
                // drawn by App in the bottom bar instead
            }
        }
    }
}

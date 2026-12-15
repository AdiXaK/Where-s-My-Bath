// Cellular-automaton game world + all gameplay rules. Pure C# (no UnityEngine).
//
// The world is a falling-sand automaton: the whole level is one grid of cells
// (one map character = one cell), every cell holds exactly one material:
// air, dirt (diggable), brick, rock, water or poison.  There are no tiles:
// digging removes individual dirt cells, liquids move cell by cell (fall,
// slide diagonally, run sideways with a little momentum), water touching
// poison turns into poison, and the fixtures (faucet, drain, sources, ducks)
// are just marked cells of the same grid.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public enum SimState { Playing = 0, Won = 1, Lost = 2 }

    public enum LoseReason { None = 0, PoisonInBath = 1, NotEnoughWater = 2 }

    /// <summary>Material stored in one cellular-automaton cell.</summary>
    public enum MatId : byte
    {
        Air = 0,
        Dirt = 1,
        Brick = 2,
        Water = 3,
        Poison = 4,
        Rock = 5,
    }

    /// <summary>Gameplay role of a cell (marker, does not change the material).</summary>
    public enum SpecialId : byte
    {
        None = 0,
        Faucet = 1,         // 'B' consumes water: it is collected into the bath
        Drain = 2,          // 'D' consumes any liquid (wasted)
        WaterSource = 3,    // 'S' emits water
        PoisonSource = 4,   // 'P' emits poison
        Room = 5,           // 'b' bath room zone (scenery)
    }

    public enum SimEventType
    {
        Dig = 0,
        DigItem = 1,
        WaterCollected = 2,
        DuckCollected = 3,
        DuckRuined = 4,
        PoisonInBath = 6,
        Win = 7,
        Lose = 8,
        DrainWater = 9,
        DuckFilling = 10,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public float X, Y;        // cell coordinates (x right, y up)
        public float Value;
        public int CellX, CellY;
    }

    /// <summary>A rubber duck sitting in its diamond pocket inside the dirt.</summary>
    public sealed class Duck
    {
        public int Cx, Cy;                 // pocket centre (cells)
        public float Radius = Simulation.DuckPocketRadius;
        public float Drink;                // water cells absorbed so far
        public int State;                  // 0 waiting, 1 collected, 2 ruined
        public float Fill { get { return MathUtil.Clamp01(Drink / Simulation.DuckNeedCells); } }
    }

    public sealed class Simulation
    {
        // --- grid / gameplay tuning -----------------------------------------
        public const float StepDt = 1f / 60f;
        public const int CellPx = 4;             // virtual pixels per cell (render hint)
        public const int CellsPerDrop = 24;      // cells of water in one drop (gameplay unit)

        public const int WaterEmitPerStep = 4;   // cells emitted per step by one S cell
        public const int PoisonEmitPerStep = 3;
        public const float DuckPickRadius = 4.8f;// water this close to the duck centre is drunk
        public const int DuckNeedCells = 30;     // water cells that fill one duck
        public const int DuckDrinkPerStep = 5;   // max cells a duck drinks per step
        public const int DuckRuinCells = 4;      // poison cells in the pocket ruin the duck
        public const float DuckPocketRadius = 7.6f; // diamond pocket radius in cells
        public const float BathPoisonTolerance = 0.25f; // drops of poison the faucet tolerates

        public readonly int Width;
        public readonly int Height;
        public readonly int CellCount;    // Width * Height cells
        public readonly LevelDef Def;

        // --- cellular-automaton grid ----------------------------------------
        public readonly byte[] Mat;       // MatId per cell, index = y * Width + x (y up)
        public readonly byte[] Special;   // Special per cell
        public readonly byte[] Zone;      // 0 none, 1 duck pocket (render hint)
        public readonly byte[] item;      // 1 = buried collectible in this dirt cell
        readonly byte[] moved;            // scratch: cell already moved this step
        readonly byte[] flowDir;          // liquid momentum: 0 none, 1 right, 2 left
        readonly float[] sourceBudget;    // water/poison cells still to emit, per source cell
        readonly List<int> sourceCells = new List<int>(4);

        public readonly List<Duck> Ducks = new List<Duck>(4);

        float collectedCells;
        public float BathPoison;          // drops
        public float WastedWater;         // drops (poison contamination, drains)
        public float DrainedPoison;       // drops
        public int DucksCollected;
        public int DucksRuined;
        public int DucksTotal;
        public int ItemsCollected;
        public int ItemsTotal;

        public float Time;
        public int Steps;
        public float BathActivity;
        public float TimeSinceBathWater = 99f;
        public float PoisonPulse;
        public float LastPickX, LastPickY;

        public SimState State = SimState.Playing;
        public LoseReason LoseReason = LoseReason.None;

        // digging feedback for the view (dust / sound)
        public int DugPending;
        public float LastDugX, LastDugY;   // cell coordinates

        public readonly List<SimEvent> Events = new List<SimEvent>(64);

        public Simulation(LevelDef def)
        {
            Def = def;
            Width = def.Width;
            Height = def.Height;
            CellCount = Width * Height;

            Mat = new byte[CellCount];
            Special = new byte[CellCount];
            Zone = new byte[CellCount];
            item = new byte[CellCount];
            moved = new byte[CellCount];
            flowDir = new byte[CellCount];
            sourceBudget = new float[CellCount];

            int waterSources = 0, poisonSources = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = def.CellAt(x, y);
                    int i = y * Width + x;
                    switch (c)
                    {
                        case '#': Mat[i] = (byte)MatId.Brick; break;
                        case 'R': Mat[i] = (byte)MatId.Rock; break;
                        case ' ': Mat[i] = (byte)MatId.Dirt; break;
                        case '.': Mat[i] = (byte)MatId.Air; break;
                        case 'w': Mat[i] = (byte)MatId.Water; break;
                        case 'p': Mat[i] = (byte)MatId.Poison; break;
                        case 'B': Special[i] = (byte)SpecialId.Faucet; break;
                        case 'b': Special[i] = (byte)SpecialId.Room; Zone[i] = 2; break;
                        case 'D': Special[i] = (byte)SpecialId.Drain; break;
                        case 'S': Special[i] = (byte)SpecialId.WaterSource; waterSources++; sourceCells.Add(i); break;
                        case 'P': Special[i] = (byte)SpecialId.PoisonSource; poisonSources++; sourceCells.Add(i); break;
                        case '*':
                            {
                                var d = new Duck();
                                d.Cx = x; d.Cy = y;
                                Ducks.Add(d);
                                DucksTotal++;
                                break;
                            }
                        case 'O': Mat[i] = (byte)MatId.Dirt; item[i] = 1; ItemsTotal++; break;
                        default: Mat[i] = (byte)MatId.Air; break;
                    }
                }
            }

            // Source budgets (in cells; the level value is given in drops).
            if (waterSources > 0)
            {
                float total = (def.SourceBudget > 0f ? def.SourceBudget : 20f) * CellsPerDrop;
                float share = total / waterSources;
                for (int k = 0; k < sourceCells.Count; k++)
                    if (Special[sourceCells[k]] == (byte)SpecialId.WaterSource) sourceBudget[sourceCells[k]] = share;
            }
            if (poisonSources > 0)
            {
                float total = (def.PoisonBudget > 0f ? def.PoisonBudget : 12f) * CellsPerDrop;
                float share = total / poisonSources;
                for (int k = 0; k < sourceCells.Count; k++)
                    if (Special[sourceCells[k]] == (byte)SpecialId.PoisonSource) sourceBudget[sourceCells[k]] = share;
            }

            // Carve the diamond pockets around the ducks (air + teal zone marker).
            for (int k = 0; k < Ducks.Count; k++)
            {
                Duck d = Ducks[k];
                int r = (int)Math.Ceiling(d.Radius);
                for (int yy = d.Cy - r; yy <= d.Cy + r; yy++)
                {
                    if (yy < 0 || yy >= Height) continue;
                    for (int xx = d.Cx - r; xx <= d.Cx + r; xx++)
                    {
                        if (xx < 0 || xx >= Width) continue;
                        if (Math.Abs(xx - d.Cx) + Math.Abs(yy - d.Cy) > d.Radius) continue;
                        int i = yy * Width + xx;
                        if (Mat[i] == (byte)MatId.Dirt) Mat[i] = (byte)MatId.Air;
                        Zone[i] = 1;
                    }
                }
            }

            if (def.StartWater > 0f) collectedCells = def.StartWater * CellsPerDrop;
        }

        // ---------------------------------------------------------------
        //  Queries
        // ---------------------------------------------------------------

        public int Idx(int x, int y) { return y * Width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>Whether the cell blocks fluids (anything except air). Out of bounds counts as solid.</summary>
        public bool IsSolidCell(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return true;
            return Mat[y * Width + x] != (byte)MatId.Air;
        }

        public float NeedWater { get { return Def.NeedWater; } }
        public float NeedCells { get { return Def.NeedWater * CellsPerDrop; } }
        public float CollectedWater { get { return collectedCells / CellsPerDrop; } }
        public int DropsCollected { get { return (int)(collectedCells / CellsPerDrop); } }

        /// <summary>Drops collected beyond the required amount (overflow bonus).</summary>
        public int ExtraDrops
        {
            get
            {
                int e = (int)((collectedCells - NeedCells) / CellsPerDrop);
                return e > 0 ? e : 0;
            }
        }

        public int DuckBonus { get { return DucksCollected * 100; } }
        public int OverflowBonus { get { return ExtraDrops * 100; } }

        public int TimeBonus
        {
            get
            {
                float par = Def.ParTime > 0f ? Def.ParTime : 60f;
                float f = (par - Time) / par;
                if (f <= 0f) return 0;
                return (int)(f * 100f) * 10;
            }
        }

        public int Score { get { return TimeBonus + DuckBonus + OverflowBonus; } }

        /// <summary>Praise shown on the results curtain ("Excellent!" in the original).</summary>
        public string Rating
        {
            get
            {
                int s = Score;
                if (s >= 1100) return "Превосходно!";
                if (s >= 400) return "Отлично!";
                if (s >= 150) return "Здорово!";
                return "Неплохо!";
            }
        }

        /// <summary>Centre of a cell in cell coordinates.</summary>
        public static float CellCenterX(int cx) { return cx + 0.5f; }
        public static float CellCenterY(int cy) { return cy + 0.5f; }

        // ---------------------------------------------------------------
        //  Digging (cell granularity: the brush removes dirt cells)
        // ---------------------------------------------------------------

        /// <summary>Digs all dirt cells whose centre lies within radius (cells) of pos (cell coordinates, y up).</summary>
        public int DigCircle(Vec2 pos, float radius)
        {
            if (State != SimState.Playing) return 0;
            int count = DigCircleCells(pos.X, pos.Y, radius);
            if (count > 0)
            {
                LastDugX = pos.X; LastDugY = pos.Y;
                SimEvent ev = new SimEvent();
                ev.Type = SimEventType.Dig;
                ev.X = pos.X; ev.Y = pos.Y; ev.Value = count;
                ev.CellX = (int)pos.X; ev.CellY = (int)pos.Y;
                Events.Add(ev);
            }
            return count;
        }

        /// <summary>Digs along the segment a-b (cell coordinates) with a round brush of the given radius (cells).</summary>
        public int DigSegment(Vec2 a, Vec2 b, float radius)
        {
            if (State != SimState.Playing) return 0;
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            int steps = (int)Math.Ceiling(dist / MathUtil.Max(0.5f, radius * 0.45f));
            if (steps < 1) steps = 1;
            int count = 0;
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps;
                count += DigCircleCells(a.X + dx * t, a.Y + dy * t, radius);
            }
            if (count > 0)
            {
                LastDugX = b.X; LastDugY = b.Y;
                SimEvent ev = new SimEvent();
                ev.Type = SimEventType.Dig;
                ev.X = b.X; ev.Y = b.Y; ev.Value = count;
                ev.CellX = (int)b.X; ev.CellY = (int)b.Y;
                Events.Add(ev);
            }
            return count;
        }

        int DigCircleCells(float ccx, float ccy, float rCells)
        {
            int count = 0;
            int x0 = (int)Math.Floor(ccx - rCells), x1 = (int)Math.Ceiling(ccx + rCells);
            int y0 = (int)Math.Floor(ccy - rCells), y1 = (int)Math.Ceiling(ccy + rCells);
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 >= Width) x1 = Width - 1;
            if (y1 >= Height) y1 = Height - 1;
            float r2 = rCells * rCells;
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f) - ccy;
                int row = y * Width;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f) - ccx;
                    if (dx * dx + dy * dy > r2) continue;
                    int idx = row + x;
                    if (Mat[idx] != (byte)MatId.Dirt) continue;
                    Mat[idx] = (byte)MatId.Air;
                    if (flowDir[idx] != 0) flowDir[idx] = 0;
                    DugPending++;
                    count++;
                    if (item[idx] != 0)
                    {
                        item[idx] = 0;
                        ItemsCollected++;
                        SimEvent ev = new SimEvent();
                        ev.Type = SimEventType.DigItem;
                        ev.X = x + 0.5f; ev.Y = y + 0.5f;
                        ev.CellX = x; ev.CellY = y;
                        Events.Add(ev);
                    }
                }
            }
            return count;
        }

        // ---------------------------------------------------------------
        //  Simulation
        // ---------------------------------------------------------------

        void EmitSources()
        {
            if (sourceCells.Count == 0) return;
            for (int k = 0; k < sourceCells.Count; k++)
            {
                int s = sourceCells[k];
                float b = sourceBudget[s];
                if (b <= 0f) continue;
                byte sp = Special[s];
                byte mat = sp == (byte)SpecialId.WaterSource ? (byte)MatId.Water : (byte)MatId.Poison;
                int rate = sp == (byte)SpecialId.WaterSource ? WaterEmitPerStep : PoisonEmitPerStep;
                int sx = s % Width, sy = s / Width;
                int placed = 0;
                int rot = (Steps + k * 3) & 7;
                for (int r = 0; r < 8 && placed < rate && b > 0f; r++)
                {
                    int dir = (r + rot) & 7;
                    int dx = (dir == 0 || dir == 4) ? 0 : (dir < 4 ? 1 : -1);
                    int dy = (dir == 2 || dir == 6) ? 0 : (dir < 2 || dir == 7 ? -1 : 1);
                    if (dir == 1 || dir == 3) dy = -1;
                    if (dir == 5 || dir == 7) dy = 1;
                    if (dir == 0 || dir == 1 || dir == 7) dx = -1;
                    if (dir == 3 || dir == 4 || dir == 5) dx = 1;
                    int nx = sx + dx, ny = sy + dy;
                    if (!InBounds(nx, ny)) continue;
                    int ni = ny * Width + nx;
                    if (Mat[ni] != (byte)MatId.Air || Special[ni] != 0) continue;
                    Mat[ni] = mat;
                    placed++;
                    b -= 1f;
                }
                sourceBudget[s] = b > 0f ? b : 0f;
            }
        }

        /// <summary>
        /// One falling-sand pass over the whole grid.  A liquid cell tries, in
        /// order: fall (up to 4 cells at once), slide diagonally, run sideways
        /// along its momentum (up to 4 cells), run against it (then it bounces).
        /// A cell only moves once per step.
        /// </summary>
        void FluidPass()
        {
            const int FallMax = 4;
            const int RunMax = 4;
            Array.Clear(moved, 0, CellCount);
            int w = Width, h = Height;
            byte[] m = Mat;
            byte[] mv = moved;
            byte[] dr = flowDir;
            bool leftFirst = (Steps & 1) == 0;
            for (int cy = 0; cy < h; cy++)
            {
                int row = cy * w;
                int below = row - w;
                for (int k = 0; k < w; k++)
                {
                    int cx = leftFirst ? k : (w - 1 - k);
                    int idx = row + cx;
                    if (mv[idx] != 0) continue;
                    byte v = m[idx];
                    if (v != (byte)MatId.Water && v != (byte)MatId.Poison) continue;

                    int d = dr[idx]; // 0 none, 1 right, 2 left
                    if (cy > 0)
                    {
                        int di = below + cx;
                        if (m[di] == 0 && mv[di] == 0)
                        {
                            // fall as far as possible so the stream keeps a constant speed
                            int fy = cy - 1, fi = di;
                            for (int s = 0; s < FallMax - 1 && fy > 0; s++)
                            {
                                int ni = fi - w;
                                if (m[ni] != 0 || mv[ni] != 0 || Special[ni] != 0) break;
                                fi = ni; fy--;
                            }
                            m[fi] = v; m[idx] = 0; mv[fi] = 1;
                            if (d != 0) dr[fi] = (byte)d;
                            continue;
                        }
                        // diagonal slide, momentum side first
                        int p1 = d == 2 ? -1 : 1;
                        int sx = cx + p1;
                        int diag = -1;
                        if (sx >= 0 && sx < w)
                        {
                            int t = below + sx;
                            if (m[t] == 0 && mv[t] == 0) diag = t;
                        }
                        if (diag < 0)
                        {
                            sx = cx - p1;
                            if (sx >= 0 && sx < w)
                            {
                                int t = below + sx;
                                if (m[t] == 0 && mv[t] == 0) diag = t;
                            }
                        }
                        if (diag >= 0)
                        {
                            m[diag] = v; m[idx] = 0; mv[diag] = 1;
                            if (d != 0) dr[diag] = (byte)d;
                            continue;
                        }
                    }

                    // sideways: keep / pick momentum direction
                    if (d == 0)
                    {
                        d = Noise.Hash(cx, cy + Steps * 7, 11) > 0.5f ? 1 : 2;
                    }
                    int movedDir = 0;
                    for (int pass = 0; pass < 2 && movedDir == 0; pass++)
                    {
                        int dir = pass == 0 ? d : 3 - d;
                        int step = dir == 1 ? 1 : -1;
                        int nx = cx, ni = idx, run = 0;
                        while (run < RunMax)
                        {
                            int nx2 = nx + step;
                            if (nx2 < 0 || nx2 >= w) break;
                            int ni2 = idx + (nx2 - cx);
                            if (m[ni2] != 0 || mv[ni2] != 0 || Special[ni2] != 0) break;
                            nx = nx2; ni = ni2; run++;
                        }
                        if (run > 0)
                        {
                            m[ni] = v; m[idx] = 0; mv[ni] = 1; dr[ni] = (byte)dir;
                            movedDir = dir;
                        }
                    }
                    if (movedDir == 0) dr[idx] = (byte)(3 - d); // blocked both ways: bounce next step
                }
            }
        }

        /// <summary>Clean water touching poison turns into poison.</summary>
        void Contaminate()
        {
            int w = Width, h = Height;
            byte[] m = Mat;
            int converted = 0;
            Array.Clear(moved, 0, CellCount);
            byte[] mk = moved;
            for (int cy = 0; cy < h; cy++)
            {
                int row = cy * w;
                for (int cx = 0; cx < w; cx++)
                {
                    int i = row + cx;
                    if (m[i] != (byte)MatId.Water) continue;
                    bool touch = false;
                    if (cx > 0 && m[i - 1] == (byte)MatId.Poison) touch = true;
                    else if (cx + 1 < w && m[i + 1] == (byte)MatId.Poison) touch = true;
                    else if (cy > 0 && m[i - w] == (byte)MatId.Poison) touch = true;
                    else if (cy + 1 < h && m[i + w] == (byte)MatId.Poison) touch = true;
                    if (touch) { mk[i] = 1; converted++; }
                }
            }
            if (converted == 0) return;
            for (int i = 0; i < CellCount; i++)
            {
                if (mk[i] != 0) m[i] = (byte)MatId.Poison;
            }
            WastedWater += (float)converted / CellsPerDrop;
        }

        void ProcessInteractions()
        {
            int w = Width;
            // --- faucet cells swallow water (counts for the level); poison ruins the bath
            int wIn = 0, pIn = 0;
            float fxs = 0f, fys = 0f;
            for (int i = 0; i < CellCount; i++)
            {
                if (Special[i] != (byte)SpecialId.Faucet) continue;
                byte mm = Mat[i];
                if (mm == (byte)MatId.Water)
                {
                    Mat[i] = (byte)MatId.Air; wIn++;
                    fxs += i % w + 0.5f; fys += i / w + 0.5f;
                }
                else if (mm == (byte)MatId.Poison)
                {
                    Mat[i] = (byte)MatId.Air; pIn++;
                    fxs += i % w + 0.5f; fys += i / w + 0.5f;
                }
            }
            if (wIn > 0 && State == SimState.Playing)
            {
                collectedCells += wIn;
                TimeSinceBathWater = 0f;
                BathActivity += (float)wIn / CellsPerDrop;
                LastPickX = fxs / wIn; LastPickY = fys / wIn;
                if (wIn >= 2)
                {
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.WaterCollected;
                    ev.X = fxs / wIn; ev.Y = fys / wIn; ev.Value = (float)wIn / CellsPerDrop;
                    Events.Add(ev);
                }
            }
            if (pIn > 0 && State == SimState.Playing)
            {
                bool wasUnder = BathPoison <= BathPoisonTolerance;
                BathPoison += (float)pIn / CellsPerDrop;
                PoisonPulse = 1f;
                if (pIn >= 4 || (wasUnder && BathPoison > BathPoisonTolerance))
                {
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.PoisonInBath;
                    ev.X = fxs / (wIn + pIn); ev.Y = fys / (wIn + pIn); ev.Value = (float)pIn / CellsPerDrop;
                    Events.Add(ev);
                }
                if (BathPoison > BathPoisonTolerance) Lose(LoseReason.PoisonInBath);
            }

            // --- drains swallow any liquid
            int dw = 0, dp = 0;
            float dxs = 0f, dys = 0f;
            for (int i = 0; i < CellCount; i++)
            {
                if (Special[i] != (byte)SpecialId.Drain) continue;
                byte mm = Mat[i];
                if (mm == (byte)MatId.Water) { Mat[i] = (byte)MatId.Air; dw++; dxs += i % w + 0.5f; dys += i / w + 0.5f; }
                else if (mm == (byte)MatId.Poison) { Mat[i] = (byte)MatId.Air; dp++; dxs += i % w + 0.5f; dys += i / w + 0.5f; }
            }
            if (dw > 0)
            {
                WastedWater += (float)dw / CellsPerDrop;
                if (dw >= 7 && Steps % 5 == 0)
                {
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.DrainWater;
                    ev.X = dxs / dw; ev.Y = dys / dw; ev.Value = (float)dw / CellsPerDrop;
                    Events.Add(ev);
                }
            }
            if (dp > 0) DrainedPoison += (float)dp / CellsPerDrop;

            // --- ducks drink water from their pocket and are ruined by poison
            for (int k = 0; k < Ducks.Count; k++)
            {
                Duck d = Ducks[k];
                if (d.State != 0) continue;
                float r = DuckPickRadius;
                int x0 = (int)Math.Floor(d.Cx + 0.5f - r), x1 = (int)Math.Ceiling(d.Cx + 0.5f + r);
                int y0 = (int)Math.Floor(d.Cy + 0.5f - r), y1 = (int)Math.Ceiling(d.Cy + 0.5f + r);
                if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0;
                if (x1 >= Width) x1 = Width - 1; if (y1 >= Height) y1 = Height - 1;
                float ccx = d.Cx + 0.5f, ccy = d.Cy + 0.5f;
                float r2 = r * r;
                int wCells = 0, pCells = 0;
                for (int yy = y0; yy <= y1; yy++)
                {
                    int row = yy * Width;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        float ddx = xx + 0.5f - ccx, ddy = yy + 0.5f - ccy;
                        if (ddx * ddx + ddy * ddy > r2) continue;
                        byte mm = Mat[row + xx];
                        if (mm == (byte)MatId.Water) wCells++;
                        else if (mm == (byte)MatId.Poison) pCells++;
                    }
                }
                if (pCells >= DuckRuinCells)
                {
                    d.State = 2;
                    DucksRuined++;
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.DuckRuined;
                    ev.X = ccx; ev.Y = ccy;
                    Events.Add(ev);
                    continue;
                }
                if (wCells <= 0) continue;
                int need = DuckNeedCells - (int)(d.Drink + 0.5f);
                int take = Math.Min(Math.Min(wCells, DuckDrinkPerStep), need);
                if (take <= 0) continue;
                int removed = 0;
                for (int yy = y0; yy <= y1 && removed < take; yy++)
                {
                    int row = yy * Width;
                    for (int xx = x0; xx <= x1 && removed < take; xx++)
                    {
                        float ddx = xx + 0.5f - ccx, ddy = yy + 0.5f - ccy;
                        if (ddx * ddx + ddy * ddy > r2) continue;
                        if (Mat[row + xx] == (byte)MatId.Water) { Mat[row + xx] = (byte)MatId.Air; removed++; }
                    }
                }
                d.Drink += removed;
                if (d.Drink >= DuckNeedCells)
                {
                    d.Drink = DuckNeedCells;
                    d.State = 1;
                    DucksCollected++;
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.DuckCollected;
                    ev.X = ccx; ev.Y = ccy;
                    Events.Add(ev);
                }
            }
        }

        void Lose(LoseReason reason)
        {
            if (State != SimState.Playing) return;
            State = SimState.Lost;
            LoseReason = reason;
            SimEvent ev = new SimEvent();
            ev.Type = SimEventType.Lose;
            ev.Value = (float)(int)reason;
            Events.Add(ev);
        }

        /// <summary>Advances the simulation by one fixed step (1/60 s).</summary>
        public void Step()
        {
            if (State != SimState.Playing) return;
            Steps++;
            Time += StepDt;

            EmitSources();
            FluidPass();
            Contaminate();
            ProcessInteractions();

            if (State != SimState.Playing) return;

            TimeSinceBathWater += StepDt;
            if (BathActivity > 0f) BathActivity = MathUtil.Max(0f, BathActivity - StepDt * 0.35f);
            if (PoisonPulse > 0f) PoisonPulse = MathUtil.Max(0f, PoisonPulse - StepDt * 0.8f);

            // Win check
            if (collectedCells >= NeedCells - 0.001f)
            {
                State = SimState.Won;
                SimEvent ev = new SimEvent();
                ev.Type = SimEventType.Win;
                Events.Add(ev);
                return;
            }
            // Lose check: no water can ever arrive any more
            if (RemainingWaterSupplyCells() + 0.0005f < NeedCells - collectedCells)
            {
                Lose(LoseReason.NotEnoughWater);
            }
        }

        /// <summary>Water that can still reach the faucet: liquid in the grid + source budgets (cells).</summary>
        public float RemainingWaterSupplyCells()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++)
            {
                if (m[i] == (byte)MatId.Water) cells++;
            }
            float budget = 0f;
            for (int k = 0; k < sourceCells.Count; k++)
            {
                int s = sourceCells[k];
                if (Special[s] == (byte)SpecialId.WaterSource) budget += sourceBudget[s];
            }
            return cells + budget;
        }

        /// <summary>Water still available: in the grid + not yet emitted by sources (drops).</summary>
        public float RemainingWaterSupply() { return RemainingWaterSupplyCells() / CellsPerDrop; }

        public float RemainingWaterInGrid()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++) if (m[i] == (byte)MatId.Water) cells++;
            return (float)cells / CellsPerDrop;
        }

        public float RemainingPoisonInGrid()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++) if (m[i] == (byte)MatId.Poison) cells++;
            return (float)cells / CellsPerDrop;
        }

        public bool AnyWaterSourceActive()
        {
            for (int k = 0; k < sourceCells.Count; k++)
            {
                int s = sourceCells[k];
                if (Special[s] == (byte)SpecialId.WaterSource && sourceBudget[s] > 0f) return true;
            }
            return false;
        }

        public bool AnyPoisonSourceActive()
        {
            for (int k = 0; k < sourceCells.Count; k++)
            {
                int s = sourceCells[k];
                if (Special[s] == (byte)SpecialId.PoisonSource && sourceBudget[s] > 0f) return true;
            }
            return false;
        }

        /// <summary>Water/poison left in a source cell (drops), 0 when not a source.</summary>
        public float SourceBudget(int cellIndex)
        {
            byte sp = Special[cellIndex];
            if (sp == (byte)SpecialId.WaterSource || sp == (byte)SpecialId.PoisonSource) return sourceBudget[cellIndex] / CellsPerDrop;
            return 0f;
        }

        /// <summary>Count of a material in the grid (cells).</summary>
        public int CountMat(MatId mat)
        {
            int n = 0;
            byte[] m = Mat; byte v = (byte)mat;
            for (int i = 0; i < CellCount; i++) if (m[i] == v) n++;
            return n;
        }

        /// <summary>1..3 stars when the level is won, 0 otherwise.</summary>
        public int GetStars()
        {
            if (State != SimState.Won) return 0;
            int stars = 1;
            if (DucksTotal == 0 || DucksCollected >= DucksTotal) stars++;
            if (ItemsTotal == 0 || ItemsCollected >= ItemsTotal) stars++;
            return stars;
        }

        /// <summary>Progress of the bath 0..1.</summary>
        public float BathFill() { return MathUtil.Clamp01(CollectedWater / NeedWater); }
    }
}

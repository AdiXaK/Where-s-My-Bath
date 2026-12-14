// Sandbox-style cellular automaton for the game world + all gameplay rules.
// Pure C# (no UnityEngine) so it is testable in the headless harness.
//
// Every level tile (48x48 px on the virtual 1280x720 canvas) is split into
// 12x12 cells of 4x4 px, so the world grid is 264x156 = 41184 cells.  Every
// cell holds one material: air, soil (static earth that is removed cell by
// cell with the digging brush), brick wall, water or poison.  Liquids follow
// classic falling-sand rules with a little horizontal "momentum": they fall,
// slide diagonally, then run sideways, bounce off walls and level out - so
// water pours through carved tunnels, drips, splashes and pools like in
// particle sandbox games.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public enum SimState { Playing = 0, Won = 1, Lost = 2 }

    public enum LoseReason { None = 0, PoisonInBath = 1, NotEnoughWater = 2 }

    public enum CellBase : byte
    {
        Empty = 0,
        Dirt = 1,
        DirtItem = 2,
        Wall = 3,
        ToggleBlock = 4,
        Gate = 5,
        Switch = 6,
        WaterSource = 7,
        PoisonSource = 8,
        Bath = 9,
        Drain = 10,
        Duck = 11,
    }

    /// <summary>Material stored in one cellular-automaton cell.</summary>
    public enum MatId : byte
    {
        Air = 0,
        Dirt = 1,
        Wall = 2,
        Water = 3,
        Poison = 4,
    }

    public enum SimEventType
    {
        Dig = 0,
        DigItem = 1,
        WaterCollected = 2,
        DuckCollected = 3,
        DuckRuined = 4,
        SwitchOn = 5,
        PoisonInBath = 6,
        Win = 7,
        Lose = 8,
        DrainWater = 9,
        DuckFilling = 10,
    }

    public struct SimEvent
    {
        public SimEventType Type;
        public float X, Y;        // tile-space position (cell centre for Dig events)
        public float Value;
        public int CellX, CellY;  // cell coordinates (Dig: the cell that was removed)
    }

    public sealed class Simulation
    {
        // --- grid resolution ---------------------------------------------
        public const float StepDt = 1f / 60f;
        public const int CellsPerTile = 12;                       // cells along one tile edge
        public const int CellPx = 4;                              // virtual pixels per cell (48 / 12)
        public const int CellsPerTileSq = CellsPerTile * CellsPerTile; // 144 cells per tile
        public const float InvCells = 1f / CellsPerTileSq;        // cells -> tile-volume units

        // --- gameplay tuning (cell counts unless marked otherwise) --------
        public const int WaterEmitCells = 12;      // cells emitted per step by a water source
        public const int PoisonEmitCells = 8;      // cells emitted per step by a poison source
        public const int SwitchTriggerCells = 30;  // water on the plate that flips the mechanism
        public const int DuckRuinCells = 6;        // poison cells inside the duck tile ruin it
        public const int DuckAbsorbCells = 158;    // ~1.1 tile volume fills one duck
        public const int DuckDrinkCells = 8;       // max cells a duck drinks per step
        public const int ItemDigCells = 60;        // dirt cells dug from an item tile before it pops

        public const float BathPoisonTolerance = 0.25f;  // tile volumes (HUD + lose rule)
        public const float DefaultWaterBudget = 34f;     // tile volumes
        public const float DefaultPoisonBudget = 26f;

        public readonly int Width;
        public readonly int Height;
        public readonly int Count;       // tile count
        public readonly int CellW;
        public readonly int CellH;
        public readonly int CellCount;
        public readonly LevelDef Def;

        // tile-level structure
        public readonly CellBase[] Base;
        public readonly int[] DirtLeft;       // per tile: soil cells still in place
        public readonly bool[] ItemTaken;     // per tile: buried item already collected
        public readonly float[] DuckFill;     // 0..1
        public readonly byte[] DuckState;     // 0 waiting, 1 collected, 2 ruined
        readonly float[] waterBudget;         // per tile, tile volumes (sources only)
        readonly float[] poisonBudget;
        readonly bool[] switchUsed;
        readonly int[] duckDrunk;

        // cellular-automaton grid
        public readonly byte[] Mat;           // MatId per cell, index = cy * CellW + cx (y up)
        readonly byte[] hard;                 // 1 inside a closed gate / solid toggle block
        readonly byte[] moved;                // scratch: cell already moved this step
        readonly byte[] flowDir;              // liquid momentum: 0 none, 1 right, 2 left

        // cached tile lists
        readonly List<int> bathTiles = new List<int>(2);
        readonly List<int> drainTiles = new List<int>(4);
        readonly List<int> duckTiles = new List<int>(8);
        readonly List<int> switchTiles = new List<int>(2);
        readonly List<int> toggleTiles = new List<int>(16);
        readonly List<int> gateTiles = new List<int>(4);
        readonly List<int> waterSourceTiles = new List<int>(4);
        readonly List<int> poisonSourceTiles = new List<int>(4);

        public float StartWaterBudget;
        public float StartPoisonBudget;

        public bool ToggleBlocksSolid = true;
        public bool GateOpen = false;
        public int SwitchesPressed;

        float collectedCells;
        public float CollectedWater { get { return collectedCells * InvCells; } }
        public float BathPoison;
        public float WastedWater;
        public float DrainedPoison;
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
        public int BathTileX = -1, BathTileY = -1;

        public SimState State = SimState.Playing;
        public LoseReason LoseReason = LoseReason.None;

        // digging feedback for the view (dust / sound): cells removed since the view last looked
        public int DugPending;
        public float LastDugX, LastDugY;

        public readonly List<SimEvent> Events = new List<SimEvent>(64);

        public Simulation(LevelDef def)
        {
            Def = def;
            Width = def.Width;
            Height = def.Height;
            Count = Width * Height;
            CellW = Width * CellsPerTile;
            CellH = Height * CellsPerTile;
            CellCount = CellW * CellH;

            Base = new CellBase[Count];
            DirtLeft = new int[Count];
            ItemTaken = new bool[Count];
            DuckFill = new float[Count];
            DuckState = new byte[Count];
            waterBudget = new float[Count];
            poisonBudget = new float[Count];
            switchUsed = new bool[Count];
            duckDrunk = new int[Count];

            Mat = new byte[CellCount];
            hard = new byte[CellCount];
            moved = new byte[CellCount];
            flowDir = new byte[CellCount];

            StartWaterBudget = def.SourceBudget > 0f ? def.SourceBudget : DefaultWaterBudget;
            StartPoisonBudget = def.PoisonBudget > 0f ? def.PoisonBudget : DefaultPoisonBudget;

            int waterSources = 0, poisonSources = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = def.TileAt(x, y);
                    int i = y * Width + x;
                    CellBase b;
                    switch (c)
                    {
                        case '#': b = CellBase.Wall; break;
                        case ' ': b = CellBase.Dirt; break;
                        case '.': b = CellBase.Empty; break;
                        case 'S': b = CellBase.WaterSource; waterSources++; waterSourceTiles.Add(i); break;
                        case 'P': b = CellBase.PoisonSource; poisonSources++; poisonSourceTiles.Add(i); break;
                        case 'B': b = CellBase.Bath; BathTileX = x; BathTileY = y; bathTiles.Add(i); break;
                        case 'D': b = CellBase.Drain; drainTiles.Add(i); break;
                        case 'G': b = CellBase.Gate; gateTiles.Add(i); break;
                        case 't': b = CellBase.ToggleBlock; toggleTiles.Add(i); break;
                        case '/': b = CellBase.Switch; switchTiles.Add(i); break;
                        case 'w': b = CellBase.Empty; FillTileCells(x, y, (byte)MatId.Water); break;
                        case 'p': b = CellBase.Empty; FillTileCells(x, y, (byte)MatId.Poison); break;
                        case '*': b = CellBase.Duck; DucksTotal++; duckTiles.Add(i); break;
                        case 'O': b = CellBase.DirtItem; ItemsTotal++; DirtLeft[i] = CellsPerTileSq; FillTileCells(x, y, (byte)MatId.Dirt); break;
                        default: b = CellBase.Empty; break;
                    }
                    Base[i] = b;
                    if (b == CellBase.Dirt)
                    {
                        DirtLeft[i] = CellsPerTileSq;
                        FillTileCells(x, y, (byte)MatId.Dirt);
                    }
                    else if (b == CellBase.Wall)
                    {
                        FillTileCells(x, y, (byte)MatId.Wall);
                    }
                    else if (b == CellBase.ToggleBlock)
                    {
                        FillHardBlock(x, y, 1); // solid for now; the material stays air so it can open
                    }
                    else if (b == CellBase.Gate)
                    {
                        FillHardBlock(x, y, 1);
                    }
                }
            }

            if (waterSources > 0)
            {
                float share = StartWaterBudget / waterSources;
                for (int k = 0; k < waterSourceTiles.Count; k++) waterBudget[waterSourceTiles[k]] = share;
            }
            if (poisonSources > 0)
            {
                float share = StartPoisonBudget / poisonSources;
                for (int k = 0; k < poisonSourceTiles.Count; k++) poisonBudget[poisonSourceTiles[k]] = share;
            }
            if (def.StartWater > 0f) collectedCells = def.StartWater * CellsPerTileSq;
        }

        // ---------------------------------------------------------------
        //  Cell helpers
        // ---------------------------------------------------------------

        void FillTileCells(int tx, int ty, byte mat)
        {
            int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
            for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
            {
                int row = cy * CellW;
                for (int cx = cx0; cx < cx0 + CellsPerTile; cx++) Mat[row + cx] = mat;
            }
        }

        void FillHardBlock(int tx, int ty, byte value)
        {
            int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
            for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
            {
                int row = cy * CellW;
                for (int cx = cx0; cx < cx0 + CellsPerTile; cx++) hard[row + cx] = value;
            }
        }

        void RefreshHardBlocks()
        {
            for (int k = 0; k < toggleTiles.Count; k++)
            {
                int t = toggleTiles[k];
                FillHardBlock(t % Width, t / Width, ToggleBlocksSolid ? (byte)1 : (byte)0);
            }
            for (int k = 0; k < gateTiles.Count; k++)
            {
                int t = gateTiles[k];
                FillHardBlock(t % Width, t / Width, GateOpen ? (byte)0 : (byte)1);
            }
        }

        public int Idx(int x, int y) { return y * Width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>Whether the tile currently blocks fluids as a whole (tile-level query).</summary>
        public bool IsSolid(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return true;
            int i = y * Width + x;
            switch (Base[i])
            {
                case CellBase.Wall: return true;
                case CellBase.Dirt:
                case CellBase.DirtItem: return DirtLeft[i] > 0;
                case CellBase.ToggleBlock: return ToggleBlocksSolid;
                case CellBase.Gate: return !GateOpen;
                default: return false;
            }
        }

        /// <summary>Tile volume of liquid currently in a tile (0..2 in tile units), for the renderer.</summary>
        public float TileFluid(int tileIndex)
        {
            int tx = tileIndex % Width, ty = tileIndex / Width;
            int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
            int n = 0;
            for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
            {
                int row = cy * CellW;
                for (int cx = cx0; cx < cx0 + CellsPerTile; cx++)
                {
                    byte mm = Mat[row + cx];
                    if (mm == (byte)MatId.Water || mm == (byte)MatId.Poison) n++;
                }
            }
            return n * InvCells;
        }

        /// <summary>Tile volume of water still waiting in the source pipe (0..budget).</summary>
        public float SourceBudget(int tileIndex)
        {
            if (Base[tileIndex] == CellBase.WaterSource) return waterBudget[tileIndex];
            if (Base[tileIndex] == CellBase.PoisonSource) return poisonBudget[tileIndex];
            return 0f;
        }

        public float NeedWater { get { return Def.NeedWater; } }

        float NeedCells { get { return Def.NeedWater * CellsPerTileSq; } }

        /// <summary>Centre of a cell in tile coordinates.</summary>
        public static float CellToTileX(int cx) { return (cx + 0.5f) * (1f / CellsPerTile); }
        public static float CellToTileY(int cy) { return (cy + 0.5f) * (1f / CellsPerTile); }

        // ---------------------------------------------------------------
        //  Digging (cell granularity)
        // ---------------------------------------------------------------

        /// <summary>Digs all soil cells whose centre lies within radius (tile units) of pos.</summary>
        public int DigCircle(Vec2 pos, float radius)
        {
            if (State != SimState.Playing) return 0;
            return DigCircleCells(pos.X * CellsPerTile, pos.Y * CellsPerTile, radius * CellsPerTile);
        }

        /// <summary>Digs along the segment a-b (tile units) with a round brush of the given radius.</summary>
        public int DigSegment(Vec2 a, Vec2 b, float radius)
        {
            if (State != SimState.Playing) return 0;
            float ax = a.X * CellsPerTile, ay = a.Y * CellsPerTile;
            float bx = b.X * CellsPerTile, by = b.Y * CellsPerTile;
            float r = radius * CellsPerTile;
            float dx = bx - ax, dy = by - ay;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            int steps = (int)Math.Ceiling(dist / MathUtil.Max(1f, r * 0.45f));
            if (steps < 1) steps = 1;
            int count = 0;
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps;
                count += DigCircleCells(ax + dx * t, ay + dy * t, r);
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
            if (x1 >= CellW) x1 = CellW - 1;
            if (y1 >= CellH) y1 = CellH - 1;
            float r2 = rCells * rCells;
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f) - ccy;
                int row = y * CellW;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f) - ccx;
                    if (dx * dx + dy * dy > r2) continue;
                    int idx = row + x;
                    if (Mat[idx] != (byte)MatId.Dirt) continue;
                    Mat[idx] = (byte)MatId.Air;
                    TileCellDug(idx);
                    count++;
                }
            }
            return count;
        }

        void TileCellDug(int cellIdx)
        {
            int cx = cellIdx % CellW, cy = cellIdx / CellW;
            int tx = cx / CellsPerTile, ty = cy / CellsPerTile;
            int t = ty * Width + tx;
            DirtLeft[t]--;
            DugPending++;
            LastDugX = CellToTileX(cx);
            LastDugY = CellToTileY(cy);

            if (DirtLeft[t] == 0)
            {
                // one event per tile that turns from soil into a dug-out tile
                SimEvent ev = new SimEvent();
                ev.Type = SimEventType.Dig;
                ev.X = CellToTileX(cx);
                ev.Y = CellToTileY(cy);
                ev.Value = 1f;
                ev.CellX = cx; ev.CellY = cy;
                Events.Add(ev);
            }

            if (Base[t] == CellBase.DirtItem && !ItemTaken[t])
            {
                if (CellsPerTileSq - DirtLeft[t] >= ItemDigCells)
                {
                    ItemTaken[t] = true;
                    ItemsCollected++;
                    SimEvent ev2 = new SimEvent();
                    ev2.Type = SimEventType.DigItem;
                    ev2.X = tx + 0.5f; ev2.Y = ty + 0.5f;
                    ev2.CellX = cx; ev2.CellY = cy;
                    Events.Add(ev2);
                }
            }
        }

        // ---------------------------------------------------------------
        //  Simulation
        // ---------------------------------------------------------------

        void EmitSources()
        {
            for (int k = 0; k < waterSourceTiles.Count; k++)
                EmitTileSource(waterSourceTiles[k], (byte)MatId.Water, waterBudget, WaterEmitCells);
            for (int k = 0; k < poisonSourceTiles.Count; k++)
                EmitTileSource(poisonSourceTiles[k], (byte)MatId.Poison, poisonBudget, PoisonEmitCells);
        }

        void EmitTileSource(int tileIdx, byte mat, float[] budget, int rate)
        {
            float b = budget[tileIdx];
            if (b <= 0f) return;
            int tx = tileIdx % Width, ty = tileIdx / Width;
            int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
            int placed = 0;
            int rot = (Steps * 5 + tx * 3 + ty * 2) % CellsPerTile;
            for (int cy = cy0; cy < cy0 + CellsPerTile && placed < rate && b > 0f; cy++)
            {
                int row = cy * CellW;
                for (int k = 0; k < CellsPerTile && placed < rate && b > 0f; k++)
                {
                    int cx = cx0 + ((k + rot) % CellsPerTile);
                    int idx = row + cx;
                    if (Mat[idx] != (byte)MatId.Air || hard[idx] != 0) continue;
                    Mat[idx] = mat;
                    placed++;
                    b -= InvCells;
                }
            }
            if (b < 0f) b = 0f;
            budget[tileIdx] = b;
        }

        /// <summary>
        /// One falling-sand pass over the whole grid.  A liquid cell tries, in
        /// order: fall (up to 4 cells at once), slide diagonally, run sideways
        /// along its momentum (up to 4 cells), run against it (then it bounces).
        /// A cell only moves once per step.  All distances are cell counts, so the
        /// liquid's speed does not grow with the grid resolution.
        /// </summary>
        void FluidPass()
        {
            const int FallMax = 4;
            const int RunMax = 4;
            Array.Clear(moved, 0, CellCount);
            int w = CellW, h = CellH;
            byte[] m = Mat;
            byte[] hb = hard;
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
                        if (m[di] == 0 && hb[di] == 0 && mv[di] == 0)
                        {
                            // fall as far as possible so the stream keeps a constant speed
                            int fy = cy - 1, fi = di;
                            for (int s = 0; s < FallMax - 1 && fy > 0; s++)
                            {
                                int ni = fi - w;
                                if (m[ni] != 0 || hb[ni] != 0 || mv[ni] != 0) break;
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
                            if (m[t] == 0 && hb[t] == 0 && mv[t] == 0) diag = t;
                        }
                        if (diag < 0)
                        {
                            sx = cx - p1;
                            if (sx >= 0 && sx < w)
                            {
                                int t = below + sx;
                                if (m[t] == 0 && hb[t] == 0 && mv[t] == 0) diag = t;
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
                            if (m[ni2] != 0 || hb[ni2] != 0 || mv[ni2] != 0) break;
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

        /// <summary>Clean water touching poison turns into poison (as in the tile rules).</summary>
        void Contaminate()
        {
            int w = CellW, h = CellH;
            byte[] m = Mat;
            int converted = 0;
            // Mark candidates in the "moved" scratch (cleared here again) so the
            // conversion does not chain through the freshly poisoned cells.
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
            WastedWater += converted * InvCells;
        }

        void ProcessInteractions()
        {
            // --- bath: swallows water (counts for the level), poison ruins the bath
            for (int k = 0; k < bathTiles.Count; k++)
            {
                int t = bathTiles[k];
                int tx = t % Width, ty = t / Width;
                int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
                int wIn = 0, pIn = 0;
                for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
                {
                    int row = cy * CellW;
                    for (int cx = cx0; cx < cx0 + CellsPerTile; cx++)
                    {
                        int i = row + cx;
                        byte mm = Mat[i];
                        if (mm == (byte)MatId.Water) { Mat[i] = (byte)MatId.Air; wIn++; }
                        else if (mm == (byte)MatId.Poison) { Mat[i] = (byte)MatId.Air; pIn++; }
                    }
                }
                if (wIn > 0 && State == SimState.Playing)
                {
                    collectedCells += wIn;
                    TimeSinceBathWater = 0f;
                    BathActivity += wIn * InvCells;
                    if (wIn >= 3)
                    {
                        SimEvent ev = new SimEvent();
                        ev.Type = SimEventType.WaterCollected;
                        ev.X = tx + 0.5f; ev.Y = ty + 0.5f; ev.Value = wIn * InvCells;
                        Events.Add(ev);
                    }
                }
                if (pIn > 0 && State == SimState.Playing)
                {
                    bool wasUnder = BathPoison <= BathPoisonTolerance;
                    BathPoison += pIn * InvCells;
                    PoisonPulse = 1f;
                    if (pIn >= 4 || (wasUnder && BathPoison > BathPoisonTolerance))
                    {
                        SimEvent ev = new SimEvent();
                        ev.Type = SimEventType.PoisonInBath;
                        ev.X = tx + 0.5f; ev.Y = ty + 0.5f; ev.Value = pIn * InvCells;
                        Events.Add(ev);
                    }
                    if (BathPoison > BathPoisonTolerance) Lose(LoseReason.PoisonInBath);
                }
            }

            // --- drains swallow any liquid
            for (int k = 0; k < drainTiles.Count; k++)
            {
                int t = drainTiles[k];
                int tx = t % Width, ty = t / Width;
                int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
                int wIn = 0, pIn = 0;
                for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
                {
                    int row = cy * CellW;
                    for (int cx = cx0; cx < cx0 + CellsPerTile; cx++)
                    {
                        int i = row + cx;
                        byte mm = Mat[i];
                        if (mm == (byte)MatId.Water) { Mat[i] = (byte)MatId.Air; wIn++; }
                        else if (mm == (byte)MatId.Poison) { Mat[i] = (byte)MatId.Air; pIn++; }
                    }
                }
                if (wIn > 0)
                {
                    WastedWater += wIn * InvCells;
                    if (wIn >= 7 && Steps % 5 == 0)
                    {
                        SimEvent ev = new SimEvent();
                        ev.Type = SimEventType.DrainWater;
                        ev.X = tx + 0.5f; ev.Y = ty + 0.5f; ev.Value = wIn * InvCells;
                        Events.Add(ev);
                    }
                }
                if (pIn > 0) DrainedPoison += pIn * InvCells;
            }

            // --- ducks drink water and are ruined by poison
            for (int k = 0; k < duckTiles.Count; k++)
            {
                int t = duckTiles[k];
                if (DuckState[t] != 0) continue;
                int tx = t % Width, ty = t / Width;
                int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
                int wCells = 0, pCells = 0;
                for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
                {
                    int row = cy * CellW;
                    for (int cx = cx0; cx < cx0 + CellsPerTile; cx++)
                    {
                        byte mm = Mat[row + cx];
                        if (mm == (byte)MatId.Water) wCells++;
                        else if (mm == (byte)MatId.Poison) pCells++;
                    }
                }
                if (pCells >= DuckRuinCells)
                {
                    DuckState[t] = 2;
                    DucksRuined++;
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.DuckRuined;
                    ev.X = tx + 0.5f; ev.Y = ty + 0.5f;
                    Events.Add(ev);
                    continue;
                }
                if (wCells <= 0) continue;
                int need = DuckAbsorbCells - duckDrunk[t];
                int take = Math.Min(Math.Min(wCells, DuckDrinkCells), need);
                if (take <= 0) continue;
                int removed = 0;
                for (int cy = cy0; cy < cy0 + CellsPerTile && removed < take; cy++)
                {
                    int row = cy * CellW;
                    for (int cx = cx0; cx < cx0 + CellsPerTile && removed < take; cx++)
                    {
                        int i = row + cx;
                        if (Mat[i] == (byte)MatId.Water) { Mat[i] = (byte)MatId.Air; removed++; }
                    }
                }
                duckDrunk[t] += removed;
                DuckFill[t] = duckDrunk[t] * (1f / DuckAbsorbCells);
                if (duckDrunk[t] >= DuckAbsorbCells)
                {
                    DuckFill[t] = 1f;
                    DuckState[t] = 1;
                    DucksCollected++;
                    SimEvent ev = new SimEvent();
                    ev.Type = SimEventType.DuckCollected;
                    ev.X = tx + 0.5f; ev.Y = ty + 0.5f;
                    Events.Add(ev);
                }
            }

            // --- switches: enough water on the plate flips the blocks and opens the gates
            for (int k = 0; k < switchTiles.Count; k++)
            {
                int t = switchTiles[k];
                if (switchUsed[t]) continue;
                int tx = t % Width, ty = t / Width;
                int cx0 = tx * CellsPerTile, cy0 = ty * CellsPerTile;
                int wCells = 0;
                for (int cy = cy0; cy < cy0 + CellsPerTile; cy++)
                {
                    int row = cy * CellW;
                    for (int cx = cx0; cx < cx0 + CellsPerTile; cx++)
                        if (Mat[row + cx] == (byte)MatId.Water) wCells++;
                }
                if (wCells < SwitchTriggerCells) continue;
                switchUsed[t] = true;
                SwitchesPressed++;
                ToggleBlocksSolid = !ToggleBlocksSolid;
                if (ToggleBlocksSolid)
                {
                    // blocks became solid again: remove fluid trapped inside them
                    for (int q = 0; q < toggleTiles.Count; q++)
                    {
                        int tt = toggleTiles[q];
                        int txx = tt % Width, tyy = tt / Width;
                        int tx0 = txx * CellsPerTile, ty0 = tyy * CellsPerTile;
                        for (int cy = ty0; cy < ty0 + CellsPerTile; cy++)
                        {
                            int row = cy * CellW;
                            for (int cx = tx0; cx < tx0 + CellsPerTile; cx++)
                            {
                                int i = row + cx;
                                byte mm = Mat[i];
                                if (mm == (byte)MatId.Water) { WastedWater += InvCells; Mat[i] = (byte)MatId.Air; }
                                else if (mm == (byte)MatId.Poison) { DrainedPoison += InvCells; Mat[i] = (byte)MatId.Air; }
                            }
                        }
                    }
                }
                GateOpen = true;
                RefreshHardBlocks();
                SimEvent ev = new SimEvent();
                ev.Type = SimEventType.SwitchOn;
                ev.X = tx + 0.5f; ev.Y = ty + 0.5f;
                Events.Add(ev);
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

        float RemainingWaterSupplyCells()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++)
            {
                if (m[i] == (byte)MatId.Water) cells++;
            }
            float budget = 0f;
            for (int k = 0; k < waterSourceTiles.Count; k++) budget += waterBudget[waterSourceTiles[k]];
            return cells + budget * CellsPerTileSq;
        }

        /// <summary>Water still available: in the grid + not yet emitted by sources (tile volumes).</summary>
        public float RemainingWaterSupply() { return RemainingWaterSupplyCells() * InvCells; }

        public float RemainingWaterInGrid()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++) if (m[i] == (byte)MatId.Water) cells++;
            return cells * InvCells;
        }

        public float RemainingPoisonInGrid()
        {
            int cells = 0;
            byte[] m = Mat;
            for (int i = 0; i < CellCount; i++) if (m[i] == (byte)MatId.Poison) cells++;
            return cells * InvCells;
        }

        public bool AnyWaterSourceActive()
        {
            for (int k = 0; k < waterSourceTiles.Count; k++) if (waterBudget[waterSourceTiles[k]] > 0f) return true;
            return false;
        }

        public bool AnyPoisonSourceActive()
        {
            for (int k = 0; k < poisonSourceTiles.Count; k++) if (poisonBudget[poisonSourceTiles[k]] > 0f) return true;
            return false;
        }

        public bool IsSwitchUsed(int x, int y)
        {
            if (!InBounds(x, y)) return false;
            return switchUsed[y * Width + x];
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

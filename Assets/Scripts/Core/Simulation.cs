// Cellular-automaton fluid simulation + all gameplay rules of the level.
// Pure C# (no UnityEngine) so it is testable in the headless harness.
//
// The fluid model is based on the well known "Simple Fluid Simulation"
// push-only cellular automaton: every cell keeps a fluid mass (0..~1), each
// step pushes excess mass down, then sideways, then up (only when compressed).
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
        public float X, Y;     // tile position (centre) for positional sounds / particles
        public float Value;
    }

    public sealed class Simulation
    {
        // --- fluid model constants -------------------------------------
        public const float StepDt = 1f / 60f;
        public const float MaxMass = 1f;
        public const float MaxCompress = 0.02f;
        public const float MinMass = 0.00025f;
        public const float MaxSpeed = 1f;
        public const float MinFlow = 0.01f;

        // --- gameplay constants ----------------------------------------
        public const float WaterEmitRate = 0.17f;   // mass per sim step
        public const float PoisonEmitRate = 0.13f;
        public const float DefaultWaterBudget = 34f;
        public const float DefaultPoisonBudget = 26f;
        public const float BathPoisonTolerance = 0.25f;
        public const float SwitchTriggerMass = 0.22f;
        public const float DuckRuinPoison = 0.06f;
        public const float DuckAbsorbMass = 1.1f;   // water mass needed to fill one duck
        public const float DuckDrinkRate = 3.2f;    // max mass per second the duck can drink
        public const float PoisonContaminationThreshold = 0.08f;

        public readonly int Width;
        public readonly int Height;
        public readonly int Count;
        public readonly LevelDef Def;

        public readonly CellBase[] Base;
        public readonly bool[] Dug;
        public readonly float[] Water;
        public readonly float[] Poison;
        readonly float[] newWater;
        readonly float[] newPoison;
        public readonly float[] WaterBudget;   // per cell, only for sources
        public readonly float[] PoisonBudget;
        public readonly float[] DuckFill;      // 0..1
        public readonly byte[] DuckState;      // 0 waiting, 1 collected, 2 ruined
        readonly bool[] switchUsed;

        public float StartWaterBudget;
        public float StartPoisonBudget;

        public bool ToggleBlocksSolid = true;
        public bool GateOpen = false;
        public int SwitchesPressed;

        public float CollectedWater;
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
        public float BathActivity;          // counts up when water enters the bath (for animation)
        public float TimeSinceBathWater = 99f;
        public float PoisonPulse;           // decays; used for shakes / warnings
        public int BathTileX = -1, BathTileY = -1;

        public SimState State = SimState.Playing;
        public LoseReason LoseReason = LoseReason.None;

        public readonly List<SimEvent> Events = new List<SimEvent>(32);

        public Simulation(LevelDef def)
        {
            Def = def;
            Width = def.Width;
            Height = def.Height;
            Count = Width * Height;

            Base = new CellBase[Count];
            Dug = new bool[Count];
            Water = new float[Count];
            Poison = new float[Count];
            newWater = new float[Count];
            newPoison = new float[Count];
            WaterBudget = new float[Count];
            PoisonBudget = new float[Count];
            DuckFill = new float[Count];
            DuckState = new byte[Count];
            switchUsed = new bool[Count];

            StartWaterBudget = def.SourceBudget > 0f ? def.SourceBudget : DefaultWaterBudget;
            StartPoisonBudget = def.PoisonBudget > 0f ? def.PoisonBudget : DefaultPoisonBudget;

            int waterSources = 0, poisonSources = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = def.TileAt(x, y);
                    int i = y * Width + x;
                    switch (c)
                    {
                        case '#': Base[i] = CellBase.Wall; break;
                        case ' ': Base[i] = CellBase.Dirt; break;
                        case '.': Base[i] = CellBase.Empty; break;
                        case 'S': Base[i] = CellBase.WaterSource; waterSources++; break;
                        case 'P': Base[i] = CellBase.PoisonSource; poisonSources++; break;
                        case 'B': Base[i] = CellBase.Bath; BathTileX = x; BathTileY = y; break;
                        case 'D': Base[i] = CellBase.Drain; break;
                        case 'G': Base[i] = CellBase.Gate; break;
                        case 't': Base[i] = CellBase.ToggleBlock; break;
                        case '/': Base[i] = CellBase.Switch; break;
                        case 'w': Base[i] = CellBase.Empty; Water[i] = 1f; break;
                        case 'p': Base[i] = CellBase.Empty; Poison[i] = 1f; break;
                        case '*': Base[i] = CellBase.Duck; DucksTotal++; break;
                        case 'O': Base[i] = CellBase.DirtItem; ItemsTotal++; break;
                        default: Base[i] = CellBase.Empty; break;
                    }
                }
            }
            if (waterSources > 0) { float share = StartWaterBudget / waterSources; for (int i = 0; i < Count; i++) if (Base[i] == CellBase.WaterSource) WaterBudget[i] = share; }
            if (poisonSources > 0) { float share = StartPoisonBudget / poisonSources; for (int i = 0; i < Count; i++) if (Base[i] == CellBase.PoisonSource) PoisonBudget[i] = share; }
            if (def.StartWater > 0f) CollectedWater = def.StartWater;
        }

        public int Idx(int x, int y) { return y * Width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>Whether the cell currently blocks fluids.</summary>
        public bool IsSolid(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return true;
            int i = y * Width + x;
            switch (Base[i])
            {
                case CellBase.Wall: return true;
                case CellBase.Dirt:
                case CellBase.DirtItem: return !Dug[i];
                case CellBase.ToggleBlock: return ToggleBlocksSolid;
                case CellBase.Gate: return !GateOpen;
                default: return false;
            }
        }

        public float NeedWater { get { return Def.NeedWater; } }

        // ---------------------------------------------------------------
        //  Digging
        // ---------------------------------------------------------------

        /// <summary>Try to dig the dirt tile (x, y). Returns true when dirt was removed.</summary>
        public bool TryDigTile(int x, int y)
        {
            if (State != SimState.Playing) return false;
            if (!InBounds(x, y)) return false;
            int i = y * Width + x;
            CellBase b = Base[i];
            if (b != CellBase.Dirt && b != CellBase.DirtItem) return false;
            if (Dug[i]) return false;
            Dug[i] = true;
            var ev = new SimEvent();
            ev.Type = SimEventType.Dig;
            ev.X = x + 0.5f; ev.Y = y + 0.5f;
            Events.Add(ev);
            if (b == CellBase.DirtItem)
            {
                ItemsCollected++;
                var ev2 = new SimEvent();
                ev2.Type = SimEventType.DigItem;
                ev2.X = x + 0.5f; ev2.Y = y + 0.5f;
                Events.Add(ev2);
            }
            // Any fluid that somehow was inside is dropped (should not happen for dirt).
            Water[i] = 0f; Poison[i] = 0f;
            return true;
        }

        /// <summary>Digs all dirt tiles whose centre lies within radius (tile units) of pos.</summary>
        public int DigCircle(Vec2 pos, float radius)
        {
            int count = 0;
            int x0 = (int)Math.Floor(pos.X - radius), x1 = (int)Math.Ceiling(pos.X + radius);
            int y0 = (int)Math.Floor(pos.Y - radius), y1 = (int)Math.Ceiling(pos.Y + radius);
            float r2 = radius * radius;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (!InBounds(x, y)) continue;
                    float dx = (x + 0.5f) - pos.X, dy = (y + 0.5f) - pos.Y;
                    if (dx * dx + dy * dy <= r2)
                    {
                        if (TryDigTile(x, y)) count++;
                    }
                }
            }
            return count;
        }

        /// <summary>Digs along the segment a-b with a brush of the given radius.</summary>
        public int DigSegment(Vec2 a, Vec2 b, float radius)
        {
            float dist = (b - a).Length;
            int steps = (int)Math.Ceiling(dist / MathUtil.Max(0.2f, radius * 0.45f));
            if (steps < 1) steps = 1;
            int count = 0;
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps;
                Vec2 p = new Vec2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                count += DigCircle(p, radius);
            }
            return count;
        }

        // ---------------------------------------------------------------
        //  Simulation
        // ---------------------------------------------------------------

        static float StableBottom(float total, float maxCompress)
        {
            if (total <= 1f) return 1f;
            if (total < 2f * MaxMass + maxCompress) return (MaxMass * MaxMass + total * maxCompress) / (MaxMass + maxCompress);
            return (total + maxCompress) * 0.5f;
        }

        void StepFluid(float[] m, float[] nm)
        {
            int w = Width, h = Height;
            Array.Copy(m, nm, Count);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (IsSolid(x, y))
                    {
                        nm[i] = 0f;
                        continue;
                    }
                    float remaining = m[i];
                    if (remaining <= 0f) continue;
                    float massHere = remaining;

                    // Down
                    if (!IsSolid(x, y - 1))
                    {
                        int b = i - w;
                        float flow = StableBottom(remaining + m[b], MaxCompress) - m[b];
                        if (flow > MinFlow) flow *= 0.5f;
                        if (flow < 0f) flow = 0f;
                        float lim = remaining < MaxSpeed ? remaining : MaxSpeed;
                        if (flow > lim) flow = lim;
                        remaining -= flow;
                        nm[i] -= flow;
                        nm[b] += flow;
                    }
                    if (remaining <= 0f) continue;

                    // Left
                    if (!IsSolid(x - 1, y))
                    {
                        int l = i - 1;
                        float flow = (massHere - m[l]) * 0.25f;
                        if (flow > MinFlow) flow *= 0.5f;
                        if (flow > remaining) flow = remaining;
                        if (flow > 0f)
                        {
                            remaining -= flow;
                            nm[i] -= flow;
                            nm[l] += flow;
                        }
                    }
                    if (remaining <= 0f) continue;

                    // Right
                    if (!IsSolid(x + 1, y))
                    {
                        int r = i + 1;
                        float flow = (massHere - m[r]) * 0.25f;
                        if (flow > MinFlow) flow *= 0.5f;
                        if (flow > remaining) flow = remaining;
                        if (flow > 0f)
                        {
                            remaining -= flow;
                            nm[i] -= flow;
                            nm[r] += flow;
                        }
                    }
                    if (remaining <= 0f) continue;

                    // Up (only when compressed)
                    if (!IsSolid(x, y + 1))
                    {
                        int u = i + w;
                        float flow = remaining - StableBottom(remaining + m[u], MaxCompress);
                        if (flow > MinFlow) flow *= 0.5f;
                        if (flow < 0f) flow = 0f;
                        float lim = remaining < MaxSpeed ? remaining : MaxSpeed;
                        if (flow > lim) flow = lim;
                        if (flow > 0f)
                        {
                            nm[i] -= flow;
                            nm[u] += flow;
                        }
                    }
                }
            }
            for (int i = 0; i < Count; i++)
            {
                float v = nm[i];
                if (v < MinMass) v = 0f;
                m[i] = v;
            }
        }

        void EmitSources()
        {
            for (int i = 0; i < Count; i++)
            {
                CellBase b = Base[i];
                if (b == CellBase.WaterSource)
                {
                    float budget = WaterBudget[i];
                    if (budget > 0f && Water[i] < 0.98f)
                    {
                        float add = MathUtil.Min(WaterEmitRate, MathUtil.Min(budget, 0.98f - Water[i]));
                        Water[i] += add;
                        WaterBudget[i] = budget - add;
                    }
                }
                else if (b == CellBase.PoisonSource)
                {
                    float budget = PoisonBudget[i];
                    if (budget > 0f && Poison[i] < 0.98f)
                    {
                        float add = MathUtil.Min(PoisonEmitRate, MathUtil.Min(budget, 0.98f - Poison[i]));
                        Poison[i] += add;
                        PoisonBudget[i] = budget - add;
                    }
                }
            }
        }

        void ProcessCells()
        {
            const float dt = StepDt;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    CellBase b = Base[i];
                    if (b == CellBase.Bath)
                    {
                        float wIn = Water[i];
                        if (wIn > 0f)
                        {
                            float before = CollectedWater;
                            Water[i] = 0f;
                            if (State == SimState.Playing)
                            {
                                CollectedWater += wIn;
                                TimeSinceBathWater = 0f;
                                BathActivity += wIn;
                            }
                            if (CollectedWater - before > 0.02f)
                            {
                                var ev = new SimEvent();
                                ev.Type = SimEventType.WaterCollected;
                                ev.X = x + 0.5f; ev.Y = y + 0.5f; ev.Value = wIn;
                                Events.Add(ev);
                            }
                        }
                        float pIn = Poison[i];
                        if (pIn > 0f)
                        {
                            Poison[i] = 0f;
                            if (State == SimState.Playing)
                            {
                                bool wasUnder = BathPoison <= BathPoisonTolerance;
                                BathPoison += pIn;
                                PoisonPulse = 1f;
                                if (pIn > 0.03f || wasUnder && BathPoison > BathPoisonTolerance)
                                {
                                    var ev = new SimEvent();
                                    ev.Type = SimEventType.PoisonInBath;
                                    ev.X = x + 0.5f; ev.Y = y + 0.5f;
                                    Events.Add(ev);
                                }
                                if (BathPoison > BathPoisonTolerance)
                                {
                                    Lose(LoseReason.PoisonInBath);
                                }
                            }
                        }
                    }
                    else if (b == CellBase.Drain)
                    {
                        float wIn = Water[i];
                        if (wIn > 0f)
                        {
                            Water[i] = 0f;
                            WastedWater += wIn;
                            if (wIn > 0.05f && Steps % 5 == 0)
                            {
                                var ev = new SimEvent();
                                ev.Type = SimEventType.DrainWater;
                                ev.X = x + 0.5f; ev.Y = y + 0.5f;
                                Events.Add(ev);
                            }
                        }
                        float pIn = Poison[i];
                        if (pIn > 0f)
                        {
                            Poison[i] = 0f;
                            DrainedPoison += pIn;
                        }
                    }
                    // Liquids mix: clean water touching poison becomes poison (contaminated).
                    if (b != CellBase.Bath && b != CellBase.Drain && b != CellBase.Duck)
                    {
                        float pw = Water[i];
                        if (pw > 0f && Poison[i] > PoisonContaminationThreshold)
                        {
                            float room = 2f * MaxMass - Poison[i];
                            if (room > 0f)
                            {
                                float take = MathUtil.Min(pw, room);
                                Water[i] = pw - take;
                                Poison[i] += take;
                                WastedWater += take;
                            }
                        }
                    }
                    if (b == CellBase.Duck)
                    {
                        byte ds = DuckState[i];
                        if (ds == 1) continue;
                        float wIn = Water[i];
                        float pIn = Poison[i];
                        if (ds == 0)
                        {
                            if (pIn > DuckRuinPoison)
                            {
                                DuckState[i] = 2;
                                DucksRuined++;
                                var ev = new SimEvent();
                                ev.Type = SimEventType.DuckRuined;
                                ev.X = x + 0.5f; ev.Y = y + 0.5f;
                                Events.Add(ev);
                            }
                            else if (wIn > 0.002f)
                            {
                                // The duck drinks the water that touches it: a small fixed amount of mass
                                // fills it completely, the rest flows on.
                                float remainingMass = (1f - DuckFill[i]) * DuckAbsorbMass;
                                float take = MathUtil.Min(wIn, MathUtil.Min(DuckDrinkRate * dt, remainingMass));
                                Water[i] = wIn - take;
                                DuckFill[i] = MathUtil.Min(1f, DuckFill[i] + take / DuckAbsorbMass);
                                if (DuckFill[i] >= 1f)
                                {
                                    DuckState[i] = 1;
                                    DucksCollected++;
                                    var ev = new SimEvent();
                                    ev.Type = SimEventType.DuckCollected;
                                    ev.X = x + 0.5f; ev.Y = y + 0.5f;
                                    Events.Add(ev);
                                }
                            }
                        }
                    }
                    else if (b == CellBase.Switch)
                    {
                        if (!switchUsed[i] && State == SimState.Playing)
                        {
                            if (Water[i] > SwitchTriggerMass)
                            {
                                switchUsed[i] = true;
                                SwitchesPressed++;
                                ToggleBlocksSolid = !ToggleBlocksSolid;
                                if (ToggleBlocksSolid)
                                {
                                    // Blocks became solid again: remove fluid trapped inside them.
                                    for (int k = 0; k < Count; k++)
                                    {
                                        if (Base[k] == CellBase.ToggleBlock)
                                        {
                                            WastedWater += Water[k];
                                            DrainedPoison += Poison[k];
                                            Water[k] = 0f;
                                            Poison[k] = 0f;
                                        }
                                    }
                                }
                                GateOpen = true;
                                var ev = new SimEvent();
                                ev.Type = SimEventType.SwitchOn;
                                ev.X = x + 0.5f; ev.Y = y + 0.5f;
                                Events.Add(ev);
                            }
                        }
                    }
                }
            }
        }

        void Lose(LoseReason reason)
        {
            if (State != SimState.Playing) return;
            State = SimState.Lost;
            LoseReason = reason;
            var ev = new SimEvent();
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
            StepFluid(Water, newWater);
            StepFluid(Poison, newPoison);
            ProcessCells();
            if (State != SimState.Playing) return;

            TimeSinceBathWater += StepDt;
            if (BathActivity > 0f) BathActivity = MathUtil.Max(0f, BathActivity - StepDt * 0.35f);
            if (PoisonPulse > 0f) PoisonPulse = MathUtil.Max(0f, PoisonPulse - StepDt * 0.8f);

            // Win check
            if (CollectedWater >= NeedWater)
            {
                State = SimState.Won;
                var ev = new SimEvent();
                ev.Type = SimEventType.Win;
                Events.Add(ev);
                return;
            }
            // Lose check: no water can ever arrive any more.
            if (RemainingWaterSupply() + 0.0005f < NeedWater - CollectedWater)
            {
                Lose(LoseReason.NotEnoughWater);
            }
        }

        /// <summary>Water that is still available: stored in the grid + not yet emitted by sources.</summary>
        public float RemainingWaterSupply()
        {
            float sum = 0f;
            for (int i = 0; i < Count; i++)
            {
                sum += Water[i];
                if (Base[i] == CellBase.WaterSource) sum += WaterBudget[i];
            }
            return sum;
        }

        public float RemainingWaterInGrid()
        {
            float sum = 0f;
            for (int i = 0; i < Count; i++) sum += Water[i];
            return sum;
        }

        public float RemainingPoisonInGrid()
        {
            float sum = 0f;
            for (int i = 0; i < Count; i++) sum += Poison[i];
            return sum;
        }

        public bool AnyWaterSourceActive()
        {
            for (int i = 0; i < Count; i++) if (Base[i] == CellBase.WaterSource && WaterBudget[i] > 0f) return true;
            return false;
        }

        public bool AnyPoisonSourceActive()
        {
            for (int i = 0; i < Count; i++) if (Base[i] == CellBase.PoisonSource && PoisonBudget[i] > 0f) return true;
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

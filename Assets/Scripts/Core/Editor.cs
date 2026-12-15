// Editor.cs - in-engine level builder.
//
// A dedicated screen (App.Screen == Screen.Editor) that lets you paint the 120 x 180 cell
// map of any level of the pack with a brush, tweak its numbers, validate it with the very
// same rules the game uses (LevelParser.Validate), test-play it on the spot and save the
// whole pack back to text (the host installs Editor.SavePack to write Levels.txt).
//
// Everything is drawn with the same software Canvas / Ui widgets as the rest of the game,
// so the editor looks and behaves identically inside Unity and in the headless harness.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Swompi.Core
{
    public sealed class Editor
    {
        public const int FieldX = Theme.FieldX;      // 400
        public const int FieldW = Theme.FieldW;      // 480
        public const int FieldH = Theme.FieldH;      // 720
        public const int CellPx = Simulation.CellPx; // 4

        // ---- palette ----------------------------------------------------------
        public static readonly char[] ToolChars = { ' ', '.', '#', 'R', 'w', 'p', '*', 'b', 'B', 'D', 'S', 'P', 'O' };
        public static readonly string[] ToolNames = { "земля", "воздух", "кирпич", "скала", "вода", "яд", "утка", "комната", "жёлоб", "дрейн", "кран-вода", "кран-яд", "клад" };
        static readonly Rgba[] ToolCols =
        {
            new Rgba(0.745f, 0.459f, 0.259f), new Rgba(0.075f, 0.06f, 0.055f), new Rgba(0.065f, 0.36f, 0.34f),
            new Rgba(0.48f, 0.42f, 0.68f), new Rgba(0.10f, 0.80f, 0.94f), new Rgba(0.62f, 0.32f, 0.90f),
            new Rgba(0.93f, 0.62f, 0.72f), new Rgba(0.94f, 0.77f, 0.35f), new Rgba(0.04f, 0.35f, 0.34f),
            new Rgba(0.52f, 0.64f, 0.72f), new Rgba(0.37f, 0.83f, 0.95f), new Rgba(0.82f, 0.55f, 0.95f),
            new Rgba(0.58f, 0.42f, 0.20f),
        };

        static readonly char[] Allowed = { '#', 'R', ' ', '.', 'w', 'p', 'b', 'B', 'S', 'D', 'P', '*', 'O' };
        static Rgba CellColor(char ch)
        {
            for (int i = 0; i < ToolChars.Length; i++) if (ToolChars[i] == ch) return ToolCols[i];
            return new Rgba(1f, 0f, 1f);
        }

        // ---- public surface ---------------------------------------------------
        /// <summary>Serialises a pack to text. The Unity host replaces this to write Levels.txt.</summary>
        public static Func<string, bool> SavePack;
        /// <summary>Where the pack text is loaded from (defaults to the live pack).</summary>
        public static Func<string> LoadPack;

        public Action OnExit;              // "Выход" / Esc
        public Action<LevelDef> OnTest;    // "Тест" -> play the edited level

        // ---- state ------------------------------------------------------------
        sealed class Snapshot { public int Index; public string[] Rows; }

        readonly List<LevelDef> defs = new List<LevelDef>();
        readonly List<char[][]> maps = new List<char[][]>();   // [0] = top row
        int cur;
        int tool = 4;                      // start with the water brush (see ToolChars)
        int brush = 0;                     // radius in cells
        bool circle = true;
        int hoverId;
        float hoverAnim;
        float time;
        float msgT;
        string msg = "";
        bool msgOk = true;
        bool deleteArmed;
        float deleteT;
        bool dirty;
        List<string> problems = new List<string>();
        readonly List<Snapshot> undo = new List<Snapshot>(64);
        readonly List<Snapshot> redo = new List<Snapshot>(64);
        bool strokeActive;
        int lastCx, lastCy;
        readonly List<UiButton> buttons = new List<UiButton>(32);

        public Editor()
        {
            Load();
        }

        public List<LevelDef> Defs { get { return defs; } }
        public int Current { get { return cur; } }
        public bool Dirty { get { return dirty; } }

        // ---- pack loading / saving ---------------------------------------------
        void Load()
        {
            defs.Clear(); maps.Clear(); undo.Clear(); redo.Clear();
            string text = null;
            try
            {
                if (LoadPack != null) text = LoadPack();
                if (string.IsNullOrEmpty(text)) text = Levels.CurrentText();
            }
            catch (Exception) { }
            if (!string.IsNullOrEmpty(text))
            {
                try { defs.AddRange(LevelParser.ParsePack(text, null)); }
                catch (Exception) { }
            }
            if (defs.Count == 0) defs.Add(MakeBlank());
            for (int i = 0; i < defs.Count; i++) maps.Add(ToMap(defs[i]));
            cur = 0;
            dirty = false;
            Validate();
        }

        LevelDef MakeBlank()
        {
            var d = new LevelDef();
            d.Id = "level_" + (defs.Count + 1).ToString("00");
            d.Name = "Новый уровень";
            d.Hint = "";
            d.NeedWater = 20f;
            d.ParTime = 40f;
            d.Width = 120; d.Height = 180;
            var rows = new string[180];
            var sb = new StringBuilder(120);
            for (int r = 0; r < 180; r++)
            {
                sb.Length = 0;
                for (int x = 0; x < 120; x++)
                {
                    bool border = r < 2 || r >= 178 || x < 2 || x >= 118;
                    sb.Append(border ? 'R' : ' ');
                }
                rows[r] = sb.ToString();
            }
            d.Rows = rows;
            return d;
        }

        static char[][] ToMap(LevelDef d)
        {
            int H = 180, W = 120;
            var m = new char[H][];
            for (int r = 0; r < H; r++)
            {
                m[r] = new char[W];
                string src = (d.Rows != null && r < d.Rows.Length && d.Rows[r] != null) ? d.Rows[r] : "";
                for (int x = 0; x < W; x++) m[r][x] = x < src.Length ? src[x] : ' ';
            }
            return m;
        }

        void WriteBack(int index)
        {
            if (index < 0 || index >= maps.Count) return;
            var m = maps[index];
            var rows = new string[180];
            for (int r = 0; r < 180; r++) rows[r] = new string(m[r]);
            defs[index].Rows = rows;
            defs[index].Width = 120;
            defs[index].Height = 180;
        }

        public string BuildPack()
        {
            WriteBack(cur);
            var sb = new StringBuilder(24000);
            sb.Append("# Level pack for the Where's My Water? remake.\n");
            sb.Append("# Every map character is ONE CELL of the cellular automaton (no tiles):\n");
            sb.Append("#   '#' brick   'R' rock   ' ' dirt   '.' air   'w' water   'p' poison\n");
            sb.Append("#   'B' faucet (collects water)   'b' bath room   'D' drain   'S'/'P' sources\n");
            sb.Append("#   '*' duck    'O' buried item\n");
            sb.Append("# A map is a 120 x 180 grid of 4x4 px cells = the 480x720 portrait play field.\n\n");
            for (int i = 0; i < defs.Count; i++)
            {
                if (i != cur) WriteBack(i);
                LevelDef d = defs[i];
                sb.Append('[').Append(d.Id).Append("]\n");
                sb.Append("name: ").Append(d.Name ?? "").Append('\n');
                sb.Append("hint: ").Append(d.Hint ?? "").Append('\n');
                sb.Append("need: ").Append(Num(d.NeedWater)).Append('\n');
                sb.Append("par: ").Append(Num(d.ParTime)).Append('\n');
                sb.Append("budget: ").Append(Num(d.SourceBudget)).Append('\n');
                sb.Append("poison: ").Append(Num(d.PoisonBudget)).Append('\n');
                if (d.StartWater > 0f) sb.Append("start: ").Append(Num(d.StartWater)).Append('\n');
                sb.Append("map:\n");
                for (int r = 0; r < maps[i].Length; r++)
                {
                    char[] row = maps[i][r];
                    int len = row.Length;
                    while (len > 0 && row[len - 1] == ' ') len--;
                    sb.Append(row, 0, len);
                    sb.Append('\n');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        static string Num(float v)
        {
            return Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);
        }

        void Validate()
        {
            WriteBack(cur);
            if (cur >= 0 && cur < defs.Count) problems = LevelParser.Validate(defs[cur]);
            else problems = new List<string>();
        }

        // ---- undo --------------------------------------------------------------
        void PushUndo()
        {
            WriteBack(cur);
            undo.Add(Capture());
            if (undo.Count > 60) undo.RemoveAt(0);
            redo.Clear();
        }
        Snapshot Capture()
        {
            var s = new Snapshot(); s.Index = cur;
            var m = maps[cur];
            s.Rows = new string[m.Length];
            for (int r = 0; r < m.Length; r++) s.Rows[r] = new string(m[r]);
            return s;
        }
        void Restore(Snapshot s)
        {
            cur = Math.Max(0, Math.Min(s.Index, defs.Count - 1));
            for (int r = 0; r < 180; r++)
                for (int x = 0; x < 120; x++)
                    maps[cur][r][x] = x < s.Rows[r].Length ? s.Rows[r][x] : ' ';
            dirty = true; Validate();
        }
        void DoUndo() { if (undo.Count == 0) return; redo.Add(Capture()); Restore(undo[undo.Count - 1]); undo.RemoveAt(undo.Count - 1); }
        void DoRedo() { if (redo.Count == 0) return; undo.Add(Capture()); Restore(redo[redo.Count - 1]); redo.RemoveAt(redo.Count - 1); }

        // ---- painting ----------------------------------------------------------
        void PaintCell(int cx, int cy)
        {
            if (cur < 0 || cur >= maps.Count) return;
            var m = maps[cur];
            char ch = ToolChars[Math.Max(0, Math.Min(tool, ToolChars.Length - 1))];
            int r = brush;
            if (r <= 0) { Put(m, cx, cy, ch); return; }
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (circle && dx * dx + dy * dy > r * r + r * 0.5f) continue;
                    Put(m, cx + dx, cy + dy, ch);
                }
        }
        static void Put(char[][] m, int x, int y, char ch)
        {
            if (y < 0 || y >= m.Length) return;
            if (x < 0 || x >= m[y].Length) return;
            m[y][x] = ch;
        }
        void StrokeLine(int cx, int cy)
        {
            int steps = Math.Max(Math.Abs(cx - lastCx), Math.Abs(cy - lastCy));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                PaintCell((int)Math.Round(lastCx + (cx - lastCx) * t), (int)Math.Round(lastCy + (cy - lastCy) * t));
            }
            lastCx = cx; lastCy = cy;
        }
        void ClearAll(char ch)
        {
            PushUndo();
            var m = maps[cur];
            for (int r = 0; r < m.Length; r++) for (int x = 0; x < 120; x++) m[r][x] = ch;
            dirty = true; Validate();
        }
        void EraseAt(int cx, int cy)
        {
            var m = maps[cur];
            int r = brush;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (r > 0 && circle && dx * dx + dy * dy > r * r + r * 0.5f) continue;
                    Put(m, cx + dx, cy + dy, '.');
                }
        }

        // ---- level list ----------------------------------------------------------
        void SwitchTo(int index)
        {
            if (index < 0 || index >= defs.Count) return;
            WriteBack(cur);
            cur = index;
            undo.Clear(); redo.Clear();
            deleteArmed = false;
            Validate();
        }
        void AddLevel()
        {
            WriteBack(cur);
            var d = MakeBlank();
            d.Id = "level_" + (defs.Count + 1).ToString("00");
            defs.Add(d);
            maps.Add(ToMap(d));
            cur = defs.Count - 1;
            undo.Clear(); redo.Clear();
            dirty = true; deleteArmed = false;
            Validate();
        }
        void DuplicateLevel()
        {
            if (cur < 0 || cur >= defs.Count) return;
            WriteBack(cur);
            var src = defs[cur];
            var copy = new LevelDef();
            copy.Id = src.Id + "_copy";
            copy.Name = src.Name; copy.Hint = src.Hint;
            copy.NeedWater = src.NeedWater; copy.StartWater = src.StartWater; copy.ParTime = src.ParTime;
            copy.SourceBudget = src.SourceBudget; copy.PoisonBudget = src.PoisonBudget;
            var m = ToMap(src);
            var rows = new string[180];
            for (int r = 0; r < 180; r++) rows[r] = new string(m[r]);
            copy.Rows = rows; copy.Width = 120; copy.Height = 180;
            defs.Insert(cur + 1, copy);
            maps.Insert(cur + 1, m);
            cur = cur + 1;
            undo.Clear(); redo.Clear();
            dirty = true; deleteArmed = false;
            Validate();
        }
        void DeleteLevel()
        {
            if (defs.Count <= 1) { ShowMsg("Последний уровень удалить нельзя", false); return; }
            if (!deleteArmed) { deleteArmed = true; deleteT = 2.5f; ShowMsg("Нажмите «Удалить» ещё раз", true); return; }
            deleteArmed = false;
            defs.RemoveAt(cur);
            maps.RemoveAt(cur);
            cur = Math.Max(0, cur - 1);
            undo.Clear(); redo.Clear();
            dirty = true;
            Validate();
        }
        void Save()
        {
            string text = BuildPack();
            bool ok;
            if (SavePack != null) ok = SavePack(text);
            else
            {
                // harness / no host: just validate the serialised text through the parser
                var pl = new List<string>();
                var parsed = LevelParser.ParsePack(text, pl);
                ok = parsed.Count == defs.Count && pl.Count == 0;
                if (!ok && pl.Count > 0) problems = pl;
            }
            if (ok)
            {
                dirty = false;
                Levels.Reload();
                ShowMsg("Сохранено: " + defs.Count + (defs.Count == 1 ? " уровень" : " ур."), true);
            }
            else ShowMsg("Ошибка сохранения (см. проверку)", false);
        }

        void ShowMsg(string text, bool ok) { msg = text; msgOk = ok; msgT = 2.4f; }

        public void Open()
        {
            time = 0f; msgT = 0f; strokeActive = false; hoverId = 0;
            Validate();
        }

        // ---- buttons -------------------------------------------------------------
        void B(int id, float x, float y, float w, float h, ButtonStyle style, string label, IconId icon, float labelScale)
        {
            var b = new UiButton();
            b.Id = id; b.X = x; b.Y = y; b.W = w; b.H = h; b.Style = style; b.Label = label; b.Icon = icon; b.Enabled = true; b.LabelScale = labelScale;
            buttons.Add(b);
        }

        static bool InRect(UiButton b, float x, float y) { return x >= b.X && x <= b.X + b.W && y >= b.Y && y <= b.Y + b.H; }

        // ---- update ----------------------------------------------------------------
        public void Update(float dt, AppInput input, bool press, bool held, bool release)
        {
            time += dt;
            if (msgT > 0f) msgT -= dt;
            if (deleteArmed) { deleteT -= dt; if (deleteT <= 0f) deleteArmed = false; }
            if (hoverAnim > 0f) hoverAnim = Math.Max(0f, hoverAnim - dt * 6f);

            float mx = input.MouseX, my = input.MouseY;

            // --- UI layout (same numbers as Render) ---
            buttons.Clear();
            const float LP = 16f, LW = 368f;           // left panel
            const float RP = 896f, RW = 368f;          // right panel
            for (int i = 0; i < ToolChars.Length; i++)
            {
                float col = i % 2, row = i / 2;
                float bx = LP + col * (172f + 8f);
                float by = 92f + row * 50f;
                B(100 + i, bx, by, 172f, 44f, tool == i ? ButtonStyle.Cyan : ButtonStyle.Dark, "", IconId.None, 0.44f);
            }
            B(20, LP, 456f, 56f, 44f, ButtonStyle.Dark, "-", IconId.None, 0.6f);
            B(21, LP + LW - 56f, 456f, 56f, 44f, ButtonStyle.Dark, "+", IconId.None, 0.6f);
            B(22, LP, 510f, LW, 44f, ButtonStyle.Dark, circle ? "кисть: круг" : "кисть: квадрат", IconId.None, 0.44f);
            B(32, LP, 564f, 180f, 44f, ButtonStyle.Yellow, "Отменить", IconId.None, 0.42f);
            B(33, LP + 188f, 564f, 180f, 44f, ButtonStyle.Dark, "Повтор", IconId.None, 0.42f);
            B(30, LP, 618f, 180f, 44f, ButtonStyle.Dark, "Всё: воздух", IconId.None, 0.40f);
            B(31, LP + 188f, 618f, 180f, 44f, ButtonStyle.Dark, "Всё: земля", IconId.None, 0.40f);

            B(40, RP, 18f, 54f, 44f, ButtonStyle.Dark, "<", IconId.None, 0.55f);
            B(41, RP + RW - 54f, 18f, 54f, 44f, ButtonStyle.Dark, ">", IconId.None, 0.55f);
            B(50, RP, 100f, 54f, 44f, ButtonStyle.Dark, "-", IconId.None, 0.6f);
            B(51, RP + RW - 54f, 100f, 54f, 44f, ButtonStyle.Dark, "+", IconId.None, 0.6f);
            B(52, RP, 152f, 54f, 44f, ButtonStyle.Dark, "-", IconId.None, 0.6f);
            B(53, RP + RW - 54f, 152f, 54f, 44f, ButtonStyle.Dark, "+", IconId.None, 0.6f);
            B(60, RP, 216f, RW, 56f, ButtonStyle.Blue, "Тест: играть", IconId.Play, 0.48f);
            B(61, RP, 280f, RW, 56f, ButtonStyle.Green, "Сохранить", IconId.Check, 0.48f);
            B(63, RP, 344f, 180f, 46f, ButtonStyle.Dark, "Новый", IconId.None, 0.42f);
            B(64, RP + 188f, 344f, 180f, 46f, ButtonStyle.Dark, "Дубль", IconId.None, 0.42f);
            B(65, RP, 398f, 180f, 46f, ButtonStyle.Red, deleteArmed ? "Точно?" : "Удалить", IconId.None, 0.42f);
            B(66, RP + 188f, 398f, 180f, 46f, ButtonStyle.Yellow, "Выход", IconId.None, 0.42f);

            hoverId = 0;
            bool overButton = false;
            int clicked = 0;
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (InRect(b, mx, my))
                {
                    hoverId = b.Id;
                    overButton = true;
                    if (press) clicked = b.Id;
                }
            }

            if (clicked != 0)
            {
                if (clicked >= 100 && clicked < 100 + ToolChars.Length) tool = clicked - 100;
                else switch (clicked)
                {
                    case 20: brush = Math.Max(0, brush - 1); break;
                    case 21: brush = Math.Min(6, brush + 1); break;
                    case 22: circle = !circle; break;
                    case 30: ClearAll('.'); break;
                    case 31: ClearAll(' '); break;
                    case 32: DoUndo(); break;
                    case 33: DoRedo(); break;
                    case 40: SwitchTo(cur - 1); break;
                    case 41: SwitchTo(cur + 1); break;
                    case 50: PushUndo(); defs[cur].NeedWater = Math.Max(1f, defs[cur].NeedWater - 1f); dirty = true; Validate(); break;
                    case 51: PushUndo(); defs[cur].NeedWater = Math.Min(999f, defs[cur].NeedWater + 1f); dirty = true; Validate(); break;
                    case 52: PushUndo(); defs[cur].ParTime = Math.Max(0f, defs[cur].ParTime - 5f); dirty = true; break;
                    case 53: PushUndo(); defs[cur].ParTime = Math.Min(999f, defs[cur].ParTime + 5f); dirty = true; break;
                    case 60: WriteBack(cur); OnTest?.Invoke(defs[cur]); break;
                    case 61: Save(); break;
                    case 63: AddLevel(); break;
                    case 64: DuplicateLevel(); break;
                    case 65: DeleteLevel(); break;
                    case 66: OnExit?.Invoke(); break;
                }
            }

            // --- painting on the field ---
            bool inField = mx >= FieldX && mx < FieldX + FieldW && my >= 0f && my < FieldH;
            int cxCell = (int)((mx - FieldX) / CellPx);
            int cy = (int)(my / CellPx);                 // row index counted from the top (same as maps[][])

            if (press && inField && !overButton)
            {
                PushUndo();
                strokeActive = true;
                lastCx = cxCell; lastCy = cy;
                PaintCell(cxCell, cy);
                dirty = true;
            }
            else if (held && strokeActive && inField)
            {
                StrokeLine(cxCell, cy);
            }
            if (release || !held)
            {
                if (strokeActive) { strokeActive = false; Validate(); }
            }
            if (input.RightPressed && inField && !overButton)
            {
                PushUndo();
                EraseAt(cxCell, cy);
                dirty = true; Validate();
            }
        }

        // ---- render -----------------------------------------------------------------
        public void Render(Canvas c)
        {
            float t = time;
            // ==== left panel ====
            Ui.DrawPanel(c, LP_CX, 360f, 192f, 356f, 22f, 0.97f);
            DrawOutlined(c, "КОНСТРУКТОР", LP_CX, 14f, 0.50f, new Rgba(1f, 0.95f, 0.72f));
            TextDraw.Draw(c, Fonts.Text, "палитра", LP_CX, 64f, Theme.TextSoft, 0.36f, TextAlign.Center);

            TextDraw.Draw(c, Fonts.Bold, "кисть: " + (brush * 2 + 1) + " кл.", LP_CX, 468f, Theme.TextDark, 0.42f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Text, "ЛКМ — рисовать, ПКМ — стереть", LP_CX, 676f, Theme.TextSoft, 0.30f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Text, "Esc — выход", LP_CX, 698f, Theme.TextSoft, 0.30f, TextAlign.Center);

            // ==== field ====
            DrawField(c);

            // ==== right panel ====
            Ui.DrawPanel(c, RP_CX, 360f, 192f, 356f, 22f, 0.97f);
            LevelDef d = cur >= 0 && cur < defs.Count ? defs[cur] : null;
            if (d != null)
            {
                TextDraw.Draw(c, Fonts.Bold, "ур. " + (cur + 1) + "/" + defs.Count, RP_CX, 30f, Theme.TextDark, 0.44f, TextAlign.Center);
                TextDraw.Draw(c, Fonts.Text, d.Id, RP_CX, 58f, Theme.TextSoft, 0.34f, TextAlign.Center);
                TextDraw.Draw(c, Fonts.Bold, "need: " + Num(d.NeedWater), RP_CX, 114f, Theme.TextDark, 0.42f, TextAlign.Center);
                TextDraw.Draw(c, Fonts.Bold, "par: " + Num(d.ParTime) + " с", RP_CX, 166f, Theme.TextDark, 0.42f, TextAlign.Center);
                if (!string.IsNullOrEmpty(d.Name))
                    TextDraw.Draw(c, Fonts.Text, d.Name, RP_CX, 78f, Theme.TextSoft, 0.30f, TextAlign.Center);
            }

            // validation block
            float py = 462f;
            TextDraw.Draw(c, Fonts.Bold, "ПРОВЕРКА", RP_X0 + 12f, py, Theme.TextSoft, 0.34f, TextAlign.Left);
            py += 26f;
            if (problems.Count == 0)
            {
                TextDraw.Draw(c, Fonts.Bold, "всё в порядке", RP_X0 + 12f, py, new Rgba(0.20f, 0.62f, 0.28f), 0.36f, TextAlign.Left);
            }
            else
            {
                for (int i = 0; i < problems.Count && i < 6; i++)
                {
                    TextDraw.DrawWrapped(c, Fonts.Text, "• " + problems[i], RP_X0 + 8f, py, 352f, new Rgba(0.75f, 0.18f, 0.12f), 0.31f, TextAlign.Left, 1.08f);
                    py += 34f;
                }
            }
            // counts line
            string counts = CountsLine();
            TextDraw.Draw(c, Fonts.Bold, counts, RP_CX, 666f, Theme.TextDark, 0.28f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Text, "W=вода P=яд #=кирпич *=утки", RP_CX, 686f, Theme.TextSoft, 0.26f, TextAlign.Center);

            // buttons (all UiButtons except tool tiles, which are drawn custom above)
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (b.Id >= 100 && b.Id < 100 + ToolChars.Length) continue;
                float hov = hoverId == b.Id ? 1f : 0f;
                float prs = (hov > 0f && lastPress) ? 1f : 0f;
                Ui.DrawButton(c, b, hov, prs, t);
            }
            // tool tile faces (drawn after the button loop so they sit on top)
            for (int i = 0; i < ToolChars.Length; i++)
            {
                UiButton b = FindButton(100 + i);
                if (b.W <= 0f) continue;
                float hov = hoverId == 100 + i ? 1f : 0f;
                bool sel = tool == i;
                Rgba top = sel ? new Rgba(0.20f, 0.80f, 0.86f) : Ui.Lighten(new Rgba(0.13f, 0.24f, 0.29f), 0.10f * hov);
                Rgba bot = sel ? new Rgba(0.10f, 0.62f, 0.70f) : new Rgba(0.10f, 0.18f, 0.22f);
                c.FillRoundedRect(b.X + b.W * 0.5f + 1f, b.Y + b.H * 0.5f + 3f, b.W * 0.5f, b.H * 0.5f - 2f, 12f, new Rgba(0f, 0f, 0f, 0.25f));
                c.FillRoundedRectGradient(b.X + b.W * 0.5f, b.Y + b.H * 0.5f - 1f, b.W * 0.5f, b.H * 0.5f - 3f, 12f, top, bot);
                float sx = b.X + 26f, sy = b.Y + b.H * 0.5f - 3f;
                c.FillRoundedRect(sx, sy, 14f, 13f, 5f, new Rgba(0.05f, 0.1f, 0.12f));
                c.FillRoundedRect(sx, sy, 11f, 10f, 4f, ToolCols[i]);
                TextDraw.Draw(c, Fonts.Bold, ToolNames[i], b.X + 50f, b.Y + 9f, Theme.TextLight, 0.36f, TextAlign.Left);
                if (sel)
                {
                    c.FillCircle(b.X + b.W - 18f, b.Y + b.H * 0.5f - 2f, 5f, new Rgba(1f, 1f, 1f, 0.92f));
                }
            }

            // hover brush preview
            float mx = hoverX, my = hoverY;
            if (hoverInField)
            {
                float rpx = (brush + 0.5f) * CellPx;
                float ccx = FieldX + (hoverCx + 0.5f) * CellPx, ccy = (hoverCy + 0.5f) * CellPx;
                Rgba ring = new Rgba(1f, 1f, 1f, 0.85f);
                if (circle) c.StrokeCircle(ccx, ccy, rpx, 2f, ring);
                else
                {
                    c.StrokeCircle(ccx, ccy, 30f, 0f, ring);
                    c.FillRect(ccx - rpx, ccy - rpx, ccx + rpx, ccy - rpx + 2f, ring);
                    c.FillRect(ccx - rpx, ccy + rpx - 2f, ccx + rpx, ccy + rpx, ring);
                    c.FillRect(ccx - rpx, ccy - rpx, ccx - rpx + 2f, ccy + rpx, ring);
                    c.FillRect(ccx + rpx - 2f, ccy - rpx, ccx + rpx, ccy + rpx, ring);
                }
            }

            // message toast
            if (msgT > 0f)
            {
                float a = MathUtil.Clamp01(msgT / 0.4f);
                c.FillRoundedRect(FieldX + FieldW * 0.5f, 34f, 190f, 22f, 14f, new Rgba(0.05f, 0.09f, 0.12f, 0.82f * a));
                TextDraw.Draw(c, Fonts.Bold, msg, FieldX + FieldW * 0.5f, 22f, msgOk ? new Rgba(0.55f, 0.95f, 0.6f, a) : new Rgba(1f, 0.6f, 0.5f, a), 0.38f, TextAlign.Center);
            }
        }

        // layout constants used by both Update and Render
        const float LP_CX = 16f + 184f;        // 200
        const float LP_X0 = 16f;
        const float RP_CX = 896f + 184f;       // 1080
        const float RP_X0 = 896f;

        bool lastPress;
        float hoverX, hoverY;
        bool hoverInField;
        int hoverCx, hoverCy;

        // Called by App right after Update to give the renderer the pointer position.
        public void SetPointerView(float mx, float my)
        {
            hoverX = mx; hoverY = my;
            hoverInField = mx >= FieldX && mx < FieldX + FieldW && my >= 0f && my < FieldH;
            hoverCx = (int)((mx - FieldX) / CellPx);
            hoverCy = (int)(my / CellPx);
            lastPress = false;   // press flash is cosmetic
        }

        UiButton FindButton(int id)
        {
            for (int i = 0; i < buttons.Count; i++) if (buttons[i].Id == id) return buttons[i];
            UiButton none = new UiButton(); none.W = 0f; return none;
        }

        string CountsLine()
        {
            if (cur < 0 || cur >= maps.Count) return "";
            var m = maps[cur];
            int w = 0, p = 0, br = 0, st = 0;
            for (int r = 0; r < m.Length; r++) for (int x = 0; x < 120; x++)
                {
                    char ch = m[r][x];
                    if (ch == 'w') w++; else if (ch == 'p') p++; else if (ch == '#') br++; else if (ch == '*') st++;
                }
            return "W " + w + "  P " + p + "  # " + br + "  * " + st;
        }

        void DrawField(Canvas c)
        {
            var m = maps[cur];
            // border shade
            c.FillRect(FieldX - 3f, 0f, FieldX + FieldW + 3f, FieldH, new Rgba(0.03f, 0.07f, 0.09f));
            for (int r = 0; r < 180; r++)
            {
                char[] row = m[r];
                float y0 = r * CellPx;
                float y1 = y0 + CellPx;
                for (int x = 0; x < 120; x++)
                {
                    char ch = row[x];
                    float x0 = FieldX + x * CellPx;
                    Rgba col = CellColor(ch);
                    c.FillRect(x0, y0, x0 + CellPx, y1, col);
                }
            }
            // frame
            c.FillRect(FieldX - 6f, 0f, FieldX - 3f, FieldH, new Rgba(0.05f, 0.14f, 0.17f));
            c.FillRect(FieldX + FieldW + 3f, 0f, FieldX + FieldW + 6f, FieldH, new Rgba(0.05f, 0.14f, 0.17f));
        }

        static void DrawOutlined(Canvas c, string text, float cx, float y, float scale, Rgba fill)
        {
            Rgba ol = new Rgba(0.05f, 0.16f, 0.21f);
            TextDraw.Draw(c, Fonts.Bold, text, cx + 2f, y + 2f, ol, scale, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, text, cx - 2f, y + 2f, ol, scale, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, text, cx + 2f, y - 2f, ol, scale, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, text, cx - 2f, y - 2f, ol, scale, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, text, cx, y, fill, scale, TextAlign.Center);
        }
    }
}

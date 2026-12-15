// Level description: a compact text based format that is easy to author by hand
// and easy to parse both in Unity and in the headless test harness.
//
// The world is a pure cellular-automaton grid: EVERY CHARACTER OF THE MAP IS ONE
// CELL of the automaton (there are no tiles anywhere).  One cell is 4 x 4 virtual
// pixels, so the 120 x 180 level below fills the 480 x 720 portrait play field.
//
// Cell characters:
//  #             brick (solid, indestructible: cistern and other masonry)
//  R             rock (solid, indestructible: the purple underground stone)
//  space         dirt (diggable: the player cuts it with the digging brush)
//  .             air (empty cavity / dug tunnel)
//  w             water (initial pool)
//  p             poison (initial pool)
//  B             faucet / drain bucket: any water that flows into it is collected
//  b             bath room interior (the porthole with the tub, visual zone)
//  D             drain (eats any liquid)
//  S             water source (emits water into adjacent air cells)
//  P             poison source (emits poison into adjacent air cells)
//  *             duck (centre of its diamond pocket; pockets are carved in the map)
//  O             buried collectible (starts as a dirt cell with a hidden gem)
//
// The whole level pack lives in Assets/Resources/Levels.txt (plain text, one block per level):
//
//   [level_01]            block header: level id (any text without spaces)
//   name: ...             level name shown in the menus
//   hint: ...             hint line (shown on the brown tutorial panel)
//   need: 20              clean water drops needed to fill the tub
//   par: 40               reference time in seconds (used for the time bonus)
//   budget: 0             total water from all S sources, in drops (0 = none)
//   poison: 0             total poison from all P sources, in drops (0 = none)
//   map:                  the text map follows; first row is the TOP row of the level
//   <rows...>             every following line is one map row (one char = one cell)
//
// A drop is Simulation.CellsPerDrop cells of water.

using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public sealed class LevelDef
    {
        public string Id = "";
        public string Name = "";
        public string Hint = "";
        public int Width;                // cells along x
        public int Height;               // cells along y
        public string[] Rows;            // Rows[0] is the TOP row (y = Height - 1)
        public float NeedWater = 20f;    // clean water drops needed for the bath
        public float StartWater = 0f;    // clean water stored in the bath at start (drops)
        public float ParTime = 0f;       // reference time in seconds (time bonus)
        public float SourceBudget = 0f;  // total water emitted by all S sources, in drops (0 = none)
        public float PoisonBudget = 0f;  // total poison emitted by all P sources, in drops (0 = none)

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>Returns the map character of cell (x, y) with y pointing up. Out of bounds returns 'R'.</summary>
        public char CellAt(int x, int y)
        {
            if (y < 0 || y >= Height) return 'R';
            if (x < 0 || x >= Width) return 'R';
            string row = Rows[Height - 1 - y];
            if (x >= row.Length) return 'R';
            return row[x];
        }
    }

    /// <summary>Parser for the textual level format. Rows are separated by '\n' or ';'.</summary>
    public static class LevelParser
    {
        public const string AllowedChars = "#R .wpbBSD P*O";

        public static LevelDef Parse(string id, string name, string hint, string body, float needWater, float startWater, float parTime, float sourceBudget, float poisonBudget)
        {
            string[] raw = body.Replace("\r", "").Split(new char[] { '\n', ';' });
            return ParseRows(id, name, hint, raw, needWater, startWater, parTime, sourceBudget, poisonBudget);
        }

        /// <summary>Builds a level from an array of map rows (first row = top).</summary>
        public static LevelDef ParseRows(string id, string name, string hint, string[] raw, float needWater, float startWater, float parTime, float sourceBudget, float poisonBudget)
        {
            var def = new LevelDef();
            def.Id = id;
            def.Name = name;
            def.Hint = hint;
            def.NeedWater = needWater;
            def.StartWater = startWater;
            def.ParTime = parTime;
            def.SourceBudget = sourceBudget;
            def.PoisonBudget = poisonBudget;

            var rows = new List<string>();
            int width = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                string line = (raw[i] ?? "").Replace("\r", "");
                // Keep leading spaces (dirt!) but trim trailing whitespace.
                line = line.TrimEnd(' ', '\t');
                if (line.Length == 0 && i == raw.Length - 1) continue; // trailing empty line
                if (line.Length > width) width = line.Length;
                rows.Add(line);
            }
            // The first row in the string is the TOP row.
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Length < width) rows[i] = rows[i].PadRight(width, ' ');
            }
            def.Rows = rows.ToArray();
            def.Width = width;
            def.Height = rows.Count;
            return def;
        }

        /// <summary>Validates the level and returns a list of problems (empty when OK).</summary>
        public static List<string> Validate(LevelDef def)
        {
            var problems = new List<string>();
            if (def.Width <= 0 || def.Height <= 0) { problems.Add("Уровень пуст"); return problems; }
            int faucets = 0, rooms = 0, water = 0, ducks = 0, sources = 0;
            for (int y = 0; y < def.Height; y++)
            {
                for (int x = 0; x < def.Width; x++)
                {
                    char c = def.CellAt(x, y);
                    if (AllowedChars.IndexOf(c) < 0) problems.Add("Неизвестный символ '" + c + "' в (" + x + "," + y + ")");
                    if (c == 'B') faucets++;
                    if (c == 'b') rooms++;
                    if (c == 'w') water++;
                    if (c == 'S') sources++;
                    if (c == '*') ducks++;
                }
            }
            if (faucets == 0) problems.Add("Нет жёлоба-приёмника (B)");
            if (water == 0 && sources == 0) problems.Add("Нет воды (w или S)");
            if (def.NeedWater <= 0f) problems.Add("need должно быть больше нуля");
            if (ducks > 3) problems.Add("Уточек больше трёх (" + ducks + ")");
            if (rooms == 0) problems.Add("Нет комнаты с ванной (b)");
            return problems;
        }

        // ------------------------------------------------------------------
        //  Level pack (.txt): several levels, one block per level.
        // ------------------------------------------------------------------

        /// <summary>
        /// Parses a whole level pack. Blocks start with a line like "[level_01]"; keys are
        /// "name:", "hint:", "need:", "par:", "budget:", "poison:", "start:", "map:".
        /// Everything after "map:" is map rows (literally, '#' is brick there, not a comment)
        /// until the next block header or the end of the file.
        /// Lines starting with '#' or ';' are comments — but only outside of the map.
        /// </summary>
        public static List<LevelDef> ParsePack(string text, List<string> problems = null)
        {
            var list = new List<LevelDef>();
            if (text == null) return list;
            string[] lines = text.Replace("\r", "").Split('\n');

            string id = null, name = "", hint = "";
            float need = 20f, start = 0f, par = 0f, budget = 0f, poison = 0f;
            bool inMap = false;
            var mapRows = new List<string>();

            Action flush = delegate
            {
                if (id == null) return;
                if (mapRows.Count == 0)
                {
                    if (problems != null) problems.Add(id + ": нет карты (map:)");
                }
                else
                {
                    var def = ParseRows(id, name, hint, mapRows.ToArray(), need, start, par, budget, poison);
                    var pl = Validate(def);
                    if (problems != null) foreach (string p in pl) problems.Add(id + ": " + p);
                    list.Add(def);
                }
                id = null; name = ""; hint = ""; need = 20f; start = 0f; par = 0f; budget = 0f; poison = 0f;
                mapRows.Clear();
                inMap = false;
            };

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (inMap)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length > 0 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
                    {
                        inMap = false; // fall through: new block header
                    }
                    else
                    {
                        mapRows.Add(line);
                        continue;
                    }
                }

                string t = line.Trim();
                if (t.Length == 0) continue;
                if (t[0] == '#' || t[0] == ';') continue; // comment

                if (t[0] == '[' && t[t.Length - 1] == ']')
                {
                    flush();
                    id = t.Substring(1, t.Length - 2).Trim();
                    if (id.Length == 0) id = "level_" + (list.Count + 1);
                    continue;
                }
                if (id == null) continue; // text before the first block is ignored

                int colon = t.IndexOf(':');
                if (colon < 0) continue;
                string key = t.Substring(0, colon).Trim().ToLowerInvariant();
                string val = t.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "name": name = val; break;
                    case "hint": hint = val; break;
                    case "need": need = ParseFloat(val, 20f); break;
                    case "start": start = ParseFloat(val, 0f); break;
                    case "par": par = ParseFloat(val, 0f); break;
                    case "budget": budget = ParseFloat(val, 0f); break;
                    case "poison": poison = ParseFloat(val, 0f); break;
                    case "map": inMap = true; break;
                }
            }
            flush();
            return list;
        }

        static float ParseFloat(string s, float fallback)
        {
            float v;
            if (float.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return v;
            return fallback;
        }
    }
}

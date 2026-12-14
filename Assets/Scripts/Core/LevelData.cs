// Level description: a compact text based format that is easy to author by hand
// and easy to parse both in Unity and in the headless test harness.
//
//  #             solid wall
//  space         dirt (diggable)
//  .             empty (air pocket)
//  S             water source (hose with a finite water budget)
//  P             poison source (finite budget; loses the level if it reaches the bath)
//  B             bath mouth (Swompi's shower pipe, accepts clean water)
//  b             bathroom interior (decorative, drawn with the tub and Swompi)
//  D             drain (eats any liquid)
//  G             gate (solid until a switch is pressed)
//  t             toggle block (solid dirt-like block that flips with the switch)
//  /             switch (water that touches it opens the gates / flips toggle blocks)
//  w             water pool (pre-filled water tile)
//  p             poison pool (pre-filled poison tile)
//  *             duck (collectible, needs water)
//  O             buried collectible (hidden in dirt, found by digging)

using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public sealed class LevelDef
    {
        public string Id = "";
        public string Name = "";
        public string Hint = "";
        public int Width;
        public int Height;
        public string[] Rows;            // Rows[0] is the TOP row (y = Height - 1)
        public float NeedWater = 20f;    // amount of clean water needed to fill the bath
        public float StartWater = 0f;    // clean water stored in the bath at start (optional)
        public float ParTime = 0f;       // optional reference time in seconds
        public float SourceBudget = 0f;  // total water emitted by all S sources (0 = default)
        public float PoisonBudget = 0f;  // total poison emitted by all P sources (0 = default)

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        /// <summary>Returns the level character at tile (x, y) with y pointing up. Out of bounds returns '#'.</summary>
        public char TileAt(int x, int y)
        {
            if (y < 0 || y >= Height) return '#';
            if (x < 0 || x >= Width) return '#';
            string row = Rows[Height - 1 - y];
            if (x >= row.Length) return '#';
            return row[x];
        }
    }

    /// <summary>Parser for the textual level format. Rows are separated by '\n' or ';'.</summary>
    public static class LevelParser
    {
        public const string AllowedChars = "# .SPBbDGt/wqp*O";

        public static LevelDef Parse(string id, string name, string hint, string body, float needWater, float startWater, float parTime, float sourceBudget, float poisonBudget)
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
            string[] raw = body.Replace("\r", "").Split(new char[] { '\n', ';' });
            int width = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];
                // Keep leading spaces (dirt!) but trim trailing whitespace.
                line = line.TrimEnd(' ', '\t');
                if (line.Length == 0 && i == raw.Length - 1) continue; // trailing empty line
                if (line.Length == 0) { rows.Add(""); continue; }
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
            int baths = 0, sources = 0, pools = 0;
            for (int y = 0; y < def.Height; y++)
            {
                for (int x = 0; x < def.Width; x++)
                {
                    char c = def.TileAt(x, y);
                    if (AllowedChars.IndexOf(c) < 0) problems.Add("Неизвестный символ '" + c + "' в (" + x + "," + y + ")");
                    if (c == 'B') baths++;
                    if (c == 'S') sources++;
                    if (c == 'w') pools++;
                }
            }
            if (baths == 0) problems.Add("Нет ванны (B)");
            if (sources == 0 && pools == 0) problems.Add("Нет источника воды (S или w)");
            return problems;
        }
    }
}

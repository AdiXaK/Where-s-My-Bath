// Level pack loader. The pack lives in Assets/Resources/Levels.txt (plain text,
// one block per level, see LevelData.cs).  In Unity the host installs PackProvider
// (Resources.Load<TextAsset>("Levels")); the headless harness just points it at the
// file or lets the developer fallback below find it on disk.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Levels
    {
        static List<LevelDef> cache;

        /// <summary>Returns the raw pack text. Installed by the host (Unity: Resources.Load).</summary>
        public static Func<string> PackProvider;

        /// <summary>Validation problems of the last parsed pack (for tools/tests).</summary>
        public static List<string> Problems = new List<string>();

        public static List<LevelDef> All()
        {
            if (cache == null) Build();
            return cache;
        }

        public static int Count { get { return All().Count; } }

        public static LevelDef Get(int index)
        {
            var all = All();
            if (all.Count == 0) return null;
            if (index < 0) index = 0;
            if (index >= all.Count) index = all.Count - 1;
            return all[index];
        }

        /// <summary>Drops the cached pack (tests / hot reload).</summary>
        public static void Reload() { cache = null; }

        static string LoadText()
        {
            try
            {
                if (PackProvider != null)
                {
                    string t = PackProvider();
                    if (!string.IsNullOrEmpty(t)) return t;
                }
            }
            catch (Exception) { }
            // Developer fallback: the raw project file (works from the repo root in the harness).
            try
            {
                string[] candidates = { "Assets/Resources/Levels.txt", "../Assets/Resources/Levels.txt", "../../Assets/Resources/Levels.txt" };
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (System.IO.File.Exists(candidates[i])) return System.IO.File.ReadAllText(candidates[i]);
                }
            }
            catch (Exception) { }
            return null;
        }

        static void Build()
        {
            Problems.Clear();
            string text = LoadText();
            cache = new List<LevelDef>();
            if (string.IsNullOrEmpty(text)) return;
            cache = LevelParser.ParsePack(text, Problems);
        }
    }
}

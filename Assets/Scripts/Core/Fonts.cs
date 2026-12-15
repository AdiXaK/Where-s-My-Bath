// Fonts.cs - baked bitmap font atlases (SWF1 blob built from Assets/ThirdParty/Fonts) and the
// text drawing helpers (TextDraw): left / centre / right aligned lines and word-wrapped text.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public sealed class Glyph
    {
        public short AtlasX, AtlasY, W, H, OffX, OffY, Adv16;
    }

    public sealed class FontFace
    {
        public string Name;
        public int Size, LineHeight, Ascent, Descent;
        public int AtlasW, AtlasH;
        public byte[] Alpha;
        public Glyph[] Glyphs;
        public Dictionary<char, int> Index;

        public int MeasureWidth(string text, float scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int gi = Find(text[i]);
                w += gi >= 0 ? Glyphs[gi].Adv16 : Size / 4;
            }
            return (int)(w * scale / 16f + 0.5f);
        }

        public int Find(char c)
        {
            int idx;
            if (Index.TryGetValue(c, out idx)) return idx;
            return -1;
        }
    }

    public static class Fonts
    {
        static bool loaded;
        static FontFace title, bold, text;
        static readonly Dictionary<char, int> emptyIndex = new Dictionary<char, int>();

        public static FontFace Title { get { Ensure(); return title; } }
        public static FontFace Bold { get { Ensure(); return bold; } }
        public static FontFace Text { get { Ensure(); return text; } }

        public static void Reset() { loaded = false; title = bold = text = null; }

        /// <summary>Optional provider installed by the host (Unity loads the TextAsset).</summary>
        public static Func<byte[]> BlobProvider;

        public static void LoadFromBlob(byte[] blob)
        {
            loaded = true;
            title = bold = text = null;
            int p = 0;
            if (blob[p++] != 'S' || blob[p++] != 'W' || blob[p++] != 'F' || blob[p++] != '1')
                return;
            p += 4; // version
            int count = BitConverter.ToInt32(blob, p); p += 4;
            string chars = FontData.Chars;
            for (int f = 0; f < count; f++)
            {
                int nameLen = BitConverter.ToUInt16(blob, p); p += 2;
                string name = System.Text.Encoding.UTF8.GetString(blob, p, nameLen); p += nameLen;
                var face = new FontFace();
                face.Name = name;
                face.Size = BitConverter.ToInt16(blob, p); p += 2;
                face.LineHeight = BitConverter.ToInt16(blob, p); p += 2;
                face.Ascent = BitConverter.ToInt16(blob, p); p += 2;
                face.Descent = BitConverter.ToInt16(blob, p); p += 2;
                p += 2;
                face.AtlasW = BitConverter.ToUInt16(blob, p); p += 2;
                face.AtlasH = BitConverter.ToUInt16(blob, p); p += 2;
                int glyphCount = BitConverter.ToInt32(blob, p); p += 4;
                int atlasBytes = BitConverter.ToInt32(blob, p); p += 4;
                face.Glyphs = new Glyph[glyphCount];
                for (int g = 0; g < glyphCount; g++)
                {
                    var gl = new Glyph();
                    gl.AtlasX = BitConverter.ToInt16(blob, p); p += 2;
                    gl.AtlasY = BitConverter.ToInt16(blob, p); p += 2;
                    gl.W = BitConverter.ToInt16(blob, p); p += 2;
                    gl.H = BitConverter.ToInt16(blob, p); p += 2;
                    gl.OffX = BitConverter.ToInt16(blob, p); p += 2;
                    gl.OffY = BitConverter.ToInt16(blob, p); p += 2;
                    gl.Adv16 = BitConverter.ToInt16(blob, p); p += 2;
                    face.Glyphs[g] = gl;
                }
                face.Alpha = new byte[atlasBytes];
                Buffer.BlockCopy(blob, p, face.Alpha, 0, atlasBytes);
                p += atlasBytes;
                face.Index = new Dictionary<char, int>(glyphCount);
                for (int g = 0; g < glyphCount && g < chars.Length; g++) face.Index[chars[g]] = g;
                if (name == "Title") title = face;
                else if (name == "Bold") bold = face;
                else if (name == "Text") text = face;
            }
        }

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            byte[] blob = BlobProvider != null ? BlobProvider() : null;
            if (blob == null || blob.Length < 16) return;
            LoadFromBlob(blob);
        }
    }

    public enum TextAlign { Left = 0, Center = 1, Right = 2 }

    public static class TextDraw
    {
        /// <summary>Draws a single line of text. y is the TOP of the line box. Returns the text width in pixels.</summary>
        public static int Draw(Canvas c, FontFace f, string text, float x, float y, Rgba color, float scale = 1f, TextAlign align = TextAlign.Left, float shadowAlpha = 0f, float shadowOff = 2f)
        {
            if (f == null || string.IsNullOrEmpty(text)) return 0;
            int width = f.MeasureWidth(text, scale);
            float ox = x;
            if (align == TextAlign.Center) ox = x - width * 0.5f;
            else if (align == TextAlign.Right) ox = x - width;
            if (shadowAlpha > 0f)
                DrawRaw(c, f, text, ox + shadowOff * scale, y + shadowOff * scale, new Rgba(0f, 0f, 0f, shadowAlpha * color.A), scale);
            DrawRaw(c, f, text, ox, y, color, scale);
            return width;
        }

        static void DrawRaw(Canvas c, FontFace f, string text, float x, float y, Rgba color, float scale)
        {
            float pen = x;
            float baseLine = y + f.Ascent * scale;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\n') continue;
                int gi = f.Find(ch);
                if (gi < 0)
                {
                    pen += f.Size * 0.25f * scale;
                    continue;
                }
                Glyph g = f.Glyphs[gi];
                if (g.W > 0 && g.H > 0)
                {
                    float dx = pen + g.OffX * scale;
                    float dy = baseLine + g.OffY * scale;
                    c.BlitAlphaMask(f.Alpha, f.AtlasW, f.AtlasH, g.AtlasX, g.AtlasY, g.W, g.H, dx, dy, g.W * scale, g.H * scale, color);
                }
                pen += g.Adv16 * scale / 16f;
            }
        }

        /// <summary>Word-wrapped paragraph. Returns the bottom y after drawing.</summary>
        public static float DrawWrapped(Canvas c, FontFace f, string text, float x, float y, float maxWidth, Rgba color, float scale = 1f, TextAlign align = TextAlign.Left, float lineSpacing = 1.12f, float shadowAlpha = 0f)
        {
            if (f == null || string.IsNullOrEmpty(text)) return y;
            string[] words = text.Split(' ');
            string line = "";
            float cy = y;
            float lineH = f.LineHeight * scale * lineSpacing;
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.Length == 0) continue;
                string candidate = line.Length == 0 ? w : line + " " + w;
                if (f.MeasureWidth(candidate, scale) > maxWidth && line.Length > 0)
                {
                    float ax = align == TextAlign.Center ? x + maxWidth * 0.5f : (align == TextAlign.Right ? x + maxWidth : x);
                    Draw(c, f, line, ax, cy, color, scale, align, shadowAlpha);
                    cy += lineH;
                    line = w;
                }
                else
                {
                    line = candidate;
                }
            }
            if (line.Length > 0)
            {
                float ax = align == TextAlign.Center ? x + maxWidth * 0.5f : (align == TextAlign.Right ? x + maxWidth : x);
                Draw(c, f, line, ax, cy, color, scale, align, shadowAlpha);
                cy += lineH;
            }
            return cy;
        }
    }

    public static class FontData
    {
        public const string Chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~«»—–…№·×АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
    }
}

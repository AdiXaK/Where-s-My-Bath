// CrocSprites.cs - baked frames of the crocodile character (idle breathing, blink, happy
// laugh/cheer, sad/cry).  Generated offline by Tools/Sprites/build_sprites.py into
// Assets/Resources/Sprites/croc.bytes: one RGBA atlas (straight alpha, raw-deflated).
// Loaded once by the host and blitted by RoomArt as a regular animated sprite.
using System;
using System.IO;
using System.IO.Compression;

namespace Swompi.Core
{
    public static class CrocSprites
    {
        // frame indices inside the atlas (order of Tools/Sprites/build_sprites.py)
        public const int Idle0 = 0, Idle1 = 1, Blink = 2, Happy0 = 3, Happy1 = 4, Sad0 = 5, Sad1 = 6;

        static bool loaded;
        static Canvas[] frames;
        static int frameW, frameH;

        /// <summary>Optional provider installed by the host / test harness.</summary>
        public static Func<byte[]> BlobProvider;

        public static bool Ready { get { Ensure(); return frames != null && frames.Length > 0; } }
        public static int FrameCount { get { Ensure(); return frames != null ? frames.Length : 0; } }
        public static int FrameWidth { get { Ensure(); return frameW; } }
        public static int FrameHeight { get { Ensure(); return frameH; } }

        public static void Reset() { loaded = false; frames = null; frameW = frameH = 0; }

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            byte[] blob = null;
            try { if (BlobProvider != null) blob = BlobProvider(); }
            catch (Exception) { }
            if (blob == null || blob.Length < 16)
            {
                // Developer fallback: the raw project file (works from the repo root in the harness).
                try
                {
                    string[] candidates = { "Assets/Resources/Sprites/croc.bytes", "../Assets/Resources/Sprites/croc.bytes", "../../Assets/Resources/Sprites/croc.bytes" };
                    for (int i = 0; i < candidates.Length && blob == null; i++)
                        if (File.Exists(candidates[i])) blob = File.ReadAllBytes(candidates[i]);
                }
                catch (Exception) { }
            }
            if (blob == null || blob.Length < 16) return;
            LoadFromBlob(blob);
        }

        /// <summary>Parses an SWSP1 sprite atlas blob (see Tools/Sprites/build_sprites.py).</summary>
        public static void LoadFromBlob(byte[] blob)
        {
            loaded = true;
            frames = null;
            if (blob == null || blob.Length < 16) return;
            int p = 0;
            if (blob[p++] != 'S' || blob[p++] != 'W' || blob[p++] != 'S' || blob[p++] != 'P' || blob[p++] != '1') return;
            p += 4;                                               // version
            int count = BitConverter.ToInt32(blob, p); p += 4;
            if (count <= 0 || count > 64) return;
            int[] rx = new int[count], ry = new int[count], rw = new int[count], rh = new int[count];
            for (int i = 0; i < count; i++)
            {
                int nameLen = BitConverter.ToUInt16(blob, p); p += 2 + nameLen;
                rx[i] = BitConverter.ToInt32(blob, p); p += 4;
                ry[i] = BitConverter.ToInt32(blob, p); p += 4;
                rw[i] = BitConverter.ToInt32(blob, p); p += 4;
                rh[i] = BitConverter.ToInt32(blob, p); p += 4;
            }
            int atlasW = BitConverter.ToInt32(blob, p); p += 4;
            int atlasH = BitConverter.ToInt32(blob, p); p += 4;
            int rawBytes = BitConverter.ToInt32(blob, p); p += 4;
            int packedBytes = BitConverter.ToInt32(blob, p); p += 4;
            if (atlasW <= 0 || atlasH <= 0 || rawBytes != atlasW * atlasH * 4) return;
            byte[] raw = new byte[rawBytes];
            if (packedBytes > 0)
            {
                if (p + packedBytes > blob.Length) return;
                using (var ds = new DeflateStream(new MemoryStream(blob, p, packedBytes), CompressionMode.Decompress))
                {
                    int got = 0;
                    while (got < rawBytes)
                    {
                        int n = ds.Read(raw, got, rawBytes - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    if (got != rawBytes) return;
                }
            }
            else
            {
                if (p + rawBytes > blob.Length) return;
                Buffer.BlockCopy(blob, p, raw, 0, rawBytes);
            }
            var atlas = new Canvas(atlasW, atlasH);
            Buffer.BlockCopy(raw, 0, atlas.Px, 0, rawBytes);
            frameW = rw[0]; frameH = rh[0];
            var list = new Canvas[count];
            for (int i = 0; i < count; i++)
            {
                if (rx[i] < 0 || ry[i] < 0 || rx[i] + rw[i] > atlasW || ry[i] + rh[i] > atlasH) return;
                var fc = new Canvas(rw[i], rh[i]);
                for (int y = 0; y < rh[i]; y++)
                    Buffer.BlockCopy(atlas.Px, ((ry[i] + y) * atlasW + rx[i]) * 4, fc.Px, y * rw[i] * 4, rw[i] * 4);
                list[i] = fc;
            }
            frames = list;
        }

        /// <summary>Straight-alpha scaled blit of one frame at (dx, dy); scale = canvas px per sprite px.</summary>
        public static void Draw(Canvas c, int frame, float dx, float dy, float scale, float alpha = 1f)
        {
            Ensure();
            if (frames == null || frame < 0 || frame >= frames.Length) return;
            c.BlitBlendScaled(frames[frame], dx, dy, scale, alpha);
        }
    }
}

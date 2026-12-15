// Procedural sound synthesis (pure C#). Every effect is generated from
// scratch as a float PCM array, so the project ships without audio assets.
using System;

namespace Swompi.Core
{
    public enum SfxId
    {
        Click = 0,
        Dig = 1,
        WaterCollected = 2,
        Duck = 3,
        Item = 4,
        Switch = 5,
        Poison = 6,
        Gate = 7,
        Win = 8,
        Lose = 9,
        Star = 10,
        Drop = 11,
        Deny = 12,
        Splash = 13,
        PoisonDrain = 14,
        Heartbeat = 15,
        Creak = 16,
        Whisper = 17,
    }

    public static class Sfx
    {
        public const int SampleRate = 44100;

        public static float[] Render(SfxId id)
        {
            switch (id)
            {
                case SfxId.Click: return Click();
                case SfxId.Dig: return Dig();
                case SfxId.WaterCollected: return WaterCollected();
                case SfxId.Duck: return Duck();
                case SfxId.Item: return Item();
                case SfxId.Switch: return Switch();
                case SfxId.Poison: return Poison();
                case SfxId.Gate: return Gate();
                case SfxId.Win: return Win();
                case SfxId.Lose: return Lose();
                case SfxId.Star: return Star();
                case SfxId.Drop: return Drop();
                case SfxId.Deny: return Deny();
                case SfxId.Splash: return Splash();
                case SfxId.PoisonDrain: return PoisonDrain();
                case SfxId.Heartbeat: return Heartbeat();
                case SfxId.Creak: return Creak();
                case SfxId.Whisper: return Whisper();
            }
            return new float[64];
        }

        // ------------------------------------------------------------
        //  Synth helpers
        // ------------------------------------------------------------

        static float[] Buf(float seconds)
        {
            return new float[Math.Max(1, (int)(seconds * SampleRate))];
        }

        enum Wave { Sine, Triangle, Saw, Square, Noise }

        static float Osc(Wave w, double phase, ref uint noiseState)
        {
            double p = phase - Math.Floor(phase);
            switch (w)
            {
                case Wave.Sine: return (float)Math.Sin(p * 2.0 * Math.PI);
                case Wave.Triangle: return (float)(p < 0.5 ? p * 4.0 - 1.0 : 3.0 - p * 4.0);
                case Wave.Saw: return (float)(p * 2.0 - 1.0);
                case Wave.Square: return p < 0.5 ? 1f : -1f;
                default:
                    uint x = noiseState;
                    x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                    noiseState = x;
                    return ((x & 0xFFFF) / 32768f) - 1f;
            }
        }

        /// <summary>Adds a tone sweep with a simple envelope.</summary>
        static void Tone(float[] buf, Wave wave, float startSec, float durSec, float f0, float f1, float amp, float attack, float release, float vibratoHz = 0f, float vibratoDepth = 0f, float noiseMix = 0f)
        {
            int start = (int)(startSec * SampleRate);
            int n = (int)(durSec * SampleRate);
            double phase = 0;
            uint noise = 0x1234567u;
            for (int i = 0; i < n; i++)
            {
                int idx = start + i;
                if (idx < 0 || idx >= buf.Length) continue;
                float t = (float)i / n;
                float f = f0 + (f1 - f0) * t;
                if (vibratoHz > 0f) f += (float)Math.Sin(2.0 * Math.PI * vibratoHz * i / SampleRate) * vibratoDepth * f;
                phase += f / SampleRate;
                float s = Osc(wave, phase, ref noise);
                if (wave != Wave.Noise && noiseMix > 0f)
                {
                    uint ns = noise;
                    float nz = Osc(Wave.Noise, 0, ref ns);
                    noise = ns;
                    s = s * (1f - noiseMix) + nz * noiseMix;
                }
                float env = 1f;
                float a = i / (attack * SampleRate);
                if (a < 1f) env *= a * a;
                float r = (n - i) / (release * SampleRate);
                if (r < 1f) env *= r * r;
                buf[idx] += s * env * amp;
            }
        }

        static void Pluck(float[] buf, float startSec, float freq, float amp, float decay, float bright = 0.35f, float dur = 0.9f)
        {
            int start = (int)(startSec * SampleRate);
            int n = (int)(dur * SampleRate);
            double ph1 = 0, ph2 = 0;
            for (int i = 0; i < n; i++)
            {
                int idx = start + i;
                float t = (float)i / SampleRate;
                float env = (float)Math.Exp(-t / decay);
                float att = Math.Min(1f, t / 0.004f);
                ph1 += freq / SampleRate;
                ph2 += freq * 2.0 / SampleRate;
                float s = (float)Math.Sin(ph1 * 2.0 * Math.PI) + bright * (float)Math.Sin(ph2 * 2.0 * Math.PI) * (float)Math.Exp(-t / (decay * 0.4f));
                float v = s * env * att * amp;
                if (idx < buf.Length) buf[idx] += v;
            }
        }

        static void NoiseBurst(float[] buf, float startSec, float durSec, float amp, float lowpass)
        {
            int start = (int)(startSec * SampleRate);
            int n = (int)(durSec * SampleRate);
            uint st = 0x9E3779B9u ^ (uint)(startSec * 100000f);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                int idx = start + i;
                if (idx < 0 || idx >= buf.Length) continue;
                float nz = Osc(Wave.Noise, 0, ref st);
                lp += (nz - lp) * lowpass;
                float t = (float)i / n;
                float env = (1f - t) * (1f - t);
                buf[idx] += lp * env * amp;
            }
        }

        static float[] Normalize(float[] buf, float peak)
        {
            float max = 0.0001f;
            for (int i = 0; i < buf.Length; i++) { float a = buf[i] < 0 ? -buf[i] : buf[i]; if (a > max) max = a; }
            float k = peak / max;
            for (int i = 0; i < buf.Length; i++) buf[i] *= k;
            return buf;
        }

        static void FadeEdges(float[] buf, float ms)
        {
            int n = Math.Min(buf.Length / 2, (int)(ms * 0.001f * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                buf[i] *= k;
                buf[buf.Length - 1 - i] *= k;
            }
        }

        // ------------------------------------------------------------
        //  Effects
        // ------------------------------------------------------------

        static float[] Click()
        {
            var b = Buf(0.07f);
            Tone(b, Wave.Sine, 0f, 0.05f, 720f, 960f, 0.7f, 0.002f, 0.03f);
            NoiseBurst(b, 0f, 0.012f, 0.25f, 0.6f);
            return Normalize(b, 0.55f);
        }

        static float[] Dig()
        {
            var b = Buf(0.09f);
            NoiseBurst(b, 0f, 0.07f, 1f, 0.22f);
            Tone(b, Wave.Sine, 0f, 0.05f, 190f, 110f, 0.35f, 0.002f, 0.04f);
            return Normalize(b, 0.4f);
        }

        static float[] WaterCollected()
        {
            var b = Buf(0.16f);
            Tone(b, Wave.Sine, 0f, 0.09f, 420f, 760f, 0.5f, 0.002f, 0.07f);
            Tone(b, Wave.Sine, 0.05f, 0.1f, 900f, 1250f, 0.22f, 0.002f, 0.08f);
            return Normalize(b, 0.42f);
        }

        static float[] Splash()
        {
            var b = Buf(0.2f);
            NoiseBurst(b, 0f, 0.18f, 1f, 0.3f);
            Tone(b, Wave.Sine, 0f, 0.12f, 300f, 180f, 0.3f, 0.004f, 0.1f);
            return Normalize(b, 0.35f);
        }

        static float[] Duck()
        {
            var b = Buf(0.42f);
            // "кря-кря": two nasal buzzes
            Tone(b, Wave.Saw, 0.0f, 0.13f, 430f, 310f, 0.55f, 0.01f, 0.06f, 38f, 0.06f, 0.12f);
            Tone(b, Wave.Triangle, 0.0f, 0.13f, 430f, 310f, 0.4f, 0.01f, 0.06f, 38f, 0.06f);
            Tone(b, Wave.Saw, 0.17f, 0.16f, 400f, 260f, 0.55f, 0.01f, 0.09f, 34f, 0.06f, 0.12f);
            Tone(b, Wave.Triangle, 0.17f, 0.16f, 400f, 260f, 0.4f, 0.01f, 0.09f, 34f, 0.06f);
            return Normalize(b, 0.45f);
        }

        static float[] Item()
        {
            var b = Buf(0.5f);
            Tone(b, Wave.Sine, 0.0f, 0.25f, 1318.5f, 1318.5f, 0.35f, 0.003f, 0.22f);
            Tone(b, Wave.Sine, 0.07f, 0.25f, 1760f, 1760f, 0.3f, 0.003f, 0.22f);
            Tone(b, Wave.Sine, 0.14f, 0.3f, 2637f, 2637f, 0.25f, 0.003f, 0.28f);
            return Normalize(b, 0.42f);
        }

        static float[] Switch()
        {
            var b = Buf(0.36f);
            Tone(b, Wave.Triangle, 0f, 0.14f, 784f, 784f, 0.6f, 0.003f, 0.1f);
            Tone(b, Wave.Triangle, 0.11f, 0.22f, 1175f, 1175f, 0.6f, 0.003f, 0.18f);
            Tone(b, Wave.Sine, 0.11f, 0.22f, 2350f, 2350f, 0.2f, 0.003f, 0.18f);
            return Normalize(b, 0.45f);
        }

        static float[] Gate()
        {
            var b = Buf(0.32f);
            Tone(b, Wave.Sine, 0f, 0.25f, 120f, 60f, 0.8f, 0.004f, 0.2f);
            NoiseBurst(b, 0f, 0.12f, 0.5f, 0.4f);
            Tone(b, Wave.Square, 0.02f, 0.08f, 220f, 180f, 0.12f, 0.002f, 0.05f);
            return Normalize(b, 0.45f);
        }

        static float[] Poison()
        {
            var b = Buf(0.42f);
            Tone(b, Wave.Saw, 0f, 0.36f, 210f, 130f, 0.5f, 0.01f, 0.15f, 26f, 0.05f, 0.08f);
            Tone(b, Wave.Square, 0f, 0.36f, 105f, 70f, 0.35f, 0.01f, 0.15f);
            NoiseBurst(b, 0f, 0.2f, 0.35f, 0.5f);
            return Normalize(b, 0.45f);
        }

        static float[] PoisonDrain()
        {
            var b = Buf(0.25f);
            Tone(b, Wave.Sine, 0f, 0.2f, 260f, 90f, 0.6f, 0.004f, 0.12f, 16f, 0.1f);
            NoiseBurst(b, 0f, 0.15f, 0.5f, 0.35f);
            return Normalize(b, 0.35f);
        }

        static float[] Deny()
        {
            var b = Buf(0.16f);
            Tone(b, Wave.Square, 0f, 0.07f, 160f, 140f, 0.5f, 0.002f, 0.04f);
            Tone(b, Wave.Square, 0.08f, 0.07f, 140f, 120f, 0.5f, 0.002f, 0.04f);
            return Normalize(b, 0.32f);
        }

        static float[] Drop()
        {
            var b = Buf(0.07f);
            Tone(b, Wave.Sine, 0f, 0.06f, 1050f, 620f, 0.6f, 0.002f, 0.05f);
            return Normalize(b, 0.25f);
        }

        static float[] Win()
        {
            var b = Buf(1.35f);
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.13f;
                Tone(b, Wave.Triangle, t, 0.5f, notes[i], notes[i], 0.4f, 0.004f, 0.35f);
                Tone(b, Wave.Sine, t, 0.5f, notes[i] * 2f, notes[i] * 2f, 0.12f, 0.004f, 0.3f);
            }
            // final chord
            float[] chord = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
            for (int i = 0; i < chord.Length; i++)
            {
                Tone(b, Wave.Triangle, 0.52f, 0.8f, chord[i], chord[i], 0.28f, 0.01f, 0.65f);
                Tone(b, Wave.Sine, 0.52f, 0.8f, chord[i] * 2f, chord[i] * 2f, 0.08f, 0.02f, 0.6f);
            }
            return Normalize(b, 0.55f);
        }

        static float[] Lose()
        {
            var b = Buf(1.0f);
            float[] notes = { 392f, 329.63f, 261.63f, 196f };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.16f;
                Tone(b, Wave.Triangle, t, 0.4f, notes[i], notes[i] * 0.98f, 0.45f, 0.01f, 0.25f, 5f, 0.01f);
                Tone(b, Wave.Sine, t, 0.4f, notes[i] * 0.5f, notes[i] * 0.5f, 0.3f, 0.01f, 0.25f);
            }
            return Normalize(b, 0.45f);
        }

        static float[] Star()
        {
            var b = Buf(0.4f);
            Tone(b, Wave.Sine, 0f, 0.35f, 1568f, 1568f, 0.5f, 0.003f, 0.3f);
            Tone(b, Wave.Sine, 0f, 0.3f, 3136f, 3136f, 0.2f, 0.003f, 0.25f);
            Tone(b, Wave.Sine, 0.05f, 0.35f, 2349f, 2349f, 0.25f, 0.003f, 0.3f);
            return Normalize(b, 0.42f);
        }

        // ------------------------------------------------------------
        //  Background music loop (gentle, marimba-like, 8 bars)
        // ------------------------------------------------------------

        static float NoteHz(int midi) { return 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0); }

        static float[] Heartbeat()
        {
            // two low muffled thumps ("lub-dub"), like a heart heard through a wall
            var b = Buf(0.62f);
            Tone(b, Wave.Sine, 0.00f, 0.16f, 62f, 40f, 1.0f, 0.008f, 0.06f, 0f, 0f, 0.06f);
            Tone(b, Wave.Sine, 0.20f, 0.14f, 54f, 36f, 0.72f, 0.008f, 0.06f, 0f, 0f, 0.05f);
            return Normalize(b, 0.62f);
        }

        static float[] Creak()
        {
            // a long wooden/pipe creak: slow downward glide with a rough rubbing noise
            var b = Buf(0.95f);
            Tone(b, Wave.Saw, 0.02f, 0.85f, 172f, 118f, 0.30f, 0.12f, 0.30f, 7.5f, 0.035f, 0.28f);
            Tone(b, Wave.Triangle, 0.05f, 0.80f, 86f, 59f, 0.42f, 0.15f, 0.35f, 5.0f, 0.03f, 0.20f);
            NoiseBurst(b, 0.10f, 0.22f, 0.16f, 0.06f);
            NoiseBurst(b, 0.45f, 0.28f, 0.12f, 0.04f);
            return Normalize(b, 0.50f);
        }

        static float[] Whisper()
        {
            // breathy unvoiced whisper: a few soft band-limited noise swells
            var b = Buf(1.35f);
            NoiseBurst(b, 0.00f, 0.26f, 0.55f, 0.22f);
            NoiseBurst(b, 0.30f, 0.18f, 0.42f, 0.30f);
            NoiseBurst(b, 0.56f, 0.30f, 0.50f, 0.16f);
            NoiseBurst(b, 0.95f, 0.34f, 0.34f, 0.24f);
            // a ghostly formant hum under the noise
            Tone(b, Wave.Sine, 0.05f, 1.20f, 232f, 208f, 0.09f, 0.30f, 0.45f, 3.0f, 0.02f, 0.0f);
            return Normalize(b, 0.42f);
        }

        public static float[] RenderMusicLoop()
        {
            const float beat = 0.5f;           // 120 bpm
            const int bars = 8;
            float total = bars * 4 * beat;     // 16 seconds
            var b = Buf(total);
            // F major: F G A Bb C D E
            int[] bassRoots = { 41, 41, 48, 48, 50, 50, 46, 48 }; // F2 F2 C3 C3 D3 D3 Bb2 C3
            int[] bassFifths = { 48, 48, 43, 43, 45, 45, 41, 43 }; // C3 C3 G2 G2 A2 A2 F2 G2
            // melody per bar: (eighth index 0..7, midi)
            int[][,] mel = new int[][,]
            {
                new int[,] { {0, 65}, {2, 69}, {4, 72}, {6, 69} },
                new int[,] { {0, 67}, {2, 69}, {4, 65}, {6, -1} },
                new int[,] { {0, 72}, {2, 67}, {4, 64}, {6, 67} },
                new int[,] { {0, 74}, {2, 72}, {4, 67}, {6, -1} },
                new int[,] { {0, 74}, {2, 77}, {4, 74}, {6, 69} },
                new int[,] { {0, 65}, {2, 69}, {4, 74}, {6, -1} },
                new int[,] { {0, 74}, {2, 70}, {4, 65}, {6, 70} },
                new int[,] { {0, 72}, {2, 67}, {4, 72}, {6, 76} },
            };
            for (int bar = 0; bar < bars; bar++)
            {
                float barStart = bar * 4 * beat;
                int root = bassRoots[bar];
                int fifth = bassFifths[bar];
                Pluck(b, barStart, NoteHz(root), 0.42f, 0.32f, 0.5f, 0.9f);
                Pluck(b, barStart + 2 * beat, NoteHz(fifth), 0.34f, 0.3f, 0.4f, 0.9f);
                Pluck(b, barStart + 1 * beat, NoteHz(root + 12), 0.16f, 0.18f, 0.3f, 0.5f);
                Pluck(b, barStart + 3 * beat, NoteHz(fifth + 12), 0.14f, 0.18f, 0.3f, 0.5f);
                for (int e = 0; e < 4; e++)
                {
                    int m = mel[bar][e, 1];
                    if (m < 0) continue;
                    float t = barStart + mel[bar][e, 0] * beat * 0.5f;
                    Pluck(b, t, NoteHz(m), 0.34f, 0.3f, 0.28f, 0.8f);
                    Pluck(b, t + 0.004f, NoteHz(m + 12), 0.08f, 0.16f, 0.1f, 0.4f);
                }
                // soft shaker every eighth
                for (int e = 0; e < 8; e++)
                {
                    NoiseBurst(b, barStart + e * beat * 0.5f, 0.045f, 0.035f, 0.75f);
                }
            }
            FadeEdges(b, 12f);
            return Normalize(b, 0.5f);
        }
    }
}

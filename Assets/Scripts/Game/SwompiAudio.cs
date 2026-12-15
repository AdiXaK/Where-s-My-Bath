// SwompiAudio.cs - procedural audio for the game: synthesises the music loop and every
// sound effect from Swompi.Core.Sfx (pure math, no audio assets) and plays them through
// two AudioSources.  Clips are created lazily, one per SfxId.
using System.Collections.Generic;
using UnityEngine;
using Swompi.Core;

namespace Swompi.Game
{
    [DisallowMultipleComponent]
    public sealed class SwompiAudio : MonoBehaviour
    {
        [Header("Mix")]
        [Range(0f, 1f)] public float musicVolume = 0.22f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;

        readonly Dictionary<SfxId, AudioClip> sfxClips = new Dictionary<SfxId, AudioClip>();
        AudioSource sfxSource;
        AudioSource musicSource;
        AudioClip musicClip;
        bool soundOn = true;
        bool ready;

        public AudioSource MusicSource { get { return musicSource; } }
        public AudioSource SfxSource { get { return sfxSource; } }

        /// <summary>Creates the AudioSources and synthesises the music loop.  Safe to call twice.</summary>
        public void EnsureReady()
        {
            if (ready) return;
            ready = true;

            musicSource = gameObject.GetComponent<AudioSource>();
            if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.volume = musicVolume;
            musicClip = MakeClip("Swompi Music", Sfx.RenderMusicLoop());
            musicSource.clip = musicClip;

            var sfxGo = new GameObject("Swompi Sfx");
            sfxGo.transform.SetParent(transform, false);
            sfxSource = sfxGo.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = sfxVolume;
        }

        static AudioClip MakeClip(string name, float[] samples)
        {
            if (samples == null || samples.Length == 0) return null;
            var clip = AudioClip.Create(name, samples.Length, 1, Sfx.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        AudioClip ClipFor(SfxId id)
        {
            AudioClip clip;
            if (sfxClips.TryGetValue(id, out clip)) return clip;
            clip = MakeClip(id.ToString(), Sfx.Render(id));
            sfxClips[id] = clip;
            return clip;
        }

        /// <summary>Plays a one-shot sound effect by id.</summary>
        public void Play(SfxId id)
        {
            if (!ready) EnsureReady();
            if (sfxSource == null) return;
            var clip = ClipFor(id);
            if (clip != null) sfxSource.PlayOneShot(clip);
        }

        /// <summary>Starts or stops the music loop to match the game's sound toggle.</summary>
        public void ApplySoundState(bool on, bool force = false)
        {
            if (!ready) EnsureReady();
            if (!force && on == soundOn) return;
            soundOn = on;
            if (musicSource == null) return;
            if (on && musicClip != null)
            {
                musicSource.volume = musicVolume;
                if (!musicSource.isPlaying) musicSource.Play();
            }
            else
            {
                if (musicSource.isPlaying) musicSource.Stop();
            }
        }

        void OnDestroy()
        {
            if (musicClip != null) Destroy(musicClip);
            foreach (var kv in sfxClips) if (kv.Value != null) Destroy(kv.Value);
            sfxClips.Clear();
        }
    }
}

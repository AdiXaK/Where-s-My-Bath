// Unity host for the engine-agnostic Swompi.Core game (desktop / PC build).
// Everything visible is drawn by Swompi.Core into a 1280x720 RGBA Canvas; this
// component uploads that pixel buffer to a Texture2D, shows it on a letterboxed
// RawImage, forwards mouse + keyboard input (touch is supported as a bonus),
// plays procedurally synthesised sounds and persists progress through PlayerPrefs.
//
// The component adds itself automatically when a scene starts (RuntimeInitializeOnLoadMethod),
// so dropping it into any scene is optional. It is also pre-placed in SampleScene.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Swompi.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Swompi.Game
{
    /// <summary>PlayerPrefs-backed save storage for Swompi.Core.GameProgress.</summary>
    public sealed class PlayerPrefsSaveBackend : ISaveBackend
    {
        public int GetInt(string key, int defaultValue) { return PlayerPrefs.GetInt(key, defaultValue); }
        public void SetInt(string key, int value) { PlayerPrefs.SetInt(key, value); }
        public void Flush() { PlayerPrefs.Save(); }
    }

    [DisallowMultipleComponent]
    public sealed class SwompiHost : MonoBehaviour
    {
        public const int VirtualWidth = 1280;
        public const int VirtualHeight = 720;

        // --- core ---
        App app;
        GameProgress progress;
        readonly AppInput input = new AppInput();
        byte[] rowBuffer;
        Texture2D screenTex;
        RawImage screenImage;
        RectTransform imageRect;

        // --- audio ---
        readonly Dictionary<SfxId, AudioClip> sfxClips = new Dictionary<SfxId, AudioClip>();
        AudioSource sfxSource;
        AudioSource musicSource;
        AudioClip musicClip;
        bool lastSoundOn = true;
        float musicVolume = 0.22f;

        // --- lifecycle ---

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // If a host is already placed in the scene (SampleScene has one), do not create a second one.
            if (FindFirstObjectByType<SwompiHost>() != null) return;
            var go = new GameObject("Swompi Game");
            go.AddComponent<SwompiHost>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;
            // Desktop build: Player Settings launch a resizable 1280x720 window
            // (fullscreenMode = Windowed in ProjectSettings); F11 toggles borderless fullscreen.

            // Dark backdrop behind the letterboxed 16:9 picture.
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.035f, 0.09f, 0.12f, 1f);
            }

            // Fonts: baked glyph atlases from Resources (see Assets/Resources/Fonts/fonts.bytes).
            var fontAsset = Resources.Load<TextAsset>("Fonts/fonts");
            if (fontAsset != null) Fonts.LoadFromBlob(fontAsset.bytes);
            else Debug.LogWarning("SwompiHost: Resources/Fonts/fonts.bytes not found - text will not render.");

            // Crocodile animation frames: baked RGBA atlas (see Assets/Resources/Sprites/croc.bytes
            // and Tools/Sprites/build_sprites.py).  Without it the room falls back to the
            // procedural crocodile drawing.
            CrocSprites.BlobProvider = delegate
            {
                var sp = Resources.Load<TextAsset>("Sprites/croc");
                return sp != null ? sp.bytes : null;
            };

            // Level pack: Assets/Resources/Levels.txt (one block per level, see Levels.cs).
            // A level pack saved from the in-engine builder wins over the bundled one, so
            // edits made in a build survive restarts.
            Levels.PackProvider = delegate
            {
                try
                {
                    string over = System.IO.Path.Combine(Application.persistentDataPath, "Levels.txt");
                    if (System.IO.File.Exists(over))
                    {
                        string t = System.IO.File.ReadAllText(over);
                        if (!string.IsNullOrEmpty(t) && t.IndexOf("[level_") >= 0) return t;
                    }
                }
                catch (System.Exception) { }
                var lv = Resources.Load<TextAsset>("Levels");
                return lv != null ? lv.text : null;
            };
            // In-engine level builder: "Сохранить" writes the pack back to Assets/Resources/Levels.txt
            // when running inside the Unity Editor, otherwise to persistentDataPath/Levels.txt.
            Editor.SavePack = delegate(string text)
            {
                try
                {
#if UNITY_EDITOR
                    string resPath = System.IO.Path.Combine(Application.dataPath, "Resources", "Levels.txt");
                    System.IO.File.WriteAllText(resPath, text, new System.Text.UTF8Encoding(false));
                    UnityEditor.AssetDatabase.Refresh();
                    // Drop the copy saved from a build so the project file is the single source of truth.
                    string stale = System.IO.Path.Combine(Application.persistentDataPath, "Levels.txt");
                    if (System.IO.File.Exists(stale)) System.IO.File.Delete(stale);
                    Levels.Reload();
                    return true;
#else
                    string path = System.IO.Path.Combine(Application.persistentDataPath, "Levels.txt");
                    System.IO.File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));
                    Levels.Reload();
                    return true;
#endif
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("Editor save failed: " + e.Message);
                    return false;
                }
            };
            Levels.Reload();
            if (Levels.Count == 0) Debug.LogWarning("SwompiHost: Resources/Levels.txt not found or empty.");
            for (int i = 0; i < Levels.Problems.Count; i++) Debug.LogWarning("Levels.txt: " + Levels.Problems[i]);

            // Core game.
            progress = new GameProgress(new PlayerPrefsSaveBackend());
            app = new App(progress);
            app.OnSfx = PlaySfx;
            rowBuffer = new byte[VirtualWidth * VirtualHeight * 4];

            BuildUi();
            BuildAudio();
            ApplySoundState(true);
        }

        // F11 switches between the default 1280x720 window and borderless fullscreen.
        static void ToggleFullscreen()
        {
            if (UnityEngine.Screen.fullScreen)
            {
                UnityEngine.Screen.SetResolution(VirtualWidth, VirtualHeight, FullScreenMode.Windowed);
            }
            else
            {
                // Use the current display resolution; fall back to 1920x1080 if it is unknown.
                Resolution res = UnityEngine.Screen.currentResolution;
                int w = res.width > 0 ? res.width : 1920;
                int h = res.height > 0 ? res.height : 1080;
                UnityEngine.Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
        }

        void BuildUi()
        {
            // Root canvas (overlay, scales with the screen).
            var canvasGo = new GameObject("Swompi Canvas", typeof(UnityEngine.Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<UnityEngine.Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(VirtualWidth, VirtualHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Full-screen dark backdrop so unused areas are never transparent.
            var bgGo = new GameObject("Backdrop", typeof(RawImage));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImage = bgGo.GetComponent<RawImage>();
            bgImage.color = new Color(0.035f, 0.09f, 0.12f, 1f);
            bgImage.raycastTarget = false;

            // Letterboxed 16:9 game image.
            screenTex = new Texture2D(VirtualWidth, VirtualHeight, TextureFormat.RGBA32, false);
            screenTex.filterMode = FilterMode.Bilinear;
            screenTex.wrapMode = TextureWrapMode.Clamp;
            screenTex.name = "Swompi Screen";

            var imgGo = new GameObject("Game Screen", typeof(RawImage), typeof(AspectRatioFitter));
            imgGo.transform.SetParent(canvasGo.transform, false);
            imageRect = imgGo.GetComponent<RectTransform>();
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            screenImage = imgGo.GetComponent<RawImage>();
            screenImage.texture = screenTex;
            screenImage.color = Color.white;
            screenImage.raycastTarget = false;
            var fitter = imgGo.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)VirtualWidth / VirtualHeight;
        }

        void BuildAudio()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.volume = musicVolume;
            musicClip = MakeClip("Swompi Music", Sfx.RenderMusicLoop());
            musicSource.clip = musicClip;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.7f;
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

        void PlaySfx(SfxId id)
        {
            if (sfxSource == null) return;
            var clip = ClipFor(id);
            if (clip != null) sfxSource.PlayOneShot(clip);
        }

        void ApplySoundState(bool force)
        {
            bool on = app != null && app.SoundOn;
            if (!force && on == lastSoundOn) return;
            lastSoundOn = on;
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

        // --- per-frame ---

        void Update()
        {
            if (app == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) dt = 1f / 60f;
            if (dt > 0.1f) dt = 0.1f;

            ReadInput(dt);
            app.Update(dt, input);
            ApplySoundState(false);

            // Render the canvas and upload it to the GPU.
            app.Render();
            app.Canvas.CopyRowsFlipped(rowBuffer);
            screenTex.LoadRawTextureData(rowBuffer);
            screenTex.Apply(false, false);
        }

        void ReadInput(float dt)
        {
            // Reset one-frame flags; Held/session state is filled in below.
            input.Pressed = false;
            input.Released = false;
            input.RightPressed = false;
            input.BackPressed = false;
            input.MutePressed = false;
            input.PausePressed = false;
            input.RestartPressed = false;
            input.AnyKey = false;
            input.ConfirmPressed = false;
            input.NavLeft = false;
            input.NavRight = false;
            input.NavUp = false;
            input.NavDown = false;

            bool hasPointer = false;
            bool held = false, pressed = false, released = false;
            float sx = -1000f, sy = -1000f;

#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                sx = mp.x; sy = mp.y;
                hasPointer = true;
                held |= mouse.leftButton.isPressed;
                pressed |= mouse.leftButton.wasPressedThisFrame;
                released |= mouse.leftButton.wasReleasedThisFrame;
                input.RightPressed |= mouse.rightButton.wasPressedThisFrame;
            }
            var touch = Touchscreen.current;
            if (touch != null)
            {
                var pt = touch.primaryTouch;
                bool tDown = pt.press.isPressed;
                if (tDown || pt.press.wasPressedThisFrame || pt.press.wasReleasedThisFrame)
                {
                    Vector2 tp = pt.position.ReadValue();
                    sx = tp.x; sy = tp.y;
                    hasPointer = true;
                    held |= tDown;
                    pressed |= pt.press.wasPressedThisFrame;
                    released |= pt.press.wasReleasedThisFrame;
                }
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                input.BackPressed |= kb.escapeKey.wasPressedThisFrame;
                input.PausePressed |= kb.pKey.wasPressedThisFrame;
                input.RestartPressed |= kb.rKey.wasPressedThisFrame;
                input.MutePressed |= kb.mKey.wasPressedThisFrame;
                input.ConfirmPressed |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                input.NavLeft |= kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
                input.NavRight |= kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
                input.NavUp |= kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
                input.NavDown |= kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
                input.AnyKey |= kb.anyKey.wasPressedThisFrame;
                if (kb.f11Key.wasPressedThisFrame) ToggleFullscreen();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            Vector3 mp = Input.mousePosition;
            sx = mp.x; sy = mp.y;
            hasPointer = true;
            if (Input.GetMouseButtonDown(0)) pressed = true;
            if (Input.GetMouseButton(0)) held = true;
            if (Input.GetMouseButtonUp(0)) released = true;
            if (Input.GetMouseButtonDown(1)) input.RightPressed = true;
            if (Input.GetKeyDown(KeyCode.Escape)) input.BackPressed = true;
            if (Input.GetKeyDown(KeyCode.P)) input.PausePressed = true;
            if (Input.GetKeyDown(KeyCode.R)) input.RestartPressed = true;
            if (Input.GetKeyDown(KeyCode.M)) input.MutePressed = true;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) input.ConfirmPressed = true;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) input.NavLeft = true;
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) input.NavRight = true;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) input.NavUp = true;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) input.NavDown = true;
            if (Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();
            if (Input.anyKeyDown) input.AnyKey = true;
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                sx = t.position.x; sy = t.position.y;
                if (t.phase == TouchPhase.Began) pressed = true;
                if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) held = true;
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) released = true;
            }
#endif


            input.HasPointer = hasPointer;
            if (hasPointer)
            {
                Vector2 v = ScreenToVirtual(sx, sy);
                input.MouseX = v.x;
                input.MouseY = v.y;
            }
            input.Pressed = pressed;
            input.Held = held;
            input.Released = released;
        }

        /// <summary>Converts screen pixels (bottom-left origin) to the 1280x720 virtual canvas.</summary>
        Vector2 ScreenToVirtual(float screenX, float screenY)
        {
            if (imageRect == null) return new Vector2(-1000f, -1000f);
            var corners = new Vector3[4];
            imageRect.GetWorldCorners(corners);
            // corners: 0 = bottom-left, 1 = top-left, 2 = top-right, 3 = bottom-right
            float x0 = corners[0].x, y0 = corners[0].y;
            float x1 = corners[2].x, y1 = corners[2].y;
            float w = Mathf.Max(1f, x1 - x0);
            float h = Mathf.Max(1f, y1 - y0);
            return new Vector2((screenX - x0) / w * VirtualWidth, (y1 - screenY) / h * VirtualHeight);
        }

        void OnDestroy()
        {
            if (screenTex != null) Destroy(screenTex);
            if (musicClip != null) Destroy(musicClip);
            foreach (var kv in sfxClips) if (kv.Value != null) Destroy(kv.Value);
            sfxClips.Clear();
        }
    }
}

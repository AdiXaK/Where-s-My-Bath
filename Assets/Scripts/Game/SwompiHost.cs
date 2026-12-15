// Unity host for the engine-agnostic Swompi.Core game (desktop / PC build).
//
// The host wires together the components and config assets of the game:
//   GameConfig.asset   frame rate, volumes, resource paths, save prefix
//   HorrorConfig.asset per-level dread curve + effect multipliers (Swompi.Core.Horror)
//   SwompiScreen       uploads the 1280x720 core canvas to a Texture2D / RawImage
//   SwompiAudio        procedural music loop + sound effects (Swompi.Core.Sfx)
//   SwompiInputReader  mouse / touch / keyboard -> Swompi.Core.AppInput
//
// It is pre-placed in SampleScene (via Assets/Prefabs/SwompiHost.prefab) and also adds
// itself automatically when a scene has none (RuntimeInitializeOnLoadMethod), so the
// game boots from any scene.  Swompi.Core itself stays pure C# (no UnityEngine).
using UnityEngine;
using Swompi.Core;

namespace Swompi.Game
{
    [DisallowMultipleComponent]
    public sealed class SwompiHost : MonoBehaviour
    {
        [Header("Config assets (Resources/Config, loaded when empty)")]
        [SerializeField] GameConfig gameConfig;
        [SerializeField] HorrorConfig horrorConfig;

        [Header("Components (found on this object when empty)")]
        [SerializeField] SwompiScreen screen;
        [SerializeField] SwompiAudio audio;
        [SerializeField] SwompiInputReader inputReader;

        // --- core ---
        App app;
        GameProgress progress;
        readonly AppInput input = new AppInput();
        bool booted;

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
            Boot();
        }

        void Boot()
        {
            if (booted) return;
            booted = true;

            if (gameConfig == null) gameConfig = Resources.Load<GameConfig>("Config/GameConfig");
            if (horrorConfig == null) horrorConfig = Resources.Load<HorrorConfig>("Config/HorrorConfig");
            if (screen == null) screen = GetComponent<SwompiScreen>();
            if (audio == null) audio = GetComponent<SwompiAudio>();
            if (inputReader == null) inputReader = GetComponent<SwompiInputReader>();

            // Defaults keep the game playable even when the config assets were removed.
            int targetFps = gameConfig != null ? gameConfig.targetFrameRate : 60;
            int vSync = gameConfig != null ? gameConfig.vSyncCount : 1;
            if (targetFps > 0) Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = vSync;

            Color backdrop = gameConfig != null ? gameConfig.backdropColor : new Color(0.035f, 0.09f, 0.12f, 1f);

            // Dark backdrop behind the letterboxed 16:9 picture.
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = backdrop;
            }

            // Fonts: baked glyph atlases from Resources (see Assets/Resources/Fonts/fonts.bytes).
            string fontsPath = gameConfig != null ? gameConfig.fontsResourcePath : "Fonts/fonts";
            var fontAsset = Resources.Load<TextAsset>(fontsPath);
            if (fontAsset != null) Fonts.LoadFromBlob(fontAsset.bytes);
            else Debug.LogWarning("SwompiHost: " + fontsPath + ".bytes not found - text will not render.");

            // Crocodile animation frames: baked RGBA atlas (see Assets/Resources/Sprites/croc.bytes
            // and Tools/Sprites/build_sprites.py).  Without it the room falls back to the
            // procedural crocodile drawing.
            string crocPath = gameConfig != null ? gameConfig.crocAtlasResourcePath : "Sprites/croc";
            CrocSprites.BlobProvider = delegate
            {
                var sp = Resources.Load<TextAsset>(crocPath);
                return sp != null ? sp.bytes : null;
            };

            // Level pack: Assets/Resources/Levels.txt (one block per level, see Levels.cs).
            // A level pack saved from the in-engine builder wins over the bundled one, so
            // edits made in a build survive restarts.
            string levelsPath = gameConfig != null ? gameConfig.levelsResourcePath : "Levels";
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
                var lv = Resources.Load<TextAsset>(levelsPath);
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
            if (Levels.Count == 0) Debug.LogWarning("SwompiHost: " + levelsPath + " not found or empty.");
            for (int i = 0; i < Levels.Problems.Count; i++) Debug.LogWarning("Levels.txt: " + Levels.Problems[i]);

            // Progressive horror: a designer-tuned curve from the config asset (or the core defaults).
            if (horrorConfig != null) horrorConfig.Apply();
            else Horror.Reset();

            // Presentation components (created at runtime when the scene has none).
            if (screen == null) screen = gameObject.AddComponent<SwompiScreen>();
            if (audio == null) audio = gameObject.AddComponent<SwompiAudio>();
            if (inputReader == null) inputReader = gameObject.AddComponent<SwompiInputReader>();
            screen.SetBackdrop(backdrop);
            screen.EnsureReady();
            inputReader.Screen = screen;
            if (gameConfig != null)
            {
                audio.musicVolume = gameConfig.musicVolume;
                audio.sfxVolume = gameConfig.sfxVolume;
            }
            audio.EnsureReady();

            // Core game.
            string prefix = gameConfig != null ? gameConfig.saveKeyPrefix : "";
            progress = new GameProgress(new PlayerPrefsSaveBackend(prefix));
            app = new App(progress);
            app.OnSfx = audio.Play;
            audio.ApplySoundState(app.SoundOn, true);
        }

        // --- per-frame ---

        void Update()
        {
            if (app == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) dt = 1f / 60f;
            if (dt > 0.1f) dt = 0.1f;

            inputReader.Read(input);
            app.Update(dt, input);
            audio.ApplySoundState(app.SoundOn, false);

            // Render the canvas and upload it to the GPU.
            app.Render();
            screen.Present(app.Canvas);
        }

        // --- accessors ---

        public App App { get { return app; } }
        public GameProgress Progress { get { return progress; } }
        public SwompiScreen Screen { get { return screen; } }
        public SwompiAudio Audio { get { return audio; } }
    }
}

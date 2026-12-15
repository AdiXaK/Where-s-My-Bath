// Top-level game application: screens, input handling and frame composition.
// Engine agnostic: the Unity host just forwards input + time and uploads the canvas.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public enum Screen { Splash = 0, Menu = 1, LevelSelect = 2, Playing = 3, HowTo = 4, Editor = 5 }

    public enum SfxAction { None = 0, Play, Stop }

    /// <summary>Host services the app needs (implemented by Unity host or test harness).</summary>
    public interface IAppHost
    {
        void PlaySfx(SfxId id);
        void SetMusic(bool on);
        void SaveInt(string key, int value);
        int LoadInt(string key, int defaultValue);
    }

    public sealed class AppInput
    {
        public float MouseX, MouseY;   // virtual 1280x720 coords
        public bool Pressed;           // went down this frame
        public bool Held;
        public bool Released;
        public bool RightPressed;
        public bool BackPressed;       // Esc
        public bool MutePressed;       // M
        public bool PausePressed;      // P
        public bool RestartPressed;    // R
        public bool AnyKey;
        public bool TouchMode;
        public bool HasPointer;
        // PC keyboard navigation (Enter/Space + arrows/WASD)
        public bool ConfirmPressed;
        public bool NavLeft;
        public bool NavRight;
        public bool NavUp;
        public bool NavDown;
    }

    public sealed class App
    {
        public const int VW = Theme.VW;
        public const int VH = Theme.VH;

        public readonly Canvas Canvas;
        public readonly GameProgress Progress;
        public Screen Screen = Screen.Splash;
        public Screen prevScreen = Screen.Menu;

        // splash
        float splashT;

        // menu / level select
        float screenT;
        int selectedLevel;
        List<UiButton> buttons = new List<UiButton>(24);

        // gameplay
        public Simulation Sim;
        public LevelView View;
        public int CurrentLevel;
        // level builder (Screen.Editor) and a scratch level being test-played from it
        public Editor Editor;
        LevelDef testDef;
        public bool InTest { get { return testDef != null; } }
        float hintT;
        float pausedT;
        bool paused;
        float winDelay;
        bool winRecorded;

        // transitions
        float fade;              // 1 = black overlay fully visible
        int fadeDir;             // -1 fade out, +1 fade in
        Action fadeMid;
        float fadeDuration = 0.22f;

        // popup after level end (null = none)
        public enum ResultPopup { None, Win, Lose }
        public ResultPopup Popup = ResultPopup.None;
        float popupT;

        // input state
        bool prevHeld;
        float mouseX, mouseY;
        float pressX, pressY;
        bool wasDraggingDig;
        Vec2 lastDig;
        int hoverId;
        float hoverAnim;

        // background bubbles
        sealed class Bubble { public float X, Y, R, Speed, Phase, Alpha; }
        readonly List<Bubble> bubbles = new List<Bubble>(40);

        // persistent
        bool soundOn;
        float time;
        public bool TouchMode;
        Rng rng = new Rng(12345);

        // debug / testing helpers
        public bool AutoAdvanceSplash;
        public Action<SfxId> OnSfx;

        public App(GameProgress progress)
        {
            Progress = progress;
            Canvas = new Canvas(VW, VH);
            soundOn = progress.SoundOn;
            View = new LevelView();
            InitBubbles();
            Screen = Screen.Splash;
            splashT = 0f;
        }

        void InitBubbles()
        {
            bubbles.Clear();
            for (int i = 0; i < 34; i++)
            {
                var b = new Bubble();
                b.X = rng.Range(0f, VW);
                b.Y = rng.Range(0f, VH);
                b.R = rng.Range(4f, 22f);
                b.Speed = rng.Range(8f, 34f);
                b.Phase = rng.Range(0f, 6.28f);
                b.Alpha = rng.Range(0.02f, 0.07f);
                bubbles.Add(b);
            }
        }

        public float Time { get { return time; } }
        public bool IsPaused { get { return paused; } }
        public IReadOnlyList<UiButton> Buttons { get { return buttons; } }
        public float HoverAnim { get { return hoverAnim; } }
        public int HoverId { get { return hoverId; } }
        public float PopupT { get { return popupT; } }
        public float WinDelay { get { return winDelay; } }
        public bool WinRecorded { get { return winRecorded; } }
        public float SplashT { get { return splashT; } }
        public float ScreenT { get { return screenT; } }
        public float PausedT { get { return pausedT; } }
        public float Fade { get { return fade; } }
        public bool ShowPauseMenu { get; private set; }
        public bool SoundOn { get { return soundOn; } }

        // ------------------------------------------------------------------
        //  Navigation
        // ------------------------------------------------------------------

        public void StartFade(Action mid)
        {
            fadeMid = mid;
            fadeDir = 1;
            fade = 0f;
        }

        void Goto(Screen s)
        {
            prevScreen = Screen;
            Screen = s;
            screenT = 0f;
            buttons.Clear();
            hoverId = 0;
        }

        public void GoToMenu()
        {
            StartFade(delegate { Goto(Screen.Menu); });
        }

        public void OpenLevelSelect()
        {
            selectedLevel = Progress.LastPlayedLevel;
            StartFade(delegate { Goto(Screen.LevelSelect); });
        }

        public void OpenHowTo()
        {
            StartFade(delegate { Goto(Screen.HowTo); });
        }

        /// <summary>Opens the in-engine level builder (also available from the main menu).</summary>
        public void OpenEditor()
        {
            if (Editor == null)
            {
                Editor = new Editor();
                Editor.OnExit = delegate { PlaySfx(SfxId.Click); GoToMenu(); };
                Editor.OnTest = delegate(LevelDef def) { StartTestLevel(def); };
            }
            Editor.Open();
            StartFade(delegate { Goto(Screen.Editor); });
        }

        /// <summary>Plays a level straight from the editor without touching progress/unlocks.</summary>
        void StartTestLevel(LevelDef def)
        {
            testDef = def;
            Sim = new Simulation(def);
            View.Reset(Sim, def);
            hintT = 0f;
            paused = false;
            ShowPauseMenu = false;
            Popup = ResultPopup.None;
            popupT = 0f;
            winDelay = 0f;
            winRecorded = false;
            wasDraggingDig = false;
            PlaySfx(SfxId.Click);
            Goto(Screen.Playing);
        }

        void StopTest()
        {
            testDef = null;
            Sim = null;
            PlaySfx(SfxId.Click);
            Goto(Screen.Editor);
            if (Editor != null) Editor.Open();
        }

        public void StartLevel(int index, bool restart = false)
        {
            if (!restart && !Progress.IsUnlocked(index)) return;
            CurrentLevel = index;
            Progress.LastPlayedLevel = index;
            if (restart)
            {
                LoadLevel(index);
                paused = false; ShowPauseMenu = false; Popup = ResultPopup.None;
            }
            else
            {
                StartFade(delegate { LoadLevel(index); });
            }
        }

        void LoadLevel(int index)
        {
            var def = Levels.Get(index);
            Sim = new Simulation(def);
            View.Reset(Sim, def);
            hintT = 0f;
            paused = false;
            ShowPauseMenu = false;
            Popup = ResultPopup.None;
            popupT = 0f;
            winDelay = 0f;
            winRecorded = false;
            wasDraggingDig = false;
            Goto(Screen.Playing);
        }

        // ------------------------------------------------------------------
        //  Input → virtual coordinates
        // ------------------------------------------------------------------

        /// <summary>Updates pointer position (virtual coords). Call before Update().</summary>
        public void SetPointer(float vx, float vy) { mouseX = vx; mouseY = vy; }

        public void OnBackButton()
        {
            if (fadeDir != 0) return;
            if (Screen == Screen.Editor)
            {
                PlaySfx(SfxId.Click);
                if (Editor != null && Editor.OnExit != null) Editor.OnExit(); else GoToMenu();
            }
            else if (Screen == Screen.Playing && testDef != null)
            {
                if (ShowPauseMenu) { ShowPauseMenu = false; paused = false; PlaySfx(SfxId.Click); }
                else if (Popup == ResultPopup.None) { paused = true; ShowPauseMenu = true; pausedT = 0f; PlaySfx(SfxId.Click); }
                else StopTest();
            }
            else if (Screen == Screen.Playing)
            {
                if (ShowPauseMenu) { ShowPauseMenu = false; paused = false; PlaySfx(SfxId.Click); }
                else if (Popup == ResultPopup.Win) { }
                else if (Popup == ResultPopup.Lose) { RestartCurrent(); }
                else { paused = true; ShowPauseMenu = true; pausedT = 0f; PlaySfx(SfxId.Click); }
            }
            else if (Screen == Screen.HowTo || Screen == Screen.LevelSelect)
            {
                PlaySfx(SfxId.Click);
                GoToMenu();
            }
        }

        void PlaySfx(SfxId id)
        {
            if (!soundOn) return;
            if (OnSfx != null) OnSfx(id);
        }

        // ------------------------------------------------------------------
        //  Main update
        // ------------------------------------------------------------------

        public void Update(float dt, AppInput input)
        {
            if (dt > 0.1f) dt = 0.1f; // protect against hitches
            time += dt;
            screenT += dt;
            TouchMode = input.TouchMode;
            if (input.HasPointer) { mouseX = input.MouseX; mouseY = input.MouseY; }

            bool press = input.Pressed && fadeDir == 0;
            bool held = input.Held && fadeDir == 0;
            bool release = input.Released && fadeDir == 0;
            bool wasPrevHeld = prevHeld;
            prevHeld = input.Held;

            // global keys
            if (input.BackPressed && fadeDir == 0) OnBackButton();
            if (input.MutePressed && fadeDir == 0)
            {
                soundOn = !soundOn;
                Progress.SoundOn = soundOn;
            }
            if (input.RestartPressed && Screen == Screen.Playing && fadeDir == 0 && !ShowPauseMenu && Popup == ResultPopup.None)
            {
                RestartCurrent();
            }
            if (input.PausePressed && fadeDir == 0 && Screen == Screen.Playing)
            {
                if (ShowPauseMenu) { ShowPauseMenu = false; paused = false; PlaySfx(SfxId.Click); }
                else if (Popup == ResultPopup.None) { paused = true; ShowPauseMenu = true; pausedT = 0f; PlaySfx(SfxId.Click); }
            }

            hoverAnim = 0f;
            hoverId = 0;
            lastPressed = press;

            if (input.HasPointer) { mouseX = input.MouseX; mouseY = input.MouseY; }
            switch (Screen)
            {
                case Screen.Splash:
                    UpdateSplash(dt, input);
                    break;
                case Screen.Menu:
                    UpdateMenu(dt, input, press, held);
                    break;
                case Screen.LevelSelect:
                    UpdateLevelSelect(dt, input, press);
                    break;
                case Screen.HowTo:
                    UpdateHowTo(dt, input, press);
                    break;
                case Screen.Playing:
                    UpdatePlaying(dt, input, press, held, release, wasPrevHeld);
                    break;
                case Screen.Editor:
                    if (Editor != null) Editor.Update(dt, input, press, held, release);
                    break;
            }

            // fade transition
            if (fadeDir != 0)
            {
                fade += fadeDir * dt / fadeDuration;
                if (fade >= 1f)
                {
                    fade = 1f;
                    var mid = fadeMid;
                    fadeMid = null;
                    fadeDir = -1;
                    if (mid != null) mid();
                }
                else if (fade <= 0f)
                {
                    fade = 0f;
                    fadeDir = 0;
                }
            }
        }

        void UpdateSplash(float dt, AppInput input)
        {
            splashT += dt;
            if (input.AnyKey || input.Pressed || AutoAdvanceSplash)
            {
                input.AnyKey = false;
                AutoAdvanceSplash = false;
                PlaySfx(SfxId.Click);
                GoToMenu();
            }
        }

        // ------------------------------------------------------------------
        //  Menu
        // ------------------------------------------------------------------

        void UpdateMenu(float dt, AppInput input, bool press, bool held)
        {
            buttons.Clear();
            float cx = VW * 0.5f;
            // big play button
            AddButton(1, 0, cx - 190f, 402f, 380f, 92f, ButtonStyle.Green, "ИГРАТЬ", IconId.Play, true, 0.86f);
            AddButton(2, 0, cx - 290f, 512f, 220f, 68f, ButtonStyle.Blue, "Уровни", IconId.MenuList, true, 0.58f);
            AddButton(3, 0, cx + 70f, 512f, 220f, 68f, ButtonStyle.Yellow, "Как играть", IconId.Droplet, true, 0.54f);
            // sound toggle top right, level builder top left
            AddButton(4, 0, VW - 132f, 30f, 96f, 60f, ButtonStyle.Dark, "", soundOn ? IconId.SoundOn : IconId.SoundOff, true, 0.5f);
            AddButton(5, 0, 36f, 30f, 236f, 60f, ButtonStyle.Dark, "Конструктор", IconId.Gear, true, 0.46f);

            int clicked = HitTestButtons(input, press, held);
            if (clicked == 1)
            {
                int lvl = Progress.FirstUnfinishedLevel();
                StartLevel(lvl);
            }
            else if (clicked == 2) OpenLevelSelect();
            else if (clicked == 3) OpenHowTo();
            else if (clicked == 4)
            {
                soundOn = !soundOn;
                Progress.SoundOn = soundOn;
                PlaySfx(SfxId.Click);
            }
            else if (clicked == 5) OpenEditor();
            else if (input.ConfirmPressed && fadeDir == 0)
            {
                // PC keyboard shortcut: Enter / Space starts the game
                PlaySfx(SfxId.Click);
                int lvl = Progress.FirstUnfinishedLevel();
                StartLevel(lvl);
            }
        }

        // ------------------------------------------------------------------
        //  Level select
        // ------------------------------------------------------------------

        void UpdateLevelSelect(float dt, AppInput input, bool press)
        {
            buttons.Clear();
            AddButton(10, 0, 36f, 30f, 72f, 60f, ButtonStyle.Dark, "", IconId.Back, true, 0.5f);
            AddButton(11, 0, VW - 132f, 30f, 96f, 60f, ButtonStyle.Dark, "", soundOn ? IconId.SoundOn : IconId.SoundOff, true, 0.5f);

            int n = Levels.Count;
            for (int i = 0; i < n; i++)
            {
                var def = Levels.Get(i);
                float gx = i % 4, gy = i / 4;
                float cardW = 246f, cardH = 168f, gap = 26f;
                float totalW = 4 * cardW + 3 * gap;
                float x0 = (VW - totalW) * 0.5f + gx * (cardW + gap);
                float y0 = 112f + gy * (cardH + 22f);
                bool unlocked = Progress.IsUnlocked(i);
                UiButton b = new UiButton();
                b.Id = 100 + i; b.Param = i;
                b.X = x0; b.Y = y0; b.W = cardW; b.H = cardH;
                b.Enabled = unlocked;
                b.Style = ButtonStyle.Green;
                buttons.Add(b);
            }
            int clicked = HitTestButtons(input, press, false);
            if (clicked == 10) { PlaySfx(SfxId.Click); GoToMenu(); }
            else if (clicked == 11) { soundOn = !soundOn; Progress.SoundOn = soundOn; PlaySfx(SfxId.Click); }
            else if (clicked >= 100)
            {
                int lvl = clicked - 100;
                selectedLevel = lvl;
                if (Progress.IsUnlocked(lvl)) { PlaySfx(SfxId.Click); StartLevel(lvl); }
                else PlaySfx(SfxId.Deny);
            }
            else if (fadeDir == 0)
            {
                // PC keyboard navigation over the 4x3 card grid
                int sel = selectedLevel;
                if (sel < 0 || sel >= n) sel = 0;
                if (input.NavLeft && sel % 4 > 0) sel--;
                if (input.NavRight && sel % 4 < 3 && sel + 1 < n) sel++;
                if (input.NavUp && sel >= 4) sel -= 4;
                if (input.NavDown && sel + 4 < n) sel += 4;
                if (sel != selectedLevel)
                {
                    selectedLevel = sel;
                    PlaySfx(SfxId.Drop);
                }
                if (input.ConfirmPressed)
                {
                    if (Progress.IsUnlocked(selectedLevel)) { PlaySfx(SfxId.Click); StartLevel(selectedLevel); }
                    else PlaySfx(SfxId.Deny);
                }
            }
        }

        // ------------------------------------------------------------------
        //  How to play
        // ------------------------------------------------------------------

        void UpdateHowTo(float dt, AppInput input, bool press)
        {
            buttons.Clear();
            AddButton(10, 0, 36f, 30f, 72f, 60f, ButtonStyle.Dark, "", IconId.Back, true, 0.5f);
            int clicked = HitTestButtons(input, press, false);
            if (clicked == 10) { PlaySfx(SfxId.Click); GoToMenu(); }
        }

        // ------------------------------------------------------------------
        //  Playing
        // ------------------------------------------------------------------

        void RestartCurrent()
        {
            PlaySfx(SfxId.Click);
            if (testDef != null) { StartTestLevel(testDef); return; }
            StartLevel(CurrentLevel, true);
        }

        public void RestartCurrentPublic() { RestartCurrent(); }

        void UpdatePlaying(float dt, AppInput input, bool press, bool held, bool release, bool wasPrevHeld)
        {
            buttons.Clear();
            if (Sim == null) return;
            hintT += dt;

            // pause / popup handling
            if (ShowPauseMenu)
            {
                pausedT += dt;
                AddPauseButtons();
                int clicked = HitTestButtons(input, press, held);
                if (clicked == 201) { ShowPauseMenu = false; paused = false; PlaySfx(SfxId.Click); }
                else if (clicked == 202) { ShowPauseMenu = false; paused = false; RestartCurrent(); }
                else if (clicked == 203) { ShowPauseMenu = false; paused = false; if (testDef != null) StopTest(); else { PlaySfx(SfxId.Click); GoToMenu(); } }
                else if (clicked == 204) { soundOn = !soundOn; Progress.SoundOn = soundOn; PlaySfx(SfxId.Click); }
                // consume simulation pause but still animate view slowly
                View.Update(dt * 0.25f, false, NullSfx);
                return;
            }

            // result popup
            if (Popup != ResultPopup.None)
            {
                popupT += dt;
                AddPopupButtons();
                int clicked = HitTestButtons(input, press, held);
                if (Popup == ResultPopup.Win)
                {
                    View.Update(dt, soundOn, PlaySfx);
                    if (input.ConfirmPressed && fadeDir == 0 && popupT > 0.7f) clicked = 301;
                    if (clicked == 301 && popupT > 0.7f)
                    {
                        if (testDef != null) { StopTest(); }
                        else
                        {
                            int next = CurrentLevel + 1;
                            if (next < Levels.Count) { PlaySfx(SfxId.Click); StartLevel(next); }
                            else { PlaySfx(SfxId.Click); OpenLevelSelect(); }
                        }
                    }
                    else if (clicked == 302 && popupT > 0.4f) { ShowPauseMenu = false; Popup = ResultPopup.None; RestartCurrent(); }
                    else if (clicked == 303 && popupT > 0.4f) { if (testDef != null) StopTest(); else { PlaySfx(SfxId.Click); OpenLevelSelect(); } }
                }
                else
                {
                    View.Update(dt, soundOn, PlaySfx);
                    if (input.ConfirmPressed && fadeDir == 0 && popupT > 0.35f) clicked = 302;
                    if (clicked == 302 && popupT > 0.35f) { RestartCurrent(); }
                    else if (clicked == 303 && popupT > 0.35f) { PlaySfx(SfxId.Click); GoToMenu(); }
                }
                return;
            }

            // HUD buttons (always hit-testable, even while simulation plays)
            // HUD buttons exactly where the original puts them (top right of the portrait field)
            AddButton(201, 0, Theme.FieldX + 388f, 12f, 78f, 36f, ButtonStyle.Cyan, "Пауза", IconId.None, true, 0.40f);
            AddButton(202, 0, Theme.FieldX + 326f, 10f, 44f, 44f, ButtonStyle.Cyan, "", IconId.Restart, true, 0.5f);

            // digging input
            float vx = mouseX, vy = mouseY;
            bool inField = vx >= FieldXf && vx < FieldXf + Theme.FieldW && vy >= Theme.FieldY && vy < Theme.FieldY + Theme.FieldH;
            Vec2 worldPos = ScreenToWorld(vx, vy);
            Vec2 prevWorld = lastDig;

            bool pointerActive = press || held;
            if (press) { pressX = vx; pressY = vy; View.ClickRipple = 1f; View.ClickX = vx; View.ClickY = vy; }

            // HUD buttons take priority: if pressed on a button, don't dig
            bool onButton = false;
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (vx >= b.X && vx <= b.X + b.W && vy >= b.Y && vy <= b.Y + b.H) { onButton = true; break; }
            }

            int hudClicked = HitTestButtons(input, press, held);
            if (hudClicked == 201) { paused = true; ShowPauseMenu = true; pausedT = 0f; PlaySfx(SfxId.Click); return; }
            if (hudClicked == 202) { RestartCurrent(); return; }

            if (!onButton && pointerActive && inField)
            {
                if (press || !wasPrevHeld) lastDig = worldPos;
                float radius = 5.0f;   // digging brush in cells (~20 px on the field)
                int dug;
                if (press || !wasDraggingDig) dug = Sim.DigCircle(worldPos, radius);
                else dug = Sim.DigSegment(lastDig, worldPos, radius);
                lastDig = worldPos;
                wasDraggingDig = true;
            }
            if (release) { wasDraggingDig = false; }

            // fixed-step simulation (up to 4 steps per frame to catch up)
            if (Sim.State == SimState.Playing)
            {
                simAccum += dt;
                int steps = 0;
                while (simAccum >= Simulation.StepDt && steps < 5)
                {
                    Sim.Step();
                    simAccum -= Simulation.StepDt;
                    steps++;
                    if (Sim.State != SimState.Playing) break;
                }
                if (steps == 5) simAccum = 0f;
                // time scale: at 60 fps this gives 1 sim step per frame.
            }
            View.ConsumeEvents(soundOn, PlaySfx);
            View.Update(dt, soundOn, PlaySfx);

            // level end handling
            if (Sim.State == SimState.Won && Popup == ResultPopup.None)
            {
                winDelay += dt;
                if (!winRecorded && winDelay > 0.25f)
                {
                    winRecorded = true;
                    if (testDef == null) Progress.Complete(CurrentLevel, Sim.GetStars(), Sim.Time);
                }
                if (winDelay > 1.25f)
                {
                    Popup = ResultPopup.Win;
                    popupT = 0f;
                }
            }
            else if (Sim.State == SimState.Lost && Popup == ResultPopup.None)
            {
                winDelay += dt;
                if (winDelay > 1.1f)
                {
                    Popup = ResultPopup.Lose;
                    popupT = 0f;
                }
            }
            viewTime = hintT;
        }

        float simAccum;
        float viewTime;
        void OpenLevelSelectAfterMenu() { }
        static void NullSfx(SfxId id) { }

        public const float FieldXf = Theme.FieldX;
        public float ViewTime { get { return viewTime; } }
        public float SimAccum { get { return simAccum; } }

        public Vec2 ScreenToWorld(float vx, float vy)
        {
            // cell coordinates: one cell = Simulation.CellPx pixels, y points up
            float sx = (vx - Theme.FieldX) / Simulation.CellPx;
            float sy = (Theme.FieldY + Theme.FieldH - vy) / Simulation.CellPx;
            return new Vec2(sx, sy);
        }

        public Vec2 WorldToScreen(float wx, float wy)
        {
            int H = Sim != null ? Sim.Height : 180;
            return new Vec2(Theme.FieldX + wx * Simulation.CellPx, Theme.FieldY + (H - wy) * Simulation.CellPx);
        }

        void AddButton(int id, int param, float x, float y, float w, float h, ButtonStyle style, string label, IconId icon, bool enabled, float labelScale)
        {
            UiButton b = new UiButton();
            b.Id = id; b.Param = param; b.X = x; b.Y = y; b.W = w; b.H = h; b.Style = style; b.Label = label; b.Icon = icon; b.Enabled = enabled; b.LabelScale = labelScale;
            buttons.Add(b);
        }

        void AddPauseButtons()
        {
            float cx = VW * 0.5f;
            float y = 300f;
            AddButton(201, 0, cx - 180f, y, 360f, 76f, ButtonStyle.Green, "Продолжить", IconId.Play, true, 0.62f);
            AddButton(202, 0, cx - 180f, y + 92f, 360f, 72f, ButtonStyle.Yellow, "Заново", IconId.Restart, true, 0.58f);
            AddButton(203, 0, cx - 180f, y + 180f, 360f, 72f, ButtonStyle.Blue, testDef != null ? "В редактор" : "В меню", IconId.Back, true, 0.58f);
            AddButton(204, 0, cx - 180f, y + 268f, 360f, 66f, ButtonStyle.Dark, soundOn ? "Звук: вкл" : "Звук: выкл", soundOn ? IconId.SoundOn : IconId.SoundOff, true, 0.5f);
        }

        void AddPopupButtons()
        {
            float cx = VW * 0.5f;
            if (Popup == ResultPopup.Win)
            {
                // results screen buttons in the original's layout: Replay | Next, Levels below
                AddButton(302, 0, 424f, 518f, 200f, 56f, ButtonStyle.Cyan, "Заново", IconId.None, true, 0.50f);
                AddButton(301, 0, 656f, 518f, 200f, 56f, ButtonStyle.Cyan, "Далее", IconId.None, true, 0.50f);
                AddButton(303, 0, 540f, 597f, 200f, 56f, ButtonStyle.Cyan, "Уровни", IconId.None, true, 0.50f);
            }
            else
            {
                AddButton(302, 0, cx - 270f, 470f, 260f, 78f, ButtonStyle.Yellow, "Заново", IconId.Restart, true, 0.62f);
                AddButton(303, 0, cx + 10f, 470f, 260f, 78f, ButtonStyle.Blue, "В меню", IconId.Back, true, 0.6f);
            }
        }

        /// <summary>Hit tests current buttons with the pointer. Handles hover + click sounds.</summary>
        int HitTestButtons(AppInput input, bool press, bool held)
        {
            float vx = mouseX, vy = mouseY;
            int clicked = 0;
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                bool over = vx >= b.X && vx <= b.X + b.W && vy >= b.Y && vy <= b.Y + b.H;
                if (over && b.Enabled)
                {
                    hoverId = b.Id;
                    hoverAnim = 1f;
                    if (press && input.HasPointer) clicked = b.Id;
                }
            }
            return clicked;
        }

        // ------------------------------------------------------------------
        //  Render
        // ------------------------------------------------------------------

        public void Render()
        {
            Canvas c = Canvas;
            c.Clear();
            DrawBackground(c, time);

            switch (Screen)
            {
                case Screen.Splash: RenderSplash(c); break;
                case Screen.Menu: RenderMenu(c); break;
                case Screen.LevelSelect: RenderLevelSelect(c); break;
                case Screen.HowTo: RenderHowTo(c); break;
                case Screen.Playing: RenderPlaying(c); break;
                case Screen.Editor:
                    if (Editor != null) { Editor.SetPointerView(mouseX, mouseY); Editor.Render(c); }
                    break;
            }

            if (fade > 0.001f)
            {
                c.FastRectGradient(0, 0, VW, VH, new Rgba(0.02f, 0.05f, 0.07f, fade), new Rgba(0.02f, 0.05f, 0.07f, fade));
            }
        }

        void DrawBackground(Canvas c, float t)
        {
            c.FastRectGradient(0, 0, VW, VH, Theme.BgTop, Theme.BgBottom);
            // soft vignette light
            c.FillGlow(VW * 0.5f, VH * 0.34f, VW * 0.62f, new Rgba(0.3f, 0.7f, 0.75f, 0.10f), 1.4f);
            // rising bubbles
            for (int i = 0; i < bubbles.Count; i++)
            {
                Bubble b = bubbles[i];
                float y = VH + 30f - ((b.Y + t * b.Speed) % (VH + 60f));
                float x = b.X + MathUtil.Sin(t * 0.8f + b.Phase) * 16f;
                c.StrokeCircle(x, y, b.R, 2.2f, new Rgba(Theme.Bubble.R, Theme.Bubble.G, Theme.Bubble.B, b.Alpha * 3f));
                c.FillCircle(x - b.R * 0.3f, y - b.R * 0.3f, b.R * 0.22f, new Rgba(1f, 1f, 1f, b.Alpha * 2f));
            }
            // floor gradient band
            c.FillRectGradient(0, VH - 120f, VW, VH, new Rgba(0f, 0f, 0f, 0f), new Rgba(0f, 0f, 0f, 0.35f));
            // floating decorative droplets
            for (int i = 0; i < 10; i++)
            {
                float px = Noise.Hash(i, 1, 91) * VW;
                float ph = (t * (0.05f + Noise.Hash(i, 2, 91) * 0.04f) + Noise.Hash(i, 3, 91));
                ph -= (float)Math.Floor(ph);
                float py = VH + 20f - ph * (VH + 40f);
                float a = MathUtil.Sin(ph * MathUtil.Pi) * 0.5f;
                c.FillEllipse(px, py, 4f + Noise.Hash(i, 4, 91) * 4f, 8f, new Rgba(0.55f, 0.85f, 0.95f, 0.12f * a));
            }
        }

        // ------------------------------------------------------------------
        //  Splash
        // ------------------------------------------------------------------

        void RenderSplash(Canvas c)
        {
            float t = splashT;
            // logo burst behind the character
            float ring = 1f - MathUtil.Smooth((t - 0.1f) / 0.6f);
            c.FillGlow(VW * 0.5f, 430f, 420f, new Rgba(0.3f, 0.75f, 0.8f, 0.22f), 1.5f);
            if (ring > 0.01f)
            {
                c.StrokeCircle(VW * 0.5f, 430f, 190f + (1f - ring) * 240f, 6f * ring, new Rgba(0.6f, 0.95f, 1f, 0.3f * ring));
                c.StrokeCircle(VW * 0.5f, 430f, 130f + (1f - ring) * 180f, 4f * ring, new Rgba(1f, 1f, 1f, 0.2f * ring));
            }
            // Swompi in the tub
            float pop = MathUtil.Clamp01(t / 0.35f);
            float ease = 1f - (1f - pop) * (1f - pop);
            Art.DrawSwompi(c, VW * 0.5f, 438f + (1f - ease) * 40f, 1.72f * (0.9f + 0.1f * ease), 0.9f, t, 0.6f + 0.4f * MathUtil.Sin(t * 3f), 0f, true, t);

            // title text
            string a1 = "ГДЕ МОЯ ВОДА?";
            string a2 = "Приключения крокодильчика";
            float ty = 84f - (1f - ease) * 20f;
            // shadow
            TextDraw.Draw(c, Fonts.Title, a1, VW * 0.5f + 5f, ty + 6f, new Rgba(0f, 0f, 0f, 0.4f), 1.02f, TextAlign.Center);
            // outline via 4 offsets
            Rgba tc = new Rgba(1f, 0.95f, 0.72f);
            Rgba outline = new Rgba(0.06f, 0.2f, 0.26f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * MathUtil.Pi / 4f;
                TextDraw.Draw(c, Fonts.Title, a1, VW * 0.5f + MathUtil.Cos(ang) * 5f, ty + MathUtil.Sin(ang) * 5f, outline, 1.02f, TextAlign.Center);
            }
            TextDraw.Draw(c, Fonts.Title, a1, VW * 0.5f, ty, tc, 1.02f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, a2, VW * 0.5f, 168f, new Rgba(0.72f, 0.93f, 1f, ease), 0.72f, TextAlign.Center, 0.5f, 2f);

            // press any key prompt pulsing
            float pulse = 0.55f + 0.45f * MathUtil.Sin(t * 4f);
            string prompt = "Нажми любую клавишу или кликни мышкой";
            TextDraw.Draw(c, Fonts.Bold, prompt, VW * 0.5f, VH - 92f, new Rgba(1f, 1f, 1f, 0.5f + 0.5f * pulse), 0.62f, TextAlign.Center, 0.55f, 2f);
            // little duck line
            for (int i = -2; i <= 2; i++)
            {
                float dx = VW * 0.5f + i * 64f;
                float bob = MathUtil.Sin(t * 2.5f + i * 0.8f) * 5f;
                float sc = i == 0 ? 1f : 0.7f;
                Art.DrawDuck(c, dx, VH - 44f + bob, 40f * sc, i <= 0 ? 1f : 0f, t, 0f, i == 0 ? 1f : 0.85f, false);
            }
        }

        // ------------------------------------------------------------------
        //  Menu
        // ------------------------------------------------------------------

        void RenderMenu(Canvas c)
        {
            float t = time;
            float cx = VW * 0.5f;

            // Title
            string a1 = "ГДЕ МОЯ ВОДА?";
            float bob = MathUtil.Sin(t * 1.6f) * 4f;
            Rgba tc = new Rgba(1f, 0.95f, 0.72f);
            Rgba outline = new Rgba(0.06f, 0.2f, 0.26f);
            TextDraw.Draw(c, Fonts.Title, a1, cx + 5f, 38f + bob, new Rgba(0f, 0f, 0f, 0.4f), 1.14f, TextAlign.Center);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * MathUtil.Pi / 4f;
                TextDraw.Draw(c, Fonts.Title, a1, cx + MathUtil.Cos(ang) * 6f, 38f + bob + MathUtil.Sin(ang) * 6f, outline, 1.12f, TextAlign.Center);
            }
            TextDraw.Draw(c, Fonts.Title, a1, cx, 38f + bob, tc, 1.12f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Bold, "Приключения крокодильчика", cx, 140f, new Rgba(0.72f, 0.93f, 1f), 0.72f, TextAlign.Center, 0.5f, 2f);

            // Swompi hero on the left, decorative duck on the right
            Art.DrawSwompi(c, 250f, 500f, 1.05f, 0.86f, t, 0.5f + 0.5f * MathUtil.Sin(t * 2.2f), 0f, true, t);
            // little sign above the tub on the right
            Art.DrawDuck(c, 1010f, 430f + MathUtil.Sin(t * 2.4f) * 6f, 110f, 1f, t, 0f, 1f, false);
            Art.DrawDuck(c, 1120f, 500f + MathUtil.Sin(t * 2.4f + 1f) * 6f, 76f, 0.6f, t, 0f, 1f, true);
            // droplets falling around
            for (int i = 0; i < 6; i++)
            {
                float dx = 150f + i * 200f;
                Ui.DrawDrip(c, dx, 190f + (i % 2) * 30f, t + i * 0.7f, 2.6f, 70f, new Rgba(0.6f, 0.9f, 1f, 0.65f));
            }

            // progress summary under play button
            int stars = Progress.TotalStars();
            int totalStars = Levels.Count * 3;
            // (buttons occupy y 512..580, so the summary pill sits below them at y 594..636)
            Ui.DrawPanel(c, cx, 614f, 168f, 19f, 16f, 0.96f);
            Ui.DrawStar(c, cx - 140f, 614f, 16f, true, t);
            TextDraw.Draw(c, Fonts.Bold, stars + " / " + totalStars, cx - 114f, 601f, Theme.TextDark, 0.5f, TextAlign.Left);
            TextDraw.Draw(c, Fonts.Text, "звёзд собрано", cx + 144f, 604f, Theme.TextSoft, 0.44f, TextAlign.Right);

            // buttons
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                float press = (prevHeld && hoverId == b.Id && hoverId != 0 && IsPointerDownOn(b)) ? 1f : 0f;
                Ui.DrawButton(c, b, hov, press, t);
            }
        }

        bool IsPointerDownOn(UiButton b)
        {
            return lastPressed && mouseX >= b.X && mouseX <= b.X + b.W && mouseY >= b.Y && mouseY <= b.Y + b.H && hoverId == b.Id;
        }

        bool lastPressed;

        // ------------------------------------------------------------------
        //  Level select
        // ------------------------------------------------------------------

        void RenderLevelSelect(Canvas c)
        {
            float t = time;
            float cx = VW * 0.5f;
            string head = "УРОВНИ";
            Rgba tc = new Rgba(1f, 0.95f, 0.72f);
            Rgba outline = new Rgba(0.06f, 0.2f, 0.26f);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * MathUtil.Pi / 4f;
                TextDraw.Draw(c, Fonts.Title, head, cx + MathUtil.Cos(ang) * 4.5f, 28f + MathUtil.Sin(ang) * 4.5f, outline, 0.86f, TextAlign.Center);
            }
            TextDraw.Draw(c, Fonts.Title, head, cx, 28f, tc, 0.86f, TextAlign.Center);

            int totalStars = Levels.Count * 3;
            int stars = Progress.TotalStars();
            // star pill top right of center
            Ui.DrawPanel(c, VW * 0.5f + 300f, 56f, 130f, 28f, 16f, 1f);
            Ui.DrawStar(c, VW * 0.5f + 198f, 56f, 17f, true, t);
            TextDraw.Draw(c, Fonts.Bold, stars + " / " + totalStars, VW * 0.5f + 222f, 42f, Theme.TextDark, 0.56f, TextAlign.Left);

            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (b.Id >= 100)
                {
                    RenderLevelCard(c, b, i);
                }
                else
                {
                    float hov = hoverId == b.Id ? 1f : 0f;
                    Ui.DrawIconButton(c, b.X + b.W * 0.5f, b.Y + b.H * 0.5f, 30f, b.Icon, hov, 0f, t);
                }
            }
        }

        void RenderLevelCard(Canvas c, UiButton b, int i)
        {
            float t = time;
            var def = Levels.Get(b.Param);
            int stars = Progress.GetStars(b.Param);
            bool unlocked = Progress.IsUnlocked(b.Param);
            bool done = Progress.IsCompleted(b.Param);
            // Keyboard selection ring is shown only while the mouse is not hovering any card.
            bool kbSel = b.Param == selectedLevel && hoverId < 100;
            float hov = (hoverId == b.Id || kbSel) && unlocked ? 1f : 0f;
            float cy = b.Y + b.H * 0.5f - hov * 3f;
            float cx = b.X + b.W * 0.5f;
            float hw = b.W * 0.5f, hh = b.H * 0.5f;
            // shadow
            c.FillRoundedRect(cx, cy + 8f, hw + 4f, hh + 4f, 24f, new Rgba(0f, 0f, 0f, 0.3f));
            // card
            Rgba border = done ? new Rgba(0.25f, 0.65f, 0.32f) : Theme.PanelBorder;
            if (kbSel && unlocked) border = Theme.BtnYellow;
            c.FillRoundedRect(cx, cy, hw + 4f, hh + 4f, 24f, border);
            Rgba top = unlocked ? Theme.Panel : new Rgba(0.42f, 0.5f, 0.56f);
            Rgba bot = unlocked ? Theme.PanelShade : new Rgba(0.32f, 0.4f, 0.46f);
            if (hov > 0f) { top = Ui.Lighten(top, 0.25f * hov); bot = Ui.Lighten(bot, 0.15f * hov); }
            c.FillRoundedRectGradient(cx, cy, hw, hh, 20f, top, bot);
            // number badge (top-left corner)
            float badgeX = b.X + 38f, badgeY = b.Y + 36f;
            c.FillCircle(badgeX, badgeY + 3f, 23f, new Rgba(0f, 0f, 0f, 0.28f));
            c.FillCircle(badgeX, badgeY, 23f, unlocked ? Theme.BtnBlueDark : new Rgba(0.2f, 0.26f, 0.3f));
            c.FillCircle(badgeX, badgeY - 2f, 20.5f, unlocked ? Theme.BtnBlue : new Rgba(0.33f, 0.4f, 0.46f));
            TextDraw.Draw(c, Fonts.Bold, (b.Param + 1).ToString(), badgeX, badgeY - 17f, Theme.TextLight, 0.62f, TextAlign.Center, 0.35f, 1.6f);
            if (unlocked)
            {
                // level name (up to 2 lines), left aligned next to the badge
                TextDraw.DrawWrapped(c, Fonts.Bold, def.Name, b.X + 70f, b.Y + 16f, b.W - 110f - (done ? 12f : 0f), Theme.TextDark, 0.44f, TextAlign.Left, 1.02f);
                // mini preview strip
                DrawMiniPreview(c, def, cx, b.Y + 92f, b.W - 36f, 62f);
                // stars
                Ui.DrawStarIcons(c, b.X + 32f, b.Y + b.H - 24f, 13f, 3f, stars, t);
                // best time or drop count
                int best = Progress.GetBestTime(b.Param);
                if (best > 0)
                {
                    Ui.DrawIcon(c, IconId.Clock, b.X + 152f, b.Y + b.H - 24f, 19f, Theme.TextSoft, t);
                    int m = best / 60, s2 = best % 60;
                    TextDraw.Draw(c, Fonts.Text, m + ":" + (s2 < 10 ? "0" : "") + s2, b.X + 167f, b.Y + b.H - 35f, Theme.TextSoft, 0.46f, TextAlign.Left);
                }
                else
                {
                    TextDraw.Draw(c, Fonts.Text, (int)def.NeedWater + " капель", b.X + b.W - 20f, b.Y + b.H - 35f, Theme.TextSoft, 0.46f, TextAlign.Right);
                }
            }
            else
            {
                Ui.DrawIcon(c, IconId.Lock, cx, cy + 6f, 54f, new Rgba(0.85f, 0.9f, 0.94f, 0.9f), t);
                TextDraw.Draw(c, Fonts.Bold, "Закрыто", cx, b.Y + b.H - 44f, new Rgba(0.85f, 0.9f, 0.94f, 0.9f), 0.5f, TextAlign.Center);
            }
            if (done)
            {
                // check ribbon top-right
                float rx = b.X + b.W - 34f, ry = b.Y + 28f;
                c.FillCircle(rx, ry + 3f, 16f, new Rgba(0f, 0f, 0f, 0.25f));
                c.FillCircle(rx, ry, 16f, Theme.BtnGreenDark);
                c.FillCircle(rx, ry - 1.5f, 14f, Theme.BtnGreen);
                Ui.DrawIcon(c, IconId.Check, rx, ry - 1.5f, 18f, Theme.TextLight, t);
            }
        }

        void DrawMiniPreview(Canvas c, LevelDef def, float cx, float cy, float w, float h)
        {
            float cell = Math.Min(w / def.Width, h / def.Height);
            float ox = cx - def.Width * cell * 0.5f, oy = cy - def.Height * cell * 0.5f;
            c.FillRoundedRect(cx, cy, w * 0.5f + 4f, h * 0.5f + 4f, 8f, new Rgba(0.1f, 0.17f, 0.22f));
            int W = def.Width, H = def.Height;
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    char ch = def.CellAt(x, y);
                    float px = ox + x * cell, py = oy + (H - 1 - y) * cell;
                    Rgba col;
                    switch (ch)
                    {
                        case '#': col = new Rgba(0.07f, 0.25f, 0.25f); break;
                        case 'R': col = new Rgba(0.48f, 0.42f, 0.68f); break;
                        case ' ': col = new Rgba(0.71f, 0.42f, 0.21f); break;
                        case '.': col = new Rgba(0.08f, 0.07f, 0.06f); break;
                        case 'b': col = new Rgba(0.92f, 0.76f, 0.40f); break;
                        case 'B': col = new Rgba(0.06f, 0.29f, 0.28f); break;
                        case 'S': col = new Rgba(0.3f, 0.72f, 0.98f); break;
                        case 'P': col = new Rgba(0.7f, 0.35f, 0.95f); break;
                        case 'w': col = new Rgba(0.2f, 0.85f, 0.97f); break;
                        case 'p': col = new Rgba(0.7f, 0.35f, 0.95f); break;
                        case 'D': col = new Rgba(0.55f, 0.62f, 0.68f); break;
                        case '*': col = new Rgba(0.95f, 0.65f, 0.74f); break;
                        case 'O': col = new Rgba(0.2f, 0.12f, 0.05f); break;
                        default: col = new Rgba(0.08f, 0.07f, 0.06f); break;
                    }
                    c.FillRect(px, py, px + cell - 0.4f, py + cell - 0.4f, col);
                }
            }
        }

        // ------------------------------------------------------------------
        //  How to play
        // ------------------------------------------------------------------

        void DrawKeyHint(Canvas c, float x, float y, string key, string label)
        {
            int kw = Fonts.Bold.MeasureWidth(key, 0.44f) + 22;
            c.FillRoundedRect(x + kw * 0.5f, y + 2f, kw * 0.5f, 15f, 7f, new Rgba(0.13f, 0.22f, 0.28f));
            c.FillRoundedRect(x + kw * 0.5f, y, kw * 0.5f, 14f, 6f, Theme.BtnYellow);
            TextDraw.Draw(c, Fonts.Bold, key, x + kw * 0.5f, y - 10f, Theme.TextDark, 0.44f, TextAlign.Center);
            TextDraw.Draw(c, Fonts.Text, label, x + kw + 8f, y - 8f, Theme.TextSoft, 0.46f, TextAlign.Left);
        }

        void RenderHowTo(Canvas c)
        {
            float t = time;
            float cx = VW * 0.5f;
            Ui.DrawPanel(c, cx, 368f, 520f, 276f, 30f);
            string head = "Как играть";
            TextDraw.Draw(c, Fonts.Title, head, cx, 122f, Theme.TextDark, 0.62f, TextAlign.Center);

            float y = 202f;
            float xIcon = cx - 450f;
            float xText = cx - 395f;

            // row 1: dig
            c.FillRoundedRect(xIcon, y + 12f, 28f, 28f, 10f, new Rgba(0.42f, 0.27f, 0.16f));
            c.FillCircle(xIcon - 6f, y + 14f, 7f, new Rgba(0.62f, 0.42f, 0.26f));
            c.FillCircle(xIcon + 8f, y + 6f, 5f, new Rgba(0.74f, 0.53f, 0.34f));
            Ui.DrawIcon(c, IconId.Droplet, xIcon + 16f, y + 2f, 18f, Theme.WaterTop, t);
            TextDraw.Draw(c, Fonts.Bold, "Копай землю", xText, y - 10f, Theme.TextDark, 0.6f, TextAlign.Left);
            TextDraw.DrawWrapped(c, Fonts.Text, "Зажми левую кнопку мыши и веди по земле — вода потечёт по прокопанному пути.", xText, y + 22f, 760f, Theme.TextSoft, 0.5f, TextAlign.Left, 1.12f);
            y += 82f;

            // row 2: bath
            Art.DrawSwompi(c, xIcon, y + 16f, 0.26f, 1f, t, 0.7f, 0f, false, t);
            TextDraw.Draw(c, Fonts.Bold, "Наполни ванную", xText, y - 10f, Theme.TextDark, 0.6f, TextAlign.Left);
            TextDraw.DrawWrapped(c, Fonts.Text, "Крокодил очень любит купаться. Доведи до его ванной нужное количество чистой воды.", xText, y + 22f, 760f, Theme.TextSoft, 0.5f, TextAlign.Left, 1.12f);
            y += 82f;

            // row 3: ducks & poison & items
            Art.DrawDuck(c, xIcon - 12f, y + 16f, 46f, 1f, t, 0f, 1f, false);
            Art.DrawItem(c, xIcon + 28f, y + 18f, 40f, t, 1f);
            TextDraw.Draw(c, Fonts.Bold, "Уточки, самоцветы и ловушки", xText, y - 10f, Theme.TextDark, 0.6f, TextAlign.Left);
            TextDraw.DrawWrapped(c, Fonts.Text, "Напои уточек водой, раскопай спрятанные самоцветы. Не пускай фиолетовый яд в ванную и в уточек: он всё портит! В решётку вода утекает навсегда.", xText, y + 22f, 760f, Theme.TextSoft, 0.5f, TextAlign.Left, 1.12f);
            y += 104f;

            // footer key hints as little pills
            float fy = y + 12f;
            DrawKeyHint(c, cx - 300f, fy, "Esc / P", "пауза");
            DrawKeyHint(c, cx - 100f, fy, "R", "заново");
            DrawKeyHint(c, cx + 60f, fy, "M", "звук");
            DrawKeyHint(c, cx + 230f, fy, "F11", "во весь экран");

            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                Ui.DrawIconButton(c, b.X + b.W * 0.5f, b.Y + b.H * 0.5f, 30f, b.Icon, hov, 0f, t);
            }
        }

        // ------------------------------------------------------------------
        //  Playing
        // ------------------------------------------------------------------

        void RenderPlaying(Canvas c)
        {
            float t = time;
            if (Popup == ResultPopup.Win)
            {
                // victory: the original replaces the level with the results curtain
                RenderWinPopup(c, t);
                return;
            }

            View.Render(c, t, TouchMode, paused);

            // brown tutorial panel with the hint (fades out after a few seconds)
            DrawBottomHint(c, t);

            // HUD buttons (drawn like the original's cyan Pause pill and round Restart button)
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (b.Id == 201)
                {
                    float hov = hoverId == b.Id ? 1f : 0f;
                    DrawPausePill(c, b, hov, t);
                }
                else if (b.Id == 202)
                {
                    float hov = hoverId == b.Id ? 1f : 0f;
                    DrawRestartDisc(c, b, hov, t);
                }
            }

            if (ShowPauseMenu)
            {
                c.FastRectGradient(0, 0, VW, VH, new Rgba(0.02f, 0.06f, 0.09f, 0.68f), new Rgba(0.02f, 0.06f, 0.09f, 0.68f));
                float sc = 0.94f + 0.06f * MathUtil.Smooth(pausedT / 0.18f);
                Ui.DrawPanel(c, VW * 0.5f, 392f, 240f * sc, 240f * sc, 30f);
                TextDraw.Draw(c, Fonts.Title, "Пауза", VW * 0.5f, 192f, Theme.TextDark, 0.66f, TextAlign.Center);
                TextDraw.Draw(c, Fonts.Text, Def().Name, VW * 0.5f, 256f, Theme.TextSoft, 0.52f, TextAlign.Center);
                for (int i = 0; i < buttons.Count; i++)
                {
                    UiButton b = buttons[i];
                    float hov = hoverId == b.Id ? 1f : 0f;
                    Ui.DrawButton(c, b, hov, 0f, t);
                }
                return;
            }

            if (Popup == ResultPopup.Lose) RenderLosePopup(c, t);
        }

        void DrawPausePill(Canvas c, UiButton b, float hov, float t)
        {
            float cx = b.X + b.W * 0.5f, cy = b.Y + b.H * 0.5f;
            float hw = b.W * 0.5f, hh = b.H * 0.5f;
            Rgba top = Ui.Lighten(Theme.BtnCyan, 0.45f + 0.15f * hov);
            Rgba bot = Ui.Lighten(Theme.BtnCyan, 0.05f * hov);
            c.FillRoundedRect(cx, cy + 3f, hw + 1f, hh + 1f, hh, new Rgba(0f, 0f, 0f, 0.35f));
            c.FillRoundedRect(cx, cy, hw + 2.5f, hh + 2.5f, hh + 2.5f, Theme.BtnCyanDark);
            c.FillRoundedRectGradient(cx, cy, hw, hh, hh, top, bot);
            c.FillRoundedRect(cx, cy - hh * 0.42f, hw - 5f, hh * 0.34f, hh * 0.4f, new Rgba(1f, 1f, 1f, 0.25f));
            float sc = b.LabelScale > 0f ? b.LabelScale : 0.4f;
            float ty = cy - Fonts.Bold.LineHeight * sc * 0.5f + 1f;
            TextDraw.Draw(c, Fonts.Bold, b.Label, cx, ty, Theme.TextLight, sc, TextAlign.Center, 0.45f, 1.6f);
        }

        void DrawRestartDisc(Canvas c, UiButton b, float hov, float t)
        {
            float cx = b.X + b.W * 0.5f, cy = b.Y + b.H * 0.5f;
            float r = b.W * 0.5f;
            c.FillCircle(cx, cy + 2.5f, r + 1f, new Rgba(0f, 0f, 0f, 0.35f));
            c.FillCircle(cx, cy, r + 2f, Theme.BtnCyanDark);
            c.FillEllipseGradient(cx, cy, r, r, Ui.Lighten(Theme.BtnCyan, 0.45f + 0.15f * hov), Ui.Lighten(Theme.BtnCyan, 0.05f * hov));
            c.FillCircle(cx, cy - r * 0.30f, r * 0.58f, new Rgba(1f, 1f, 1f, 0.14f));
            Ui.DrawIcon(c, IconId.Restart, cx, cy, r * 1.35f, Theme.TextLight, t);
        }

        void DrawBottomHint(Canvas c, float t)
        {
            if (Sim == null || Sim.State != SimState.Playing || Popup != ResultPopup.None || ShowPauseMenu) return;
            if (View.HintAlpha <= 0.02f || string.IsNullOrEmpty(Def().Hint)) return;
            float a = View.HintAlpha;
            // the brown tutorial panel of the original: orig (9,95)-(134,192) -> field px (13,142)-(201,288)
            float x0 = Theme.FieldX + 13f, y0 = 142f, x1 = Theme.FieldX + 202f, y1 = 288f;
            c.FillRect(x0 + 3f, y0 + 3f, x1 + 3f, y1 + 3f, new Rgba(0f, 0f, 0f, 0.16f * a));
            c.FillRect(x0, y0, x1, y1, Ui.A(new Rgba(0.30f, 0.17f, 0.08f), a));
            c.FillRect(x0 + 3f, y0 + 3f, x1 - 3f, y1 - 3f, Ui.A(Theme.HintPanel, a));
            for (int i = 0; i < 8; i++)
            {
                float yy = y0 + 10f + i * 17f;
                if (i % 2 == 0) c.FillRect(x0 + 5f, yy, x1 - 5f, yy + 6f, new Rgba(0.45f, 0.29f, 0.16f, 0.35f * a));
                else c.FillRect(x0 + 5f, yy, x1 - 5f, yy + 6f, new Rgba(0.30f, 0.18f, 0.09f, 0.25f * a));
            }
            TextDraw.DrawWrapped(c, Fonts.Bold, Def().Hint, x0 + 10f, y0 + 44f, x1 - x0 - 20f, new Rgba(1f, 1f, 1f, a), 0.60f, TextAlign.Center, 1.18f, 0.4f * a);
        }

        LevelDef Def() { return testDef ?? Levels.Get(CurrentLevel); }

        void RenderWinPopup(Canvas c, float t)
        {
            // Victory screen recreated from the original 1-1 results shot: wooden rail with metal rings
            // and a scalloped header, teal shower curtain with the rating and bonus rows, purple/light/teal
            // bands, striped glazed wall below and cyan pill buttons.  Everything lives inside the
            // portrait column (the 480x720 playfield = the original 320x480 screen scaled by 1.5).
            float p = MathUtil.Clamp01(popupT / 0.35f);
            float ease = 1f - (1f - p) * (1f - p);
            int H = VH;
            float X = Theme.FieldX, W = Theme.FieldW, S = 1.5f;
            float a = ease;
            float X1 = X + W;

            // --- wooden rail (orig y 0..7) ---
            c.FillRect(X, 0f, X1, 12f, new Rgba(0.40f, 0.24f, 0.03f));
            for (int i = 0; i < 15; i++)
            {
                float x0 = X + i * 32f;
                c.FillRect(x0 + 1f, 0f, x0 + 31f, 9f, (i & 1) == 0 ? Theme.ResWood : new Rgba(0.74f, 0.47f, 0.16f));
                c.FillRect(x0 + 1f, 0f, x0 + 31f, 3f, new Rgba(1f, 0.84f, 0.55f, 0.45f));
            }
            // --- light valance strip (orig y 7..11) ---
            c.FillRect(X, 10f, X1, 21f, new Rgba(0.74f, 0.81f, 0.88f));
            c.FillRect(X, 10f, X1, 14f, new Rgba(0.90f, 0.95f, 1f));
            c.FillRect(X, 18f, X1, 21f, new Rgba(0.58f, 0.67f, 0.78f));
            // --- scalloped curtain header peeking under the rail (orig y ~12..20) ---
            for (int i = 0; i < 15; i++)
            {
                float x0 = X + 16f + i * 32f;
                c.FillCircle(x0, 21f, 12f, new Rgba(0.72f, 0.52f, 0.12f));
                c.FillCircle(x0, 19f, 10f, new Rgba(0.88f, 0.72f, 0.30f));
                c.FillCircle(x0, 17f, 6f, new Rgba(0.95f, 0.84f, 0.48f, 0.8f));
            }
            // --- teal curtain (orig y 14..146 -> 21..219) ---
            float curTop = 24f, curB = 219f;
            Rgba curA = new Rgba(0.133f, 0.365f, 0.451f);
            Rgba curD = new Rgba(0.070f, 0.271f, 0.353f);
            c.FillRect(X, curTop, X1, curTop + 2f, curA);
            c.FillRectGradient(X, curTop + 2f, X1, curB - 2f, curA, curD);
            // --- curtain folds: period 44.7 orig = 67 virtual, aligned with the rings ---
            float period = 67f;
            float tint = 0.5f + 0.5f * a;
            for (int k = -1; k <= 8; k++)
            {
                float fx = X + 3.75f + k * period;
                c.FillRect(fx - 24f, curTop, fx - 10f, curB, new Rgba(0.08f, 0.29f, 0.37f, 0.35f * tint));
                c.FillRect(fx - 10f, curTop, fx + 2f, curB, new Rgba(0.05f, 0.22f, 0.30f, 0.55f * tint));
                c.FillRect(fx + 2f, curTop, fx + 18f, curB, new Rgba(0.22f, 0.50f, 0.59f, 0.62f * tint));
                c.FillRect(fx + 18f, curTop, fx + 26f, curB, new Rgba(0.08f, 0.29f, 0.37f, 0.30f * tint));
            }
            // --- metallic curtain rings hanging over the rail (8 rings, orig x 2.5 + k*44.7) ---
            for (int k = 0; k < 8; k++)
            {
                float rx = X + 3.75f + k * period + 12f;
                float ry = 19f;
                c.FillEllipse(rx, ry, 13f, 17f, new Rgba(0.08f, 0.15f, 0.28f));
                c.FillEllipse(rx, ry, 10.5f, 14.5f, new Rgba(0.52f, 0.67f, 0.86f));
                c.FillEllipse(rx - 3.5f, ry - 6f, 4.5f, 5.5f, new Rgba(0.90f, 0.96f, 1f, 0.9f));
                c.FillEllipse(rx, ry + 3f, 6f, 9.5f, new Rgba(0.07f, 0.20f, 0.27f));
                c.FillEllipse(rx - 2f, ry + 2.5f, 2.2f, 4.5f, new Rgba(0.55f, 0.72f, 0.88f, 0.55f));
            }

            // --- rating (left block): orig bbox x 42..120, y 46..61 ---
            string rating = Sim != null ? Sim.Rating : "Отлично!";
            TextDraw.Draw(c, Fonts.Bold, rating, X + 81f * S, 43f * S, new Rgba(1f, 1f, 1f, a), 0.66f, TextAlign.Center, 0.5f * a, 2.4f);
            // --- three gold ducks in a row (orig centres 34/84/134, y centre 97) ---
            float[] duckX = { 30f, 80f, 130f };
            for (int i = 0; i < 3; i++)
            {
                bool got = Sim == null || i < Sim.DucksCollected;
                float bob = MathUtil.Sin(t * 2.2f + i * 0.9f) * 2f;
                float dx = X + (duckX[i] + 4f) * S;
                float dy = 96f * S + bob;
                float sz = 62f * (0.92f + 0.08f * MathUtil.Clamp01((popupT - i * 0.18f) / 0.25f));
                if (got) Art.DrawDuck(c, dx, dy, sz, 1f, t, 0f, a, false);
                else Art.DrawDuck(c, dx, dy, sz, 0f, t, 0f, 0.45f * a, false);
            }
            // --- stats (right block): labels orig x 176, values right-aligned at 302 ---
            if (Sim != null)
            {
                float lx = X + 176f * S, vx = X + 303f * S;
                float fs = 0.44f, vs = 0.44f;
                DrawStatRow(c, lx, vx, 43f * S, "Бонус за время", Sim.TimeBonus.ToString(), fs, vs, a, t, 0f);
                DrawStatRow(c, lx, vx, 60f * S, "Бонус за уточек", Sim.DuckBonus.ToString(), fs, vs, a, t, 0.12f);
                DrawStatRow(c, lx, vx, 77f * S, "Бонус за перелив", Sim.OverflowBonus.ToString(), fs, vs, a, t, 0.24f);
                c.FillRect(X + 175f * S, 91f * S, X + 303f * S, 92.3f * S, new Rgba(1f, 1f, 1f, 0.85f * a));
                TextDraw.Draw(c, Fonts.Bold, "Счёт", lx, 95f * S, new Rgba(1f, 1f, 1f, a), 0.78f, TextAlign.Left, 0.5f * a, 2.4f);
                TextDraw.Draw(c, Fonts.Bold, Sim.Score.ToString(), vx, 94f * S, new Rgba(1f, 1f, 1f, a), 0.84f, TextAlign.Right, 0.5f * a, 2.4f);
            }

            // --- purple stripe (orig 146..154), light band (154..161), teal band (161..170) ---
            float b1 = 146f * S, b2 = 154f * S, b3 = 161f * S, b4 = 170f * S;
            c.FillRect(X, b1, X1, b2, new Rgba(0.44f, 0.22f, 0.48f));
            for (int k = -1; k <= 8; k++)
            {
                float fx = X + 3.75f + k * period;
                c.FillRect(fx - 8f, b1, fx + 2f, b2, new Rgba(0.32f, 0.16f, 0.38f, 0.55f));
                c.FillRect(fx + 2f, b1, fx + 16f, b2, new Rgba(0.58f, 0.33f, 0.60f, 0.60f));
            }
            c.FillRect(X, b2, X1, b3, new Rgba(0.86f, 0.89f, 0.85f));
            for (int k = -1; k <= 8; k++)
            {
                float fx = X + 3.75f + k * period;
                c.FillRect(fx - 8f, b2, fx + 2f, b3, new Rgba(0.64f, 0.74f, 0.70f, 0.55f));
                c.FillRect(fx + 2f, b2, fx + 16f, b3, new Rgba(0.95f, 0.97f, 0.94f, 0.55f));
            }
            c.FillRect(X, b3, X1, b4, new Rgba(0.25f, 0.67f, 0.68f));
            for (int k = -1; k <= 8; k++)
            {
                float fx = X + 3.75f + k * period;
                c.FillRect(fx - 8f, b3, fx + 2f, b4, new Rgba(0.19f, 0.54f, 0.53f, 0.55f));
                c.FillRect(fx + 2f, b3, fx + 16f, b4, new Rgba(0.45f, 0.82f, 0.80f, 0.60f));
            }
            // --- glazed wall with soft vertical stripes (orig y 170..480) ---
            c.FillRectGradient(X, b4, X1, H, new Rgba(0.745f, 0.842f, 0.805f), new Rgba(0.690f, 0.800f, 0.775f));
            for (int k = -1; k <= 8; k++)
            {
                float fx = X + 3.75f + k * period + 2f;
                c.FillRect(fx - 18f, b4, fx - 9f, H, new Rgba(0.64f, 0.77f, 0.76f, 0.40f));
                c.FillRect(fx - 9f, b4, fx + 2f, H, new Rgba(0.53f, 0.67f, 0.67f, 0.66f));
                c.FillRect(fx + 2f, b4, fx + 12f, H, new Rgba(0.60f, 0.73f, 0.73f, 0.40f));
                c.FillRect(fx + 26f, b4, fx + 34f, H, new Rgba(0.84f, 0.91f, 0.89f, 0.45f));
            }
            // soft crocodile silhouette shadow in the middle of the wall (as in the original)
            if (a > 0.02f)
            {
                c.FillEllipse(X + W * 0.52f, 420f, 120f, 120f, new Rgba(0.45f, 0.58f, 0.58f, 0.16f * a));
                c.FillEllipse(X + W * 0.28f, 480f, 70f, 48f, new Rgba(0.45f, 0.58f, 0.58f, 0.11f * a));
                c.FillEllipse(X + W * 0.78f, 500f, 64f, 42f, new Rgba(0.45f, 0.58f, 0.58f, 0.11f * a));
            }

            // --- buttons (cyan pills like the original Replay / Next / Levels) ---
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                Ui.DrawButton(c, b, hov, 0f, t, popupT > 0.3f ? 1f : 0.5f);
            }
        }

        void DrawStatRow(Canvas c, float lx, float vx, float y, string label, string value, float ls, float vs, float a, float t, float delay)
        {
            float pop = MathUtil.Clamp01((popupT - 0.35f - delay) / 0.3f);
            if (pop <= 0f) return;
            float e = 1f - (1f - pop) * (1f - pop);
            TextDraw.Draw(c, Fonts.Bold, label, lx, y, new Rgba(1f, 1f, 1f, a * e), ls, TextAlign.Left, 0.45f * a, 1.8f);
            TextDraw.Draw(c, Fonts.Bold, value, vx, y, new Rgba(1f, 1f, 1f, a * e), vs, TextAlign.Right, 0.45f * a, 1.8f);
        }

        public static string FormatTime(float seconds)
        {
            int s = (int)(seconds + 0.01f);
            int m = s / 60; s = s % 60;
            return m + ":" + (s < 10 ? "0" : "") + s;
        }

        void RenderLosePopup(Canvas c, float t)
        {
            float p = MathUtil.Clamp01(popupT / 0.3f);
            float ease = 1f - (1f - p) * (1f - p);
            c.FastRectGradient(0, 0, VW, VH, new Rgba(0.06f, 0.02f, 0.08f, 0.6f * ease), new Rgba(0.06f, 0.02f, 0.08f, 0.6f * ease));
            float cx = VW * 0.5f, cy = 380f;
            float sc = 0.8f + 0.2f * ease;
            Ui.DrawPanel(c, cx, cy, 330f * sc, 200f * sc, 32f, 1f, new Rgba(0.35f, 0.12f, 0.3f));
            c.FillRoundedRect(cx, 200f - (1f - ease) * 30f, 190f, 38f, 24f, new Rgba(0.25f, 0.08f, 0.22f));
            c.FillRoundedRect(cx, 194f - (1f - ease) * 30f, 186f, 34f, 22f, Theme.BtnRed);
            TextDraw.Draw(c, Fonts.Title, "НЕ ВЫШЛО!", cx, 170f - (1f - ease) * 30f, Theme.TextLight, 0.6f, TextAlign.Center, 0.3f, 1.8f);

            Art.DrawSwompi(c, cx - 190f, 330f, 0.42f, 0.12f, t, 0f, 1f, false, t);
            string msg = Sim != null && Sim.LoseReason == LoseReason.PoisonInBath
                ? "Яд попал в ванную! Нужно было отвести его в решётку."
                : "Вода закончилась, а ванная так и не наполнилась. Попробуй другой путь!";
            TextDraw.DrawWrapped(c, Fonts.Bold, msg, cx - 70f, 264f, 360f, Theme.TextDark, 0.5f, TextAlign.Center, 1.18f);
            string tip = Sim != null && Sim.LoseReason == LoseReason.PoisonInBath
                ? "Фиолетовая жижа не должна попасть в ванную."
                : "Вода, ушедшая в решётки, пропадает навсегда.";
            c.FillRoundedRect(cx + 115f, 392f, 195f, 40f, 18f, new Rgba(0.55f, 0.32f, 0.74f, 0.13f));
            TextDraw.Draw(c, Fonts.Bold, "Подсказка", cx + 115f, 360f, new Rgba(0.5f, 0.26f, 0.66f), 0.43f, TextAlign.Center);
            TextDraw.DrawWrapped(c, Fonts.Text, tip, cx + 115f - 175f, 382f, 350f, Theme.TextDark, 0.44f, TextAlign.Center, 1.2f);
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                Ui.DrawButton(c, b, hov, 0f, t, popupT > 0.25f ? 1f : 0.6f);
            }
        }
    }
}

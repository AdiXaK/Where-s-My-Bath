// Top-level game application: screens, input handling and frame composition.
// Engine agnostic: the Unity host just forwards input + time and uploads the canvas.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public enum Screen { Splash = 0, Menu = 1, LevelSelect = 2, Playing = 3, HowTo = 4 }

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
            if (Screen == Screen.Playing)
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
            // sound toggle top right
            AddButton(4, 0, VW - 132f, 30f, 96f, 60f, ButtonStyle.Dark, "", soundOn ? IconId.SoundOn : IconId.SoundOff, true, 0.5f);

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
                else if (clicked == 203) { ShowPauseMenu = false; paused = false; PlaySfx(SfxId.Click); GoToMenu(); }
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
                        int next = CurrentLevel + 1;
                        if (next < Levels.Count) { PlaySfx(SfxId.Click); StartLevel(next); }
                        else { PlaySfx(SfxId.Click); GoToMenu(); OpenLevelSelectAfterMenu(); }
                    }
                    else if (clicked == 302 && popupT > 0.4f) { ShowPauseMenu = false; Popup = ResultPopup.None; RestartCurrent(); }
                    else if (clicked == 303 && popupT > 0.4f) { PlaySfx(SfxId.Click); GoToMenu(); }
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
            AddButton(201, 0, VW - 86f, 30f, 72f, 60f, ButtonStyle.Dark, "", IconId.MenuList, true, 0.5f);
            AddButton(202, 0, VW - 170f, 30f, 72f, 60f, ButtonStyle.Dark, "", IconId.Restart, true, 0.5f);
            //  (HUD button row sits to the right of the field edge; field width leaves 112 px on each side)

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
                float radius = 0.48f;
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
                    Progress.Complete(CurrentLevel, Sim.GetStars(), Sim.Time);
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
            float sx = (vx - Theme.FieldX) / Theme.Tile;
            float sy = (Theme.FieldY + Theme.FieldH - vy) / Theme.Tile;
            return new Vec2(sx, sy);
        }

        public Vec2 WorldToScreen(float wx, float wy)
        {
            int H = Sim != null ? Sim.Height : 13;
            return new Vec2(Theme.FieldX + wx * Theme.Tile, Theme.FieldY + (H - wy) * Theme.Tile);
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
            AddButton(203, 0, cx - 180f, y + 180f, 360f, 72f, ButtonStyle.Blue, "В меню", IconId.Back, true, 0.58f);
            AddButton(204, 0, cx - 180f, y + 268f, 360f, 66f, ButtonStyle.Dark, soundOn ? "Звук: вкл" : "Звук: выкл", soundOn ? IconId.SoundOn : IconId.SoundOff, true, 0.5f);
        }

        void AddPopupButtons()
        {
            float cx = VW * 0.5f;
            if (Popup == ResultPopup.Win)
            {
                bool hasNext = CurrentLevel + 1 < Levels.Count;
                AddButton(302, 0, cx - 312f, 516f, 196f, 74f, ButtonStyle.Yellow, "Заново", IconId.Restart, true, 0.5f);
                AddButton(303, 0, cx - 98f, 516f, 196f, 74f, ButtonStyle.Dark, "В меню", IconId.MenuList, true, 0.48f);
                AddButton(301, 0, cx + 116f, 516f, 196f, 74f, ButtonStyle.Green, hasNext ? "Далее" : "Наверх", hasNext ? IconId.Play : IconId.Check, true, 0.52f);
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
            string a2 = "Приключения крокодильчика Свомпи";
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
            TextDraw.Draw(c, Fonts.Bold, "Приключения крокодильчика Свомпи", cx, 140f, new Rgba(0.72f, 0.93f, 1f), 0.72f, TextAlign.Center, 0.5f, 2f);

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
                    char ch = def.TileAt(x, y);
                    float px = ox + x * cell, py = oy + (H - 1 - y) * cell;
                    Rgba col;
                    switch (ch)
                    {
                        case '#': col = new Rgba(0.23f, 0.33f, 0.43f); break;
                        case ' ': col = new Rgba(0.62f, 0.42f, 0.26f); break;
                        case '.': col = new Rgba(0.1f, 0.17f, 0.21f); break;
                        case 'b': col = new Rgba(0.88f, 0.94f, 0.92f); break;
                        case 'B': col = new Rgba(0.4f, 0.8f, 0.95f); break;
                        case 'S': col = new Rgba(0.3f, 0.72f, 0.98f); break;
                        case 'P': col = new Rgba(0.7f, 0.35f, 0.95f); break;
                        case 'w': col = new Rgba(0.3f, 0.72f, 0.98f); break;
                        case 'p': col = new Rgba(0.7f, 0.35f, 0.95f); break;
                        case 'D': col = new Rgba(0.55f, 0.62f, 0.68f); break;
                        case 'G': col = new Rgba(0.95f, 0.7f, 0.2f); break;
                        case 't': col = new Rgba(0.98f, 0.82f, 0.3f); break;
                        case '/': col = new Rgba(1f, 0.55f, 0.25f); break;
                        case '*': col = new Rgba(1f, 0.86f, 0.25f); break;
                        case 'O': col = new Rgba(0.2f, 0.12f, 0.05f); break;
                        default: col = new Rgba(0.1f, 0.17f, 0.21f); break;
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
            TextDraw.DrawWrapped(c, Fonts.Text, "Свомпи очень любит купаться. Доведи до его ванной нужное количество чистой воды.", xText, y + 22f, 760f, Theme.TextSoft, 0.5f, TextAlign.Left, 1.12f);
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
            View.Render(c, t, TouchMode, paused);

            // hint bar at the bottom (fades out after a few seconds or when solved)
            DrawBottomHint(c, t);

            // HUD buttons on the right
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                if (b.Id == 201 || b.Id == 202)
                {
                    float hov = hoverId == b.Id ? 1f : 0f;
                    Ui.DrawIconButton(c, b.X + b.W * 0.5f, b.Y + b.H * 0.5f, 29f, b.Icon, hov, 0f, t);
                }
            }

            if (ShowPauseMenu)
            {
                c.FastRectGradient(0, 0, VW, VH, new Rgba(0.02f, 0.06f, 0.09f, 0.68f), new Rgba(0.02f, 0.06f, 0.09f, 0.68f));
                float sc = 0.94f + 0.06f * MathUtil.Smooth(pausedT / 0.18f);
                Ui.DrawPanel(c, VW * 0.5f, 392f, 240f * sc, 240f * sc, 30f);
                TextDraw.Draw(c, Fonts.Title, "Пауза", VW * 0.5f, 192f, Theme.TextDark, 0.66f, TextAlign.Center);
                TextDraw.Draw(c, Fonts.Text, Levels.Get(CurrentLevel).Name, VW * 0.5f, 256f, Theme.TextSoft, 0.52f, TextAlign.Center);
                for (int i = 0; i < buttons.Count; i++)
                {
                    UiButton b = buttons[i];
                    float hov = hoverId == b.Id ? 1f : 0f;
                    Ui.DrawButton(c, b, hov, 0f, t);
                }
                return;
            }

            if (Popup == ResultPopup.Win) RenderWinPopup(c, t);
            else if (Popup == ResultPopup.Lose) RenderLosePopup(c, t);
        }

        void DrawBottomHint(Canvas c, float t)
        {
            if (Sim == null || Sim.State != SimState.Playing) return;
            if (View.HintAlpha <= 0.02f || string.IsNullOrEmpty(Def().Hint)) return;
            float a = View.HintAlpha;
            float hw = 430f, hh = 24f;
            float cx = VW * 0.5f, cy = VH + 44f - MathUtil.Smooth(MathUtil.Clamp01((t) / 0.25f)) * 0f; // fixed at bottom
            cy = 710f - 26f;
            c.FillRoundedRect(cx, cy + 2f, hw + 4f, hh + 4f, 22f, new Rgba(0f, 0f, 0f, 0.35f * a));
            c.FillRoundedRect(cx, cy, hw, hh, 20f, new Rgba(0.06f, 0.12f, 0.16f, 0.86f * a));
            Ui.DrawIcon(c, IconId.Droplet, cx - hw + 28f, cy, 22f, Ui.A(Theme.WaterTop, a), t);
            TextDraw.Draw(c, Fonts.Text, Def().Hint, cx + 10f, cy - 15f, new Rgba(1f, 1f, 1f, 0.95f * a), 0.44f, TextAlign.Center);
        }

        LevelDef Def() { return Levels.Get(CurrentLevel); }

        void RenderWinPopup(Canvas c, float t)
        {
            float p = MathUtil.Clamp01(popupT / 0.32f);
            float ease = 1f - (1f - p) * (1f - p);
            c.FastRectGradient(0, 0, VW, VH, new Rgba(0.02f, 0.06f, 0.09f, 0.55f * ease), new Rgba(0.02f, 0.06f, 0.09f, 0.55f * ease));
            float cx = VW * 0.5f, cy = 386f;
            float sc = 0.8f + 0.2f * ease;
            Ui.DrawPanel(c, cx, cy, 330f * sc, 218f * sc, 32f);
            // ribbon
            c.FillRoundedRect(cx, 180f - (1f - ease) * 30f, 218f, 34f, 22f, new Rgba(0.13f, 0.22f, 0.28f));
            c.FillRoundedRect(cx, 174f - (1f - ease) * 30f, 214f, 30f, 20f, Theme.BtnGreen);
            TextDraw.Draw(c, Fonts.Title, "УРОВЕНЬ ПРОЙДЕН!", cx + 1f, 152f - (1f - ease) * 30f, Theme.TextLight, 0.52f, TextAlign.Center, 0.3f, 1.7f);

            // Swompi happy on the left inside the popup
            Art.DrawSwompi(c, cx - 200f, 318f, 0.4f, 1f, t, 1f, 0f, true, t);
            // stars in a row
            int stars = Sim != null ? Sim.GetStars() : 1;
            for (int i = 0; i < 3; i++)
            {
                float sr = i == 1 ? 46f : 38f;
                float sy = i == 1 ? 286f : 300f;
                float pop = MathUtil.Clamp01((View.WinTimer - (0.55f + i * 0.38f)) / 0.3f);
                Ui.DrawStar(c, cx + 70f + (i - 1) * 104f, sy, sr, i < View.StarsShown || (WinTimerDone() && i < stars), t, i < stars ? MathUtil.Max(pop, 0.001f) : 1f, 1f);
            }
            // stats
            if (Sim != null)
            {
                string l1 = "Время: " + FormatTime(Sim.Time);
                TextDraw.Draw(c, Fonts.Bold, l1, cx + 70f, 352f, Theme.TextDark, 0.54f, TextAlign.Center);
                string l2 = "Вода: " + (int)MathUtil.Min(Sim.CollectedWater, Sim.CollectedWater) + " / " + (int)Sim.NeedWater;
                if (Sim.DucksTotal > 0) l2 += "    Уточки: " + Sim.DucksCollected + "/" + Sim.DucksTotal;
                if (Sim.ItemsTotal > 0) l2 += "    Самоцветы: " + Sim.ItemsCollected + "/" + Sim.ItemsTotal;
                TextDraw.Draw(c, Fonts.Text, l2, cx + 70f, 388f, Theme.TextSoft, 0.46f, TextAlign.Center);
                if (Sim.WastedWater > 1.5f)
                {
                    TextDraw.Draw(c, Fonts.Text, "Утекло в решётки: " + (int)Sim.WastedWater + " капель", cx + 70f, 424f, new Rgba(0.6f, 0.35f, 0.2f), 0.42f, TextAlign.Center);
                }
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                UiButton b = buttons[i];
                float hov = hoverId == b.Id ? 1f : 0f;
                Ui.DrawButton(c, b, hov, 0f, t, popupT > 0.3f ? 1f : 0.5f);
            }
        }

        bool WinTimerDone() { return View.WinTimer > 1.75f; }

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
                ? "Яд попал в ванную Свомпи! Нужно было отвести его в решётку."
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

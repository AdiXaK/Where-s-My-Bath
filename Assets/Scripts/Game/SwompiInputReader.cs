// SwompiInputReader.cs - reads mouse / touch / keyboard (New Input System, with a
// legacy Input Manager fallback) and fills the Swompi.Core.AppInput structure once per
// frame.  Positions are converted to the 1280x720 virtual canvas by SwompiScreen.
using UnityEngine;
using Swompi.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Swompi.Game
{
    [DisallowMultipleComponent]
    public sealed class SwompiInputReader : MonoBehaviour
    {
        [Tooltip("The screen used to convert pointer positions.  Found on the host when empty.")]
        [SerializeField] SwompiScreen screen;
        [Tooltip("F11 toggles borderless fullscreen.")]
        [SerializeField] bool allowFullscreenToggle = true;
        [SerializeField] int windowWidth = 1280;
        [SerializeField] int windowHeight = 720;

        public SwompiScreen Screen { get { return screen; } set { screen = value; } }

        /// <summary>Clears and refills `input` for this frame.</summary>
        public void Read(AppInput input)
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
                if (allowFullscreenToggle && kb.f11Key.wasPressedThisFrame) ToggleFullscreen();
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
            if (allowFullscreenToggle && Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();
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
            if (hasPointer && screen != null)
            {
                Vector2 v = screen.ScreenToVirtual(sx, sy);
                input.MouseX = v.x;
                input.MouseY = v.y;
            }
            input.Pressed = pressed;
            input.Held = held;
            input.Released = released;
        }

        /// <summary>F11: switches between the default window and borderless fullscreen.</summary>
        void ToggleFullscreen()
        {
            if (UnityEngine.Screen.fullScreen)
            {
                UnityEngine.Screen.SetResolution(windowWidth, windowHeight, FullScreenMode.Windowed);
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
    }
}

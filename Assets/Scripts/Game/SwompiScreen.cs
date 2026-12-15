// SwompiScreen.cs - the presentation surface of the game: uploads the Swompi.Core
// pixel canvas to a Texture2D and shows it on a letterboxed RawImage, and converts
// screen-space pointer positions to the 1280x720 virtual canvas used by the core.
//
// The prefab (Assets/Prefabs/SwompiHost.prefab) already contains the Canvas /
// Backdrop / Game Screen hierarchy and wires those references in the Inspector.
// If the references are missing (e.g. a bare component was added at runtime) the
// hierarchy is built in code instead.
using UnityEngine;
using UnityEngine.UI;
using Swompi.Core;
using UnityCanvas = UnityEngine.Canvas;

namespace Swompi.Game
{
    [DisallowMultipleComponent]
    public sealed class SwompiScreen : MonoBehaviour
    {
        public const int VirtualWidth = 1280;
        public const int VirtualHeight = 720;

        [Header("Scene references (filled by the prefab)")]
        [Tooltip("The Canvas that roots the whole game UI.  Created at runtime when empty.")]
        [SerializeField] UnityCanvas rootCanvas;
        [Tooltip("The RawImage that displays the 1280x720 game picture.  Created at runtime when empty.")]
        [SerializeField] RawImage gameScreen;
        [Tooltip("Optional full-screen dark backdrop behind the picture.")]
        [SerializeField] RawImage backdrop;
        [SerializeField] Color backdropColor = new Color(0.035f, 0.09f, 0.12f, 1f);

        Texture2D screenTex;
        RectTransform imageRect;
        byte[] rowBuffer;
        bool built;

        public RawImage ScreenImage { get { return gameScreen; } }
        public Texture2D ScreenTexture { get { return screenTex; } }

        /// <summary>Builds the fallback UI and the offscreen texture.  Safe to call twice.</summary>
        public void EnsureReady()
        {
            if (built) return;
            built = true;

            screenTex = new Texture2D(VirtualWidth, VirtualHeight, TextureFormat.RGBA32, false);
            screenTex.filterMode = FilterMode.Bilinear;
            screenTex.wrapMode = TextureWrapMode.Clamp;
            screenTex.name = "Swompi Screen";
            rowBuffer = new byte[VirtualWidth * VirtualHeight * 4];

            if (gameScreen == null) BuildRuntimeUi();

            if (backdrop != null) backdrop.color = backdropColor;
            gameScreen.texture = screenTex;
            gameScreen.color = Color.white;
            gameScreen.raycastTarget = false;
            imageRect = gameScreen.rectTransform;
        }

        void BuildRuntimeUi()
        {
            UnityCanvas canvas = rootCanvas;
            if (canvas == null)
            {
                var canvasGo = new GameObject("Swompi Canvas", typeof(UnityCanvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(transform, false);
                canvas = canvasGo.GetComponent<UnityCanvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(VirtualWidth, VirtualHeight);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                rootCanvas = canvas;
            }

            // Full-screen dark backdrop so unused areas are never transparent.
            var bgGo = new GameObject("Backdrop", typeof(RawImage));
            bgGo.transform.SetParent(canvas.transform, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            backdrop = bgGo.GetComponent<RawImage>();
            backdrop.raycastTarget = false;

            // Letterboxed 16:9 game image.
            var imgGo = new GameObject("Game Screen", typeof(RawImage), typeof(AspectRatioFitter));
            imgGo.transform.SetParent(canvas.transform, false);
            var rect = imgGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            gameScreen = imgGo.GetComponent<RawImage>();
            var fitter = imgGo.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)VirtualWidth / VirtualHeight;
        }

        /// <summary>Uploads the core canvas into the on-screen texture.</summary>
        public void Present(Swompi.Core.Canvas canvas)
        {
            if (!built) EnsureReady();
            if (canvas == null || screenTex == null) return;
            canvas.CopyRowsFlipped(rowBuffer);
            screenTex.LoadRawTextureData(rowBuffer);
            screenTex.Apply(false, false);
        }

        /// <summary>Converts screen pixels (bottom-left origin) to the 1280x720 virtual canvas.</summary>
        public Vector2 ScreenToVirtual(float screenX, float screenY)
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

        public void SetBackdrop(Color color)
        {
            backdropColor = color;
            if (backdrop != null) backdrop.color = color;
        }

        void OnDestroy()
        {
            if (screenTex != null) Destroy(screenTex);
        }
    }
}

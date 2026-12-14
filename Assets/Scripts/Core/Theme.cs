// Colour palette and layout constants shared by the renderer.
using System;

namespace Swompi.Core
{
    public static class Theme
    {
        // Virtual screen (16:9). Everything is laid out in these units and
        // scaled to the real window with letterboxing.
        public const int VW = 1280;
        public const int VH = 720;
        public const int Tile = 48;
        public const int FieldX = 112;
        public const int FieldY = 64;
        public const int FieldW = 1056; // 22 tiles
        public const int FieldH = 624;  // 13 tiles

        // Background
        public static readonly Rgba BgTop = new Rgba(0.075f, 0.22f, 0.27f);
        public static readonly Rgba BgBottom = new Rgba(0.035f, 0.09f, 0.115f);
        public static readonly Rgba FieldBorder = new Rgba(0.03f, 0.07f, 0.09f);
        public static readonly Rgba Bubble = new Rgba(0.45f, 0.85f, 0.95f, 0.07f);

        // Walls & dirt
        public static readonly Rgba Brick = new Rgba(0.17f, 0.24f, 0.32f);
        public static readonly Rgba BrickDark = new Rgba(0.09f, 0.135f, 0.19f);
        public static readonly Rgba BrickLight = new Rgba(0.27f, 0.37f, 0.47f);
        public static readonly Rgba Dirt1 = new Rgba(0.62f, 0.42f, 0.26f);
        public static readonly Rgba DirtDark = new Rgba(0.45f, 0.29f, 0.175f);
        public static readonly Rgba DirtLight = new Rgba(0.74f, 0.53f, 0.34f);
        public static readonly Rgba Cave1 = new Rgba(0.105f, 0.165f, 0.2f);
        public static readonly Rgba Cave2 = new Rgba(0.075f, 0.12f, 0.15f);
        public static readonly Rgba Shadow = new Rgba(0f, 0f, 0f, 0.38f);

        // Liquids
        public static readonly Rgba WaterTop = new Rgba(0.56f, 0.9f, 1.0f);
        public static readonly Rgba WaterBottom = new Rgba(0.11f, 0.56f, 0.9f);
        public static readonly Rgba WaterGlow = new Rgba(0.8f, 0.97f, 1.0f, 0.85f);
        public static readonly Rgba PoisonTop = new Rgba(0.8f, 0.45f, 1.0f);
        public static readonly Rgba PoisonBottom = new Rgba(0.42f, 0.12f, 0.7f);
        public static readonly Rgba PoisonBubble = new Rgba(0.95f, 0.8f, 1.0f, 0.75f);

        // Bathroom
        public static readonly Rgba RoomTile = new Rgba(0.9f, 0.95f, 0.93f);
        public static readonly Rgba RoomGrout = new Rgba(0.78f, 0.86f, 0.85f);
        public static readonly Rgba RoomFloor = new Rgba(0.55f, 0.78f, 0.82f);
        public static readonly Rgba Tub = new Rgba(0.98f, 0.98f, 1.0f);
        public static readonly Rgba TubShade = new Rgba(0.74f, 0.84f, 0.93f);
        public static readonly Rgba Metal = new Rgba(0.55f, 0.65f, 0.75f);
        public static readonly Rgba MetalDark = new Rgba(0.22f, 0.29f, 0.36f);
        public static readonly Rgba MetalLight = new Rgba(0.78f, 0.86f, 0.93f);

        // Characters
        public static readonly Rgba CrocBase = new Rgba(0.36f, 0.76f, 0.36f);
        public static readonly Rgba CrocDark = new Rgba(0.24f, 0.58f, 0.28f);
        public static readonly Rgba CrocBelly = new Rgba(0.76f, 0.92f, 0.6f);
        public static readonly Rgba CrocOutline = new Rgba(0.08f, 0.27f, 0.15f);
        public static readonly Rgba CrocPink = new Rgba(1.0f, 0.6f, 0.65f);
        public static readonly Rgba DuckYellow = new Rgba(1.0f, 0.84f, 0.22f);
        public static readonly Rgba DuckDark = new Rgba(0.84f, 0.6f, 0.08f);
        public static readonly Rgba DuckOutline = new Rgba(0.44f, 0.3f, 0.03f);
        public static readonly Rgba Beak = new Rgba(1.0f, 0.55f, 0.16f);
        public static readonly Rgba BeakDark = new Rgba(0.75f, 0.34f, 0.06f);

        // UI
        public static readonly Rgba Panel = new Rgba(0.985f, 0.965f, 0.91f);
        public static readonly Rgba PanelShade = new Rgba(0.9f, 0.87f, 0.79f);
        public static readonly Rgba PanelBorder = new Rgba(0.13f, 0.22f, 0.28f);
        public static readonly Rgba PanelShadow = new Rgba(0f, 0f, 0f, 0.35f);
        public static readonly Rgba TextDark = new Rgba(0.13f, 0.21f, 0.27f);
        public static readonly Rgba TextSoft = new Rgba(0.38f, 0.46f, 0.52f);
        public static readonly Rgba TextLight = new Rgba(1f, 1f, 1f);
        public static readonly Rgba BtnGreen = new Rgba(0.33f, 0.76f, 0.38f);
        public static readonly Rgba BtnGreenDark = new Rgba(0.19f, 0.56f, 0.27f);
        public static readonly Rgba BtnBlue = new Rgba(0.3f, 0.62f, 0.86f);
        public static readonly Rgba BtnBlueDark = new Rgba(0.16f, 0.44f, 0.68f);
        public static readonly Rgba BtnRed = new Rgba(0.92f, 0.4f, 0.36f);
        public static readonly Rgba BtnRedDark = new Rgba(0.72f, 0.22f, 0.2f);
        public static readonly Rgba BtnYellow = new Rgba(0.98f, 0.78f, 0.24f);
        public static readonly Rgba BtnYellowDark = new Rgba(0.82f, 0.56f, 0.08f);
        public static readonly Rgba BtnGrey = new Rgba(0.62f, 0.7f, 0.76f);
        public static readonly Rgba BtnGreyDark = new Rgba(0.42f, 0.5f, 0.57f);
        public static readonly Rgba BtnOutline = new Rgba(0.1f, 0.2f, 0.26f);
        public static readonly Rgba StarGold = new Rgba(1.0f, 0.82f, 0.22f);
        public static readonly Rgba StarGoldDark = new Rgba(0.74f, 0.5f, 0.05f);
        public static readonly Rgba StarEmpty = new Rgba(0.22f, 0.3f, 0.36f);
        public static readonly Rgba Overlay = new Rgba(0.02f, 0.06f, 0.09f, 0.68f);
        public static readonly Rgba Amber = new Rgba(0.98f, 0.72f, 0.14f);
        public static readonly Rgba AmberDark = new Rgba(0.78f, 0.48f, 0.05f);
        public static readonly Rgba AmberLight = new Rgba(1.0f, 0.88f, 0.5f);
        public static readonly Rgba LockGrey = new Rgba(0.55f, 0.62f, 0.68f);
    }

    public enum ButtonStyle { Green = 0, Blue = 1, Red = 2, Yellow = 3, Grey = 4, Dark = 5 }
}

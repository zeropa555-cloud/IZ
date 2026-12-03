// ============================================================================
// İZ · IZPalette.cs
// Mekanik: Ortak renk paleti.
// Neden:   Arayüz ve dünya aynı renk dilini kullansın diye tek kaynak.
// ============================================================================

using UnityEngine;

namespace IZ
{
    /// <summary>İZ arayüz renkleri. BLIND STEP'in turkuaz/amber paletinin devamı.</summary>
    public static class IZPalette
    {
        public static readonly Color Teal = new Color(0.24f, 0.83f, 0.75f, 1f);
        public static readonly Color TealDim = new Color(0.16f, 0.48f, 0.47f, 1f);
        public static readonly Color Amber = new Color(1f, 0.68f, 0.32f, 1f);
        public static readonly Color Red = new Color(1f, 0.32f, 0.28f, 1f);
        public static readonly Color TextLight = new Color(0.91f, 0.95f, 0.93f, 1f);
        public static readonly Color TextBody = new Color(0.78f, 0.85f, 0.86f, 1f);
        public static readonly Color TextDim = new Color(0.55f, 0.64f, 0.67f, 1f);
        public static readonly Color PanelFill = new Color(0.025f, 0.065f, 0.085f, 0.96f);
        public static readonly Color ButtonFill = new Color(0.035f, 0.10f, 0.13f, 0.92f);
        public static readonly Color Background = new Color(0.012f, 0.022f, 0.03f, 1f);
    }
}

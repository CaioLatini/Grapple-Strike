using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Per-map color grade (<see cref="ToonPost"/>): a gentle saturation/contrast lift, a light vignette, bloom on
    /// very bright things only, and a faint tint toward the map's fog color. Each map derives its own from its
    /// atmosphere (<see cref="FromScene"/>); the menu uses the defaults.
    /// </summary>
    public static class ToonEnv
    {
        public static float Saturation = 1.06f, Contrast = 1.05f, Vignette = 0.25f;
        public static Color Tint = Color.white, Lift = Color.black;
        public static float BloomThreshold = 1.2f, BloomIntensity = 0.3f;

        /// <summary>A map's grade from its atmosphere: the picture leans a little toward the fog and ambient hues.</summary>
        public static void FromScene(Color fog, Color ambSky, Color sun)
        {
            Color.RGBToHSV(fog, out float fh, out _, out _);
            Color.RGBToHSV(ambSky, out float ah, out _, out _);
            Tint = Color.Lerp(Color.white, Color.HSVToRGB(fh, 0.3f, 1f), 0.05f);
            Lift = Color.HSVToRGB(ah, 0.5f, 0.008f);
        }

        /// <summary>Back to the menu's grade.</summary>
        public static void Defaults()
        {
            Tint = Color.white;
            Lift = Color.black;
        }
    }
}

using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Logo import settings, .exe icon and Unity splash. The PNGs come from Tools/make-logo.ps1; to use another logo
    /// just replace them (same names): the right import settings are applied automatically.
    /// </summary>
    public class Branding : AssetPostprocessor
    {
        const string IconPath = "Assets/Branding/icon.png";

        void OnPreprocessTexture()
        {
            bool ui = assetPath.StartsWith("Assets/Resources/Branding/");
            if (!ui && assetPath != IconPath) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            // drawn much smaller than the file: mipmaps keep the edges smooth
            ti.mipmapEnabled = ui;
            ti.filterMode = ui ? FilterMode.Trilinear : FilterMode.Bilinear;
        }

        /// <summary>Called before every build.</summary>
        public static void Apply()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) Debug.LogError("[GrappleStrike] " + IconPath + " not found: run Tools/make-logo.ps1");
            else
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
                var icons = new Texture2D[sizes.Length];
                for (int i = 0; i < icons.Length; i++) icons[i] = icon;
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
            }

            // Unity logo first, on the same dark color the opening starts with.
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.035f, 0.04f, 0.055f);
            AssetDatabase.SaveAssets();
        }
    }
}

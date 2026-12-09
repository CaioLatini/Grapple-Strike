using System.IO;
using UnityEditor;
using UnityEngine;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Map pictures for the lobby and Sozinho grids: the scene builders render the open map from its overview
    /// camera into Assets/Resources/MapThumbs/&lt;scene&gt;.png (loaded at runtime by GameUI.MapThumb).
    /// </summary>
    public static class MapThumbs
    {
        public const string Dir = "Assets/Resources/MapThumbs";
        const int Width = 640, Height = 360;

        /// <summary>Renders the current scene through <paramref name="cam"/> from the given pose (the camera is put back after).</summary>
        public static void Render(Camera cam, string scene, Vector3 pos, Vector3 look)
        {
            if (cam == null) return;
            Directory.CreateDirectory(Dir);
            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            float oldAspect = cam.aspect;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.aspect = Width / (float)Height;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                string path = Dir + "/" + scene + ".png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.mipmapEnabled = false;
                    ti.sRGBTexture = true;
                    ti.maxTextureSize = 1024;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                Debug.Log("[GrappleStrike] Map picture: " + path);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[GrappleStrike] Map picture skipped for " + scene + ": " + e.Message);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                cam.aspect = oldAspect;
                cam.ResetAspect();
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
            }
        }
    }
}

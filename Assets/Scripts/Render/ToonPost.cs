using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Screen effects on one camera: bloom, color grade and vignette (values in <see cref="ToonEnv"/>). In the
    /// first-person rig the weapon camera (drawn last, on top) grades the whole picture; the world camera only grades
    /// when the weapon camera is off.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ToonPost : MonoBehaviour
    {
        public bool grade = true;
        /// <summary>World camera of the first-person rig: while this (weapon) camera is on, it grades the picture instead.</summary>
        public Camera deferGradeTo;

        static Material mat;
        Camera cam;

        static readonly int IdBloomTex = Shader.PropertyToID("_BloomTex"), IdThreshold = Shader.PropertyToID("_BloomThreshold"),
            IdBloom = Shader.PropertyToID("_BloomIntensity"), IdSat = Shader.PropertyToID("_Saturation"),
            IdContrast = Shader.PropertyToID("_Contrast"), IdVignette = Shader.PropertyToID("_Vignette"),
            IdTint = Shader.PropertyToID("_Tint"), IdLift = Shader.PropertyToID("_Lift");

        const int PassPrefilter = 0, PassDown = 1, PassUp = 2, PassGrade = 3;
        const int BloomLevels = 4;
        readonly RenderTexture[] chain = new RenderTexture[BloomLevels];

        /// <summary>Adds (or reconfigures) the effects on a camera.</summary>
        public static ToonPost Attach(Camera c, bool grade)
        {
            if (c == null) return null;
            var p = c.GetComponent<ToonPost>();
            if (p == null) p = c.gameObject.AddComponent<ToonPost>();
            p.grade = grade;
            p.cam = c;
            return p;
        }

        static Material Mat
        {
            get
            {
                if (mat == null)
                {
                    var sh = Shader.Find("Hidden/GrappleStrike/ToonPost");
                    if (sh != null && sh.isSupported) mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                }
                return mat;
            }
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            var m = Mat;
            if (cam == null) cam = GetComponent<Camera>();
            if (m == null || !grade || (deferGradeTo != null && deferGradeTo.isActiveAndEnabled)) { Graphics.Blit(src, dst); return; }

            bool bloom = GameSettings.Graphics >= 1 && ToonEnv.BloomIntensity > 0f;
            RenderTexture bloomTex = null;
            if (bloom)
            {
                m.SetFloat(IdThreshold, ToonEnv.BloomThreshold);
                int w = Mathf.Max(1, src.width / 2), h = Mathf.Max(1, src.height / 2);
                var fmt = src.format;
                int levels = 0;
                for (int i = 0; i < BloomLevels; i++)
                {
                    if (w < 8 || h < 8) break;
                    chain[i] = RenderTexture.GetTemporary(w, h, 0, fmt);
                    Graphics.Blit(i == 0 ? src : chain[i - 1], chain[i], m, i == 0 ? PassPrefilter : PassDown);
                    levels++;
                    w /= 2; h /= 2;
                }
                for (int i = levels - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], m, PassUp); // additive
                bloomTex = levels > 0 ? chain[0] : null;
                m.SetFloat(IdBloom, ToonEnv.BloomIntensity);
            }
            m.SetTexture(IdBloomTex, bloomTex != null ? (Texture)bloomTex : Texture2D.blackTexture);
            if (bloomTex == null) m.SetFloat(IdBloom, 0f);
            m.SetFloat(IdSat, ToonEnv.Saturation);
            m.SetFloat(IdContrast, ToonEnv.Contrast);
            m.SetFloat(IdVignette, cam != null && cam.targetTexture != null ? 0f : ToonEnv.Vignette);
            m.SetColor(IdTint, ToonEnv.Tint);
            m.SetColor(IdLift, ToonEnv.Lift);
            Graphics.Blit(src, dst, m, PassGrade);

            for (int i = 0; i < BloomLevels; i++)
                if (chain[i] != null) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
        }
    }
}

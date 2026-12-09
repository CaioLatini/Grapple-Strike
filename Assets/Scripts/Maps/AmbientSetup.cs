using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// Applies trilight ambient at load time by writing the ambient SH probe directly, so lighting is correct
    /// even when the scene's environment lighting was never baked.
    /// </summary>
    public class AmbientSetup : MonoBehaviour
    {
        public Color sky = Color.gray, equator = Color.gray, ground = Color.black;

        void Awake() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color s = linear ? sky.linear : sky, e = linear ? equator.linear : equator, g = linear ? ground.linear : ground;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(e);
            sh.AddDirectionalLight(Vector3.up, s - e, 1f);
            sh.AddDirectionalLight(Vector3.down, g - e, 1f);
            RenderSettings.ambientProbe = sh;
        }
    }
}

using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Per-map settings placed in each map scene by the editor bootstrap.</summary>
    public class MapRuntime : MonoBehaviour
    {
        public static MapRuntime Instance;
        public string mapName;
        public float killY = -10f;
        public bool solidSky;
        public Color skyColor = Color.black;

        /// <summary>A sea around the map (Porto): below waterLevel the view turns into murky water.</summary>
        public bool hasWater;
        public float waterLevel;
        public Color underwaterColor = new Color(0.04f, 0.15f, 0.19f);
        /// <summary>Fog density under water: about 20 m of sight.</summary>
        public const float UnderwaterFog = 0.11f;

        /// <summary>The scene's sky and fog, kept here too so the lobby preview (an additive scene, whose own render
        /// settings Unity ignores) can show them.</summary>
        public bool hasEnv;
        public Material skybox;
        public bool fogOn;
        public Color fogColor;
        public float fogDensity;
        /// <summary>Atmosphere colors the color grade is derived from (ToonEnv.FromScene).</summary>
        public Color ambSky = new Color(0.5f, 0.5f, 0.6f), sunColor = Color.white;

        Color airFog;
        float airDensity;

        /// <summary>Whether the camera that rendered last was under the water (tests).</summary>
        public static bool CameraUnderwater { get; private set; }

        void Awake()
        {
            Instance = this;
            airFog = hasEnv ? fogColor : RenderSettings.fogColor;
            airDensity = hasEnv ? fogDensity : RenderSettings.fogDensity;
            if (hasWater) Camera.onPreCull += BeforeRender;
            // the lobby preview is an additive scene: there ApplyEnvironment sets the palette instead
            if (gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) ApplyPalette();
        }

        void ApplyPalette() => ToonEnv.FromScene(hasEnv ? fogColor : RenderSettings.fogColor, ambSky, sunColor);

        /// <summary>Lobby preview: puts this map's sky and fog on screen.</summary>
        public void ApplyEnvironment()
        {
            if (!hasEnv) return;
            RenderSettings.skybox = solidSky ? null : skybox;
            RenderSettings.fog = fogOn;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            ApplyPalette();
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforeRender;
            // only the real map owns the render settings (a lobby preview going away must not touch the menu's)
            if (gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) ToonEnv.Defaults();
            if (hasWater && gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            {
                RenderSettings.fogColor = airFog;
                RenderSettings.fogDensity = airDensity;
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>Per camera, just before it renders: murky water fog and background below the surface, the map's sky above.</summary>
        void BeforeRender(Camera cam)
        {
            if (cam == null || cam.clearFlags == CameraClearFlags.Depth || cam.clearFlags == CameraClearFlags.Nothing)
                return; // viewmodel camera: it draws on top of the main one and keeps its fog
            bool under = cam.transform.position.y < waterLevel;
            CameraUnderwater = under;
            RenderSettings.fogColor = under ? underwaterColor : airFog;
            RenderSettings.fogDensity = under ? UnderwaterFog : airDensity;
            if (under) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = underwaterColor; }
            else if (solidSky) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = skyColor; }
            else cam.clearFlags = CameraClearFlags.Skybox;
        }
    }
}

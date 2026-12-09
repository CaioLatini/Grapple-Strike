using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Creates the "Lapso Temporal" prototype scene: materials, black hole sky, lights and the island generator.
    /// Menu: GrappleStrike > Rebuild Lapso Temporal (only this map). It also runs inside Rebuild Everything.
    /// </summary>
    public static class LapsoSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Map_Lapso.unity";
        const string ResDir = "Assets/Resources/Lapso";

        [MenuItem("GrappleStrike/Rebuild Lapso Temporal")]
        public static void Build()
        {
            Directory.CreateDirectory(ResDir);
            AssetDatabase.Refresh();
            var surface = Mat(ResDir + "/lapso_surface.mat", "GrappleStrike/LapsoSurface");
            var sky = Mat(ResDir + "/lapso_sky.mat", "GrappleStrike/BlackHoleSky");
            sky.SetVector("_BHDir", LapsoTemporalMap.BlackHoleDir);
            EditorUtility.SetDirty(surface);
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("LapsoTemporal").AddComponent<LapsoTemporalMap>(); // generates the islands (not saved in the scene)
            var runtime = new GameObject("MapRuntime").AddComponent<MapRuntime>();
            runtime.mapName = "Lapso Temporal";
            runtime.killY = -1000000f; // the limit here is the distance to the islands (PhysicsRules.DriftDeath)

            Vector3 bh = LapsoTemporalMap.BlackHoleDir;
            // the black hole sits on the horizon, so its light is level: it grazes the faces of every level alike
            var sun = Light("Luz do buraco negro", Quaternion.LookRotation(new Vector3(-bh.x, 0f, -bh.z)), new Color(1f, 0.78f, 0.56f), 1.3f, true);
            Light("Luz de cima", Quaternion.Euler(65f, 200f, 0f), new Color(0.58f, 0.46f, 0.95f), 0.45f, false);
            Light("Luz de baixo", Quaternion.Euler(-65f, 20f, 0f), new Color(0.3f, 0.75f, 0.85f), 0.45f, false);
            RenderSettings.sun = sun;

            RenderSettings.skybox = sky;
            RenderSettings.fog = false;
            runtime.hasEnv = true; // for the lobby preview
            runtime.skybox = sky;
            runtime.fogOn = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            var amb = new GameObject("Ambient").AddComponent<AmbientSetup>();
            amb.sky = new Color(0.36f, 0.28f, 0.5f);
            amb.equator = new Color(0.2f, 0.18f, 0.3f);
            amb.ground = new Color(0.2f, 0.28f, 0.34f); // faces looking down (n1, n0 underside) are lit by this
            amb.Apply();

            // overview camera (orbits slowly; the spectator mode takes it over)
            var camGo = new GameObject("OverviewCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50000f;
            cam.cullingMask = ~(1 << Layers.Viewmodel);
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<MenuCamera>();
            orbit.center = Vector3.zero;
            orbit.radius = 600f;
            orbit.height = 110f;
            orbit.speed = 3f;
            Vector3 start = -bh * 640f + Vector3.up * 110f;
            camGo.transform.position = start;
            camGo.transform.LookAt(Vector3.zero);

            var ls = new LightingSettings { bakedGI = false, realtimeGI = false };
            string lsPath = "Assets/Generated/Lighting_Map_Lapso.lighting";
            Directory.CreateDirectory("Assets/Generated");
            AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;
            EditorSceneManager.SaveScene(scene, ScenePath);
            try
            {
                Lightmapping.Bake(); // reflections from the black hole sky
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GrappleStrike] Environment bake skipped for Map_Lapso: " + e.Message);
            }
            MapThumbs.Render(cam, "Map_Lapso", -bh * 330f + Vector3.up * 70f, Vector3.up * 10f); // closer than the orbit: the islands fill the picture

            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == ScenePath))
            {
                list.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            var map = UnityEngine.Object.FindAnyObjectByType<LapsoTemporalMap>();
            Debug.Log("[GrappleStrike] Lapso Temporal: " + (map != null ? map.IslandCount + " islands, " + map.TriangleCount + " triangles" : "map missing"));
        }

        /// <summary>Batch: only this map, then the Windows player.</summary>
        public static void BatchBuildWithPlayer()
        {
            try
            {
                ProjectBootstrap.UpdateSettingsAndPrefabs();
                Build();
                ProjectBootstrap.BuildPlayer();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static Material Mat(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception("Shader not found: " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            return m;
        }

        static Light Light(string name, Quaternion rot, Color c, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (!shadows) l.renderMode = LightRenderMode.ForceVertex; // fill light: no extra drawing pass per object
            l.shadowStrength = 0.75f;
            return l;
        }
    }
}

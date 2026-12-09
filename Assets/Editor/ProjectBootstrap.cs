using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Generates everything that is not code: layers, project settings, materials, prefabs, scenes and build list.
    /// Menu: GrappleStrike > Rebuild Everything. Batch: -executeMethod GrappleStrike.EditorTools.ProjectBootstrap.BatchRebuild
    /// </summary>
    public static class ProjectBootstrap
    {
        const string GenDir = "Assets/Generated";
        const string MatDir = GenDir + "/Materials";
        const string PrefabDir = GenDir + "/Prefabs";
        const string SceneDir = "Assets/Scenes";

        [MenuItem("GrappleStrike/Rebuild Everything")]
        public static void RebuildEverything()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(GenDir + "/Textures");
            Directory.CreateDirectory(SceneDir);
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();

            SetupLayers();
            SetupProjectSettings();
            if (!File.Exists("steam_appid.txt")) File.WriteAllText("steam_appid.txt", SteamLobby.DevAppId.ToString());
            var grid = CreateGridTexture();
            var palette = new Palette(grid);
            var res = CreateResources();
            CreatePrefabs(res);
            CreateTuningAssets();
            AssetDatabase.SaveAssets();
            CC0Importer.ImportAll(res);
            AssetDatabase.SaveAssets();
            BuildScenes(palette);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneDir + "/Menu.unity", true),
                new EditorBuildSettingsScene(SceneDir + "/Map_Porto.unity", true),
                new EditorBuildSettingsScene(SceneDir + "/Map_Neon.unity", true),
                new EditorBuildSettingsScene(SceneDir + "/Map_Canion.unity", true),
            };
            EnsureInBuild("Map_Posto", "Map_Vilarejo", "Map_Observatorio", "Map_Fundicao", "Map_Mesa");
            LapsoSceneBuilder.Build(); // prototype map (spectator only); adds itself to the build list
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(SceneDir + "/Menu.unity");
            Debug.Log("[GrappleStrike] Rebuild complete.");
        }

        /// <summary>Batch: settings and prefabs, every map scene (menu included) and Lapso Temporal, then the player. No model re-import.</summary>
        public static void BatchMapsAndPlayer()
        {
            try
            {
                UpdateSettingsAndPrefabs();
                BuildScenes(new Palette(CreateGridTexture()));
                LapsoSceneBuilder.Build();
                AssetDatabase.SaveAssets();
                BuildPlayer();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Batch: re-imports only the red dot guns (M60, Magnum), then the same as BatchMapsAndPlayer.</summary>
        public static void BatchGunsMapsAndPlayer()
        {
            try
            {
                if (CC0Importer.Available) CC0Importer.RebuildRedDotGuns();
                BatchMapsAndPlayer();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void BatchRebuild()
        {
            try
            {
                RebuildEverything();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("GrappleStrike/Build Windows Player")]
        public static void BuildPlayer()
        {
            Branding.Apply();
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/GrappleStrike/GrappleStrike.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[GrappleStrike] Build result: " + report.summary.result + "  errors=" + report.summary.totalErrors + "  size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("Build failed");
            // Development Steam AppID (Spacewar). Remove/replace when you have your own AppID.
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(opts.locationPathName), "steam_appid.txt"), SteamLobby.DevAppId.ToString());
        }

        /// <summary>
        /// Browser version in Builds/WebGL (run Unity with -buildTarget WebGL to avoid a target switch). Gzip with the
        /// decompression fallback, so any static server works; Tools/serve-web.ps1 serves it with the right headers.
        /// </summary>
        [MenuItem("GrappleStrike/Build Web Player (navegador)")]
        public static void BuildWebPlayer()
        {
            Branding.Apply();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/WebGL",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[GrappleStrike] Build result: " + report.summary.result + "  errors=" + report.summary.totalErrors + "  size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("Build failed");
            PatchWebPage(Path.Combine(opts.locationPathName, "index.html"));
        }

        /// <summary>
        /// The browser refuses the mouse lock now and then (before the first click, after Esc, inside frames) and the
        /// default page turns that rejected promise into a "Unity error" alert. Those rejections are harmless: the
        /// game asks again on the next click. This script, placed before Unity's loader, swallows only them.
        /// </summary>
        static void PatchWebPage(string index)
        {
            if (!File.Exists(index)) return;
            string html = File.ReadAllText(index);
            const string mark = "gs-pointerlock-guard";
            if (html.Contains(mark)) return;
            const string guard =
                "<script id=\"" + mark + "\">\n" +
                "  function gsLockNoise(r){ var s = String((r && (r.name + ' ' + r.message)) || r); return /pointer ?lock/i.test(s) || /WrongDocumentError/.test(s); }\n" +
                "  window.addEventListener('unhandledrejection', function(e){ if (gsLockNoise(e.reason)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);\n" +
                "  window.addEventListener('error', function(e){ if (gsLockNoise(e.error || e.message)) { e.preventDefault(); e.stopImmediatePropagation(); } }, true);\n" +
                "</script>\n";
            int head = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
            html = head >= 0 ? html.Insert(head + 6, "\n" + guard) : guard + html;
            File.WriteAllText(index, html);
        }

        /// <summary>Batch: rebuilds the P9 (suppressor) and M60 (drum) models from the CC0 meshes.</summary>
        public static void BatchRebuildGuns()
        {
            try
            {
                CC0Importer.RebuildGuns(WeaponDB.P9, WeaponDB.M60);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void BatchWebPlayer()
        {
            try
            {
                BuildWebPlayer();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Tools: lists the character model's materials and where each one sits on the body (bind pose).</summary>
        public static void DumpCharacter()
        {
            DumpCharacter("Characters/Team0");
            DumpCharacter("Characters/Team1");
        }

        public static void DumpAndBuild()
        {
            DumpCharacter();
            BuildPlayer();
        }

        static void DumpCharacter(string path)
        {
            Debug.Log("DUMP ==== " + path);
            var go = Resources.Load<GameObject>(path);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                Debug.Log("DUMP smr " + smr.name + " verts " + mesh.vertexCount + " sub " + mesh.subMeshCount + " bounds " + mesh.bounds);
                var v = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    float k = smr.transform.lossyScale.x;
                    var b = new Bounds(v[tris[0]] * k, Vector3.zero);
                    var hist = new int[18];
                    foreach (int i in tris) { b.Encapsulate(v[i] * k); hist[Mathf.Clamp((int)(v[i].z * k * 10f), 0, 17)]++; }
                    Debug.Log("DUMP  hist(z per 10cm) " + string.Join(",", hist));
                    var m = s < smr.sharedMaterials.Length ? smr.sharedMaterials[s] : null;
                    Debug.Log("DUMP  sub " + s + " mat " + (m != null ? m.name + " col " + m.color : "-") + " tris " + tris.Length / 3 + " min " + b.min.ToString("F3") + " max " + b.max.ToString("F3"));
                }
                Debug.Log("DUMP  uv0 " + (mesh.uv != null && mesh.uv.Length > 0) + " root " + (smr.rootBone != null ? smr.rootBone.name : "-") + " lossy " + smr.transform.lossyScale);
            }
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true)) Debug.Log("DUMP mr " + mr.name);
        }

        /// <summary>Development build in Builds/GrappleStrikeDev, for "-gs-perfdeep" (per-system frame times). Never shipped.</summary>
        public static void BuildDevPlayer()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/GrappleStrikeDev/GrappleStrike.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[GrappleStrike] Build result: " + report.summary.result + "  errors=" + report.summary.totalErrors + "  size=" + report.summary.totalSize);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(opts.locationPathName), "steam_appid.txt"), SteamLobby.DevAppId.ToString());
        }

        public static void BatchBuildPlayer()
        {
            try
            {
                RebuildEverything();
                BuildPlayer();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ---------------- settings ----------------

        static void SetupLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(Layers.Hitbox).stringValue = "Hitbox";
            layers.GetArrayElementAtIndex(Layers.Viewmodel).stringValue = "Viewmodel";
            layers.GetArrayElementAtIndex(Layers.Corpse).stringValue = "Corpse";
            layers.GetArrayElementAtIndex(Layers.Clip).stringValue = "Clip";
            tm.ApplyModifiedPropertiesWithoutUndo();
            Layers.ApplyCollisionMatrix();
        }

        /// <summary>Player settings and the network prefabs, without regenerating scenes or models.</summary>
        public static void UpdateSettingsAndPrefabs()
        {
            SetupProjectSettings();
            var r = AssetDatabase.LoadAssetAtPath<GSResources>("Assets/Resources/GSResources.asset");
            if (r != null) { CreateResources(); CreatePrefabs(r); } // runtime materials follow shader changes
            AssetDatabase.SaveAssets();
        }

        static void SetupProjectSettings()
        {
            PlayerSettings.productName = "Grapple Strike";
            PlayerSettings.companyName = "GrappleStrike";
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; // borderless window covering the screen, no option
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            QualitySettings.shadowDistance = 140f;
        }

        /// <summary>The sky from a map's atmosphere: horizon = fog (the world melts into it), zenith from the ambient sky's
        /// hue, the old sky tint as the middle band; a weak sun makes it a night sky with a moon and stars.</summary>
        static void SetupToonSky(Material sky, MapEnv env)
        {
            bool night = env.sunIntensity < 0.7f;
            Color.RGBToHSV(env.ambSky, out float ah, out float asat, out float av);
            Color zenith = Color.HSVToRGB(ah, Mathf.Clamp(asat * 1.6f + 0.2f, 0f, 0.75f), night ? 0.06f : Mathf.Clamp(av * 1.05f, 0.3f, 0.85f));
            sky.SetColor("_Zenith", zenith);
            sky.SetColor("_Mid", env.skyTint);
            sky.SetColor("_Horizon", env.fog);
            sky.SetColor("_Ground", env.skyGround);
            sky.SetColor("_SunColor", night ? new Color(0.85f, 0.9f, 1.1f) : env.sunColor * 1.35f);
            sky.SetFloat("_SunSize", night ? 0.07f : 0.05f);
            sky.SetColor("_CloudLight", night ? Color.Lerp(env.skyTint, Color.white, 0.25f) : Color.Lerp(Color.white, env.sunColor, 0.35f));
            sky.SetColor("_CloudShade", night ? env.skyTint * 0.6f : Color.Lerp(zenith, env.fog, 0.45f) * 0.85f);
            sky.SetFloat("_CloudCover", env.clouds);
            sky.SetFloat("_CloudScale", 1.5f);
            sky.SetFloat("_Stars", night ? 1f : 0f);
            EditorUtility.SetDirty(sky);
        }

        // ---------------- textures / materials ----------------

        static Texture2D CreateGridTexture()
        {
            const string path = GenDir + "/Textures/grid.png";
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            var rnd = new System.Random(3);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool major = x < 3 || y < 3;
                    bool minor = x % 64 < 1 || y % 64 < 1;
                    float v = major ? 0.55f : minor ? 0.8f : 1f;
                    v *= 0.94f + 0.06f * (float)rnd.NextDouble();
                    t.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        struct MatDef
        {
            public Color c;
            public float scale, grid, smooth, metal;
            public Color emit;
        }

        static MatDef D(float r, float g, float b, float scale = 0.25f, float grid = 0.3f, float smooth = 0.15f, float metal = 0f) =>
            new MatDef { c = new Color(r, g, b), scale = scale, grid = grid, smooth = smooth, metal = metal, emit = Color.black };

        static MatDef E(float r, float g, float b, float er, float eg, float eb) =>
            new MatDef { c = new Color(r, g, b), scale = 0.5f, grid = 0f, smooth = 0.5f, metal = 0f, emit = new Color(er, eg, eb) };

        static readonly Dictionary<string, MatDef> Defs = new Dictionary<string, MatDef>
        {
            { "concrete", D(0.56f, 0.55f, 0.52f, 0.25f, 0.35f, 0.1f) },
            { "concrete_dark", D(0.34f, 0.34f, 0.36f, 0.25f, 0.3f, 0.1f) },
            { "asphalt", D(0.16f, 0.16f, 0.18f, 0.25f, 0.25f, 0.15f) },
            { "water", D(0.12f, 0.4f, 0.5f, 0.08f, 0.12f, 0.78f) },
            { "metal", D(0.42f, 0.44f, 0.48f, 0.5f, 0.2f, 0.45f, 0.4f) },
            { "crane", D(0.95f, 0.68f, 0.1f, 0.5f, 0.2f, 0.35f) },
            { "crane_cab", D(0.85f, 0.85f, 0.8f, 0.5f, 0.2f, 0.3f) },
            { "glass", D(0.25f, 0.45f, 0.55f, 1f, 0f, 0.95f, 0.3f) },
            { "wood", D(0.55f, 0.36f, 0.2f, 0.8f, 0.35f, 0.15f) },
            { "brick", D(0.58f, 0.3f, 0.22f, 0.5f, 0.4f, 0.1f) },
            { "roof", D(0.3f, 0.31f, 0.34f, 0.25f, 0.3f, 0.15f) },
            { "paint", D(0.95f, 0.8f, 0.2f, 0.25f, 0.1f, 0.2f) },
            { "lamp", E(1f, 0.9f, 0.7f, 2f, 1.7f, 1.2f) },
            { "hull", D(0.15f, 0.22f, 0.32f, 0.2f, 0.2f, 0.3f) },
            { "hull_red", D(0.6f, 0.12f, 0.08f, 0.25f, 0.2f, 0.3f) },
            { "ship_white", D(0.85f, 0.85f, 0.82f, 0.25f, 0.25f, 0.25f) },
            { "cont_red", D(0.62f, 0.16f, 0.12f, 0.5f, 0.45f, 0.25f, 0.2f) },
            { "cont_blue", D(0.12f, 0.3f, 0.56f, 0.5f, 0.45f, 0.25f, 0.2f) },
            { "cont_green", D(0.2f, 0.46f, 0.26f, 0.5f, 0.45f, 0.25f, 0.2f) },
            { "cont_yellow", D(0.88f, 0.66f, 0.12f, 0.5f, 0.45f, 0.25f, 0.2f) },
            { "cont_white", D(0.82f, 0.82f, 0.8f, 0.5f, 0.45f, 0.25f, 0.2f) },
            { "building", D(0.24f, 0.26f, 0.32f, 0.25f, 0.4f, 0.2f) },
            { "building2", D(0.32f, 0.29f, 0.36f, 0.25f, 0.4f, 0.2f) },
            { "building3", D(0.2f, 0.22f, 0.27f, 0.25f, 0.4f, 0.2f) },
            { "building_far", D(0.12f, 0.12f, 0.17f, 0.1f, 0.2f, 0.1f) },
            { "window", E(0.1f, 0.1f, 0.12f, 1.4f, 1.1f, 0.6f) },
            { "neon_pink", E(1f, 0.2f, 0.7f, 4f, 0.8f, 3f) },
            { "neon_cyan", E(0.2f, 0.9f, 1f, 0.8f, 3.6f, 4f) },
            { "neon_yellow", E(1f, 0.85f, 0.2f, 4f, 3.2f, 0.6f) },
            { "red_light", E(1f, 0.1f, 0.1f, 5f, 0.3f, 0.3f) },
            { "sand", D(0.85f, 0.7f, 0.47f, 0.25f, 0.2f, 0.05f) },
            { "rock", D(0.64f, 0.42f, 0.28f, 0.2f, 0.3f, 0.1f) },
            { "rock_dark", D(0.5f, 0.33f, 0.23f, 0.2f, 0.3f, 0.1f) },
            { "stone", D(0.78f, 0.7f, 0.56f, 0.5f, 0.35f, 0.1f) },
            { "stone_dark", D(0.6f, 0.53f, 0.42f, 0.5f, 0.35f, 0.1f) },
            { "gold", D(0.95f, 0.72f, 0.2f, 0.5f, 0.05f, 0.7f, 0.85f) },
            { "cloth", D(0.65f, 0.1f, 0.1f, 0.5f, 0.1f, 0.1f) },
            // Posto Miragem
            { "plaster_teal", D(0.3f, 0.6f, 0.58f, 0.25f, 0.15f, 0.08f) },
            { "plaster_orange", D(0.88f, 0.5f, 0.24f, 0.25f, 0.15f, 0.08f) },
            { "tile", D(0.82f, 0.82f, 0.78f, 1f, 0.5f, 0.4f) },
            { "wood_floor", D(0.6f, 0.42f, 0.26f, 1f, 0.35f, 0.2f) },
            { "canopy", D(0.92f, 0.92f, 0.9f, 0.25f, 0.15f, 0.3f) },
            { "canopy_red", D(0.75f, 0.12f, 0.1f, 0.25f, 0.1f, 0.3f) },
            { "pump", D(0.85f, 0.2f, 0.15f, 0.5f, 0.1f, 0.35f) },
            { "billboard", D(0.9f, 0.86f, 0.78f, 0.5f, 0.1f, 0.2f) },
            { "rubber", D(0.08f, 0.08f, 0.09f, 0.25f, 0.1f, 0.2f) },
            { "tank", D(0.85f, 0.85f, 0.82f, 0.25f, 0.15f, 0.35f, 0.3f) },
            // Vilarejo Muralha
            { "cobble", D(0.55f, 0.52f, 0.48f, 0.8f, 0.45f, 0.1f) },
            { "grass", D(0.36f, 0.48f, 0.25f, 0.25f, 0.02f, 0.1f) },
            { "cobble_dark", D(0.4f, 0.38f, 0.36f, 0.8f, 0.45f, 0.1f) },
            { "wall_stone", D(0.6f, 0.58f, 0.54f, 0.35f, 0.45f, 0.08f) },
            { "plaster_white", D(0.92f, 0.91f, 0.88f, 0.25f, 0.15f, 0.08f) },
            { "plaster_cream", D(0.9f, 0.84f, 0.7f, 0.25f, 0.15f, 0.08f) },
            { "plaster_ochre", D(0.82f, 0.62f, 0.32f, 0.25f, 0.15f, 0.08f) },
            { "plaster_rose", D(0.84f, 0.6f, 0.56f, 0.25f, 0.15f, 0.08f) },
            { "plaster_grey", D(0.66f, 0.66f, 0.64f, 0.25f, 0.15f, 0.08f) },
            { "roof_tile", D(0.66f, 0.3f, 0.2f, 0.8f, 0.45f, 0.1f) },
            { "roof_slate", D(0.25f, 0.27f, 0.32f, 0.8f, 0.45f, 0.15f) },
            { "roof_brown", D(0.42f, 0.28f, 0.2f, 0.8f, 0.45f, 0.1f) },
            { "timber", D(0.3f, 0.2f, 0.12f, 0.8f, 0.2f, 0.1f) },
            { "window_dark", D(0.08f, 0.1f, 0.13f, 1f, 0f, 0.85f, 0.2f) },
            { "clock_face", D(0.93f, 0.9f, 0.82f, 0.5f, 0.05f, 0.25f) },
            { "clock_hand", D(0.08f, 0.08f, 0.1f, 0.5f, 0f, 0.4f, 0.6f) },
            { "bronze", D(0.55f, 0.38f, 0.2f, 0.5f, 0.05f, 0.6f, 0.8f) },
            { "wood_dark", D(0.34f, 0.22f, 0.13f, 0.8f, 0.35f, 0.15f) },
            // Observatório Boreal
            { "snow", D(0.92f, 0.94f, 0.98f, 0.15f, 0.12f, 0.25f) },
            { "ice", D(0.7f, 0.85f, 0.95f, 0.2f, 0.05f, 0.92f, 0.1f) },
            { "rock_grey", D(0.38f, 0.39f, 0.43f, 0.2f, 0.3f, 0.1f) },
            { "lab_wall", D(0.8f, 0.8f, 0.78f, 0.25f, 0.3f, 0.2f) },
            { "dish_white", D(0.9f, 0.91f, 0.93f, 0.25f, 0.1f, 0.4f, 0.2f) },
            { "dome", D(0.82f, 0.84f, 0.86f, 0.25f, 0.2f, 0.35f, 0.3f) },
            { "metal_dark", D(0.18f, 0.19f, 0.21f, 0.5f, 0.2f, 0.4f, 0.5f) },
            { "lamp_red", E(1f, 0.1f, 0.1f, 5f, 0.3f, 0.3f) },
            // Fundição Rubra
            { "brick_dark", D(0.36f, 0.2f, 0.16f, 0.5f, 0.4f, 0.1f) },
            { "steel", D(0.5f, 0.52f, 0.55f, 0.5f, 0.25f, 0.45f, 0.6f) },
            { "steel_dark", D(0.25f, 0.26f, 0.28f, 0.5f, 0.25f, 0.4f, 0.6f) },
            { "grate", D(0.3f, 0.31f, 0.33f, 2f, 0.6f, 0.3f, 0.5f) },
            { "rail", D(0.9f, 0.72f, 0.1f, 0.5f, 0.05f, 0.35f, 0.3f) },
            { "ingot", D(0.55f, 0.5f, 0.45f, 0.8f, 0.2f, 0.5f, 0.7f) },
            { "roof_metal", D(0.38f, 0.4f, 0.42f, 0.5f, 0.4f, 0.3f, 0.4f) },
            { "lava", E(1f, 0.35f, 0.05f, 6f, 1.5f, 0.15f) },
            { "lava_glow", E(1f, 0.45f, 0.1f, 4f, 1.4f, 0.2f) },
            { "lamp_hazard", E(1f, 0.5f, 0.1f, 4f, 1.6f, 0.2f) },
            // Mesa do Gigante
            { "desk", D(0.6f, 0.4f, 0.24f, 0.08f, 0.5f, 0.25f) },
            { "paper", D(0.95f, 0.94f, 0.9f, 0.3f, 0.12f, 0.05f) },
            { "book_orange", D(0.95f, 0.5f, 0.1f, 0.4f, 0.2f, 0.2f) },
            { "book_red", D(0.72f, 0.1f, 0.12f, 0.4f, 0.2f, 0.2f) },
            { "book_blue", D(0.16f, 0.3f, 0.58f, 0.4f, 0.2f, 0.2f) },
            { "book_green", D(0.18f, 0.44f, 0.3f, 0.4f, 0.2f, 0.2f) },
            { "pencil", D(0.98f, 0.78f, 0.12f, 0.5f, 0.05f, 0.4f) },
            { "graphite", D(0.14f, 0.14f, 0.16f, 0.5f, 0f, 0.55f, 0.4f) },
            { "eraser", D(0.95f, 0.56f, 0.6f, 0.5f, 0.05f, 0.1f) },
            { "plastic_blue", D(0.2f, 0.45f, 0.85f, 0.5f, 0.05f, 0.45f) },
            { "mug", D(0.93f, 0.93f, 0.9f, 0.5f, 0.02f, 0.6f) },
            { "coffee", D(0.24f, 0.13f, 0.06f, 0.5f, 0f, 0.85f) },
            { "keycap", D(0.12f, 0.12f, 0.14f, 0.5f, 0.05f, 0.3f) },
            { "laptop", D(0.66f, 0.68f, 0.72f, 0.5f, 0.05f, 0.5f, 0.6f) },
            { "screen", E(0.1f, 0.2f, 0.35f, 0.45f, 1.1f, 2f) },
            { "postit", D(1f, 0.9f, 0.35f, 0.5f, 0.05f, 0.1f) },
            { "ruler", D(0.85f, 0.88f, 0.9f, 0.5f, 0.05f, 0.7f, 0.1f) },
            { "lamp_metal", D(0.16f, 0.45f, 0.42f, 0.5f, 0.05f, 0.55f, 0.5f) },
        };

        // Cel-shaded surfaces: which procedural pattern each material gets (ToonCore.cginc GSPattern), its scale
        // (repeats per meter), strength and how much the box edges look worn. Keys missing here stay plain.
        // pattern: 1 brick, 2 planks, 3 tiles, 4 metal panels, 5 stucco, 6 corrugated, 7 cobble, 8 grate, 9 rock strata, 10 water
        struct Look { public int pattern; public float scale, strength, edge; public Look(int p, float s, float k, float e = 0.5f) { pattern = p; scale = s; strength = k; edge = e; } }

        static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            { "concrete", new Look(5, 0.6f, 0.5f) }, { "concrete_dark", new Look(5, 0.6f, 0.5f) },
            { "asphalt", new Look(5, 0.8f, 0.35f, 0.15f) }, { "metal", new Look(4, 0.6f, 0.55f) },
            { "crane", new Look(4, 0.5f, 0.45f) }, { "crane_cab", new Look(4, 0.8f, 0.4f) },
            { "wood", new Look(2, 0.8f, 0.7f) }, { "brick", new Look(1, 1f, 0.6f) }, { "brick_dark", new Look(1, 1f, 0.6f) },
            { "roof", new Look(6, 1f, 0.8f) }, { "hull", new Look(4, 0.3f, 0.45f) }, { "hull_red", new Look(4, 0.3f, 0.45f) },
            { "ship_white", new Look(4, 0.35f, 0.4f) },
            { "cont_red", new Look(6, 2f, 0.9f) }, { "cont_blue", new Look(6, 2f, 0.9f) }, { "cont_green", new Look(6, 2f, 0.9f) },
            { "cont_yellow", new Look(6, 2f, 0.9f) }, { "cont_white", new Look(6, 2f, 0.9f) },
            { "building", new Look(4, 0.2f, 0.4f) }, { "building2", new Look(1, 0.6f, 0.4f) }, { "building3", new Look(4, 0.25f, 0.4f) },
            { "building_far", new Look(0, 1f, 0f, 0f) },
            { "sand", new Look(5, 0.4f, 0.4f, 0.1f) }, { "rock", new Look(9, 0.35f, 0.7f, 0.3f) }, { "rock_dark", new Look(9, 0.35f, 0.7f, 0.3f) },
            { "rock_grey", new Look(9, 0.35f, 0.7f, 0.3f) },
            { "stone", new Look(1, 0.35f, 0.5f) }, { "stone_dark", new Look(1, 0.35f, 0.5f) },
            { "plaster_teal", new Look(5, 0.7f, 0.5f) }, { "plaster_orange", new Look(5, 0.7f, 0.5f) },
            { "plaster_white", new Look(5, 0.7f, 0.5f) }, { "plaster_cream", new Look(5, 0.7f, 0.5f) },
            { "plaster_ochre", new Look(5, 0.7f, 0.5f) }, { "plaster_rose", new Look(5, 0.7f, 0.5f) }, { "plaster_grey", new Look(5, 0.7f, 0.5f) },
            { "tile", new Look(3, 1f, 0.6f) }, { "wood_floor", new Look(2, 1.2f, 0.7f, 0.2f) }, { "wood_dark", new Look(2, 0.8f, 0.7f) },
            { "timber", new Look(2, 0.8f, 0.6f) }, { "canopy", new Look(4, 0.3f, 0.3f) }, { "canopy_red", new Look(4, 0.3f, 0.3f) },
            { "cobble", new Look(7, 1.3f, 0.75f, 0.15f) }, { "cobble_dark", new Look(7, 1.3f, 0.75f, 0.15f) },
            { "wall_stone", new Look(7, 0.7f, 0.7f) }, { "grass", new Look(5, 0.5f, 0.5f, 0.1f) },
            { "roof_tile", new Look(1, 1.6f, 0.7f) }, { "roof_slate", new Look(3, 1.4f, 0.6f) }, { "roof_brown", new Look(1, 1.6f, 0.7f) },
            { "snow", new Look(5, 0.35f, 0.35f, 0.1f) }, { "lab_wall", new Look(4, 0.4f, 0.4f) }, { "dome", new Look(4, 0.35f, 0.35f) },
            { "dish_white", new Look(4, 0.5f, 0.3f) }, { "metal_dark", new Look(4, 0.6f, 0.5f) },
            { "steel", new Look(4, 0.6f, 0.5f) }, { "steel_dark", new Look(4, 0.6f, 0.5f) }, { "grate", new Look(8, 2f, 0.8f) },
            { "rail", new Look(0, 1f, 0f, 0.3f) }, { "ingot", new Look(4, 1f, 0.3f) }, { "roof_metal", new Look(6, 1.5f, 0.8f) },
            { "billboard", new Look(4, 0.5f, 0.25f) }, { "tank", new Look(4, 0.4f, 0.35f) }, { "pump", new Look(4, 1f, 0.3f) },
            { "water", new Look(10, 1f, 0f, 0f) }, { "glass", new Look(0, 1f, 0f, 0f) }, { "ice", new Look(0, 1f, 0f, 0.2f) },
            { "desk", new Look(2, 0.06f, 0.55f, 0.1f) }, { "paper", new Look(5, 0.5f, 0.15f, 0.1f) },
            { "book_orange", new Look(5, 0.5f, 0.3f) }, { "book_red", new Look(5, 0.5f, 0.3f) },
            { "book_blue", new Look(5, 0.5f, 0.3f) }, { "book_green", new Look(5, 0.5f, 0.3f) },
            { "eraser", new Look(5, 0.8f, 0.25f, 0.2f) }, { "laptop", new Look(4, 0.25f, 0.2f, 0.2f) },
        };

        class Palette
        {
            readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
            readonly Texture2D grid;
            readonly Shader tri;

            public Palette(Texture2D grid)
            {
                this.grid = grid;
                tri = Shader.Find("GrappleStrike/Triplanar");
                if (tri == null) throw new Exception("Shader GrappleStrike/Triplanar not found");
            }

            public Material Get(string key)
            {
                if (mats.TryGetValue(key, out var m)) return m;
                if (!Defs.TryGetValue(key, out var d))
                {
                    Debug.LogWarning("[GrappleStrike] Unknown material key " + key);
                    d = D(1f, 0f, 1f);
                }
                string path = MatDir + "/" + key + ".mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(tri);
                    AssetDatabase.CreateAsset(m, path);
                }
                m.shader = tri;
                m.SetColor("_Color", d.c);
                m.SetTexture("_MainTex", grid);
                var look = Looks.TryGetValue(key, out var lk) ? lk : new Look(0, 1f, 0f, 0.4f);
                bool glows = d.emit.maxColorComponent > 0.01f;
                m.SetFloat("_Pattern", look.pattern);
                m.SetFloat("_Scale", look.scale);
                m.SetFloat("_GridStrength", look.strength);
                m.SetFloat("_EdgeWear", glows ? 0f : look.edge);
                m.SetFloat("_Glossiness", d.smooth);
                m.SetFloat("_Metallic", d.metal);
                m.SetColor("_EmissionColor", d.emit);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                mats[key] = m;
                return m;
            }
        }

        static Material RuntimeMat(string name, string shader)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) throw new Exception("Shader not found: " + shader);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            EditorUtility.SetDirty(m);
            return m;
        }

        static GSResources CreateResources()
        {
            const string path = "Assets/Resources/GSResources.asset";
            var r = AssetDatabase.LoadAssetAtPath<GSResources>(path);
            if (r == null)
            {
                r = ScriptableObject.CreateInstance<GSResources>();
                AssetDatabase.CreateAsset(r, path);
            }
            r.flatMaterial = RuntimeMat("rt_flat", "GrappleStrike/Toon"); // skins need it; also keeps the shader in the build
            r.unlitMaterial = RuntimeMat("rt_unlit", "Unlit/Color");
            r.additiveMaterial = RuntimeMat("rt_additive", "Legacy Shaders/Particles/Additive");
            r.alphaParticleMaterial = RuntimeMat("rt_alpha", "Legacy Shaders/Particles/Alpha Blended");
            r.lineMaterial = RuntimeMat("rt_line", "Sprites/Default");
            EditorUtility.SetDirty(r);
            return r;
        }

        /// <summary>Creates tuning assets only if missing, so hand-tuned values survive a rebuild.</summary>
        static void CreateTuningAssets()
        {
            const string path = "Assets/Resources/GrappleTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<GrappleTuning>(path) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GrappleTuning>(), path);
        }

        [MenuItem("GrappleStrike/Grapple Tuning (arpão)")]
        public static void SelectGrappleTuning()
        {
            CreateTuningAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GrappleTuning>("Assets/Resources/GrappleTuning.asset");
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        // ---------------- prefabs ----------------

        static void CreatePrefabs(GSResources r)
        {
            r.sessionPrefab = SavePrefab("PlayerSession", go => go.AddComponent<PlayerSession>());
            r.gameStatePrefab = SavePrefab("GameState", go => go.AddComponent<GameState>());
            r.avatarPrefab = SavePrefab("PlayerAvatar", go =>
            {
                go.layer = Layers.Player;
                var nt = go.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
                nt.SyncPositionX = true;
                nt.SyncPositionY = true;
                nt.SyncPositionZ = true;
                nt.SyncRotAngleX = true; // the body can point anywhere (air spin, island gravity)
                nt.SyncRotAngleY = true;
                nt.SyncRotAngleZ = true;
                nt.UseQuaternionSynchronization = true;
                nt.SyncScaleX = false;
                nt.SyncScaleY = false;
                nt.SyncScaleZ = false;
                nt.Interpolate = true;
                go.AddComponent<CapsuleCollider>();
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                go.AddComponent<SourceMovement>();
                go.AddComponent<GrappleHooks>();
                go.AddComponent<AvatarVisuals>();
                go.AddComponent<RopeRenderer>();
                go.AddComponent<WeaponController>();
                go.AddComponent<PlayerAvatar>();
            });
            EditorUtility.SetDirty(r);
        }

        static GameObject SavePrefab(string name, Action<GameObject> setup)
        {
            var go = new GameObject(name);
            go.AddComponent<NetworkObject>();
            setup(go);
            string path = PrefabDir + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var no = prefab.GetComponent<NetworkObject>();
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.Invoke(no, null);
            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
            var hashField = typeof(NetworkObject).GetField("GlobalObjectIdHash", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            Debug.Log("[GrappleStrike] Prefab " + name + " GlobalObjectIdHash=" + (hashField != null ? hashField.GetValue(no) : "?"));
            return prefab;
        }

        // ---------------- scenes ----------------

        static void BuildScenes(Palette p)
        {
            BuildScene("Map_Porto", "Porto Ferrugem", MapPorto.Env, MapPorto.Build, p, false);
            BuildScene("Map_Neon", "Distrito Neon", MapNeon.Env, MapNeon.Build, p, false);
            BuildScene("Map_Canion", "Cânion Sagrado", MapCanion.Env, MapCanion.Build, p, false);
            BuildScene("Map_Posto", "Posto Miragem", MapPosto.Env, MapPosto.Build, p, false);
            BuildScene("Map_Vilarejo", "Vilarejo Muralha", MapVilarejo.Env, MapVilarejo.Build, p, false);
            BuildScene("Map_Observatorio", "Observatório Boreal", MapObservatorio.Env, MapObservatorio.Build, p, false);
            BuildScene("Map_Fundicao", "Fundição Rubra", MapFundicao.Env, MapFundicao.Build, p, false);
            BuildScene("Map_Mesa", "Mesa do Gigante", MapMesa.Env, MapMesa.Build, p, false);
            BuildScene("Menu", "Menu", MapPorto.Env, MapPorto.Build, p, true);
            EnsureInBuild("Map_Posto", "Map_Vilarejo", "Map_Observatorio", "Map_Fundicao", "Map_Mesa");
        }

        /// <summary>Adds map scenes to the build list when missing (the batch rebuilds do not reset the list).</summary>
        static void EnsureInBuild(params string[] scenes)
        {
            var list = EditorBuildSettings.scenes.ToList();
            bool changed = false;
            foreach (var sc in scenes)
            {
                string path = SceneDir + "/" + sc + ".unity";
                if (list.Any(s => s.path == path)) continue;
                list.Add(new EditorBuildSettingsScene(path, true));
                changed = true;
            }
            if (changed) EditorBuildSettings.scenes = list.ToArray();
        }

        static void BuildScene(string scene, string display, MapEnv env, Action<MapBuilder> build, Palette p, bool isMenu)
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Map").transform;
            var b = new MapBuilder(root, p.Get)
            {
                onStatic = go => GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic)
            };
            build(b);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sunGo.transform.rotation = Quaternion.Euler(env.sunEuler);
            sun.color = env.sunColor;
            sun.intensity = env.sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = env.ambSky;
            RenderSettings.ambientEquatorColor = env.ambEquator;
            RenderSettings.ambientGroundColor = env.ambGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = env.fog;
            RenderSettings.fogDensity = env.fogDensity;
            var amb = new GameObject("Ambient").AddComponent<AmbientSetup>();
            amb.sky = env.ambSky;
            amb.equator = env.ambEquator;
            amb.ground = env.ambGround;

            if (env.solidSky) RenderSettings.skybox = null;
            else
            {
                string skyPath = GenDir + "/Sky_" + scene + ".mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
                var skyShader = Shader.Find("GrappleStrike/ToonSky");
                if (sky == null)
                {
                    sky = new Material(skyShader);
                    AssetDatabase.CreateAsset(sky, skyPath);
                }
                sky.shader = skyShader;
                SetupToonSky(sky, env);
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
            }

            if (!isMenu)
            {
                var mr = new GameObject("MapRuntime").AddComponent<MapRuntime>();
                mr.mapName = display;
                mr.killY = env.killY;
                mr.solidSky = env.solidSky;
                mr.skyColor = env.solidColor;
                mr.hasWater = env.hasWater;
                mr.waterLevel = env.waterLevel;
                mr.underwaterColor = env.underwater;
                mr.hasEnv = true;
                mr.skybox = RenderSettings.skybox;
                mr.fogOn = true;
                mr.fogColor = env.fog;
                mr.fogDensity = env.fogDensity;
                mr.ambSky = env.ambSky;
                mr.sunColor = env.sunColor;
            }

            var camGo = new GameObject(isMenu ? "MenuCamera" : "OverviewCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 1500f;
            cam.cullingMask = ~(1 << Layers.Viewmodel);
            if (env.solidSky)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = env.solidColor;
            }
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<MenuCamera>();
            orbit.center = env.camLook;
            Vector3 flat = env.camPos - env.camLook;
            orbit.height = flat.y;
            flat.y = 0f;
            orbit.radius = flat.magnitude;
            orbit.speed = isMenu ? 3f : 5f;
            if (env.flyRX > 0f)
            {
                orbit.center = env.flyCenter;
                orbit.radius = env.flyRX;
                orbit.radiusZ = env.flyRZ;
                orbit.height = env.flyHeight;
                orbit.speed = 4f;
            }
            camGo.transform.position = env.camPos;
            camGo.transform.LookAt(env.camLook);

            var ls = new LightingSettings { bakedGI = false, realtimeGI = false };
            string lsPath = GenDir + "/Lighting_" + scene + ".lighting";
            AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;

            string scenePath = SceneDir + "/" + scene + ".unity";
            EditorSceneManager.SaveScene(s, scenePath);
            try
            {
                // With GI disabled this only generates environment lighting (ambient + reflections): fast.
                Lightmapping.Bake();
                EditorSceneManager.SaveScene(s, scenePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GrappleStrike] Environment bake skipped for " + scene + ": " + e.Message);
            }
            // picture for the map grids
            if (!isMenu) MapThumbs.Render(cam, scene, env.thumbPos != Vector3.zero ? env.thumbPos : env.camPos, env.thumbPos != Vector3.zero ? env.thumbLook : env.camLook);
        }
    }
}

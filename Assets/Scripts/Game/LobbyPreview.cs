using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Lobby background: the map the host picked, loaded locally (additive, on every peer by itself) with its
    /// overview camera orbiting like a drone. The menu scenery is hidden meanwhile and comes back when the preview goes.
    /// The preview never takes part in netcode: it is not the active scene (spawns never land in it) and the server
    /// leaves it out of the late-join synchronization. Starting the match loads the map for real (single mode), which
    /// throws the preview away with the menu.
    /// </summary>
    public class LobbyPreview : MonoBehaviour
    {
        static Scene current;
        static string currentName;
        string loadingName;
        AsyncOperation op;
        readonly List<GameObject> hidden = new List<GameObject>();
        NetworkSceneManager hooked;

        // menu look, restored when the preview goes away
        Material skySnap;
        bool fogSnap;
        Color fogColorSnap;
        float fogDensitySnap;
        FogMode fogModeSnap;
        Light sunSnap;

        /// <summary>Whether a scene is the lobby preview (map scripts skip match-only work there).</summary>
        public static bool IsPreview(Scene s) => current.IsValid() && s.IsValid() && s.handle == current.handle;
        /// <summary>Scene name of the map in the background, or null.</summary>
        public static string Showing => current.IsValid() && current.isLoaded ? currentName : null;
        /// <summary>Tests: the preview of the wanted map has finished loading.</summary>
        public static bool Ready(string scene) => Showing == scene;

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        static string Wanted()
        {
            if (Spectator.Active) return null;
            var nb = NetBootstrap.I;
            var nm = nb != null ? nb.Net : null;
            if (nm == null || !(nm.IsServer || nm.IsConnectedClient)) return null;
            var gs = GameState.Instance;
            if (gs == null || gs.CurrentPhase != MatchPhase.Lobby) return null;
            if (SceneManager.GetActiveScene().name != MapInfo.MenuScene) return null;
            return MapInfo.Maps[Mathf.Clamp(gs.mapIndex.Value, 0, MapInfo.Maps.Length - 1)].scene;
        }

        void Update()
        {
            HookNetcode();
            // a single-mode load (match start, leaving) unloads the preview together with the menu
            if (currentName != null && !(current.IsValid() && current.isLoaded))
            {
                current = default;
                currentName = null;
                AfterPreview();
            }
            if (op != null)
            {
                if (!op.isDone) return;
                op = null;
            }
            string want = Wanted();
            if (want == currentName) return;
            if (currentName != null)
            {
                // the host picked another map (or the lobby ended): drop this one first
                var s = current;
                current = default;
                currentName = null;
                op = SceneManager.UnloadSceneAsync(s);
                AfterPreview(); // the menu shows again until the next map has loaded
                return;
            }
            if (want != null)
            {
                loadingName = want;
                op = SceneManager.LoadSceneAsync(want, LoadSceneMode.Additive);
                if (op == null) loadingName = null;
            }
        }

        /// <summary>The server must not ask late joiners to load the preview: NGO validates every non-active
        /// scene of the sync as an additive load, and the game itself never loads maps additively.</summary>
        void HookNetcode()
        {
            var nm = NetBootstrap.I != null ? NetBootstrap.I.Net : null;
            var sm = nm != null ? nm.SceneManager : null;
            if (sm == null || sm == hooked) return;
            hooked = sm;
            sm.VerifySceneBeforeLoading = (index, name, mode) => mode != LoadSceneMode.Additive || !MapInfo.IsMap(name);
        }

        void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || s.name != loadingName) return;
            loadingName = null;
            if (Wanted() != s.name)
            {
                // the lobby moved on while it loaded
                SceneManager.UnloadSceneAsync(s);
                return;
            }
            current = s;
            currentName = s.name;
            ShowPreview(s);
        }

        void ShowPreview(Scene s)
        {
            var menu = SceneManager.GetSceneByName(MapInfo.MenuScene);
            skySnap = RenderSettings.skybox;
            fogSnap = RenderSettings.fog;
            fogColorSnap = RenderSettings.fogColor;
            fogDensitySnap = RenderSettings.fogDensity;
            fogModeSnap = RenderSettings.fogMode;
            sunSnap = RenderSettings.sun;
            hidden.Clear();
            if (menu.IsValid() && menu.isLoaded)
                foreach (var go in menu.GetRootGameObjects())
                {
                    // the menu scenery (map, sun, camera); never anything networked
                    if (!go.activeSelf || go.GetComponentInChildren<NetworkObject>(true) != null) continue;
                    go.SetActive(false);
                    hidden.Add(go);
                }
            MapRuntime env = null;
            foreach (var go in s.GetRootGameObjects())
            {
                if (env == null) env = go.GetComponentInChildren<MapRuntime>(true);
                foreach (var a in go.GetComponentsInChildren<AmbientSetup>(true)) a.Apply();
            }
            if (env != null) env.ApplyEnvironment();
            DynamicGI.UpdateEnvironment();
        }

        void AfterPreview()
        {
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            bool menuBack = hidden.Count > 0 && hidden[0] != null;
            hidden.Clear();
            if (!menuBack) return; // the menu went too (a map loaded for real): its settings are gone with it
            RenderSettings.skybox = skySnap;
            RenderSettings.fog = fogSnap;
            ToonEnv.Defaults();
            RenderSettings.fogColor = fogColorSnap;
            RenderSettings.fogDensity = fogDensitySnap;
            RenderSettings.fogMode = fogModeSnap;
            RenderSettings.sun = sunSnap;
            var menu = SceneManager.GetSceneByName(MapInfo.MenuScene);
            if (menu.IsValid() && menu.isLoaded)
                foreach (var go in menu.GetRootGameObjects())
                    foreach (var a in go.GetComponentsInChildren<AmbientSetup>(true)) a.Apply();
            DynamicGI.UpdateEnvironment();
        }
    }
}

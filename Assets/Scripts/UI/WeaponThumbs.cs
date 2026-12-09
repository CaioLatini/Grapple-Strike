using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Side-view pictures of the weapons for the loadout cards, rendered at runtime from the same models the game uses
    /// (far below the map, on the viewmodel layer that world cameras skip) into transparent textures, one per weapon
    /// and skin. Pictures for the skins picked right now are drawn by <see cref="Ensure"/>; others on demand.
    /// </summary>
    public static class WeaponThumbs
    {
        public const int Width = 512, Height = 256;
        static readonly Dictionary<int, RenderTexture> pics = new Dictionary<int, RenderTexture>();
        static readonly Vector3 Stage = new Vector3(0f, -4000f, 0f);

        static int Key(int id, int skin) => id * 16 + skin;

        /// <summary>Whether every shop weapon has its picture with the currently picked skin.</summary>
        public static bool Ready
        {
            get
            {
                foreach (var d in WeaponDB.All)
                    if (!d.hidden && Get(d.id, WeaponSkins.Selected(d.id)) == null) return false;
                return true;
            }
        }

        /// <summary>The picture with the skin picked for that weapon.</summary>
        public static Texture Get(int id) => Get(id, WeaponSkins.Selected(id));

        public static Texture Get(int id, int skin) => pics.TryGetValue(Key(id, skin), out var t) && t != null && t.IsCreated() ? t : null;

        /// <summary>Renders the missing pictures of the picked skins (call outside OnGUI).</summary>
        public static void Ensure()
        {
            var todo = new List<(int, int)>();
            foreach (var d in WeaponDB.All)
            {
                if (d.hidden) continue;
                int s = WeaponSkins.Selected(d.id);
                if (Get(d.id, s) == null) todo.Add((d.id, s));
            }
            if (todo.Count > 0) Render(todo);
        }

        /// <summary>Renders the given (weapon, skin) pictures in one go.</summary>
        public static void Render(List<(int id, int skin)> list)
        {
            var camGo = new GameObject("WeaponThumbCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layers.Viewmodel;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.aspect = Width / (float)Height;
            var lightGo = new GameObject("WeaponThumbLight");
            var key = lightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.color = new Color(1f, 0.97f, 0.92f);
            key.cullingMask = 1 << Layers.Viewmodel;
            lightGo.transform.rotation = Quaternion.Euler(35f, -60f, 0f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                foreach (var (id, skin) in list)
                {
                    var model = WeaponModelFactory.Build(id, skin);
                    if (model == null) continue;
                    model.transform.SetPositionAndRotation(Stage, Quaternion.identity);
                    Layers.SetRecursive(model, Layers.Viewmodel);
                    var b = new Bounds(Stage, Vector3.zero);
                    bool any = false;
                    foreach (var r in model.GetComponentsInChildren<Renderer>())
                    {
                        if (!any) { b = r.bounds; any = true; }
                        else b.Encapsulate(r.bounds);
                    }
                    // barrel (+Z) to the right: the camera looks from +X toward -X
                    cam.transform.SetPositionAndRotation(b.center + Vector3.right * 5f, Quaternion.LookRotation(Vector3.left));
                    cam.orthographicSize = Mathf.Max(b.extents.y, b.extents.z / cam.aspect) * 1.12f + 0.01f;
                    int k = Key(id, skin);
                    if (!pics.TryGetValue(k, out var rt) || rt == null)
                    {
                        rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Thumb_" + id + "_" + skin };
                        pics[k] = rt;
                    }
                    if (!rt.IsCreated()) rt.Create();
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    model.SetActive(false);
                    Object.Destroy(model);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[GrappleStrike] Weapon pictures: " + e.Message);
            }
            finally
            {
                RenderSettings.fog = fog;
                Object.Destroy(camGo);
                Object.Destroy(lightGo);
            }
        }
    }
}

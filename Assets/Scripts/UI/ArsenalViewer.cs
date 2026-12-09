using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// The live 3D view of the main menu's Arsenal: the weapon (with the picked skin) on a turntable far below the
    /// menu scene, on the viewmodel layer, drawn by its own camera into a transparent texture with the ink outlines.
    /// Drag to turn it, wheel to zoom; left alone it turns slowly. Created while the Arsenal is open, gone after.
    /// </summary>
    public static class ArsenalViewer
    {
        static readonly Vector3 Stage = new Vector3(0f, -5000f, 0f);
        static GameObject root, pivot, model, camGo;
        static Camera cam;
        static RenderTexture rt;
        static int shownId = -1, shownSkin = -1, wantId = -1, wantSkin, wantFrame = -100;
        static float yaw = 70f, pitch = 10f, zoom = 1f, idle = 10f, radius = 0.5f;

        public static Texture Texture => rt != null && rt.IsCreated() ? rt : null;
        public static int ShownId => shownId;

        /// <summary>From OnGUI, every frame the Arsenal is on screen: which weapon and skin to show.</summary>
        public static void Want(int id, int skin)
        {
            if (id != wantId) { yaw = 70f; pitch = 10f; zoom = 1f; idle = 10f; }
            wantId = id;
            wantSkin = skin;
            wantFrame = Time.frameCount;
        }

        public static void Drag(Vector2 delta)
        {
            yaw -= delta.x * 0.45f;
            pitch = Mathf.Clamp(pitch + delta.y * 0.3f, -70f, 70f);
            idle = 0f;
        }

        public static void Zoom(float wheel) { zoom = Mathf.Clamp(zoom * (1f + wheel * 0.06f), 0.45f, 1.6f); idle = 0f; }

        /// <summary>From Update (outside OnGUI): builds, poses or tears down the stage.</summary>
        public static void Tick(float dt)
        {
            if (Time.frameCount - wantFrame > 3 || wantId < 0) { Hide(); return; }
            if (root == null) Create();
            if (wantId != shownId || wantSkin != shownSkin) Rebuild();
            idle += dt;
            if (idle > 2.5f) yaw += dt * 14f; // turntable when nobody touches it
            pivot.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            float dist = radius / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.82f * zoom;
            cam.transform.SetPositionAndRotation(Stage + new Vector3(0f, radius * 0.08f, -dist), Quaternion.identity);
            cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 2f);
            cam.farClipPlane = dist + radius * 3f;
        }

        static void Create()
        {
            root = new GameObject("ArsenalViewer");
            Object.DontDestroyOnLoad(root);
            pivot = new GameObject("Pivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.position = Stage;
            camGo = new GameObject("ArsenalCam");
            camGo.transform.SetParent(root.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layers.Viewmodel;
            cam.fieldOfView = 26f;
            cam.depth = -50;
            rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "ArsenalView" };
            rt.Create();
            cam.targetTexture = rt;
            Light(new Vector3(32f, -40f, 0f), new Color(1f, 0.96f, 0.9f), 1.25f);   // key
            Light(new Vector3(10f, 150f, 0f), new Color(0.55f, 0.7f, 1f), 0.55f);    // cool rim from behind
            Light(new Vector3(-60f, 20f, 0f), new Color(1f, 0.8f, 0.65f), 0.25f);   // warm fill from below
        }

        static void Light(Vector3 euler, Color c, float intensity)
        {
            var go = new GameObject("ArsenalLight");
            go.transform.SetParent(root.transform, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = intensity;
            l.cullingMask = 1 << Layers.Viewmodel;
            l.shadows = LightShadows.None;
        }

        static void Rebuild()
        {
            if (model != null) Object.Destroy(model);
            shownId = wantId;
            shownSkin = wantSkin;
            model = WeaponModelFactory.Build(shownId, shownSkin);
            if (model == null) return;
            // weapon-only scripts (animators added later by the game) are not wanted here; center the bounds on the pivot
            model.transform.SetParent(pivot.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            Layers.SetRecursive(model, Layers.Viewmodel);
            var b = new Bounds(model.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            Vector3 centerLocal = pivot.transform.InverseTransformPoint(b.center);
            model.transform.localPosition = -centerLocal;
            radius = Mathf.Max(0.12f, b.extents.magnitude);
        }

        public static void Hide()
        {
            if (root == null) return;
            if (cam != null) cam.targetTexture = null;
            if (rt != null) { rt.Release(); Object.Destroy(rt); rt = null; }
            Object.Destroy(root);
            root = pivot = model = camGo = null;
            cam = null;
            shownId = shownSkin = -1;
        }
    }
}

using System;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Small geometry DSL used to author the maps in code. The editor bootstrap runs the map builders
    /// and saves the result as regular scenes (so they can be opened and tweaked in the Unity editor).
    /// All side features are authored for x &lt; 0 and mirrored with <see cref="Mirror"/> for fair 1v1/2v2.
    /// </summary>
    public class MapBuilder
    {
        public readonly Transform root;
        readonly Func<string, Material> mat;
        public Action<GameObject> onStatic;
        public float mirror = 1f; // -1 while building the mirrored half

        public MapBuilder(Transform root, Func<string, Material> mat)
        {
            this.root = root;
            this.mat = mat;
        }

        Vector3 M(Vector3 p) => new Vector3(p.x * mirror, p.y, p.z);
        float MY(float yaw) => mirror < 0f ? -yaw : yaw;

        public void Mirror(Action<MapBuilder> side)
        {
            mirror = 1f;
            side(this);
            mirror = -1f;
            side(this);
            mirror = 1f;
        }

        public GameObject Box(string m, Vector3 c, Vector3 s, float yaw = 0f)
            => BoxR(m, c, s, Quaternion.Euler(0f, yaw, 0f));

        public GameObject BoxR(string m, Vector3 c, Vector3 s, Quaternion r)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = m;
            go.transform.SetParent(root, false);
            if (mirror < 0f)
            {
                Vector3 e = r.eulerAngles;
                r = Quaternion.Euler(e.x, -e.y, -e.z);
            }
            go.transform.localPosition = M(c);
            go.transform.localRotation = r;
            go.transform.localScale = s;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat(m);
            onStatic?.Invoke(go);
            return go;
        }

        /// <summary>Box spanning from min to max corner (axis aligned).</summary>
        public GameObject Span(string m, Vector3 min, Vector3 max)
            => Box(m, (min + max) * 0.5f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z)));

        public GameObject Cyl(string m, Vector3 c, float radius, float height)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = m;
            go.transform.SetParent(root, false);
            go.transform.localPosition = M(c);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat(m);
            onStatic?.Invoke(go);
            return go;
        }

        /// <summary>Walkable ramp whose top surface goes from 'from' to 'to'.</summary>
        public GameObject Ramp(string m, Vector3 from, Vector3 to, float width, float thickness = 0.4f)
        {
            Vector3 a = M(from), b = M(to);
            Vector3 d = b - a;
            var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            Vector3 c = (a + b) * 0.5f - rot * Vector3.up * (thickness * 0.5f);
            float saved = mirror;
            mirror = 1f; // positions already mirrored
            var go = BoxR(m, c, new Vector3(width, thickness, d.magnitude), rot);
            mirror = saved;
            return go;
        }

        // No invisible walls in this game: the edges of every map are drops (fall and die) or real, visible walls.

        public void Spawn(int side, Vector3 p, float yaw, string id)
        {
            var go = new GameObject("Spawn_" + side + "_" + id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = M(p);
            go.transform.localRotation = Quaternion.Euler(0f, MY(yaw), 0f);
            go.AddComponent<SpawnPoint>().side = side;
        }

        public void PointLight(Vector3 p, Color c, float range, float intensity)
        {
            var go = new GameObject("light");
            go.transform.SetParent(root, false);
            go.transform.localPosition = M(p);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        /// <summary>Hollow rectangular building with door gaps on +x/-x walls and a walkable roof.</summary>
        public void Shed(string wall, string roof, Vector3 center, Vector3 size, float doorW = 3.2f, float doorH = 3.4f, bool doorsX = true)
        {
            float t = 0.4f, hx = size.x * 0.5f, hz = size.z * 0.5f, h = size.y;
            Vector3 c = center;
            Box(wall, c + new Vector3(0, h * 0.5f, hz - t * 0.5f), new Vector3(size.x, h, t));
            Box(wall, c + new Vector3(0, h * 0.5f, -hz + t * 0.5f), new Vector3(size.x, h, t));
            float seg = (size.z - doorW) * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * (hx - t * 0.5f);
                if (doorsX)
                {
                    Box(wall, c + new Vector3(x, h * 0.5f, hz - seg * 0.5f), new Vector3(t, h, seg));
                    Box(wall, c + new Vector3(x, h * 0.5f, -hz + seg * 0.5f), new Vector3(t, h, seg));
                    Box(wall, c + new Vector3(x, doorH + (h - doorH) * 0.5f, 0), new Vector3(t, h - doorH, doorW));
                }
                else Box(wall, c + new Vector3(x, h * 0.5f, 0), new Vector3(t, h, size.z));
            }
            Box(roof, c + new Vector3(0, h + 0.2f, 0), new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f));
        }

        /// <summary>
        /// Purely visual detail on a box (no collider, no shadow): a smaller box given in METERS in the parent's own
        /// frame (center offset and size), so it follows the parent's rotation and mirroring.
        /// </summary>
        public GameObject Deco(GameObject parent, string m, Vector3 offset, Vector3 size)
        {
            Vector3 ps = parent.transform.localScale;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = m;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = new Vector3(offset.x / ps.x, offset.y / ps.y, offset.z / ps.z);
            go.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat(m);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            onStatic?.Invoke(go);
            return go;
        }

        /// <summary>Shipping container: corrugated box plus corner castings, bottom rails and door-end lock bars.</summary>
        public void Container(string m, Vector3 floorCenter, float yaw)
        {
            const float L = 12.2f, H = 2.6f, W = 2.45f, c = 0.24f;
            var box = Box(m, floorCenter + Vector3.up * 1.3f, new Vector3(L, H, W), yaw);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Deco(box, "metal_dark", new Vector3(sx * (L - c) * 0.5f + sx * 0.015f, sy * (H - c) * 0.5f + sy * 0.015f, sz * (W - c) * 0.5f + sz * 0.015f), Vector3.one * c);
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Deco(box, "metal_dark", new Vector3(0f, -H * 0.5f + 0.09f, sz * (W * 0.5f + 0.02f)), new Vector3(L - 2f * c, 0.16f, 0.06f));
                Deco(box, "metal_dark", new Vector3(0f, H * 0.5f - 0.06f, sz * (W * 0.5f + 0.015f)), new Vector3(L - 2f * c, 0.1f, 0.04f));
            }
            // door end: the seam between the two doors and four vertical lock bars
            Deco(box, "metal_dark", new Vector3(L * 0.5f + 0.02f, 0f, 0f), new Vector3(0.04f, H - 2f * c, 0.05f));
            foreach (float z in new[] { -0.85f, -0.3f, 0.3f, 0.85f })
                Deco(box, "steel", new Vector3(L * 0.5f + 0.05f, 0f, z), new Vector3(0.06f, H - 2f * c - 0.1f, 0.06f));
        }

        /// <summary>Wooden crate with a darker plank frame on its twelve edges.</summary>
        public void Crate(Vector3 floorCenter, float size = 1.2f, float yaw = 0f)
        {
            var box = Box("wood", floorCenter + Vector3.up * size * 0.5f, Vector3.one * size, yaw);
            float f = Mathf.Min(0.16f, size * 0.13f), o = size * 0.5f - f * 0.5f + 0.012f, len = size + 0.024f;
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Deco(box, "wood_dark", new Vector3(0f, a * o, b * o), new Vector3(len, f, f));
                    Deco(box, "wood_dark", new Vector3(a * o, 0f, b * o), new Vector3(f, len, f));
                    Deco(box, "wood_dark", new Vector3(a * o, b * o, 0f), new Vector3(f, f, len));
                }
        }
    }
}

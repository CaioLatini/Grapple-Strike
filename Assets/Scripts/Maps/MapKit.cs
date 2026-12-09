using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Building helpers on top of <see cref="MapBuilder"/>: walls with door and window openings, floors with a stair
    /// hole, gabled roofs, rotated cylinders and decoration without colliders. Mirroring follows the builder.
    /// </summary>
    public static class MapKit
    {
        /// <summary>An opening in a wall: center along the wall, width, bottom and top heights.</summary>
        public struct Hole
        {
            public float c, w, y0, y1;
            public Hole(float c, float w, float y0, float y1) { this.c = c; this.w = w; this.y0 = y0; this.y1 = y1; }
        }

        public static Hole Door(float c, float w = 2.4f, float h = 2.8f, float floor = 0f) => new Hole(c, w, floor - 1f, floor + h);
        public static Hole Window(float c, float w, float sill, float top) => new Hole(c, w, sill, top);

        /// <summary>Wall in the XY plane at depth z, from x0 to x1 and y0 to y1, with openings (centers in x).</summary>
        public static void WallZ(MapBuilder b, string m, float z, float x0, float x1, float y0, float y1, float t, params Hole[] holes)
            => Wall(b, m, false, z, x0, x1, y0, y1, t, holes);

        /// <summary>Wall in the ZY plane at x, from z0 to z1 and y0 to y1, with openings (centers in z).</summary>
        public static void WallX(MapBuilder b, string m, float x, float z0, float z1, float y0, float y1, float t, params Hole[] holes)
            => Wall(b, m, true, x, z0, z1, y0, y1, t, holes);

        static void Wall(MapBuilder b, string m, bool alongZ, float at, float u0, float u1, float y0, float y1, float t, Hole[] holes)
        {
            if (u0 > u1) { float tmp = u0; u0 = u1; u1 = tmp; }
            var list = new List<Hole>(holes ?? new Hole[0]);
            list.Sort((p, q) => p.c.CompareTo(q.c));
            float cur = u0;
            foreach (var h in list)
            {
                float hs = Mathf.Max(u0, h.c - h.w * 0.5f), he = Mathf.Min(u1, h.c + h.w * 0.5f);
                if (he <= hs) continue;
                if (hs > cur + 0.01f) Piece(b, m, alongZ, at, cur, hs, y0, y1, t);
                if (h.y0 > y0 + 0.01f) Piece(b, m, alongZ, at, hs, he, y0, Mathf.Min(h.y0, y1), t);
                if (h.y1 < y1 - 0.01f) Piece(b, m, alongZ, at, hs, he, Mathf.Max(h.y1, y0), y1, t);
                cur = Mathf.Max(cur, he);
            }
            if (u1 > cur + 0.01f) Piece(b, m, alongZ, at, cur, u1, y0, y1, t);
        }

        static void Piece(MapBuilder b, string m, bool alongZ, float at, float u0, float u1, float y0, float y1, float t)
        {
            float u = (u0 + u1) * 0.5f, len = u1 - u0, y = (y0 + y1) * 0.5f, h = y1 - y0;
            if (alongZ) b.Box(m, new Vector3(at, y, u), new Vector3(t, h, len));
            else b.Box(m, new Vector3(u, y, at), new Vector3(len, h, t));
        }

        /// <summary>Floor slab from (x0,z0) to (x1,z1), top at y, with one rectangular hole (for stairs). hole = (x0, z0, x1, z1), or zero for none.</summary>
        public static void Floor(MapBuilder b, string m, float x0, float z0, float x1, float z1, float top, float thick, Vector4 hole = default)
        {
            float y = top - thick * 0.5f;
            if (hole == Vector4.zero)
            {
                b.Span(m, new Vector3(x0, top - thick, z0), new Vector3(x1, top, z1));
                return;
            }
            float hx0 = Mathf.Min(hole.x, hole.z), hx1 = Mathf.Max(hole.x, hole.z), hz0 = Mathf.Min(hole.y, hole.w), hz1 = Mathf.Max(hole.y, hole.w);
            float ax0 = Mathf.Min(x0, x1), ax1 = Mathf.Max(x0, x1), az0 = Mathf.Min(z0, z1), az1 = Mathf.Max(z0, z1);
            if (hz0 > az0) b.Span(m, new Vector3(ax0, top - thick, az0), new Vector3(ax1, top, hz0));
            if (hz1 < az1) b.Span(m, new Vector3(ax0, top - thick, hz1), new Vector3(ax1, top, az1));
            if (hx0 > ax0) b.Span(m, new Vector3(ax0, top - thick, hz0), new Vector3(hx0, top, hz1));
            if (hx1 < ax1) b.Span(m, new Vector3(hx1, top - thick, hz0), new Vector3(ax1, top, hz1));
        }

        /// <summary>Removes the collider: trims, window frames and other details players should not snag on.</summary>
        public static GameObject Decor(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            return go;
        }


        /// <summary>A conquest zone (letter = index: 0 A, 1 B...). Only shown and played in the Conquest mode.</summary>
        public static void Zone(MapBuilder b, int index, Vector3 p, float radius, float height = 5f)
        {
            var go = new GameObject("Zone " + (char)(65 + index));
            go.transform.SetParent(b.root, false);
            go.transform.localPosition = new Vector3(p.x * b.mirror, p.y, p.z);
            var z = go.AddComponent<ConquestZone>();
            z.index = index;
            z.radius = radius;
            z.height = height;
        }

        /// <summary>A box without collider.</summary>
        public static GameObject Trim(MapBuilder b, string m, Vector3 c, Vector3 s, float yaw = 0f) => Decor(b.Box(m, c, s, yaw));

        /// <summary>Cylinder with any rotation (mirrored with the builder).</summary>
        public static GameObject CylR(MapBuilder b, string m, Vector3 c, float r, float h, Quaternion rot)
        {
            var go = b.Cyl(m, c, r, h);
            if (b.mirror < 0f)
            {
                Vector3 e = rot.eulerAngles;
                rot = Quaternion.Euler(e.x, -e.y, -e.z);
            }
            go.transform.localRotation = rot;
            return go;
        }

        /// <summary>
        /// A solid house: body from the ground to 'wallH', a 45° gabled roof (ridge along X when alongX) with its gable
        /// ends filled, and the roof slabs overhanging a little. Returns the ridge height.
        /// </summary>
        public static float House(MapBuilder b, string wall, string roof, Vector3 baseCenter, float sx, float sz, float wallH, bool alongX, float yaw = 0f)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            b.BoxR(wall, baseCenter + Vector3.up * (wallH * 0.5f), new Vector3(sx, wallH, sz), q);
            float span = alongX ? sz : sx, len = alongX ? sx : sz;
            float ridge = span * 0.5f;
            float s = span / Mathf.Sqrt(2f);
            Vector3 top = baseCenter + Vector3.up * wallH;
            Quaternion diamond = q * (alongX ? Quaternion.Euler(45f, 0f, 0f) : Quaternion.Euler(0f, 0f, 45f));
            b.BoxR(wall, top, alongX ? new Vector3(len - 0.02f, s, s) : new Vector3(s, s, len - 0.02f), diamond);
            const float th = 0.32f, over = 0.45f;
            float slab = span * 0.5f * Mathf.Sqrt(2f) + over;
            for (int k = -1; k <= 1; k += 2)
            {
                // each slab lies on one upper face of the diamond
                Vector3 n = alongX ? new Vector3(0f, 1f, k) : new Vector3(k, 1f, 0f);
                n = q * n.normalized;
                Vector3 mid = top + q * (alongX ? new Vector3(0f, ridge * 0.5f, k * span * 0.25f) : new Vector3(k * span * 0.25f, ridge * 0.5f, 0f));
                mid += n * (th * 0.5f);
                Quaternion r = q * (alongX ? Quaternion.Euler(45f * k, 0f, 0f) : Quaternion.Euler(0f, 0f, -45f * k));
                Vector3 size = alongX ? new Vector3(len + over * 2f, th, slab) : new Vector3(slab, th, len + over * 2f);
                b.BoxR(roof, mid, size, r);
            }
            return wallH + ridge;
        }

        /// <summary>Rows of windows on one face of a house (decor only). Face normal = dir (unit, horizontal).</summary>
        public static void FacadeWindows(MapBuilder b, string m, Vector3 faceCenter, Vector3 dir, float faceWidth, int floors, float floorH, float firstSill, int perFloor)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < perFloor; i++)
                {
                    float u = (i + 0.5f) / perFloor - 0.5f;
                    Vector3 p = faceCenter + side * (u * faceWidth * 0.8f) + Vector3.up * (firstSill + f * floorH + 0.75f) + dir * 0.06f;
                    Trim(b, m, p, new Vector3(0.9f, 1.4f, 0.12f), yaw);
                }
        }
    }
}

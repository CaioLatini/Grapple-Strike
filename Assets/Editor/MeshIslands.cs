using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Splits a mesh into islands (groups of triangles connected through shared vertex positions).
    /// Low-poly guns are modeled as separate blocks, so bolts, magazines and pumps usually come out as their own islands.
    /// </summary>
    public static class MeshIslands
    {
        public class Island
        {
            public int index;
            /// <summary>Triangle vertex indices per submesh of the source mesh.</summary>
            public List<int>[] tris;
            public Bounds bounds; // in the space given by toRoot
            public int triCount;
        }

        public static List<Island> Find(Mesh mesh, Matrix4x4 toRoot)
        {
            var v = mesh.vertices;
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;

            int Root(int i)
            {
                while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
                return i;
            }
            void Join(int a, int b)
            {
                a = Root(a);
                b = Root(b);
                if (a != b) parent[b] = a;
            }

            // Flat-shaded meshes duplicate vertices per face: weld by position first.
            float tol = Mathf.Max(1e-6f, mesh.bounds.size.magnitude * 1e-5f);
            var byPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x / tol), Mathf.RoundToInt(v[i].y / tol), Mathf.RoundToInt(v[i].z / tol));
                if (byPos.TryGetValue(key, out int first)) Join(first, i);
                else byPos[key] = i;
            }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) { Join(t[i], t[i + 1]); Join(t[i], t[i + 2]); }
            }

            var map = new Dictionary<int, Island>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int r = Root(t[i]);
                    if (!map.TryGetValue(r, out var isl))
                    {
                        isl = new Island { tris = new List<int>[mesh.subMeshCount], bounds = new Bounds(toRoot.MultiplyPoint3x4(v[t[i]]), Vector3.zero) };
                        for (int k = 0; k < mesh.subMeshCount; k++) isl.tris[k] = new List<int>();
                        map[r] = isl;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        isl.tris[s].Add(t[i + k]);
                        isl.bounds.Encapsulate(toRoot.MultiplyPoint3x4(v[t[i + k]]));
                    }
                    isl.triCount++;
                }
            }

            // Stable order: rear to front, then bottom to top.
            var list = map.Values.OrderBy(i => Mathf.Round(i.bounds.center.z * 500f)).ThenBy(i => Mathf.Round(i.bounds.center.y * 500f)).ThenByDescending(i => i.triCount).ToList();
            for (int i = 0; i < list.Count; i++) list[i].index = i;
            return list;
        }

        /// <summary>Builds a mesh from some islands, with vertices moved to root space and re-centered on 'pivot'. Keeps the submesh/material layout.</summary>
        public static Mesh Extract(Mesh src, IEnumerable<Island> islands, Matrix4x4 toRoot, Vector3 pivot, List<int> usedSubmeshes)
        {
            var v = src.vertices;
            var n = src.normals;
            var uv = src.uv;
            var col = src.colors32;
            var remap = new Dictionary<int, int>();
            var nv = new List<Vector3>();
            var nn = new List<Vector3>();
            var nuv = new List<Vector2>();
            var nc = new List<Color32>();
            var subs = new List<List<int>>();
            Matrix4x4 normalMat = toRoot.inverse.transpose;
            bool flip = toRoot.determinant < 0f;
            var list = islands.ToList();

            usedSubmeshes.Clear();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var outTris = new List<int>();
                foreach (var isl in list)
                {
                    var t = isl.tris[s];
                    for (int i = 0; i < t.Count; i += 3)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int src0 = t[i + (flip ? 2 - k : k)];
                            if (!remap.TryGetValue(src0, out int dst))
                            {
                                dst = nv.Count;
                                remap[src0] = dst;
                                nv.Add(toRoot.MultiplyPoint3x4(v[src0]) - pivot);
                                if (n.Length == v.Length) nn.Add(normalMat.MultiplyVector(n[src0]).normalized);
                                if (uv.Length == v.Length) nuv.Add(uv[src0]);
                                if (col.Length == v.Length) nc.Add(col[src0]);
                            }
                            outTris.Add(dst);
                        }
                    }
                }
                if (outTris.Count == 0) continue;
                usedSubmeshes.Add(s);
                subs.Add(outTris);
            }

            var m = new Mesh();
            m.SetVertices(nv);
            if (nn.Count == nv.Count) m.SetNormals(nn);
            if (nuv.Count == nv.Count) m.SetUVs(0, nuv);
            if (nc.Count == nv.Count) m.SetColors(nc);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            if (nn.Count != nv.Count) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}

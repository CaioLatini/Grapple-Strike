using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Splits a CC0 gun into animated parts (see <see cref="WeaponAnimator"/>) and adds the pieces the models lack.
    /// Islands are identified by index + triangle count (when one does not match, the error lists every island of the model with its position).
    /// All coordinates are millimeters in the weapon's space: X right, Y up, Z forward, origin at the firing hand.
    /// </summary>
    public static class WeaponPartsBuilder
    {
        const string MeshDir = "Assets/Generated/WeaponMeshes";
        const string MatDir = "Assets/Generated/Materials";

        static GameObject root;
        static int weaponId;
        static Mesh src;
        static Matrix4x4 toRoot;
        static Material[] srcMats;
        static List<MeshIslands.Island> islands;
        static HashSet<int> used;
        static Material black, steel, brass, red;

        /// <summary>X center of the biggest block: the real axis of the gun (side levers don't skew it like the full bounds do).</summary>
        public static float AxisX(GameObject inst)
        {
            MeshIslands.Island best = null;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                foreach (var i in MeshIslands.Find(mf.sharedMesh, mf.transform.localToWorldMatrix))
                    if (best == null || i.triCount > best.triCount) best = i;
            return best != null ? best.bounds.center.x : 0f;
        }

        /// <summary>Replaces 'inst' (the imported FBX instance, already placed under 'weaponRoot') with separate animated parts.</summary>
        public static void Split(GameObject weaponRoot, GameObject inst, int id, WeaponSightMount mount)
        {
            if (WeaponDB.Get(id).kind == WeaponKind.Knife) return;
            var filters = inst.GetComponentsInChildren<MeshFilter>();
            if (filters.Length != 1) throw new Exception($"[GrappleStrike] {WeaponDB.Get(id).name}: expected 1 mesh, found {filters.Length}");
            Directory.CreateDirectory(MeshDir);

            root = weaponRoot;
            weaponId = id;
            src = filters[0].sharedMesh;
            toRoot = root.transform.worldToLocalMatrix * filters[0].transform.localToWorldMatrix;
            srcMats = filters[0].GetComponent<MeshRenderer>().sharedMaterials;
            islands = MeshIslands.Find(src, toRoot);
            used = new HashSet<int>();
            black = Mat("wp_black", new Color(0.05f, 0.05f, 0.055f), 0.25f, 0f);
            steel = Mat("wp_steel", new Color(0.62f, 0.64f, 0.67f), 0.65f, 0.6f);
            brass = Mat("wp_brass", new Color(0.86f, 0.64f, 0.24f), 0.6f, 0.5f);
            red = Mat("wp_shell", new Color(0.72f, 0.1f, 0.08f), 0.35f, 0f);

            // Temporary collider so procedural pieces can be placed on the real surface.
            var mc = filters[0].gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = src;
            Physics.SyncTransforms();

            switch (id)
            {
                case WeaponDB.P9: BuildP9(mount); break;
                case WeaponDB.Magnum: BuildMagnum(); break;
                case WeaponDB.AR7: BuildAR7(); break;
                case WeaponDB.R4: BuildR4(); break;
                case WeaponDB.M60: BuildM60(); break;
                case WeaponDB.Shotgun: BuildShotgun(); break;
                case WeaponDB.Sniper: BuildSniper(); break;
            }

            MakePart("Body", Vector3.zero, root.transform, islands.Where(i => !used.Contains(i.index)).ToList());
            Object.DestroyImmediate(inst);
            Debug.Log($"[GrappleStrike] parts {WeaponDB.Get(id).name}: {string.Join(", ", root.GetComponentsInChildren<Transform>().Where(t => t != root.transform).Select(t => t.name).Distinct())}");
        }

        // ======================= weapons =======================

        static void BuildP9(WeaponSightMount mount)
        {
            var slide = Move("Slide", V(0, 38, 45), null, (6, 744), (1, 12), (2, 12), (8, 12));
            Move("Hammer", V(0, 41, -30), null, (0, 18));
            Move("Trigger", V(0, 17, 30), null, (3, 56));
            Cyl(root.transform, V(0, 46.5f, 72), 6.5f, 110, black); // barrel, visible when the slide is back
            var mag = Group("Mag", V(0, 15, 0), null);
            Box(mag, V(0, -38, -13.5f), V(18, 104, 25), steel, V(14.4f, 0, 0));
            Box(mag, V(0, -97, -28.6f), V(23, 7, 36), black, V(14.4f, 0, 0));
            Mark(mag, "MagHold", V(0, -103, -30));
            Mark(root.transform, "Eject", V(15, 50, 35));
            // suppressor screwed on the barrel (stays put while the slide cycles); the muzzle moves to its end
            var muzzle = root.transform.Find("Muzzle");
            if (muzzle != null)
            {
                Vector3 mm = muzzle.localPosition * 1000f;
                const float len = 165f, r = 8.5f; // slim and long
                Cyl(root.transform, V(0, mm.y, mm.z + len * 0.5f - 6f), r, len, black);
                Cyl(root.transform, V(0, mm.y, mm.z - 4f), r + 0.7f, 6f, steel);
                Cyl(root.transform, V(0, mm.y, mm.z + len - 8f), r + 0.7f, 5f, steel);
                muzzle.localPosition += new Vector3(0f, 0f, (len - 6f) * 0.001f);
            }
            if (mount != null)
            {
                // The sights are machined into the slide: they move with it.
                var anchor = new GameObject("SightAnchor").transform;
                anchor.SetParent(slide, false);
                anchor.position = root.transform.position;
                mount.anchor = anchor;
            }
        }

        static void BuildMagnum()
        {
            var crane = Group("Crane", V(-8, 12, 72), null);
            Box(crane, V(-5, 18, 102), V(6, 14, 8), steel);
            var cyl = Move("Cylinder", V(0, 33.5f, 72), crane, (8, 368));
            var rounds = Group("Rounds", V(0, 33.5f, 47), cyl);
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                Vector3 c = V(Mathf.Cos(a) * 13.5f, 33.5f + Mathf.Sin(a) * 13.5f, 0);
                Cyl(rounds, c + V(0, 0, 62), 4.4f, 30, brass);
                Cyl(rounds, c + V(0, 0, 46), 5.4f, 2.4f, brass);
            }
            Move("Hammer", V(0, 37, 28), null, (3, 36));
            Move("Trigger", V(0, 2, 53), null, (4, 52));
            Drop((23, 20), (5, 34)); // open sights (front blade, rear notch): the red dot replaces them
        }

        static void BuildAR7()
        {
            var mag = Move("Mag", V(0, 5, 181), null, (6, 316));
            Mark(mag, "MagHold", V(0, -85, 200));
            Move("Trigger", V(0, 2, 60), null, (2, 68));
            float x = SideX(50, 112);
            Box(root.transform, V(x, 50, 112), V(2.4f, 9, 150), black);
            Cover(V(x + 0.9f, 50, 40), V(2.4f, 7, 145));
            var bolt = Group("Bolt", V(x, 50, 128), null);
            Box(bolt, V(x + 8, 50, 128), V(17, 7, 9), steel);
            Box(bolt, V(x + 17, 50, 125), V(6, 10, 13), steel);
            Mark(bolt, "BoltHold", V(x + 19, 50, 120));
            Mark(root.transform, "Eject", V(x + 4, 53, 142));
        }

        static void BuildR4()
        {
            var mag = Move("Mag", V(0, -20, 50), null, (12, 124));
            Mark(mag, "MagHold", V(0, -130, 62));
            Move("Trigger", V(0, -18, -38), null, (4, 36));
            float x = SideX(26, 15);
            Box(root.transform, V(x, 26, 15), V(1.6f, 16, 57), black);
            Cover(V(x + 0.6f, 26, -12), V(1.6f, 13, 54));
            var charge = Group("Charge", V(0, 53, -126), null);
            Box(charge, V(0, 53, -128), V(46, 7, 9), black);
            Box(charge, V(0, 53, -100), V(10, 6, 60), black);
            Mark(charge, "ChargeHold", V(-22, 53, -128));
            Mark(root.transform, "Eject", V(x + 4, 28, 18));
            Drop((17, 108), (3, 42)); // open sights (front post, rear sight): the red dot replaces them
        }

        static void BuildM60()
        {
            // drum magazine instead of the box: straight down from the receiver, its round faces toward the muzzle and the
            // shooter (seen edge-on from the side)
            Drop((10, 54));
            var mag = Group("Mag", V(0, 35, -30), null);
            Box(mag, V(0, 14, -30), V(30, 46, 44), black);                                     // feed neck
            Piece("Cylinder.fbx", mag, V(0, -52, -30), V(116, 25, 116), black, V(90, 0, 0));   // drum, 116 mm, 50 mm thick
            Piece("Cylinder.fbx", mag, V(0, -52, -30), V(96, 26.5f, 96), steel, V(90, 0, 0));  // inner rim
            Piece("Cylinder.fbx", mag, V(0, -52, -30), V(80, 27.5f, 80), black, V(90, 0, 0));  // face
            Piece("Cylinder.fbx", mag, V(0, -52, -30), V(26, 30, 26), steel, V(90, 0, 0));     // winding hub
            Box(mag, V(0, -52, -59), V(62, 8, 4), black);                                      // hub key, on the rear face
            Mark(mag, "MagHold", V(0, -110, -32));
            Move("Trigger", V(0, 27, -153), null, (2, 36));
            float x = SideX(84, -70);
            Box(root.transform, V(x, 84, -70), V(1.6f, 21, 93), black);
            Cover(V(x + 0.6f, 84, -115), V(1.6f, 17, 90));
            float x2 = SideX(110, -75);
            Box(root.transform, V(x2, 110, -75), V(2f, 7, 136), black);
            var charge = Group("Charge", V(x2, 110, -20), null);
            Box(charge, V(x2 + 9, 110, -20), V(20, 9, 14), steel);
            Box(charge, V(x2 + 20, 110, -20), V(8, 15, 18), black);
            Mark(charge, "ChargeHold", V(x2 + 24, 110, -26));
            Mark(root.transform, "Eject", V(x + 4, 86, -60));
            Drop((15, 108), (1, 42)); // modelled sights (front post, rear sight): replaced by the open sights built on the mount
        }

        static void BuildShotgun()
        {
            var pump = Move("Pump", V(0, 14, 449), null, (6, 516));
            Box(pump, V(16.5f, 14, 307), V(3, 7, 106), steel); // action bars into the receiver
            Box(pump, V(-16.5f, 14, 307), V(3, 7, 106), steel);
            Move("Hammer", V(0, 45, 68), null, (1, 36));
            Move("Trigger", V(0, -2, 110), null, (2, 56));
            float x = SideX(42, 190);
            Box(root.transform, V(x, 42, 190), V(1.6f, 21, 75), black);
            Cover(V(x + 0.6f, 42, 154), V(1.6f, 17, 72));
            Box(root.transform, V(0, -10, 215), V(24, 2, 62), black); // loading gate
            Mark(root.transform, "ShellPort", V(0, -12, 215));
            var shell = Group("Shell", V(0, -60, 200), null);
            Cyl(shell, V(0, -60, 208), 9.5f, 46, red);
            Cyl(shell, V(0, -60, 179), 10f, 14, brass);
            Mark(root.transform, "Eject", V(x + 5, 44, 185));
        }

        static void BuildSniper()
        {
            var bolt = Move("Bolt", V(0, 58.5f, 129), null, (1, 68));
            Cyl(bolt, V(0, 58.5f, 162), 7f, 80, steel);
            Mark(bolt, "BoltHold", V(46, 42, 127));
            Move("Trigger", V(0, 11, 127), null, (0, 44));
            var mag = Group("Mag", V(0, 10, 205), null);
            Box(mag, V(0, -14, 205), V(24, 60, 64), black);
            Box(mag, V(0, -46, 205), V(27, 5, 70), steel);
            Mark(mag, "MagHold", V(0, -52, 205));
            Mark(root.transform, "Eject", V(18, 62, 168));
        }

        // ======================= helpers =======================

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 M(Vector3 mm) => mm * 0.001f;

        static Material Mat(string name, Color c, float smooth, float metal)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        static MeshIslands.Island Pick((int idx, int tris) want)
        {
            MeshIslands.Island found = null;
            if (want.idx < islands.Count && islands[want.idx].triCount == want.tris) found = islands[want.idx];
            else
            {
                var same = islands.Where(i => i.triCount == want.tris && !used.Contains(i.index)).ToList();
                if (same.Count == 1) found = same[0];
            }
            if (found == null)
            {
                foreach (var i in islands)
                    Debug.Log($"[GrappleStrike] island #{i.index} triangles={i.triCount} center={i.bounds.center * 1000f:0} size={i.bounds.size * 1000f:0} mm");
                throw new Exception($"[GrappleStrike] {WeaponDB.Get(weaponId).name}: part #{want.idx} ({want.tris} triangles) not found. The model changed: pick the new part from the island list logged above and update WeaponPartsBuilder.");
            }
            if (!used.Add(found.index)) throw new Exception($"[GrappleStrike] {WeaponDB.Get(weaponId).name}: part #{found.index} used twice.");
            return found;
        }

        /// <summary>Removes islands from the model (they go nowhere).</summary>
        static void Drop(params (int idx, int tris)[] sel)
        {
            foreach (var s in sel) Pick(s);
        }

        /// <summary>Takes islands out of the body and makes them a separate part that rotates/moves around 'pivotMm'.</summary>
        static Transform Move(string name, Vector3 pivotMm, Transform parent, params (int idx, int tris)[] sel)
            => MakePart(name, M(pivotMm), parent != null ? parent : root.transform, sel.Select(Pick).ToList());

        static Transform MakePart(string name, Vector3 pivot, Transform parent, List<MeshIslands.Island> list)
        {
            var subs = new List<int>();
            var mesh = MeshIslands.Extract(src, list, toRoot, pivot, subs);
            mesh.name = "W_" + weaponId + "_" + name;
            string path = MeshDir + "/" + mesh.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = root.transform.TransformPoint(pivot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = subs.Select(s => srcMats[s]).ToArray();
            return go.transform;
        }

        static Transform Group(string name, Vector3 pivotMm, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : root.transform, false);
            t.position = root.transform.TransformPoint(M(pivotMm));
            return t;
        }

        static void Mark(Transform parent, string name, Vector3 posMm) => Group(name, posMm, parent);

        static void Piece(string meshName, Transform parent, Vector3 centerMm, Vector3 scaleMm, Material mat, Vector3 euler)
        {
            var go = new GameObject("piece");
            go.transform.SetParent(parent, false);
            go.transform.position = root.transform.TransformPoint(M(centerMm));
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = M(scaleMm);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(meshName);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Box(Transform parent, Vector3 centerMm, Vector3 sizeMm, Material mat, Vector3 euler = default)
            => Piece("Cube.fbx", parent, centerMm, sizeMm, mat, euler);

        /// <summary>Cylinder along Z.</summary>
        static void Cyl(Transform parent, Vector3 centerMm, float radiusMm, float lengthMm, Material mat)
            => Piece("Cylinder.fbx", parent, centerMm, V(radiusMm * 2f, lengthMm * 0.5f, radiusMm * 2f), mat, V(90f, 0f, 0f));

        /// <summary>Steel bolt seen through the ejection port. It shrinks toward its rear end (rearMm) when the action opens.</summary>
        static void Cover(Vector3 rearMm, Vector3 sizeMm)
        {
            var g = Group("BoltCover", rearMm, null);
            Box(g, rearMm + V(0, 0, sizeMm.z * 0.5f), sizeMm, steel);
        }

        /// <summary>Right-hand surface of the gun (mm) at a given height and depth, measured on the mesh itself.</summary>
        static float SideX(float yMm, float zMm)
        {
            var o = root.transform.TransformPoint(M(V(200, yMm, zMm)));
            if (Physics.Raycast(o, Vector3.left, out var h, 0.4f)) return root.transform.InverseTransformPoint(h.point).x * 1000f;
            throw new Exception($"[GrappleStrike] {WeaponDB.Get(weaponId).name}: no surface at y={yMm} z={zMm}");
        }
    }
}

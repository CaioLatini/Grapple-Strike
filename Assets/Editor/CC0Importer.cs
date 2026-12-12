using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrappleStrike.EditorTools
{
    /// <summary>
    /// Turns the Quaternius CC0 FBX files into game-ready prefabs:
    ///  - weapons: Resources/Weapons/W_{id}.prefab (barrel +Z, origin at the firing hand, Muzzle/GripR/GripL markers,
    ///    WeaponSightMount measured by raycasting the mesh so sights sit on the gun's surface)
    ///  - characters: Resources/Characters/Team0/Team1.prefab with a locomotion Animator.
    /// </summary>
    public static class CC0Importer
    {
        const string Root = "Assets/ThirdParty/Quaternius";
        const string GunDir = Root + "/Guns";
        const string CharDir = Root + "/Characters";

        struct GunSpec
        {
            public int id;
            public string fbx;
            public float length, grip, fore, sightRear, sightFront, sightScale;
            /// <summary>Pistol grip position when it is not at the origin ('grip' also anchors every part coordinate). 0 = same as grip.</summary>
            public float hand;
            /// <summary>Length (m) of a shoulder stock added behind the model when it has none. 0 = keep the model as is.</summary>
            public float stock;
        }

        // grip / fore / sight* are fractions of the length measured from the stock end (0) to the muzzle (1).
        static readonly GunSpec[] Specs =
        {
            new GunSpec { id = WeaponDB.AR7, fbx = "AssaultRifle_2", length = 0.88f, grip = 0.30f, fore = 0.72f, sightRear = 0.50f, sightFront = 0.93f, sightScale = 1f },
            new GunSpec { id = WeaponDB.R4, fbx = "AssaultRifle2_1", length = 0.84f, grip = 0.42f, hand = 0.31f, fore = 0.70f, sightRear = 0.47f, sightScale = 1f },
            new GunSpec { id = WeaponDB.M60, fbx = "AssaultRifle2_3", length = 0.95f, grip = 0.30f, hand = 0.075f, fore = 0.48f, sightRear = 0.42f, sightFront = 0.93f, sightScale = 1.3f, stock = 0.27f },
            new GunSpec { id = WeaponDB.Shotgun, fbx = "Shotgun_1", length = 1.0f, grip = 0.25f, fore = 0.75f, sightRear = 0.36f, sightFront = 0.97f, sightScale = 1f },
            new GunSpec { id = WeaponDB.Sniper, fbx = "SniperRifle_3", length = 1.15f, grip = 0.20f, fore = 0.58f },
            new GunSpec { id = WeaponDB.P9, fbx = "Pistol_4", length = 0.19f, grip = 0.27f, fore = 0.27f, sightRear = 0.08f, sightFront = 0.93f, sightScale = 0.85f },
            new GunSpec { id = WeaponDB.Magnum, fbx = "Revolver_3", length = 0.29f, grip = 0.14f, fore = 0.14f, sightRear = 0.52f, sightScale = 0.85f },
            new GunSpec { id = WeaponDB.Machete, fbx = "Accessories/Bayonet_2", length = 0.44f, grip = 0.16f, fore = 0.16f },
        };

        /// <summary>Rebuilds only the red dot guns (quicker than a full rebuild after changing their sights).</summary>
        public static void RebuildRedDotGuns()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var s in Specs) if (WeaponDB.Get(s.id).sight == SightType.RedDot) BuildGun(s);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Rebuilds some guns only (after changing their parts in WeaponPartsBuilder).</summary>
        public static void RebuildGuns(params int[] ids)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var s in Specs) if (System.Array.IndexOf(ids, s.id) >= 0) BuildGun(s);
            AssetDatabase.SaveAssets();
        }

        public static bool Available => File.Exists(GunDir + "/AssaultRifle_2.fbx") && File.Exists(CharDir + "/Soldier_Male.fbx");

        public static void ImportAll(GSResources res)
        {
            if (!Available)
            {
                Debug.LogWarning("[GrappleStrike] CC0 models not found, using procedural models.");
                return;
            }
            ConfigureImporters();
            Directory.CreateDirectory("Assets/Resources/Weapons");
            Directory.CreateDirectory("Assets/Resources/Characters");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var s in Specs) BuildGun(s);
            var ctrl = BuildController();
            res = AssetDatabase.LoadAssetAtPath<GSResources>("Assets/Resources/GSResources.asset"); // reimports can recreate the instance
            res.characters = new[]
            {
                BuildCharacter("BlueSoldier_Male", "Team0", ctrl),
                BuildCharacter("Soldier_Male", "Team1", ctrl),
            };
            EditorUtility.SetDirty(res);
            AssetDatabase.SaveAssets();
        }

        // ---------------- import settings ----------------

        static void ConfigureImporters()
        {
            foreach (var p in Directory.GetFiles(GunDir, "*.fbx", SearchOption.AllDirectories))
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(p.Replace('\\', '/'));
                if (imp == null) continue;
                if (imp.animationType == ModelImporterAnimationType.None && !imp.importCameras && !imp.importLights && !imp.importAnimation) continue;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importAnimation = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
            }
            foreach (var p in Directory.GetFiles(CharDir, "*.fbx"))
            {
                var path = p.Replace('\\', '/');
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.optimizeGameObjects = false;
                imp.importCameras = false;
                imp.importLights = false;
                var clips = imp.defaultClipAnimations;
                foreach (var c in clips)
                {
                    string shortName = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                    c.name = shortName;
                    c.loopTime = shortName == "Idle" || shortName == "Walk" || shortName == "Walk_Carry";
                }
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        // ---------------- weapons ----------------

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static float Sample(float z, float yFrom, Vector3 dir, bool max)
        {
            float best = float.NaN;
            foreach (float x in new[] { -0.004f, 0f, 0.004f })
            {
                var o = new Vector3(x, yFrom, z);
                if (Physics.Raycast(o, dir, out var h, 10f))
                {
                    if (float.IsNaN(best)) best = h.point.y;
                    else best = max ? Mathf.Max(best, h.point.y) : Mathf.Min(best, h.point.y);
                }
            }
            return best;
        }

        static float Top(Bounds b, float z) => Sample(z, b.max.y + 1f, Vector3.down, true);
        static float Bottom(Bounds b, float z) => Sample(z, b.min.y - 1f, Vector3.up, false);

        static float MaxTop(Bounds b, float z0, float z1, out float argZ)
        {
            float best = float.NegativeInfinity;
            argZ = z0;
            for (float z = z0; z <= z1; z += 0.004f)
            {
                float t = Top(b, z);
                if (!float.IsNaN(t) && t > best) { best = t; argZ = z; }
            }
            return float.IsNegativeInfinity(best) ? b.max.y : best;
        }

        static void BuildGun(GunSpec s)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(GunDir + "/" + s.fbx + ".fbx");
            if (asset == null) { Debug.LogWarning("[GrappleStrike] missing " + s.fbx); return; }

            var root = new GameObject("W_" + s.id);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * asset.transform.localRotation; // muzzle -X -> +Z
            inst.transform.localPosition = Vector3.zero;
            var b = RendererBounds(inst);
            inst.transform.localScale = asset.transform.localScale * (s.length / b.size.z);
            b = RendererBounds(inst);
            inst.transform.localPosition = new Vector3(-WeaponPartsBuilder.AxisX(inst), 0f, 0f);
            b = RendererBounds(inst);

            var cols = new List<MeshCollider>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                cols.Add(mc);
            }
            Physics.SyncTransforms();

            float zMin = b.min.z, len = b.size.z;
            float Z(float f) => zMin + f * len;

            float gz = Z(s.grip);
            float gTop = Top(b, gz), gBot = Bottom(b, gz);
            if (float.IsNaN(gTop)) gTop = b.center.y;
            if (float.IsNaN(gBot)) gBot = b.min.y;
            var grip = new Vector3(0f, Mathf.Lerp(gTop, gBot, 0.45f), gz);

            var hand = grip;
            if (s.hand > 0f)
            {
                float hz = Z(s.hand);
                float hTop = Top(b, hz), hBot = Bottom(b, hz);
                if (!float.IsNaN(hTop) && !float.IsNaN(hBot)) hand = new Vector3(0f, Mathf.Lerp(hTop, hBot, 0.68f), hz);
            }

            float fz = Z(s.fore);
            float fTop = Top(b, fz), fBot = Bottom(b, fz);
            if (float.IsNaN(fTop)) fTop = b.center.y;
            if (float.IsNaN(fBot)) fBot = b.min.y;
            var fore = s.fore == s.grip ? grip + new Vector3(-0.015f, -0.02f, 0.01f) : new Vector3(0f, Mathf.Lerp(fTop, fBot, 0.7f), fz);

            float mz = b.max.z - 0.004f;
            float mTop = Top(b, mz), mBot = Bottom(b, mz);
            var muzzle = new Vector3(0f, float.IsNaN(mTop) || float.IsNaN(mBot) ? b.center.y : (mTop + mBot) * 0.5f, b.max.z);

            WeaponSightMount mount = null;
            var def = WeaponDB.Get(s.id);
            float sc = s.sightScale <= 0f ? 1f : s.sightScale;
            if (def.sight == SightType.Iron)
            {
                float zr = Z(s.sightRear);
                MaxTop(b, Z(Mathf.Max(0f, s.sightFront - 0.06f)), Z(Mathf.Min(1f, s.sightFront + 0.04f)), out float zf);
                float line = MaxTop(b, zr, zf, out _);
                float topR = Top(b, zr), topF = Top(b, zf);
                if (float.IsNaN(topR)) topR = line;
                if (float.IsNaN(topF)) topF = line;
                float y = Mathf.Max(line + 0.004f, topR + 0.013f * sc, topF + 0.016f * sc);
                mount = root.AddComponent<WeaponSightMount>();
                mount.y = y; mount.zRear = zr; mount.zFront = zf; mount.scale = sc;
                mount.riserRear = Mathf.Max(0f, y - 0.013f * sc - topR);
                mount.riserFront = Mathf.Max(0f, y - 0.016f * sc - topF);
            }
            else if (def.sight == SightType.RedDot)
            {
                float zr = Z(s.sightRear);
                // sits on the gun: the open sights modelled ahead of it are removed (WeaponPartsBuilder), so they
                // no longer push it up
                float local = MaxTop(b, zr - 0.025f * sc, zr + 0.025f * sc, out _);
                float y = local + 0.029f * sc;
                mount = root.AddComponent<WeaponSightMount>();
                mount.y = y; mount.zRear = zr; mount.zFront = zr; mount.scale = sc;
                mount.riserRear = Mathf.Max(0f, y - 0.029f * sc - local);
            }

            Transform stock = s.stock > 0f ? BuildStock(root.transform, inst, b, s.stock) : null;

            foreach (var c in cols) Object.DestroyImmediate(c);

            // origin at the firing hand
            inst.transform.localPosition -= grip;
            if (stock != null) stock.localPosition -= grip;
            if (mount != null) { mount.y -= grip.y; mount.zRear -= grip.z; mount.zFront -= grip.z; }
            Mark(root.transform, "Muzzle", muzzle - grip);
            Mark(root.transform, "GripR", hand - grip);
            Mark(root.transform, "GripL", fore - grip);
            WeaponPartsBuilder.Split(root, inst, s.id, mount);

            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            string path = "Assets/Resources/Weapons/W_" + s.id + ".prefab";
            Debug.Log($"[GrappleStrike] CC0 weapon {def.name} <- {s.fbx}  len={len:0.00}m sight={(mount != null ? $"y={mount.y:0.000} zr={mount.zRear:0.000} zf={mount.zFront:0.000} riser={mount.riserRear:0.000}/{mount.riserFront:0.000}" : "-")}");
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Shoulder stock for a model cut off at the pistol grip (M60): neck on the back of the receiver, a straight
        /// comb for the cheek, a lower edge that slopes down to a tall butt plate. Same material as the gun.
        /// </summary>
        static Transform BuildStock(Transform root, GameObject inst, Bounds b, float length)
        {
            float z0 = b.min.z + 0.012f;
            float yT = Top(b, z0), yB = Bottom(b, z0);
            if (float.IsNaN(yT)) yT = b.center.y + 0.03f;
            if (float.IsNaN(yB)) yB = yT - 0.07f;
            float h = Mathf.Clamp(yT - yB, 0.045f, 0.11f);
            var mat = inst.GetComponentInChildren<Renderer>().sharedMaterial;
            var st = new GameObject("Stock").transform;
            st.SetParent(root, false);
            float back = b.min.z;
            void Part(string n, Vector3 c, Vector3 size, float rx = 0f)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = n;
                g.transform.SetParent(st, false);
                g.transform.localPosition = c;
                g.transform.localRotation = Quaternion.Euler(rx, 0f, 0f);
                g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            float w = 0.042f, comb = 0.042f;
            Part("Neck", new Vector3(0f, yT - h * 0.5f, back - 0.03f), new Vector3(w * 0.9f, h * 0.92f, 0.07f));
            Part("Comb", new Vector3(0f, yT - comb * 0.5f - 0.004f, back - length * 0.5f - 0.01f), new Vector3(w, comb, length - 0.02f));
            float drop = 0.075f; // how far the lower edge falls from the neck to the butt
            float lowLen = length - 0.03f;
            float slope = Mathf.Atan2(drop, lowLen) * Mathf.Rad2Deg;
            Part("Belly", new Vector3(0f, yT - comb - 0.022f - drop * 0.5f, back - 0.02f - lowLen * 0.5f), new Vector3(w * 0.96f, 0.05f, lowLen + 0.02f), -slope);
            float buttH = comb + 0.05f + drop + 0.01f;
            Part("Web", new Vector3(0f, yT - buttH * 0.5f, back - length + 0.035f), new Vector3(w, buttH * 0.9f, 0.05f));
            Part("ButtPlate", new Vector3(0f, yT - buttH * 0.5f + 0.002f, back - length - 0.008f), new Vector3(w * 1.12f, buttH + 0.01f, 0.022f));
            return st;
        }

        static void Mark(Transform t, string name, Vector3 p)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.transform.localPosition = p;
        }

        // ---------------- characters ----------------

        static AnimationClip Clip(string fbxPath, string name)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
        }

        static AnimatorController BuildController()
        {
            string src = CharDir + "/Soldier_Male.fbx";
            var idle = Clip(src, "Idle");
            var walk = Clip(src, "Walk");
            var defeat = Clip(src, "Defeat");
            const string path = "Assets/Generated/SoldierAnimator.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 2.5f);
            tree.AddChild(walk, 6.5f);
            var ch = tree.children;
            ch[2].timeScale = 2.2f;
            tree.children = ch;
            var sm = ctrl.layers[0].stateMachine;
            sm.defaultState = loco;
            var d = sm.AddState("Defeat");
            d.motion = defeat;
            Debug.Log($"[GrappleStrike] Animator clips idle={idle != null} walk={walk != null} defeat={defeat != null}");
            return ctrl;
        }

        static GameObject BuildCharacter(string fbx, string outName, AnimatorController ctrl)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CharDir + "/" + fbx + ".fbx");
            var root = new GameObject(outName);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(root.transform, false);
            var b = RendererBounds(inst);
            float s = 1.8f / b.size.y;
            inst.transform.localScale = asset.transform.localScale * s;
            b = RendererBounds(inst);
            inst.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            if (anim.avatar == null) anim.avatar = AssetDatabase.LoadAllAssetsAtPath(CharDir + "/" + fbx + ".fbx").OfType<Avatar>().FirstOrDefault();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            string path = "Assets/Resources/Characters/" + outName + ".prefab";
            Debug.Log($"[GrappleStrike] CC0 character {outName} <- {fbx} scale={s:0.000} avatar={(anim.avatar != null)}");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}

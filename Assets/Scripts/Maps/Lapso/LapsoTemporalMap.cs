using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Builds the "Lapso Temporal" islands from a seed (the match seed in games, a random one in spectator mode, a fixed
    /// one in the editor) and answers the questions the rest of the game asks: gravity at a point, distance to the nearest
    /// island and spawn spots. Nothing is saved in the scene file.
    /// </summary>
    [ExecuteAlways]
    public class LapsoTemporalMap : MonoBehaviour
    {
        public static LapsoTemporalMap Instance { get; private set; }

        /// <summary>Direction of the black hole on the horizon (same as the sky material).</summary>
        public static readonly Vector3 BlackHoleDir = new Vector3(0.75f, 0.05f, 0.66f).normalized;

        /// <summary>Seed shown in the editor Scene view.</summary>
        public const int EditorSeed = 20261203;

        public struct View
        {
            public string name;
            public Vector3 pos;
            public Quaternion rot;
        }

        /// <summary>One island at runtime: its spec, where it is and its cross-section for gravity.</summary>
        public class Island
        {
            public IslandSpec spec;
            public Transform t;
            public Matrix4x4 toLocal;
            public IslandMesh.Profile profile;
            public Vector3 center;
            public float reach; // surface bound + gravity range

            public float Distance(Vector3 p, out Vector3 nearest, out Vector3 normal)
            {
                float d = profile.Distance(toLocal.MultiplyPoint3x4(p), out var n, out var nl);
                nearest = t.TransformPoint(n);
                normal = t.TransformDirection(nl);
                return d;
            }
        }

        /// <summary>Spectator shortcuts: 1-3 = the big island of each level seen standing on it, 4 = the whole map.</summary>
        public readonly List<View> Views = new List<View>();
        public readonly List<Island> Islands = new List<Island>();
        public int Seed { get; private set; }
        public int IslandCount => Islands.Count;
        public int TriangleCount { get; private set; }
        public System.Action OnRebuilt;

        Transform root;
        Material mat;

        void OnEnable()
        {
            Instance = this;
            int seed = EditorSeed;
            if (Application.isPlaying)
            {
                var gs = GameState.Instance;
                seed = gs != null && gs.IsSpawned && !Spectator.Active && gs.mapSeed.Value != 0 ? gs.mapSeed.Value : Random.Range(1, int.MaxValue);
                if (gs != null) gs.mapSeed.OnValueChanged += OnSeedChanged;
            }
            Rebuild(seed);
        }

        void OnDisable()
        {
            if (Application.isPlaying && GameState.Instance != null) GameState.Instance.mapSeed.OnValueChanged -= OnSeedChanged;
            Clear();
            if (Instance == this) Instance = null;
        }

        void OnSeedChanged(int was, int now)
        {
            if (now != 0 && now != Seed && !LobbyPreview.IsPreview(gameObject.scene)) Rebuild(now); // the lobby preview is about to go away
        }

        void Clear()
        {
            Islands.Clear();
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) DestroyImmediate(mf.sharedMesh);
            DestroyImmediate(root.gameObject);
            root = null;
        }

        /// <summary>Throws away the islands and builds the layout of another seed.</summary>
        public void Rebuild(int seed)
        {
            Clear();
            Seed = seed;
            mat = Resources.Load<Material>("Lapso/lapso_surface");
            if (mat == null)
            {
                Debug.LogError("[GrappleStrike] Resources/Lapso/lapso_surface.mat not found: run GrappleStrike > Rebuild Lapso Temporal.");
                return;
            }
            root = new GameObject("Islands (generated)").transform;
            root.SetParent(transform, false);
            root.gameObject.hideFlags = HideFlags.DontSave;

            var themes = new Dictionary<int, LapsoTheme> { { 1, new ThemeJungle() }, { 0, new ThemeSpace() }, { -1, new ThemeHyperpop() } };
            int tris = 0, count = 0;
            foreach (var s in LapsoLayout.Generate(seed))
            {
                var rnd = new System.Random(s.seed);
                var theme = themes[s.level];
                var island = new GameObject(LapsoLayout.LevelName(s.level) + " " + s.shape + " " + s.size + " #" + count).transform;
                island.SetParent(root, false);
                island.gameObject.hideFlags = HideFlags.DontSave;
                // n1 hangs upside down: its playable face looks down
                Quaternion rot = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                if (s.level > 0) rot = Quaternion.Euler(180f, 0f, 0f) * rot;
                island.SetPositionAndRotation(new Vector3(s.pos.x, s.height, s.pos.y), rot);

                var rock = IslandMesh.Build(s, theme, rnd);
                bool spawnIsland = s.size == IslandSize.G && s.level != 0;
                var reserved = new List<Vector3>();
                if (spawnIsland)
                    for (int i = 0; i < LapsoLayout.SpawnSlots; i++)
                    {
                        var sp = LapsoLayout.SpawnSpot(seed, i, rock.outline.MinRadius);
                        reserved.Add(new Vector3(sp.x, sp.y, 1.6f));
                    }

                var kit = new MeshKit(true);
                float faceY = s.shape == IslandShape.Retangular ? LapsoLayout.Thickness(s.size) * 0.5f : 0f;
                kit.With(new Vector3(0f, faceY, 0f), Quaternion.identity, () => theme.Decorate(kit, s, rock.outline, rnd, false, reserved));
                if (s.shape == IslandShape.Retangular)
                    kit.With(new Vector3(0f, -faceY, 0f), Quaternion.Euler(180f, 0f, 0f), () => theme.Decorate(kit, s, rock.outline, rnd, true));

                // the playable face has normal friction; the cone of the triangular islands is almost frictionless
                Part(island, "Face", rock.face, true, 1f);
                Part(island, "Rock", rock.body, true, s.shape == IslandShape.Triangular ? PhysicsRules.ConeFriction : 1f);
                if (kit.Triangles > 0) Part(island, "Props", kit.ToMesh("props"), true, 1f);
                if (kit.Soft.Triangles > 0) Part(island, "Decor", kit.Soft.ToMesh("decor"), false, 1f);
                tris += rock.face.triangles.Length / 3 + rock.body.triangles.Length / 3 + kit.Triangles + kit.Soft.Triangles;

                float range = s.size == IslandSize.G ? PhysicsRules.BigHalfRange : PhysicsRules.SmallHalfRange;
                Islands.Add(new Island
                {
                    spec = s,
                    t = island,
                    toLocal = island.worldToLocalMatrix,
                    profile = rock.profile,
                    center = island.position,
                    reach = rock.profile.bound + range,
                });
                count++;
            }
            TriangleCount = tris;
            BuildViews();
            Physics.SyncTransforms();
            if (Application.isPlaying) ConquestZone.PlaceLapso(this); // only shown in the Conquest mode
            OnRebuilt?.Invoke();
        }

        void Part(Transform parent, string name, Mesh mesh, bool collider, float friction)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) return;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (friction < 0.999f) go.AddComponent<SurfaceFriction>().friction = friction;
        }

        // ======================= gravity & distances =======================

        /// <summary>
        /// Gravity at a point. Only the flat playable faces pull: the face of the n1 and n-1 islands and both faces of the
        /// n0 discs. The pull is straight into the face, inside the column right over it (its outline plus a small margin),
        /// full near the ground and half a little farther out. Beside an island (its rocky sides and the cone under the
        /// n1/n-1 faces) and outside every range there is no gravity at all.
        /// </summary>
        public Vector3 GravityAt(Vector3 p)
        {
            Island best = null;
            float bestD = float.MaxValue;
            Vector3 bestDir = Vector3.zero;
            foreach (var isl in Islands)
            {
                if ((p - isl.center).sqrMagnitude > isl.reach * isl.reach) continue;
                Vector3 q = isl.toLocal.MultiplyPoint3x4(p); // island space: the playable face looks up (+Y)
                float edge = isl.profile.outline.RadiusAt(Mathf.Atan2(q.z, q.x)) + PhysicsRules.FaceGravityMargin;
                if (q.x * q.x + q.z * q.z > edge * edge) continue; // beside the island
                bool rect = isl.spec.shape == IslandShape.Retangular;
                float faceY = rect ? LapsoLayout.Thickness(isl.spec.size) * 0.5f : 0f;
                float d = q.y - faceY;
                Vector3 dir = -isl.t.up;
                if (rect && q.y < 0f) { d = -faceY - q.y; dir = isl.t.up; } // under the disc: its bottom face
                bool big = isl.spec.size == IslandSize.G;
                if (d < -PhysicsRules.FaceGravityDepth || d > (big ? PhysicsRules.BigHalfRange : PhysicsRules.SmallHalfRange)) continue;
                d = Mathf.Max(0f, d);
                if (d >= bestD) continue;
                best = isl; bestD = d; bestDir = dir;
            }
            if (best == null) return Vector3.zero;
            bool g = best.spec.size == IslandSize.G;
            float strength = PhysicsRules.NormalGravity * (g ? 1f : PhysicsRules.SmallStrength);
            if (bestD > (g ? PhysicsRules.BigFullRange : PhysicsRules.SmallFullRange)) strength *= 0.5f;
            return bestDir * strength;
        }

        /// <summary>Half size of the map box (m): 500 x 500 across, from the bottom of n-1 (-200) to the top of n1 (+200).</summary>
        public static Vector3 MapHalfExtents => new Vector3(LapsoLayout.MapSize * 0.5f, Mathf.Max(LapsoLayout.BandN1.y, -LapsoLayout.BandNm1.x), LapsoLayout.MapSize * 0.5f);

        /// <summary>How far a point is outside the map box (0 inside). This is the drift limit.</summary>
        public static float DistanceOutsideMap(Vector3 p)
        {
            Vector3 h = MapHalfExtents;
            Vector3 o = new Vector3(Mathf.Max(0f, Mathf.Abs(p.x) - h.x), Mathf.Max(0f, Mathf.Abs(p.y) - h.y), Mathf.Max(0f, Mathf.Abs(p.z) - h.z));
            return o.magnitude;
        }

        /// <summary>Distance from a point to the nearest island surface.</summary>
        public float DistanceToNearest(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var isl in Islands)
            {
                float rough = Vector3.Distance(p, isl.center) - isl.profile.bound;
                if (rough >= best) continue;
                best = Mathf.Min(best, isl.Distance(p, out _, out _));
            }
            return best;
        }

        // ======================= spawns & views =======================

        /// <summary>Team side 0 spawns on the big island of n1 (upside down), side 1 on the big island of n-1.</summary>
        public static int SpawnLevel(int side) => side == 0 ? 1 : -1;

        Island Big(int level)
        {
            foreach (var isl in Islands) if (isl.spec.level == level && isl.spec.size == IslandSize.G) return isl;
            return null;
        }

        /// <summary>Center of the big island of a level (world).</summary>
        public Vector3 BigCenter(int level)
        {
            var isl = Big(level);
            return isl != null ? isl.t.position : Vector3.zero;
        }

        public Vector3 SpawnPose(int side, int i, out Quaternion rot)
        {
            var isl = Big(SpawnLevel(side));
            if (isl == null) { rot = Quaternion.identity; return Vector3.up * 30f; }
            var sp = LapsoLayout.SpawnSpot(Seed, i % LapsoLayout.SpawnSlots, isl.profile.outline.MinRadius);
            Vector3 pos = isl.t.TransformPoint(new Vector3(sp.x, 0.08f, sp.y));
            Vector3 up = isl.t.up; // the face normal: world down on n1
            Vector3 toCenter = Vector3.ProjectOnPlane(isl.t.position - pos, up);
            rot = Quaternion.LookRotation(toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : isl.t.forward, up);
            return pos;
        }

        /// <summary>
        /// Conquest zone k of Lapso (0..3) on the big n0 disc: A and B on its top face, C and D on its bottom face
        /// (crossed with A/B, so the two pairs are not one over the other). Placed on whatever stands there.
        /// </summary>
        public bool ConquestPoint(int k, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            var isl = Big(0);
            if (isl == null || k < 0 || k > 3) return false;
            float r = isl.profile.outline.MinRadius * 0.48f;
            float faceY = LapsoLayout.Thickness(isl.spec.size) * 0.5f;
            bool top = k < 2;
            float s = k % 2 == 0 ? -1f : 1f;
            Vector3 local = top ? new Vector3(s * r, faceY, 0f) : new Vector3(0f, -faceY, s * r);
            Vector3 up = top ? isl.t.up : -isl.t.up;
            Vector3 p = isl.t.TransformPoint(local);
            // drop onto the props (rocks, ruins) standing on the face
            if (Physics.Raycast(p + up * 12f, -up, out var hit, 14f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) p = hit.point;
            pos = p + up * 0.02f;
            Vector3 fwd = Vector3.ProjectOnPlane(isl.t.position - pos, up);
            rot = Quaternion.LookRotation(fwd.sqrMagnitude > 0.01f ? fwd.normalized : isl.t.forward, up);
            return true;
        }

        void BuildViews()
        {
            Views.Clear();
            foreach (int level in new[] { 1, 0, -1 })
            {
                var isl = Big(level);
                if (isl == null) continue;
                Vector3 up = level > 0 ? Vector3.down : Vector3.up;
                float face = level == 0 ? LapsoLayout.ThicknessG * 0.5f : 0f;
                Vector3 center = isl.t.position + up * face;
                Vector3 from = center + new Vector3(-24f, 0f, -18f) + up * 9f;
                Vector3 look = center + up * 4f;
                Views.Add(new View { name = "Ilha G do " + LapsoLayout.LevelName(level), pos = from, rot = Quaternion.LookRotation(look - from, up) });
            }
            Vector3 over = -BlackHoleDir * 640f + Vector3.up * 110f; // far enough to see all three levels (400 m tall)
            Views.Add(new View { name = "Mapa inteiro", pos = over, rot = Quaternion.LookRotation(new Vector3(0f, -5f, 0f) - over, Vector3.up) });
        }
    }
}

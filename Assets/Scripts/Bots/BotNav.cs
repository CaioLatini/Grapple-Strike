using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Builds a NavMesh at runtime from the map's colliders (host only, once per map load) and answers path queries.
    /// The play area is taken from the map's invisible clip walls.
    /// Lapso Temporal: bots stay on the level they spawn on. The NavMesh covers n-1 as it is and a copy of n1 turned
    /// upside down (see <see cref="FrameFor"/>), so n1 bots walk its faces as if they were floors.
    /// </summary>
    public static class BotNav
    {
        static NavMeshDataInstance instance;
        // what the mesh was built for: scene handle + Lapso seed (checked by every bot every frame, so no strings)
        static Scene builtScene;
        static int builtSeed;
        static Bounds area;
        public static bool Ready => instance.valid && builtScene == SceneManager.GetActiveScene() && builtSeed == CurrentSeed;

        static int CurrentSeed
        {
            get { var lapso = LapsoTemporalMap.Instance; return lapso != null ? lapso.Seed : 0; }
        }

        /// <summary>World -> bot-space for a bot on n1 of Lapso Temporal: turned upside down and moved far up.</summary>
        static readonly Matrix4x4 N1Frame = Matrix4x4.Translate(new Vector3(0f, 1000f, 0f)) * Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f));

        /// <summary>Frame a bot thinks in: upright everywhere except on n1 of Lapso Temporal.</summary>
        public static Matrix4x4 FrameFor(Vector3 bodyUp) =>
            LapsoTemporalMap.Instance != null && Vector3.Dot(bodyUp, Vector3.down) > 0.5f ? N1Frame : Matrix4x4.identity;

        public static void EnsureBuilt()
        {
            if (Ready) return;
            if (instance.valid) instance.Remove();
            var t0 = Time.realtimeSinceStartup;
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.8f;
            settings.agentSlope = 45f;
            settings.agentClimb = 0.45f;
            settings.minRegionArea = 3f;
            settings.overrideVoxelSize = true;
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();

            if (LapsoTemporalMap.Instance != null)
            {
                settings.voxelSize = 0.3f;
                float half = LapsoLayout.MapSize * 0.5f + 20f;
                // bots only walk on the big island of their level: a slab around its face (cone below, props above)
                var low = new Bounds(new Vector3(0f, LapsoLayout.LevelY(-1) - 2f, 0f), new Vector3(half * 2f, 44f, half * 2f));
                var high = new Bounds(new Vector3(0f, LapsoLayout.LevelY(1) + 2f, 0f), new Vector3(half * 2f, 44f, half * 2f));
                NavMeshBuilder.CollectSources(low, Layers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                var upper = new List<NavMeshBuildSource>();
                NavMeshBuilder.CollectSources(high, Layers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, upper);
                foreach (var s in upper)
                {
                    var c = s;
                    c.transform = N1Frame * s.transform;
                    sources.Add(c);
                }
                area = low;
                area.Encapsulate(TransformBounds(high, N1Frame));
            }
            else
            {
                settings.voxelSize = 0.18f;
                area = ComputeArea();
                NavMeshBuilder.CollectSources(area, Layers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            }

            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            instance = NavMesh.AddNavMeshData(data);
            builtScene = SceneManager.GetActiveScene();
            builtSeed = CurrentSeed;
            Debug.Log($"[GrappleStrike] Bot NavMesh built for {SceneManager.GetActiveScene().name} seed {builtSeed}: {sources.Count} sources in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
        }

        static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var r = new Bounds(m.MultiplyPoint3x4(b.min), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                r.Encapsulate(m.MultiplyPoint3x4(c));
            }
            return r;
        }

        /// <summary>
        /// The area the navmesh covers: around every spawn point (the maps have no invisible walls to mark their edge),
        /// 40 m beyond them sideways, from 15 m below the lowest to 60 m above the highest.
        /// </summary>
        static Bounds ComputeArea()
        {
            bool any = false;
            var b = new Bounds();
            foreach (var s in Object.FindObjectsByType<SpawnPoint>())
            {
                if (!any) { b = new Bounds(s.transform.position, Vector3.zero); any = true; }
                else b.Encapsulate(s.transform.position);
            }
            if (!any) return new Bounds(Vector3.zero, new Vector3(200f, 200f, 200f));
            var min = b.min - new Vector3(40f, 15f, 40f);
            var max = b.max + new Vector3(40f, 60f, 40f);
            b.SetMinMax(min, max);
            return b;
        }

        public static bool Sample(Vector3 p, out Vector3 onMesh, float radius = 3f)
        {
            if (NavMesh.SamplePosition(p, out var hit, radius, NavMesh.AllAreas)) { onMesh = hit.position; return true; }
            onMesh = p;
            return false;
        }

        /// <summary>Path query. With allowPartial, an unreachable goal returns the path to the closest reachable point.</summary>
        public static bool Path(Vector3 from, Vector3 to, NavMeshPath path, bool allowPartial = false)
        {
            if (!Ready) return false;
            if (!Sample(from, out var a, 3f) || !Sample(to, out var b, 6f)) return false;
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) || path.corners.Length == 0) return false;
            return path.status == NavMeshPathStatus.PathComplete || (allowPartial && path.status == NavMeshPathStatus.PathPartial);
        }

        /// <summary>Random reachable point near 'around'.</summary>
        public static bool RandomReachable(Vector3 around, float radius, NavMeshPath scratch, out Vector3 point)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 p = around + new Vector3(r.x, Random.Range(-6f, 10f), r.y);
                if (!area.Contains(new Vector3(p.x, area.center.y, p.z))) continue;
                if (Sample(p, out var m, 8f) && Path(around, m, scratch)) { point = m; return true; }
            }
            point = around;
            return false;
        }
    }
}

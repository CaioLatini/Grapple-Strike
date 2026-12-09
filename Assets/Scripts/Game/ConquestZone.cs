using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// State of up to 4 conquest zones, replicated by the host. owner: -1 nobody, 0/1 team. capture: -100..100,
    /// signed toward the team taking it (-100 = team 0 owns it completely, +100 = team 1).
    /// </summary>
    public struct ZoneNet : INetworkSerializeByMemcpy
    {
        public sbyte o0, o1, o2, o3;
        public sbyte c0, c1, c2, c3;
        public byte count;

        public int Owner(int i) => i == 0 ? o0 : i == 1 ? o1 : i == 2 ? o2 : o3;
        public int Capture(int i) => i == 0 ? c0 : i == 1 ? c1 : i == 2 ? c2 : c3;

        public void Set(int i, int owner, int capture)
        {
            sbyte o = (sbyte)owner, c = (sbyte)Mathf.Clamp(capture, -100, 100);
            switch (i)
            {
                case 0: o0 = o; c0 = c; break;
                case 1: o1 = o; c1 = c; break;
                case 2: o2 = o; c2 = c; break;
                default: o3 = o; c3 = c; break;
            }
        }

        public static ZoneNet Empty(int count)
        {
            var z = new ZoneNet { count = (byte)count };
            for (int i = 0; i < 4; i++) z.Set(i, -1, 0);
            return z;
        }
    }

    /// <summary>
    /// A conquest point (A, B, C... on the map, only the middle one is played, see MainIndex): a disc on the ground. Stand inside it with no enemy around to take it. The host
    /// runs the capture (GameState); this component only knows its shape and draws the ring and the flag in the
    /// owner's color. Hidden outside the Conquest mode.
    /// </summary>
    public class ConquestZone : MonoBehaviour
    {
        public static readonly List<ConquestZone> All = new List<ConquestZone>();

        public int index;
        public float radius = 6f;
        public float height = 5f;

        /// <summary>Seconds to take a neutral zone alone (twice that for an enemy one: it is neutralized first).</summary>
        public const float CaptureTime = 7f;

        Transform visual;
        Renderer ring, flag;
        Color shown = new Color(-1f, 0f, 0f);

        public char Letter => (char)('A' + index);
        public Vector3 Up => transform.up;

        public static ConquestZone Get(int i)
        {
            foreach (var z in All) if (z != null && z.index == i) return z;
            return null;
        }

        /// <summary>
        /// Conquest is played on ONE point: the zone nearest to the middle of all the map's zones (B on the maps with
        /// A, B and C). Every machine works it out the same way from the zone positions, so nothing extra is sent.
        /// </summary>
        public static int MainIndex
        {
            get
            {
                Vector3 mid = Vector3.zero;
                int n = 0;
                foreach (var z in All) if (z != null && z.index < 4) { mid += z.transform.position; n++; }
                if (n == 0) return -1;
                mid /= n;
                int best = -1;
                float bestD = float.MaxValue;
                foreach (var z in All)
                {
                    if (z == null || z.index >= 4) continue;
                    float d = (z.transform.position - mid).sqrMagnitude;
                    if (d < bestD - 0.01f || (Mathf.Abs(d - bestD) <= 0.01f && z.index < best)) { bestD = d; best = z.index; }
                }
                return best;
            }
        }

        /// <summary>Whether a zone is the one being played (see MainIndex).</summary>
        public static bool IsActive(int i) => i == MainIndex;

        public static int Count
        {
            get
            {
                int n = 0;
                foreach (var z in All) if (z != null) n = Mathf.Max(n, z.index + 1);
                return Mathf.Min(n, 4);
            }
        }

        public bool Contains(Vector3 p)
        {
            Vector3 d = p - transform.position;
            float h = Vector3.Dot(d, transform.up);
            if (h < -1.5f || h > height) return false;
            return (d - transform.up * h).sqrMagnitude <= radius * radius;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        void Start() => BuildVisual();

        void BuildVisual()
        {
            if (visual != null) return;
            visual = new GameObject("ZoneVisual").transform;
            visual.SetParent(transform, false);
            var ringGo = Prim.Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(radius * 2f, 0.02f, radius * 2f), MatCache.Additive(new Color(0.5f, 0.5f, 0.5f, 1f)), default, "Ring");
            ring = ringGo.GetComponent<Renderer>();
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pole = Prim.Part(visual, PrimitiveType.Cylinder, new Vector3(0f, 2.5f, 0f), new Vector3(0.12f, 2.5f, 0.12f), MatCache.Flat(new Color(0.75f, 0.75f, 0.78f), 0.6f, 0.7f), default, "Pole");
            var flagGo = Prim.Part(visual, PrimitiveType.Cube, new Vector3(0.75f, 4.4f, 0f), new Vector3(1.4f, 0.9f, 0.05f), new Material(MatCache.Flat(Color.white, 0.2f)), default, "Flag");
            flag = flagGo.GetComponent<Renderer>();
        }

        public static Color OwnerColor(int owner) => owner == 0 || owner == 1 ? AvatarVisuals.TeamColor(owner) : new Color(0.85f, 0.85f, 0.85f);

        void Update()
        {
            var gs = GameState.Instance;
            bool on = gs != null && gs.Mode == GameMode.Conquista && gs.InMatch && IsActive(index);
            if (visual == null) BuildVisual();
            if (visual.gameObject.activeSelf != on) visual.gameObject.SetActive(on);
            if (!on) return;
            var z = gs.zones.Value;
            int owner = z.Owner(index);
            float cap = z.Capture(index) / 100f;
            Color c = OwnerColor(owner);
            // while being taken, the ring blends toward the color of the team taking it
            if (Mathf.Abs(cap) > 0.001f && (owner < 0 || (owner == 0) != (cap < 0f)))
                c = Color.Lerp(c, OwnerColor(cap < 0f ? 0 : 1), Mathf.Abs(cap));
            if (c != shown)
            {
                shown = c;
                ring.material.SetColor("_TintColor", c * 0.22f);
                flag.material.color = c;
            }
            flag.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2f + index) * 8f, 0f);
        }

        /// <summary>The 4 zones of Lapso Temporal, on the big n0 disc (A and B on its top face, C and D underneath).</summary>
        public static void PlaceLapso(LapsoTemporalMap lapso)
        {
            for (int i = 0; i < 4; i++)
            {
                var z = Get(i);
                if (!lapso.ConquestPoint(i, out Vector3 pos, out Quaternion rot))
                {
                    if (z != null) Destroy(z.gameObject);
                    continue;
                }
                if (z == null)
                {
                    var go = new GameObject("Zone " + (char)('A' + i));
                    go.transform.SetParent(lapso.transform, false);
                    z = go.AddComponent<ConquestZone>();
                    z.index = i;
                    z.radius = 6.5f;
                }
                z.transform.SetPositionAndRotation(pos, rot);
            }
        }
    }
}

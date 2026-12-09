using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// Draws the grappling wires (owner: local hook data; everyone else: replicated state) and the reel sound.
    /// The character carries two launchers, one on each hip, so two wires leave together and bite side by side;
    /// the gameplay is still a single hook.
    /// </summary>
    public class RopeRenderer : MonoBehaviour
    {
        PlayerAvatar av;
        LineRenderer line, line2;
        Transform tip, tip2;
        /// <summary>Distance between the two hooks where they bite (m).</summary>
        const float TipSpread = 0.22f;
        AudioSource reelSrc;
        byte prev;
        float changed;
        const int N = 14;
        readonly Vector3[] pts = new Vector3[N];

        LineRenderer MakeLine(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = MatCache.Line();
            l.positionCount = N;
            l.startWidth = 0.025f;
            l.endWidth = 0.035f;
            l.startColor = l.endColor = new Color(0.15f, 0.15f, 0.17f);
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.useWorldSpace = true;
            l.enabled = false;
            return l;
        }

        Transform MakeTip(string name)
        {
            var t = Prim.Part(transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.08f, 0.08f, 0.2f), MatCache.Flat(new Color(0.6f, 0.62f, 0.65f), 0.7f, 0.8f), default, name);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var col = t.GetComponent<Collider>();
            if (col != null) Destroy(col);
            t.SetActive(false);
            return t.transform;
        }

        public void Init(PlayerAvatar a)
        {
            av = a;
            line = MakeLine("RopeR");
            line2 = MakeLine("RopeL");
            tip = MakeTip("HookTipR");
            tip2 = MakeTip("HookTipL");

            reelSrc = gameObject.AddComponent<AudioSource>();
            reelSrc.clip = Sfx.Get("gas");
            reelSrc.loop = true;
            reelSrc.volume = 0f;
            reelSrc.pitch = 1.6f;
            if (av.IsLocalHuman) reelSrc.spatialBlend = 0f;
            else SoundRange.Apply(reelSrc, SoundRange.Reel);
            reelSrc.dopplerLevel = 0f;
            reelSrc.Play();
        }

        /// <summary>Where a wire leaves: the hip launchers (side -1 = left, +1 = right); in first person, just under the view.</summary>
        Vector3 Origin(int side)
        {
            var rig = CameraRig.Instance;
            if (av.IsLocalHuman && rig != null && av.alive.Value && !av.Knocked)
                return rig.transform.position + rig.transform.rotation * new Vector3(0.14f * side, -GrappleTuning.I.ropeOriginDrop, 0.3f);
            var o = side < 0 ? av.visuals.hookOriginL : av.visuals.hookOriginR;
            return o != null ? o.position : transform.position + Vector3.up + transform.right * (0.27f * side);
        }

        void LateUpdate()
        {
            if (av == null || !av.IsSpawned) return;
            bool local = av.IsOwner;
            HookNet st = local ? av.hooks.ToNet() : av.hookNet.Value;
            bool alive = av.alive.Value;
            var state = (GrappleHooks.State)st.state;
            Vector3 origin = Origin(1), origin2 = Origin(-1);
            if (st.state != prev)
            {
                changed = Time.time;
                prev = st.state;
                if (!av.IsLocalHuman && alive)
                {
                    if (state == GrappleHooks.State.Flying) AudioPool.Play3D("hook_fire", origin, 0.7f, 0.08f, SoundRange.Hook);
                    else if (state == GrappleHooks.State.Attached) AudioPool.Play3D("hook_attach", st.point, 0.8f, 0.1f, SoundRange.Hook);
                }
            }
            bool pulling = alive && (st.flags & 1) != 0;
            reelSrc.volume = Mathf.MoveTowards(reelSrc.volume, pulling ? (av.IsLocalHuman ? 0.18f : 0.5f) : 0f, Time.deltaTime * 4f);

            if (!alive || state == GrappleHooks.State.Idle || KillReplay.Hiding)
            {
                line.enabled = line2.enabled = false;
                tip.gameObject.SetActive(false);
                tip2.gameObject.SetActive(false);
                return;
            }

            var h = local ? av.hooks.hook : null;
            float dist = Mathf.Max(0.01f, Vector3.Distance(origin, st.point));
            float progress = 1f;
            if (state == GrappleHooks.State.Flying)
                progress = h != null ? Mathf.Clamp01(h.t / Mathf.Max(0.001f, h.travelTime)) : Mathf.Clamp01((Time.time - changed) * av.hooks.hookSpeed / dist);
            else if (state == GrappleHooks.State.Retracting)
                progress = 1f - Mathf.Clamp01((Time.time - changed) / 0.15f);

            // the two hooks bite side by side, across the wire direction
            Vector3 mid = (origin + origin2) * 0.5f;
            Vector3 side = Vector3.Cross((st.point - mid).normalized, transform.up);
            if (side.sqrMagnitude < 0.01f) side = transform.right;
            side.Normalize();
            float wave = state == GrappleHooks.State.Attached ? 0f : 0.18f * (1f - progress * 0.7f);
            Draw(line, tip, origin, st.point + side * (TipSpread * 0.5f), progress, wave, 0f);
            Draw(line2, tip2, origin2, st.point - side * (TipSpread * 0.5f), progress, wave, 1.7f);
        }

        void Draw(LineRenderer l, Transform t, Vector3 origin, Vector3 point, float progress, float wave, float phase)
        {
            Vector3 end = Vector3.Lerp(origin, point, progress);
            Vector3 dir = (end - origin).normalized;
            Vector3 perp = Vector3.Cross(dir, Vector3.up);
            if (perp.sqrMagnitude < 0.01f) perp = Vector3.right;
            perp.Normalize();
            for (int i = 0; i < N; i++)
            {
                float u = i / (float)(N - 1);
                Vector3 p = Vector3.Lerp(origin, end, u);
                p += perp * (Mathf.Sin(u * Mathf.PI * 3f + Time.time * 40f + phase) * wave * Mathf.Sin(u * Mathf.PI));
                pts[i] = p;
            }
            l.SetPositions(pts);
            l.enabled = true;
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(end, dir.sqrMagnitude > 0f ? Quaternion.LookRotation(dir) : Quaternion.identity);
        }
    }
}

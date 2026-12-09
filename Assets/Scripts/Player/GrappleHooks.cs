using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    public struct HookNet : INetworkSerializable, System.IEquatable<HookNet>
    {
        public byte state;   // GrappleHooks.State
        public byte flags;   // bit0 = pulling
        public Vector3 point;
        public ulong target; // NetworkObjectId + 1 of the player the hook is stuck in (0 = none)

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref state);
            s.SerializeValue(ref flags);
            s.SerializeValue(ref point);
            s.SerializeValue(ref target);
        }

        public bool Equals(HookNet o) => state == o.state && flags == o.flags && point == o.point && target == o.target;
    }

    /// <summary>
    /// Single grappling hook on X (hold to stay attached), fired at the center of the crosshair.
    /// Limited by charges (default 3) that recharge over time (default 6 s each).
    /// On attach it PULLS you toward the anchor and only ever adds speed (up to speed-at-attach + bonus);
    /// the rope constraint redirects outward velocity into the tangent instead of absorbing it.
    /// All numbers live in <see cref="GrappleTuning"/>.
    /// </summary>
    public class GrappleHooks : MonoBehaviour
    {
        public enum State : byte { Idle = 0, Flying = 1, Attached = 2, Retracting = 3 }

        public class Hook
        {
            public State state;
            public Vector3 point;
            public float t;
            public float travelTime;
            public float ropeLength;
            public bool miss;
            public float pullTarget; // m/s
            public PlayerAvatar target; // hook stuck in a player (follows them); null = world
            public Vector3 targetLocal;
        }

        /// <summary>Damage of the hook when it hits a player (the host applies it).</summary>
        public const int PlayerDamage = 20;
        /// <summary>Speed multiplier of a player with an enemy hook stuck in them.</summary>
        public const float HookedSpeedMul = 0.8f;

        public readonly Hook hook = new Hook();

        [System.NonSerialized] public bool pulling;
        [System.NonSerialized] public Transform aim;

        public System.Action OnFire, OnAttach, OnRelease, OnEmpty;
        /// <summary>The hook reached a player (owner side).</summary>
        public System.Action<PlayerAvatar> OnHitPlayer;

        static GrappleTuning T => GrappleTuning.I;
        public float range => T.range;
        public float hookSpeed => T.hookSpeed;

        SourceMovement mv;
        PlayerAvatar self;
        bool prevHeld;
        Vector3 pendingImpulse;
        int charges = -1;
        readonly List<float> timers = new List<float>();

        public bool Attached => hook.state == State.Attached;
        public bool AnyAttached => Attached;
        public int MaxCharges => Mathf.Max(1, T.charges);
        public int Charges => charges < 0 ? MaxCharges : Mathf.Min(charges, MaxCharges);
        public IReadOnlyList<float> RechargeTimers => timers;

        void Awake()
        {
            mv = GetComponent<SourceMovement>();
            self = GetComponent<PlayerAvatar>();
        }

        public void SetInput(bool held)
        {
            if (held && !prevHeld) TryFire();
            if (!held && prevHeld) Release();
            prevHeld = held;
        }

        void TryFire()
        {
            if (aim == null) return;
            if (hook.state == State.Flying || hook.state == State.Attached) return;
            if (Charges <= 0) { OnEmpty?.Invoke(); return; }
            var t = T;
            Vector3 origin = aim.position;
            Vector3 dir = aim.forward;
            RaycastHit hit;
            bool ok = Physics.Raycast(origin, dir, out hit, t.range, Layers.HookMask, QueryTriggerInteraction.Ignore)
                      || (t.aimAssistRadius > 0f && Physics.SphereCast(origin, t.aimAssistRadius, dir, out hit, t.range, Layers.HookMask, QueryTriggerInteraction.Ignore));
            charges = Charges - 1;
            timers.Add(t.rechargeTime);
            hook.miss = !ok;
            hook.point = ok ? hit.point : origin + dir * t.range;
            // enemies in front of the wall: the hook sticks in them (20 damage, slows them while stuck)
            hook.target = FindVictim(origin, dir, ok ? hit.distance : t.range, out Vector3 vp);
            if (hook.target != null)
            {
                hook.miss = false;
                hook.point = vp;
                hook.targetLocal = hook.target.transform.InverseTransformPoint(vp);
            }
            hook.travelTime = Vector3.Distance(origin, hook.point) / Mathf.Max(1f, t.hookSpeed);
            hook.t = 0f;
            hook.state = State.Flying;
            OnFire?.Invoke();
        }

        static readonly RaycastHit[] VictimBuf = new RaycastHit[32];

        PlayerAvatar FindVictim(Vector3 origin, Vector3 dir, float maxDist, out Vector3 point)
        {
            point = default;
            int n = Physics.SphereCastNonAlloc(origin, 0.12f, dir, VictimBuf, maxDist, 1 << Layers.Hitbox, QueryTriggerInteraction.Collide);
            System.Array.Sort(VictimBuf, 0, n, HitByDistance.I);
            for (int i = 0; i < n; i++)
            {
                var h = VictimBuf[i];
                var hb = h.collider.GetComponent<Hitbox>();
                var a = hb != null ? hb.avatar : null;
                if (a == null || a == self || !a.alive.Value || !a.IsSpawned) continue;
                if (self != null && a.team.Value == self.team.Value) continue; // teammates: the hook goes past them
                point = h.distance <= 0f ? h.collider.bounds.center : h.point;
                return a;
            }
            return null;
        }

        void Release()
        {
            if (hook.state == State.Attached || hook.state == State.Flying)
            {
                hook.state = State.Retracting;
                hook.t = 0f;
                OnRelease?.Invoke();
            }
        }

        public void ReleaseAll()
        {
            hook.state = State.Idle;
            hook.target = null;
            prevHeld = false;
            pulling = false;
            pendingImpulse = Vector3.zero;
        }

        public void RefillCharges()
        {
            charges = MaxCharges;
            timers.Clear();
        }

        public void TickHooks(float dt, Vector3 pivot)
        {
            var t = T;
            if (timers.Count > 0)
            {
                if (t.parallelRecharge) for (int i = 0; i < timers.Count; i++) timers[i] -= dt;
                else timers[0] -= dt;
                for (int i = timers.Count - 1; i >= 0; i--)
                {
                    if (timers[i] > 0f) continue;
                    timers.RemoveAt(i);
                    charges = Mathf.Min(MaxCharges, Charges + 1);
                }
            }

            if (hook.target != null && (hook.state == State.Flying || hook.state == State.Attached))
            {
                var v = hook.target;
                if (v == null || !v.IsSpawned || !v.alive.Value) { hook.target = null; Release(); }
                else hook.point = v.transform.TransformPoint(hook.targetLocal); // the hook rides on the player
            }
            else if (hook.state == State.Idle) hook.target = null;

            switch (hook.state)
            {
                case State.Flying:
                    hook.t += dt;
                    if (hook.t >= hook.travelTime)
                    {
                        if (hook.miss)
                        {
                            hook.state = State.Retracting;
                            hook.t = 0f;
                            if (t.refundOnMiss && timers.Count > 0)
                            {
                                timers.RemoveAt(timers.Count - 1);
                                charges = Mathf.Min(MaxCharges, Charges + 1);
                            }
                        }
                        else Attach(pivot);
                    }
                    break;
                case State.Retracting:
                    hook.t += dt;
                    if (hook.t > 0.15f) hook.state = State.Idle;
                    break;
            }
        }

        void Attach(Vector3 pivot)
        {
            var t = T;
            hook.state = State.Attached;
            hook.ropeLength = Mathf.Max(t.minRope, Vector3.Distance(pivot, hook.point));
            float speed = mv != null ? mv.velocity.magnitude : 0f;
            float target = Mathf.Max(speed + t.pullBonusSpeedU * SourceMovement.U, t.minPullSpeedU * SourceMovement.U);
            hook.pullTarget = Mathf.Min(target, t.maxPullSpeedU * SourceMovement.U);
            if (t.autoPull && t.attachImpulseU > 0f)
                pendingImpulse += (hook.point - pivot).normalized * (t.attachImpulseU * SourceMovement.U);
            OnAttach?.Invoke();
            if (hook.target != null) OnHitPlayer?.Invoke(hook.target);
        }

        /// <summary>Auto-pull toward the anchor. Only ever adds velocity; never brakes existing momentum.</summary>
        public void ApplyPull(ref Vector3 vel, Vector3 pivot, float dt)
        {
            pulling = false;
            if (!Attached) { pendingImpulse = Vector3.zero; return; }
            var t = T;
            if (pendingImpulse != Vector3.zero)
            {
                vel += pendingImpulse;
                pendingImpulse = Vector3.zero;
            }
            if (!t.autoPull) return;
            Vector3 d = hook.point - pivot;
            if (d.magnitude < t.arriveDistance) return;
            Vector3 dir = d.normalized;
            float along = Vector3.Dot(vel, dir);
            if (along < hook.pullTarget)
            {
                vel += dir * Mathf.Min(t.pullAcceleration * dt, hook.pullTarget - along);
                pulling = true;
            }
        }

        /// <summary>Applies the rope constraint. Returns a position correction to pull the pivot back onto the rope sphere.</summary>
        public Vector3 Constrain(ref Vector3 vel, Vector3 pivot)
        {
            if (!Attached) return Vector3.zero;
            var t = T;
            Vector3 toP = pivot - hook.point;
            float d = toP.magnitude;
            if (d < 1e-3f) return Vector3.zero;
            Vector3 n = toP / d;
            hook.ropeLength = Mathf.Max(t.minRope, Mathf.Min(hook.ropeLength, d + t.slack));
            if (d <= hook.ropeLength) return Vector3.zero;

            float vr = Vector3.Dot(vel, n);
            if (vr > 0f)
            {
                float speed = vel.magnitude;
                Vector3 tangential = vel - n * vr;
                float tm = tangential.magnitude;
                if (tm > 0.05f)
                {
                    float k = Mathf.Clamp01(tm / (speed * 0.3f)) * t.speedPreservation;
                    vel = tangential / tm * Mathf.Lerp(tm, speed, k);
                }
                else vel = tangential;
            }
            return -n * (d - hook.ropeLength);
        }

        public HookNet ToNet() => new HookNet
        {
            state = (byte)hook.state, flags = (byte)(pulling ? 1 : 0), point = hook.point,
            target = hook.target != null && hook.state == State.Attached ? hook.target.NetworkObjectId + 1 : 0
        };
    }
}

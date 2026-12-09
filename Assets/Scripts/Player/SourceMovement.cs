using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Source-engine (CS:GO) style kinematic movement with its own capsule collision, so the body can point in any
    /// direction and walk with gravity from any side (Lapso Temporal islands, upside-down faces).
    /// Units are converted from Hammer units (1u = 0.0254 m) so the numbers match CS cvars:
    /// sv_accelerate 5.5, sv_airaccelerate 12, sv_friction 5.2, sv_stopspeed 80, sv_gravity 800, jump 301.993.
    /// Simulated in fixed 128-tick sub-steps for consistent air strafing and bhop.
    /// The transform's position is the feet; its rotation is the body (its up = the capsule's axis).
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public class SourceMovement : MonoBehaviour
    {
        public const float U = 0.0254f;
        public const float TickDt = 1f / 128f;
        const float Skin = 0.015f;
        const float WalkableDot = 0.7f; // CS: surfaces flatter than ~45.6 degrees are floor
        const int MoveMask = Layers.GroundMask | (1 << Layers.Player);

        public float jumpSpeed = 301.993f * U;
        public float accelerate = 5.5f;
        public float airAccelerate = 12f;
        public float friction = 5.2f;
        public float stopSpeed = 80f * U;
        public float airCap = 30f * U;
        public float maxVelocity = 3500f * U;
        public float standHeight = 72f * U;
        public float crouchHeight = 54f * U;
        public float radius = 16f * U;
        public float eyeStand = 64f * U;
        public float eyeCrouch = 46f * U;
        public float duckSpeed = 8f;
        public float stepHeight = 18f * U;

        [System.NonSerialized] public Vector3 velocity;
        [System.NonSerialized] public bool grounded;
        [System.NonSerialized] public float crouchAmount;
        [System.NonSerialized] public bool crouched;
        [System.NonSerialized] public float maxSpeed = 250f * U;

        [System.NonSerialized] public Vector2 moveInput;
        [System.NonSerialized] public bool jumpHeld, crouchHeld, walkHeld, frozen;
        [System.NonSerialized] public bool autoBhop = true;

        /// <summary>Landing: speed into the ground (m/s).</summary>
        public System.Action<float> OnLand;
        public System.Action OnJump;
        /// <summary>A brutal hit against a wall: speed into it (u/s). The other two values are always false (kept for listeners).</summary>
        public System.Action<float, bool, bool> OnImpact;
        /// <summary>Landing after a fall: height fallen (m, from the highest point since leaving the ground) and head first.</summary>
        public System.Action<float, bool> OnFall;
        /// <summary>Landing too tilted (more than PhysicsRules.SoftLandAngle): ground normal and velocity just before.</summary>
        public System.Action<Vector3, Vector3> OnKnockdown;
        /// <summary>Whether a tilted landing knocks the player down (humans) or just straightens the body (bots).</summary>
        [System.NonSerialized] public bool allowKnockdown;

        /// <summary>"Up" for movement: against gravity, or the body's up where there is no gravity.</summary>
        public Vector3 Up { get; private set; } = Vector3.up;
        /// <summary>Current gravity acceleration (m/s²).</summary>
        public float GravityStrength { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float GroundFriction { get; private set; } = 1f;

        /// <summary>Last hit (tests): crash speed (u/s) or fall height (m), and whether it was the ground.</summary>
        [System.NonSerialized] public float LastImpactU;
        [System.NonSerialized] public bool LastImpactGround;
        /// <summary>Highest point (along "up") since the feet left the ground: the fall height is measured from here.</summary>
        float airTop;

        bool jumpBuffered;
        float jumpBufferTime;
        bool contactLanding;
        float landSpeed;
        Vector3 landNormal;
        float height;
        CapsuleCollider cap;
        GrappleHooks hooks;
        readonly RaycastHit[] hitBuf = new RaycastHit[16];
        readonly Collider[] overlapBuf = new Collider[16];
        readonly List<Vector3> wallHits = new List<Vector3>(8);

        /// <summary>Speed along the ground (perpendicular to "up"), the number on the speedometer.</summary>
        public float HorizontalSpeed => Vector3.ProjectOnPlane(velocity, Up).magnitude;
        public Vector3 Center => transform.position + transform.up * (height * 0.5f);
        public CapsuleCollider Capsule => cap;

        void Awake()
        {
            cap = GetComponent<CapsuleCollider>();
            hooks = GetComponent<GrappleHooks>();
            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            cap.direction = 1;
            cap.radius = radius;
            SetHeight(standHeight);
        }

        void SetHeight(float h)
        {
            height = h;
            cap.height = h;
            cap.center = new Vector3(0f, h * 0.5f, 0f);
        }

        public void PressJump()
        {
            jumpBuffered = true;
            jumpBufferTime = 0.1f;
        }

        public void ResetState(Vector3 pos, Quaternion rot)
        {
            transform.SetPositionAndRotation(pos, rot);
            velocity = Vector3.zero;
            crouchAmount = 0f;
            crouched = false;
            SetHeight(standHeight);
            grounded = false;
            Vector3 g = Gravity.At(pos + rot * Vector3.up * 0.05f);
            Up = g.sqrMagnitude > 1e-6f ? -g.normalized : rot * Vector3.up; // against gravity, not the (maybe tilted) body
            airTop = Vector3.Dot(pos, Up);
            Physics.SyncTransforms();
        }

        /// <summary>Pushes the capsule out of walls and floors (after it was re-enabled somewhere else).</summary>
        public void Unstick()
        {
            Physics.SyncTransforms();
            Depenetrate();
        }

        public void ResetState(Vector3 pos, float yaw) => ResetState(pos, Quaternion.Euler(0f, yaw, 0f));

        public void Tick(float dt)
        {
            if (dt <= 0f || !cap.enabled) return;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / TickDt - 0.001f), 1, 16);
            float sdt = dt / steps;
            for (int i = 0; i < steps; i++) Step(sdt);
            if (jumpBufferTime > 0f)
            {
                jumpBufferTime -= dt;
                if (jumpBufferTime <= 0f) jumpBuffered = false;
            }
        }

        Vector3 Planar(Vector3 v) => v - Up * Vector3.Dot(v, Up);

        void Step(float dt)
        {
            UpdateCrouch(dt);

            Vector3 g = Gravity.At(transform.position + transform.up * 0.05f);
            if (hooks != null && hooks.AnyAttached) g *= GrappleTuning.I.gravityScaleWhileHooked;
            GravityStrength = g.magnitude;
            Up = GravityStrength > 1e-4f ? -g / GravityStrength : transform.up;

            // wish direction: the body's heading, laid flat on the ground plane
            Vector3 fwd = Planar(transform.forward);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Planar(-transform.up * Mathf.Sign(Vector3.Dot(transform.forward, Up)));
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.ProjectOnPlane(Vector3.forward, Up).normalized;
            Vector3 right = Vector3.Cross(Up, fwd);
            Vector2 mi = frozen ? Vector2.zero : Vector2.ClampMagnitude(moveInput, 1f);
            Vector3 wishDir = fwd * mi.y + right * mi.x;
            float wishSpeed = wishDir.magnitude * maxSpeed;
            if (wishDir.sqrMagnitude > 0.0001f) wishDir.Normalize();
            if (grounded)
            {
                if (crouched) wishSpeed *= 0.34f;
                else if (walkHeld) wishSpeed *= 0.52f;
            }

            bool jumped = false;
            bool wantJump = autoBhop ? (jumpHeld || jumpBuffered) : jumpBuffered;
            if (grounded && !frozen && wantJump)
            {
                velocity = Planar(velocity) + Up * jumpSpeed;
                grounded = false;
                jumped = true;
                jumpBuffered = false;
                OnJump?.Invoke();
            }

            if (grounded)
            {
                ApplyFriction(dt);
                Accelerate(wishDir, wishSpeed, accelerate, dt);
                velocity = Planar(velocity);
            }
            else
            {
                AirAccelerate(wishDir, wishSpeed, airAccelerate, dt);
                velocity += g * dt;
            }

            if (hooks != null) hooks.ApplyPull(ref velocity, Center, dt);
            if (velocity.sqrMagnitude > maxVelocity * maxVelocity) velocity = velocity.normalized * maxVelocity;

            Vector3 before = velocity;
            bool wasGrounded = grounded;
            wallHits.Clear();
            contactLanding = false;
            landSpeed = 0f;
            SlideMove(velocity * dt, grounded && !jumped);
            if (grounded && !jumped && Vector3.Dot(velocity, Up) <= 0f) StickToGround();
            Depenetrate();

            if (hooks != null && hooks.AnyAttached)
            {
                Vector3 corr = hooks.Constrain(ref velocity, Center);
                if (corr.sqrMagnitude > 1e-6f) { SlideMove(corr, false); Depenetrate(); }
            }

            // brutal hits against walls: lots of speed straight into them, and most of the speed lost
            if (wallHits.Count > 0 && before.magnitude > 0.1f && velocity.magnitude <= before.magnitude * PhysicsRules.CrashSpeedLeft)
            {
                float into = 0f;
                foreach (var n in wallHits) into = Mathf.Max(into, -Vector3.Dot(before, n));
                if (into / U >= PhysicsRules.CrashMinSpeedU) Impact(into / U, false, false);
            }

            float alongUp = Vector3.Dot(transform.position, Up);
            if (wasGrounded) airTop = alongUp;
            else airTop = Mathf.Max(airTop, alongUp);

            // touching the ground with any part of the body counts as landing (head first included)
            if (!wasGrounded && contactLanding)
            {
                if (Land(landNormal, landSpeed, before)) return;
                wasGrounded = true; // reported: the ground probe below must not report it again
            }

            bool found = GravityStrength > 1e-4f && Vector3.Dot(velocity, Up) <= 0.5f && ProbeGround(out var gh) && Vector3.Dot(gh.normal, Up) >= WalkableDot;
            if (found)
            {
                ProbeGround(out gh);
                if (!wasGrounded && Land(gh.normal, Mathf.Max(0f, -Vector3.Dot(before, gh.normal)), before)) return;
                velocity = Planar(velocity);
                GroundNormal = gh.normal;
                GroundFriction = SurfaceFriction.Of(gh.collider);
                // the body stands against gravity, never along the slope: ramps do not tilt the camera
                AlignBody(Up, dt * PhysicsRules.SoftLandRate); // smooth, also right after landing tilted
                airTop = Vector3.Dot(transform.position, Up);
            }
            grounded = found;
        }

        /// <summary>
        /// Touchdown: reports the fall height, then either keeps standing (the body straightens smoothly) or, when the
        /// body is too tilted, hands the player over to the knockdown. Returns true when the step must stop here.
        /// </summary>
        bool Land(Vector3 n, float speedIntoGround, Vector3 velBefore)
        {
            bool headFirst = Vector3.Dot(transform.up, n) < 0f;
            float fallen = Mathf.Max(0f, airTop - Vector3.Dot(transform.position, Up));
            airTop = Vector3.Dot(transform.position, Up);
            OnLand?.Invoke(speedIntoGround);
            LastImpactU = fallen;
            LastImpactGround = true;
            // the hook pulling you into the ground: that is a crash (speed into the ground), not a fall (height)
            bool hookIntoGround = hooks != null && hooks.Attached && Vector3.Dot(hooks.hook.point - Center, Up) < 0f;
            if (hookIntoGround)
            {
                if (speedIntoGround / U >= PhysicsRules.CrashMinSpeedU) Impact(speedIntoGround / U, false, false);
            }
            else OnFall?.Invoke(speedIntoGround / U, headFirst); // damage by the speed into the ground, not the height
            if (allowKnockdown && OnKnockdown != null && Vector3.Angle(transform.up, Up) > PhysicsRules.SoftLandAngle)
            {
                grounded = false;
                OnKnockdown(n, velBefore);
                return true;
            }
            return false;
        }

        void Impact(float speedU, bool ground, bool headFirst)
        {
            LastImpactU = speedU;
            LastImpactGround = ground;
            OnImpact?.Invoke(speedU, ground, headFirst);
        }

        /// <summary>
        /// Turns the body so its feet face the ground (instantly when landing, smoothly while walking). Big turns (landing
        /// on your head or back) pivot around the middle of the body, so it ends up lying on the ground, not above it.
        /// </summary>
        void AlignBody(Vector3 n, float t)
        {
            Vector3 up = transform.up;
            if (Vector3.Dot(up, n) > 0.9999f) return;
            bool big = Vector3.Dot(up, n) < 0.3f;
            Vector3 pivot = Center;
            Quaternion delta = Quaternion.FromToRotation(up, n);
            transform.rotation = Quaternion.Slerp(Quaternion.identity, delta, Mathf.Clamp01(t)) * transform.rotation;
            if (big) transform.position = pivot - transform.up * (height * 0.5f) + n * 0.05f;
            Depenetrate();
        }

        // ======================= collision =======================

        void CapsuleEnds(Vector3 pos, out Vector3 p0, out Vector3 p1, float r)
        {
            Vector3 up = transform.up;
            p0 = pos + up * radius;
            p1 = pos + up * Mathf.Max(radius, height - radius);
        }

        bool Cast(Vector3 dir, float dist, out RaycastHit hit)
        {
            CapsuleEnds(transform.position, out var p0, out var p1, radius);
            int n = Physics.CapsuleCastNonAlloc(p0, p1, radius, dir, hitBuf, dist, MoveMask, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hitBuf[i];
                if (h.collider == cap || h.distance <= 0f) continue; // overlaps at the start are handled by Depenetrate
                if (h.distance < best) { best = h.distance; hit = h; }
            }
            return best < float.MaxValue;
        }

        void SlideMove(Vector3 disp, bool tryStep)
        {
            for (int iter = 0; iter < 4; iter++)
            {
                float dist = disp.magnitude;
                if (dist < 1e-6f) return;
                Vector3 dir = disp / dist;
                if (!Cast(dir, dist + Skin, out var hit))
                {
                    transform.position += disp;
                    return;
                }
                float travel = Mathf.Max(0f, hit.distance - Skin);
                transform.position += dir * travel;
                disp -= dir * travel;
                Vector3 n = hit.normal;
                bool walkable = Vector3.Dot(n, Up) >= WalkableDot && GravityStrength > 1e-4f;
                if (tryStep && !walkable && TryStep(disp)) return;
                disp -= n * Vector3.Dot(disp, n);
                if (walkable && Vector3.Dot(velocity, Up) <= 0.01f)
                {
                    float into = -Vector3.Dot(velocity, n);
                    if (into > landSpeed) { landSpeed = into; landNormal = n; }
                    contactLanding = true;
                    velocity = Planar(velocity); // land without converting fall speed into slope speed
                }
                else if (Vector3.Dot(velocity, n) < 0f)
                {
                    if (!walkable) wallHits.Add(n);
                    velocity -= n * (Vector3.Dot(velocity, n) * 1.001f); // walls, ceilings and surf ramps
                }
            }
        }

        /// <summary>Climbs a small ledge (stairs, curbs): up, across, back down.</summary>
        bool TryStep(Vector3 remaining)
        {
            Vector3 flat = Planar(remaining);
            if (flat.sqrMagnitude < 1e-6f) return false;
            Vector3 start = transform.position;
            Vector3 up = transform.up;
            float rise = Cast(up, stepHeight + Skin, out var uh) ? Mathf.Max(0f, uh.distance - Skin) : stepHeight;
            if (rise < 0.05f) return false;
            transform.position += up * rise;
            float fd = flat.magnitude;
            Vector3 fdir = flat / fd;
            float across = Cast(fdir, fd + Skin, out var fh) ? Mathf.Max(0f, fh.distance - Skin) : fd;
            if (across < 0.01f) { transform.position = start; return false; }
            transform.position += fdir * across;
            if (Cast(-up, rise + Skin * 2f + 0.02f, out var dh) && Vector3.Dot(dh.normal, Up) >= WalkableDot)
            {
                transform.position -= up * Mathf.Max(0f, dh.distance - Skin);
                return true;
            }
            transform.position = start;
            return false;
        }

        /// <summary>Stays on slopes and steps going down, like Source's StayOnGround.</summary>
        void StickToGround()
        {
            if (Cast(-transform.up, stepHeight + 0.05f, out var h) && Vector3.Dot(h.normal, Up) >= WalkableDot)
                transform.position -= transform.up * Mathf.Max(0f, h.distance - Skin);
        }

        bool ProbeGround(out RaycastHit hit)
        {
            Vector3 up = transform.up;
            Vector3 origin = transform.position + up * (radius + 0.03f);
            int n = Physics.SphereCastNonAlloc(origin, radius * 0.95f, -up, hitBuf, 0.1f, MoveMask, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hitBuf[i];
                if (h.collider == cap || h.distance <= 0f) continue;
                if (h.distance < best) { best = h.distance; hit = h; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Pushes the capsule out of anything it overlaps (after turning the body or moving islands).</summary>
        void Depenetrate()
        {
            for (int pass = 0; pass < 3; pass++)
            {
                CapsuleEnds(transform.position, out var p0, out var p1, radius);
                int n = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, overlapBuf, MoveMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    var c = overlapBuf[i];
                    if (c == cap) continue;
                    if (Physics.ComputePenetration(cap, transform.position, transform.rotation, c, c.transform.position, c.transform.rotation, out var dir, out var d) && d > 0f)
                    {
                        transform.position += dir * (d + 0.001f);
                        if (Vector3.Dot(velocity, dir) < 0f) velocity -= dir * Vector3.Dot(velocity, dir);
                        moved = true;
                    }
                }
                if (!moved) return;
            }
        }

        // ======================= crouch =======================

        void UpdateCrouch(float dt)
        {
            float target = crouchHeld ? 1f : 0f;
            if (!crouchHeld && crouchAmount > 0f && !CanStand()) target = crouchAmount;
            float prevH = height;
            crouchAmount = Mathf.MoveTowards(crouchAmount, target, duckSpeed * dt);
            float h = Mathf.Lerp(standHeight, crouchHeight, crouchAmount);
            if (Mathf.Abs(h - prevH) > 1e-5f)
            {
                SetHeight(h);
                if (!grounded) SlideMove(transform.up * (prevH - h), false); // in air: tuck legs, head stays put (duck-jump)
            }
            crouched = crouchAmount > 0.5f;
        }

        bool CanStand()
        {
            Vector3 up = transform.up;
            float extra = standHeight - height;
            Vector3 feet = grounded ? transform.position : transform.position - up * extra;
            Vector3 p0 = feet + up * (radius + 0.03f), p1 = feet + up * (standHeight - radius);
            int n = Physics.OverlapCapsuleNonAlloc(p0, p1, radius * 0.95f, overlapBuf, Layers.GroundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (overlapBuf[i] != cap) return false;
            return true;
        }

        // ======================= Source movement =======================

        void ApplyFriction(float dt)
        {
            Vector3 flat = Planar(velocity);
            float speed = flat.magnitude;
            if (speed < 0.001f) { velocity -= flat; return; }
            float control = speed < stopSpeed ? stopSpeed : speed;
            float drop = control * friction * GroundFriction * dt;
            float scale = Mathf.Max(speed - drop, 0f) / speed;
            velocity -= flat * (1f - scale);
        }

        void Accelerate(Vector3 wishDir, float wishSpeed, float accel, float dt)
        {
            float cur = Vector3.Dot(velocity, wishDir);
            float add = wishSpeed - cur;
            if (add <= 0f) return;
            float a = accel * dt * wishSpeed;
            if (a > add) a = add;
            velocity += a * wishDir;
        }

        void AirAccelerate(Vector3 wishDir, float wishSpeed, float accel, float dt)
        {
            float capped = Mathf.Min(wishSpeed, airCap);
            float cur = Vector3.Dot(velocity, wishDir);
            float add = capped - cur;
            if (add <= 0f) return;
            float a = accel * wishSpeed * dt;
            if (a > add) a = add;
            velocity += a * wishDir;
        }
    }
}

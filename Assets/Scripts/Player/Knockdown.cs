using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Falling over after a bad landing (too tilted, on the side, the back or the head): the body becomes a free physics
    /// object that tumbles with its momentum until it stops, then the player gets up. Lying on the back he sits, kneels
    /// and stands; face down or on the side he kneels and stands. The weapon leaves the hands during all of it and comes
    /// back when he is on his feet.
    ///
    /// The owner simulates it; everyone sees the body through the synced transform and the "knock" network variable
    /// (which phase and when it started), which drives the get-up pose in <see cref="AvatarVisuals"/>.
    /// </summary>
    public class Knockdown : MonoBehaviour
    {
        public enum Phase : byte { None, Tumble, GetUpSit, GetUpKneel }

        PlayerAvatar av;
        Rigidbody rb;
        BoxCollider box;
        PhysicsMaterial material;
        float still, tumbleTime;
        Phase lastSeen;
        float phaseStart;

        /// <summary>Visual offset of the model when getting up starts (keeps the lying body where it was, then eases to standing).</summary>
        public Quaternion BlendRot { get; private set; } = Quaternion.identity;
        public Vector3 BlendPos { get; private set; }

        public Phase Current => av != null ? (Phase)av.knock.Value : Phase.None;
        public bool Active => Current != Phase.None;
        public bool GettingUp => Current == Phase.GetUpSit || Current == Phase.GetUpKneel;
        /// <summary>Seconds since the current phase started (on this machine).</summary>
        public float PhaseTime => Time.time - phaseStart;

        public static float GetUpDuration(Phase p) =>
            p == Phase.GetUpSit
                ? PhysicsRules.GetUpTurn + PhysicsRules.GetUpSitHold + PhysicsRules.GetUpSitToKneel + PhysicsRules.GetUpKneelHold + PhysicsRules.GetUpKneelToStand
                : PhysicsRules.GetUpTurn + PhysicsRules.GetUpKneelHold + PhysicsRules.GetUpKneelToStand;

        public void Init(PlayerAvatar a)
        {
            av = a;
            rb = GetComponent<Rigidbody>();
            material = new PhysicsMaterial("knockdown")
            {
                dynamicFriction = PhysicsRules.KnockFriction,
                staticFriction = PhysicsRules.KnockFriction,
                bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        }

        void Update()
        {
            if (av == null) return;
            var p = Current;
            if (p != lastSeen)
            {
                lastSeen = p;
                phaseStart = Time.time;
                if (!av.IsOwner) { BlendRot = Quaternion.identity; BlendPos = Vector3.zero; }
            }
        }

        // ======================= owner =======================

        /// <summary>Starts the tumble: the body keeps its velocity and gets a spin from the impact.</summary>
        public void Begin(Vector3 groundNormal, Vector3 velocity)
        {
            if (Active || rb == null) return;
            if (box == null)
            {
                box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.86f, 0f);
                box.size = new Vector3(0.5f, 1.72f, 0.38f);
                box.sharedMaterial = material;
            }
            av.hooks.ReleaseAll();
            av.move.Capsule.enabled = false;
            box.enabled = true;
            rb.isKinematic = false;
            rb.useGravity = false;
            rb.mass = 70f;
            rb.automaticCenterOfMass = false;
            rb.centerOfMass = new Vector3(0f, 0.9f, 0f);
            rb.automaticInertiaTensor = false;
            rb.inertiaTensor = new Vector3(17.8f, 2.7f, 18.6f); // 70 kg box of 0.5 x 1.72 x 0.38 m
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // the part of the body that hits first stops, the rest keeps going: that turns into a tumble
            Vector3 flat = Vector3.ProjectOnPlane(velocity, groundNormal);
            Vector3 axis = flat.sqrMagnitude > 0.25f ? Vector3.Cross(groundNormal, flat.normalized) : Vector3.Cross(groundNormal, transform.up);
            float into = Mathf.Max(0f, -Vector3.Dot(velocity, groundNormal));
            rb.linearVelocity = Vector3.ProjectOnPlane(velocity, groundNormal) + groundNormal * Mathf.Min(into * 0.15f, 2f);
            rb.angularVelocity = (axis.sqrMagnitude > 1e-4f ? axis.normalized : transform.right) * Mathf.Clamp(flat.magnitude * 0.5f + into * 0.15f, 1.5f, 9f);
            still = 0f;
            tumbleTime = 0f;
            av.knock.Value = (byte)Phase.Tumble;
            Update();
        }

        void FixedUpdate()
        {
            if (av == null || !av.IsOwner || Current != Phase.Tumble || rb == null || rb.isKinematic) return;
            rb.AddForce(Gravity.At(rb.worldCenterOfMass), ForceMode.Acceleration);
        }

        /// <summary>Owner, every frame while knocked down.</summary>
        public void OwnerTick(float dt)
        {
            var p = Current;
            if (p == Phase.Tumble)
            {
                av.move.velocity = rb.linearVelocity;
                tumbleTime += dt;
                bool calm = rb.linearVelocity.magnitude < PhysicsRules.KnockStillSpeed && rb.angularVelocity.magnitude * Mathf.Rad2Deg < PhysicsRules.KnockStillSpin;
                still = calm ? still + dt : 0f;
                if (still > 0.25f || tumbleTime > PhysicsRules.KnockMaxTumble) Settle();
            }
            else if (GettingUp && PhaseTime >= GetUpDuration(p)) Finish();
        }

        /// <summary>The body stopped: stand the capsule up where it lies and start getting up.</summary>
        void Settle()
        {
            Quaternion lying = transform.rotation;
            Vector3 lyingPos = transform.position;
            Vector3 center = rb.worldCenterOfMass;
            StopPhysics();

            Vector3 g = Gravity.At(center);
            if (g.sqrMagnitude < 1e-4f)
            {
                // floating in space (Lapso Temporal): nothing to stand on, just get control back
                av.move.ResetState(transform.position, lying);
                av.move.Unstick();
                End();
                return;
            }
            Vector3 up = -g.normalized;
            Vector3 groundPoint = center - up * 0.3f;
            if (Physics.Raycast(center + up * 0.3f, -up, out var hit, 3f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                groundPoint = hit.point; // stands up against gravity, not along a slope
            }

            Vector3 bodyUp = lying * Vector3.up, chest = lying * Vector3.forward;
            bool onBack = Vector3.Dot(chest, up) > 0.35f;
            // sitting faces the feet (legs stretched forward); kneeling faces where the head was
            Vector3 heading = Vector3.ProjectOnPlane(onBack ? -bodyUp : bodyUp, up);
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.ProjectOnPlane(chest, up);
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.ProjectOnPlane(transform.forward, up);
            Quaternion rot = Quaternion.LookRotation(heading.normalized, up);
            Vector3 pos = groundPoint + up * 0.02f;

            av.move.ResetState(pos, rot);
            av.move.Unstick();
            // the model starts exactly where the lying body was and eases into the get-up pose
            BlendRot = Quaternion.Inverse(transform.rotation) * lying;
            BlendPos = Quaternion.Inverse(transform.rotation) * (lyingPos - transform.position);
            av.knock.Value = (byte)(onBack ? Phase.GetUpSit : Phase.GetUpKneel);
            Update();
        }

        void Finish()
        {
            End();
            av.weapons.Redeploy();
        }

        void End()
        {
            BlendRot = Quaternion.identity;
            BlendPos = Vector3.zero;
            if (av.knock.Value != 0) av.knock.Value = 0;
            Update();
        }

        void StopPhysics()
        {
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            if (box != null) box.enabled = false;
            if (av.move.Capsule != null) av.move.Capsule.enabled = av.alive.Value;
        }

        /// <summary>Death, a new round or a teleport: drop everything right away.</summary>
        public void Cancel()
        {
            if (av == null) return;
            StopPhysics();
            if (av.IsOwner) End();
        }

        // ======================= get-up pose (everyone) =======================

        /// <summary>Pose of the legs and body at a moment of getting up. Angles in degrees; hips height in meters above the feet.</summary>
        public struct Pose
        {
            public float weight;      // 0 = the animator's pose (standing), 1 = this pose fully
            public float hipsHeight;  // where the hips go (m above the ground)
            public float thighL, shinL, thighR, shinR; // thigh forward from hanging down; shin bent back from the thigh
            public float torso;       // leaning forward

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                return new Pose
                {
                    weight = Mathf.Lerp(a.weight, b.weight, t),
                    hipsHeight = Mathf.Lerp(a.hipsHeight, b.hipsHeight, t),
                    thighL = Mathf.Lerp(a.thighL, b.thighL, t),
                    shinL = Mathf.Lerp(a.shinL, b.shinL, t),
                    thighR = Mathf.Lerp(a.thighR, b.thighR, t),
                    shinR = Mathf.Lerp(a.shinR, b.shinR, t),
                    torso = Mathf.Lerp(a.torso, b.torso, t),
                };
            }
        }

        /// <summary>Sitting on the ground, legs stretched forward.</summary>
        public static Pose Sit(float thigh, float shin) => new Pose { weight = 1f, hipsHeight = 0.12f, thighL = 84f, shinL = 8f, thighR = 80f, shinR = 14f, torso = 12f };

        /// <summary>On one knee: left knee on the ground, right foot planted in front.</summary>
        public static Pose Kneel(float thigh, float shin)
        {
            float h = thigh + 0.07f;
            float a = Mathf.Acos(Mathf.Clamp((h - shin) / Mathf.Max(0.05f, thigh), -1f, 1f)) * Mathf.Rad2Deg;
            return new Pose { weight = 1f, hipsHeight = h, thighL = -4f, shinL = 92f, thighR = a, shinR = a, torso = 16f };
        }

        static readonly Pose Stand = new Pose { weight = 0f, hipsHeight = 0.9f };

        /// <summary>The pose for a phase at a time, given the length of the thigh and shin bones (m).</summary>
        public static Pose PoseAt(Phase p, float t, float thigh, float shin)
        {
            Pose sit = Sit(thigh, shin), kneel = Kneel(thigh, shin), stand = Stand;
            stand.hipsHeight = kneel.hipsHeight; // only the weight matters at the end
            if (p == Phase.GetUpSit)
            {
                float a = PhysicsRules.GetUpTurn + PhysicsRules.GetUpSitHold, b = a + PhysicsRules.GetUpSitToKneel, c = b + PhysicsRules.GetUpKneelHold;
                if (t < a) return sit;
                if (t < b) return Pose.Lerp(sit, kneel, (t - a) / PhysicsRules.GetUpSitToKneel);
                if (t < c) return kneel;
                return Pose.Lerp(kneel, stand, (t - c) / PhysicsRules.GetUpKneelToStand);
            }
            if (p == Phase.GetUpKneel)
            {
                float c = PhysicsRules.GetUpTurn + PhysicsRules.GetUpKneelHold;
                if (t < c) return kneel;
                return Pose.Lerp(kneel, stand, (t - c) / PhysicsRules.GetUpKneelToStand);
            }
            return stand;
        }

        /// <summary>How much of the lying-down offset is left (1 = still lying where it stopped, 0 = upright).</summary>
        public float TurnLeft => GettingUp ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(PhaseTime / PhysicsRules.GetUpTurn)) : 0f;
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// Third-person body. Uses the CC0 animated soldier (GSResources.characters) when available:
    /// locomotion Animator + procedural aim (spine pitch, two-bone arm IK onto the weapon grips) and
    /// bone-following hitboxes. Falls back to a procedural low-poly soldier otherwise.
    /// </summary>
    public class AvatarVisuals : MonoBehaviour
    {
        PlayerAvatar av;
        Transform model, hips, legL, legR, spine, head, aimPivot, weaponHolder;
        public Transform hookOriginL, hookOriginR;
        public Transform WorldMuzzle { get; private set; }
        public readonly List<MeshRenderer> BodyRenderers = new List<MeshRenderer>();
        readonly List<MeshRenderer> teamParts = new List<MeshRenderer>();
        readonly List<MeshRenderer> teamDarkParts = new List<MeshRenderer>();
        readonly List<Collider> hitboxes = new List<Collider>();
        GameObject weaponObj;
        WeaponAnimator weaponAnim;
        Quaternion weaponBaseRot = Quaternion.identity;
        Vector3 gripRest; // firing hand on the weapon at rest (weapon space)
        public WeaponAnimator WeaponAnimator => weaponAnim;
        bool firstPerson;
        Vector3 lastPos, estVel;
        float phase, stepTimer, kick;
        int team = -1;
        int weaponId = -1;
        int jersey; // number on the uniform
        static int numberSlots;
        readonly int numberSlot = numberSlots++ & 31; // spreads the name checks over frames

        // character mode
        GameObject charPrefab, charModel;
        Animator animator;
        Transform bHips, bTorso, bHead, bUpperR, bLowerR, bFistR, bUpperL, bLowerL, bFistL;
        Transform bThighL, bShinL, bFootL, bThighR, bShinR, bFootR;
        float thighLen, shinLen;
        bool weaponShown = true;
        Transform hipRig, hbHead, hbBody, hbLegs, gripR, gripL;
        float speedParam;
        float crouchHeadDrop;

        // puppet mode: a body without a player behind it (the death replay feeds these every frame)
        bool puppet;
        [System.NonSerialized] public float puppetPitch, puppetCrouch, puppetLean;
        float Pitch => av != null ? av.Pitch : puppetPitch;
        float Lean => av != null ? av.LeanAmount : puppetLean;
        float Crouch => av != null ? av.CrouchAmount : puppetCrouch;

        /// <summary>Crouching: how far the hips go down (m) and how much the upper body leans forward (degrees).</summary>
        public const float CrouchHipDrop = 0.36f, CrouchTorso = 22f;

        public bool HasCharacter => charModel != null;

        /// <summary>Team colors for the HUD, kill feed and lobby: CORVOS orange, GATOS red (crimson, so the two never
        /// blur together). The bodies wear the full kits (Uniforms): black and orange against red and white.</summary>
        public static Color TeamColor(int t) => t == 0 ? new Color(1f, 0.55f, 0.08f) : new Color(0.93f, 0.12f, 0.2f);
        public static Color TeamDark(int t) => t == 0 ? new Color(0.36f, 0.17f, 0.02f) : new Color(0.38f, 0.04f, 0.07f);
        public static string TeamName(int t) => t == 0 ? Loc.T("CORVOS") : Loc.T("GATOS");

        public void Build(PlayerAvatar a)
        {
            av = a;
            if (model != null) return;
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            var res = GSResources.I;
            int t = Mathf.Clamp(a.team.Value, 0, 1);
            if (res != null && res.characters != null && res.characters.Length > t && res.characters[t] != null) BuildCharacter(res.characters[t]);
            else BuildProcedural();
            lastPos = transform.position;
        }

        /// <summary>A body with no player (no hitboxes, no sounds): the ghosts of the death replay.</summary>
        public void BuildPuppet(int t, int number = 0)
        {
            puppet = true;
            jersey = number;
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            var res = GSResources.I;
            t = Mathf.Clamp(t, 0, 1);
            if (res != null && res.characters != null && res.characters.Length > t && res.characters[t] != null) BuildCharacter(res.characters[t]);
            else BuildProcedural();
            SetTeam(t);
            lastPos = transform.position;
        }

        // ======================= character mode =======================

        void BuildCharacter(GameObject prefab)
        {
            charPrefab = prefab;
            charModel = Instantiate(prefab, model);
            Toonify.Apply(charModel); // shared Toon shader
            charModel.transform.localPosition = Vector3.zero;
            charModel.transform.localRotation = Quaternion.identity;
            animator = charModel.GetComponentInChildren<Animator>();
            var r = charModel.transform;
            bHips = FindDeep(r, "Hips");
            bTorso = FindDeep(r, "Torso");
            bHead = FindDeep(r, "Head");
            bUpperR = FindDeep(r, "UpperArm.R");
            bLowerR = FindDeep(r, "LowerArm.R");
            bFistR = FindDeep(r, "Fist.R");
            bUpperL = FindDeep(r, "UpperArm.L");
            bLowerL = FindDeep(r, "LowerArm.L");
            bFistL = FindDeep(r, "Fist.L");
            bThighL = FindDeep(r, "UpperLeg.L");
            bShinL = FindDeep(r, "LowerLeg.L");
            bFootL = FindDeep(r, "Foot.L");
            bThighR = FindDeep(r, "UpperLeg.R");
            bShinR = FindDeep(r, "LowerLeg.R");
            bFootR = FindDeep(r, "Foot.R");

            var metal = MatCache.Flat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.7f);
            hipRig = Pivot(model, "HipRig", new Vector3(0f, 0.8f, 0f));
            Cyl(hipRig, new Vector3(-0.27f, -0.05f, -0.1f), 0.06f, 0.42f, metal);
            Cyl(hipRig, new Vector3(0.27f, -0.05f, -0.1f), 0.06f, 0.42f, metal);
            hookOriginL = Pivot(hipRig, "HookL", new Vector3(-0.27f, -0.05f, 0.12f));
            hookOriginR = Pivot(hipRig, "HookR", new Vector3(0.27f, -0.05f, 0.12f));
            weaponHolder = Pivot(model, "Weapon", new Vector3(0.2f, 1.2f, 0.4f));

            if (puppet) return;
            hbHead = AddHitbox(model, Vector3.zero, HitRegion.Head, null, 0.25f);
            hbBody = AddHitbox(model, Vector3.zero, HitRegion.Body, new Vector3(0.5f, 0.5f, 0.36f), 0f);
            hbLegs = AddHitbox(model, Vector3.zero, HitRegion.Legs, new Vector3(0.44f, 0.8f, 0.3f), 0f);
        }

        static void RecolorCharacter(GameObject go, int t)
        {
            var main = MatCache.Flat(TeamColor(t), 0.25f);
            var helm = MatCache.Flat(TeamColor(t) * 0.75f, 0.35f);
            foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = rend.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (n.StartsWith("Main")) { mats[i] = main; changed = true; }
                    else if (n.StartsWith("Helmet")) { mats[i] = helm; changed = true; }
                }
                if (changed) rend.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Non-networked body left behind on death (cleared at round start; see CorpseLife for the limits). It is a physics body that keeps the
        /// victim's momentum, falls with gravity, tips over and comes to rest lying on the ground.
        /// </summary>
        public GameObject CreateCorpse(Vector3 impulse)
        {
            if (charPrefab == null) return null;
            var c = Instantiate(charPrefab, transform.position, transform.rotation);
            c.name = "corpse";
            if (!Uniforms.Dress(c, Mathf.Max(0, team), jersey)) RecolorCharacter(c, Mathf.Max(0, team));
            Layers.SetRecursive(c, Layers.Corpse);
            var an = c.GetComponentInChildren<Animator>();
            if (an != null) an.Play("Defeat", 0, 0f); // limp, head-down pose

            var box = c.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.85f, 0f);
            box.size = new Vector3(0.55f, 1.7f, 0.4f);
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Vector3 vel = Vector3.ClampMagnitude(Velocity, 30f) + impulse;
            rb.linearVelocity = vel;
            // tip over in the direction of the hit (or backwards when there is none)
            Vector3 fall = impulse.sqrMagnitude > 0.01f ? impulse : -transform.forward;
            fall.y = 0f;
            Vector3 axis = Vector3.Cross(Vector3.up, fall.normalized);
            rb.angularVelocity = axis * Random.Range(2.5f, 4f) + Random.insideUnitSphere * 0.6f;
            c.AddComponent<GravityBody>(); // map gravity (islands on Lapso Temporal)
            return c;
        }

        /// <summary>Current velocity of this avatar (simulated for the owner, estimated from movement for everyone else).</summary>
        public Vector3 Velocity { get; private set; }

        static void SolveArmIK(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position;
            float ab = Vector3.Distance(a, lower.position);
            float bc = Vector3.Distance(lower.position, hand.position);
            Vector3 toT = target - a;
            float at = Mathf.Clamp(toT.magnitude, 0.01f, ab + bc - 0.001f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((ab * ab + at * at - bc * bc) / (2f * ab * at), -1f, 1f);
            Vector3 n = Vector3.Cross(dir, hint - a);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(dir, Vector3.down);
            n.Normalize();
            Vector3 elbow = a + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, n) * dir * ab;
            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
        }

        /// <summary>The third-person weapon follows a softer version of the first-person pose (the arms follow by IK).</summary>
        void ApplyWeaponPose()
        {
            if (weaponObj == null || weaponAnim == null || weaponId < 0 || WeaponDB.Get(weaponId).kind == WeaponKind.Knife) return;
            Quaternion recoil = Quaternion.Euler(-weaponAnim.RecoilUp * 0.6f, 0f, weaponAnim.RecoilRoll * 0.5f);
            weaponObj.transform.localPosition = weaponAnim.PosePos * 0.3f + Vector3.back * (weaponAnim.RecoilBack * 0.6f);
            weaponObj.transform.localRotation = weaponBaseRot * Quaternion.Slerp(Quaternion.identity, weaponAnim.PoseRot, 0.5f) * recoil;
        }

        /// <summary>First-person camera point while knocked down: the head of the body (it tumbles, sits and kneels).</summary>
        public Vector3 HeadCamPosition => bHead != null && HasCharacter ? bHead.position + model.forward * 0.12f + model.up * 0.04f : av.EyePosition;
        /// <summary>Rotation of the visible body (differs from the transform while getting up).</summary>
        public Quaternion ModelRotation => model != null ? model.rotation : transform.rotation;
        /// <summary>Position of the visible body (differs from the transform while getting up).</summary>
        public Vector3 ModelPosition => model != null ? model.position : transform.position;
        /// <summary>Weapon in the hands of the third-person body (-1 = none yet).</summary>
        public int WorldWeaponId => weaponId;
        public GameObject WeaponObject => weaponObj;
        /// <summary>Forward lean of the upper body in the current get-up pose (degrees).</summary>
        public float PoseTorso { get; private set; }

        // ======================= outlines: team colors and the red dot mark =======================

        readonly List<Renderer> outline = new List<Renderer>();
        readonly List<int> outlineSubs = new List<int>();
        bool outlineBuilt;
        /// <summary>0 = none, 1 = faint team line (red enemy, green ally), 2 = red dot mark, enemy in sight,
        /// 3 = red dot mark lingering after the enemy hid (drawn over the cover, fading).</summary>
        int outlineState;
        bool outlineEnemy, losVisible;
        float markSeenAt = -99f, losNextAt;
        MaterialPropertyBlock outlineBlock;
        static readonly float[] SightHeights = { 1.62f, 1.15f, 0.55f };
        /// <summary>Tests: the outline being drawn (see outlineState).</summary>
        public int OutlineState => outlineState;

        /// <summary>Picks this body's outline (a copy of each body renderer drawn with the outline material).</summary>
        void UpdateOutline()
        {
            int state = 0;
            bool enemy = false;
            var local = PlayerAvatar.Local;
            if (av != null && !puppet && local != null && av != local && av.alive.Value)
            {
                enemy = RedDotSettings.IsEnemy(av);
                state = 1;
                if (RedDotSettings.OutlineFor(av))
                {
                    if (Time.time >= losNextAt) { losNextAt = Time.time + 0.06f; losVisible = InSight(); }
                    if (losVisible) { markSeenAt = Time.time; state = 2; }
                    else if (Time.time - markSeenAt < RedDotSettings.MarkLinger) state = 3;
                }
                else markSeenAt = -99f; // the linger only follows an enemy you were aiming at when it hid
            }
            if (state != 0 && !outlineBuilt) BuildOutline();
            if (state != outlineState || (state == 1 && enemy != outlineEnemy))
            {
                outlineState = state;
                outlineEnemy = enemy;
                var mat = state == 1 ? RedDotSettings.TeamMaterial(enemy) : state >= 2 ? RedDotSettings.MarkMaterial(state == 3) : null;
                for (int i = 0; i < outline.Count; i++)
                {
                    var r = outline[i];
                    if (r == null) continue;
                    r.enabled = mat != null;
                    if (mat == null) continue;
                    var mats = new Material[outlineSubs[i]];
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    r.SetPropertyBlock(null);
                }
            }
            if (state == 3)
            {
                // full color for most of the second, then a quick fade
                float t = (Time.time - markSeenAt) / RedDotSettings.MarkLinger;
                outlineBlock ??= new MaterialPropertyBlock();
                outlineBlock.SetFloat("_Alpha", 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, t)));
                foreach (var r in outline) if (r != null) r.SetPropertyBlock(outlineBlock);
            }
        }

        /// <summary>Line of sight from the local camera to the head, chest or legs of this body (walls and boxes block).</summary>
        bool InSight()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 eye = cam.transform.position, p = av.transform.position, up = av.transform.up;
            foreach (float h in SightHeights)
            {
                Vector3 d = p + up * h - eye;
                float dist = d.magnitude;
                if (dist < 0.05f) return true;
                if (!Physics.Raycast(eye, d / dist, dist - 0.15f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        void BuildOutline()
        {
            outlineBuilt = true;
            var src = new List<Renderer>();
            if (HasCharacter) src.AddRange(charModel.GetComponentsInChildren<Renderer>(true));
            else src.AddRange(BodyRenderers);
            foreach (var r in src)
            {
                if (r == null || (weaponHolder != null && r.transform.IsChildOf(weaponHolder))) continue;
                var go = new GameObject("Outline");
                go.layer = r.gameObject.layer;
                go.transform.SetParent(r.transform, false);
                Renderer o = null;
                int subs = 1;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    var s = go.AddComponent<SkinnedMeshRenderer>();
                    s.sharedMesh = smr.sharedMesh;
                    s.bones = smr.bones;
                    s.rootBone = smr.rootBone;
                    s.localBounds = smr.localBounds;
                    s.updateWhenOffscreen = smr.updateWhenOffscreen;
                    subs = smr.sharedMesh.subMeshCount;
                    o = s;
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) { Destroy(go); continue; }
                    go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    subs = mf.sharedMesh.subMeshCount;
                    o = go.AddComponent<MeshRenderer>();
                }
                if (o == null) { Destroy(go); continue; }
                o.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                o.receiveShadows = false;
                o.enabled = false;
                outline.Add(o);
                outlineSubs.Add(Mathf.Max(1, subs));
            }
        }

        /// <summary>Changes the number on the uniform (players: from their name; the replay ghosts copy it).</summary>
        public void SetNumber(int n)
        {
            if (n == jersey) return;
            jersey = n;
            if (charModel != null) Uniforms.SetNumber(charModel, n);
        }

        public int Number => jersey;

        void LateUpdate()
        {
            UpdateOutline();
            // the name can arrive after the body is built (network): keep the number in step, cheaply
            if (av != null && charModel != null && (Time.frameCount & 31) == numberSlot) SetNumber(Uniforms.NumberFor(av.DisplayName));
            var kd = av != null ? av.knockdown : null;
            bool knocked = kd != null && kd.Active;
            if (weaponHolder != null && weaponShown == knocked)
            {
                weaponShown = !knocked; // the weapon leaves the hands while falling and getting up
                weaponHolder.gameObject.SetActive(weaponShown);
            }
            if (model != null)
            {
                float k = knocked ? kd.TurnLeft : 0f;
                model.localRotation = k > 0f ? Quaternion.Slerp(Quaternion.identity, kd.BlendRot, k) : Quaternion.identity;
                model.localPosition = kd != null ? kd.BlendPos * k : Vector3.zero;
            }
            PoseTorso = 0f;
            if (knocked)
            {
                if (HasCharacter && charModel.activeInHierarchy)
                {
                    if (kd.GettingUp) ApplyGetUpPose(Knockdown.PoseAt(kd.Current, kd.PhaseTime, thighLen, shinLen));
                    UpdateHitboxes();
                }
                return;
            }

            ApplyWeaponPose();
            if (!HasCharacter || (av == null && !puppet) || !charModel.activeInHierarchy) return;
            if (thighLen <= 0f && bThighL != null && bShinL != null && bFootL != null)
            {
                thighLen = Vector3.Distance(bThighL.position, bShinL.position);
                shinLen = Vector3.Distance(bShinL.position, bFootL.position);
            }
            crouchHeadDrop = 0f;
            float c = Crouch;
            if (c > 0.01f) CrouchPose(c);
            float p = Pitch;
            Vector3 right = transform.right;
            if (bHips != null) hipRig.SetPositionAndRotation(bHips.position, transform.rotation);
            if (bTorso != null)
            {
                bTorso.rotation = Quaternion.AngleAxis(p * 0.45f, right) * bTorso.rotation;
                bTorso.rotation = Quaternion.AngleAxis(-Lean * 32f, transform.forward) * bTorso.rotation; // lean / peek
            }
            if (bHead != null) bHead.rotation = Quaternion.AngleAxis(p * 0.35f, right) * bHead.rotation;

            // weapon in front of the right shoulder, aimed with the view
            Quaternion aim = transform.rotation * Quaternion.Euler(p, 0f, 0f); // works with the body upside down too
            if (bUpperR != null && bLowerR != null && bFistR != null)
            {
                float reach = Vector3.Distance(bUpperR.position, bLowerR.position) + Vector3.Distance(bLowerR.position, bFistR.position);
                Vector3 gripPos = bUpperR.position + aim * new Vector3(-0.08f, -0.05f, reach * 0.62f - kick * 0.05f) - aim * gripRest;
                bool knife = weaponId >= 0 && WeaponDB.Get(weaponId).kind == WeaponKind.Knife;
                weaponHolder.SetPositionAndRotation(gripPos, knife ? aim * Quaternion.Euler(-60f, 0f, 0f) : aim);
                Vector3 down = -transform.up;
                if (gripR != null) SolveArmIK(bUpperR, bLowerR, bFistR, gripR.position, bUpperR.position + down * 0.4f + right * 0.3f);
                if (gripL != null && !knife) SolveArmIK(bUpperL, bLowerL, bFistL, gripL.position, bUpperL.position + down * 0.4f - right * 0.3f);
            }

            UpdateHitboxes();
        }

        /// <summary>
        /// Crouching bends the knees: the hips go down, the feet stay where the animation put them (two-bone leg IK with
        /// the knees forward) and the upper body leans forward a little. The body is never squashed.
        /// </summary>
        void CrouchPose(float c)
        {
            if (bHips == null) return;
            Vector3 up = model.up, fwd = model.forward, right = model.right;
            float headBefore = bHead != null ? Vector3.Dot(bHead.position - model.position, up) : 0f;
            Vector3 fL = bFootL != null ? bFootL.position : Vector3.zero, fR = bFootR != null ? bFootR.position : Vector3.zero;
            Quaternion rL = bFootL != null ? bFootL.rotation : Quaternion.identity, rR = bFootR != null ? bFootR.rotation : Quaternion.identity;
            bHips.position -= up * (CrouchHipDrop * c);
            Turn(bTorso, CrouchTorso * c, right);
            Turn(bHead, -CrouchTorso * 0.6f * c, right);
            LegIK(bThighL, bShinL, bFootL, fL, rL, fwd);
            LegIK(bThighR, bShinR, bFootR, fR, rR, fwd);
            if (bHead != null) crouchHeadDrop = headBefore - Vector3.Dot(bHead.position - model.position, up);
        }

        static void LegIK(Transform thigh, Transform shin, Transform foot, Vector3 target, Quaternion footRot, Vector3 fwd)
        {
            if (thigh == null || shin == null || foot == null) return;
            SolveArmIK(thigh, shin, foot, target, (thigh.position + target) * 0.5f + fwd * 0.6f);
            foot.rotation = footRot;
        }

        static void Turn(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null && Mathf.Abs(degrees) > 0.01f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        /// <summary>Sitting / kneeling while getting up: hips lowered, thighs and shins turned, body leaning forward.</summary>
        void ApplyGetUpPose(Knockdown.Pose p)
        {
            if (p.weight <= 0.001f || bHips == null) return;
            if (thighLen <= 0f) { thighLen = 0.4f; shinLen = 0.4f; }
            float w = p.weight;
            Vector3 right = model.right, up = model.up;
            float hipsY = Vector3.Dot(bHips.position - model.position, up);
            bHips.position -= up * ((hipsY - p.hipsHeight) * w);
            Turn(bThighL, -p.thighL * w, right); // negative = the leg swings forward
            Turn(bShinL, p.shinL * w, right);    // positive = the knee bends (shin goes back)
            Turn(bThighR, -p.thighR * w, right);
            Turn(bShinR, p.shinR * w, right);
            Turn(bFootL, -p.shinL * w * 0.5f, right);
            Turn(bFootR, -p.shinR * w * 0.7f, right);
            PoseTorso = p.torso * w;
            Turn(bTorso, PoseTorso, right);
            Turn(bHead, -PoseTorso * 0.5f, right);
        }

        void UpdateHitboxes()
        {
            if (hbHead == null) return;
            // bone-following hitboxes, measured in body space (the body can be tilted or upside down)
            float top = 1.8f - crouchHeadDrop;
            Vector3 head = bHead != null ? transform.InverseTransformPoint(bHead.position) : Vector3.zero;
            if (bHead != null)
            {
                hbHead.SetPositionAndRotation(transform.TransformPoint(new Vector3(head.x, (head.y + top) * 0.5f, head.z)), transform.rotation);
                ((SphereCollider)hitboxes[0]).radius = Mathf.Max(0.12f, (top - head.y) * 0.5f);
            }
            if (bHips != null && bHead != null)
            {
                Vector3 hip = transform.InverseTransformPoint(bHips.position);
                float h = Mathf.Max(0.2f, head.y - hip.y);
                hbBody.SetPositionAndRotation(transform.TransformPoint(new Vector3(hip.x, hip.y + h * 0.5f, hip.z)), transform.rotation);
                ((BoxCollider)hitboxes[1]).size = new Vector3(0.5f, h, 0.36f);
                float lh = Mathf.Max(0.2f, hip.y);
                hbLegs.SetPositionAndRotation(transform.TransformPoint(new Vector3(hip.x, lh * 0.5f, hip.z)), transform.rotation);
                ((BoxCollider)hitboxes[2]).size = new Vector3(0.44f, lh, 0.3f);
            }
        }

        // ======================= procedural mode =======================

        void BuildProcedural()
        {
            var skin = MatCache.Flat(new Color(0.85f, 0.66f, 0.52f));
            var dark = MatCache.Flat(new Color(0.12f, 0.12f, 0.13f));
            var metal = MatCache.Flat(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.7f);
            var visor = MatCache.Flat(new Color(0.2f, 0.9f, 1f), 0.95f);
            var tc = MatCache.Flat(TeamColor(0));
            var td = MatCache.Flat(TeamDark(0));

            hips = Pivot(model, "Hips", new Vector3(0f, 0.95f, 0f));
            legL = Pivot(hips, "LegL", new Vector3(-0.11f, 0f, 0f));
            legR = Pivot(hips, "LegR", new Vector3(0.11f, 0f, 0f));
            Team(Part(legL, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.9f, 0.2f), tc));
            Team(Part(legR, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.9f, 0.2f), tc));
            Part(legL, new Vector3(0f, -0.88f, 0.04f), new Vector3(0.19f, 0.1f, 0.28f), dark);
            Part(legR, new Vector3(0f, -0.88f, 0.04f), new Vector3(0.19f, 0.1f, 0.28f), dark);
            Part(hips, new Vector3(0f, 0.02f, 0f), new Vector3(0.46f, 0.1f, 0.3f), dark);
            Cyl(hips, new Vector3(-0.28f, 0f, -0.04f), 0.065f, 0.42f, metal);
            Cyl(hips, new Vector3(0.28f, 0f, -0.04f), 0.065f, 0.42f, metal);
            hookOriginL = Pivot(hips, "HookL", new Vector3(-0.28f, 0f, 0.18f));
            hookOriginR = Pivot(hips, "HookR", new Vector3(0.28f, 0f, 0.18f));

            spine = Pivot(hips, "Spine", new Vector3(0f, 0.05f, 0f));
            Team(Part(spine, new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.6f, 0.28f), tc));
            TeamDarkPart(Part(spine, new Vector3(0f, 0.33f, 0.02f), new Vector3(0.53f, 0.34f, 0.31f), td));
            head = Pivot(spine, "Head", new Vector3(0f, 0.62f, 0f));
            Part(head, new Vector3(0f, 0.1f, 0f), new Vector3(0.22f, 0.22f, 0.22f), skin);
            TeamDarkPart(Part(head, new Vector3(0f, 0.18f, -0.01f), new Vector3(0.27f, 0.13f, 0.28f), td));
            Part(head, new Vector3(0f, 0.11f, 0.115f), new Vector3(0.22f, 0.06f, 0.02f), visor);

            aimPivot = Pivot(spine, "Aim", new Vector3(0f, 0.5f, 0f));
            Team(Part(aimPivot, new Vector3(0.18f, -0.07f, 0.17f), new Vector3(0.1f, 0.1f, 0.4f), tc, new Vector3(8f, -12f, 0f)));
            Team(Part(aimPivot, new Vector3(-0.12f, -0.09f, 0.27f), new Vector3(0.1f, 0.1f, 0.5f), tc, new Vector3(8f, 25f, 0f)));
            weaponHolder = Pivot(aimPivot, "Weapon", new Vector3(0.08f, -0.13f, 0.42f));

            AddHitbox(head, new Vector3(0f, 0.12f, 0f), HitRegion.Head, null, 0.17f);
            AddHitbox(spine, new Vector3(0f, 0.33f, 0f), HitRegion.Body, new Vector3(0.54f, 0.72f, 0.36f), 0f);
            AddHitbox(hips, new Vector3(0f, -0.47f, 0f), HitRegion.Legs, new Vector3(0.44f, 0.95f, 0.3f), 0f);
        }

        // ======================= shared =======================

        Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        MeshRenderer Part(Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
        {
            var r = Prim.Part(parent, PrimitiveType.Cube, pos, scale, m, euler).GetComponent<MeshRenderer>();
            BodyRenderers.Add(r);
            return r;
        }

        void Cyl(Transform parent, Vector3 pos, float radius, float len, Material m)
        {
            var r = Prim.Part(parent, PrimitiveType.Cylinder, pos, new Vector3(radius * 2f, len * 0.5f, radius * 2f), m, new Vector3(90f, 0f, 0f)).GetComponent<MeshRenderer>();
            BodyRenderers.Add(r);
        }

        void Team(MeshRenderer r) => teamParts.Add(r);
        void TeamDarkPart(MeshRenderer r) => teamDarkParts.Add(r);

        Transform AddHitbox(Transform parent, Vector3 pos, HitRegion region, Vector3? box, float radius)
        {
            var go = new GameObject("HB_" + region);
            go.layer = Layers.Hitbox;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Collider c;
            if (box.HasValue) { var b = go.AddComponent<BoxCollider>(); b.size = box.Value; c = b; }
            else { var s = go.AddComponent<SphereCollider>(); s.radius = radius; c = s; }
            c.isTrigger = true;
            var hb = go.AddComponent<Hitbox>();
            hb.avatar = av;
            hb.region = region;
            hitboxes.Add(c);
            return go.transform;
        }

        public void SetTeam(int t)
        {
            if (t == team) return;
            team = t;
            if (HasCharacter)
            {
                if (!Uniforms.Dress(charModel, t, jersey)) RecolorCharacter(charModel, t);
                return;
            }
            var a = MatCache.Flat(TeamColor(t));
            var d = MatCache.Flat(TeamDark(t));
            foreach (var r in teamParts) r.sharedMaterial = a;
            foreach (var r in teamDarkParts) r.sharedMaterial = d;
        }

        public void SetFirstPerson(bool fp)
        {
            firstPerson = fp;
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = fp ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        bool replayHidden;
        /// <summary>Hides the real body while the death replay shows its ghosts (hitboxes stay where they are).</summary>
        public void SetReplayHidden(bool h)
        {
            replayHidden = h;
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = h;
        }

        public void SetVisible(bool v)
        {
            if (model != null) model.gameObject.SetActive(v);
            foreach (var c in hitboxes) if (c) c.enabled = v;
        }

        /// <summary>The skin this avatar shows on a weapon: the owner's pick (synced), a fixed one per bot name.</summary>
        int SkinFor(int id)
        {
            if (av == null) return 0;
            if (av.IsBot) return WeaponSkins.ForBot(av.botName.Value.ToString(), id);
            var s = av.Session;
            return s != null ? WeaponSkins.Unpack(s.skins.Value, id) : 0;
        }

        /// <summary>The owner changed skins: repaint the weapon in hand.</summary>
        public void RefreshWorldWeapon()
        {
            if (weaponObj != null) SetWorldWeapon(weaponId);
        }

        public void SetWorldWeapon(int id)
        {
            if (weaponHolder == null) return;
            weaponId = id;
            if (weaponObj != null) Destroy(weaponObj);
            weaponObj = WeaponModelFactory.Build(id, SkinFor(id));
            weaponObj.transform.SetParent(weaponHolder, false);
            weaponBaseRot = !HasCharacter && WeaponDB.Get(id).kind == WeaponKind.Knife ? Quaternion.Euler(-60f, 0f, 0f) : Quaternion.identity;
            weaponObj.transform.localRotation = weaponBaseRot;
            weaponAnim = WeaponAnimator.Attach(weaponObj, id);
            if (av != null && !av.IsLocalHuman) // the local player already hears and sees this on the first-person weapon
            {
                weaponAnim.Sound = (snd, vol) => AudioPool.Play3D(snd, av.EyePosition, vol, 0.05f, SoundRange.Handling);
                weaponAnim.Eject = EjectCasing;
            }
            WorldMuzzle = FindDeep(weaponObj.transform, "Muzzle");
            gripR = FindDeep(weaponObj.transform, "GripR");
            gripL = FindDeep(weaponObj.transform, "GripL");
            gripRest = gripR != null && WeaponDB.Get(id).kind != WeaponKind.Knife ? weaponObj.transform.InverseTransformPoint(gripR.position) : Vector3.zero;
            SetFirstPerson(firstPerson);
            if (replayHidden) SetReplayHidden(true);
        }

        public void FireKick()
        {
            kick = 1f;
            if (weaponAnim != null) weaponAnim.Fire();
        }

        /// <summary>Reload commands for the third-person weapon.</summary>
        public void PlayWeaponAnim(WeaponAnim a, float dur)
        {
            if (weaponAnim != null) weaponAnim.Play(a, dur);
        }

        void EjectCasing(CasingKind kind, Vector3 pos)
        {
            if (!model.gameObject.activeInHierarchy || replayHidden) return;
            Transform t = weaponHolder;
            Vector3 vel = weaponId == WeaponDB.Magnum
                ? Vector3.down * 0.5f - t.forward * Random.Range(0.1f, 0.5f)
                : t.right * Random.Range(1.5f, 2.4f) + Vector3.up * Random.Range(1f, 1.8f);
            Effects.Casing(kind, pos, t.rotation, vel + Velocity);
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        public void Animate(float dt)
        {
            if ((av == null && !puppet) || model == null || dt <= 0f) return;
            Vector3 pos = transform.position;
            Vector3 vel;
            if (av != null && av.IsOwner) vel = av.move.velocity;
            else
            {
                Vector3 raw = (pos - lastPos) / dt;
                if (raw.sqrMagnitude > 2500f) raw = Vector3.zero; // teleport
                estVel = Vector3.Lerp(estVel, raw, 1f - Mathf.Exp(-12f * dt));
                vel = estVel;
            }
            lastPos = pos;
            Velocity = vel;

            Vector3 up = transform.up;
            bool knocked = av != null && av.knockdown != null && av.knockdown.Active;
            float spd = knocked ? 0f : Vector3.ProjectOnPlane(vel, up).magnitude;
            bool air = !knocked && (Mathf.Abs(Vector3.Dot(vel, up)) > 1.2f || (av != null && av.IsOwner && !av.move.grounded));
            float c = Crouch;
            kick = Mathf.MoveTowards(kick, 0f, dt * 8f);

            if (HasCharacter)
            {
                model.localScale = Vector3.one; // crouching bends the knees (CrouchPose), it never squashes the body
                speedParam = Mathf.Lerp(speedParam, air ? 0f : spd, 1f - Mathf.Exp(-10f * dt));
                if (animator != null) animator.SetFloat("Speed", speedParam);
            }
            else
            {
                phase += spd * dt * 2.3f;
                float swing = air ? 22f : Mathf.Sin(phase) * Mathf.Clamp01(spd / 5f) * 38f;
                legL.localRotation = Quaternion.Euler(air ? -swing : swing, 0f, 0f);
                legR.localRotation = Quaternion.Euler(air ? swing * 0.4f : -swing, 0f, 0f);
                hips.localPosition = new Vector3(0f, 0.95f - 0.42f * c, 0f);
                float legScale = 1f - 0.45f * c;
                legL.localScale = new Vector3(1f, legScale, 1f);
                legR.localScale = new Vector3(1f, legScale, 1f);
                float p = Pitch;
                spine.localRotation = Quaternion.Euler(p * 0.25f, 0f, -Lean * 28f);
                head.localRotation = Quaternion.Euler(p * 0.55f, 0f, 0f);
                aimPivot.localRotation = Quaternion.Euler(p * 0.75f - kick * 6f, 0f, 0f);
                aimPivot.localPosition = new Vector3(0f, 0.5f, -kick * 0.05f);
            }

            if (!air && spd > 3.4f && av != null && av.alive.Value)
            {
                stepTimer -= dt * spd / 5.5f;
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.38f;
                    // only your own steps are flat (2D); bots are owned by the host but must be heard from where they are
                    if (av.IsLocalHuman) AudioPool.Play2D("step", 0.25f, 0.15f);
                    else AudioPool.Play3D("step", pos, 0.8f, 0.15f, SoundRange.Step);
                }
            }
        }
    }
}

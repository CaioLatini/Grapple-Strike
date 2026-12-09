using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// First-person weapon + arms. <see cref="WeaponAnimator"/> moves the weapon's parts and the hand markers; this class
    /// adds bob, sway, deploy, recoil and knife slashes, aligns the sights when aiming, and stretches the arms to the hands.
    /// </summary>
    public class Viewmodel : MonoBehaviour
    {
        class Arm
        {
            public Transform marker, forearm, hand;
            public Vector3 restGrip, shoulder; // viewmodel space, weapon at the hip
        }

        Transform holder, armsRoot;
        GameObject model;
        WeaponProfile def;
        WeaponAnimator anim;
        readonly Arm[] arms = new Arm[2];
        public Transform Muzzle { get; private set; }
        public Transform Sight { get; private set; }
        public WeaponAnimator Anim => anim;

        float deployT = 1f;
        bool wasGrounded = true;
        float lastVy, landAmt, landT = 10f, strafeRoll;
        float slashStart = -10f;
        bool slashHeavy;
        Vector2 sway;
        float bob;
        bool hidden;
        bool hasSight;
        Vector3 sightLocal; // sight point in holder space, weapon at rest
        static readonly Vector3 BasePos = new Vector3(0.19f, -0.2f, 0.36f);

        void Awake()
        {
            holder = new GameObject("Holder").transform;
            holder.SetParent(transform, false);
            holder.gameObject.layer = Layers.Viewmodel;
        }

        int team;

        /// <summary>The skin of the weapon in hand was changed: rebuild it.</summary>
        public void RefreshSkin()
        {
            if (def != null && model != null) Show(def, team);
        }

        public void Show(WeaponProfile d, int team)
        {
            def = d;
            this.team = team;
            inspectStart = -10f;
            if (model != null) Destroy(model);
            if (armsRoot != null) Destroy(armsRoot.gameObject);
            model = WeaponModelFactory.Build(d.id, WeaponSkins.Selected(d.id));
            model.transform.SetParent(holder, false);
            if (d.id == WeaponDB.Katana)
            {
                // two-hand guard low on the right, blade up and a little forward, clear of the crosshair
                model.transform.localPosition = new Vector3(0.04f, -0.03f, 0.0f);
                model.transform.localRotation = Quaternion.Euler(-50f, 6f, 18f);
            }
            else if (d.kind == WeaponKind.Knife)
            {
                model.transform.localPosition = new Vector3(0.02f, -0.02f, 0.02f);
                model.transform.localRotation = Quaternion.Euler(-25f, -20f, 35f);
            }
            Muzzle = AvatarVisuals.FindDeep(model.transform, "Muzzle");
            Sight = AvatarVisuals.FindDeep(model.transform, "Sight");
            hasSight = Sight != null && (d.sight == SightType.Iron || d.sight == SightType.RedDot);
            if (hasSight) sightLocal = holder.InverseTransformPoint(Sight.position);

            anim = WeaponAnimator.Attach(model, d.id);
            anim.Sound = (id, vol) => AudioPool.Play2D(id, vol);
            anim.Eject = EjectCasing;

            BuildArms(team, d.kind == WeaponKind.Knife && d.id != WeaponDB.Katana);
            foreach (var go in new[] { model, armsRoot.gameObject })
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                Layers.SetRecursive(go, Layers.Viewmodel);
            }
            deployT = 0f;
        }

        // ======================= arms =======================

        void BuildArms(int team, bool knife)
        {
            armsRoot = new GameObject("Arms").transform;
            armsRoot.SetParent(transform, false); // not on the weapon: the shoulders must not turn with it
            var sleeve = MatCache.Flat(AvatarVisuals.TeamColor(team));
            var glove = MatCache.Flat(new Color(0.1f, 0.1f, 0.1f));
            arms[0] = arms[1] = null;
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 0;
                if (knife && !right) continue;
                var marker = AvatarVisuals.FindDeep(model.transform, right ? "GripR" : "GripL");
                if (marker == null) continue;
                Vector3 gp = BasePos + holder.InverseTransformPoint(marker.position);
                arms[i] = new Arm
                {
                    marker = marker,
                    restGrip = gp,
                    shoulder = gp + new Vector3(right ? 0.1f : -0.14f, -0.24f, -0.34f),
                    forearm = Prim.Part(armsRoot, PrimitiveType.Cube, Vector3.zero, Vector3.one, sleeve, default, "Forearm").transform,
                    hand = Prim.Part(armsRoot, PrimitiveType.Cube, Vector3.zero, new Vector3(0.058f, 0.068f, 0.08f), glove, default, "Hand").transform,
                };
            }
        }

        /// <summary>Stretches each forearm from its (off-screen) shoulder to wherever the animation put the hand.</summary>
        void UpdateArms()
        {
            foreach (var a in arms)
            {
                if (a == null || a.marker == null) continue;
                Vector3 gp = transform.InverseTransformPoint(a.marker.position);
                // shoulders follow sideways but hardly rise: raising the weapon makes the forearm steeper, clear of the stock
                Vector3 start = a.shoulder + Vector3.Scale(gp - a.restGrip, new Vector3(0.6f, 0.1f, 0.6f));
                Vector3 d = gp - start;
                float len = Mathf.Max(0.05f, d.magnitude);
                Quaternion rot = Quaternion.LookRotation(d / len);
                a.forearm.localPosition = (gp + start) * 0.5f;
                a.forearm.localRotation = rot;
                a.forearm.localScale = new Vector3(0.064f, 0.064f, len);
                a.hand.localPosition = gp;
                a.hand.localRotation = rot;
            }
        }

        // ======================= commands =======================

        public void Fire()
        {
            CancelInspect();
            if (anim != null) anim.Fire();
        }

        public void PlayAnim(WeaponAnim a, float dur)
        {
            CancelInspect();
            if (anim != null) anim.Play(a, dur);
        }

        public void Slash(bool heavy) { CancelInspect(); slashStart = Time.time; slashHeavy = heavy; slashSide = -slashSide; }

        // ======================= inspect (F) =======================

        /// <summary>Inspect key: the weapon is brought up and turned over in the hands (first person only).</summary>
        public const KeyCode InspectKey = KeyCode.F;
        public const float InspectTime = 3.4f;
        float inspectStart = -10f;
        public bool Inspecting => Time.time - inspectStart < InspectTime;
        public void Inspect() { if (!Inspecting && deployT >= 1f) inspectStart = Time.time; }
        public void CancelInspect() => inspectStart = -10f;

        // guns: right side tilted toward the eye, a look at the top, then the left side (times are 0..1 of InspectTime)
        static readonly float[] InspT = { 0f, 0.14f, 0.4f, 0.5f, 0.6f, 0.84f, 1f };
        static readonly Vector3[] InspP =
        {
            Vector3.zero, new Vector3(-0.13f, 0.05f, -0.02f), new Vector3(-0.12f, 0.06f, -0.03f), new Vector3(-0.11f, 0.09f, 0f),
            new Vector3(-0.12f, 0.1f, 0.07f), new Vector3(-0.13f, 0.09f, 0.06f), Vector3.zero,
        };
        static readonly Vector3[] InspR =
        {
            Vector3.zero, new Vector3(-8f, -55f, 28f), new Vector3(-14f, -62f, 34f), new Vector3(-38f, -4f, 0f),
            new Vector3(6f, 48f, -32f), new Vector3(10f, 55f, -26f), Vector3.zero,
        };

        void InspectPose(float u, ref Vector3 pos, ref Quaternion rot)
        {
            float breathe = Mathf.Sin(u * 11f) * 1.2f; // a living hand, not a turntable
            if (def.kind == WeaponKind.Knife)
            {
                // blade laid across the screen, spine up, gliding slowly; then turned over to show the other face
                Quaternion inv = Quaternion.Inverse(model.transform.localRotation);
                Quaternion up = Quaternion.LookRotation(Vector3.left, Vector3.up) * Quaternion.Euler(0f, 0f, -8f);
                Quaternion mid = Quaternion.LookRotation(Vector3.left, Vector3.back);
                Quaternion down = Quaternion.LookRotation(Vector3.left, Vector3.down) * Quaternion.Euler(0f, 0f, 8f);
                float f1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.53f, u)), f2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.53f, 0.62f, u));
                Quaternion target = (f2 > 0f ? Quaternion.Slerp(mid, down, f2) : Quaternion.Slerp(up, mid, f1)) * Quaternion.Euler(breathe, 0f, 0f) * inv;
                float env = Mathf.SmoothStep(0f, 1f, u / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.85f) / 0.15f));
                Vector3 at = new Vector3(Mathf.Lerp(0.3f, 0.24f, u), Mathf.Lerp(0.0f, 0.02f, u), 0.55f);
                rot = Quaternion.Slerp(rot, target, env);
                pos = Vector3.Lerp(pos, at, env);
                return;
            }
            int i = 0;
            while (i < InspT.Length - 2 && u > InspT[i + 1]) i++;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(InspT[i], InspT[i + 1], u));
            float hold = Mathf.Sin(Mathf.Clamp01(u / 0.1f) * Mathf.PI * 0.5f) * (1f - Mathf.Clamp01((u - 0.9f) / 0.1f));
            pos += Vector3.Lerp(InspP[i], InspP[i + 1], k);
            rot *= Quaternion.Slerp(Quaternion.Euler(InspR[i]), Quaternion.Euler(InspR[i + 1]), k) * Quaternion.Euler(breathe * hold, 0f, breathe * 0.5f * hold);
        }
        float slashSide = 1f;
        public void SetHidden(bool h) => hidden = h;

        /// <summary>
        /// Casings fly in the world, which is drawn with a different FOV than the weapon. Convert the port's screen
        /// position to the main camera so they come out exactly where the ejection port appears.
        /// </summary>
        void EjectCasing(CasingKind kind, Vector3 pos)
        {
            var rig = CameraRig.Instance;
            var av = PlayerAvatar.Local;
            if (rig == null || av == null) return;
            Vector3 vp = rig.vmCam.WorldToViewportPoint(pos);
            vp.z = Mathf.Max(vp.z, 0.55f); // never right in front of the eye (it would cover the sights)
            Vector3 world = rig.cam.ViewportToWorldPoint(vp);
            Transform t = rig.transform;
            Vector3 vel = def.id == WeaponDB.Magnum
                ? -t.forward * Random.Range(0.1f, 0.5f) + Vector3.down * 0.5f
                : t.right * Random.Range(1.5f, 2.4f) + t.up * Random.Range(1f, 1.8f) - t.forward * Random.Range(0f, 0.5f);
            Effects.Casing(kind, world, t.rotation, vel + av.move.velocity);
        }

        // ======================= per-frame =======================

        void LateUpdate()
        {
            if (model == null || anim == null) return;
            var av = PlayerAvatar.Local;
            if (av == null) return;
            float dt = Time.deltaTime;
            bool show = !hidden && av.alive.Value;
            holder.gameObject.SetActive(show);
            armsRoot.gameObject.SetActive(show);
            anim.Empty = def.kind != WeaponKind.Knife && av.weapons.Mag == 0;

            deployT = Mathf.MoveTowards(deployT, 1f, dt / 0.3f);
            float spd = av.move.HorizontalSpeed;
            bool g = av.move.grounded;
            bob += dt * spd * 1.6f;
            float bobAmt = g ? Mathf.Clamp01(spd / 6f) : 0f;
            Vector3 bobOff = new Vector3(Mathf.Cos(bob) * 0.008f, Mathf.Abs(Mathf.Sin(bob)) * 0.01f, 0f) * bobAmt;

            if (!GameUI.InputBlocked)
                sway += new Vector2(-Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * 0.0025f;
            sway = Vector2.ClampMagnitude(Vector2.Lerp(sway, Vector2.zero, 1f - Mathf.Exp(-10f * dt)), 0.04f);
            float airY = g ? 0f : -Mathf.Clamp(Vector3.Dot(av.move.velocity, av.transform.up) * 0.003f, -0.025f, 0.025f);
            // landing: the weapon dips with the impact and springs back; strafing tilts it a little
            if (g && !wasGrounded) { landAmt = Mathf.Clamp01(-lastVy / 9f); landT = 0f; }
            wasGrounded = g;
            lastVy = Vector3.Dot(av.move.velocity, av.transform.up);
            landT += dt;
            float land = landAmt * Mathf.Sin(Mathf.Min(landT / 0.32f, 1f) * Mathf.PI) * Mathf.Exp(-landT * 3f);
            float strafe = Vector3.Dot(av.move.velocity, av.transform.right);
            strafeRoll = Mathf.Lerp(strafeRoll, Mathf.Clamp(-strafe * 0.45f, -4f, 4f), 1f - Mathf.Exp(-8f * dt));

            // ---------- hip pose
            Vector3 pos = BasePos + bobOff + (Vector3)sway + anim.PosePos + new Vector3(0f, airY - 0.25f * (1f - deployT) - land * 0.035f, -anim.RecoilBack);
            Quaternion rot = Quaternion.Euler(50f * (1f - deployT) + land * 4f, 0f, strafeRoll) * anim.PoseRot * Quaternion.Euler(-anim.RecoilUp, 0f, anim.RecoilRoll);

            // ---------- aiming pose: the sight sits exactly on the line of the next bullet, recoil included
            float a = hasSight ? Mathf.SmoothStep(0f, 1f, av.weapons.AdsAmount) : 0f;
            if (a > 0f)
            {
                Quaternion aimRot = Quaternion.Slerp(Quaternion.identity, anim.PoseRot, 0.25f) * Quaternion.Euler(0f, 0f, anim.RecoilRoll * 0.5f);
                Vector3 sightPoint = new Vector3(0f, 0f, def.adsDistance - anim.RecoilBack * 0.6f + anim.PosePos.z * 0.5f);
                Vector3 aimPos = sightPoint - aimRot * sightLocal; // rotates around the sight, so it never leaves the line
                Quaternion toBullet = BulletRotation(av);
                pos = Vector3.Lerp(pos, toBullet * aimPos, a);
                rot = Quaternion.Slerp(rot, toBullet * aimRot, a);
            }

            if (def.id == WeaponDB.Katana)
            {
                // left button = horizontal cut (right to left, blade flat, edge leading);
                // right button = vertical cut (raised overhead, chops down). Quick wind-up, fast strike, slower recovery.
                float ku = (Time.time - slashStart) / 0.45f;
                if (ku >= 0f && ku < 1f)
                {
                    float w = ku < 0.14f ? Mathf.SmoothStep(0f, 1f, ku / 0.14f) : ku > 0.5f ? 1f - Mathf.SmoothStep(0f, 1f, (ku - 0.5f) / 0.5f) : 1f;
                    float sw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.36f, ku));
                    Quaternion target;
                    Vector3 off;
                    if (!slashHeavy)
                    {
                        // blade along +z with the edge below (-y): roll -90 puts the edge to the left, then the sweep
                        target = Quaternion.Euler(0f, Mathf.Lerp(65f, -75f, sw), 0f) * Quaternion.Euler(0f, 0f, -90f);
                        off = new Vector3(Mathf.Lerp(0.12f, -0.22f, sw), 0.09f, 0.08f);
                    }
                    else
                    {
                        // from pointing up (a little back, edge forward) down to pointing ahead and low
                        target = Quaternion.Euler(Mathf.Lerp(-100f, 35f, sw), -4f, 0f);
                        off = new Vector3(-0.1f, Mathf.Lerp(0.16f, -0.02f, sw), Mathf.Lerp(0f, 0.12f, sw));
                    }
                    Quaternion toTarget = target * Quaternion.Inverse(model.transform.localRotation);
                    rot *= Quaternion.Slerp(Quaternion.identity, toTarget, w);
                    pos += off * w;
                }
            }
            float su = def.id == WeaponDB.Katana ? -1f : (Time.time - slashStart) / (slashHeavy ? 0.5f : 0.3f);
            if (su >= 0f && su < 1f)
            {
                float s = Mathf.Sin(su * Mathf.PI);
                if (slashHeavy) { pos += new Vector3(-0.05f, 0.03f, 0.16f) * s; rot *= Quaternion.Euler(-20f * s, -10f * s, 0f); }
                else rot *= Quaternion.Euler(25f * s, -70f * s, 30f * s);
            }

            // inspect: started with F, dropped by anything that needs the weapon
            if (Inspecting && (!show || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetKeyDown(KeyCode.R) ||
                Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Alpha3) ||
                Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f || av.weapons.Reloading || av.weapons.AdsAmount > 0.05f || av.weapons.Zoom > 0))
                CancelInspect();
            if (show && !GameUI.InputBlocked && Input.GetKeyDown(InspectKey) && !(KillReplay.Instance != null && KillReplay.Instance.Playing))
                Inspect();
            if (Inspecting) InspectPose((Time.time - inspectStart) / InspectTime, ref pos, ref rot);

            holder.localPosition = pos;
            holder.localRotation = rot;
            UpdateArms();
        }

        /// <summary>Rotation that points the weapon camera's forward at the screen position where the next bullet goes.</summary>
        static Quaternion BulletRotation(PlayerAvatar av)
        {
            var rig = CameraRig.Instance;
            if (rig == null) return Quaternion.identity;
            Vector3 d = av.BulletDirInView;
            if (d.z < 0.1f) return Quaternion.identity;
            float k = Mathf.Tan(rig.vmCam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(rig.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Quaternion.FromToRotation(Vector3.forward, new Vector3(d.x / d.z * k, d.y / d.z * k, 1f));
        }
    }
}

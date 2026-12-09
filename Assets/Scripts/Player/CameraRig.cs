using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Local player's camera: first-person view with CS-style view punch, sniper zoom, viewmodel camera and spectator mode.</summary>
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance;
        public Camera cam, vmCam;
        public Viewmodel viewmodel;
        PlayerAvatar local;
        float dip, dipVel;
        PlayerAvatar specTarget;
        float deadSince = -10f;
        Vector3 deathPos;
        readonly List<GameObject> disabled = new List<GameObject>();

        public PlayerAvatar SpecTarget => specTarget;

        /// <summary>Where the hook is fired from and toward: the camera pose (first person only).</summary>
        public Transform HookAim { get; private set; }

        /// <summary>How long the death camera stays on your killer before switching to spectator (s).</summary>
        public const float KillCamTime = 4f;
        PlayerAvatar killer;
        public PlayerAvatar Killer => killer;
        public int KillWeapon { get; private set; } = -1;
        public bool KillHead { get; private set; }
        public float KillDistance { get; private set; }
        public bool KillCamActive => local != null && !local.alive.Value && killer != null && killer.IsSpawned && Time.time - deadSince < KillCamTime;
        public bool JustDied => local != null && !local.alive.Value && Time.time - deadSince < KillCamTime;

        public void SetKiller(PlayerAvatar k, int weaponId, bool head)
        {
            if (Time.time - deadSince > 1f && local != null) { deadSince = Time.time; deathPos = local.EyePosition; }
            killer = k != local ? k : null;
            if (KillReplay.Instance != null) KillReplay.Instance.OnDeath(killer);
            KillWeapon = weaponId;
            KillHead = head;
            KillDistance = killer != null ? Vector3.Distance(killer.transform.position, deathPos) : 0f;
        }

        public static CameraRig Create(PlayerAvatar owner)
        {
            var go = new GameObject("CameraRig");
            go.tag = "MainCamera";
            var rig = go.AddComponent<CameraRig>();
            rig.local = owner;

            foreach (var c in Camera.allCameras)
            {
                if (c.gameObject == go) continue;
                c.gameObject.SetActive(false);
                rig.disabled.Add(c.gameObject);
            }
            foreach (var l in FindObjectsByType<AudioListener>())
            {
                if (l.gameObject.activeSelf && l.gameObject != go) { l.gameObject.SetActive(false); rig.disabled.Add(l.gameObject); }
            }

            rig.cam = go.AddComponent<Camera>();
            rig.cam.nearClipPlane = 0.03f;
            rig.cam.farClipPlane = 1500f;
            rig.cam.cullingMask = ~(1 << Layers.Viewmodel);
            rig.cam.fieldOfView = GameSettings.VerticalFov();
            var map = MapRuntime.Instance;
            if (map != null && map.solidSky)
            {
                rig.cam.clearFlags = CameraClearFlags.SolidColor;
                rig.cam.backgroundColor = map.skyColor;
            }
            go.AddComponent<AudioListener>();

            var vmGo = new GameObject("ViewmodelCam");
            vmGo.transform.SetParent(go.transform, false);
            rig.vmCam = vmGo.AddComponent<Camera>();
            rig.vmCam.clearFlags = CameraClearFlags.Depth;
            rig.vmCam.cullingMask = 1 << Layers.Viewmodel;
            rig.vmCam.depth = rig.cam.depth + 1;
            rig.vmCam.nearClipPlane = 0.01f;
            rig.vmCam.farClipPlane = 10f;
            rig.vmCam.fieldOfView = 62f;

            // color grade: the weapon camera (drawn last) grades everything; the world camera only when the weapon camera is off
            ToonPost.Attach(rig.cam, true).deferGradeTo = rig.vmCam;
            ToonPost.Attach(rig.vmCam, true);

            var vm = new GameObject("Viewmodel");
            vm.layer = Layers.Viewmodel;
            vm.transform.SetParent(go.transform, false);
            rig.viewmodel = vm.AddComponent<Viewmodel>();
            rig.HookAim = new GameObject("HookAim").transform;
            go.AddComponent<KillReplay>();

            go.transform.SetPositionAndRotation(owner.EyePosition, owner.transform.rotation);
            Instance = rig;
            return rig;
        }

        void OnDestroy()
        {
            foreach (var g in disabled) if (g != null) g.SetActive(true);
            if (HookAim != null) Destroy(HookAim.gameObject);
            if (Instance == this) Instance = null;
        }

        public void Dip(float impactSpeed)
        {
            dip = -Mathf.Clamp(impactSpeed * 0.012f, 0f, 0.12f);
        }

        public void OnLocalDied()
        {
            if (Time.time - deadSince > 1f)
            {
                deadSince = Time.time;
                if (local != null) deathPos = local.EyePosition;
            }
            if (KillReplay.Instance != null) KillReplay.Instance.OnDeath(killer);
            specTarget = null;
        }

        void LateUpdate()
        {
            if (local == null) return;
            float dt = Time.deltaTime;
            dip = Mathf.SmoothDamp(dip, 0f, ref dipVel, 0.12f);
            float baseFov = GameSettings.VerticalFov();

            var replayNow = KillReplay.Instance;
            if (replayNow != null && replayNow.Playing)
            {
                // the replay can keep playing after being revived for the next round (round end and freeze time)
                vmCam.enabled = false;
                viewmodel.SetHidden(true);
                replayNow.DriveCamera(this);
                return;
            }

            if (local.alive.Value)
            {
                specTarget = null;
                killer = null;
                var w = local.weapons;
                int z = w.Zoom;
                if (local.Knocked)
                {
                    // first person from the head of the body while it tumbles, sits and kneels
                    Quaternion headRot = local.visuals.ModelRotation * Quaternion.Euler(local.PitchLocal + local.visuals.PoseTorso * 0.5f, 0f, 0f);
                    transform.SetPositionAndRotation(local.visuals.HeadCamPosition, headRot);
                }
                else transform.SetPositionAndRotation(local.EyePosition + local.transform.up * dip, local.ViewRotation);
                HookAim.SetPositionAndRotation(transform.position, transform.rotation);
                cam.fieldOfView = z > 0 ? w.Current.zoomFovs[z - 1] : ZoomedFov(baseFov, w.Current.adsFovMul, Mathf.SmoothStep(0f, 1f, w.AdsAmount));
                bool hideVm = z > 0 || local.Knocked;
                vmCam.enabled = !hideVm;
                viewmodel.SetHidden(hideVm);
                return;
            }

            vmCam.enabled = false;
            if (KillCamActive) { KillCam(dt, baseFov); return; }
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov, 1f - Mathf.Exp(-6f * dt));
            if (Time.time - deadSince < 2.2f) { Orbit(deathPos, dt); return; }

            if (specTarget == null || !specTarget.alive.Value || !specTarget.IsSpawned ||
                (Input.GetMouseButtonDown(0) && !GameUI.InputBlocked))
                NextTarget();
            if (specTarget == null) { Orbit(deathPos, dt); return; }

            Quaternion rot = specTarget.transform.rotation * Quaternion.Euler(specTarget.Pitch * 0.6f + 8f, 0f, 0f);
            Vector3 pivot = specTarget.EyePosition;
            Vector3 desired = pivot - rot * Vector3.forward * 3f + rot * Vector3.right * 0.5f;
            Vector3 d = desired - pivot;
            if (Physics.SphereCast(pivot, 0.2f, d.normalized, out var hit, d.magnitude, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                desired = pivot + d.normalized * Mathf.Max(0.2f, hit.distance - 0.1f);
            float k = 1f - Mathf.Exp(-15f * dt);
            transform.position = Vector3.Lerp(transform.position, desired, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);
        }

        /// <summary>
        /// Aiming magnification: adsFovMul is 1 / zoom (0.667 = 1.5x). Real optical zoom (the tangent of the half angle
        /// shrinks), blended in by how far the weapon is raised.
        /// </summary>
        public static float ZoomedFov(float baseFov, float fovMul, float amount)
        {
            float full = 2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * fovMul) * Mathf.Rad2Deg;
            return Mathf.Lerp(baseFov, full, amount);
        }

        /// <summary>
        /// Death camera: rises a little from where you died, turns to face your killer, follows them and zooms in
        /// so they fill a few meters of the frame.
        /// </summary>
        void KillCam(float dt, float baseFov)
        {
            Vector3 target = killer.alive.Value ? killer.EyePosition : killer.transform.position + Vector3.up * 0.5f;
            Vector3 basePos = deathPos + Vector3.up * 0.5f;
            Vector3 toKiller = target - basePos;
            float dist = Mathf.Max(0.5f, toKiller.magnitude);
            Vector3 back = -toKiller / dist * 1.4f + Vector3.up * 0.4f;
            Vector3 desired = basePos + back;
            if (Physics.SphereCast(basePos, 0.2f, back.normalized, out var hit, back.magnitude, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                desired = basePos + back.normalized * Mathf.Max(0f, hit.distance - 0.1f);
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-5f * dt));
            Quaternion look = Quaternion.LookRotation(target - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-7f * dt));
            float frame = 2f * Mathf.Atan(2.2f / Vector3.Distance(transform.position, target)) * Mathf.Rad2Deg;
            float wantFov = Mathf.Clamp(frame, 15f, baseFov);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantFov, 1f - Mathf.Exp(-2.5f * dt));
        }

        void Orbit(Vector3 center, float dt)
        {
            Quaternion rot = Quaternion.Euler(30f, Time.time * 25f, 0f);
            transform.position = center + rot * Vector3.back * 4.5f;
            transform.LookAt(center);
        }

        void NextTarget()
        {
            var list = new List<PlayerAvatar>();
            foreach (var a in PlayerAvatar.All)
                if (a != null && a != local && a.IsSpawned && a.alive.Value) list.Add(a);
            if (list.Count == 0) { specTarget = null; return; }
            list.Sort((a, b) =>
            {
                int ta = a.team.Value == local.team.Value ? 0 : 1;
                int tb = b.team.Value == local.team.Value ? 0 : 1;
                return ta != tb ? ta.CompareTo(tb) : a.NetworkObjectId.CompareTo(b.NetworkObjectId);
            });
            int idx = specTarget != null ? list.IndexOf(specTarget) : -1;
            specTarget = list[(idx + 1) % list.Count];
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Animation commands. Sent over the network so everyone sees the same reloads.</summary>
    public enum WeaponAnim : byte { Reload, ReloadEmpty, Shell, ShellEnd, Cancel }

    /// <summary>
    /// Drives the moving parts of one weapon model (bolt/slide, pump, magazine, cylinder, trigger, hammer) and the
    /// hand markers (GripR / GripL). Used by the first-person viewmodel and by every third-person weapon: the arms
    /// follow the markers, so hands really carry the magazine, pump the shotgun and work the bolt.
    ///
    /// All motion is evaluated from timers, so it always fits the gameplay timings (fire interval, reload time).
    /// Parts are looked up by name and are all optional: models without them just skip that motion.
    /// </summary>
    public class WeaponAnimator : MonoBehaviour
    {
        class Part
        {
            public Transform t;
            public Vector3 pos, scale;
            public Quaternion rot;

            public void Reset()
            {
                t.localPosition = pos;
                t.localRotation = rot;
                t.localScale = scale;
            }
        }

        struct Ev
        {
            public float at;
            public bool reload;
            public Action act;
        }

        enum Mode { None, Magazine, Revolver, Shells }

        /// <summary>Plays a mechanical sound (id, volume). Null = silent.</summary>
        public Action<string, float> Sound;
        /// <summary>Spawns an ejected casing at a world position. Null = none.</summary>
        public Action<CasingKind, Vector3> Eject;
        /// <summary>The magazine is empty: keeps the bolt open on weapons that lock open.</summary>
        public bool Empty;

        /// <summary>Whole-weapon pose offset (reload / pump presentation plus mechanical jolts).</summary>
        public Vector3 PosePos { get; private set; }
        public Quaternion PoseRot { get; private set; } = Quaternion.identity;
        /// <summary>Shot recoil of the whole weapon: meters backwards, degrees of muzzle rise and degrees of roll.</summary>
        public float RecoilBack => recoil.x;
        public float RecoilUp => recoil.y;
        public float RecoilRoll => recoil.z;

        // Debug / AutoTest read-outs
        public float ManualPull { get; private set; }
        public float BoltOpen { get; private set; }
        public float MagOffset => mag != null ? Vector3.Distance(mag.t.localPosition, mag.pos) : 0f;
        public float CraneOpen { get; private set; }
        public bool Reloading => mode != Mode.None;
        public Transform HandL => gripL != null ? gripL.t : null;
        public Transform MagHold => magHold;

        WeaponProfile def;
        WeaponAnimProfile prof;
        Part slide, bolt, boltCover, charge, pump, mag, trigger, hammer, crane, cylinder, rounds, shell, gripL, gripR;
        Transform magHold, chargeHold, boltHold, shellPort, ejectPort;

        float fireAt = -10f;
        float manualAt = -10f, manualDur = 1f;
        bool manualFromShot;
        float lockBlockedUntil = -10f;
        Mode mode;
        bool emptyReload;
        float reloadAt, reloadDur = 1f;
        float cylinderAngle, cylinderTarget;

        Vector3 recoil, recoilVel;
        Vector3 joltPos, joltPosVel, joltRot, joltRotVel;
        float wPose, wRack, wManual, wShell;
        readonly List<Ev> events = new List<Ev>();

        static readonly Vector3 Pouch = new Vector3(-0.1f, -0.42f, -0.06f);

        public static WeaponAnimator Attach(GameObject model, int weaponId)
        {
            var a = model.AddComponent<WeaponAnimator>();
            a.def = WeaponDB.Get(weaponId);
            a.prof = WeaponAnimProfile.Get(weaponId);
            a.slide = a.Find("Slide");
            a.bolt = a.Find("Bolt");
            a.boltCover = a.Find("BoltCover");
            a.charge = a.Find("Charge");
            a.pump = a.Find("Pump");
            a.mag = a.Find("Mag");
            a.trigger = a.Find("Trigger");
            a.hammer = a.Find("Hammer");
            a.crane = a.Find("Crane");
            a.cylinder = a.Find("Cylinder");
            a.rounds = a.Find("Rounds");
            a.shell = a.Find("Shell");
            a.gripL = a.Find("GripL");
            a.gripR = a.Find("GripR");
            a.magHold = AvatarVisuals.FindDeep(model.transform, "MagHold");
            a.chargeHold = AvatarVisuals.FindDeep(model.transform, "ChargeHold");
            a.boltHold = AvatarVisuals.FindDeep(model.transform, "BoltHold");
            a.shellPort = AvatarVisuals.FindDeep(model.transform, "ShellPort");
            a.ejectPort = AvatarVisuals.FindDeep(model.transform, "Eject");
            if (a.shell != null) a.shell.t.gameObject.SetActive(false);
            return a;
        }

        Part Find(string name)
        {
            var t = AvatarVisuals.FindDeep(transform, name);
            return t == null ? null : new Part { t = t, pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
        }

        // ======================= commands =======================

        public void Fire()
        {
            if (def.kind == WeaponKind.Knife) return;
            float now = Time.time;
            fireAt = now;
            float interval = 60f / Mathf.Max(1f, def.rpm);

            // Spring impulses sized so that a single shot peaks at the values in the profile.
            float w = prof.recoilSpeed;
            float gain = w * PeakGain(prof.recoilDamping);
            recoilVel += new Vector3(prof.recoilBack, prof.recoilUp, prof.recoilRoll * UnityEngine.Random.Range(-1f, 1f)) * gain;

            if (prof.cylinderStep != 0f) cylinderTarget += prof.cylinderStep;
            if (prof.action != ActionStyle.Auto) StartManual(now, interval, true);
            else if (prof.casing != CasingKind.None) At(now + 0.015f, false, EjectCasing);
        }

        /// <summary>Plays a reload command. 'dur' is how long the gameplay side takes for it.</summary>
        public void Play(WeaponAnim a, float dur)
        {
            float now = Time.time;
            switch (a)
            {
                case WeaponAnim.Reload:
                case WeaponAnim.ReloadEmpty:
                    ClearReloadEvents();
                    emptyReload = a == WeaponAnim.ReloadEmpty;
                    reloadAt = now;
                    reloadDur = Mathf.Max(0.1f, dur);
                    if (prof.reload == ReloadStyle.Revolver) StartRevolver();
                    else if (prof.reload == ReloadStyle.Magazine) StartMagazine();
                    break;

                case WeaponAnim.Shell:
                    ClearReloadEvents();
                    if (prof.reload != ReloadStyle.Shells) break;
                    mode = Mode.Shells;
                    reloadAt = now;
                    reloadDur = Mathf.Max(0.1f, dur);
                    At(now + reloadDur * 0.9f, true, () => { Snd("shell", 0.55f); Jolt(new Vector3(0f, 0.006f, 0.002f), new Vector3(-1.5f, 0f, 0f)); });
                    break;

                case WeaponAnim.ShellEnd:
                    ClearReloadEvents();
                    mode = Mode.None;
                    // Skip the idle lead-in, so the rack itself (unlocked -> closed) takes exactly 'dur'.
                    float full = dur / Mathf.Max(0.05f, prof.manual.closed - prof.manual.unlocked);
                    StartManual(now - prof.manual.unlocked * full, full, false);
                    break;

                case WeaponAnim.Cancel:
                    ClearReloadEvents();
                    mode = Mode.None;
                    break;
            }
        }

        void StartMagazine()
        {
            mode = Mode.Magazine;
            var tm = emptyReload ? prof.empty : prof.tactical;
            At(tm.grab, () => { Snd("mag_out", 0.55f); Jolt(new Vector3(0f, -0.006f, 0f), new Vector3(2.5f, 0f, 1.5f)); });
            At(tm.seated, () => { Snd("mag_in", 0.6f); Jolt(new Vector3(0f, 0.016f, 0f), new Vector3(-4f, 0f, -2f)); });
            if (!emptyReload) return;
            switch (prof.rack)
            {
                case RackStyle.SlideRelease:
                    At(tm.rackRelease, () => { Snd("slide_fwd", 0.6f); Jolt(new Vector3(0f, 0f, 0.012f), new Vector3(3f, 0f, 0f)); });
                    break;
                case RackStyle.Charge:
                    At(tm.rackGrab, () => Snd("bolt_back", 0.5f));
                    At(tm.rackBack, () => Jolt(new Vector3(0f, 0f, -0.012f), new Vector3(-2f, 0f, 2f)));
                    At(tm.rackRelease, () => { Snd("bolt_fwd", 0.6f); Jolt(new Vector3(0f, 0f, 0.014f), new Vector3(2.5f, 0f, -1f)); });
                    break;
                case RackStyle.BoltCycle:
                    At(tm.rackGrab, () => StartManual(Time.time, reloadDur * (1f - tm.rackGrab), false));
                    break;
            }
        }

        void StartRevolver()
        {
            mode = Mode.Revolver;
            At(0.12f, () => { Snd("cyl_open", 0.55f); Jolt(Vector3.zero, new Vector3(0f, 0f, 4f)); });
            At(0.32f, () =>
            {
                Snd("shells_out", 0.6f);
                Jolt(new Vector3(0f, 0.012f, 0f), new Vector3(-4f, 0f, 0f));
                if (rounds != null) for (int i = 0; i < 6; i++) Eject?.Invoke(CasingKind.Pistol, rounds.t.position + UnityEngine.Random.insideUnitSphere * 0.012f);
            });
            At(0.72f, () => { Snd("mag_in", 0.6f); Jolt(new Vector3(0f, 0f, 0.008f), new Vector3(2f, 0f, 0f)); });
            At(0.86f, () => { Snd("cyl_close", 0.65f); Jolt(new Vector3(0.004f, 0f, 0f), new Vector3(0f, 0f, -6f)); });
        }

        /// <summary>Starts a pump / bolt cycle that takes 'dur' seconds for the whole 0..1 timeline.</summary>
        void StartManual(float at, float dur, bool ejects)
        {
            if (prof.action == ActionStyle.Auto) return;
            events.RemoveAll(e => !e.reload);
            manualAt = at;
            manualDur = Mathf.Max(0.05f, dur);
            manualFromShot = ejects;
            var m = prof.manual;
            bool isBolt = prof.action == ActionStyle.Bolt;
            if (isBolt) At(at + m.start * manualDur, false, () => Snd("bolt_up", 0.4f));
            At(at + m.unlocked * manualDur, false, () => Snd(isBolt ? "bolt_back" : "pump_back", 0.6f));
            At(at + m.back * manualDur, false, () =>
            {
                if (ejects) EjectCasing();
                Jolt(new Vector3(0f, 0f, -0.012f), new Vector3(-2.5f, 0f, 1f));
            });
            At(at + Mathf.Lerp(m.forward, m.closed, 0.7f) * manualDur, false, () => Snd(isBolt ? "bolt_fwd" : "pump_fwd", 0.65f));
            At(at + m.closed * manualDur, false, () => Jolt(new Vector3(0f, 0f, 0.014f), new Vector3(2.5f, 0f, -1f)));
        }

        // ======================= events =======================

        void At(float reloadFraction, Action act) => At(reloadAt + reloadFraction * reloadDur, true, act);
        void At(float time, bool reload, Action act) => events.Add(new Ev { at = time, reload = reload, act = act });
        void ClearReloadEvents() => events.RemoveAll(e => e.reload);

        void RunEvents(float now)
        {
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.at > now) continue;
                events.RemoveAt(i--);
                if (now - e.at < 0.25f) e.act(); // too late (the model was hidden): skip instead of playing a burst of sounds
            }
        }

        void Snd(string id, float vol) => Sound?.Invoke(id, vol);

        void EjectCasing()
        {
            if (prof.casing == CasingKind.None) return;
            Eject?.Invoke(prof.casing, ejectPort != null ? ejectPort.position : transform.position);
        }

        void Jolt(Vector3 pos, Vector3 rot)
        {
            const float gain = 22f * 2.2f;
            joltPosVel += pos * gain;
            joltRotVel += rot * gain;
        }

        // ======================= math =======================

        static float S(float x, float a, float b)
        {
            if (b <= a) return x >= b ? 1f : 0f;
            float u = Mathf.Clamp01((x - a) / (b - a));
            return u * u * (3f - 2f * u);
        }

        /// <summary>Impulse gain so a damped spring peaks exactly at the requested displacement.</summary>
        static float PeakGain(float damping)
        {
            float z = Mathf.Clamp(damping, 0.05f, 0.98f);
            float q = Mathf.Sqrt(1f - z * z);
            return Mathf.Exp(z / q * Mathf.Acos(z));
        }

        static void Spring(ref Vector3 x, ref Vector3 v, float w, float damping, float dt)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.004f), 1, 25);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                v += (-w * w * x - 2f * damping * w * v) * h;
                x += v * h;
            }
        }

        static float Damp(float x, float target, float rate, float dt) => Mathf.Lerp(x, target, 1f - Mathf.Exp(-rate * dt));

        // ======================= per-frame =======================

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (def == null || dt <= 0f) return;
            RunEvents(now);

            Spring(ref recoil, ref recoilVel, prof.recoilSpeed, prof.recoilDamping, dt);
            Spring(ref joltPos, ref joltPosVel, 22f, 0.7f, dt);
            Spring(ref joltRot, ref joltRotVel, 22f, 0.7f, dt);

            float u = mode != Mode.None ? (now - reloadAt) / reloadDur : 0f;
            if (mode != Mode.None && mode != Mode.Shells && u >= 1f)
            {
                mode = Mode.None;
                lockBlockedUntil = now + 0.15f; // the ammo count catches up a frame later
            }
            else if (mode == Mode.Shells && u > 1.6f) mode = Mode.None; // lost the end message

            var tm = emptyReload ? prof.empty : prof.tactical;
            bool magMode = mode == Mode.Magazine;

            // ---------- pump / manual bolt
            float f = (now - manualAt) / manualDur;
            bool manual = prof.action != ActionStyle.Auto && f >= 0f && f < 1f;
            var m = prof.manual;
            float pull = manual ? S(f, m.unlocked, m.back) - S(f, m.forward, m.closed) : 0f;
            float lift = manual ? S(f, m.start, m.unlocked) - S(f, m.closed, m.locked) : 0f;
            ManualPull = pull;

            // ---------- charging handle (end of an empty reload)
            float chargePull = 0f, wCharge = 0f;
            if (magMode && emptyReload && prof.rack == RackStyle.Charge)
            {
                chargePull = S(u, tm.rackGrab, tm.rackBack) * (1f - S(u, tm.rackRelease, tm.rackRelease + 0.05f / reloadDur));
                wCharge = S(u, tm.seated + 0.02f, tm.rackGrab) * (1f - S(u, tm.rackRelease, 1f));
            }

            // ---------- automatic action
            float interval = 60f / Mathf.Max(1f, def.rpm);
            float c = (now - fireAt) / Mathf.Max(0.02f, Mathf.Min(prof.cycleTime, interval * 0.9f));
            float cycle = prof.action == ActionStyle.Auto && c >= 0f && c < 1f ? (c < 0.35f ? S(c, 0f, 0.35f) : 1f - S(c, 0.35f, 1f)) : 0f;
            bool released = magMode && emptyReload && u >= tm.rackRelease;
            bool lockWanted = (Empty && now > lockBlockedUntil) || (magMode && emptyReload);
            float lockOpen = prof.locksOpen && lockWanted && !released ? 1f : 0f;
            if (released && prof.locksOpen) lockOpen = 1f - S(u, tm.rackRelease, tm.rackRelease + 0.05f / reloadDur);
            if (lockOpen > 0f && c >= 0f && c < 0.35f) lockOpen = cycle; // the last shot drives it back, then it stays
            float open = Mathf.Max(cycle, lockOpen);
            BoltOpen = Mathf.Max(open, pull);

            if (slide != null) slide.t.localPosition = slide.pos + Vector3.back * (prof.cycleTravel * open);
            if (bolt != null)
            {
                if (prof.action == ActionStyle.Bolt)
                {
                    bolt.t.localRotation = bolt.rot * Quaternion.Euler(0f, 0f, prof.boltLift * lift);
                    bolt.t.localPosition = bolt.pos + Vector3.back * (prof.manualTravel * pull);
                }
                else bolt.t.localPosition = bolt.pos + Vector3.back * Mathf.Max(prof.cycleTravel * open, charge == null ? prof.chargeTravel * chargePull : 0f);
            }
            if (boltCover != null)
            {
                float o = Mathf.Max(BoltOpen, chargePull);
                boltCover.t.localScale = new Vector3(boltCover.scale.x, boltCover.scale.y, boltCover.scale.z * Mathf.Lerp(1f, 0.12f, o));
            }
            if (charge != null) charge.t.localPosition = charge.pos + Vector3.back * (prof.chargeTravel * chargePull);
            if (pump != null) pump.t.localPosition = pump.pos + Vector3.back * (prof.manualTravel * pull);

            // ---------- trigger, hammer, cylinder
            float sinceShot = now - fireAt;
            float press = sinceShot >= 0f && sinceShot < 0.14f ? 1f - S(sinceShot, 0.05f, 0.14f) : 0f;
            if (trigger != null) trigger.t.localRotation = trigger.rot * Quaternion.Euler(prof.triggerAngle * press, 0f, 0f);
            if (hammer != null)
            {
                float h;
                if (prof.cylinderStep != 0f) h = sinceShot >= 0f ? 1f - S(sinceShot, 0.06f, 0.06f + prof.cycleTime) : 0f; // falls on the shot, then re-cocks
                else if (prof.action == ActionStyle.Pump) h = manual && manualFromShot ? 1f - S(f, m.unlocked, m.back) : 0f; // cocked by the pump
                else h = open; // pushed back by the slide
                hammer.t.localRotation = hammer.rot * Quaternion.Euler(prof.hammerAngle * h, 0f, 0f);
            }
            if (cylinder != null)
            {
                cylinderAngle = Mathf.MoveTowards(cylinderAngle, cylinderTarget, prof.cylinderStep / Mathf.Max(0.03f, prof.cycleTime) * dt);
                cylinder.t.localRotation = cylinder.rot * Quaternion.Euler(0f, 0f, cylinderAngle);
            }

            // ---------- hands start from their rest markers
            Vector3 handL = gripL != null ? gripL.pos : Vector3.zero;
            Vector3 handR = gripR != null ? gripR.pos : Vector3.zero;
            if (pump != null) handL += Vector3.back * (prof.manualTravel * pull);
            Vector3 extraRot = Vector3.zero;
            float poseTarget = 0f;

            if (magMode) poseTarget = S(u, 0f, tm.grab) * (1f - S(u, tm.settle, 1f));

            // ---------- magazine and the hand that carries it
            if (mag != null)
            {
                float d = magMode ? S(u, tm.grab, tm.removed) - S(u, tm.bringNew, tm.seated) : 0f;
                float near = S(d, 0f, 0.4f), away = S(d, 0.3f, 1f);
                mag.t.localPosition = mag.pos + prof.magOutDir.normalized * (prof.magClear * near) + Pouch * away;
                mag.t.localRotation = mag.rot * Quaternion.Euler(prof.magRock * near, 0f, 0f);
                if (magMode && magHold != null)
                {
                    float wMag = S(u, 0f, tm.grab) * (1f - S(u, tm.seated + 0.02f, emptyReload && prof.rack == RackStyle.Charge ? tm.rackGrab : tm.settle + 0.06f));
                    handL = Vector3.Lerp(handL, transform.InverseTransformPoint(magHold.position), wMag);
                }
            }
            var hold = charge != null ? chargeHold : boltHold;
            if (wCharge > 0f && hold != null) handL = Vector3.Lerp(handL, transform.InverseTransformPoint(hold.position), wCharge);

            // ---------- revolver
            if (crane != null)
            {
                bool rev = mode == Mode.Revolver;
                CraneOpen = rev ? S(u, 0.1f, 0.22f) - S(u, 0.78f, 0.87f) : 0f;
                crane.t.localRotation = crane.rot * Quaternion.Euler(0f, 0f, 95f * CraneOpen);
                if (rev)
                {
                    poseTarget = S(u, 0f, 0.12f) * (1f - S(u, 0.87f, 1f));
                    extraRot.x = -38f * (S(u, 0.22f, 0.31f) - S(u, 0.36f, 0.48f)) + 22f * (S(u, 0.42f, 0.56f) - S(u, 0.74f, 0.82f));
                }
                if (rounds != null) RevolverRounds(rev, u, ref handL);
            }

            // ---------- shotgun shells
            bool shells = mode == Mode.Shells;
            wShell = Damp(wShell, shells ? 1f : 0f, shells ? 16f : 22f, dt);
            if (shells) poseTarget = 1f;
            if (shell != null)
            {
                Vector3 port = shellPort != null ? transform.InverseTransformPoint(shellPort.position) : new Vector3(0f, -0.03f, 0.18f);
                Vector3 below = port + new Vector3(0f, -0.055f, -0.03f);
                Vector3 pouch = port + Pouch;
                Vector3 p = u < 0.35f ? Vector3.Lerp(below, pouch, S(u, 0f, 0.35f))
                          : u < 0.72f ? Vector3.Lerp(pouch, below, S(u, 0.35f, 0.72f))
                          : Vector3.Lerp(below, port + new Vector3(0f, 0.01f, 0.03f), S(u, 0.72f, 0.95f));
                bool show = shells && u > 0.3f && u < 0.95f;
                if (shell.t.gameObject.activeSelf != show) shell.t.gameObject.SetActive(show);
                if (show)
                {
                    shell.t.localPosition = p;
                    shell.t.localRotation = Quaternion.Euler(Mathf.Lerp(-35f, -8f, S(u, 0.55f, 0.9f)), 0f, 0f);
                }
                if (wShell > 0.001f) handL = Vector3.Lerp(handL, (shells ? p : below) + new Vector3(0f, -0.04f, -0.04f), wShell);
            }

            // ---------- right hand works a manual bolt
            if (manual && prof.action == ActionStyle.Bolt && boltHold != null)
            {
                float wr = S(f, m.start - 0.14f, m.start) * (1f - S(f, m.locked, Mathf.Min(0.99f, m.locked + 0.14f)));
                handR = Vector3.Lerp(handR, transform.InverseTransformPoint(boltHold.position), wr);
            }

            if (gripL != null) gripL.t.localPosition = handL;
            if (gripR != null) gripR.t.localPosition = handR;

            // ---------- whole-weapon pose
            wPose = Damp(wPose, poseTarget, 18f, dt);
            float rackTarget = magMode && emptyReload ? S(u, tm.seated + 0.02f, tm.rackGrab) : 0f;
            wRack = Damp(wRack, rackTarget, magMode ? 18f : 3f, dt); // slow fade when done: wPose is already hiding it
            float manualPose = manual ? S(f, Mathf.Max(0f, m.start - 0.1f), m.unlocked + 0.04f) * (1f - S(f, m.closed, 0.99f)) : 0f;
            wManual = Damp(wManual, manualPose, 26f, dt);
            PosePos = Vector3.Lerp(prof.reloadPos, prof.rackPos, wRack) * wPose + prof.manualPos * wManual + joltPos;
            PoseRot = Quaternion.Euler(Vector3.Lerp(prof.reloadRot, prof.rackRot, wRack) * wPose + prof.manualRot * wManual + joltRot + extraRot);
        }

        /// <summary>Six cartridges: pushed out and dropped, then a new set is carried by the hand into the open cylinder.</summary>
        void RevolverRounds(bool rev, float u, ref Vector3 handL)
        {
            rounds.Reset();
            bool visible = !rev || u < 0.33f || u > 0.5f;
            if (rounds.t.gameObject.activeSelf != visible) rounds.t.gameObject.SetActive(visible);
            if (!rev) return;

            Transform cyl = cylinder != null ? cylinder.t : rounds.t.parent;
            Vector3 cylPos = transform.InverseTransformPoint(cyl.position);
            Vector3 seated = transform.InverseTransformPoint(rounds.t.position);
            if (u < 0.33f)
            {
                // ejector rod: the hand pushes the spent cases out of the back
                float push = S(u, 0.27f, 0.32f);
                rounds.t.position = transform.TransformPoint(seated + Vector3.back * (0.03f * push));
                Vector3 rod = cylPos + new Vector3(-0.015f, 0f, 0.05f - 0.02f * push);
                handL = Vector3.Lerp(handL, rod, S(u, 0.04f, 0.14f));
                return;
            }

            Vector3 behind = seated + Vector3.back * 0.07f;
            Vector3 pouch = cylPos + Pouch;
            Vector3 p = u < 0.5f ? Vector3.Lerp(cylPos + new Vector3(-0.015f, 0f, 0.03f), pouch, S(u, 0.33f, 0.46f))
                      : u < 0.64f ? Vector3.Lerp(pouch, behind, S(u, 0.5f, 0.64f))
                      : Vector3.Lerp(behind, seated, S(u, 0.64f, 0.72f));
            if (visible) rounds.t.position = transform.TransformPoint(u < 0.72f ? p : seated);
            Vector3 hand = u < 0.72f ? p + Vector3.back * (0.025f * S(u, 0.4f, 0.5f)) : Vector3.Lerp(seated + Vector3.back * 0.025f, cylPos + new Vector3(-0.03f, 0f, 0f), S(u, 0.72f, 0.78f));
            handL = Vector3.Lerp(hand, handL, S(u, 0.87f, 0.97f));
        }
    }
}

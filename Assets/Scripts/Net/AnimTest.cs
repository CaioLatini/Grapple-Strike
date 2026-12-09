using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Weapon animation checks for <see cref="AutoTest"/> (-gs-anim). Runs at a fixed 60 fps of game time, saves contact
    /// sheets (first person on top, third person below) and logs whether the animations match the gameplay timings.
    /// </summary>
    public class AnimTest
    {
        const int W = 480, H = 270, Cols = 4, Cells = 12;
        readonly AutoTest host;
        readonly string dir;
        Camera side;
        RenderTexture cell;
        Texture2D sheet;
        int cellIdx;
        readonly List<string> sounds = new List<string>();
        float soundT0;

        public AnimTest(AutoTest host, string dir) { this.host = host; this.dir = dir; }

        static WeaponAnimator Vm => CameraRig.Instance.viewmodel.Anim;
        static string F(float v, string f = "0.000") => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

        // ======================= contact sheets =======================

        void BeginSheet()
        {
            if (sheet != null) UnityEngine.Object.Destroy(sheet);
            sheet = new Texture2D(W * Cols, H * 2 * Mathf.CeilToInt(Cells / (float)Cols), TextureFormat.RGB24, false);
            cellIdx = 0;
        }

        void Blit(Texture src, int col, int rowFromTop)
        {
            Graphics.Blit(src, cell);
            var prev = RenderTexture.active;
            RenderTexture.active = cell;
            sheet.ReadPixels(new Rect(0, 0, W, H), col * W, sheet.height - (rowFromTop + 1) * H);
            RenderTexture.active = prev;
        }

        /// <summary>Call after WaitForEndOfFrame.</summary>
        void Capture(PlayerAvatar me)
        {
            if (string.IsNullOrEmpty(dir) || cellIdx >= Cells) return;
            int col = cellIdx % Cols, row = cellIdx / Cols;
            var fp = ScreenCapture.CaptureScreenshotAsTexture();
            Blit(fp, col, row);
            UnityEngine.Object.Destroy(fp);

            if (side == null)
            {
                side = new GameObject("AnimTestCam").AddComponent<Camera>();
                side.enabled = false;
                side.fieldOfView = 40f;
                side.nearClipPlane = 0.05f;
                side.cullingMask = ~(1 << Layers.Viewmodel);
            }
            var t = me.transform;
            Vector3 look = me.EyePosition + t.forward * 0.35f - t.up * 0.2f;
            side.transform.position = look - t.right * 1.5f + t.forward * 1.1f + t.up * 0.1f;
            side.transform.LookAt(look);
            me.visuals.SetFirstPerson(false);
            var rt = RenderTexture.GetTemporary(W, H, 24);
            side.targetTexture = rt;
            side.Render();
            side.targetTexture = null;
            me.visuals.SetFirstPerson(true);
            Blit(rt, col, row + Mathf.CeilToInt(Cells / (float)Cols));
            RenderTexture.ReleaseTemporary(rt);
            cellIdx++;
        }

        void EndSheet(string name)
        {
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            sheet.Apply();
            string p = Path.Combine(dir, "anim_" + name + ".png");
            File.WriteAllBytes(p, sheet.EncodeToPNG());
            host.Log("sheet " + p + " cells=" + cellIdx);
        }

        // ======================= helpers =======================

        static readonly WaitForEndOfFrame Eof = new WaitForEndOfFrame();

        IEnumerator Give(PlayerAvatar me, int id, int mag)
        {
            var d = WeaponDB.Get(id);
            bool pistol = d.slot == WeaponSlot.Secondary;
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            me.weapons.DebugGive(pistol ? WeaponDB.AR7 : id, pistol ? id : WeaponDB.P9, mag, pistol ? 1 : 0);
            for (int i = 0; i < 60; i++) yield return null;
            var vm = Vm;
            var play = vm.Sound;
            vm.Sound = (s, v) => { sounds.Add(s + "@" + F(Time.time - soundT0, "0.00")); play?.Invoke(s, v); };
        }

        void MarkSounds() { sounds.Clear(); soundT0 = Time.time; }

        IEnumerator FireOne(PlayerAvatar me)
        {
            int n = me.weapons.shotsFired, guard = 0;
            while (me.weapons.shotsFired == n && guard++ < 120)
            {
                PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = true };
                yield return null;
            }
            PlayerAvatar.TestInput = new InputFrame();
            if (me.weapons.shotsFired == n) host.Log("FAIL could not fire " + me.weapons.Current.name);
        }

        // ======================= single machine =======================

        public IEnumerator Run(PlayerAvatar me)
        {
            Time.captureFramerate = 60;
            cell = new RenderTexture(W, H, 0);
            me.move.ResetState(new Vector3(-50f, 0.1f, 0f), 90f);
            for (int i = 0; i < 30; i++) yield return null;

            int[] ids = { WeaponDB.P9, WeaponDB.Magnum, WeaponDB.AR7, WeaponDB.P67, WeaponDB.M60, WeaponDB.Shotgun, WeaponDB.Sniper };
            string only = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-gs-weapon") only = args[i + 1];
                if (args[i] == "-gs-animset") Override(args[i + 1]);
            }
            foreach (int id in ids)
            {
                if (only != null && only != id.ToString()) continue;
                var d = WeaponDB.Get(id);
                yield return FireCheck(me, d);
                if (d.shellReload) yield return ShellCheck(me, d);
                else
                {
                    yield return ReloadCheck(me, d, false);
                    yield return ReloadCheck(me, d, true);
                }
                if (d.sight == SightType.Iron || d.sight == SightType.RedDot) yield return AdsCheck(me, d);
            }
            Time.captureFramerate = 0;
        }

        /// <summary>
        /// Tries animation values without a rebuild. One per line: "weaponId field value" or "weaponId field x y z"
        /// (fields of <see cref="WeaponAnimProfile"/>), e.g. "7 reloadRot -16 -28 -60".
        /// </summary>
        void Override(string file)
        {
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 3) continue;
                var f = typeof(WeaponAnimProfile).GetField(p[1]);
                if (f == null) { host.Log("FAIL unknown field " + p[1]); continue; }
                float N(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                object v = p.Length >= 5 ? (object)new Vector3(N(2), N(3), N(4)) : N(2);
                f.SetValue(WeaponAnimProfile.Get(int.Parse(p[0])), v);
            }
        }

        IEnumerator FireCheck(PlayerAvatar me, WeaponProfile d)
        {
            yield return Give(me, d.id, -1);
            float interval = 60f / d.rpm;
            float span = Mathf.Max(interval, 0.2f);
            BeginSheet();
            MarkSounds();
            yield return FireOne(me);
            float t0 = Time.time, pullMax = 0f, openMax = 0f, back = 0f, readyAt = -1f, pullAtReady = 0f, next = 0f, closedAt = -1f;
            while (Time.time - t0 < span + 0.1f)
            {
                yield return Eof;
                float t = Time.time - t0;
                var vm = Vm;
                if (vm.ManualPull > pullMax + 1e-4f) { pullMax = vm.ManualPull; closedAt = -1f; }
                else if (pullMax > 0.5f && vm.ManualPull < 0.01f && closedAt < 0f) closedAt = t;
                openMax = Mathf.Max(openMax, vm.BoltOpen);
                back = Mathf.Max(back, vm.RecoilBack);
                if (readyAt < 0f && me.weapons.CanFireNow) { readyAt = t; pullAtReady = Mathf.Max(vm.ManualPull, vm.BoltOpen); }
                if (t >= next) { Capture(me); next += span / Cells; }
                yield return null;
            }
            host.Log("fire " + d.name + ": interval=" + F(interval) + "s ready=" + F(readyAt) + "s | manual pull max=" + F(pullMax, "0.00") + " closed at=" + F(closedAt) +
                     "s | action open max=" + F(openMax, "0.00") + " open when ready=" + F(pullAtReady, "0.00") + " | recoil back max=" + F(back * 1000f, "0") + "mm | sounds " + string.Join(" ", sounds));
            EndSheet(d.id + "_" + d.name + "_fire");
        }

        IEnumerator ReloadCheck(PlayerAvatar me, WeaponProfile d, bool empty)
        {
            yield return Give(me, d.id, empty ? 1 : Mathf.Max(1, d.mag / 2));
            if (empty) yield return FireOne(me);
            else
            {
                PlayerAvatar.TestInput = new InputFrame { reload = true };
                yield return null;
                PlayerAvatar.TestInput = new InputFrame();
            }
            int guard = 0;
            float openWhileWaiting = 0f;
            while (!me.weapons.Reloading && guard++ < 240) { openWhileWaiting = Mathf.Max(openWhileWaiting, Vm.BoltOpen); yield return null; }
            if (!me.weapons.Reloading) { host.Log("FAIL reload did not start: " + d.name); yield break; }

            BeginSheet();
            MarkSounds();
            float t0 = Time.time, next = 0f, seatedAt = -1f, handGap = 0f, magMax = 0f, craneMax = 0f, craneShut = -1f, jump = 0f;
            Vector3 lastHand = Vm.HandL != null ? Vm.transform.InverseTransformPoint(Vm.HandL.position) : Vector3.zero;
            bool ended = false;
            float endT = 0f, endOpen = 0f;
            while (!ended || Time.time - t0 - endT < 0.25f)
            {
                yield return Eof;
                var vm = Vm;
                float t = Time.time - t0;
                float off = vm.MagOffset;
                if (off > magMax) { magMax = off; seatedAt = -1f; }
                else if (magMax > 0.1f && off < 0.001f && seatedAt < 0f) seatedAt = t;
                if (off > 0.01f && vm.MagHold != null) handGap = Mathf.Max(handGap, Vector3.Distance(vm.HandL.position, vm.MagHold.position));
                if (vm.CraneOpen > craneMax) craneMax = vm.CraneOpen;
                else if (craneMax > 0.9f && vm.CraneOpen < 0.01f && craneShut < 0f) craneShut = t;
                if (vm.HandL != null)
                {
                    Vector3 h = vm.transform.InverseTransformPoint(vm.HandL.position);
                    jump = Mathf.Max(jump, Vector3.Distance(h, lastHand));
                    lastHand = h;
                }
                if (!ended && !me.weapons.Reloading) { ended = true; endT = t; endOpen = Mathf.Max(vm.BoltOpen, vm.CraneOpen); }
                if (t >= next) { Capture(me); next += (d.reloadTime + 0.05f) / Cells; }
                yield return null;
                if (Time.time - t0 > 12f) { host.Log("FAIL reload never ended"); break; }
            }
            host.Log("reload " + d.name + (empty ? " EMPTY" : " tactical") + ": gameplay=" + F(d.reloadTime) + "s ended=" + F(endT) + "s | mag out max=" + F(magMax, "0.00") + "m seated at=" + F(seatedAt) +
                     "s hand-mag gap max=" + F(handGap * 1000f, "0") + "mm | crane max=" + F(craneMax, "0.00") + " shut at=" + F(craneShut) + "s | bolt open before=" + F(openWhileWaiting, "0.00") +
                     " at end=" + F(endOpen, "0.00") + " | biggest hand step=" + F(jump * 1000f, "0") + "mm/frame | sounds " + string.Join(" ", sounds));
            EndSheet(d.id + "_" + d.name + (empty ? "_reload_empty" : "_reload"));
        }

        IEnumerator ShellCheck(PlayerAvatar me, WeaponProfile d)
        {
            yield return Give(me, d.id, d.mag - 2);
            PlayerAvatar.TestInput = new InputFrame { reload = true };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            BeginSheet();
            MarkSounds();
            float total = 0.4f + d.reloadTime + 0.25f + 0.15f;
            float t0 = Time.time, next = 0f, endT = -1f, readyAt = -1f, pullAtReady = -1f, pullMax = 0f;
            while (Time.time - t0 < total + 0.1f)
            {
                yield return Eof;
                float t = Time.time - t0;
                pullMax = Mathf.Max(pullMax, Vm.ManualPull);
                if (endT < 0f && !me.weapons.Reloading) endT = t;
                if (readyAt < 0f && endT >= 0f && me.weapons.CanFireNow) { readyAt = t; pullAtReady = Vm.ManualPull; }
                if (t >= next) { Capture(me); next += total / Cells; }
                yield return null;
            }
            host.Log("shells " + d.name + ": 2 shells loaded at " + F(endT) + "s ready=" + F(readyAt) + "s pump max=" + F(pullMax, "0.00") + " pump when ready=" + F(pullAtReady, "0.00") +
                     " mag=" + me.weapons.Mag + "/" + d.mag + " | sounds " + string.Join(" ", sounds));
            EndSheet(d.id + "_" + d.name + "_reload");

            // A shot in the middle of the reload cancels it and still pumps.
            yield return Give(me, d.id, 2);
            PlayerAvatar.TestInput = new InputFrame { reload = true };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            for (int i = 0; i < 12; i++) yield return null;
            bool was = me.weapons.Reloading;
            yield return FireOne(me);
            bool reloading = Vm.Reloading;
            float p = 0f;
            for (int i = 0; i < 60; i++) { p = Mathf.Max(p, Vm.ManualPull); yield return null; }
            host.Log("shells cancel: reloading before shot=" + was + " animation still reloading after shot=" + reloading + " pump after shot=" + F(p, "0.00"));
        }

        /// <summary>While spraying with the sights up, the sight must stay on the point where the next bullet goes.</summary>
        IEnumerator AdsCheck(PlayerAvatar me, WeaponProfile d)
        {
            yield return Give(me, d.id, -1);
            for (int i = 0; i < 45; i++) { PlayerAvatar.TestInput = new InputFrame { alt = true, altPressed = i == 0 }; yield return null; }
            float ads = me.weapons.AdsAmount, errMax = 0f, riseMax = 0f;
            BeginSheet();
            float t0 = Time.time, next = 0f;
            while (Time.time - t0 < 0.9f)
            {
                PlayerAvatar.TestInput = new InputFrame { alt = true, fire = true, firePressed = true };
                yield return Eof;
                var rig = CameraRig.Instance;
                Vector2 s = rig.vmCam.WorldToViewportPoint(rig.viewmodel.Sight.position);
                Vector2 b = rig.cam.WorldToViewportPoint(me.EyePosition + me.BulletRotation * Vector3.forward * 2000f);
                Vector2 e = s - b;
                e.Scale(new Vector2(Screen.width, Screen.height));
                errMax = Mathf.Max(errMax, e.magnitude);
                riseMax = Mathf.Max(riseMax, (b.y - 0.5f) * Screen.height);
                float t = Time.time - t0;
                if (t >= next) { Capture(me); next += 0.9f / Cells; }
                yield return null;
            }
            PlayerAvatar.TestInput = new InputFrame();
            host.Log("ads spray " + d.name + ": ads=" + F(ads, "0.00") + " sight vs bullet error max=" + F(errMax, "0.0") + "px (bullet rose up to " + F(riseMax, "0") + "px above center, " + Screen.width + "x" + Screen.height + ")");
            EndSheet(d.id + "_" + d.name + "_ads");
            for (int i = 0; i < 30; i++) yield return null;
        }

        // ======================= two machines =======================

        /// <summary>Host side of the network check: pumps, reloads shells, then swaps to the AR-7 and reloads it.</summary>
        public static IEnumerator RemoteShooter(PlayerAvatar me)
        {
            for (int round = 0; round < 3; round++)
            {
                me.weapons.DebugGive(WeaponDB.Shotgun, WeaponDB.P9);
                yield return new WaitForSeconds(1.2f);
                for (int k = 0; k < 2; k++)
                {
                    float t = Time.time;
                    while (Time.time - t < 0.1f) { PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = true }; yield return null; }
                    PlayerAvatar.TestInput = new InputFrame();
                    yield return new WaitForSeconds(1.2f);
                }
                PlayerAvatar.TestInput = new InputFrame { reload = true };
                yield return null;
                PlayerAvatar.TestInput = new InputFrame();
                yield return new WaitForSeconds(2.5f);
                me.weapons.DebugGive(WeaponDB.AR7, WeaponDB.P9, 10);
                yield return new WaitForSeconds(1f);
                PlayerAvatar.TestInput = new InputFrame { reload = true };
                yield return null;
                PlayerAvatar.TestInput = new InputFrame();
                yield return new WaitForSeconds(3.5f);
            }
        }

        /// <summary>Client side: what the other player's weapon does on this machine.</summary>
        public static IEnumerator RemoteWatcher(PlayerAvatar me, Action<string> log)
        {
            float t0 = Time.time, pump = 0f, magOut = 0f;
            int pumps = 0, shellReloads = 0, magReloads = 0;
            bool wasPump = false, wasReload = false;
            while (Time.time - t0 < 26f)
            {
                foreach (var a in PlayerAvatar.All)
                {
                    if (a == null || a == me || a.visuals.WeaponAnimator == null) continue;
                    var an = a.visuals.WeaponAnimator;
                    bool shotgun = a.weapons.currentId.Value == WeaponDB.Shotgun;
                    pump = Mathf.Max(pump, an.ManualPull);
                    magOut = Mathf.Max(magOut, an.MagOffset);
                    if (an.ManualPull > 0.5f && !wasPump) pumps++;
                    wasPump = an.ManualPull > 0.5f;
                    if (an.Reloading && !wasReload) { if (shotgun) shellReloads++; else magReloads++; }
                    wasReload = an.Reloading;
                }
                yield return null;
            }
            log("remote weapon seen by the client: pumps=" + pumps + " (max pull " + F(pump, "0.00") + ") shell reloads=" + shellReloads + " magazine reloads=" + magReloads + " (mag moved up to " + F(magOut, "0.00") + "m)");
        }
    }
}

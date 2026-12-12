using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Command-line smoke tests (used for automated verification, harmless otherwise):
    ///   -gs-practice &lt;map&gt;                      solo practice: hook charges, pull, recoil crosshair, quick-switch, lean
    ///   -gs-bots &lt;map&gt; -gs-skill &lt;0..2&gt; -gs-enemies &lt;n&gt;   practice vs bots, the human stays passive and logs bot stats
    ///   -gs-host &lt;map&gt; / -gs-join &lt;ip&gt;          two-instance direct IP check (-gs-join &lt;code&gt; -gs-relay = online room)
    ///   -gs-steamhost 1                            Steam init + lobby + host
    ///   -gs-anim 1  (with -gs-practice, or with -gs-host/-gs-join)   weapon animations: contact sheets + timing checks
    ///   -gs-physics &lt;map&gt;                       physics: falls, crashes, spin (normal map) / gravity, friction, limit, layout (Lapso = 3)
    ///   -gs-spectate &lt;scene&gt; [-gs-only views]  spectator mode: views, ghost flight through an island, endless boost, frame time
    ///   -gs-intro frames | real | skip | click     opening: frames, timing, skipping and music levels
    ///   -gs-crosshair 1 | click                    crosshair configurator: screenshots + save check | wait for real clicks
    ///   -gs-shots &lt;dir&gt;  -gs-time &lt;s&gt;            screenshot folder / seconds before quitting
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        string shots;
        string testTag = "x";
        float runTime = 40f;

        public static void TryStart(GameObject host)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-gs-")) { host.AddComponent<AutoTest>(); return; }
        }

        static string Arg(string name, string def = null)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return def;
        }

        /// <summary>True when the game was started by a test (any -gs-* argument).</summary>
        public static bool Requested => Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("-gs-"));

        public static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
        public void Log(string s) => Debug.Log("AUTOTEST[" + testTag + "] " + s);

        static InputFrame Aim(PlayerAvatar me, Vector3 target)
        {
            Vector3 d = target - me.EyePosition;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return new InputFrame { yawDelta = Mathf.DeltaAngle(me.Yaw, yaw), pitchDelta = pitch - me.PitchLocal };
        }

        void Shot(string name)
        {
            if (string.IsNullOrEmpty(shots)) return;
            Directory.CreateDirectory(shots);
            string p = Path.Combine(shots, testTag + "_" + name + ".png");
            ScreenCapture.CaptureScreenshot(p);
            Log("screenshot " + p);
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>F inspect on a few weapons (with skins): pictures mid-animation, it ends by itself and aiming cancels it.</summary>
        IEnumerator InspectTest(PlayerAvatar me)
        {
            me.move.ResetState(new Vector3(-50f, 0.1f, 0f), 90f);
            yield return Frames(30);
            var plan = new[] { (WeaponDB.AR7, 3), (WeaponDB.Magnum, 1), (WeaponDB.Katana, 1), (WeaponDB.Sniper, 3) };
            int fails = 0;
            foreach (var (id, skin) in plan)
            {
                WeaponSkins.Select(id, skin);
                var d = WeaponDB.Get(id);
                int slot = d.slot == WeaponSlot.Primary ? 0 : d.slot == WeaponSlot.Secondary ? 1 : 2;
                me.weapons.DebugGive(d.slot == WeaponSlot.Primary ? id : WeaponDB.AR7, d.slot == WeaponSlot.Secondary ? id : WeaponDB.P9, -1, slot);
                yield return new WaitForSeconds(1f);
                var vm = CameraRig.Instance.viewmodel;
                vm.Inspect();
                if (!vm.Inspecting) { fails++; Log("FAIL inspect did not start: " + d.name); continue; }
                float t0 = Time.time, prev = 0f;
                foreach (float f in new[] { 0.22f, 0.5f, 0.74f })
                {
                    yield return new WaitForSeconds(Viewmodel.InspectTime * (f - prev));
                    prev = f;
                    Shot("inspect_" + d.name.Split(' ')[0] + "_" + Mathf.RoundToInt(f * 100));
                }
                while (vm.Inspecting && Time.time - t0 < Viewmodel.InspectTime + 1f) yield return null;
                if (vm.Inspecting) { fails++; Log("FAIL inspect never ended: " + d.name); }
                // aiming must cancel it
                vm.Inspect();
                yield return new WaitForSeconds(0.5f);
                PlayerAvatar.TestInput = new InputFrame { alt = true, altPressed = true };
                yield return null;
                PlayerAvatar.TestInput = new InputFrame { alt = true };
                yield return new WaitForSeconds(0.4f);
                PlayerAvatar.TestInput = null;
                bool cancelled = !vm.Inspecting || d.slot == WeaponSlot.Melee;
                if (!cancelled) { fails++; Log("FAIL aiming did not cancel the inspect: " + d.name); }
                vm.CancelInspect();
                Log("inspect " + d.name + " skin " + WeaponSkins.Name(id, skin) + " ok");
                yield return new WaitForSeconds(0.6f);
            }
            Log(fails == 0 ? "PASS inspect" : "FAIL inspect: " + fails);
        }

        /// <summary>The two team uniforms, front and back, close up (menu scene, HUD off).</summary>
        IEnumerator UniformsTest()
        {
            testTag = "uniforms";
            yield return Frames(20);
            if (GameUI.I != null) GameUI.I.enabled = false;
            Vector3 o = new Vector3(0f, 300f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = o + new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(12f, 0.1f, 12f);
            var bodies = new List<AvatarVisuals>();
            int[] numbers = { 7, 12, 4, 25 };
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("Uniform" + i);
                g.transform.position = o + new Vector3(-2.1f + i * 1.4f, 0f, 0f);
                g.transform.rotation = Quaternion.Euler(0f, i % 2 == 0 ? 180f : 0f, 0f);
                var v = g.AddComponent<AvatarVisuals>();
                v.BuildPuppet(i / 2, numbers[i]);
                bodies.Add(v);
            }
            var cam = new GameObject("UniformCam").AddComponent<Camera>();
            cam.depth = 90f;
            cam.fieldOfView = 34f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.36f, 0.42f);
            cam.transform.position = o + new Vector3(0f, 1.3f, -7.2f);
            cam.transform.LookAt(o + new Vector3(0f, 0.95f, 0f));
            var lg = new GameObject("UniformLight").AddComponent<Light>();
            lg.type = LightType.Directional;
            lg.intensity = 1.5f;
            RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.62f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            lg.transform.rotation = Quaternion.Euler(35f, 20f, 0f);
            for (int k = 0; k < 40; k++) { foreach (var b in bodies) b.Animate(Time.deltaTime); yield return null; }
            Shot("front_back");
            // closer, three-quarter view of the two backs
            cam.transform.position = o + new Vector3(0.9f, 1.25f, 3.2f);
            cam.transform.LookAt(o + new Vector3(0f, 0.9f, 0f));
            foreach (var b in bodies) b.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // facing away from the camera
            for (int k = 0; k < 10; k++) { foreach (var b in bodies) b.Animate(Time.deltaTime); yield return null; }
            Shot("backs");
            foreach (var b in bodies) b.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            for (int k = 0; k < 10; k++) { foreach (var b in bodies) b.Animate(Time.deltaTime); yield return null; }
            Shot("fronts");
            yield return Frames(5);
            Log("DONE");
            Application.Quit(0);
        }

        /// <summary>Every weapon in every skin, side view, saved as one grid picture (rows: weapons, columns: skins).</summary>
        IEnumerator SkinsTest()
        {
            testTag = "skins";
            yield return Frames(5);
            var ids = new List<int>();
            foreach (var d in WeaponDB.All) if (!d.hidden) ids.Add(d.id);
            var list = new List<(int, int)>();
            foreach (int id in ids) for (int s = 0; s < WeaponSkins.CountFor(id); s++) list.Add((id, s));
            int cols = WeaponSkins.MostSkins;
            WeaponThumbs.Render(list);
            yield return Frames(2);
            int w = WeaponThumbs.Width, h = WeaponThumbs.Height;
            var grid = new Texture2D(w * cols, h * ids.Count, TextureFormat.RGBA32, false);
            var px = new Color32[grid.width * grid.height];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(70, 72, 80, 255);
            grid.SetPixels32(px);
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            int missing = 0;
            for (int r = 0; r < ids.Count; r++)
                for (int s = 0; s < WeaponSkins.CountFor(ids[r]); s++)
                {
                    var rt = WeaponThumbs.Get(ids[r], s) as RenderTexture;
                    if (rt == null) { missing++; continue; }
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    RenderTexture.active = prev;
                    var src = tmp.GetPixels();
                    var dst = grid.GetPixels(s * w, (ids.Count - 1 - r) * h, w, h);
                    for (int i = 0; i < src.Length; i++) dst[i] = Color.Lerp(dst[i], new Color(src[i].r, src[i].g, src[i].b, 1f), src[i].a);
                    grid.SetPixels(s * w, (ids.Count - 1 - r) * h, w, h, dst);
                    Log("skin " + WeaponDB.Get(ids[r]).name + " #" + s + " " + WeaponSkins.Name(ids[r], s));
                }
            if (!string.IsNullOrEmpty(shots))
            {
                Directory.CreateDirectory(shots);
                File.WriteAllBytes(Path.Combine(shots, "skins_grid.png"), grid.EncodeToPNG());
            }
            Log(missing == 0 ? "PASS all skin pictures rendered" : "FAIL missing pictures: " + missing);
            Log("DONE");
            Application.Quit(0);
        }

        IEnumerator Start()
        {
            shots = Arg("-gs-shots");
            runTime = float.Parse(Arg("-gs-time", "40"), System.Globalization.CultureInfo.InvariantCulture);
            var nb = NetBootstrap.I;
            yield return null;
            yield return null;
            Application.logMessageReceived += (msg, st, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) Debug.Log("AUTOTEST[" + testTag + "] ERRORLOG " + type + ": " + msg + " | " + st.Split('\n')[0]);
            };

            WeaponSkins.Volatile = true; // tests never touch the saved skin picks
            if (Has("-gs-skins")) { yield return SkinsTest(); yield break; }
            if (Has("-gs-uniforms")) { yield return UniformsTest(); yield break; }
            if (Has("-gs-intro")) { yield return IntroTest(); yield break; }
            if (Has("-gs-spectate")) { yield return SpectateTest(); yield break; }

            if (Has("-gs-crosshair")) { yield return CrosshairTest(); yield break; }
            if (Has("-gs-arsenal")) { yield return ArsenalTest(); yield break; }
            if (Has("-gs-menu")) { yield return MenuTest(); yield break; }
            if (Has("-gs-lobby")) { yield return LobbyTest(); yield break; }

            if (Has("-gs-steamhost"))
            {
                testTag = "steam";
                nb.HostSteam();
                float ts = Time.time;
                while (Time.time - ts < 12f && !(nb.Net != null && nb.Net.IsServer)) yield return null;
                yield return new WaitForSeconds(1.5f);
                Log("steam initialized=" + SteamLobby.Initialized + " error='" + SteamLobby.InitError + "' mode=" + nb.Mode + " isServer=" + (nb.Net != null && nb.Net.IsServer));
                Shot("lobby");
                yield return new WaitForSeconds(0.5f);
                nb.Leave();
                yield return new WaitForSeconds(1f);
                Log("DONE");
                Application.Quit(0);
                yield break;
            }

            if (Has("-gs-bots"))
            {
                testTag = "bots";
                nb.PracticeMap = int.Parse(Arg("-gs-bots", "0"));
                nb.PracticeBotSkill = int.Parse(Arg("-gs-skill", "1"));
                nb.PracticeBotEnemies = int.Parse(Arg("-gs-enemies", "2"));
                nb.PracticeBotAllies = int.Parse(Arg("-gs-allies", "0"));
                nb.PracticeRoundsToWin = int.Parse(Arg("-gs-rounds", "5"));
                nb.PracticeRoundTime = int.Parse(Arg("-gs-roundtime", "105"));
                nb.PracticeMode = int.Parse(Arg("-gs-mode", "0"));
                nb.PracticeScoreLimit = int.Parse(Arg("-gs-limit", "0"));
                nb.PracticeMinutes = int.Parse(Arg("-gs-minutes", "10"));
                nb.HostOffline(true);
            }
            else if (Has("-gs-physics"))
            {
                testTag = "physics";
                nb.PracticeMap = int.Parse(Arg("-gs-physics", "0"));
                nb.PracticeBotEnemies = 0;
                nb.PracticeRoundTime = 300;
                nb.HostOffline(true);
            }
            else if (Has("-gs-practice"))
            {
                testTag = "practice";
                nb.PracticeMap = int.Parse(Arg("-gs-practice", "0"));
                nb.PracticeBotEnemies = 0;
                nb.HostOffline(true);
            }
            else if (Has("-gs-host"))
            {
                testTag = "host";
                GameSettings.NameOverride = "Host";
                float t0 = Time.time;
                if (Has("-gs-relay"))
                {
                    nb.HostRelay();
                    while (string.IsNullOrEmpty(nb.RoomCode) && Time.time - t0 < 30f) yield return null;
                    Log("relay room code=" + nb.RoomCode + " status=" + nb.Status);
                }
                else if (Has("-gs-web")) nb.HostWeb(); else nb.HostDirect(7777); // -gs-web: WebSocket, as for the browser
                while (PlayerSession.All.Count < 2 && Time.time - t0 < (Has("-gs-relay") ? 120f : 60f)) yield return null;
                var gs = GameState.Instance;
                gs.mapIndex.Value = (byte)int.Parse(Arg("-gs-host", "0"));
                yield return new WaitForSeconds(1f);
                gs.ServerStartMatch();
            }
            else if (Has("-gs-join"))
            {
                testTag = "client";
                GameSettings.NameOverride = "Cliente";
                yield return new WaitForSeconds(2f);
                if (Has("-gs-relay")) nb.JoinRelay(Arg("-gs-join", ""));
                else if (Has("-gs-web")) nb.JoinWeb(Arg("-gs-join", "127.0.0.1")); else nb.JoinDirect(Arg("-gs-join", "127.0.0.1"), 7777);
            }

            float start = Time.time;
            while (PlayerAvatar.Local == null && Time.time - start < 60f) yield return null;
            var me = PlayerAvatar.Local;
            if (me == null) { Log("FAIL no local avatar. status=" + nb.Status); Application.Quit(1); yield break; }
            PlayerAvatar.TestInput = new InputFrame();
            Log("avatar spawned pos=" + me.transform.position + " up=" + me.transform.up.ToString("0.00") + " team=" + me.team.Value + " avatars=" + PlayerAvatar.All.Count +
                (LapsoTemporalMap.Instance != null ? " lapso seed=" + LapsoTemporalMap.Instance.Seed + " islands=" + LapsoTemporalMap.Instance.IslandCount : ""));
            while (GameState.Instance != null && GameState.Instance.CurrentPhase != MatchPhase.Live && Time.time - start < 60f) yield return null;
            Log("phase=" + GameState.Instance.CurrentPhase);

            if (testTag == "bots" && Has("-gs-feed")) { yield return FeedCheck(me); runTime = 0f; }
            else if (testTag == "bots" && Has("-gs-mode") && Arg("-gs-mode", "0") != "0") yield return ModeTest(me, start);
            else if (testTag == "bots") yield return BotsTest(me, start);
            else if (Has("-gs-inspect") && testTag == "practice") { yield return InspectTest(me); runTime = 0f; }
            else if (Has("-gs-anim") && testTag == "practice") { yield return new AnimTest(this, shots).Run(me); runTime = 0f; }
            else if (Has("-gs-anim") && testTag == "host") yield return AnimTest.RemoteShooter(me);
            else if (Has("-gs-anim") && testTag == "client") yield return AnimTest.RemoteWatcher(me, Log);
            else if (Has("-gs-sound") && testTag == "practice") { yield return SoundTest(me); runTime = 0f; }
            else if (testTag == "practice") yield return PracticeTest(me);
            else if (testTag == "physics") { yield return LapsoTemporalMap.Instance != null ? LapsoPhysics(me) : FlatPhysics(me); runTime = 0f; }

            while (Time.time - start < runTime) yield return null;
            Log("DONE");
            PlayerAvatar.TestInput = null;
            Application.Quit(0);
        }

        // ---------------------------------------------------------------- sound range

        /// <summary>Plays sounds at growing distances from the listener and measures how loud the mix gets.</summary>
        IEnumerator SoundTest(PlayerAvatar me)
        {
            yield return new WaitForSeconds(1.5f);
            var listener = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
            if (listener == null) { Log("FAIL no AudioListener"); yield break; }
            var buf = new float[1024];
            string shot = me.weapons.Current.sound;
            var cases = new (string name, string id, SoundRange.Range r, float vol)[]
            {
                ("tiro", shot, SoundRange.Shot, 1f), ("passo", "step", SoundRange.Step, 0.8f), ("arpão", "hook_attach", SoundRange.Hook, 0.8f),
            };
            foreach (var c in cases)
            {
                string line = c.name + " (cheio " + c.r.full + " m, some " + c.r.silent + " m):";
                foreach (float d in new[] { 1f, c.r.full * 2f, c.r.silent * 0.5f, c.r.silent * 0.9f, c.r.silent * 1.1f, c.r.silent * 3f })
                {
                    Vector3 pos = listener.transform.position + listener.transform.forward * d;
                    AudioPool.Play3D(c.id, pos, c.vol, 0f, c.r);
                    float peak = 0f, t = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t < 0.35f)
                    {
                        AudioListener.GetOutputData(buf, 0);
                        foreach (var v in buf) peak = Mathf.Max(peak, Mathf.Abs(v));
                        yield return null;
                    }
                    line += "  " + d.ToString("0.#") + "m=" + peak.ToString("0.000") + " (curva " + SoundRange.VolumeAt(c.r, d).ToString("0.00") + ")";
                    yield return new WaitForSeconds(0.4f);
                }
                Log(line);
            }
        }

        // ---------------------------------------------------------------- physics

        /// <summary>Puts the local player somewhere, still, and lets one frame of physics run.</summary>
        IEnumerator Place(PlayerAvatar me, Vector3 pos, Quaternion rot)
        {
            PlayerAvatar.TestInput = new InputFrame();
            me.knockdown.Cancel();
            me.move.ResetState(pos, rot);
            yield return null;
        }

        /// <summary>Waits for a live round (damage only counts then) with the player alive and at full health.</summary>
        IEnumerator WaitLive(PlayerAvatar me)
        {
            float t = Time.time;
            while (GameState.Instance.CurrentPhase != MatchPhase.Live && Time.time - t < 30f) yield return null;
            if (!me.alive.Value)
            {
                // revive where you are, unless that is below the kill height (fell into the sea): then back on the dock
                Vector3 rp = me.transform.position;
                var mr = MapRuntime.Instance;
                if (mr != null && LapsoTemporalMap.Instance == null && rp.y < mr.killY + 2f) rp = MapPorto.TestOpen;
                me.ServerRevive(rp, me.transform.rotation, 0);
                yield return new WaitForSeconds(0.3f);
            }
            me.health.Value = 100;
            yield return null;
        }

        IEnumerator WaitLanded(PlayerAvatar me, float max)
        {
            float t = Time.time;
            yield return null;
            while (!me.move.grounded && Time.time - t < max) yield return null;
            yield return new WaitForSeconds(0.35f); // the damage goes to the host and comes back
        }

        /// <summary>Normal map: fall damage by height, head first, crashes, air control, soft landing and the knockdown.</summary>
        IEnumerator FlatPhysics(PlayerAvatar me)
        {
            yield return new WaitForSeconds(1f);
            float lastFall = -1f; bool lastHead = false;
            me.move.OnFall += (h, head) => { lastFall = h; lastHead = head; };
            me.move.OnImpact += (u, ground, head) => Log("  crash event: " + u.ToString("0") + " u/s health now " + me.health.Value);
            Vector3 open = MapPorto.TestOpen; // open ground on Porto, nothing overhead
            foreach (float h in new[] { 4f, 8f, 15f, 25f })
            {
                yield return WaitLive(me);
                yield return Place(me, open + Vector3.up * h, Quaternion.Euler(0f, 90f, 0f));
                yield return WaitLanded(me, 4f);
                Log("fall " + h + " m: landing " + lastFall.ToString("0") + " u/s, health 100 -> " + me.health.Value + " (alive=" + me.alive.Value + "; expected damage " + PhysicsRules.FallDamageForHeight(h) + ")");
            }

            // fast along the ground with a little hop (like the hook pulling you over the floor): no height, no damage
            yield return WaitLive(me);
            yield return Place(me, open + new Vector3(-20f, 0.5f, -8f), Quaternion.Euler(0f, 90f, 0f));
            me.move.velocity = new Vector3(35f, -12f, 0f);
            yield return WaitLanded(me, 3f);
            Log("fast hop: 35 m/s forward and 12 m/s into the ground from 0.5 m -> landing " + lastFall.ToString("0") + " u/s, health 100 -> " + me.health.Value + " (expected 100)");

            yield return WaitLive(me);
            yield return Place(me, open + Vector3.up * 9f, Quaternion.Euler(180f, 90f, 0f)); // upside down (head 1.8 m below the feet), no input
            float tk = Time.time;
            while (!me.Knocked && Time.time - tk < 3f) yield return null;
            yield return new WaitForSeconds(0.35f);
            Log("fall 9 m head first: landing " + lastFall.ToString("0") + " u/s head=" + lastHead + ", health 100 -> " + me.health.Value + " (expected damage " + PhysicsRules.FallDamage(lastFall) + ", no head-first bonus), knocked down=" + me.Knocked);
            yield return KnockdownTimeline(me, "head first");

            // crash straight into the north wall of the warehouse at 30 m/s, then a scrape at a shallow angle
            foreach (float angle in new[] { 0f, 75f })
            {
                yield return WaitLive(me);
                yield return Place(me, MapPorto.TestCrashFrom, Quaternion.Euler(0f, MapPorto.TestCrashYaw, 0f));
                Vector3 dir = Quaternion.Euler(0f, MapPorto.TestCrashYaw + angle, 0f) * Vector3.forward;
                me.move.velocity = dir * 30f;
                me.move.LastImpactU = 0f;
                yield return new WaitForSeconds(0.9f);
                Log("crash at 30 m/s (1181 u/s), " + angle + " deg from straight on: health 100 -> " + me.health.Value + " (expected " + (angle < 1f ? PhysicsRules.CrashDamage(30f / SourceMovement.U) : 0) + ")");
            }

            // no invisible walls: flying out over the sea at 30 m/s nothing stops you (you fall into the sea)
            yield return WaitLive(me);
            float x0 = -MapPorto.HX - 20f;
            yield return Place(me, new Vector3(x0, 30f, 10f), Quaternion.Euler(0f, -90f, 0f));
            me.move.velocity = Vector3.left * 30f;
            yield return new WaitForSeconds(0.5f);
            Log("out over the sea at 30 m/s for 0.5 s: moved " + (x0 - me.transform.position.x).ToString("0.0") + " m (expected ~15, no wall), health 100 -> " + me.health.Value);
            // the sea and the columns under the dock, seen from the edge
            yield return WaitLive(me);
            yield return Place(me, MapPorto.TestEdge, Quaternion.Euler(0f, 180f, 0f));
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = 50f };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            yield return new WaitForSeconds(0.3f);
            Shot("sea_from_edge");
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            // from the sea, looking at the dock side (just above the water), then under the water (columns into the murk)
            foreach (float eyeY in new[] { -1.2f, -6.5f })
            {
                yield return WaitLive(me);
                yield return Place(me, new Vector3(MapPorto.TestEdge.x, eyeY - 1.6f, MapPorto.ZS - 9f), Quaternion.Euler(0f, 0f, 0f));
                Shot(eyeY > -3f ? "sea_pier_side" : "sea_underwater_dock");
                yield return new WaitForSeconds(1.5f);
            }
            // stepping off the dock (just past the low invisible railing): you fall into the sea and die 10 m below the dock
            yield return WaitLive(me);
            yield return Place(me, MapPorto.TestEdge + new Vector3(0f, 0f, -2.2f), Quaternion.Euler(0f, 180f, 0f));
            float tSea = Time.time;
            bool sawUnder = false, shotUnder = false;
            while (me.alive.Value && Time.time - tSea < 4f)
            {
                PlayerAvatar.TestInput = new InputFrame { move = new Vector2(0f, 1f), pitchDelta = me.PitchLocal < 60f ? 4f : 0f };
                if (MapRuntime.CameraUnderwater) sawUnder = true;
                if (!shotUnder && me.EyePosition.y < -6f) { shotUnder = true; Shot("sea_underwater"); }
                yield return null;
            }
            PlayerAvatar.TestInput = new InputFrame();
            Log("stepped off the dock (edge z=" + MapPorto.ZS + "): alive=" + me.alive.Value + " after " + (Time.time - tSea).ToString("0.0") + " s, y=" + me.transform.position.y.ToString("0.0") + " (kill height " + MapRuntime.Instance.killY + "), camera went under water=" + sawUnder);
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();

            // air control: Q/E roll at a constant speed and stop on release; the mouse turns the whole body
            yield return WaitLive(me);
            yield return Place(me, open + Vector3.up * 60f, Quaternion.Euler(0f, 90f, 0f));
            float tr = Time.time;
            while (Time.time - tr < 0.5f) { PlayerAvatar.TestInput = new InputFrame { lean = 1f }; yield return null; }
            PlayerAvatar.TestInput = new InputFrame();
            float RollNow() => Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, me.transform.forward), me.transform.up, me.transform.forward);
            float roll1 = RollNow();
            yield return new WaitForSeconds(0.5f);
            Log("air roll: 0.5 s of E -> " + roll1.ToString("0") + " deg (expected -" + (PhysicsRules.RollSpeed * 0.5f).ToString("0") + "); 0.5 s after releasing -> " + RollNow().ToString("0") + " deg (must not change)");
            yield return Place(me, open + Vector3.up * 60f, Quaternion.Euler(0f, 90f, 0f));
            Vector3 f0 = me.transform.forward;
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = 30f };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            yield return null;
            Log("air pitch: mouse 30 deg down -> body turned " + Vector3.Angle(f0, me.transform.forward).ToString("0") + " deg, head pitch " + me.PitchLocal.ToString("0") + " (expected 0 and 30: only the head)");
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            yield return Place(me, open, Quaternion.Euler(0f, 90f, 0f));
            yield return new WaitForSeconds(0.3f);
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = 30f };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            yield return null;
            Log("ground pitch: mouse 30 deg down -> body up " + me.transform.up.ToString("0.00") + ", head pitch " + me.PitchLocal.ToString("0") + " (expected (0,1,0) and 30)");
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;

            // landing tilted 45 deg to the side (below 60): stays up and straightens gradually
            yield return WaitLive(me);
            yield return Place(me, open + Vector3.up * 3f, Quaternion.Euler(0f, 90f, 45f));
            while (!me.move.grounded) yield return null;
            float a0 = Vector3.Angle(me.transform.up, Vector3.up);
            yield return new WaitForSeconds(0.08f);
            float a1 = Vector3.Angle(me.transform.up, Vector3.up);
            yield return new WaitForSeconds(0.5f);
            Log("soft landing 45 deg: tilt at touchdown " + a0.ToString("0") + ", 0.08 s later " + a1.ToString("0") + ", 0.6 s later " + Vector3.Angle(me.transform.up, Vector3.up).ToString("0") + " deg; knocked=" + me.Knocked);

            // landing very tilted to the side (75 deg) and upside down on the side (110 deg): falls over, then gets up
            foreach (float tilt in new[] { 75f, -110f })
            {
                yield return WaitLive(me);
                yield return Place(me, open + new Vector3(0f, 3f, tilt > 0f ? 6f : -6f), Quaternion.Euler(0f, 90f, tilt));
                me.move.velocity = me.transform.forward * 0f + Vector3.ProjectOnPlane(Quaternion.Euler(0f, 90f, 0f) * Vector3.forward, Vector3.up) * 6f;
                float tw = Time.time;
                while (!me.Knocked && Time.time - tw < 3f) yield return null;
                Log("landing tilted " + tilt + " deg: knocked=" + me.Knocked);
                yield return KnockdownTimeline(me, "tilt " + tilt);
            }

            var rig = CameraRig.Instance;

            // ramps never tilt the body (or the camera): up the metal ramp of the warehouse
            yield return WaitLive(me);
            yield return Place(me, MapPorto.TestRampFoot, Quaternion.Euler(0f, MapPorto.TestRampYaw, 0f));
            float maxTilt = 0f, tRamp = Time.time;
            Vector3 rampStart = me.transform.position;
            while (Time.time - tRamp < 1.6f) { PlayerAvatar.TestInput = new InputFrame { move = new Vector2(0f, 1f), walk = true }; maxTilt = Mathf.Max(maxTilt, Vector3.Angle(me.transform.up, Vector3.up)); yield return null; }
            PlayerAvatar.TestInput = new InputFrame();
            Log("ramp: climbed " + (me.transform.position.y - rampStart.y).ToString("0.0") + " m, grounded=" + me.move.grounded + ", body tilt max " + maxTilt.ToString("0.0") + " deg (expected 0)");

            // the hook pulling you into the ground counts as a crash (speed into the ground), not as a fall (height)
            yield return WaitLive(me);
            yield return Place(me, open + new Vector3(0f, 9f, 0f), Quaternion.Euler(0f, 90f, 0f));
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = 75f };
            yield return null;
            yield return null;
            float tHook = Time.time;
            lastFall = -1f;
            me.move.LastImpactU = 0f;
            while (!me.move.grounded && Time.time - tHook < 3f) { PlayerAvatar.TestInput = new InputFrame { hook = true }; yield return null; }
            yield return new WaitForSeconds(0.35f);
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            Log("hook into the ground from 9 m: fall reported=" + (lastFall >= 0f) + " (a 9 m fall would do " + PhysicsRules.FallDamageForHeight(9f) + "), crash speed " + me.move.LastImpactU.ToString("0") + " u/s, health 100 -> " + me.health.Value + " (crash damage " + PhysicsRules.CrashDamage(me.move.LastImpactU) + ")");

            // first person: two wires leave just under the view
            yield return WaitLive(me);
            yield return Place(me, new Vector3(0f, 0.05f, -12f), Quaternion.Euler(0f, 180f, 0f));
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -64f };
            yield return null;
            float tTh = Time.time;
            while (Time.time - tTh < 0.45f) { PlayerAvatar.TestInput = new InputFrame { hook = true }; yield return null; }
            Shot("first_two_hooks");
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            yield return new WaitForSeconds(0.4f);

            // a long fall (80 m) kills
            yield return WaitLive(me);
            yield return Place(me, open + Vector3.up * 80f, Quaternion.Euler(0f, 90f, 0f));
            yield return WaitLanded(me, 8f);
            Log("landed from 80 m: landing " + lastFall.ToString("0") + " u/s alive=" + me.alive.Value);

            // "ver como morreu": nobody killed you, so the replay is from your own eyes
            yield return new WaitForSeconds(1f);
            var kr = KillReplay.Instance;
            Log("replay: can play=" + kr.CanPlay);
            if (kr.CanPlay)
            {
                kr.Play();
                yield return new WaitForSeconds(7.5f);
                Log("replay: playing=" + kr.Playing + " pov=" + kr.PovName + " killer view=" + kr.PovIsKiller + " progress=" + kr.Progress.ToString("0.00") + " death in " + kr.SecondsToDeath.ToString("0.0") + " s, camera y=" + rig.transform.position.y.ToString("0.0"));
                Shot("replay_self_falling");
                yield return new WaitForSeconds(4f);
                Log("replay: after the end playing=" + kr.Playing);
            }
        }

        /// <summary>Follows a knockdown: tumbling, getting up (sitting or kneeling), back on the feet with the weapon.</summary>
        IEnumerator KnockdownTimeline(PlayerAvatar me, string what)
        {
            float t0 = Time.time;
            string phases = "";
            var last = (Knockdown.Phase)255;
            bool shotSit = false, shotTumble = false, shotRise = false;
            while (Time.time - t0 < 9f)
            {
                var p = me.knockdown.Current;
                if (p != last) { phases += " " + p + "@" + (Time.time - t0).ToString("0.00") + "s"; last = p; }
                if (Time.frameCount % 60 == 0 && p == Knockdown.Phase.Tumble)
                {
                    var rb = me.GetComponent<Rigidbody>();
                    phases += " [" + (Time.time - t0).ToString("0.0") + " pos " + me.transform.position.ToString("0.0") + " v " + rb.linearVelocity.magnitude.ToString("0.0") + " w " + (rb.angularVelocity.magnitude * Mathf.Rad2Deg).ToString("0") + " alive " + me.alive.Value + "]";
                }
                if (p == Knockdown.Phase.Tumble && Time.time - t0 > 0.15f && !shotTumble) { shotTumble = true; Shot("tumble_" + what.Replace(' ', '_')); }
                if (me.knockdown.GettingUp && !shotSit && me.knockdown.PhaseTime > 0.45f) { shotSit = true; Shot("getup_" + what.Replace(' ', '_')); }
                if (me.knockdown.GettingUp && !shotRise && me.knockdown.PhaseTime > Knockdown.GetUpDuration(p) - 0.45f) { shotRise = true; Shot("rising_" + what.Replace(' ', '_')); }
                if (p == Knockdown.Phase.None && Time.time - t0 > 0.1f) break;
                yield return null;
            }
            yield return new WaitForSeconds(0.6f);
            Log("knockdown (" + what + "):" + phases + " | then upright=" + Vector3.Angle(me.transform.up, Vector3.up).ToString("0") + " deg grounded=" + me.move.grounded +
                " capsule=" + me.move.Capsule.enabled + " weapon ready=" + me.weapons.CanFireNow + " alive=" + me.alive.Value + " health=" + me.health.Value);
        }

        /// <summary>Lapso Temporal: standing upside down, gravity ranges, friction, the drift limit and the random layout.</summary>
        IEnumerator LapsoPhysics(PlayerAvatar me)
        {
            var map = LapsoTemporalMap.Instance;
            // random layout rules over many seeds
            int minN1 = 99, maxN1 = 0, minNm1 = 99, maxNm1 = 0, badN0 = 0, touching = 0, outOfBand = 0, bigOutside = 0;
            for (int s = 1; s <= 40; s++)
            {
                var all = LapsoLayout.Generate(s * 7919);
                int n1 = 0, nm1 = 0, n0 = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    var a = all[i];
                    if (a.size == IslandSize.P) { if (a.level > 0) n1++; else if (a.level < 0) nm1++; else n0++; }
                    if (a.size == IslandSize.P) { var band = LapsoLayout.Band(a.level); if (a.height < band.x || a.height > band.y) outOfBand++; }
                    if (a.size == IslandSize.G && a.level != 0 && !LapsoLayout.InZone(a.level, a.pos)) bigOutside++;
                    for (int j = i + 1; j < all.Length; j++) if (!LapsoLayout.Clear(a, all[j])) touching++;
                }
                minN1 = Mathf.Min(minN1, n1); maxN1 = Mathf.Max(maxN1, n1); minNm1 = Mathf.Min(minNm1, nm1); maxNm1 = Mathf.Max(maxNm1, nm1);
                if (n0 != 16 + LapsoLayout.ExtraN0) badN0++;
            }
            Log("layout over 40 seeds: n1 small " + minN1 + ".." + maxN1 + ", n-1 small " + minNm1 + ".." + maxNm1 + ", seeds with n0 != 32 smalls: " + badN0 +
                ", touching pairs: " + touching + ", heights out of band: " + outOfBand + ", big islands outside their zone: " + bigOutside);

            // spawned on n1: upside down, standing on the face
            yield return new WaitForSeconds(1.2f);
            Log("spawn: grounded=" + me.move.grounded + " body up=" + me.transform.up.ToString("0.00") + " gravity=" + me.move.GravityStrength.ToString("0.0") + " m/s2 pos=" + me.transform.position.ToString("0.0"));
            Shot("spawn_n1");
            Vector3 p0 = me.transform.position;
            float tw = Time.time;
            while (Time.time - tw < 1.5f) { PlayerAvatar.TestInput = new InputFrame { move = new Vector2(0f, 1f) }; yield return null; }
            PlayerAvatar.TestInput = new InputFrame();
            Log("walk upside down 1.5 s: moved " + Vector3.Distance(p0, me.transform.position).ToString("0.0") + " m, grounded=" + me.move.grounded + ", y " + p0.y.ToString("0.0") + " -> " + me.transform.position.y.ToString("0.0"));

            // gravity ranges above the big n-1 island and above a small one
            Vector3 g = map.BigCenter(-1);
            Vector3 spot = g + new Vector3(10f, 0f, 6f);
            foreach (float d in new[] { 2f, 6f, 10f })
            {
                yield return Place(me, spot + Vector3.up * d, Quaternion.identity);
                Log("big island, feet " + d + " m above the face: gravity " + me.move.GravityStrength.ToString("0.0") + " m/s2 (expected " + (d <= PhysicsRules.BigFullRange ? 20.3f : d <= PhysicsRules.BigHalfRange ? 10.2f : 0f).ToString("0.0") + ")");
            }
            LapsoTemporalMap.Island small = null;
            foreach (var isl in map.Islands) if (isl.spec.level == -1 && isl.spec.size == IslandSize.P) { small = isl; break; }
            if (small != null)
                foreach (float d in new[] { 2f, 3.3f, 5f })
                {
                    yield return Place(me, small.t.position + small.t.up * (d + 0.02f) + small.t.right * 2f, Quaternion.identity);
                    Log("small island, feet " + d + " m above: gravity " + me.move.GravityStrength.ToString("0.0") + " m/s2 (expected " + (d <= PhysicsRules.SmallFullRange ? 10.2f : d <= PhysicsRules.SmallHalfRange ? 5.1f : 0f).ToString("0.0") + ")");
                }

            // friction: the flat face stops you, the cone does not
            yield return Place(me, spot + Vector3.up * 0.1f, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            me.move.velocity = new Vector3(8f, 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            float faceSpeed = me.move.HorizontalSpeed;
            var big = map.Islands.Find(i => i.spec.level == -1 && i.spec.size == IslandSize.G);
            Log("friction: 8 m/s on the face -> " + faceSpeed.ToString("0.0") + " m/s after 0.5 s");
            // only the flat faces pull: beside the island, on its rocky side and under the cone there is no gravity
            big.Distance(g + Vector3.down * 5f + (spot - g).normalized * 40f, out var onCone, out var coneN);
            Vector3 flatOut = Vector3.ProjectOnPlane(spot - g, Vector3.up).normalized;
            float edgeR = big.profile.outline.RadiusAt(Mathf.Atan2(big.toLocal.MultiplyVector(flatOut).z, big.toLocal.MultiplyVector(flatOut).x));
            Log("gravity only on the faces: on the cone " + map.GravityAt(onCone + coneN * 0.5f).magnitude.ToString("0.0") +
                ", 3 m beside the edge at face height " + map.GravityAt(g + flatOut * (edgeR + 3f) + Vector3.up * 0.5f).magnitude.ToString("0.0") +
                ", just inside the edge " + map.GravityAt(g + flatOut * (edgeR - 1f) + Vector3.up * 0.5f).magnitude.ToString("0.0") +
                " (pull " + map.GravityAt(g + flatOut * (edgeR - 1f) + Vector3.up * 0.5f).normalized.ToString("0.00") + "), 6 m under the face " + map.GravityAt(g + Vector3.down * 6f).magnitude.ToString("0.0") + " m/s2");
            yield return Place(me, onCone + coneN * 0.3f, Quaternion.FromToRotation(Vector3.up, coneN));
            yield return new WaitForSeconds(0.3f);
            Log("standing on the cone: gravity " + me.move.GravityStrength.ToString("0.0") + " grounded=" + me.move.grounded + " (no pull: you float off)");
            Shot("cone");

            // the underside of the big n0 island: standing on the second face
            Vector3 bigN0 = map.BigCenter(0);
            yield return Place(me, bigN0 + Vector3.down * (LapsoLayout.ThicknessG * 0.5f + 0.1f) + new Vector3(12f, 0f, 4f), Quaternion.Euler(180f, 0f, 0f));
            yield return new WaitForSeconds(0.6f);
            Log("n0 underside: grounded=" + me.move.grounded + " body up=" + me.transform.up.ToString("0.00") + " gravity=" + me.move.GravityStrength.ToString("0.0"));
            Shot("n0_under");

            // no fall damage here: thrown hard at the big n-1 face from inside its gravity
            yield return WaitLive(me);
            float hpBefore = me.health.Value;
            yield return Place(me, spot + Vector3.up * 7f, Quaternion.identity);
            me.move.velocity = Vector3.down * 30f;
            yield return WaitLanded(me, 3f);
            Log("lapso: hit the face at 30 m/s -> health " + hpBefore + " -> " + me.health.Value + " (no fall damage on this map) knocked=" + me.Knocked);
            me.knockdown.Cancel();

            // drifting away: warned at 70 m; beyond 80 m a 4 s countdown that getting back cancels
            // between the islands, far from all of them but inside the map box: no limit at all
            Vector3 gap = Vector3.zero;
            float gapD = 0f;
            var rndGap = new System.Random(5);
            for (int i = 0; i < 4000; i++)
            {
                var q = new Vector3((float)rndGap.NextDouble() * 460f - 230f, (float)rndGap.NextDouble() * 380f - 190f, (float)rndGap.NextDouble() * 460f - 230f);
                float d = map.DistanceToNearest(q);
                if (d > gapD) { gapD = d; gap = q; }
            }
            yield return Place(me, gap, Quaternion.identity);
            yield return new WaitForSeconds(4.5f);
            Log("drift: between islands, " + gapD.ToString("0") + " m from the nearest one, inside the box for 4.5 s -> outside by " + me.DriftDistance.ToString("0") + " m, countdown " + me.DriftTimeLeft.ToString("0.0") + " alive=" + me.alive.Value);
            Vector3 top = new Vector3(0f, LapsoTemporalMap.MapHalfExtents.y, 0f);
            Vector3 warnAt = top + Vector3.up * 74f, outAt = top + Vector3.up * 86f;
            yield return Place(me, warnAt, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Log("drift: " + me.DriftDistance.ToString("0") + " m -> warning=" + (me.DriftDistance >= PhysicsRules.DriftWarning) + " countdown=" + me.DriftTimeLeft.ToString("0.0") + " alive=" + me.alive.Value);
            yield return Place(me, outAt, Quaternion.identity);
            yield return new WaitForSeconds(2f);
            Log("drift: " + me.DriftDistance.ToString("0") + " m for 2 s -> countdown " + me.DriftTimeLeft.ToString("0.0") + " s alive=" + me.alive.Value);
            Shot("drift_countdown");
            yield return Place(me, warnAt, Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            Log("drift: back to " + me.DriftDistance.ToString("0") + " m -> countdown " + me.DriftTimeLeft.ToString("0.0") + " (cancelled = -1)");
            yield return Place(me, outAt, Quaternion.identity);
            yield return new WaitForSeconds(3f);
            Log("drift: out again for 3 s -> alive=" + me.alive.Value + " countdown " + me.DriftTimeLeft.ToString("0.0"));
            yield return new WaitForSeconds(1.5f);
            Log("drift: after 4.5 s -> alive=" + me.alive.Value);
        }

        // ---------------------------------------------------------------- spectator

        IEnumerator SpectateTest()
        {
            testTag = "spectate";
            string scene = Arg("-gs-spectate", "Map_Lapso");
            var map = Array.Find(MapInfo.Explorable, m => m.scene == scene);
            float t0 = Time.realtimeSinceStartup;
            Spectator.TestInput = new Spectator.TestFrame();
            Spectator.Begin(scene, map.name ?? scene);
            while (Spectator.Instance == null && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            var s = Spectator.Instance;
            if (s == null) { Log("FAIL spectator did not start"); Application.Quit(1); yield break; }
            var lapso = LapsoTemporalMap.Instance;
            Log("loaded " + scene + " in " + (Time.realtimeSinceStartup - t0).ToString("0.00") + "s" + (lapso != null ? "; islands=" + lapso.IslandCount + " triangles=" + lapso.TriangleCount : "") +
                " active=" + Spectator.Active + " cursor=" + Cursor.lockState);
            yield return new WaitForSeconds(0.5f);

            // every shortcut view
            int views = lapso != null ? lapso.Views.Count : 0;
            for (int i = 0; i < views; i++)
            {
                s.GoTo(i);
                yield return FrameTime(30);
                Shot("view" + (i + 1));
                Log("view " + (i + 1) + " \"" + s.LastView + "\" pos=" + s.transform.position.ToString("0") + " frame=" + lastFrameMs.ToString("0.0") + "ms");
                yield return new WaitForSeconds(0.3f);
            }

            if (lapso == null && Has("-gs-only"))
            {
                // tour of a regular map: four high corners, top-down, then eye level at the spawns
                var spawns = UnityEngine.Object.FindObjectsByType<SpawnPoint>();
                var area = new Bounds(Vector3.zero, Vector3.one);
                foreach (var sp in spawns) area.Encapsulate(sp.transform.position);
                Vector3 mid = area.center;
                float ext = Mathf.Max(area.extents.x, area.extents.z) + 10f;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 from = mid + Quaternion.Euler(0f, 45f + k * 90f, 0f) * new Vector3(0f, ext * 0.55f, -ext);
                    s.transform.SetPositionAndRotation(from, Quaternion.LookRotation(mid - from));
                    yield return FrameTime(20);
                    Shot("corner" + k);
                    Log("corner " + k + " pos=" + from.ToString("0") + " frame=" + lastFrameMs.ToString("0.0") + "ms");
                    yield return Frames(2);
                }
                s.transform.SetPositionAndRotation(mid + Vector3.up * ext * 1.6f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                yield return new WaitForSeconds(0.3f);
                Shot("top");
                yield return Frames(2);
                int n = 0;
                foreach (var sp in spawns)
                {
                    if (n >= 10) break;
                    s.transform.SetPositionAndRotation(sp.transform.position + Vector3.up * 1.65f, sp.transform.rotation);
                    yield return new WaitForSeconds(0.25f);
                    Shot("eye" + n + "_" + sp.name.Replace("Spawn_", ""));
                    yield return Frames(2);
                    n++;
                }
                Log("tour done: " + spawns.Length + " spawns");
                Spectator.TestInput = null;
                Log("DONE");
                Application.Quit(0);
                yield break;
            }

            if (lapso != null && !Has("-gs-only"))
            {
                // close look at the black hole on the horizon
                s.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.LookRotation(LapsoTemporalMap.BlackHoleDir));
                yield return FrameTime(60);
                Shot("blackhole");
                yield return Frames(2);
                Log("black hole view frame=" + lastFrameMs.ToString("0.0") + "ms");
                // the three levels seen from the side, from far away
                Vector2 c0 = Big2(0);
                s.transform.SetPositionAndRotation(new Vector3(c0.x - 150f, 0f, c0.y - 40f), Quaternion.LookRotation(new Vector3(1f, 0f, 0.25f)));
                yield return new WaitForSeconds(0.3f);
                Shot("side");
                yield return Frames(2); // the screenshot is taken at the end of the frame: keep the pose until then
                // up close on each level
                foreach (int level in new[] { 1, 0, -1 })
                {
                    Vector2 c = Big2(level);
                    Vector3 center = new Vector3(c.x, LapsoLayout.LevelY(level), c.y);
                    Vector3 from = center + new Vector3(-55f, level > 0 ? -22f : level < 0 ? 22f : 14f, -45f);
                    s.transform.SetPositionAndRotation(from, Quaternion.LookRotation(center - from, level > 0 ? Vector3.down : Vector3.up));
                    yield return new WaitForSeconds(0.3f);
                    Shot("close_" + LapsoLayout.LevelName(level));
                    yield return Frames(2);
                }
                // n0 underside (second face)
                s.transform.SetPositionAndRotation(new Vector3(c0.x - 40f, -20f, c0.y - 30f), Quaternion.LookRotation(new Vector3(c0.x, -6f, c0.y) - new Vector3(c0.x - 40f, -20f, c0.y - 30f), Vector3.down));
                yield return new WaitForSeconds(0.3f);
                Shot("close_n0_under");
                yield return Frames(2);

                // ghost: fly straight through the middle of the big n0 island (its rock spans about -33..33 m)
                Vector3 a = new Vector3(c0.x - 50f, 0f, c0.y);
                s.transform.SetPositionAndRotation(a, Quaternion.LookRotation(Vector3.right));
                Spectator.TestInput = new Spectator.TestFrame { wheel = 4f }; // 15 -> 37 m/s
                yield return null;
                float tf = Time.time;
                bool inside = false;
                while (Time.time - tf < 3.5f)
                {
                    Spectator.TestInput = new Spectator.TestFrame { move = Vector3.forward };
                    inside |= Physics.CheckSphere(s.transform.position, 0.1f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                    yield return null;
                }
                Spectator.TestInput = new Spectator.TestFrame { wheel = -4f };
                yield return null;
                Log("ghost: from 50 m west of the n0 island to x-center=" + (s.transform.position.x - c0.x).ToString("0") + " m, y=" + s.transform.position.y.ToString("0.0") + "; was inside the rock=" + inside + " passed through=" + (s.transform.position.x - c0.x > 40f));

                // looking around: 90 degrees right, 30 up, then roll 45
                s.transform.SetPositionAndRotation(new Vector3(0f, 60f, 0f), Quaternion.identity);
                s.GoTo(-1);
                yield return null;
                for (int i = 0; i < 90; i++) { Spectator.TestInput = new Spectator.TestFrame { yaw = 1f }; yield return null; }
                for (int i = 0; i < 30; i++) { Spectator.TestInput = new Spectator.TestFrame { pitch = 1f }; yield return null; }
                Vector3 f1 = s.transform.forward;
                float tr = Time.unscaledTime;
                while (Time.unscaledTime - tr < 0.5f) { Spectator.TestInput = new Spectator.TestFrame { roll = 1f }; yield return null; }
                Spectator.TestInput = new Spectator.TestFrame();
                yield return null;
                Log("look: after yaw 90 + pitch 30 forward=" + f1.ToString("0.00") + " (expected about (0.87, 0.50, 0.00)); after Q for 0.5 s camera roll=" + Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, s.transform.forward), s.transform.up, s.transform.forward).ToString("0") + " deg (expected about 45)");
            }

            // speed: the wheel raises the base, Shift keeps doubling it
            Spectator.TestInput = new Spectator.TestFrame { wheel = 10f };
            yield return null;
            float baseSpeed = s.BaseSpeed;
            float tb = Time.time;
            var samples = "";
            float next = 1f;
            while (Time.time - tb < 4f)
            {
                Spectator.TestInput = new Spectator.TestFrame { move = Vector3.forward, boost = true };
                if (Time.time - tb >= next) { samples += s.CurrentSpeed.ToString("0") + " "; next += 1f; }
                yield return null;
            }
            float boosted = s.CurrentSpeed;
            Spectator.TestInput = new Spectator.TestFrame { move = Vector3.forward };
            yield return new WaitForSeconds(0.6f);
            Log("speed: base after 10 wheel steps=" + baseSpeed.ToString("0") + " m/s; holding Shift each second: " + samples + "-> " + boosted.ToString("0") + " m/s; released=" + s.CurrentSpeed.ToString("0") + " m/s");

            Spectator.TestInput = null;
            Spectator.Exit();
            float te = Time.realtimeSinceStartup;
            while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != MapInfo.MenuScene && Time.realtimeSinceStartup - te < 20f) yield return null;
            yield return new WaitForSeconds(0.5f);
            Shot("menu_after");
            Log("back to " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " active=" + Spectator.Active + " timeScale=" + Time.timeScale);
            Log("DONE");
            Application.Quit(0);
        }

        float lastFrameMs;

        static Vector2 Big2(int level)
        {
            var p = LapsoTemporalMap.Instance != null ? LapsoTemporalMap.Instance.BigCenter(level) : Vector3.zero;
            return new Vector2(p.x, p.z);
        }

        /// <summary>Average frame time over n frames, stored in lastFrameMs (ms).</summary>
        /// <summary>Main menu Arsenal: list, 3D view, skins and details; switching weapon and skin; English.</summary>
        IEnumerator ArsenalTest()
        {
            testTag = "arsenal";
            while (IntroSequence.Playing) yield return null;
            yield return new WaitForSeconds(1f);
            var ui = GameUI.I;
            int fails = 0;
            var steps = new[] { (WeaponDB.AR7, 0, 0, "ar7_default"), (WeaponDB.AR7, 3, 0, "ar7_ember"), (WeaponDB.Katana, 2, 0, "katana_sakura"), (WeaponDB.Magnum, 1, 1, "magnum_gold_en"), (WeaponDB.P67, 3, 0, "p67_damascus") };
            foreach (var (id, skin, lang, name) in steps)
            {
                ui.TestMenu("", lang);
                WeaponSkins.Select(id, skin);
                ui.TestArsenal(true, id);
                yield return new WaitForSeconds(0.8f);
                ArsenalViewer.Drag(new Vector2(-60f, 12f));
                yield return new WaitForSeconds(0.3f);
                if (ArsenalViewer.ShownId != id || ArsenalViewer.Texture == null) { fails++; Log("FAIL viewer not showing " + id); }
                Shot(name);
                yield return Frames(3);
            }
            ui.TestArsenal(false, WeaponDB.AR7);
            ui.TestMenu("", 0);
            yield return new WaitForSeconds(0.5f);
            if (ArsenalViewer.Texture != null) { fails++; Log("FAIL viewer still alive after closing"); }
            Log(fails == 0 ? "PASS arsenal" : "FAIL arsenal: " + fails);
            Log("DONE");
            Application.Quit(0);
        }

        IEnumerator MenuTest()
        {
            testTag = "menu";
            while (IntroSequence.Playing) yield return null;
            yield return new WaitForSeconds(1f);
            var ui = GameUI.I;
            var pages = new[] { ("", 0, "home_pt"), ("1234", 0, "home_code"), ("", 1, "home_en") };
            foreach (var p in pages)
            {
                ui.TestMenu(p.Item1, p.Item2);
                yield return new WaitForSeconds(0.4f);
                Shot(p.Item3);
                yield return Frames(3);
            }
            ui.TestMenu("", 0);
            for (int step = 1; step <= 2; step++)
            {
                ui.TestPlayStep(step);
                yield return new WaitForSeconds(0.4f);
                Shot(step == 1 ? "home_hostchoice" : "home_joinchoice");
                yield return Frames(3);
            }
            ui.TestMenu("", 0);
            Log("menu pages shot: " + pages.Length);

            // OFFLINE: the hosting lobby, local only, with bots per team and EXPLORAR
            var nb = NetBootstrap.I;
            GameSettings.NameOverride = "Solo";
            nb.HostOffline();
            float t0 = Time.time;
            while ((GameState.Instance == null || PlayerSession.Local == null) && Time.time - t0 < 20f) yield return null;
            yield return new WaitForSeconds(0.5f);
            var gs = GameState.Instance;
            if (gs == null) { Log("FAIL offline lobby did not open: " + nb.Status); Application.Quit(1); yield break; }
            Log("offline mode=" + nb.Mode + " fixed=" + gs.fixedBotCounts + " bots=" + gs.botsTeam0.Value + "/" + gs.botsTeam1.Value + " listening=" + nb.Net.IsListening);
            gs.mapIndex.Value = 5;
            float tw = Time.time;
            while (!LobbyPreview.Ready(MapInfo.Maps[5].scene) && Time.time - tw < 30f) yield return null;
            yield return new WaitForSeconds(1f);
            Shot("offline_lobby");
            yield return Frames(3);
            gs.botsTeam0.Value = 0; gs.botsTeam1.Value = 0;
            yield return new WaitForSeconds(0.3f);
            Shot("offline_nobots");
            yield return Frames(3);
            ui.TestMenu("", 1);
            gs.botsTeam0.Value = 3; gs.botsTeam1.Value = 7;
            yield return new WaitForSeconds(0.3f);
            Shot("offline_en");
            yield return Frames(3);
            ui.TestMenu("", 0);

            // EXPLORAR and back: the offline lobby reopens with the same settings
            var map = MapInfo.Maps[gs.mapIndex.Value];
            nb.ExploreFromOffline(map.scene, map.name);
            float te = Time.time;
            while ((Spectator.Instance == null) && Time.time - te < 30f) yield return null;
            yield return new WaitForSeconds(1f);
            Log("explore active=" + Spectator.Active + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " listening=" + (nb.Net != null && nb.Net.IsListening));
            Shot("offline_explore");
            yield return Frames(3);
            Spectator.Exit();
            te = Time.time;
            while ((GameState.Instance == null || PlayerSession.Local == null) && Time.time - te < 30f) yield return null;
            yield return new WaitForSeconds(1f);
            gs = GameState.Instance;
            Log("back offline=" + nb.Offline + " map=" + (gs != null ? gs.mapIndex.Value : -1) + " bots=" + (gs != null ? gs.botsTeam0.Value + "/" + gs.botsTeam1.Value : "-"));
            Shot("offline_back");
            yield return Frames(3);
            if (gs != null)
            {
                gs.ServerStartMatch();
                te = Time.time;
                while (PlayerAvatar.All.Count < 11 && Time.time - te < 40f) yield return null;
                yield return new WaitForSeconds(1f);
                Log("offline match avatars=" + PlayerAvatar.All.Count + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
            Log("DONE");
            Application.Quit(0);
        }

        /// <summary>
        /// -gs-lobby [map]: lobby with both BOTS boxes on (map grid per mode, drone background), then a 10x10 team
        /// deathmatch (1 human + 19 bots): scoreboard, arsenal, M60 burst and taking over an allied bot after dying.
        /// </summary>
        IEnumerator LobbyTest()
        {
            testTag = "lobby";
            while (IntroSequence.Playing) yield return null;
            var nb = NetBootstrap.I;
            GameSettings.NameOverride = "Host";
            nb.HostDirect(7777);
            float t0 = Time.time;
            while ((GameState.Instance == null || PlayerSession.Local == null) && Time.time - t0 < 20f) yield return null;
            var gs = GameState.Instance;
            if (gs == null) { Log("FAIL no game state"); Application.Quit(1); yield break; }
            gs.fillBots0.Value = true;
            gs.fillBots1.Value = true;
            var looks = new[] { (GameMode.Eliminacao, 5, "elim_vilarejo"), (GameMode.Conquista, 3, "conq_lapso"), (GameMode.Equipe, 1, "tdm_neon"), (GameMode.MataMata, 0, "ffa_porto") };
            foreach (var l in looks)
            {
                gs.ServerSetMode(l.Item1);
                gs.mapIndex.Value = (byte)l.Item2;
                string scene = MapInfo.Maps[l.Item2].scene;
                float tw = Time.time;
                while (!LobbyPreview.Ready(scene) && Time.time - tw < 40f) yield return null;
                yield return new WaitForSeconds(1.5f);
                var cm = Camera.main;
                Log("preview " + scene + " ready=" + LobbyPreview.Ready(scene) + " in " + (Time.time - tw).ToString("0.0") + "s camera=" + (cm != null ? cm.name + "@" + cm.gameObject.scene.name : "none") +
                    " scenes=" + UnityEngine.SceneManagement.SceneManager.sceneCount + " thumb=" + (GameUI.MapThumb(scene) != null));
                Shot(l.Item3);
                yield return Frames(3); // the capture happens at the end of the frame: keep this state until then
            }
            gs.mapIndex.Value = 0;
            gs.ServerSetMode(GameMode.Conquista);
            Log("conquest after picking Porto: map=" + MapInfo.Maps[gs.mapIndex.Value].name + " allowed=" + GameState.MapAllowed(GameMode.Conquista, gs.mapIndex.Value));
            bool can = gs.CanStart(out string why);
            Log("can start with 1 player: " + can + " '" + why + "'");

            gs.ServerSetMode(GameMode.Equipe);
            gs.mapIndex.Value = (byte)int.Parse(Arg("-gs-lobby", "5"));
            gs.matchMinutes.Value = 5;
            yield return Frames(3);
            gs.ServerStartMatch();
            float ts = Time.time;
            while ((PlayerAvatar.Local == null || gs.CurrentPhase != MatchPhase.Live) && Time.time - ts < 60f) yield return null;
            var me = PlayerAvatar.Local;
            if (me == null) { Log("FAIL no local avatar"); Application.Quit(1); yield break; }
            PlayerAvatar.TestInput = new InputFrame();
            int b0 = 0, b1 = 0, h = 0;
            foreach (var a in PlayerAvatar.All) { if (a == null) continue; if (!a.IsBot) h++; else if (a.team.Value == 0) b0++; else b1++; }
            Log("match: humans=" + h + " bots team0=" + b0 + " team1=" + b1 + " total=" + PlayerAvatar.All.Count + " phase=" + gs.CurrentPhase + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " scenes=" + UnityEngine.SceneManagement.SceneManager.sceneCount);
            yield return new WaitForSeconds(1f);
            GameUI.ShowScoreboard = true;
            yield return Frames(3);
            Shot("scoreboard_10x10");
            yield return Frames(2);
            GameUI.ShowScoreboard = false;
            GameUI.I.TestLoadout(true);
            yield return new WaitForSeconds(0.5f);
            Shot("arsenal");
            yield return Frames(2);
            GameUI.I.TestLoadout(false);

            // M60: automatic vs burst (a single click fires 3; clicking keeps bursting with a pause between them)
            var w = me.weapons;
            var sky = Aim(me, me.EyePosition + Vector3.up * 50f + me.transform.forward * 5f);
            PlayerAvatar.TestInput = sky;
            yield return Frames(2);
            PlayerAvatar.TestInput = new InputFrame();
            w.DebugGive(WeaponDB.M60, WeaponDB.P9);
            yield return new WaitForSeconds(1.2f);
            int[] counts = new int[3];
            for (int mode = 0; mode < 3; mode++)
            {
                w.DebugGive(WeaponDB.M60, WeaponDB.P9);
                w.DebugSetBurst(mode > 0);
                yield return new WaitForSeconds(0.3f);
                int s0 = w.shotsFired;
                float tf = Time.time;
                bool first = true;
                while (Time.time - tf < 1.2f)
                {
                    // mode 0: hold (auto); 1: hold after one click (one burst); 2: click every frame (bursts back to back)
                    PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = first || mode == 2 };
                    first = false;
                    yield return null;
                }
                PlayerAvatar.TestInput = new InputFrame();
                counts[mode] = w.shotsFired - s0;
                if (mode == 1) Shot("m60_burst_hud");
                yield return new WaitForSeconds(0.5f);
            }
            Log("M60 shots in 1.2 s: auto=" + counts[0] + " burst(one click)=" + counts[1] + " burst(clicking)=" + counts[2] + " burstMode=" + w.BurstMode);

            // take over an allied bot after dying
            me.ServerApplyDamage(1000, null, DeathCause.Fall, false, me.transform.position);
            yield return new WaitForSeconds(1.2f);
            PlayerAvatar bot = null;
            foreach (var a in PlayerAvatar.All) if (GameState.CanTakeOver(me, a)) { bot = a; break; }
            Shot("dead_takeover_hint");
            yield return Frames(3);
            if (bot == null) Log("FAIL no allied bot to take over");
            else
            {
                Vector3 bp = bot.transform.position;
                int bhp = bot.health.Value;
                int bw = bot.weapons.currentId.Value;
                me.RequestTakeoverRpc(bot.NetworkObjectId);
                yield return new WaitForSeconds(0.6f);
                Log("takeover: alive=" + me.alive.Value + " moved=" + Vector3.Distance(me.transform.position, bp).ToString("0.00") + "m hp=" + me.health.Value + "/" + bhp +
                    " weapon=" + WeaponDB.Get(me.weapons.currentId.Value).name + "/" + WeaponDB.Get(bw).name + " bot alive=" + bot.alive.Value + " takenBy='" + bot.takenBy.Value + "'");
                Shot("after_takeover");
                GameUI.ShowScoreboard = true;
                yield return Frames(3);
                Shot("scoreboard_taken");
                yield return Frames(2);
                GameUI.ShowScoreboard = false;
                // dying in the bot's body frees it: it comes back by itself after the respawn delay
                me.ServerApplyDamage(1000, null, DeathCause.Fall, false, me.transform.position);
                float td = Time.time;
                while (!bot.alive.Value && Time.time - td < 10f) yield return null;
                Log("bot back after the player died: " + bot.alive.Value + " in " + (Time.time - td).ToString("0.0") + "s takenBy='" + bot.takenBy.Value + "'");
            }
            yield return new WaitForSeconds(1f);
            PlayerAvatar.TestInput = null;
            Log("DONE");
            Application.Quit(0);
        }

        IEnumerator FrameTime(int n)
        {
            float t = Time.realtimeSinceStartup;
            for (int i = 0; i < n; i++) yield return null;
            lastFrameMs = (Time.realtimeSinceStartup - t) / n * 1000f;
        }

        // ---------------------------------------------------------------- opening

        /// <summary>"-gs-intro frames" saves a frame every 0.2 s; "real" measures it in real time; "skip" / "click" test skipping.</summary>
        IEnumerator IntroTest()
        {
            testTag = "intro";
            string mode = Arg("-gs-intro", "real");
            Log("playing=" + IntroSequence.Playing + " splash finished=" + UnityEngine.Rendering.SplashScreen.isFinished + " at " + Time.realtimeSinceStartup.ToString("0.00") + "s");
            float first = IntroSequence.Now;
            while (IntroSequence.Playing && IntroSequence.Now < 0f) yield return null;
            float t0 = Time.realtimeSinceStartup;
            Log("started at " + t0.ToString("0.00") + "s; waited for the Unity logo=" + (first < 0f) + " splash finished=" + UnityEngine.Rendering.SplashScreen.isFinished);
            var orbit = Camera.main != null ? Camera.main.GetComponent<MenuCamera>() : null;
            if (mode == "frames")
            {
                Time.captureFramerate = 30;
                float next = 0f;
                int n = 0;
                while (IntroSequence.Playing)
                {
                    if (IntroSequence.Now >= next) { next += 0.2f; Shot("f" + (n++).ToString("00") + "_" + IntroSequence.Now.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)); }
                    yield return null;
                }
                yield return Frames(5);
                Shot("menu_after");
                yield return Frames(5);
                Time.captureFramerate = 0;
            }
            else
            {
                float worst = 0f, worstAt = 0f;
                bool skipped = false;
                int frames = 0;
                while (IntroSequence.Playing && Time.realtimeSinceStartup - t0 < 20f)
                {
                    if (frames++ > 2 && Time.unscaledDeltaTime > worst) { worst = Time.unscaledDeltaTime; worstAt = IntroSequence.Now; }
                    if (mode == "skip" && !skipped && IntroSequence.Now > 1.2f) { skipped = true; IntroSequence.Skip(); Log("skipped at " + IntroSequence.Now.ToString("0.00")); }
                    yield return null;
                }
                Log("ended after " + (Time.realtimeSinceStartup - t0).ToString("0.00") + "s (timeline " + IntroSequence.End.ToString("0.00") + "s) frames=" + frames + " worst frame=" + (worst * 1000f).ToString("0") + "ms at " + worstAt.ToString("0.00") + "s");
                yield return new WaitForSeconds(0.4f);
                Shot("after_" + mode);
                yield return new WaitForSeconds(2.5f);
                Log("after: orbit camera on=" + (orbit != null && orbit.enabled) + " fov=" + (Camera.main != null ? Camera.main.fieldOfView : -1f) +
                    " sequence left=" + (FindAnyObjectByType<IntroSequence>() != null) + " connected=" + (NetBootstrap.I.Net != null && NetBootstrap.I.Net.IsListening));
                yield return MenuFramesCheck(1500);
                float b0 = Time.realtimeSinceStartup;
                var clip = IntroSequence.BuildMusic();
                float ms = (Time.realtimeSinceStartup - b0) * 1000f;
                var d = new float[clip.samples];
                clip.GetData(d, 0);
                string rms = "";
                float peak = 0f;
                int half = clip.frequency / 2;
                for (int s = 0; s + half <= d.Length; s += half)
                {
                    float sum = 0f;
                    for (int i = s; i < s + half; i++) { sum += d[i] * d[i]; peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
                    rms += Mathf.Sqrt(sum / half).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ";
                }
                Log("music: " + clip.length.ToString("0.0") + "s built in " + ms.ToString("0") + "ms peak=" + peak.ToString("0.00") + " loudness every 0.5s: " + rms);
            }
            Log("DONE");
            Application.Quit(0);
        }

        /// <summary>
        /// Reads the finished image of every frame and checks that the menu was drawn to the end: the host button (left
        /// panel) and the crosshair button (the last control of the menu).
        /// </summary>
        IEnumerator MenuFramesCheck(int frames)
        {
            var eof = new WaitForEndOfFrame();
            var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
            float k = Screen.height / 1080f;
            Color32 Read(float x, float yTop)
            {
                px.ReadPixels(new Rect(Mathf.Round(x * k), Screen.height - 1 - Mathf.Round(yTop * k), 1, 1), 0, 0);
                return px.GetPixel(0, 0);
            }
            int bad = 0;
            Color32 first = default, last = default;
            for (int i = 0; i < frames; i++)
            {
                yield return eof;
                first = Read(132f, 391f);
                last = Read(1262f, 797f);
                bool hostOk = first.r > 150 && first.b < 80;
                bool lastOk = Mathf.Abs(last.r - 43) < 12 && Mathf.Abs(last.g - 48) < 12 && Mathf.Abs(last.b - 59) < 12;
                if (!hostOk || !lastOk) bad++;
            }
            Log("menu frames read inside the game=" + frames + " incomplete=" + bad + " (first control " + first + ", last control " + last + ")");
            Destroy(px);
        }

        // ---------------------------------------------------------------- crosshair

        /// <summary>
        /// Screenshots of the configurator and of each base crosshair in game, plus a save/load check. With
        /// "-gs-crosshair click" it just leaves the menu open and logs every change (to test real clicks).
        /// Uses its own save keys: the player's crosshair is never touched.
        /// </summary>
        IEnumerator CrosshairTest()
        {
            testTag = "crosshair";
            CrosshairSettings.KeyPrefix = "gs_test_xh_";
            CrosshairSettings.DeleteSaved();
            var ui = GameUI.I;
            bool click = Arg("-gs-crosshair") == "click";
            if (click)
            {
                string last = "";
                float t0 = Time.time;
                Log("ready " + Screen.width + "x" + Screen.height);
                while (Time.time - t0 < runTime)
                {
                    string now = "open=" + ui.CrosshairEditorOpen + " " + JsonUtility.ToJson(CrosshairSettings.Current);
                    if (now != last) { last = now; Log(now); }
                    if (!string.IsNullOrEmpty(shots) && Time.time - t0 > runTime - 1f) { Shot("clicked"); shots = null; }
                    yield return null;
                }
            }
            else
            {
                Shot("menu");
                yield return new WaitForSeconds(0.5f);
                ui.CrosshairEditorOpen = true;
                for (int i = 0; i < 3; i++)
                {
                    CrosshairSettings.Select((CrosshairStyle)i);
                    yield return new WaitForSeconds(0.3f);
                    Shot("editor_" + (CrosshairStyle)i);
                    yield return new WaitForSeconds(0.4f);
                }

                // save/load: a changed model must come back, the others must keep their defaults, bad data must not break it
                CrosshairSettings.Select(CrosshairStyle.Circulo);
                CrosshairSettings.Current.size = 25f;
                CrosshairSettings.Current.centerDot = true;
                CrosshairSettings.Current.SetRgb(Color.red);
                CrosshairSettings.Save();
                string saved = JsonUtility.ToJson(CrosshairSettings.Current);
                CrosshairSettings.Load();
                Log("save/load: same=" + (saved == JsonUtility.ToJson(CrosshairSettings.Current)) + " " + saved);
                yield return new WaitForSeconds(0.3f);
                Shot("editor_changed");
                yield return new WaitForSeconds(0.4f);
                PlayerPrefs.SetString(CrosshairSettings.KeyPrefix + CrosshairStyle.Cruz, "{broken");
                PlayerPrefs.SetString(CrosshairSettings.KeyPrefix + CrosshairStyle.Ponto, "{\"size\":99999,\"opacity\":-3}");
                PlayerPrefs.SetInt(CrosshairSettings.KeyPrefix + "style", 77);
                CrosshairSettings.Load();
                string cross = JsonUtility.ToJson(CrosshairSettings.Current);
                CrosshairSettings.Select(CrosshairStyle.Ponto);
                Log("bad data: cross back to default=" + (cross == JsonUtility.ToJson(CrosshairSettings.Default(CrosshairStyle.Cruz))) +
                    " dot size=" + CrosshairSettings.Current.size + " opacity=" + CrosshairSettings.Current.opacity);
                CrosshairSettings.DeleteSaved();

                // red dot page (its own save keys too)
                RedDotSettings.KeyPrefix = "gs_test_rd_";
                RedDotSettings.DeleteSaved();
                ui.RedDotPageOpen = true;
                yield return new WaitForSeconds(0.3f);
                Shot("reddot_editor_default");
                yield return new WaitForSeconds(0.3f);
                RedDotSettings.Current.shape = RedDotShape.AnelPonto;
                RedDotSettings.Current.SetRgb(new Color(0.25f, 1f, 0.2f));
                RedDotSettings.Current.size = 6f;
                RedDotSettings.Save();
                string rdSaved = JsonUtility.ToJson(RedDotSettings.Current);
                RedDotSettings.Load();
                Log("red dot save/load: same=" + (rdSaved == JsonUtility.ToJson(RedDotSettings.Current)) + " " + rdSaved);
                yield return new WaitForSeconds(0.3f);
                Shot("reddot_editor_changed");
                yield return new WaitForSeconds(0.3f);
                PlayerPrefs.SetString(RedDotSettings.KeyPrefix + "cfg", "{\"size\":999,\"shape\":9,\"brightness\":-1}");
                RedDotSettings.Load();
                Log("red dot bad data: size=" + RedDotSettings.Current.size + " shape=" + RedDotSettings.Current.shape + " brightness=" + RedDotSettings.Current.brightness);
                RedDotSettings.DeleteSaved();
                ui.RedDotPageOpen = false;

                // in game, through the real HUD
                var nb = NetBootstrap.I;
                nb.PracticeMap = 0;
                nb.PracticeBotEnemies = 0;
                nb.HostOffline(true);
                float t1 = Time.time;
                while ((PlayerAvatar.Local == null || GameState.Instance == null || GameState.Instance.CurrentPhase != MatchPhase.Live) && Time.time - t1 < 60f) yield return null;
                var me = PlayerAvatar.Local;
                if (me == null) Log("FAIL no local avatar");
                else
                {
                    Log("editor closed when the match started=" + !ui.CrosshairEditorOpen);
                    PlayerAvatar.TestInput = new InputFrame();
                    yield return new WaitForSeconds(1.5f);
                    for (int i = 0; i < 3; i++)
                    {
                        CrosshairSettings.Select((CrosshairStyle)i);
                        yield return new WaitForSeconds(0.3f);
                        Shot("game_" + (CrosshairStyle)i + "_still");
                        Log("still: inaccuracy=" + me.weapons.lastInaccuracy.ToString("0.00") + " deg");
                        yield return new WaitForSeconds(0.4f);
                        float tm = Time.time;
                        bool shot = false;
                        while (Time.time - tm < 1f)
                        {
                            PlayerAvatar.TestInput = new InputFrame { move = new Vector2(i == 1 ? -1f : 1f, 0f) };
                            if (!shot && Time.time - tm > 0.6f) { shot = true; Shot("game_" + (CrosshairStyle)i + "_moving"); Log("moving: inaccuracy=" + me.weapons.lastInaccuracy.ToString("0.00") + " deg"); }
                            yield return null;
                        }
                        PlayerAvatar.TestInput = new InputFrame();
                        yield return new WaitForSeconds(0.7f);
                    }
                    ui.PauseOpen = true;
                    yield return new WaitForSeconds(0.3f);
                    Shot("pause");
                    yield return new WaitForSeconds(0.4f);
                    ui.CrosshairEditorOpen = true;
                    yield return new WaitForSeconds(0.3f);
                    Shot("pause_editor");
                    yield return new WaitForSeconds(0.4f);
                }
            }
            CrosshairSettings.DeleteSaved();
            PlayerPrefs.Save();
            PlayerAvatar.TestInput = null;
            Log("DONE");
            Application.Quit(0);
        }

        // ---------------------------------------------------------------- practice

        IEnumerator PracticeTest(PlayerAvatar me)
        {
            // ---- Hook charges: fire 4 times at a real anchor -> 3 attach, 4th is denied; then recharge.
            // a real anchor overhead (the spawn warehouse roof on Porto)
            Vector3 anchor = Physics.Raycast(me.EyePosition, (Vector3.up + me.transform.forward * 0.4f).normalized, out var anchorHit, 40f, ~(1 << Layers.Clip), QueryTriggerInteraction.Ignore)
                ? anchorHit.point : me.EyePosition + me.transform.forward * 10f;
            Log("hook charges at start=" + me.hooks.Charges + "/" + me.hooks.MaxCharges);
            int attaches = 0;
            for (int i = 0; i < 4; i++)
            {
                PlayerAvatar.TestInput = Aim(me, anchor);
                yield return null;
                bool att = false;
                float tf = Time.time;
                while (Time.time - tf < 0.35f)
                {
                    PlayerAvatar.TestInput = new InputFrame { hook = true };
                    att |= me.hooks.Attached;
                    yield return null;
                }
                if (att) attaches++;
                PlayerAvatar.TestInput = new InputFrame();
                yield return Frames(3);
                Log("hook fire #" + (i + 1) + " attached=" + att + " charges left=" + me.hooks.Charges);
                float tl0 = Time.time;
                while (!me.move.grounded && Time.time - tl0 < 4f) yield return null;
            }
            float tw = Time.time;
            int c0 = me.hooks.Charges;
            while (me.hooks.Charges < me.hooks.MaxCharges && Time.time - tw < 10f) yield return null;
            Log("hook attaches=" + attaches + "/4 (expected 3). recharge " + c0 + " -> " + me.hooks.Charges + " in " + (Time.time - tw).ToString("0.0") + "s (each charge " + GrappleTuning.I.rechargeTime + "s, used at different times)");

            // ---- Pull test under the crane jib.
            me.move.ResetState(MapPorto.TestCraneFrom, 0f);
            me.move.velocity = new Vector3(0f, 0f, 14f);
            PlayerAvatar.TestInput = Aim(me, MapPorto.TestCraneAim);
            yield return null;
            float tA = Time.time;
            while (!me.hooks.Attached && Time.time - tA < 1f) { PlayerAvatar.TestInput = new InputFrame { hook = true }; yield return null; }
            Vector3 ap = me.hooks.hook.point;
            float d0 = Vector3.Distance(me.move.Center, ap), vMax = 0f;
            float tS = Time.time;
            while (Time.time - tS < 0.9f && me.hooks.Attached) { PlayerAvatar.TestInput = new InputFrame { hook = true }; vMax = Mathf.Max(vMax, me.move.velocity.magnitude); yield return null; }
            Shot("pull");
            Log("pull: distance " + d0.ToString("0.0") + " -> " + Vector3.Distance(me.move.Center, ap).ToString("0.0") + " m, max " + (vMax / SourceMovement.U).ToString("0") + " u/s, target " + (me.hooks.hook.pullTarget / SourceMovement.U).ToString("0") + " u/s");
            PlayerAvatar.TestInput = new InputFrame();
            float tl = Time.time;
            while (!me.move.grounded && Time.time - tl < 6f) yield return null;

            // ---- Lean right and left (the drop after the pull may have killed the player: fall damage).
            Log("after the pull drop: alive=" + me.alive.Value + " health=" + me.health.Value);
            yield return WaitLive(me);
            me.move.ResetState(MapPorto.TestOpen + Vector3.up * 0.05f, 90f);
            yield return Frames(5);
            Vector3 eye0 = me.EyePosition;
            for (int i = 0; i < 30; i++) { PlayerAvatar.TestInput = new InputFrame { lean = 1f }; yield return null; }
            Shot("lean_right");
            Log("lean right: amount=" + me.LeanAmount.ToString("0.00") + " eye shift=" + Vector3.Dot(me.EyePosition - eye0, me.transform.right).ToString("0.00") + "m camera roll=" + (CameraRig.Instance != null ? CameraRig.Instance.transform.eulerAngles.z.ToString("0") : "?"));
            for (int i = 0; i < 40; i++) { PlayerAvatar.TestInput = new InputFrame { lean = -1f }; yield return null; }
            Log("lean left: amount=" + me.LeanAmount.ToString("0.00") + " eye shift=" + Vector3.Dot(me.EyePosition - eye0, me.transform.right).ToString("0.00") + "m");
            PlayerAvatar.TestInput = new InputFrame();
            yield return Frames(30);

            // ---- Spray: crosshair offset must climb with the recoil.
            PlayerAvatar.TestInput = new InputFrame { pitchDelta = -me.PitchLocal };
            yield return null;
            float tsp = Time.time;
            while (Time.time - tsp < 1.0f) { PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = true }; yield return null; }
            Vector2 punch = me.weapons.aimPunch;
            Shot("spray_crosshair");
            Log("spray: punch=" + punch + " -> crosshair stays in the center, bullets go " + (punch.y * 0.55f).ToString("0.0") + " deg above it (camera shows " + (punch.y * 0.45f).ToString("0.0") + " deg)");
            PlayerAvatar.TestInput = new InputFrame();
            yield return new WaitForSeconds(1f);

            // ---- Quick-switch: sniper shot, switch to pistol and back -> can fire again right away.
            me.weapons.DebugGive(WeaponDB.Sniper, WeaponDB.P9);
            yield return new WaitForSeconds(0.3f);
            int shots0 = me.weapons.shotsFired;
            while (me.weapons.shotsFired == shots0) { PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = true }; yield return null; }
            PlayerAvatar.TestInput = new InputFrame();
            float tShot = Time.time;
            yield return null;
            bool before = me.weapons.CanFireNow;
            PlayerAvatar.TestInput = new InputFrame { slot = 2 };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame { slot = 1 };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            float tq = Time.time;
            while (!me.weapons.CanFireNow && Time.time - tq < 2f) yield return null;
            Log("quick-switch: sniper bolt " + (60f / WeaponDB.Get(WeaponDB.Sniper).rpm).ToString("0.00") + "s; canFire right after shot=" + before + "; after switch back ready in " + (Time.time - tShot).ToString("0.00") + "s");

            // ---- Red dots: framed window with the reticle, no modelled open sights, 1.5x zoom, no screen crosshair.
            // The last pass uses a customized reticle (test save keys: the player's settings are never touched).
            RedDotSettings.KeyPrefix = "gs_test_rd_";
            RedDotSettings.DeleteSaved();
            foreach (int id in new[] { WeaponDB.P67, WeaponDB.P9, WeaponDB.M60, WeaponDB.Magnum, WeaponDB.AR7, -WeaponDB.P67 })
            {
                if (id < 0)
                {
                    RedDotSettings.Current.shape = RedDotShape.Chevron;
                    RedDotSettings.Current.SetRgb(new Color(0.1f, 0.9f, 1f));
                    RedDotSettings.Save();
                }
                int wid = Mathf.Abs(id);
                bool sec = WeaponDB.Get(wid).slot == WeaponSlot.Secondary;
                me.weapons.DebugGive(sec ? WeaponDB.AR7 : wid, sec ? wid : WeaponDB.P9, -1, sec ? 1 : 0);
                yield return new WaitForSeconds(1.2f);
                float baseFov = GameSettings.VerticalFov();
                float ta = Time.time;
                while (Time.time - ta < 0.7f) { PlayerAvatar.TestInput = new InputFrame { alt = true, altPressed = Time.time - ta < 0.02f }; yield return null; }
                float zoom = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(CameraRig.Instance.cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                Log("aiming " + WeaponDB.Get(wid).name + " (" + WeaponDB.Get(wid).SightLabel + "): ads=" + me.weapons.AdsAmount.ToString("0.00") + " zoom " + zoom.ToString("0.00") + "x");
                Shot(id < 0 ? "ads_custom" : "ads_" + id);
                PlayerAvatar.TestInput = new InputFrame();
                yield return new WaitForSeconds(0.4f);
            }
            RedDotSettings.DeleteSaved();
            me.weapons.ResetForRound();

            // ---- Katana (slot 3): idle pose and two alternating slashes.
            yield return new WaitForSeconds(0.5f);
            PlayerAvatar.TestInput = new InputFrame { slot = 3 };
            yield return null;
            PlayerAvatar.TestInput = new InputFrame();
            yield return new WaitForSeconds(0.9f);
            Shot("katana_idle");
            for (int k = 0; k < 2; k++)
            {
                PlayerAvatar.TestInput = new InputFrame { fire = true, firePressed = true };
                yield return null;
                PlayerAvatar.TestInput = new InputFrame();
                yield return new WaitForSeconds(0.12f);
                Shot("katana_slash" + k + "_a");
                yield return new WaitForSeconds(0.1f);
                Shot("katana_slash" + k + "_b");
                yield return new WaitForSeconds(0.5f);
            }
            var kd = WeaponDB.Get(WeaponDB.Katana);
            Log("katana: dmg=" + kd.knifeLight + " back=" + kd.knifeLightBack + " reach=" + kd.knifeRange + "m current=" + me.weapons.Current?.name);
        }

        // ---------------------------------------------------------------- bots

        /// <summary>
        /// Respawn modes against bots: logs the score, kills, respawn delays, zone states and whether bots fight each other
        /// in the deathmatch; screenshots of the HUD and the scoreboard. The human walks to the zones in conquest.
        /// </summary>
        IEnumerator ModeTest(PlayerAvatar me, float start)
        {
            var gs = GameState.Instance;
            Log("mode=" + gs.Mode + " limit=" + gs.ScoreLimit + " time=" + gs.MatchTime + "s zones=" + gs.zones.Value.count + " (scene zones=" + ConquestZone.Count + ") avatars=" + PlayerAvatar.All.Count);
            var teams = new System.Text.StringBuilder();
            foreach (var a in PlayerAvatar.All) teams.Append(a.DisplayName + ":" + a.team.Value + " ");
            Log("teams " + teams);
            var deadAt = new System.Collections.Generic.Dictionary<PlayerAvatar, float>();
            var respawns = new System.Collections.Generic.List<float>();
            var spawnGaps = new System.Collections.Generic.List<float>();
            float nextReport = Time.time + 6f, nextShot = Time.time + 3f;
            int shotN = 0, zoneIdx = 0;
            float zoneSince = -1f;
            bool tookZone = false;
            int shielded = 0;
            while (Time.time - start < runTime - 2f && gs.CurrentPhase != MatchPhase.MatchEnd)
            {
                foreach (var a in PlayerAvatar.All)
                {
                    if (a == null) continue;
                    if (!a.alive.Value) { if (!deadAt.ContainsKey(a)) deadAt[a] = Time.time; }
                    else if (deadAt.TryGetValue(a, out float t0))
                    {
                        respawns.Add(Time.time - t0);
                        float nearest = 999f;
                        foreach (var o in PlayerAvatar.All) if (o != null && o != a && o.alive.Value && o.team.Value != a.team.Value) nearest = Mathf.Min(nearest, Vector3.Distance(o.transform.position, a.transform.position));
                        spawnGaps.Add(nearest);
                        if (a.spawnShield.Value) shielded++;
                        deadAt.Remove(a);
                    }
                }
                // conquest: the human jumps to the single point and stands in it
                if (gs.Mode == GameMode.Conquista && gs.CurrentPhase == MatchPhase.Live && me.alive.Value && gs.zones.Value.count > 0)
                {
                    var zone = ConquestZone.Get(ConquestZone.MainIndex);
                    if (zone != null && !zone.Contains(me.move.Center))
                    {
                        me.move.ResetState(zone.transform.position + zone.Up * 0.1f, zone.transform.rotation);
                        zoneSince = Time.time;
                    }
                    else if (zone != null && zoneSince > 0f && gs.zones.Value.Owner(zone.index) == me.team.Value)
                    {
                        if (!tookZone) { tookZone = true; Log("human took zone " + zone.Letter + " in " + (Time.time - zoneSince).ToString("0.0") + " s"); Shot("zone_taken"); }
                        zoneIdx++;
                        zoneSince = -1f;
                    }
                }
                PlayerAvatar.TestInput = new InputFrame();
                if (Time.time > nextShot && shotN < 3) { Shot("mode_view" + shotN); shotN++; nextShot = Time.time + 12f; }
                if (Time.time > nextReport)
                {
                    nextReport = Time.time + 10f;
                    var z = gs.zones.Value;
                    string zs = "";
                    for (int i = 0; i < z.count; i++) if (ConquestZone.IsActive(i)) zs += (char)(65 + i) + "=" + z.Owner(i) + "/" + z.Capture(i) + " ";
                    GameState.Leader(out string ln, out int lk, out _);
                    var ks = new System.Text.StringBuilder();
                    foreach (var a in PlayerAvatar.All) if (a != null) ks.Append(a.DisplayName + " " + (a.IsBot ? a.botKills.Value : a.Session != null ? a.Session.kills.Value : 0) + "/" + (a.IsBot ? a.botDeaths.Value : a.Session != null ? a.Session.deaths.Value : 0) + (a.alive.Value ? "" : "(morto)") + "  ");
                    Log("t=" + (Time.time - start).ToString("0") + " phase=" + gs.CurrentPhase + " left=" + gs.TimeLeft.ToString("0") + " score " + gs.scoreA.Value + "-" + gs.scoreB.Value + " leader=" + ln + " " + lk + " zones " + zs + "| " + ks);
                }
                yield return null;
            }
            if (Has("-gs-outline")) yield return OutlineCheck(me);
            GameUI.ShowScoreboard = true;
            yield return new WaitForSeconds(0.4f);
            Shot("mode_scoreboard");
            yield return new WaitForSeconds(0.3f);
            GameUI.ShowScoreboard = false;
            float avg = 0f, mn = 99f, mx = 0f;
            foreach (var r in respawns) { avg += r; mn = Mathf.Min(mn, r); mx = Mathf.Max(mx, r); }
            float gap = 0f, gapMin = 999f;
            foreach (var g in spawnGaps) { gap += g; gapMin = Mathf.Min(gapMin, g); }
            Log("respawns=" + respawns.Count + (respawns.Count > 0 ? " delay avg=" + (avg / respawns.Count).ToString("0.0") + " min=" + mn.ToString("0.0") + " max=" + mx.ToString("0.0") + " nearest enemy at spawn avg=" + (gap / spawnGaps.Count).ToString("0") + "m min=" + gapMin.ToString("0") + "m" : "") + " shielded=" + shielded);
            Log("end phase=" + gs.CurrentPhase + " winner=" + gs.matchWinner.Value + " text='" + gs.WinnerText() + "' score " + gs.scoreA.Value + "-" + gs.scoreB.Value);
        }

        /// <summary>
        /// Kill feed icons: a real wallbang headshot with the Lança through a 20 cm wall, a plain AR-7 kill, a bot that falls
        /// and the player falling. Logs each line the feed got and takes a picture of the feed.
        /// </summary>
        IEnumerator FeedCheck(PlayerAvatar me)
        {
            yield return WaitLive(me);
            var enemies = new List<PlayerAvatar>();
            foreach (var a in PlayerAvatar.All) if (a != null && a != me && a.alive.Value && a.team.Value != me.team.Value) enemies.Add(a);
            if (enemies.Count < 5) { Log("FAIL feed: need 5 live enemies, found " + enemies.Count); yield break; }
            var target = enemies[0];
            me.weapons.DebugGive(WeaponDB.Sniper, WeaponDB.P9, -1, 0);
            for (int i = 0; i < 60; i++) yield return null;
            Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = me.transform.position + fwd * 4f + Vector3.up * 1.2f;
            wall.transform.rotation = Quaternion.LookRotation(fwd);
            wall.transform.localScale = new Vector3(3f, 3.5f, 0.2f);
            Physics.SyncTransforms();
            bool fired = false;
            for (int i = 0; i < 240 && target.alive.Value; i++)
            {
                me.health.Value = 100;
                target.move.ResetState(me.transform.position + fwd * 8f, Quaternion.LookRotation(-fwd));
                var f = Aim(me, target.visuals.HeadCamPosition);
                if (i == 5) { f.alt = true; f.altPressed = true; } // scope in: the Lança is wild without it
                if (i >= 30 && i % 40 == 30) { f.fire = true; f.firePressed = true; fired = true; }
                PlayerAvatar.TestInput = f;
                yield return null;
            }
            PlayerAvatar.TestInput = new InputFrame();
            Log("feed wallbang: fired=" + fired + " target dead=" + !target.alive.Value + " last='" + GameUI.DebugLastKill + "' (expected head True, wall True)");
            Destroy(wall);
            yield return new WaitForSeconds(0.3f);

            // espeto: two enemies in a line, one headshot goes through the first into the second
            var front = enemies[1];
            var back = enemies[2];
            var lines = new List<string>();
            int feedBefore = GameUI.DebugKillCount, espetoShots = 0;
            float te = Time.time;
            for (int i = 0; Time.time - te < 3f && (front.alive.Value || back.alive.Value); i++)
            {
                me.health.Value = 100;
                if (front.alive.Value) front.move.ResetState(me.transform.position + fwd * 8f, Quaternion.LookRotation(-fwd));
                if (back.alive.Value)
                {
                    // the back one's head sits on the line from the eye through the front one's head, 3 m further
                    Vector3 eye = CameraRig.Instance.cam.transform.position, fh = front.visuals.HeadCamPosition;
                    Vector3 bp = me.transform.position + fwd * 11f;
                    back.move.ResetState(bp, Quaternion.LookRotation(-fwd));
                    Vector3 headOff = back.visuals.HeadCamPosition - back.transform.position;
                    Vector3 want = eye + (fh - eye).normalized * (Vector3.Distance(eye, fh) + 3f);
                    if (front.alive.Value) back.move.ResetState(want - headOff, Quaternion.LookRotation(-fwd));
                }
                var f = Aim(me, (front.alive.Value ? front : back).visuals.HeadCamPosition);
                if (i == 5 && me.weapons.Zoom == 0) { f.alt = true; f.altPressed = true; }
                // a single bullet: it has to kill both
                if (espetoShots == 0 && Time.time - te > 0.4f && me.weapons.CanFireNow) { f.fire = true; f.firePressed = true; espetoShots++; }
                PlayerAvatar.TestInput = f;
                yield return null;
                while (GameUI.DebugKillCount > feedBefore + lines.Count) lines.Add(GameUI.DebugKill(feedBefore + lines.Count));
            }
            PlayerAvatar.TestInput = new InputFrame();
            Log("feed espeto: shots=" + espetoShots + " back hp=" + back.health.Value + " front dead=" + !front.alive.Value + " back dead=" + !back.alive.Value + " lines: " + string.Join(" / ", lines) + " (expected front wall False, back wall True)");

            enemies[3].ServerApplyDamage(1000, me, WeaponDB.AR7, false, me.EyePosition);
            yield return new WaitForSeconds(0.3f);
            Log("feed plain: last='" + GameUI.DebugLastKill + "'");
            enemies[4].ServerApplyDamage(1000, null, DeathCause.Fall, false, enemies[4].transform.position);
            yield return new WaitForSeconds(0.3f);
            Log("feed bot fall: last='" + GameUI.DebugLastKill + "'");
            me.ServerApplyDamage(1000, null, DeathCause.Fall, false, me.transform.position);
            yield return new WaitForSeconds(0.5f);
            Log("feed my fall: last='" + GameUI.DebugLastKill + "'");
            Shot("killfeed");
        }

        /// <summary>Red dot outline: an enemy bot 8 m in front of the human, aimed at with the R4 (outline on) and from the hip (off).</summary>
        IEnumerator OutlineCheck(PlayerAvatar me)
        {
            yield return WaitLive(me);
            PlayerAvatar target = null;
            foreach (var a in PlayerAvatar.All) if (a != null && a != me && a.alive.Value && a.team.Value != me.team.Value) { target = a; break; }
            if (target == null) { Log("outline: no live enemy"); yield break; }
            me.weapons.DebugGive(WeaponDB.R4, WeaponDB.P9, -1, 0);
            for (int i = 0; i < 40; i++) yield return null;
            for (int pass = 0; pass < 2; pass++)
            {
                bool ads = pass == 0;
                for (int i = 0; i < 50; i++)
                {
                    me.health.Value = 100;
                    Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized;
                    if (target.alive.Value) target.move.ResetState(me.transform.position + fwd * 8f, Quaternion.LookRotation(-fwd));
                    var f = Aim(me, target.transform.position + Vector3.up * 1.1f);
                    f.alt = ads; f.altPressed = ads && i == 0;
                    PlayerAvatar.TestInput = f;
                    yield return null;
                }
                Log("outline " + (ads ? "aiming" : "hip") + ": ads=" + me.weapons.AdsAmount.ToString("0.00") + " sight=" + me.weapons.Current.sight + " outlined=" + RedDotSettings.OutlineFor(target) + " state=" + target.visuals.OutlineState + " target alive=" + target.alive.Value);
                Shot(ads ? "outline_on" : "outline_off");
            }
            // the team line on everyone else (1 = faint line), then the mark lingering after the enemy hides behind a wall
            var states = new System.Text.StringBuilder();
            foreach (var a in PlayerAvatar.All) if (a != null && a != me) states.Append(a.DisplayName + (RedDotSettings.IsEnemy(a) ? "(inimigo)" : "(aliado)") + "=" + a.visuals.OutlineState + " ");
            Log("outline team states: " + states);
            GameObject wall = null;
            int stateHidden = -1, stateLater = -1;
            float wallAt = -1f;
            for (int i = 0; stateLater < 0 && i < 2000; i++)
            {
                me.health.Value = 100;
                Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized;
                if (target.alive.Value) target.move.ResetState(me.transform.position + fwd * 8f, Quaternion.LookRotation(-fwd));
                var f = Aim(me, target.transform.position + Vector3.up * 1.1f);
                f.alt = true; f.altPressed = i == 0;
                PlayerAvatar.TestInput = f;
                if (i == 60)
                {
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position = me.transform.position + fwd * 4f + Vector3.up * 1.2f;
                    wall.transform.rotation = Quaternion.LookRotation(fwd);
                    wall.transform.localScale = new Vector3(4f, 3.5f, 0.3f);
                    Log("outline before wall: state=" + target.visuals.OutlineState);
                    wallAt = Time.time;
                }
                if (wallAt > 0f && stateHidden < 0 && Time.time - wallAt >= 0.3f) { stateHidden = target.visuals.OutlineState; Shot("outline_linger"); }
                if (wallAt > 0f && Time.time - wallAt >= 1.5f) stateLater = target.visuals.OutlineState;
                yield return null;
            }
            Log("outline behind wall: after ~0.3 s state=" + stateHidden + " (3 = lingering), after ~1.5 s state=" + stateLater + " (1 = only the team line)");
            if (wall != null) Destroy(wall);
            PlayerAvatar.TestInput = new InputFrame();
        }

        IEnumerator BotsTest(PlayerAvatar me, float start)
        {
            var sess = PlayerSession.Local;
            float hpMin = me.health.Value;
            var gs0 = GameState.Instance;
            Log("match settings: bots=" + gs0.botsTeam0.Value + "+" + gs0.botsTeam1.Value + " roundsToWin=" + gs0.RoundsToWin + " maxRounds=" + gs0.MaxRounds + " halftimeAfter=" + gs0.HalfRounds + " roundTime=" + gs0.RoundTime + "s timeLeft=" + gs0.TimeLeft.ToString("0"));
            bool wasAlive = true;
            float diedAt = -1f;
            int deathChecks = 0;
            bool killShot = false;
            float replayDied = -1f, replayStarted = -1f;
            int replayStage = 0, replayChecks = 0;
            float nextReport = Time.time + 8f;
            float nextShot = Time.time + 6f;
            int shotN = 0;
            bool visit = Has("-gs-visit") && LapsoTemporalMap.Instance != null;
            while (Time.time - start < runTime - 2f)
            {
                // Lapso: walk over to the enemy big island (n-1) and stand there, to see the bots fight
                if (visit && me.alive.Value && GameState.Instance.CurrentPhase == MatchPhase.Live && me.transform.up.y < 0f)
                {
                    Vector3 c = LapsoTemporalMap.Instance.BigCenter(-1);
                    me.move.ResetState(c + new Vector3(6f, 0.1f, 6f), Quaternion.identity);
                    Log("visit: human placed on the n-1 big island at " + me.transform.position.ToString("0"));
                }
                hpMin = Mathf.Min(hpMin, me.alive.Value ? me.health.Value : 0);
                // ---- death camera + corpse checks (first two deaths)
                if (wasAlive && !me.alive.Value) { diedAt = Time.time; killShot = false; if (replayChecks < 2 && Has("-gs-replay")) { replayDied = Time.time; replayStage = 0; } }
                // ---- "ver como morreu": the last 10 s before the death from the killer's eyes
                var kr = KillReplay.Instance;
                if (replayDied > 0f && kr != null)
                {
                    if (replayStage == 0 && Time.time - replayDied > 4.3f)
                    {
                        replayStage = 1;
                        Log("replay: can play=" + kr.CanPlay);
                        if (kr.CanPlay) { kr.Play(); replayStarted = Time.time; } else { replayDied = -1f; replayChecks++; }
                    }
                    else if (replayStage == 1 && Time.time - replayStarted > 3f)
                    {
                        replayStage = 2;
                        int ghostsNow = 0;
                        foreach (var v in FindObjectsByType<AvatarVisuals>()) if (v.name.StartsWith("ReplayGhost")) ghostsNow++;
                        Log("replay: playing=" + kr.Playing + " pov=" + kr.PovName + " killer view=" + kr.PovIsKiller + " progress=" + kr.Progress.ToString("0.00") + " death in " + kr.SecondsToDeath.ToString("0.0") + " s, ghosts=" + ghostsNow + " alive bots now=" + BotBrain.All.FindAll(b => b.GetComponent<PlayerAvatar>().alive.Value).Count);
                        Shot("replay" + replayChecks + "_early");
                    }
                    else if (replayStage == 2 && kr.Playing && kr.SecondsToDeath < 0.35f)
                    {
                        replayStage = 3;
                        Shot("replay" + replayChecks + "_death");
                        Log("replay: at the moment of the death, pov=" + kr.PovName + " progress=" + kr.Progress.ToString("0.00"));
                    }
                    else if (replayStage >= 2 && Time.time - replayStarted > 12.5f)
                    {
                        Log("replay: finished playing=" + kr.Playing);
                        replayDied = -1f;
                        replayChecks++;
                    }
                }
                wasAlive = me.alive.Value;
                if (diedAt > 0f && deathChecks < 2)
                {
                    var rig = CameraRig.Instance;
                    if (!killShot && Time.time - diedAt > 1.3f && rig != null)
                    {
                        killShot = true;
                        Shot("killcam" + deathChecks);
                        Log("killcam active=" + rig.KillCamActive + " killer=" + (rig.Killer != null ? rig.Killer.DisplayName : "-") + " weapon=" + (rig.KillWeapon >= 0 ? WeaponDB.Get(rig.KillWeapon).name : "-") +
                            " head=" + rig.KillHead + " dist=" + rig.KillDistance.ToString("0") + "m killerHP=" + (rig.Killer != null ? rig.Killer.health.Value : -1) + " fov=" + rig.cam.fieldOfView.ToString("0"));
                    }
                    if (Time.time - diedAt > 3.5f)
                    {
                        var corpses = Effects.Corpses;
                        var c = corpses.Count > 0 ? corpses[corpses.Count - 1] : null;
                        if (c != null)
                        {
                            float ground = Physics.Raycast(c.transform.position + Vector3.up * 0.5f, Vector3.down, out var gh, 50f, Layers.WorldMask) ? c.transform.position.y - gh.point.y : -1f;
                            var rb = c.GetComponent<Rigidbody>();
                            Log("corpse: upright=" + Vector3.Dot(c.transform.up, Vector3.up).ToString("0.00") + " (1=standing, 0=lying) heightAboveGround=" + ground.ToString("0.00") + "m speed=" + (rb != null ? rb.linearVelocity.magnitude.ToString("0.00") : "?"));
                        }
                        else Log("corpse: none");
                        deathChecks++;
                        diedAt = -1f;
                    }
                }
                // passive human: look at the nearest bot (for screenshots) but never shoot
                PlayerAvatar near = null;
                float nd = 1e9f;
                foreach (var a in PlayerAvatar.All)
                    if (a != null && a.IsBot && a.alive.Value) { float d = Vector3.Distance(a.transform.position, me.transform.position); if (d < nd) { nd = d; near = a; } }
                PlayerAvatar.TestInput = near != null && me.alive.Value ? Aim(me, near.transform.position + Vector3.up * 1.2f) : new InputFrame();
                if (Time.time > nextShot && shotN < 4) { Shot("view" + shotN); shotN++; nextShot = Time.time + 9f; }
                if (Time.time > nextReport)
                {
                    nextReport = Time.time + 10f;
                    Report(me, sess, hpMin);
                }
                yield return null;
            }
            Report(me, sess, hpMin);
        }

        void Report(PlayerAvatar me, PlayerSession sess, float hpMin)
        {
            var gs = GameState.Instance;
            string s = "t=" + Time.time.ToString("0") + " round=" + (gs != null ? gs.round.Value : -1) + " score " + (gs != null ? gs.scoreA.Value + "-" + gs.scoreB.Value : "?") +
                       " | human hpMin=" + hpMin + " deaths=" + (sess != null ? sess.deaths.Value : -1);
            foreach (var b in BotBrain.All)
            {
                var av = b.GetComponent<PlayerAvatar>();
                s += " | " + av.DisplayName + " [" + b.Skill + ", " + av.weapons.Current.name + "] moved=" + b.distanceTraveled.ToString("0") + "m maxSpeed=" + b.maxSpeedU.ToString("0") + "u/s hooks=" + b.hooksUsed +
                     " engagements=" + b.engagements + " shots=" + av.weapons.shotsFired + " kills=" + av.botKills.Value + " hookDbg{" + b.hookDebug + "}" +
                     " pos=" + av.transform.position.ToString("0") + " pathToHuman=" + BotNav.Path(av.transform.position, me.transform.position, new UnityEngine.AI.NavMeshPath()) +
                     (LapsoTemporalMap.Instance != null ? " alive=" + av.alive.Value + " up=" + av.transform.up.ToString("0.0") + " drift=" + av.DriftDistance.ToString("0.0") + "m grounded=" + av.move.grounded : "");
            }
            Log(s);
        }
    }
}

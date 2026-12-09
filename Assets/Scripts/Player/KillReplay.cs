using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// "Ver como morreu": records what this machine sees of every player (about 30 times a second) and, after you die,
    /// plays the last 10 s before the death again from your killer's eyes (your own when nobody killed you).
    /// The replay uses ghost copies of the players; the real ones keep playing underneath, hidden, so hitboxes and the
    /// match are never touched. Lives on the local player's camera rig.
    /// </summary>
    public class KillReplay : MonoBehaviour
    {
        public static KillReplay Instance;

        /// <summary>Seconds shown before the death, seconds after it, and how long is kept while alive.</summary>
        public const float Before = 10f, After = 1f, Keep = 12f;
        const float SampleEvery = 1f / 30f;
        /// <summary>Replay key while dead. While alive (freeze time, round end) F inspects the weapon, so it is G then.</summary>
        public const KeyCode Key = KeyCode.F, AliveKey = KeyCode.G;

        struct Snap
        {
            public ulong id;
            public int team, weapon;
            public bool alive;
            public Vector3 pos, eye;
            public Quaternion rot, look;
            public float pitch, crouch, lean;
            public byte hook;
            public Vector3 hookPoint;
        }

        class Frame
        {
            public float t;
            public readonly List<Snap> snaps = new List<Snap>(12);
        }

        struct Shot
        {
            public float t;
            public ulong id;
            public int weapon;
            public Vector3[] ends;
        }

        class Ghost
        {
            public GameObject go;
            public AvatarVisuals vis;
            public LineRenderer ropeL, ropeR;
            public int weapon = -1;
            public bool pov;
        }

        readonly List<Frame> frames = new List<Frame>();
        readonly Stack<Frame> freeFrames = new Stack<Frame>(); // recycled samples: recording allocates nothing in steady state
        readonly List<Shot> shots = new List<Shot>();
        float nextSample;

        // death and playback
        float deathTime = -1f;
        ulong deathPovId;
        string deathPovName = "";
        bool deathPovIsKiller;
        ulong povId;
        string povName = "";
        List<Frame> clip;
        List<Shot> clipShots;
        float clipStart, clipEnd, playT;
        int frameIdx, shotIdx;
        readonly Dictionary<ulong, Ghost> ghosts = new Dictionary<ulong, Ghost>();

        // ---- play of the match (JOGADA DA PARTIDA): the fastest kill, saved here when the host announces it
        /// <summary>Seconds of a highlight before the kill.</summary>
        public const float HighlightBefore = 5.5f;
        class Highlight
        {
            public readonly List<Frame> frames = new List<Frame>();
            public readonly List<Shot> shots = new List<Shot>();
            public ulong pov;
            public string killer;
            public int speed, weapon;
            public float killT;
        }
        struct PendingHighlight
        {
            public float at, killT;
            public ulong killer;
            public string name;
            public int speed, weapon;
            public bool side, match;
        }
        readonly List<PendingHighlight> pending = new List<PendingHighlight>();
        Highlight sideBest, matchBest, showing;
        Vector3 camPos;
        Quaternion camRot = Quaternion.identity;

        /// <summary>Whether the replay is on screen (the real players are hidden meanwhile).</summary>
        public bool Playing { get; private set; }
        /// <summary>Hides the real players' bodies and ropes while the replay plays.</summary>
        public static bool Hiding => Instance != null && Instance.Playing;
        public string PovName => povName;
        public bool PovIsKiller { get; private set; }
        public float Progress => Playing ? Mathf.InverseLerp(clipStart, clipEnd, playT) : 0f;
        public float SecondsToDeath => (showing != null ? showing.killT : deathTime) - playT;
        /// <summary>A highlight is on screen (not the death replay): title, killer, speed and weapon for the HUD.</summary>
        public bool IsHighlight => Playing && showing != null;
        public bool HighlightIsMatch { get; private set; }
        public string HighlightKiller => showing != null ? showing.killer : "";
        public int HighlightSpeed => showing != null ? showing.speed : 0;
        public int HighlightWeapon => showing != null ? showing.weapon : -1;
        public bool HasHighlight(bool match) => (match ? matchBest : sideBest) != null;
        /// <summary>
        /// A death to show: there is footage of it and you are still dead, or the round is over / not started yet
        /// (round end and freeze time: about 11 s, enough for the whole replay even after being revived).
        /// </summary>
        public bool CanPlay => deathTime > 0f && Local != null && (!Local.alive.Value || !RoundRunning) && frames.Count > 1 && frames[0].t < deathTime;
        static bool RoundRunning => GameState.Instance == null || GameState.Instance.CurrentPhase == MatchPhase.Live;

        static PlayerAvatar Local => PlayerAvatar.Local;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            Stop();
            if (Instance == this) Instance = null;
        }

        /// <summary>Called when the local player dies; the killer can be null (falls, crashes, drifting away).</summary>
        public void OnDeath(PlayerAvatar killer)
        {
            if (deathTime < 0f || Time.time - deathTime > 1f) deathTime = Time.time;
            var pov = killer != null && killer.IsSpawned ? killer : Local;
            deathPovIsKiller = pov != Local;
            deathPovId = pov != null ? pov.NetworkObjectId : 0;
            deathPovName = pov != null ? pov.DisplayName : "";
        }

        /// <summary>A shot seen on this machine (local, remote or bot): replayed with its tracer and sound.</summary>
        public static void RecordShot(PlayerAvatar a, int weapon, Vector3[] ends)
        {
            if (Instance == null || a == null || !a.IsSpawned) return;
            Instance.shots.Add(new Shot { t = Time.time, id = a.NetworkObjectId, weapon = weapon, ends = ends });
        }

        void Update()
        {
            // a new round started and you are playing again: the old death is gone
            var me = Local;
            if (showing != null && Playing && RoundRunning) Stop(); // a highlight never runs into live play
            if (me != null && me.alive.Value && deathTime > 0f && RoundRunning && Time.time - deathTime > 1f) { deathTime = -1f; if (showing == null) Stop(); }
            bool aliveNow = me != null && me.alive.Value;
            bool pressed = Playing ? Input.GetKeyDown(Key) || Input.GetKeyDown(AliveKey) : Input.GetKeyDown(aliveNow ? AliveKey : Key);
            if (!GameUI.InputBlocked && pressed)
            {
                if (Playing) Stop();
                else if (CanPlay) Play();
            }
            if (Playing) Advance(Time.deltaTime);
            // deathmatch modes: hold the respawn while the replay is on screen (the host caps the wait)
            if (me != null && me.IsSpawned && me.IsOwner && me.holdRespawn.Value != Playing) me.holdRespawn.Value = Playing;
        }

        void LateUpdate()
        {
            if (Time.time >= nextSample)
            {
                nextSample = Time.time + SampleEvery;
                Sample();
            }
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < pending[i].at) continue;
                Capture(pending[i]);
                pending.RemoveAt(i);
            }
            // drop old footage, but never the part before a death that can still be watched
            float cutoff = Time.time - Keep;
            if (deathTime > 0f) cutoff = Mathf.Min(cutoff, deathTime - Before - 0.5f);
            int drop = 0;
            while (drop < frames.Count - 1 && frames[drop].t < cutoff) drop++;
            if (drop > 0)
            {
                // frames in the clip being played must stay untouched; otherwise they are reused by Sample
                if (!Playing) for (int i = 0; i < drop; i++) freeFrames.Push(frames[i]);
                frames.RemoveRange(0, drop);
            }
            int dropS = 0;
            while (dropS < shots.Count && shots[dropS].t < cutoff) dropS++;
            if (dropS > 0) shots.RemoveRange(0, dropS);
        }

        void Sample()
        {
            var f = freeFrames.Count > 0 ? freeFrames.Pop() : new Frame();
            f.t = Time.time;
            f.snaps.Clear();
            foreach (var a in PlayerAvatar.All)
            {
                if (a == null || !a.IsSpawned || a.visuals == null) continue;
                bool knocked = a.Knocked;
                HookNet h = a.IsOwner ? a.hooks.ToNet() : a.hookNet.Value;
                f.snaps.Add(new Snap
                {
                    id = a.NetworkObjectId,
                    team = a.team.Value,
                    weapon = a.visuals.WorldWeaponId,
                    alive = a.alive.Value,
                    pos = a.visuals.ModelPosition,
                    rot = a.visuals.ModelRotation,
                    eye = knocked ? a.visuals.HeadCamPosition : a.EyePosition,
                    look = knocked ? a.visuals.ModelRotation : a.transform.rotation * Quaternion.Euler(a.Pitch, 0f, 0f),
                    pitch = a.Pitch,
                    crouch = a.CrouchAmount,
                    lean = a.LeanAmount,
                    hook = h.state,
                    hookPoint = h.point,
                });
            }
            frames.Add(f);
        }

        // ======================= play of the match =======================

        /// <summary>The host says this kill is the fastest so far (of the side and/or the match): keep the footage once
        /// the second after it has been recorded too.</summary>
        public void OnHighlightKill(ulong killerId, string killerName, int speed, int weapon, bool side, bool match)
        {
            pending.Add(new PendingHighlight
            {
                at = Time.time + After + 0.15f, killT = Time.time, killer = killerId, name = killerName,
                speed = speed, weapon = weapon, side = side, match = match,
            });
        }

        void Capture(PendingHighlight p)
        {
            var h = new Highlight { pov = p.killer, killer = p.name, speed = p.speed, weapon = p.weapon, killT = p.killT };
            float from = p.killT - HighlightBefore - SampleEvery, to = p.killT + After + SampleEvery;
            foreach (var f in frames)
            {
                if (f.t < from || f.t > to) continue;
                var c = new Frame { t = f.t };
                c.snaps.AddRange(f.snaps); // Snap is a struct: a real copy, safe from the recycled frames
                h.frames.Add(c);
            }
            foreach (var s in shots) if (s.t >= from && s.t <= to) h.shots.Add(s);
            if (h.frames.Count < 2) return;
            if (p.side) sideBest = h;
            if (p.match) matchBest = h;
        }

        /// <summary>Plays the fastest kill of the side (side swap) or of the match (end) for this player. False if this
        /// machine has no footage of it (joined later).</summary>
        public bool PlayHighlight(bool match)
        {
            var h = match ? matchBest : sideBest;
            if (h == null || h.frames.Count < 2) return false;
            Stop();
            showing = h;
            HighlightIsMatch = match;
            if (!match) sideBest = null; // the next side starts its own race
            clip = h.frames;
            clipShots = h.shots;
            clipStart = h.frames[0].t;
            clipEnd = Mathf.Min(h.frames[h.frames.Count - 1].t, h.killT + After);
            povId = h.pov;
            povName = h.killer;
            PovIsKiller = true;
            playT = clipStart;
            frameIdx = 0;
            shotIdx = 0;
            Playing = true;
            SetRealHidden(true);
            Advance(0f);
            if (AutoTest.Requested) Debug.Log("[GrappleStrike] highlight playing: " + (match ? "match" : "side") + " killer=" + h.killer + " " + h.speed + " u/s phase=" + (GameState.Instance != null ? GameState.Instance.CurrentPhase.ToString() : "?"));
            return true;
        }

        // ======================= playback =======================

        public void Play()
        {
            if (showing != null) return; // the highlight has the screen
            if (deathTime < 0f) return;
            povId = deathPovId;
            povName = deathPovName;
            PovIsKiller = deathPovIsKiller;
            clipEnd = Mathf.Min(deathTime + After, Time.time);
            // the next round stops the replay: when the time left before it is short (round end + freeze time), the clip
            // starts later, so the moment of the death is always shown
            clipStart = Mathf.Max(deathTime - Before, clipEnd - (TimeBeforeNextRound() - 0.3f));
            clip = new List<Frame>();
            foreach (var f in frames) if (f.t >= clipStart - SampleEvery && f.t <= clipEnd + SampleEvery) clip.Add(f);
            if (clip.Count < 2) return;
            clipStart = Mathf.Max(clipStart, clip[0].t);
            clipShots = new List<Shot>();
            foreach (var s in shots) if (s.t >= clipStart && s.t <= clipEnd) clipShots.Add(s);
            playT = clipStart;
            frameIdx = 0;
            shotIdx = 0;
            Playing = true;
            SetRealHidden(true);
            Advance(0f);
        }

        /// <summary>Seconds until the next round starts (infinite while the round is still being played).</summary>
        static float TimeBeforeNextRound()
        {
            var gs = GameState.Instance;
            if (gs == null) return float.MaxValue;
            if (gs.CurrentPhase == MatchPhase.Freeze) return gs.TimeLeft;
            if (gs.CurrentPhase == MatchPhase.RoundEnd) return gs.TimeLeft + GameState.FreezeTime;
            return float.MaxValue;
        }

        public void Stop()
        {
            if (!Playing && ghosts.Count == 0) { showing = null; return; }
            Playing = false;
            showing = null;
            foreach (var g in ghosts.Values) if (g.go != null) Destroy(g.go);
            ghosts.Clear();
            SetRealHidden(false);
        }

        static void SetRealHidden(bool h)
        {
            foreach (var a in PlayerAvatar.All) if (a != null && a.visuals != null) a.visuals.SetReplayHidden(h);
        }

        void Advance(float dt)
        {
            playT += dt;
            if (playT >= clipEnd) { Stop(); return; }
            while (frameIdx < clip.Count - 2 && clip[frameIdx + 1].t <= playT) frameIdx++;
            Frame a = clip[frameIdx], b = clip[Mathf.Min(frameIdx + 1, clip.Count - 1)];
            float k = b.t > a.t ? Mathf.Clamp01((playT - a.t) / (b.t - a.t)) : 0f;

            var seen = new HashSet<ulong>();
            foreach (var sa in a.snaps)
            {
                Snap s = sa;
                foreach (var sb in b.snaps)
                {
                    if (sb.id != sa.id) continue;
                    if (sb.alive == sa.alive && (sb.pos - sa.pos).sqrMagnitude < 100f) s = Lerp(sa, sb, k); // no blending across a respawn
                    break;
                }
                seen.Add(s.id);
                Pose(s, dt);
            }
            foreach (var kv in ghosts) if (!seen.Contains(kv.Key) && kv.Value.go.activeSelf) kv.Value.go.SetActive(false);

            while (shotIdx < clipShots.Count && clipShots[shotIdx].t <= playT)
            {
                FireShot(clipShots[shotIdx]);
                shotIdx++;
            }
        }

        static Snap Lerp(Snap a, Snap b, float k)
        {
            a.pos = Vector3.Lerp(a.pos, b.pos, k);
            a.eye = Vector3.Lerp(a.eye, b.eye, k);
            a.rot = Quaternion.Slerp(a.rot, b.rot, k);
            a.look = Quaternion.Slerp(a.look, b.look, k);
            a.pitch = Mathf.Lerp(a.pitch, b.pitch, k);
            a.crouch = Mathf.Lerp(a.crouch, b.crouch, k);
            a.lean = Mathf.Lerp(a.lean, b.lean, k);
            if (a.hook == b.hook) a.hookPoint = Vector3.Lerp(a.hookPoint, b.hookPoint, k);
            return a;
        }

        void Pose(Snap s, float dt)
        {
            bool pov = s.id == povId;
            if (pov) { camPos = s.eye; camRot = s.look; }
            if (!ghosts.TryGetValue(s.id, out var g) || g.go == null)
            {
                g = MakeGhost(s.team, pov, NumberOf(s.id));
                ghosts[s.id] = g;
            }
            if (g.go.activeSelf != s.alive) g.go.SetActive(s.alive);
            if (!s.alive) return;
            if (g.weapon != s.weapon && s.weapon >= 0)
            {
                g.weapon = s.weapon;
                g.vis.SetWorldWeapon(s.weapon);
                StripColliders(g.go);
                if (pov) ShowOnlyWeapon(g.vis);
            }
            g.go.transform.SetPositionAndRotation(s.pos, s.rot);
            g.vis.puppetPitch = s.pitch;
            g.vis.puppetCrouch = s.crouch;
            g.vis.puppetLean = s.lean;
            g.vis.Animate(Mathf.Max(dt, 1e-4f));

            bool rope = s.hook == (byte)GrappleHooks.State.Attached || s.hook == (byte)GrappleHooks.State.Flying;
            Rope(g.ropeL, rope, g.vis.hookOriginL, s.hookPoint);
            Rope(g.ropeR, rope, g.vis.hookOriginR, s.hookPoint);
        }

        static void Rope(LineRenderer l, bool on, Transform from, Vector3 to)
        {
            if (l == null) return;
            l.enabled = on && from != null;
            if (!l.enabled) return;
            l.SetPosition(0, from.position);
            l.SetPosition(1, to);
        }

        /// <summary>The uniform number of a player still in the match (0 when gone).</summary>
        static int NumberOf(ulong id)
        {
            foreach (var a in PlayerAvatar.All)
                if (a != null && a.IsSpawned && a.NetworkObjectId == id) return Uniforms.NumberFor(a.DisplayName);
            return 0;
        }

        Ghost MakeGhost(int team, bool pov, int number)
        {
            var g = new Ghost { pov = pov };
            g.go = new GameObject(pov ? "ReplayGhost (pov)" : "ReplayGhost");
            g.vis = g.go.AddComponent<AvatarVisuals>();
            g.vis.BuildPuppet(team, number);
            StripColliders(g.go);
            if (pov) g.vis.SetFirstPerson(true); // seen from its own eyes: body only casts shadows
            g.ropeL = MakeRope(g.go.transform);
            g.ropeR = MakeRope(g.go.transform);
            return g;
        }

        static LineRenderer MakeRope(Transform parent)
        {
            var go = new GameObject("rope");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = MatCache.Line();
            l.positionCount = 2;
            l.startWidth = 0.025f;
            l.endWidth = 0.035f;
            l.startColor = l.endColor = new Color(0.15f, 0.15f, 0.17f);
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.useWorldSpace = true;
            l.enabled = false;
            return l;
        }

        /// <summary>From the killer's eyes the body is hidden, but the weapon in the hands is still drawn.</summary>
        static void ShowOnlyWeapon(AvatarVisuals v)
        {
            v.SetFirstPerson(true);
            if (v.WeaponObject == null) return;
            foreach (var r in v.WeaponObject.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        void FireShot(Shot s)
        {
            if (!ghosts.TryGetValue(s.id, out var g) || g.go == null || !g.go.activeSelf) return;
            var d = WeaponDB.Get(s.weapon);
            Transform muzzle = g.vis.WorldMuzzle;
            Vector3 start = muzzle != null ? muzzle.position : g.go.transform.position + g.go.transform.up * 1.5f;
            g.vis.FireKick();
            Effects.MuzzleFlash(muzzle, Layers.Default, d.FlashScale(1.4f), !d.silenced);
            if (g.pov) AudioPool.Play2D(d.ShotSound, 0.85f, 0.04f);
            else AudioPool.Play3D(d.ShotSound, start, 1f, 0.04f, d.ShotRange);
            if (s.ends != null) foreach (var e in s.ends) Effects.Tracer(start, e);
        }

        /// <summary>The camera during the replay: the eyes of the player it follows.</summary>
        public void DriveCamera(CameraRig rig)
        {
            rig.transform.SetPositionAndRotation(camPos, camRot);
            rig.cam.fieldOfView = GameSettings.VerticalFov();
        }
    }
}

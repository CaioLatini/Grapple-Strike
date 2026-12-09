using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GrappleStrike
{
    /// <summary>
    /// Host-side AI that produces an <see cref="InputFrame"/> for a bot avatar every frame, so bots use exactly the
    /// same movement, hook and weapon code as humans (bhop, air strafe, grapple, recoil, spread).
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        public static readonly List<BotBrain> All = new List<BotBrain>();

        PlayerAvatar av;
        BotSkill skill;
        BotProfile prof;
        NavMeshPath path;
        Vector3[] corners;
        int cornerIdx;
        bool hasGoal;
        float repathAt;

        PlayerAvatar target;
        float reactionReady, lastSeenTime = -99f, headRerollAt;
        Vector3 lastKnown;
        bool aimHead, standStill, crouchSpray;
        float aimErr = 99f;
        int burstLeft, lastShots;
        float pauseUntil, strafeSign = 1f, strafeSwitchAt, zoomCooldown;

        bool hooking;
        float nextHookAt, hookFireAt, hookReleaseAt;
        Vector3 hookAimPoint;

        float bhopSideSwitch;
        float bhopSide = 1f;
        float stuckTime;
        float noiseSeed;
        float reloadCooldown;
        Vector3 lastPos;

        // stats (AutoTest / debugging)
        [System.NonSerialized] public float distanceTraveled, maxSpeedU;
        [System.NonSerialized] public int hooksUsed, engagements;
        [System.NonSerialized] public string hookDebug = "";
        int hkTries, hkNoCharge, hkNoPath, hkNoHit, hkLowFar, hkNoNav;

        public BotSkill Skill => skill;

        // The bot reasons in its own frame: upright everywhere, turned upside down on n1 of Lapso Temporal so that its
        // faces look like floors. Positions and directions are converted in and out; line-of-sight rays stay in the world.
        Matrix4x4 F = Matrix4x4.identity, Fi = Matrix4x4.identity;
        Vector3 P(Vector3 world) => F.MultiplyPoint3x4(world);
        Vector3 D(Vector3 world) => F.MultiplyVector(world);
        Vector3 W(Vector3 bot) => Fi.MultiplyPoint3x4(bot);
        Vector3 WD(Vector3 bot) => Fi.MultiplyVector(bot);
        Vector3 Me => P(transform.position);
        float MyYaw => av.YawIn(F);
        static bool OnLapso => LapsoTemporalMap.Instance != null;

        public void Init(PlayerAvatar a, BotSkill s)
        {
            av = a;
            skill = s;
            prof = BotProfile.Get(s);
            path = new NavMeshPath();
            noiseSeed = Random.value * 100f;
            lastPos = transform.position;
            if (!All.Contains(this)) All.Add(this);
            OnRoundStart();
        }

        void OnDestroy() => All.Remove(this);

        public void OnRoundStart()
        {
            F = BotNav.FrameFor(transform.up);
            Fi = F.inverse;
            target = null;
            corners = null;
            hasGoal = false;
            repathAt = 0f;
            hooking = false;
            burstLeft = 0;
            pauseUntil = 0f;
            lastSeenTime = -99f;
            nextHookAt = Time.time + Random.Range(prof.hookMin, prof.hookMax) * 0.5f;
        }

        public void OnDamaged(Vector3 from)
        {
            if (target != null) return;
            lastKnown = P(from);
            lastSeenTime = Time.time;
            hasGoal = false;
        }

        public void PickLoadout(out int primary, out int secondary, out int melee)
        {
            melee = WeaponDB.Katana;
            secondary = Random.value < 0.75f ? WeaponDB.P9 : WeaponDB.Magnum;
            float r = Random.value;
            switch (skill)
            {
                case BotSkill.Pacifico:
                    int[] any = { WeaponDB.AR7, WeaponDB.P67, WeaponDB.M60, WeaponDB.Shotgun, WeaponDB.Sniper };
                    primary = any[Random.Range(0, any.Length)];
                    break;
                default:
                    primary = r < 0.35f ? WeaponDB.AR7 : r < 0.65f ? WeaponDB.P67 : r < 0.8f ? WeaponDB.M60 : WeaponDB.Shotgun;
                    break;
            }
        }

        // ======================= main =======================

        public InputFrame Think(float dt, bool frozen)
        {
            var f = new InputFrame();
            Vector3 pos = transform.position;
            float moved = new Vector2(pos.x - lastPos.x, pos.z - lastPos.z).magnitude;
            if (moved < 5f) distanceTraveled += moved;
            lastPos = pos;
            maxSpeedU = Mathf.Max(maxSpeedU, av.move.HorizontalSpeed / SourceMovement.U);
            if (frozen) return f;
            if (!BotNav.Ready) BotNav.EnsureBuilt();

            Perceive();
            bool visible = target != null && Time.time - lastSeenTime < 0.05f;
            bool engaging = prof.shoots && visible && Time.time >= reactionReady;

            // ---------- where to look
            Vector3 look;
            bool bhopSteer = false;
            if (hooking && Time.time < hookReleaseAt) look = hookAimPoint;
            else if (target != null && Time.time - lastSeenTime < 0.6f) look = AimPoint(target);
            else
            {
                look = LookAhead();
                bhopSteer = !av.move.grounded && ShouldBhop();
            }

            if (bhopSteer) BhopSteer(ref f, dt);
            else ApplyAim(ref f, look, dt, engaging);

            // ---------- movement
            if (!bhopSteer)
            {
                Vector3 dir = engaging ? CombatMove(ref f) : Navigate(ref f);
                if (hooking) dir = Vector3.zero;
                float yawNow = MyYaw + f.yawDelta;
                Vector3 fwd = Quaternion.Euler(0f, yawNow, 0f) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0f, yawNow, 0f) * Vector3.right;
                f.move = new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd));
                if (!engaging && dir.sqrMagnitude > 0.1f && ShouldBhop()) f.jump = true;
                if (dir.sqrMagnitude > 0.1f) ObstacleJump(ref f, dir);
                Stuck(ref f, dir, dt);
            }
            else Navigate(ref f); // keep advancing along the path while airborne

            if (engaging) Fire(ref f);
            MobilityHook(ref f, engaging, visible);

            reloadCooldown -= dt;
            var w = av.weapons;
            if (!visible && reloadCooldown <= 0f && w.Current.kind != WeaponKind.Knife && w.Mag < w.Current.mag * 0.35f && w.Reserve > 0)
            {
                f.reload = true;
                reloadCooldown = 3f;
            }
            return f;
        }

        // ======================= perception =======================

        void Perceive()
        {
            PlayerAvatar best = null;
            float bestD = float.MaxValue;
            Vector3 eye = av.EyePosition;
            Vector3 fwd = av.LookRotation * Vector3.forward;
            foreach (var a in PlayerAvatar.All)
            {
                if (a == null || a == av || !a.IsSpawned || !a.alive.Value || a.team.Value == av.team.Value) continue;
                Vector3 to = a.transform.position + Vector3.up * 1.1f - eye;
                float d = to.magnitude;
                if (d > prof.sightRange) continue;
                bool inFov = Vector3.Angle(fwd, to) <= prof.fov * 0.5f || d < 5f || a == target;
                if (!inFov || !LineOfSight(a)) continue;
                if (d < bestD) { bestD = d; best = a; }
            }
            if (best != null)
            {
                if (best != target)
                {
                    target = best;
                    reactionReady = Time.time + Random.Range(prof.reactionMin, prof.reactionMax);
                    aimHead = Random.value < prof.headChance;
                    standStill = prof.counterStrafe || Random.value < 0.35f;
                    crouchSpray = false;
                    burstLeft = Random.Range(prof.burstMin, prof.burstMax + 1);
                    engagements++;
                }
                lastSeenTime = Time.time;
                lastKnown = P(best.transform.position);
                if (Time.time > headRerollAt) { headRerollAt = Time.time + 1.5f; aimHead = Random.value < prof.headChance; }
            }
            else if (target != null && (!target.alive.Value || Time.time - lastSeenTime > 1.5f)) target = null;
        }

        bool LineOfSight(PlayerAvatar a)
        {
            Vector3 eye = av.EyePosition;
            return Clear(eye, a.EyePosition) || Clear(eye, a.transform.position + Vector3.up * 1.0f);
        }

        static bool Clear(Vector3 eye, Vector3 p)
        {
            Vector3 d = p - eye;
            return !Physics.Raycast(eye, d.normalized, d.magnitude - 0.2f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        PlayerAvatar NearestEnemy()
        {
            PlayerAvatar best = null;
            float bd = float.MaxValue;
            foreach (var a in PlayerAvatar.All)
            {
                if (a == null || a == av || !a.alive.Value || a.team.Value == av.team.Value) continue;
                float d = Vector3.Distance(a.transform.position, transform.position);
                if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        // ======================= aim =======================

        Vector3 AimPoint(PlayerAvatar t)
        {
            Vector3 p = aimHead ? t.EyePosition + t.transform.up * 0.06f : Vector3.Lerp(t.move.Center, t.EyePosition, 0.35f);
            return P(p);
        }

        Vector3 LookAhead()
        {
            if (corners != null && cornerIdx < corners.Length)
            {
                Vector3 c = corners[cornerIdx];
                Vector3 me = Me;
                if (new Vector2(c.x - me.x, c.z - me.z).sqrMagnitude > 1f) return c + Vector3.up * 1.5f;
            }
            if (target != null || Time.time - lastSeenTime < 4f) return lastKnown + Vector3.up * 1.4f;
            return Me + D(av.transform.forward) * 10f + Vector3.up * 1.6f;
        }

        void ApplyAim(ref InputFrame f, Vector3 point, float dt, bool engaging)
        {
            Vector3 eye = P(av.EyePosition);
            Vector3 d = point - eye;
            float yawT = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitchT = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;

            // slow, human-like aim error (bigger against moving targets for weaker bots)
            float err = prof.aimError;
            if (target != null) err *= 1f + EstimatedTargetSpeed() / 7f;
            float tn = Time.time * 0.9f + noiseSeed;
            yawT += (Mathf.PerlinNoise(tn, 0.3f) - 0.5f) * 2f * err;
            pitchT += (Mathf.PerlinNoise(0.7f, tn) - 0.5f) * 2f * err;

            Vector2 punch = av.weapons.aimPunch;
            float yawCmd = yawT, pitchCmd = pitchT;
            if (engaging)
            {
                yawCmd -= punch.x * prof.recoilComp;
                pitchCmd += punch.y * prof.recoilComp;
            }
            float speed = prof.turnSpeed * (engaging || target != null ? 1f : 0.55f);
            float maxStep = speed * dt;
            float dy = Mathf.DeltaAngle(MyYaw, yawCmd);
            float dp = pitchCmd - av.PitchLocal;
            float k = Mathf.Min(1f, dt * 10f);
            f.yawDelta = Mathf.Clamp(dy * k + Mathf.Sign(dy) * Mathf.Min(Mathf.Abs(dy), maxStep * 0.15f), -maxStep, maxStep);
            f.pitchDelta = Mathf.Clamp(dp * k, -maxStep, maxStep);

            // where the bullet would go vs where the bot believes the target is
            float by = MyYaw + f.yawDelta + punch.x;
            float bp = av.PitchLocal + f.pitchDelta - punch.y;
            aimErr = Mathf.Sqrt(Mathf.Pow(Mathf.DeltaAngle(by, yawT), 2f) + Mathf.Pow(bp - pitchT, 2f));
        }

        float EstimatedTargetSpeed()
        {
            if (target == null) return 0f;
            return target.IsOwner ? target.move.HorizontalSpeed : 4f;
        }

        // ======================= combat =======================

        float IdealRange(WeaponProfile d)
        {
            switch (d.kind)
            {
                case WeaponKind.Shotgun: return 6f;
                case WeaponKind.Sniper: return 35f;
                case WeaponKind.Knife: return 1.2f;
                case WeaponKind.Pistol: return 12f;
                case WeaponKind.SMG: return 10f;
                default: return 18f;
            }
        }

        Vector3 CombatMove(ref InputFrame f)
        {
            Vector3 pos = Me;
            Vector3 toT = P(target.transform.position) - pos;
            toT.y = 0f;
            float dist = toT.magnitude;
            toT = dist > 0.01f ? toT / dist : D(transform.forward);
            Vector3 side = Vector3.Cross(Vector3.up, toT);

            if (Time.time > strafeSwitchAt)
            {
                strafeSign = -strafeSign;
                strafeSwitchAt = Time.time + Random.Range(0.4f, 1.1f);
            }
            if (Physics.Raycast(W(pos + Vector3.up * 0.8f), WD(side * strafeSign), 1.2f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                strafeSign = -strafeSign;

            var w = av.weapons;
            float ideal = IdealRange(w.Current);
            Vector3 m = side * strafeSign;
            if (dist > ideal * 1.6f) m += toT * 0.9f;
            else if (dist < ideal * 0.5f) m -= toT * 0.6f;

            bool readyToShoot = w.CanFireNow && Time.time >= pauseUntil && aimErr < prof.fireThreshold * 1.8f;
            if (standStill && readyToShoot)
            {
                Vector3 v = D(av.move.velocity);
                v.y = 0f;
                // counter-strafe: tap the opposite direction to stop instantly (CS style), then stand still
                m = v.magnitude > 1.2f ? -v.normalized : Vector3.zero;
                if (crouchSpray && dist > 10f) f.crouch = true;
            }
            if (w.Current.kind == WeaponKind.Knife) m = toT;
            if (LethalFalls && m.sqrMagnitude > 0.01f && !SafeAhead(m.normalized, 1.6f))
            {
                strafeSign = -strafeSign;
                m = side * strafeSign;
                if (!SafeAhead(m, 1.6f)) m = Vector3.zero;
            }
            return m.sqrMagnitude > 0.01f ? m.normalized : Vector3.zero;
        }

        void Fire(ref InputFrame f)
        {
            var w = av.weapons;
            var d = w.Current;
            float dist = Vector3.Distance(target.transform.position, transform.position);

            if (w.shotsFired != lastShots)
            {
                burstLeft -= w.shotsFired - lastShots;
                lastShots = w.shotsFired;
                if (burstLeft <= 0)
                {
                    pauseUntil = Time.time + Random.Range(prof.pauseMin, prof.pauseMax);
                    burstLeft = Random.Range(prof.burstMin, prof.burstMax + 1);
                }
            }

            if (d.kind == WeaponKind.Knife) { if (dist < d.knifeRange - 0.2f) f.fire = true; return; }
            if (w.Mag == 0) { if (w.Reserve == 0) f.slot = 2; return; }
            if (d.kind == WeaponKind.Shotgun && dist > 22f) return;

            if (d.sight == SightType.Iron || d.sight == SightType.RedDot)
                f.alt = dist > 25f;
            if (d.kind == WeaponKind.Sniper)
            {
                zoomCooldown -= Time.deltaTime;
                if (w.Zoom == 0)
                {
                    if (zoomCooldown <= 0f && dist > 8f) { f.altPressed = true; zoomCooldown = 0.6f; }
                    if (dist > 8f) return;
                }
            }

            if (Time.time < pauseUntil) return;
            if (prof.counterStrafe && av.move.grounded && av.move.HorizontalSpeed > 1.6f) return;
            float threshold = prof.fireThreshold * (dist < 8f ? 2.2f : 1f);
            if (aimErr > threshold) return;
            f.fire = true;
            f.firePressed = w.CanFireNow;
        }

        // ======================= fall safety =======================

        static float KillY => MapRuntime.Instance != null ? MapRuntime.Instance.killY : -1000f;
        static bool LethalFalls => true; // no map has invisible walls: leaving the ground anywhere can end below the kill height

        /// <summary>Is there solid ground under this point (bot space) that is above the kill height?</summary>
        bool GroundBelow(Vector3 p)
        {
            if (!LethalFalls) return true;
            if (OnLapso) return Physics.Raycast(W(p + Vector3.up * 1.5f), WD(Vector3.down), 6f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            float depth = Mathf.Max(4f, p.y - KillY + 2f);
            return Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, depth, Layers.WorldMask, QueryTriggerInteraction.Ignore) && h.point.y > KillY + 1.5f;
        }

        bool SafeAhead(Vector3 dir, float dist) => GroundBelow(Me + dir * dist);

        // ======================= navigation =======================

        bool ShouldBhop()
        {
            if (OnLapso || corners == null || cornerIdx >= corners.Length || hooking) return false; // no bhop off a floating island
            Vector3 c = corners[cornerIdx];
            Vector3 to = c - Me;
            to.y = 0f;
            if (to.magnitude < 6f) return false;
            Vector3 v = D(av.move.velocity);
            v.y = 0f;
            Vector3 dir = v.magnitude > 1f ? v.normalized : to.normalized;
            if (LethalFalls && (!SafeAhead(dir, 3f) || !SafeAhead(dir, 7f) || !SafeAhead(dir, 11f))) return false;
            return v.magnitude < 1f || Vector3.Angle(v, to) < 35f;
        }

        void BhopSteer(ref InputFrame f, float dt)
        {
            Vector3 c = corners[cornerIdx];
            Vector3 to = c - Me;
            Vector3 v = D(av.move.velocity);
            v.y = 0f;
            float spd = v.magnitude;
            float desiredHeading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float velHeading = spd > 0.5f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : desiredHeading;
            f.jump = true;
            if (spd / SourceMovement.U > prof.bhopSpeedCap)
            {
                f.yawDelta = Mathf.DeltaAngle(MyYaw, desiredHeading) * Mathf.Min(1f, dt * 10f);
                f.move = new Vector2(0f, 1f);
                return;
            }
            float delta = Mathf.DeltaAngle(velHeading, desiredHeading);
            if (Mathf.Abs(delta) > 4f) bhopSide = Mathf.Sign(delta);
            else if (Time.time > bhopSideSwitch) { bhopSide = -bhopSide; bhopSideSwitch = Time.time + 0.45f; }
            // Source-optimal wish angle (same math a human air-strafer uses)
            float aMax = av.move.airAccelerate * av.move.maxSpeed / 128f;
            float th = Mathf.Acos(Mathf.Clamp((av.move.airCap - aMax) / Mathf.Max(spd, 0.1f), -1f, 1f)) * Mathf.Rad2Deg;
            float yawWanted = bhopSide > 0f ? velHeading + th - 90f : velHeading - th + 90f;
            f.yawDelta = Mathf.DeltaAngle(MyYaw, yawWanted);
            f.move = new Vector2(bhopSide, 0f);
            f.pitchDelta = (0f - av.PitchLocal) * Mathf.Min(1f, dt * 5f);
        }

        Vector3 Navigate(ref InputFrame f)
        {
            Vector3 pos = Me;
            bool arrived = hasGoal && corners != null && cornerIdx >= corners.Length;
            if (!hasGoal || arrived || Time.time > repathAt) PickGoal(pos);
            if (corners == null || cornerIdx >= corners.Length) return Vector3.zero;

            Vector3 next = corners[cornerIdx];
            Vector3 to = next - pos;
            to.y = 0f;
            if (to.magnitude < 0.9f)
            {
                cornerIdx++;
                if (cornerIdx >= corners.Length) return Vector3.zero;
                next = corners[cornerIdx];
                to = next - pos;
                to.y = 0f;
            }
            return to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero;
        }

        /// <summary>Conquest: the nearest zone my team does not hold (or, holding all, one of ours to guard).</summary>
        bool ZoneGoal(Vector3 pos, out Vector3 goal)
        {
            goal = pos;
            var gs = GameState.Instance;
            var z = gs.zones.Value;
            int team = av.team.Value;
            ConquestZone best = null;
            float bestD = float.MaxValue;
            var mine = new System.Collections.Generic.List<ConquestZone>();
            for (int i = 0; i < z.count; i++)
            {
                if (!ConquestZone.IsActive(i)) continue;
                var zone = ConquestZone.Get(i);
                if (zone == null) continue;
                if (z.Owner(i) == team && Mathf.Abs(z.Capture(i)) >= 100) { mine.Add(zone); continue; }
                float d = Vector3.Distance(pos, zone.transform.position) * Random.Range(0.8f, 1.25f);
                if (d < bestD) { bestD = d; best = zone; }
            }
            if (best == null && mine.Count > 0) best = mine[Random.Range(0, mine.Count)];
            if (best == null) return false;
            Vector2 r = Random.insideUnitCircle * best.radius * 0.55f;
            goal = best.transform.position + best.transform.right * r.x + best.transform.forward * r.y;
            return BotNav.Sample(goal, out goal, 4f);
        }

        void PickGoal(Vector3 pos)
        {
            Vector3 goal = pos;
            bool ok = false;
            var gsm = GameState.Instance;
            if (gsm != null && gsm.Mode == GameMode.Conquista && prof.shoots && Time.time - lastSeenTime > 2.5f && ZoneGoal(pos, out goal)) ok = true;
            else if (prof.shoots)
            {
                if (Time.time - lastSeenTime < 8f) { goal = lastKnown; ok = true; }
                else
                {
                    var e = NearestEnemy();
                    if (e != null)
                    {
                        Vector2 r = Random.insideUnitCircle * 6f;
                        goal = P(e.transform.position) + new Vector3(r.x, 0f, r.y);
                        ok = true;
                    }
                }
            }
            else
            {
                var e = NearestEnemy();
                if (e != null && Random.value < 0.35f)
                {
                    Vector2 r = Random.insideUnitCircle * 10f;
                    goal = P(e.transform.position) + new Vector3(r.x, 0f, r.y);
                    ok = true;
                }
                else ok = BotNav.RandomReachable(pos, 40f, path, out goal);
            }

            if (ok && BotNav.Path(pos, goal, path, prof.shoots))
            {
                corners = path.corners;
                cornerIdx = corners.Length > 1 ? 1 : 0;
                hasGoal = true;
            }
            else if (BotNav.RandomReachable(pos, 25f, path, out var g2) && BotNav.Path(pos, g2, path))
            {
                corners = path.corners;
                cornerIdx = corners.Length > 1 ? 1 : 0;
                hasGoal = true;
            }
            else
            {
                corners = null;
                hasGoal = false;
            }
            repathAt = Time.time + (prof.shoots ? Random.Range(1.0f, 1.6f) : Random.Range(3f, 5f));
        }

        void ObstacleJump(ref InputFrame f, Vector3 dir)
        {
            if (!av.move.grounded) return;
            Vector3 p = Me;
            if (Physics.Raycast(W(p + Vector3.up * 0.55f), WD(dir), 0.9f, Layers.GroundMask, QueryTriggerInteraction.Ignore) &&
                !Physics.Raycast(W(p + Vector3.up * 1.5f), WD(dir), 1.2f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
            {
                f.jump = true;
                f.crouch = true; // crouch-jump clears higher ledges
            }
        }

        void Stuck(ref InputFrame f, Vector3 dir, float dt)
        {
            if (dir.sqrMagnitude < 0.1f || av.move.HorizontalSpeed > 0.8f || hooking) { stuckTime = 0f; return; }
            stuckTime += dt;
            if (stuckTime > 1.2f)
            {
                f.jump = true;
                hasGoal = false;
                strafeSign = -strafeSign;
                stuckTime = 0f;
            }
        }

        // ======================= grapple =======================

        void MobilityHook(ref InputFrame f, bool engaging, bool visible)
        {
            if (OnLapso) { hooking = false; return; } // bots stay on the level they spawned on
            if (hooking)
            {
                bool fired = Time.time >= hookFireAt;
                float toAnchor = Vector3.Distance(transform.position, hookAimPoint);
                // Let go only above safe ground (keep swinging on the rope otherwise), when arriving, or after a hard cap.
                bool release = fired && ((Time.time >= hookReleaseAt && GroundBelow(transform.position)) || toAnchor < 4f || Time.time > hookFireAt + 3.5f);
                if (fired && Time.time > hookFireAt + 0.5f && !av.hooks.Attached && av.hooks.hook.state != GrappleHooks.State.Flying) release = true; // missed
                f.hook = fired && !release;
                f.move = new Vector2(0f, 1f);
                if (release)
                {
                    hooking = false;
                    hooksUsed++;
                    hasGoal = false;
                }
                return;
            }
            if (engaging || Time.time < nextHookAt) return;
            nextHookAt = Time.time + Random.Range(prof.hookMin, prof.hookMax);
            int reserve = prof.shoots ? 2 : 1;
            hkTries++;
            hookDebug = $"tries={hkTries} noCharge={hkNoCharge} noPath={hkNoPath} noHit={hkNoHit} lowOrClose={hkLowFar} noNav={hkNoNav}";
            if (av.hooks.Charges < reserve) { hkNoCharge++; return; }
            if (corners == null) { hkNoPath++; return; }

            Vector3 travel = corners != null && cornerIdx < corners.Length ? corners[cornerIdx] - transform.position : transform.forward;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.01f) travel = transform.forward;
            travel.Normalize();
            Vector3 eye = av.EyePosition;
            Vector3 right = Vector3.Cross(Vector3.up, travel);
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = (travel + Vector3.up * Random.Range(0.2f, 0.75f) + right * Random.Range(-0.7f, 0.7f)).normalized;
                if (!Physics.Raycast(eye, dir, out var h, 70f, Layers.HookMask, QueryTriggerInteraction.Ignore)) { hkNoHit++; continue; }
                if (h.distance < 10f || h.point.y < transform.position.y + 2f) { hkLowFar++; continue; }
                // only swing toward somewhere walkable and reachable (don't fling yourself off a roof)
                if (!BotNav.Sample(h.point, out var landing, 6f)) { hkNoNav++; continue; }
                if (LethalFalls && !BotNav.Path(transform.position, landing, path)) { hkNoNav++; continue; }
                hookAimPoint = h.point;
                hooking = true;
                hookFireAt = Time.time + 0.25f;
                hookReleaseAt = hookFireAt + Random.Range(0.6f, 1.3f);
                return;
            }
        }
    }
}

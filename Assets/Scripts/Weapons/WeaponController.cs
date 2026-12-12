using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    public struct HitInfo : INetworkSerializable
    {
        public ulong target;
        public byte region;
        public float distance;
        public float mul;
        /// <summary>The bullet went through a wall or another player before this hit (wallbang icon in the kill feed).</summary>
        public bool wall;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref target);
            s.SerializeValue(ref region);
            s.SerializeValue(ref distance);
            s.SerializeValue(ref mul);
            s.SerializeValue(ref wall);
        }
    }

    public struct HitBatch : INetworkSerializable
    {
        public byte weapon;
        public HitInfo[] hits;
        public const int MaxHits = 32;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref weapon);
            int n = hits != null ? hits.Length : 0;
            s.SerializeValue(ref n);
            if (s.IsReader) { n = Mathf.Clamp(n, 0, MaxHits); hits = new HitInfo[n]; } // never trust a length from the network
            for (int i = 0; i < n; i++) hits[i].NetworkSerialize(s);
        }
    }

    public struct ShotFx : INetworkSerializable
    {
        public byte weapon;
        public Vector3[] ends;
        public Vector3[] ip;
        public Vector3[] inrm;
        public byte[] ik;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref weapon);
            int ne = ends != null ? ends.Length : 0;
            s.SerializeValue(ref ne);
            if (s.IsReader) ends = new Vector3[ne];
            for (int i = 0; i < ne; i++) s.SerializeValue(ref ends[i]);
            int ni = ip != null ? ip.Length : 0;
            s.SerializeValue(ref ni);
            if (s.IsReader) { ip = new Vector3[ni]; inrm = new Vector3[ni]; ik = new byte[ni]; }
            for (int i = 0; i < ni; i++)
            {
                s.SerializeValue(ref ip[i]);
                s.SerializeValue(ref inrm[i]);
                s.SerializeValue(ref ik[i]);
            }
        }
    }

    /// <summary>
    /// CS-style gunplay. The shooter traces locally ("favor the shooter", great for P2P), the host
    /// recomputes damage from weapon tables and applies it. Inaccuracy = base + movement + air + spray bloom;
    /// recoil is a deterministic spray pattern (aim punch), the camera shows 45% of it and the crosshair follows the rest.
    /// Works for the local human (viewmodel, 2D sounds) and for host-driven bots (world model, 3D sounds).
    /// </summary>
    public class WeaponController : NetworkBehaviour
    {
        /// <summary>Delay before you can fire after switching weapons. Switching resets the fire-rate cooldown (quick-switch).</summary>
        public static float SwitchFireDelay = 0.06f;

        public NetworkVariable<int> currentId = new NetworkVariable<int>(WeaponDB.AR7, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        struct Slot { public int id, mag, reserve; }

        readonly Slot[] slots = new Slot[3];
        int cur;
        float nextFire, deployEnd, reloadEnd, nextShell, lastShot = -10f, triggerBuffer;
        bool reloading, resumeZoom, autoReload;
        int resumeZoomLevel, zoom, shotIndex, burstLeft;
        bool burstOn, autoOn;
        float punchAtShot, accumAtShot;
        float accum;
        float ads;
        bool adsToggled;
        [System.NonSerialized] public Vector2 aimPunch;
        [System.NonSerialized] public float lastInaccuracy;
        [System.NonSerialized] public int shotsFired;
        PlayerAvatar av;

        readonly List<HitInfo> hitList = new List<HitInfo>();
        readonly List<Vector3> fxEnds = new List<Vector3>();
        readonly List<Vector3> fxPos = new List<Vector3>();
        readonly List<Vector3> fxNrm = new List<Vector3>();
        readonly List<byte> fxKind = new List<byte>();
        readonly HashSet<PlayerAvatar> rayHits = new HashSet<PlayerAvatar>();

        public WeaponProfile Current => WeaponDB.Get(slots[Mathf.Clamp(cur, 0, 2)].id);
        public int Mag => slots[Mathf.Clamp(cur, 0, 2)].mag;
        public int Reserve => slots[Mathf.Clamp(cur, 0, 2)].reserve;
        public bool Reloading => reloading;
        public int Zoom => zoom;
        public int CurrentSlot => cur;
        public float AdsAmount => ads;
        public bool CanFireNow => Time.time >= nextFire && Time.time >= deployEnd && !reloading && Mag > 0;
        public float CurrentMaxSpeed => (zoom > 0 && Current.scopedSpeedU > 0f ? Current.scopedSpeedU : Current.maxSpeedU) * SourceMovement.U * Mathf.Lerp(1f, Current.adsSpeedMul, ads);
        public float SensitivityScale => zoom > 0 ? Current.zoomFovs[zoom - 1] / GameSettings.VerticalFov() : Mathf.Lerp(1f, Current.adsFovMul, ads);
        public int SlotWeapon(int i) => slots[i].id;
        /// <summary>The weapon in hand fires in bursts (M60 with V).</summary>
        public bool BurstMode => burstOn && Current.burst > 0;
        /// <summary>P9: V switched it to automatic.</summary>
        public bool AutoMode => autoOn && Current.autoToggle;
        /// <summary>Tests: sets the fire mode directly.</summary>
        public void DebugSetBurst(bool on) { burstOn = on; burstLeft = 0; }

        bool Human => av != null && av.IsLocalHuman;
        Viewmodel VM => Human && CameraRig.Instance != null ? CameraRig.Instance.viewmodel : null;

        void Snd(string id, float vol, float pitchVar = 0.03f)
        {
            if (Human) AudioPool.Play2D(id, vol, pitchVar);
            else if (av != null) AudioPool.Play3D(id, av.EyePosition, vol, pitchVar, SoundRange.Handling);
        }

        public void OnAvatarSpawn(PlayerAvatar a)
        {
            av = a;
            currentId.OnValueChanged += OnWeaponChanged;
            av.visuals.SetWorldWeapon(currentId.Value);
        }

        public override void OnNetworkDespawn()
        {
            currentId.OnValueChanged -= OnWeaponChanged;
        }

        void OnWeaponChanged(int a, int b) => av.visuals.SetWorldWeapon(b);

        // ---------------- loadout ----------------

        public void ResetForRound()
        {
            if (!IsOwner) return;
            int p, sec, mel;
            if (av.IsBot && av.brain != null)
            {
                av.brain.PickLoadout(out p, out sec, out mel);
            }
            else
            {
                var s = PlayerSession.Local;
                p = s != null ? s.primary.Value : GameSettings.Primary;
                sec = s != null ? s.secondary.Value : GameSettings.Secondary;
                mel = s != null ? s.melee.Value : GameSettings.Melee;
            }
            if (!WeaponDB.IsValidFor(p, WeaponSlot.Primary)) p = WeaponDB.AR7;
            if (!WeaponDB.IsValidFor(sec, WeaponSlot.Secondary)) sec = WeaponDB.P9;
            if (!WeaponDB.IsValidFor(mel, WeaponSlot.Melee)) mel = WeaponDB.Katana;
            SetSlot(0, p);
            SetSlot(1, sec);
            SetSlot(2, mel);
            aimPunch = Vector2.zero;
            accum = 0f;
            zoom = 0;
            resumeZoom = false;
            if (reloading) Anim(WeaponAnim.Cancel, 0f);
            reloading = false;
            autoReload = false;
            shotIndex = 0;
            cur = -1;
            Equip(0, true);
        }

        /// <summary>Server, for a bot (host-owned): what it carries, for a player taking it over.</summary>
        public void GetSlot(int i, out int id, out int mag, out int reserve)
        {
            id = slots[i].id;
            mag = slots[i].mag;
            reserve = slots[i].reserve;
        }

        /// <summary>Owner: takes over a bot's weapons with the ammo it had, holding the slot it held.</summary>
        public void ApplyTakeover(int id0, int mag0, int res0, int id1, int mag1, int res1, int id2, int mag2, int res2, int curSlot)
        {
            if (!IsOwner) return;
            slots[0] = new Slot { id = id0, mag = mag0, reserve = res0 };
            slots[1] = new Slot { id = id1, mag = mag1, reserve = res1 };
            slots[2] = new Slot { id = id2, mag = mag2, reserve = res2 };
            for (int i = 0; i < 3; i++) if (slots[i].id < 0 || slots[i].id >= WeaponDB.All.Length) SetSlot(i, i == 0 ? WeaponDB.AR7 : i == 1 ? WeaponDB.P9 : WeaponDB.Katana);
            aimPunch = Vector2.zero;
            accum = 0f;
            zoom = 0;
            resumeZoom = false;
            if (reloading) Anim(WeaponAnim.Cancel, 0f);
            reloading = false;
            autoReload = false;
            shotIndex = 0;
            burstLeft = 0;
            cur = -1;
            Equip(Mathf.Clamp(curSlot, 0, 2), true);
        }

        void SetSlot(int i, int id)
        {
            var d = WeaponDB.Get(id);
            slots[i] = new Slot { id = id, mag = d.mag, reserve = d.reserve };
        }

        /// <summary>Tests only: swaps the guns in hand without touching the saved loadout.</summary>
        public void DebugGive(int primary, int secondary, int mag = -1, int slot = 0)
        {
            if (!IsOwner) return;
            SetSlot(0, primary);
            SetSlot(1, secondary);
            if (mag >= 0) slots[slot].mag = mag;
            cur = -1;
            Equip(slot, true);
        }

        void Equip(int slot, bool instant = false)
        {
            if (slot == cur) return;
            cur = slot;
            reloading = false;
            zoom = 0;
            resumeZoom = false;
            autoReload = false;
            shotIndex = 0;
            burstLeft = 0;
            ads = 0f;
            adsToggled = false;
            var d = Current;
            // Quick-switch: changing weapons resets the fire-rate cooldown immediately.
            deployEnd = Time.time + SwitchFireDelay;
            nextFire = deployEnd;
            currentId.Value = d.id;
            var vm = VM;
            if (vm != null) vm.Show(d, av.team.Value);
            if (!instant) Snd("deploy", 0.35f);
        }

        /// <summary>Back in the hands after getting up from a fall: the current weapon is drawn again.</summary>
        public void Redeploy()
        {
            reloading = false;
            zoom = 0;
            ads = 0f;
            adsToggled = false;
            deployEnd = Time.time + SwitchFireDelay + 0.25f;
            nextFire = deployEnd;
            var vm = VM;
            if (vm != null) vm.Show(Current, av.team.Value);
            Snd("deploy", 0.35f);
        }

        // ---------------- per-frame ----------------

        public void OwnerTick(InputFrame inp, bool frozen)
        {
            var d = Current;
            float dt = Time.deltaTime;
            float interval = 60f / Mathf.Max(1f, d.rpm);
            if (d.recoverTime > 0f)
            {
                // fixed recovery (Magnum): aim and spread are fully back exactly recoverTime after the shot
                aimPunch = Vector2.MoveTowards(aimPunch, Vector2.zero, punchAtShot / d.recoverTime * dt);
                accum = Mathf.MoveTowards(accum, 0f, Mathf.Max(accumAtShot, 0.01f) / d.recoverTime * dt);
                if (Time.time - lastShot >= d.recoverTime) shotIndex = 0;
            }
            else
            {
                if (Time.time - lastShot > Mathf.Max(interval * 1.3f, 0.1f))
                {
                    aimPunch = Vector2.MoveTowards(aimPunch * Mathf.Exp(-d.punchDecay * dt), Vector2.zero, 4f * dt);
                    if (Time.time - lastShot > Mathf.Max(interval * 2.5f, 0.3f)) shotIndex = 0;
                }
                accum = Mathf.MoveTowards(accum, 0f, d.inaccRecover * dt);
            }
            lastInaccuracy = ComputeInaccuracy(d);

            if (reloading) TickReload(d);
            if (autoReload && !reloading && Time.time >= nextFire) { autoReload = false; StartReload(); }
            if (resumeZoom && Time.time >= nextFire)
            {
                resumeZoom = false;
                if (cur == 0 && !reloading) zoom = resumeZoomLevel;
            }

            bool alive = av.alive.Value;

            // Aim down sights (alt) for weapons with iron sights / red dot.
            bool canAds = d.sight == SightType.Iron || d.sight == SightType.RedDot;
            bool adsHeld = false;
            if (canAds && alive)
            {
                if (Human && GameSettings.AdsToggle)
                {
                    if (inp.altPressed) adsToggled = !adsToggled;
                    adsHeld = adsToggled;
                }
                else adsHeld = inp.alt;
            }
            if (reloading || Time.time < deployEnd) { adsHeld = false; adsToggled = false; }
            ads = Mathf.MoveTowards(ads, adsHeld ? 1f : 0f, dt / Mathf.Max(0.01f, d.adsTime));

            if (!alive) return;

            if (inp.slot >= 1 && inp.slot <= 3) Equip(inp.slot - 1);
            if (inp.wheel > 0) Equip((cur + 2) % 3);
            else if (inp.wheel < 0) Equip((cur + 1) % 3);
            if (inp.reload) StartReload();

            d = Current;
            if (inp.fireMode && d.burst > 0)
            {
                burstOn = !burstOn;
                burstLeft = 0;
                Snd("zoom", 0.45f);
            }
            else if (inp.fireMode && d.autoToggle)
            {
                autoOn = !autoOn;
                Snd("zoom", 0.45f);
            }
            if (inp.altPressed && d.zoomFovs != null && !reloading && Time.time >= deployEnd)
            {
                zoom = (zoom + 1) % (d.zoomFovs.Length + 1);
                resumeZoom = false;
                Snd("zoom", 0.5f);
            }
            if (frozen) return;
            // knocked down: the weapon left the hands, so a buffered click, a burst in progress or a swing stop here
            if (av.Knocked) { burstLeft = 0; triggerBuffer = 0f; swingLast = 1f; return; }

            if (d.kind == WeaponKind.Knife)
            {
                TickSwing(d);
                if (inp.fire) KnifeAttack(d, false);        // left: horizontal cut
                else if (inp.alt) KnifeAttack(d, true);     // right: vertical cut (same damage and reach)
                return;
            }

            if (inp.firePressed) triggerBuffer = Time.time + 0.12f;
            bool want;
            if (burstOn && d.burst > 0)
            {
                // burst: one click fires d.burst shots at the normal rate, then a pause that lets the recoil reset
                if (burstLeft == 0 && Time.time < triggerBuffer && Time.time >= nextFire && Time.time >= deployEnd && !reloading && slots[cur].mag > 0)
                    burstLeft = d.burst;
                want = burstLeft > 0 || Time.time < triggerBuffer;
            }
            else want = d.auto || (d.autoToggle && autoOn) ? inp.fire : Time.time < triggerBuffer;
            if (want) TryShoot(d);
        }

        float ComputeInaccuracy(WeaponProfile d)
        {
            if (d.kind == WeaponKind.Knife) return 0f;
            var mv = av.move;
            float max = d.maxSpeedU * SourceMovement.U;
            float moveFrac = Mathf.InverseLerp(max * 0.34f, max, mv.HorizontalSpeed);
            float baseI = d.zoomFovs != null && zoom > 0 ? d.scopedInacc : d.standInacc;
            if (mv.grounded && mv.crouched) baseI *= 0.75f;
            float i = baseI + moveFrac * d.moveInacc + accum;
            if (!mv.grounded) i += d.airInacc * (av.hooks.Attached ? 0.5f : 1f);
            if (BurstMode) i *= d.burstInaccMul; // M60 in burst: no spread at all
            return i * Mathf.Lerp(1f, d.adsInaccMul, ads);
        }

        static Vector3 SpreadDir(float deg)
        {
            if (deg <= 0f) return Vector3.forward;
            float r = Random.value * deg * Mathf.Deg2Rad; // center-weighted like CS
            float th = Random.value * Mathf.PI * 2f;
            float tr = Mathf.Tan(r);
            return new Vector3(tr * Mathf.Cos(th), tr * Mathf.Sin(th), 1f).normalized;
        }

        // ---------------- shooting ----------------

        void TryShoot(WeaponProfile d)
        {
            if (Time.time < nextFire || Time.time < deployEnd) return;
            if (reloading)
            {
                if (d.shellReload && slots[cur].mag > 0) { reloading = false; Anim(WeaponAnim.Cancel, 0f); }
                else { burstLeft = 0; return; }
            }
            if (slots[cur].mag <= 0)
            {
                burstLeft = 0;
                Snd("dry", 0.5f);
                nextFire = Time.time + 0.25f;
                triggerBuffer = 0f;
                if (slots[cur].reserve > 0) StartReload();
                return;
            }

            triggerBuffer = 0f;
            slots[cur].mag--;
            shotsFired++;
            float rate = burstLeft > 0 && d.burstRpm > 0f ? d.burstRpm : d.rpm; // the burst fires at full rate (M60: 750)
            nextFire = Time.time + 60f / rate;
            if (burstLeft > 0 && --burstLeft == 0) nextFire = Time.time + 60f / rate + d.burstPause; // end of a burst
            lastShot = Time.time;
            Physics.SyncTransforms();

            float inacc = ComputeInaccuracy(d);
            Vector3 origin = av.EyePosition;
            Quaternion aim = av.BulletRotation;
            Quaternion center = aim * Quaternion.LookRotation(SpreadDir(inacc));

            hitList.Clear();
            fxEnds.Clear();
            fxPos.Clear();
            fxNrm.Clear();
            fxKind.Clear();
            for (int p = 0; p < d.pellets; p++)
            {
                Vector3 dir = d.pellets > 1 ? center * SpreadDir(d.pelletSpread) : center * Vector3.forward;
                TraceBullet(origin, dir, d);
            }

            // M60 burst: no recoil, every bullet of the burst goes exactly where the crosshair is
            if (!(BurstMode && d.burstNoRecoil))
            {
                aimPunch += d.Kick(shotIndex);
                shotIndex++;
                accum += d.perShotInacc;
            }
            punchAtShot = aimPunch.magnitude;
            accumAtShot = accum;

            var fx = new ShotFx
            {
                weapon = (byte)d.id,
                ends = fxEnds.ToArray(),
                ip = fxPos.ToArray(),
                inrm = fxNrm.ToArray(),
                ik = fxKind.ToArray()
            };

            if (Human)
            {
                var vm = VM;
                Transform muzzle = vm != null ? vm.Muzzle : null;
                Vector3 tracerStart = muzzle != null ? muzzle.position : origin;
                if (vm != null) vm.Fire();
                Effects.MuzzleFlash(muzzle, Layers.Viewmodel, d.FlashScale(d.kind == WeaponKind.Pistol ? 0.8f : 1.2f), !d.silenced);
                AudioPool.Play2D(d.ShotSound, 0.85f, 0.04f);
                for (int i = 0; i < fxEnds.Count; i++)
                    if (d.pellets > 1 || Random.value < 0.6f) Effects.Tracer(tracerStart, fxEnds[i]);
                for (int i = 0; i < fxPos.Count; i++) Effects.Impact(fxPos[i], fxNrm[i], fxKind[i], i < 2);
                av.visuals.FireKick();
                KillReplay.RecordShot(av, d.id, fx.ends);
            }
            else PlayShotFx(fx); // bots run on the host: the host sees them like any remote shooter

            ShotFxRpc(fx);
            if (hitList.Count > 0) DamageRpc(new HitBatch { weapon = (byte)d.id, hits = hitList.ToArray() });

            // Pump and bolt (movement + sound) are played by WeaponAnimator, timed by the fire rate.
            if (d.boltAction && zoom > 0) { resumeZoomLevel = zoom; resumeZoom = true; zoom = 0; }
            if (slots[cur].mag == 0 && slots[cur].reserve > 0) autoReload = true;
        }

        void TraceBullet(Vector3 origin, Vector3 dir, WeaponProfile d)
        {
            rayHits.Clear();
            Vector3 o = origin;
            float remaining = d.range;
            float traveled = 0f;
            float dmgMul = 1f;
            float pen = d.penetration;
            bool walled = false;
            Vector3 end = origin + dir * d.range;

            for (int iter = 0; iter < 12 && remaining > 0f; iter++)
            {
                if (!Physics.Raycast(o, dir, out RaycastHit hit, remaining, Layers.ShotMask, QueryTriggerInteraction.Collide))
                {
                    end = o + dir * remaining;
                    break;
                }
                float step = hit.distance + 0.005f;
                var hb = hit.collider.GetComponent<Hitbox>();
                if (hb != null)
                {
                    var t = hb.avatar;
                    if (t != null && t != av && t.alive.Value && !rayHits.Contains(t))
                    {
                        rayHits.Add(t);
                        hitList.Add(new HitInfo { target = t.NetworkObjectId, region = (byte)hb.region, distance = traveled + hit.distance, mul = dmgMul, wall = walled });
                        AddImpact(hit.point, -dir, 2);
                        dmgMul *= 0.75f; // bullets keep going through bodies, weaker
                        walled = true;   // whoever is behind is hit through this body: counts as a wallbang too
                    }
                    o = hit.point + dir * 0.005f;
                    remaining -= step;
                    traveled += step;
                    continue;
                }
                if (hit.collider.isTrigger)
                {
                    o = hit.point + dir * 0.005f;
                    remaining -= step;
                    traveled += step;
                    continue;
                }

                AddImpact(hit.point, hit.normal, 1);
                if (pen <= 0.01f) { end = hit.point; break; }

                // Wallbang: look for the exit face within the remaining penetration budget.
                Vector3 far = hit.point + dir * pen;
                if (Physics.Raycast(far, -dir, out RaycastHit back, pen, Layers.WorldMask, QueryTriggerInteraction.Ignore) && back.collider == hit.collider)
                {
                    float thick = pen - back.distance;
                    pen -= thick;
                    walled = true;
                    dmgMul *= Mathf.Lerp(0.75f, 0.35f, thick / Mathf.Max(0.01f, d.penetration));
                    AddImpact(back.point, back.normal, 1);
                    float adv = hit.distance + thick + 0.01f;
                    o = back.point + dir * 0.01f;
                    remaining -= adv;
                    traveled += adv;
                    end = o;
                    continue;
                }
                end = hit.point;
                break;
            }
            fxEnds.Add(end);
        }

        void AddImpact(Vector3 p, Vector3 n, byte kind)
        {
            if (fxPos.Count >= 24) return;
            fxPos.Add(p);
            fxNrm.Add(n);
            fxKind.Add(kind);
        }

        void KnifeAttack(WeaponProfile d, bool heavy)
        {
            if (Time.time < nextFire || Time.time < deployEnd) return;
            nextFire = Time.time + (heavy ? d.knifeHeavyRate : d.knifeLightRate);
            var vm = VM;
            if (vm != null) vm.Slash(heavy);
            Snd("knife_swing", 0.6f, 0.1f);
            if (!Human) av.visuals.FireKick();
            KnifeFxRpc();

            // the blade is a real hitbox: it only cuts while it is moving through the strike (TickSwing),
            // along its whole arc, never just where the crosshair points and never while resting in the hand
            swingStart = Time.time;
            swingHeavy = heavy;
            swingLast = 0f;
            swingWall = false;
            swingHit.Clear();
        }

        // ---------------- katana blade ----------------

        /// <summary>Strike timing, the same curve the first-person slash uses (Viewmodel): 0.45 s, cutting from 12% to 36%.</summary>
        public const float SwingTime = 0.45f, SwingCutFrom = 0.12f, SwingCutTo = 0.36f;
        /// <summary>Radius of the blade's hit volume (m) and the largest angle between two blade checks in one frame (deg).</summary>
        const float BladeRadius = 0.16f, BladeStepDeg = 4f;

        float swingStart = -10f, swingLast;
        static readonly RaycastHit[] HitBuf = new RaycastHit[32];
        bool swingHeavy, swingWall;
        readonly HashSet<PlayerAvatar> swingHit = new HashSet<PlayerAvatar>();

        /// <summary>Blade direction at strike progress sw (0..1), relative to the view: horizontal = right to left, vertical = top to bottom.</summary>
        static Quaternion BladeAngle(bool heavy, float sw)
            => heavy ? Quaternion.Euler(Mathf.Lerp(-85f, 40f, sw), 0f, 0f) : Quaternion.Euler(0f, Mathf.Lerp(65f, -75f, sw), 0f);

        /// <summary>Sweeps the blade from where it was last frame to where it is now; each enemy is cut at most once per strike.</summary>
        void TickSwing(WeaponProfile d)
        {
            float ku = (Time.time - swingStart) / SwingTime;
            if (ku <= SwingCutFrom || swingLast >= 1f) return;
            float sw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwingCutFrom, SwingCutTo, ku));
            if (sw <= swingLast) return;
            Physics.SyncTransforms();

            Vector3 o = av.EyePosition;
            Quaternion look = av.LookRotation;
            float arc = Mathf.Abs(sw - swingLast) * (swingHeavy ? 125f : 140f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(arc / BladeStepDeg));
            List<HitInfo> cut = null;
            for (int s = 1; s <= steps; s++)
            {
                Vector3 dir = look * BladeAngle(swingHeavy, Mathf.Lerp(swingLast, sw, s / (float)steps)) * Vector3.forward;
                int n = Physics.SphereCastNonAlloc(o, BladeRadius, dir, HitBuf, d.knifeRange, Layers.ShotMask, QueryTriggerInteraction.Collide);
                System.Array.Sort(HitBuf, 0, n, HitByDistance.I);
                for (int hi = 0; hi < n; hi++)
                {
                    var h = HitBuf[hi];
                    var hb = h.collider.GetComponent<Hitbox>();
                    if (hb != null)
                    {
                        var t = hb.avatar;
                        if (t == null || t == av || !t.alive.Value || swingHit.Contains(t)) continue;
                        swingHit.Add(t);
                        (cut ??= new List<HitInfo>()).Add(new HitInfo
                        {
                            target = t.NetworkObjectId,
                            region = (byte)(swingHeavy ? HitRegion.KnifeHeavy : HitRegion.KnifeLight),
                            distance = h.distance,
                            mul = 1f
                        });
                        Effects.Impact(h.distance <= 0f ? hb.transform.position : h.point, -dir, 2, false);
                        Snd("knife_hit", 0.7f);
                        continue;
                    }
                    if (h.collider.isTrigger) continue;
                    // a wall stops the blade at this angle (it can still cut on the rest of the arc)
                    if (!swingWall && h.distance > 0f)
                    {
                        swingWall = true;
                        Effects.Impact(h.point, h.normal, 1, false);
                        Snd("knife_wall", 0.5f);
                    }
                    break;
                }
            }
            swingLast = sw;
            if (cut != null) DamageRpc(new HitBatch { weapon = (byte)d.id, hits = cut.ToArray() });
        }

        // ---------------- reload ----------------

        void StartReload()
        {
            var d = Current;
            if (reloading || d.kind == WeaponKind.Knife || slots[cur].mag >= d.mag || slots[cur].reserve <= 0) return;
            reloading = true;
            zoom = 0;
            resumeZoom = false;
            if (d.shellReload)
            {
                nextShell = Time.time + FirstShellTime;
                Anim(WeaponAnim.Shell, FirstShellTime);
            }
            else
            {
                reloadEnd = Time.time + d.reloadTime;
                Anim(slots[cur].mag == 0 ? WeaponAnim.ReloadEmpty : WeaponAnim.Reload, d.reloadTime);
            }
        }

        void TickReload(WeaponProfile d)
        {
            if (d.shellReload)
            {
                if (Time.time < nextShell) return;
                if (slots[cur].mag < d.mag && slots[cur].reserve > 0)
                {
                    slots[cur].mag++; // infinite ammo: the reserve never goes down, the magazine still has to be reloaded
                    nextShell = Time.time + d.reloadTime;
                }
                if (slots[cur].mag >= d.mag || slots[cur].reserve <= 0)
                {
                    reloading = false;
                    Anim(WeaponAnim.ShellEnd, ShellEndTime);
                    nextFire = Mathf.Max(nextFire, Time.time + ShellEndTime);
                }
                else Anim(WeaponAnim.Shell, d.reloadTime);
            }
            else if (Time.time >= reloadEnd)
            {
                int take = Mathf.Min(d.mag - slots[cur].mag, slots[cur].reserve);
                slots[cur].mag += take; // infinite ammo: the reserve never goes down
                reloading = false;
            }
        }

        const float FirstShellTime = 0.4f, ShellEndTime = 0.25f;

        /// <summary>
        /// Plays a reload animation on the first-person weapon, on this machine's world model and for everyone else.
        /// Purely visual: ammo and timing stay in StartReload/TickReload.
        /// </summary>
        void Anim(WeaponAnim a, float dur)
        {
            var vm = VM;
            if (vm != null) vm.PlayAnim(a, dur);
            av.visuals.PlayWeaponAnim(a, dur);
            AnimRpc((byte)a, dur);
        }

        // ---------------- network ----------------

        void PlayShotFx(ShotFx fx)
        {
            if (av == null) return;
            var d = WeaponDB.Get(fx.weapon);
            Transform muzzle = av.visuals.WorldMuzzle;
            Vector3 start = muzzle != null ? muzzle.position : av.EyePosition;
            Effects.MuzzleFlash(muzzle, Layers.Default, d.FlashScale(1.4f), !d.silenced);
            AudioPool.Play3D(d.ShotSound, start, 1f, 0.04f, d.ShotRange);
            av.visuals.FireKick();
            KillReplay.RecordShot(av, d.id, fx.ends);
            if (fx.ends != null) foreach (var e in fx.ends) Effects.Tracer(start, e);
            if (fx.ip != null) for (int i = 0; i < fx.ip.Length; i++) Effects.Impact(fx.ip[i], fx.inrm[i], fx.ik[i], i < 2);
        }

        [Rpc(SendTo.NotMe)]
        void ShotFxRpc(ShotFx fx) => PlayShotFx(fx);

        [Rpc(SendTo.NotMe)]
        void KnifeFxRpc()
        {
            if (av == null) return;
            AudioPool.Play3D("knife_swing", av.EyePosition, 0.7f, 0.1f, SoundRange.Knife);
            av.visuals.FireKick();
        }

        [Rpc(SendTo.NotMe)]
        void AnimRpc(byte a, float dur)
        {
            if (av != null) av.visuals.PlayWeaponAnim((WeaponAnim)a, dur);
        }

        // reused by DamageRpc on the host
        readonly Dictionary<PlayerAvatar, int> dmgSum = new Dictionary<PlayerAvatar, int>();
        readonly HashSet<PlayerAvatar> dmgHeads = new HashSet<PlayerAvatar>();
        readonly HashSet<PlayerAvatar> dmgWalls = new HashSet<PlayerAvatar>();

        [Rpc(SendTo.Server, RequireOwnership = true)]
        void DamageRpc(HitBatch batch)
        {
            if (av == null || !av.alive.Value || batch.hits == null) return;
            // loadouts live on the owner only, so the host checks that the weapon exists and is in the game
            if (batch.weapon >= WeaponDB.All.Length || WeaponDB.All[batch.weapon].hidden) return;
            var d = WeaponDB.Get(batch.weapon);
            var sum = dmgSum; sum.Clear();
            var heads = dmgHeads; heads.Clear();
            var walls = dmgWalls; walls.Clear();
            Vector3 myVel = av.visuals != null ? av.visuals.Velocity : Vector3.zero;
            foreach (var h in batch.hits)
            {
                if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(h.target, out var no)) continue;
                var target = no.GetComponent<PlayerAvatar>();
                if (target == null || target == av || !target.alive.Value) continue;
                float dist = Vector3.Distance(target.transform.position, av.transform.position);
                bool knifeHit = h.region >= (byte)HitRegion.KnifeLight;
                // both positions lag behind (latency + interpolation): fast players get a wider knife allowance
                float lag = knifeHit ? Mathf.Min(8f, ((target.visuals != null ? target.visuals.Velocity : Vector3.zero) - myVel).magnitude * 0.2f) : 0f;
                if (knifeHit ? dist > d.knifeRange + 2f + lag : dist > d.range + 5f) continue;
                int dmg = ComputeDamage(d, (HitRegion)h.region, h.distance, h.mul, out bool head);
                if (dmg <= 0) continue;
                if (head) heads.Add(target);
                if (h.wall && !knifeHit) walls.Add(target);
                sum[target] = (sum.TryGetValue(target, out var x) ? x : 0) + dmg;
            }
            bool anyHit = false, anyHead = false, anyKill = false;
            foreach (var kv in sum)
            {
                var t = kv.Key;
                bool head = heads.Contains(t);
                int before = t.health.Value;
                t.ServerApplyDamage(kv.Value, av, d.id, head, av.EyePosition, walls.Contains(t));
                if (t.health.Value < before)
                {
                    anyHit = true;
                    anyHead |= head;
                    if (!t.alive.Value) anyKill = true;
                }
            }
            if (anyHit && !av.IsBot) av.HitConfirmRpc(anyHead, anyKill);
        }

        static int ComputeDamage(WeaponProfile d, HitRegion r, float dist, float mul, out bool head)
        {
            head = false;
            bool knifeRegion = r >= HitRegion.KnifeLight;
            if ((d.kind == WeaponKind.Knife) != knifeRegion) return 0;
            switch (r)
            {
                case HitRegion.KnifeLight: return d.knifeLight;
                case HitRegion.KnifeHeavy: return d.knifeHeavy;
                case HitRegion.KnifeLightBack: return d.knifeLightBack;
                case HitRegion.KnifeHeavyBack: return d.knifeHeavyBack;
            }
            head = r == HitRegion.Head;
            float m = head ? d.headMult : r == HitRegion.Legs ? 0.75f : 1f;
            float falloff = Mathf.Pow(d.rangeMod, Mathf.Max(0f, dist) / 12.7f);
            return Mathf.Max(1, Mathf.RoundToInt(d.damage * m * falloff * Mathf.Clamp01(mul)));
        }
    }
}

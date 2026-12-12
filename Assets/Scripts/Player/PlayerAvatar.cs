using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// The in-match character. Movement is owner-authoritative (P2P friendly, zero input lag);
    /// health / life / team are server-authoritative. Bots are avatars owned by the host and driven by <see cref="BotBrain"/>.
    /// </summary>
    public class PlayerAvatar : NetworkBehaviour
    {
        public static PlayerAvatar Local;
        public static readonly List<PlayerAvatar> All = new List<PlayerAvatar>();

        /// <summary>Scripted input for the local human, used by AutoTest; null = real keyboard/mouse.</summary>
        public static InputFrame? TestInput;

        public const float LeanDistance = 0.42f;
        public const float LeanRoll = 14f;

        public NetworkVariable<int> health = new NetworkVariable<int>(100);
        public NetworkVariable<bool> alive = new NetworkVariable<bool>(true);
        public NetworkVariable<int> team = new NetworkVariable<int>(0);
        public NetworkVariable<float> pitch = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> crouch = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> lean = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Knockdown phase (Knockdown.Phase): 0 = on your feet.</summary>
        public NetworkVariable<byte> knock = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<HookNet> hookNet = new NetworkVariable<HookNet>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Counts jumps and hard landings so everyone else can hear them where they happen.</summary>
        public NetworkVariable<byte> jumpSeq = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<byte> landSeq = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> isBot = new NetworkVariable<bool>(false);
        public NetworkVariable<FixedString32Bytes> botName = new NetworkVariable<FixedString32Bytes>(default);
        public NetworkVariable<byte> botSkill = new NetworkVariable<byte>(1);
        public NetworkVariable<int> botKills = new NetworkVariable<int>(0);
        public NetworkVariable<int> botDeaths = new NetworkVariable<int>(0);
        /// <summary>Continuous modes: the owner is watching the kill replay, so the host waits a little before respawning them.</summary>
        public NetworkVariable<bool> holdRespawn = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>
        /// Team deathmatch: just respawned at the base and untouchable for up to SpawnShieldTime seconds. Walking away
        /// from the spot or hurting someone ends it at once (the host decides, see ServerTickShield).
        /// </summary>
        public NetworkVariable<bool> spawnShield = new NetworkVariable<bool>(false);
        public const float SpawnShieldTime = 10f;
        double shieldUntil, shieldSince;
        Vector3 shieldPos;
        bool shieldArrived;
        GameObject shieldBubble;

        [System.NonSerialized] public SourceMovement move;
        [System.NonSerialized] public GrappleHooks hooks;
        [System.NonSerialized] public WeaponController weapons;
        [System.NonSerialized] public AvatarVisuals visuals;
        [System.NonSerialized] public Vector2 flinch;
        [System.NonSerialized] public BotBrain brain;
        [System.NonSerialized] public Knockdown knockdown;
        RopeRenderer ropes;
        NetworkTransform netTransform;
        CameraRig rig;
        Transform botEye;
        float pitchLocal, leanInput, leanEffective;
        float driftClock;
        bool oobRequested;

        /// <summary>Distance outside the map box on Lapso Temporal (owner only; 0 inside, -1 on other maps). Drives the drift warning.</summary>
        public float DriftDistance { get; private set; } = -1f;
        /// <summary>Seconds left before dying adrift (Lapso Temporal, beyond 80 m); -1 when not counting.</summary>
        public float DriftTimeLeft { get; private set; } = -1f;
        /// <summary>Falling over or getting up after a bad landing.</summary>
        public bool Knocked => knockdown != null && knockdown.Active;

        public bool IsBot => isBot.Value;
        public bool IsLocalHuman => IsOwner && !isBot.Value;
        /// <summary>Heading of the body in world space (degrees around world up).</summary>
        public float Yaw => YawIn(Matrix4x4.identity);
        /// <summary>Heading of the body in another frame (bots on n1 think in an upside-down frame).</summary>
        public float YawIn(Matrix4x4 frame)
        {
            Vector3 f = frame.MultiplyVector(transform.forward);
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }
        public float PitchLocal => pitchLocal;
        public float Pitch => IsOwner ? pitchLocal : pitch.Value;
        public float CrouchAmount => IsOwner ? move.crouchAmount : crouch.Value;
        public float LeanAmount => IsOwner ? leanEffective : lean.Value;
        public Vector3 LeanOffset => transform.right * (LeanAmount * LeanDistance);
        public Vector3 EyePosition => transform.position + transform.up * Mathf.Lerp(move.eyeStand, move.eyeCrouch, CrouchAmount) + LeanOffset;
        /// <summary>Where the eyes look: the body's rotation plus the pitch of the head.</summary>
        public Quaternion LookRotation => transform.rotation * Quaternion.Euler(pitchLocal, 0f, 0f);
        /// <summary>First-person camera rotation: look direction + 45% of the recoil + flinch + lean roll (owner only).</summary>
        public Quaternion ViewRotation
        {
            get
            {
                Vector2 vp = weapons.aimPunch * 0.45f + flinch;
                return transform.rotation * Quaternion.Euler(pitchLocal - vp.y, vp.x, -LeanAmount * LeanRoll);
            }
        }

        /// <summary>Where the next bullet goes (full recoil, before random spread).</summary>
        public Quaternion BulletRotation => LookRotation * Quaternion.Euler(-weapons.aimPunch.y, weapons.aimPunch.x, 0f);

        /// <summary>Direction of the next bullet in camera space. Crosshair and sights are placed with this.</summary>
        public Vector3 BulletDirInView => Quaternion.Inverse(ViewRotation) * (BulletRotation * Vector3.forward);

        public PlayerSession Session => IsBot ? null : PlayerSession.ForClient(OwnerClientId);

        public string DisplayName
        {
            get
            {
                if (IsBot) return botName.Value.ToString();
                var s = Session;
                return s != null ? s.Name : Loc.T("Jogador");
            }
        }

        void Awake()
        {
            move = GetComponent<SourceMovement>();
            hooks = GetComponent<GrappleHooks>();
            weapons = GetComponent<WeaponController>();
            visuals = GetComponent<AvatarVisuals>();
            ropes = GetComponent<RopeRenderer>();
            netTransform = GetComponent<NetworkTransform>();
            knockdown = GetComponent<Knockdown>();
            if (knockdown == null) knockdown = gameObject.AddComponent<Knockdown>();
            knockdown.Init(this);
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            visuals.Build(this);
            visuals.SetTeam(team.Value);
            team.OnValueChanged += OnTeamChanged;
            alive.OnValueChanged += OnAliveChanged;
            jumpSeq.OnValueChanged += OnJumpSeq;
            landSeq.OnValueChanged += OnLandSeq;
            weapons.OnAvatarSpawn(this);
            ropes.Init(this);

            if (IsOwner)
            {
                hooks.RefillCharges();
                hooks.OnHitPlayer += v => { if (v != null) HookHitRpc(v.NetworkObjectId); if (!IsBot && GameUI.I != null) GameUI.I.ShowHitmarker(false, false); };
                move.OnImpact += OnImpact;
                move.OnFall += OnFall;
                move.OnJump += () => { jumpSeq.Value++; if (IsBot) JumpSound(); };
                move.OnLand += v => { if (v > 4f) { landSeq.Value = (byte)(landSeq.Value + 1); if (IsBot) LandSound(); } };
                if (!IsBot)
                {
                    move.allowKnockdown = true;
                    move.OnKnockdown += (n, v) => knockdown.Begin(n, v);
                    Local = this;
                    rig = CameraRig.Create(this);
                    hooks.aim = rig.HookAim;
                    visuals.SetFirstPerson(true);
                    move.OnLand += v =>
                    {
                        if (v > 4f)
                        {
                            AudioPool.Play2D("land", Mathf.Clamp01(v / 12f) * 0.6f);
                            if (rig != null) rig.Dip(v);
                        }
                    };
                    move.OnJump += () => AudioPool.Play2D("jump", 0.45f, 0.1f);
                    hooks.OnFire += () => AudioPool.Play2D("hook_fire", 0.45f, 0.08f);
                    hooks.OnAttach += () => AudioPool.Play2D("hook_attach", 0.35f, 0.1f);
                    hooks.OnRelease += () => AudioPool.Play2D("hook_release", 0.25f, 0.1f);
                    hooks.OnEmpty += () => AudioPool.Play2D("dry", 0.6f, 0f);
                }
                else
                {
                    botEye = new GameObject("BotEye").transform;
                    botEye.SetParent(transform, false);
                    hooks.aim = botEye;
                    brain = gameObject.AddComponent<BotBrain>();
                    brain.Init(this, (BotSkill)botSkill.Value);
                }
                weapons.ResetForRound();
            }
            ApplyAliveState(alive.Value);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            team.OnValueChanged -= OnTeamChanged;
            alive.OnValueChanged -= OnAliveChanged;
            jumpSeq.OnValueChanged -= OnJumpSeq;
            landSeq.OnValueChanged -= OnLandSeq;
            if (Local == this) Local = null;
            if (rig != null) Destroy(rig.gameObject);
        }

        void OnTeamChanged(int a, int b) => visuals.SetTeam(b);

        // jumps and landings of everyone else are heard where they happen (bots: on the host, straight from the event)
        void OnJumpSeq(byte a, byte b) { if (!IsOwner) JumpSound(); }
        void OnLandSeq(byte a, byte b) { if (!IsOwner) LandSound(); }
        void JumpSound() { if (alive.Value) AudioPool.Play3D("jump", transform.position, 0.8f, 0.1f, SoundRange.Jump); }
        void LandSound() { if (alive.Value) AudioPool.Play3D("land", transform.position, 0.8f, 0.1f, SoundRange.Land); }

        void OnAliveChanged(bool was, bool now)
        {
            if (!now) knockdown.Cancel();
            ApplyAliveState(now);
            if (!now && IsOwner)
            {
                hooks.ReleaseAll();
                if (rig != null) rig.OnLocalDied();
            }
        }

        void ApplyAliveState(bool a)
        {
            visuals.SetVisible(a);
            if (move.Capsule != null) move.Capsule.enabled = a;
        }

        void Update()
        {
            if (!IsSpawned) return;
            float dt = Time.deltaTime;
            if (IsOwner) OwnerUpdate(dt);
            visuals.Animate(dt);
            flinch = Vector2.Lerp(flinch, Vector2.zero, 1f - Mathf.Exp(-10f * dt));
            ShieldVisual();
        }

        /// <summary>A faint pulsing bubble around a protected player (everyone sees it; from inside it is invisible).</summary>
        void ShieldVisual()
        {
            bool on = spawnShield.Value && alive.Value;
            if (!on && shieldBubble == null) return;
            if (shieldBubble == null)
            {
                shieldBubble = Prim.Part(transform, PrimitiveType.Sphere, new Vector3(0f, 0.95f, 0f), new Vector3(1.25f, 2.05f, 1.25f),
                    MatCache.Additive(new Color(0.35f, 0.75f, 1f, 1f)), default, "SpawnShield");
                var col = shieldBubble.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var r = shieldBubble.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.material = new Material(r.sharedMaterial);
            }
            if (shieldBubble.activeSelf != on) shieldBubble.SetActive(on);
            if (on) shieldBubble.GetComponent<Renderer>().material.SetColor("_TintColor", new Color(0.3f, 0.65f, 1f) * (0.16f + 0.08f * Mathf.Sin(Time.time * 6f)));
        }

        /// <summary>Host: ends the spawn protection after its time, once the player walks away from the spot, or when they die.</summary>
        public void ServerTickShield(double now)
        {
            if (!spawnShield.Value) return;
            if (!alive.Value || now > shieldUntil) { spawnShield.Value = false; return; }
            Vector3 p = transform.position;
            if (!shieldArrived)
            {
                // a human only reaches the spot after the teleport round trip: start watching once they are there
                if ((p - shieldPos).sqrMagnitude < 4f) { shieldArrived = true; shieldPos = p; }
                else if (now - shieldSince > 3.0) { shieldArrived = true; shieldPos = p; }
                return;
            }
            if (Vector3.ProjectOnPlane(p - shieldPos, transform.up).sqrMagnitude > 0.8f * 0.8f) spawnShield.Value = false;
        }

        void OwnerUpdate(float dt)
        {
            var gs = GameState.Instance;
            bool frozen = gs != null && (gs.CurrentPhase == MatchPhase.Freeze || gs.CurrentPhase == MatchPhase.MatchEnd);
            if (!alive.Value)
            {
                hookNet.Value = default;
                leanInput = leanEffective = 0f;
                lean.Value = 0f;
                return;
            }

            InputFrame inp;
            if (IsBot) inp = brain != null ? brain.Think(dt, frozen) : default;
            else if (TestInput.HasValue) inp = TestInput.Value;
            else inp = ReadHuman(GameUI.InputBlocked);

            if (Knocked)
            {
                // falling over / getting up: no control; the head eases back to looking straight ahead
                knockdown.OwnerTick(dt);
                if (knockdown.GettingUp) pitchLocal = Mathf.Lerp(pitchLocal, 0f, 1f - Mathf.Exp(-3f * dt));
                UpdateLean(0f, dt);
                weapons.OwnerTick(default, frozen);
                SyncOwnerState();
                CheckLimits(dt);
                return;
            }

            // the mouse turns the body around its own "up" and pitches the head; in the air Q/E roll the body sideways
            Quaternion body = transform.rotation * Quaternion.Euler(0f, inp.yawDelta, 0f);
            pitchLocal = Mathf.Clamp(pitchLocal + inp.pitchDelta, -89f, 89f);
            if (!move.grounded && !IsBot)
            {
                float roll = Mathf.Clamp(inp.lean, -1f, 1f);
                if (roll != 0f) body = Quaternion.AngleAxis(-roll * PhysicsRules.RollSpeed * dt, body * Vector3.forward) * body; // E rolls right
            }
            transform.rotation = body;

            move.moveInput = inp.move;
            move.jumpHeld = inp.jump;
            if (inp.jumpPressed) move.PressJump();
            move.crouchHeld = inp.crouch;
            move.walkHeld = inp.walk;
            move.frozen = frozen;
            move.autoBhop = true; // bunny hop is always automatic (hold space)
            Hooked = HookedByEnemy();
            move.maxSpeed = weapons.CurrentMaxSpeed * (Hooked ? GrappleHooks.HookedSpeedMul : 1f); // an enemy hook stuck in you: -20%

            UpdateLean(move.grounded ? inp.lean : 0f, dt); // in the air Q/E spin the body instead
            if (botEye != null) botEye.SetPositionAndRotation(EyePosition, LookRotation);

            hooks.SetInput(inp.hook && !frozen);
            hooks.TickHooks(dt, move.Center);
            move.Tick(dt);
            weapons.OwnerTick(inp, frozen);

            SyncOwnerState();
            CheckLimits(dt);
        }

        void SyncOwnerState()
        {
            pitch.Value = Mathf.Round(pitchLocal * 2f) * 0.5f;
            crouch.Value = Mathf.Round(move.crouchAmount * 20f) / 20f;
            lean.Value = Mathf.Round(leanEffective * 20f) / 20f;
            hookNet.Value = hooks.ToNet();
        }

        /// <summary>Map limits: falling below the map, or drifting in space on Lapso Temporal.</summary>
        void CheckLimits(float dt)
        {
            var lapso = LapsoTemporalMap.Instance;
            if (lapso != null)
            {
                // drifting in space: warned 70 m outside the map box; beyond 80 m a 4 s countdown (between islands is fine)
                DriftDistance = LapsoTemporalMap.DistanceOutsideMap(move.Center);
                if (DriftDistance >= PhysicsRules.DriftDeath)
                {
                    driftClock += dt;
                    DriftTimeLeft = Mathf.Max(0f, PhysicsRules.DriftTime - driftClock);
                    if (driftClock >= PhysicsRules.DriftTime && !oobRequested)
                    {
                        oobRequested = true;
                        FellOutRpc();
                    }
                }
                else { driftClock = 0f; DriftTimeLeft = -1f; }
            }
            else
            {
                DriftDistance = -1f;
                DriftTimeLeft = -1f;
                var map = MapRuntime.Instance;
                if (map != null && transform.position.y < map.killY && !oobRequested)
                {
                    oobRequested = true;
                    FellOutRpc();
                }
            }
        }

        /// <summary>Brutal hits against walls (owner side): the host applies the damage.</summary>
        void OnImpact(float speedU, bool ground, bool headFirst)
        {
            if (!alive.Value || ground || LapsoTemporalMap.Instance != null) return; // in space nothing hurts: no crash or fall damage
            var gs = GameState.Instance;
            if (gs == null || !gs.DamageAllowed) return;
            int dmg = PhysicsRules.CrashDamage(speedU);
            if (dmg > 0) SelfDamageRpc(dmg, DeathCause.Crash);
        }

        /// <summary>Falls by the speed into the ground (owner side). Lapso Temporal has no fall damage.</summary>
        void OnFall(float speedIntoGroundU, bool headFirst)
        {
            if (!alive.Value || LapsoTemporalMap.Instance != null) return;
            var gs = GameState.Instance;
            if (gs == null || !gs.DamageAllowed) return;
            int dmg = PhysicsRules.FallDamage(speedIntoGroundU);
            if (dmg > 0) SelfDamageRpc(dmg, DeathCause.Fall);
        }

        /// <summary>An enemy hook is stuck in this player (owner side, refreshed every frame).</summary>
        public bool Hooked { get; private set; }

        bool HookedByEnemy()
        {
            ulong me = NetworkObjectId + 1;
            foreach (var a in All)
            {
                if (a == null || a == this || !a.IsSpawned || !a.alive.Value) continue;
                var h = a.IsOwner ? a.hooks.ToNet() : a.hookNet.Value;
                if (h.state == (byte)GrappleHooks.State.Attached && h.target == me) return true;
            }
            return false;
        }

        /// <summary>The owner's hook reached an enemy: the host checks it and applies the hook damage.</summary>
        [Rpc(SendTo.Server, RequireOwnership = true)]
        void HookHitRpc(ulong victimId)
        {
            if (!alive.Value || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(victimId, out var no)) return;
            var v = no.GetComponent<PlayerAvatar>();
            if (v == null || v == this || !v.alive.Value) return;
            if (Vector3.Distance(v.transform.position, transform.position) > GrappleTuning.I.range + 8f) return;
            v.ServerApplyDamage(GrappleHooks.PlayerDamage, this, DeathCause.Hook, false, EyePosition);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        void SelfDamageRpc(int dmg, int cause)
        {
            if (cause != DeathCause.Fall && cause != DeathCause.Crash) return;
            dmg = Mathf.Clamp(dmg, 0, 100);
            ServerApplyDamage(dmg, null, cause, false, transform.position + transform.up * 0.5f);
        }

        static InputFrame ReadHuman(bool blocked)
        {
            var f = new InputFrame();
            if (blocked) return f;
            float sens = GameSettings.Sensitivity * 0.22f * (Local != null ? Local.weapons.SensitivityScale : 1f);
            f.yawDelta = Input.GetAxisRaw("Mouse X") * sens;
            f.pitchDelta = -Input.GetAxisRaw("Mouse Y") * sens;
            Vector2 mi = Vector2.zero;
            if (Input.GetKey(KeyCode.W)) mi.y += 1f;
            if (Input.GetKey(KeyCode.S)) mi.y -= 1f;
            if (Input.GetKey(KeyCode.D)) mi.x += 1f;
            if (Input.GetKey(KeyCode.A)) mi.x -= 1f;
            f.move = mi;
            f.jump = Input.GetKey(KeyCode.Space);
            f.jumpPressed = Input.GetKeyDown(KeyCode.Space);
            f.crouch = (!NetBootstrap.IsBrowser && Input.GetKey(KeyCode.LeftControl)) || Input.GetKey(KeyCode.C); // browser: Ctrl+W closes the tab
            f.walk = Input.GetKey(KeyCode.LeftShift);
            f.hook = Input.GetKey(KeyCode.X);
            f.lean = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            f.fire = Input.GetMouseButton(0);
            f.firePressed = Input.GetMouseButtonDown(0);
            f.alt = Input.GetMouseButton(1);
            f.altPressed = Input.GetMouseButtonDown(1);
            f.reload = Input.GetKeyDown(KeyCode.R);
            f.fireMode = Input.GetKeyDown(KeyCode.V);
            if (Input.GetKeyDown(KeyCode.Alpha1)) f.slot = 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) f.slot = 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) f.slot = 3;
            float w = Input.mouseScrollDelta.y;
            f.wheel = w > 0.01f ? 1 : w < -0.01f ? -1 : 0;
            return f;
        }

        /// <summary>Peek left/right: the eye shifts sideways (limited by walls) and the camera rolls.</summary>
        void UpdateLean(float target, float dt)
        {
            leanInput = Mathf.MoveTowards(leanInput, Mathf.Clamp(target, -1f, 1f), dt * 7f);
            float frac = 1f;
            float want = Mathf.Abs(leanInput) * LeanDistance;
            if (want > 0.01f)
            {
                Vector3 eyeBase = transform.position + transform.up * Mathf.Lerp(move.eyeStand, move.eyeCrouch, move.crouchAmount);
                Vector3 side = transform.right * Mathf.Sign(leanInput);
                if (Physics.SphereCast(eyeBase, 0.18f, side, out var hit, want + 0.05f, Layers.GroundMask, QueryTriggerInteraction.Ignore))
                    frac = Mathf.Clamp01((hit.distance - 0.05f) / want);
            }
            leanEffective = Mathf.MoveTowards(leanEffective, leanInput * frac, dt * 9f);
        }

        // ---------------- server side ----------------

        /// <summary>Human avatar of a connection (bots share the host's client id, so they are skipped).</summary>
        public static PlayerAvatar FindByClient(ulong id)
        {
            foreach (var a in All) if (a != null && !a.IsBot && a.OwnerClientId == id) return a;
            return null;
        }

        public void ServerApplyDamage(int dmg, PlayerAvatar attacker, int weaponId, bool head, Vector3 from, bool wall = false)
        {
            if (!IsServer || !alive.Value || dmg <= 0) return;
            var gs = GameState.Instance;
            if (gs == null || !gs.DamageAllowed) return;
            if (attacker != null && attacker != this && attacker.team.Value == team.Value) return; // no friendly fire
            if (attacker != null && attacker != this && attacker.spawnShield.Value) attacker.spawnShield.Value = false; // fighting ends your own protection
            if (spawnShield.Value && attacker != null) return; // protected: only falls still count
            health.Value = Mathf.Max(0, health.Value - dmg);
            DamagedRpc(from, dmg);
            if (health.Value <= 0) Die(attacker, weaponId, head, from, wall);
        }

        void Die(PlayerAvatar attacker, int weaponId, bool head, Vector3 from, bool wall = false)
        {
            alive.Value = false;
            Vector3 dir = Vector3.ProjectOnPlane(transform.position - from, transform.up);
            DiedFxRpc(dir.normalized * (head ? 3f : 4.5f));
            KilledByRpc(attacker != null && attacker != this ? attacker.NetworkObjectId : ulong.MaxValue, weaponId, head);
            if (GameState.Instance != null) GameState.Instance.ServerOnKill(attacker, this, weaponId, head, wall);
        }

        /// <summary>Tells the victim who killed them (drives the death camera).</summary>
        [Rpc(SendTo.Owner)]
        void KilledByRpc(ulong attackerObjectId, int weaponId, bool head)
        {
            if (IsBot || rig == null) return;
            PlayerAvatar killer = null;
            if (attackerObjectId != ulong.MaxValue && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(attackerObjectId, out var no))
                killer = no.GetComponent<PlayerAvatar>();
            rig.SetKiller(killer, weaponId, head);
        }

        public void ServerRevive(Vector3 pos, Quaternion rot, int mapSeed, bool shield = false)
        {
            health.Value = 100;
            alive.Value = true;
            spawnShield.Value = shield;
            if (shield)
            {
                double now = NetworkManager != null ? NetworkManager.ServerTime.Time : 0;
                shieldSince = now;
                shieldUntil = now + SpawnShieldTime;
                shieldPos = pos;
                shieldArrived = false;
            }
            takenBy.Value = default;
            TeleportRpc(pos, rot, mapSeed);
        }

        // ---------------- taking over a bot ----------------

        /// <summary>Bots: name of the player who took over this bot's body (it stays out until that player dies).</summary>
        public NetworkVariable<FixedString32Bytes> takenBy = new NetworkVariable<FixedString32Bytes>(default);

        /// <summary>Dead owner: asks to take over an allied bot (E, like CS). The host checks everything.</summary>
        [Rpc(SendTo.Server, RequireOwnership = true)]
        public void RequestTakeoverRpc(ulong botObjectId)
        {
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(botObjectId, out var no)) return;
            var bot = no.GetComponent<PlayerAvatar>();
            if (GameState.Instance != null) GameState.Instance.ServerTakeOver(this, bot);
        }

        /// <summary>Server: the bot leaves the field quietly (no death, no kill feed, no corpse).</summary>
        public void ServerStepOutForTakeover(string byName)
        {
            takenBy.Value = Str.Fixed32(byName);
            alive.Value = false;
        }

        /// <summary>Server: this (dead) player comes back inside the bot's body: same spot, view, speed, health and weapons.</summary>
        public void ServerTakeOverBody(PlayerAvatar bot)
        {
            var w = bot.weapons;
            w.GetSlot(0, out int id0, out int m0, out int r0);
            w.GetSlot(1, out int id1, out int m1, out int r1);
            w.GetSlot(2, out int id2, out int m2, out int r2);
            health.Value = Mathf.Max(1, bot.health.Value);
            alive.Value = true;
            TakeoverRpc(bot.transform.position, bot.transform.rotation, bot.Pitch, bot.move.velocity, Str.Fixed32(bot.DisplayName),
                id0, m0, r0, id1, m1, r1, id2, m2, r2, w.CurrentSlot);
        }

        [Rpc(SendTo.Owner)]
        void TakeoverRpc(Vector3 pos, Quaternion rot, float pitchDeg, Vector3 velocity, FixedString32Bytes botName,
            int id0, int m0, int r0, int id1, int m1, int r1, int id2, int m2, int r2, int curSlot)
        {
            knockdown.Cancel();
            leanInput = leanEffective = 0f;
            driftClock = 0f;
            DriftTimeLeft = -1f;
            move.ResetState(pos, rot);
            move.velocity = velocity; // keeps the bot's momentum
            pitchLocal = Mathf.Clamp(pitchDeg, -89f, 89f);
            if (netTransform != null)
            {
                try { netTransform.Teleport(pos, rot, transform.localScale); }
                catch (System.Exception e) { Debug.LogWarning("Teleport: " + e.Message); }
            }
            hooks.ReleaseAll();
            hooks.RefillCharges();
            weapons.ApplyTakeover(id0, m0, r0, id1, m1, r1, id2, m2, r2, curSlot);
            oobRequested = false;
            flinch = Vector2.zero;
            if (IsLocalHuman) GameUI.Announce(Loc.T("BOT ASSUMIDO"), Loc.T("Você está no corpo de ") + botName, 2.2f);
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        void FellOutRpc()
        {
            if (!alive.Value) return;
            var gs = GameState.Instance;
            if (gs != null && !gs.DamageAllowed) { gs.ServerReturnToSpawn(this); return; } // freeze time / round end: no death
            health.Value = 0;
            Die(null, DeathCause.OutOfMap, false, transform.position + transform.up);
        }

        [Rpc(SendTo.Owner)]
        void TeleportRpc(Vector3 pos, Quaternion rot, int mapSeed)
        {
            // a new map layout (match start, side swap) is built before standing on it
            var lapso = LapsoTemporalMap.Instance;
            if (lapso != null && mapSeed != 0 && lapso.Seed != mapSeed) lapso.Rebuild(mapSeed);
            knockdown.Cancel();
            pitchLocal = 0f;
            leanInput = leanEffective = 0f;
            driftClock = 0f;
            DriftTimeLeft = -1f;
            move.ResetState(pos, rot);
            if (netTransform != null)
            {
                try { netTransform.Teleport(pos, rot, transform.localScale); }
                catch (System.Exception e) { Debug.LogWarning("Teleport: " + e.Message); }
            }
            hooks.ReleaseAll();
            hooks.RefillCharges();
            weapons.ResetForRound();
            oobRequested = false;
            flinch = Vector2.zero;
            if (brain != null) brain.OnRoundStart();
        }

        [Rpc(SendTo.Owner)]
        void DamagedRpc(Vector3 from, int dmg)
        {
            if (move.grounded) move.velocity -= Vector3.ProjectOnPlane(move.velocity, move.Up) * 0.5f; // CS-style tagging
            if (IsBot)
            {
                if (brain != null) brain.OnDamaged(from);
                return;
            }
            if (GameUI.I != null) GameUI.I.ShowDamage(from);
            AudioPool.Play2D("hurt", 0.5f);
            flinch += new Vector2(Random.Range(-1f, 1f), 1.5f) * Mathf.Clamp(dmg / 25f, 0.5f, 3f);
        }

        [Rpc(SendTo.Everyone)]
        void DiedFxRpc(Vector3 impulse)
        {
            Effects.SpawnCorpse(visuals, impulse);
            Effects.Impact(EyePosition, transform.up, 2, false);
            AudioPool.Play3D("death", transform.position + transform.up, 0.8f, 0.05f, SoundRange.Death);
        }

        [Rpc(SendTo.Owner)]
        public void HitConfirmRpc(bool head, bool kill)
        {
            if (IsBot) return;
            if (GameUI.I != null) GameUI.I.ShowHitmarker(head, kill);
            AudioPool.Play2D(head ? "headshot" : "hit", 0.7f, 0f);
            if (kill) AudioPool.Play2D("kill", 0.6f, 0f);
        }
    }
}

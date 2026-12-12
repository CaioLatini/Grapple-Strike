using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    public enum MatchPhase : byte { Lobby, Loading, Freeze, Live, RoundEnd, MatchEnd }

    /// <summary>
    /// Eliminacao = rounds sem renascer (estilo CS); MataMata = todos contra todos; Equipe = mata-mata em equipe;
    /// Conquista = segurar o ponto do meio do mapa (só em mapas com zonas; veja ConquestZone.MainIndex).
    /// </summary>
    public enum GameMode : byte { Eliminacao, MataMata, Equipe, Conquista }

    /// <summary>
    /// Host-driven match flow (persistent across scenes). Elimination: CS-style rounds (no economy, free loadout during
    /// freeze time), side swap at halftime. The other modes are one continuous match with respawns: deathmatch (free
    /// for all), team deathmatch and conquest, until the score limit or the time limit.
    /// </summary>
    public class GameState : NetworkBehaviour
    {
        public static GameState Instance;

        public const float FreezeTime = 6f;
        public const float FirstFreezeTime = 10f;
        public const float RoundEndTime = 5f;
        /// <summary>Every match is 10x10 (deathmatch: up to 20); empty slots stay empty or get bots (per team).</summary>
        public const int MaxTeamSize = 10;
        public const int MinRoundsToWin = 1, MaxRoundsToWin = 16;
        public const int MinRoundTime = 30, MaxRoundTime = 300;
        public const float MatchEndTime = 9f;
        /// <summary>Continuous modes: seconds dead before respawning, and the most a replay can hold it.</summary>
        public const float RespawnDelay = 4f, RespawnHoldMax = 13f;
        public const int MinMinutes = 3, MaxMinutes = 30;
        /// <summary>matchWinner values besides the teams: a player won the deathmatch (winnerName), or a draw.</summary>
        public const sbyte WinnerPlayer = 2, WinnerDraw = 3;

        public static readonly string[] ModeNames = { "Eliminação", "Mata-mata", "Mata-mata em equipe", "Conquista" };
        public static readonly string[] ModeDescs =
        {
            "Rounds sem renascer: elimine o outro time ou vença no tempo. Troca de lados no meio.",
            "Todos contra todos, renascendo. Vence quem chegar primeiro ao limite de abates.",
            "Dois times, renascendo sempre na base do time com 10 s de proteção. Cada abate soma um ponto para o time.",
            "Segure o ponto central: enquanto for do seu time, vale 1 ponto por segundo. Só no Vilarejo e no Lapso Temporal.",
        };

        public NetworkVariable<byte> phase = new NetworkVariable<byte>((byte)MatchPhase.Lobby);
        public NetworkVariable<byte> mapIndex = new NetworkVariable<byte>(0);
        public NetworkVariable<double> phaseEnd = new NetworkVariable<double>(0);
        public NetworkVariable<int> round = new NetworkVariable<int>(0);
        public NetworkVariable<int> scoreA = new NetworkVariable<int>(0);
        public NetworkVariable<int> scoreB = new NetworkVariable<int>(0);
        public NetworkVariable<bool> swapped = new NetworkVariable<bool>(false);
        /// <summary>Seed of maps generated at random (Lapso Temporal): drawn at match start and at the side swap.</summary>
        public NetworkVariable<int> mapSeed = new NetworkVariable<int>(0);
        public NetworkVariable<sbyte> roundWinner = new NetworkVariable<sbyte>(-1);
        public NetworkVariable<sbyte> matchWinner = new NetworkVariable<sbyte>(-1);
        /// <summary>Lobby "BOTS" checkbox of each team: fill that team's empty slots (up to 10) with bots.</summary>
        public NetworkVariable<bool> fillBots0 = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> fillBots1 = new NetworkVariable<bool>(false);
        public NetworkVariable<byte> botSkill = new NetworkVariable<byte>(1);
        /// <summary>Bots spawned per team this match (worked out at the start from the checkboxes, or set by practice).</summary>
        public NetworkVariable<byte> botsTeam0 = new NetworkVariable<byte>(0);
        public NetworkVariable<byte> botsTeam1 = new NetworkVariable<byte>(0);
        /// <summary>Server: practice (Sozinho) sets the bot counts itself instead of the checkboxes.</summary>
        [System.NonSerialized] public bool fixedBotCounts;
        readonly bool[] startedWithHumans = new bool[2];

        public bool FillBots(int team) => team == 0 ? fillBots0.Value : fillBots1.Value;
        /// <summary>Rounds a team needs to win the match (host setting).</summary>
        public NetworkVariable<byte> roundsToWin = new NetworkVariable<byte>(5);
        /// <summary>Duration of the live part of each round, in seconds (host setting).</summary>
        public NetworkVariable<ushort> roundTime = new NetworkVariable<ushort>(105);
        /// <summary>Game mode (<see cref="GameMode"/>).</summary>
        public NetworkVariable<byte> mode = new NetworkVariable<byte>((byte)GameMode.Eliminacao);
        /// <summary>Continuous modes: kills (deathmatch), team kills (TDM) or points (conquest) that win the match.</summary>
        public NetworkVariable<ushort> scoreLimit = new NetworkVariable<ushort>(25);
        /// <summary>Continuous modes: match length in minutes.</summary>
        public NetworkVariable<byte> matchMinutes = new NetworkVariable<byte>(10);
        /// <summary>Deathmatch: name of the winner.</summary>
        public NetworkVariable<FixedString32Bytes> winnerName = new NetworkVariable<FixedString32Bytes>(default);
        /// <summary>Conquest: owner and capture progress of each zone.</summary>
        public NetworkVariable<ZoneNet> zones = new NetworkVariable<ZoneNet>(ZoneNet.Empty(0));

        public int RoundsToWin => Mathf.Clamp(roundsToWin.Value, MinRoundsToWin, MaxRoundsToWin);
        /// <summary>Sides swap after this many rounds (CS style: half of the maximum number of rounds).</summary>
        public int HalfRounds => Mathf.Max(1, RoundsToWin - 1);
        public int MaxRounds => RoundsToWin * 2 - 1;
        public float RoundTime => Mathf.Clamp(roundTime.Value, MinRoundTime, MaxRoundTime);
        public GameMode Mode => (GameMode)Mathf.Min(mode.Value, 3);
        /// <summary>One match with respawns (every mode but elimination).</summary>
        public bool Continuous => Mode != GameMode.Eliminacao;
        public bool FreeForAll => Mode == GameMode.MataMata;
        public int ScoreLimit => Mathf.Clamp(scoreLimit.Value, LimitMin(Mode), LimitMax(Mode));
        public float MatchTime => Mathf.Clamp(matchMinutes.Value, MinMinutes, MaxMinutes) * 60f;

        public static int LimitMin(GameMode m) => m == GameMode.MataMata ? 5 : m == GameMode.Equipe ? 10 : 50;
        public static int LimitMax(GameMode m) => m == GameMode.MataMata ? 100 : m == GameMode.Equipe ? 250 : 1000;
        public static int LimitDefault(GameMode m) => m == GameMode.MataMata ? 25 : m == GameMode.Equipe ? 50 : 150;
        public static int LimitStep(GameMode m) => m == GameMode.Conquista ? 25 : 5;

        static readonly string[] BotNames =
        {
            "BOT Rex", "BOT Kira", "BOT Raio", "BOT Nova", "BOT Lince", "BOT Tanque", "BOT Ziggy", "BOT Faísca", "BOT Brasa", "BOT Vulto",
            "BOT Onça", "BOT Trovão", "BOT Pixel", "BOT Sombra", "BOT Cometa", "BOT Gelo", "BOT Turbo", "BOT Neblina", "BOT Ferro", "BOT Jade",
        };

        public MatchPhase CurrentPhase => (MatchPhase)phase.Value;
        public bool DamageAllowed => CurrentPhase == MatchPhase.Live;
        public bool InMatch => CurrentPhase == MatchPhase.Freeze || CurrentPhase == MatchPhase.Live || CurrentPhase == MatchPhase.RoundEnd || CurrentPhase == MatchPhase.MatchEnd;
        double NetTime => NetworkManager != null ? NetworkManager.ServerTime.Time : 0;
        public float TimeLeft => Mathf.Max(0f, (float)(phaseEnd.Value - NetTime));

        // server: continuous modes
        readonly Dictionary<PlayerAvatar, double> deadSince = new Dictionary<PlayerAvatar, double>();
        /// <summary>Bots taken over by a player (bot → player): the bot stays out until that player dies.</summary>
        readonly Dictionary<PlayerAvatar, PlayerAvatar> takenBots = new Dictionary<PlayerAvatar, PlayerAvatar>();
        float pointClock;
        readonly float[] capture = new float[4];
        readonly int[] owner = { -1, -1, -1, -1 };

        public override void OnNetworkSpawn()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
                NetworkManager.OnClientDisconnectCallback += OnClientLeft;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null)
            {
                if (NetworkManager.SceneManager != null) NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
                NetworkManager.OnClientDisconnectCallback -= OnClientLeft;
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>Respawn countdown of a dead player (continuous modes), -1 when it does not apply.</summary>
        public float RespawnIn(PlayerAvatar av)
        {
            if (!Continuous || av == null || av.alive.Value || CurrentPhase != MatchPhase.Live) return -1f;
            return respawnShown.TryGetValue(av, out var t) ? Mathf.Max(0f, (float)(t - NetTime)) : RespawnDelay;
        }
        readonly Dictionary<PlayerAvatar, double> respawnShown = new Dictionary<PlayerAvatar, double>();

        // ---------------- lobby (host) ----------------

        public bool CanStart(out string reason)
        {
            // a match can always start incomplete: empty slots stay empty unless that team's BOTS box is on
            int a = PlayerSession.CountTeam(0), b = PlayerSession.CountTeam(1), n = MaxTeamSize;
            if (!MapAllowed(Mode, mapIndex.Value)) { reason = Loc.T("Conquista só no Vilarejo Muralha e no Lapso Temporal."); return false; }
            if (a > n || b > n) { reason = Loc.P("Time com mais de " + n + " jogadores.", "A team has more than " + n + " players."); return false; }
            reason = a + b >= 1 ? "" : Loc.T("Sem jogadores.");
            return a + b >= 1;
        }

        /// <summary>Whether a map can be played in a mode (conquest needs a map with zones).</summary>
        public static bool MapAllowed(GameMode m, int map)
        {
            if (map < 0 || map >= MapInfo.Maps.Length) return false;
            return m != GameMode.Conquista || MapInfo.Maps[map].conquest;
        }

        /// <summary>Host: changes the mode and resets the score limit to that mode's default; a map the new mode
        /// cannot use is swapped for the first one it can.</summary>
        public void ServerSetMode(GameMode m)
        {
            if (!IsServer) return;
            mode.Value = (byte)m;
            scoreLimit.Value = (ushort)LimitDefault(m);
            if (!MapAllowed(m, mapIndex.Value))
                for (int i = 0; i < MapInfo.Maps.Length; i++)
                    if (MapAllowed(m, i)) { mapIndex.Value = (byte)i; break; }
        }

        public void ServerStartMatch()
        {
            if (!IsServer || CurrentPhase != MatchPhase.Lobby || !CanStart(out _)) return;
            scoreA.Value = 0;
            scoreB.Value = 0;
            round.Value = 0;
            swapped.Value = false;
            roundWinner.Value = -1;
            matchWinner.Value = -1;
            winnerName.Value = default;
            zones.Value = ZoneNet.Empty(0);
            foreach (var s in PlayerSession.All) { s.kills.Value = 0; s.deaths.Value = 0; }
            sideBestUps = matchBestUps = 0;
            // the lobby's − N + counter of each team (online and offline alike): never more than 10 per team, humans
            // included; the old "BOTS" box (fillBots) still means "fill every free slot" for tests and old callers
            int free0 = Mathf.Max(0, MaxTeamSize - PlayerSession.CountTeam(0)), free1 = Mathf.Max(0, MaxTeamSize - PlayerSession.CountTeam(1));
            botsTeam0.Value = (byte)(fillBots0.Value && !fixedBotCounts ? free0 : Mathf.Min(botsTeam0.Value, free0));
            botsTeam1.Value = (byte)(fillBots1.Value && !fixedBotCounts ? free1 : Mathf.Min(botsTeam1.Value, free1));
            startedWithHumans[0] = PlayerSession.CountTeam(0) > 0;
            startedWithHumans[1] = PlayerSession.CountTeam(1) > 0;
            mapSeed.Value = Random.Range(1, int.MaxValue);
            int idx = Mathf.Clamp(mapIndex.Value, 0, MapInfo.Maps.Length - 1);
            // Loading only once the load really started: a refused load would leave the lobby stuck ("match in progress")
            var st = NetworkManager.SceneManager.LoadScene(MapInfo.Maps[idx].scene, LoadSceneMode.Single);
            if (st == SceneEventProgressStatus.Started) phase.Value = (byte)MatchPhase.Loading;
            else Debug.LogWarning("[GrappleStrike] map load refused: " + st);
        }

        public void ServerReturnToLobby()
        {
            if (!IsServer) return;
            // if refused, the phase stays as it is and Update asks again next frame
            var st = NetworkManager.SceneManager.LoadScene(MapInfo.MenuScene, LoadSceneMode.Single);
            if (st == SceneEventProgressStatus.Started) phase.Value = (byte)MatchPhase.Loading;
            else Debug.LogWarning("[GrappleStrike] lobby load refused: " + st);
        }

        void OnLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (sceneName == MapInfo.MenuScene)
            {
                phase.Value = (byte)MatchPhase.Lobby;
                return;
            }
            if (!MapInfo.IsMap(sceneName)) return;
            SpawnAvatars();
            if (Continuous) StartContinuous();
            else StartRound();
            CheckTeams(ulong.MaxValue); // someone may have left while the map was loading
        }

        void SpawnAvatars()
        {
            var prefab = GSResources.I.avatarPrefab;
            int[] idx = new int[2];
            // deathmatch: every avatar is its own team (2, 3, 4...), so nobody is anyone's teammate
            int ffaTeam = 2;
            foreach (var s in PlayerSession.All)
            {
                if (s == null || !s.IsSpawned) continue;
                int side = s.team.Value;
                Vector3 pos = SpawnSlot(side, idx[side]++, out Quaternion rot0);
                var go = Instantiate(prefab, pos, rot0);
                go.GetComponent<PlayerAvatar>().team.Value = FreeForAll ? ffaTeam++ : s.team.Value;
                go.GetComponent<NetworkObject>().SpawnWithOwnership(s.OwnerClientId, true);
            }

            // Bots: avatars owned by the host, driven by BotBrain.
            int total = botsTeam0.Value + botsTeam1.Value;
            if (total == 0) return;
            BotNav.EnsureBuilt();
            int nameIdx = Random.Range(0, BotNames.Length);
            for (int t = 0; t < 2; t++)
            {
                int count = t == 0 ? botsTeam0.Value : botsTeam1.Value;
                for (int i = 0; i < count; i++)
                {
                    int side = FreeForAll ? i % 2 : t;
                    Vector3 pos = SpawnSlot(side, idx[side]++, out Quaternion rotB);
                    var go = Instantiate(prefab, pos, rotB);
                    var av = go.GetComponent<PlayerAvatar>();
                    av.team.Value = FreeForAll ? ffaTeam++ : t;
                    av.isBot.Value = true;
                    av.botSkill.Value = botSkill.Value;
                    av.botName.Value = Str.Fixed32(BotNames[nameIdx++ % BotNames.Length]);
                    go.GetComponent<NetworkObject>().Spawn(true);
                }
            }
        }

        /// <summary>
        /// The i-th spawn position of a side. Maps have 2 spawn points per side; extra players (up to 5x5)
        /// are placed in rows beside them so nobody spawns inside someone else.
        /// </summary>
        /// <summary>
        /// Server: puts a player who fell off the map outside the live phase back on a free spawn spot (freeze time and
        /// round end do not kill or count deaths).
        /// </summary>
        public void ServerReturnToSpawn(PlayerAvatar av)
        {
            if (!IsServer || av == null) return;
            Vector3 pos;
            Quaternion rot;
            if (Continuous) pos = ChooseSpawn(av, recentSpawns, out rot, CurrentPhase == MatchPhase.Freeze);
            else
            {
                int side = av.team.Value ^ (swapped.Value ? 1 : 0);
                pos = SpawnSlot(side, 0, out rot);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 p = SpawnSlot(side, i, out Quaternion r);
                    bool blocked = false;
                    foreach (var o in PlayerAvatar.All)
                        if (o != null && o != av && o.IsSpawned && o.alive.Value && Vector3.Distance(o.transform.position, p) < 1.2f) { blocked = true; break; }
                    if (!blocked) { pos = p; rot = r; break; }
                }
            }
            av.ServerRevive(pos, rot, mapSeed.Value);
        }

        static Vector3 SpawnSlot(int side, int i, out Quaternion rot)
        {
            var lapso = LapsoTemporalMap.Instance;
            if (lapso != null) return lapso.SpawnPose(side, i, out rot); // side 0 on the big island of n1, side 1 on n-1
            var pts = SpawnPoint.ForSide(side);
            if (pts.Count == 0) { rot = Quaternion.identity; return Vector3.up * 2f; }
            var p = pts[i % pts.Count];
            rot = Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f);
            int ring = i / pts.Count;
            if (ring == 0) return p.transform.position;
            float sideOff = (ring % 2 == 1 ? 1f : -1f) * ((ring + 1) / 2) * 1.3f;
            Vector3 pos = p.transform.position + p.transform.right * sideOff - p.transform.forward * 1.1f;
            return pos + Vector3.up * 0.05f;
        }

        struct Cand { public Vector3 pos; public Quaternion rot; }

        /// <summary>
        /// Continuous modes: where a player (re)spawns. Candidates are the map's spawn points (deathmatch: every point;
        /// teams: their own side's plus the neutral ones), plus rows beside them when a map has few. A spot counts as
        /// safe once the nearest living enemy is SafeSpawnDist away; among safe spots, teams prefer the one nearest
        /// to a teammate (back into the fight on big maps) and deathmatch picks at random.
        /// </summary>
        const float SafeSpawnDist = 32f;

        // reused by ChooseSpawn / TickContinuous so respawns allocate nothing
        readonly List<Cand> cands = new List<Cand>(64);
        readonly List<SpawnPoint> spawnPts = new List<SpawnPoint>(32);
        readonly List<KeyValuePair<float, int>> scored = new List<KeyValuePair<float, int>>(64);
        readonly List<PlayerAvatar> goneAvatars = new List<PlayerAvatar>();
        // Spots handed out in the last moments: a revived human only moves there after the TeleportRpc round trip,
        // so two respawns close together must not get the same spot.
        readonly List<Vector3> recentSpawns = new List<Vector3>();
        readonly List<double> recentSpawnAt = new List<double>();
        const double RecentSpawnHold = 1.5;
        static readonly System.Comparison<KeyValuePair<float, int>> ByScoreDesc = (x, y) => y.Key.CompareTo(x.Key);

        Vector3 ChooseSpawn(PlayerAvatar av, List<Vector3> taken, out Quaternion rot, bool initial = false)
        {
            cands.Clear();
            var lapso = LapsoTemporalMap.Instance;
            int team = av.team.Value;
            if (lapso != null)
            {
                for (int side = 0; side < 2; side++)
                {
                    if (!FreeForAll && side != team) continue;
                    for (int i = 0; i < LapsoLayout.SpawnSlots; i++)
                    {
                        Vector3 p = lapso.SpawnPose(side, i, out Quaternion r);
                        cands.Add(new Cand { pos = p, rot = r });
                    }
                }
            }
            else
            {
                var pts = spawnPts; pts.Clear();
                foreach (var s in SpawnPoint.AllPoints)
                    if (FreeForAll || s.side == team || (s.side > 1 && !initial && Mode != GameMode.Equipe)) pts.Add(s); // the match starts at the bases; team deathmatch always respawns there
                if (pts.Count == 0) pts.AddRange(SpawnPoint.AllPoints);
                int rings = pts.Count >= 8 ? 1 : 3;
                foreach (var p in pts)
                    for (int ring = 0; ring < rings; ring++)
                    {
                        Vector3 pos = p.transform.position;
                        if (ring > 0)
                        {
                            float sideOff = (ring % 2 == 1 ? 1f : -1f) * ((ring + 1) / 2) * 1.3f;
                            pos += p.transform.right * sideOff - p.transform.forward * 1.1f + Vector3.up * 0.05f;
                        }
                        cands.Add(new Cand { pos = pos, rot = Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f) });
                    }
            }
            if (cands.Count == 0) { rot = Quaternion.identity; return Vector3.up * 2f; }

            scored.Clear();
            for (int c = 0; c < cands.Count; c++)
            {
                Vector3 p = cands[c].pos;
                float nearestEnemy = 500f, nearestAlly = 500f;
                bool blocked = false;
                foreach (var o in PlayerAvatar.All)
                {
                    if (o == null || o == av || !o.IsSpawned || !o.alive.Value) continue;
                    float d = Vector3.Distance(o.transform.position, p);
                    if (d < 1.2f) blocked = true;
                    if (o.team.Value != team) nearestEnemy = Mathf.Min(nearestEnemy, d);
                    else nearestAlly = Mathf.Min(nearestAlly, d);
                }
                foreach (var tp in taken)
                {
                    float d = Vector3.Distance(tp, p);
                    if (d < 1.2f) blocked = true;
                    if (FreeForAll) nearestEnemy = Mathf.Min(nearestEnemy, d);
                }
                if (blocked) continue;
                float score = Mathf.Min(nearestEnemy, SafeSpawnDist) * 10f + (FreeForAll ? Random.value * 40f : Random.value * 4f - Mathf.Min(nearestAlly, 150f) * 0.5f);
                scored.Add(new KeyValuePair<float, int>(score, c));
            }
            if (scored.Count == 0) { int any = Random.Range(0, cands.Count); rot = cands[any].rot; return cands[any].pos; }
            scored.Sort(ByScoreDesc);
            int pick = scored[Random.Range(0, Mathf.Min(3, scored.Count))].Value;
            rot = cands[pick].rot;
            return cands[pick].pos;
        }

        // ---------------- flow (server) ----------------

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            var ph = CurrentPhase;
            if (ph == MatchPhase.Live)
            {
                if (Continuous) TickContinuous(Time.deltaTime);
                else CheckElimination();
            }
            if (!InMatch || NetTime < phaseEnd.Value) return;
            switch (CurrentPhase)
            {
                case MatchPhase.Freeze:
                    SetPhase(MatchPhase.Live, Continuous ? MatchTime : RoundTime);
                    GoRpc();
                    break;
                case MatchPhase.Live:
                    if (Continuous) EndContinuousTimeout();
                    else EndRoundTimeout();
                    break;
                case MatchPhase.RoundEnd:
                    if (matchWinner.Value >= 0) SetPhase(MatchPhase.MatchEnd, MatchEndTime);
                    else StartRound();
                    break;
                case MatchPhase.MatchEnd:
                    ServerReturnToLobby();
                    break;
            }
        }

        void SetPhase(MatchPhase p, float duration)
        {
            phase.Value = (byte)p;
            phaseEnd.Value = NetTime + duration;
        }

        void StartRound()
        {
            round.Value++;
            bool halftime = round.Value == HalfRounds + 1;
            if (halftime)
            {
                swapped.Value = true;
                sideBestUps = 0; // the second side races for its own play
                mapSeed.Value = Random.Range(1, int.MaxValue); // new islands after the side swap
            }
            var lapso = LapsoTemporalMap.Instance;
            if (lapso != null && lapso.Seed != mapSeed.Value) lapso.Rebuild(mapSeed.Value);
            roundWinner.Value = -1;
            takenBots.Clear();
            int[] idx = new int[2];
            foreach (var av in PlayerAvatar.All)
            {
                if (av == null || !av.IsSpawned) continue;
                int side = av.team.Value ^ (swapped.Value ? 1 : 0);
                Vector3 pos = SpawnSlot(side, idx[side]++, out Quaternion rot);
                av.ServerRevive(pos, rot, mapSeed.Value);
            }
            // the side swap is a little longer: the play of the side is shown to everyone during it
            SetPhase(MatchPhase.Freeze, halftime ? FirstFreezeTime + 2f : round.Value == 1 ? FirstFreezeTime : FreezeTime);
            RoundStartRpc(round.Value, halftime);
        }

        /// <summary>Continuous modes: everyone placed, a 10 s preparation, then one long live phase with respawns.</summary>
        void StartContinuous()
        {
            round.Value = 1;
            var lapso = LapsoTemporalMap.Instance;
            if (lapso != null && lapso.Seed != mapSeed.Value) lapso.Rebuild(mapSeed.Value);
            deadSince.Clear();
            respawnShown.Clear();
            takenBots.Clear();
            pointClock = 0f;
            int nz = Mode == GameMode.Conquista ? ConquestZone.Count : 0;
            for (int i = 0; i < 4; i++) { capture[i] = 0f; owner[i] = -1; }
            zones.Value = ZoneNet.Empty(nz);
            recentSpawns.Clear();
            recentSpawnAt.Clear();
            var taken = new List<Vector3>();
            foreach (var av in PlayerAvatar.All)
            {
                if (av == null || !av.IsSpawned) continue;
                Vector3 pos = ChooseSpawn(av, taken, out Quaternion rot, true);
                taken.Add(pos);
                av.ServerRevive(pos, rot, mapSeed.Value);
            }
            SetPhase(MatchPhase.Freeze, FirstFreezeTime);
            RoundStartRpc(0, false);
        }

        void TickContinuous(float dt)
        {
            // respawns
            var gone = goneAvatars; gone.Clear();
            foreach (var kv in deadSince) if (kv.Key == null || !kv.Key.IsSpawned) gone.Add(kv.Key);
            for (int i = recentSpawnAt.Count - 1; i >= 0; i--)
                if (NetTime - recentSpawnAt[i] > RecentSpawnHold) { recentSpawnAt.RemoveAt(i); recentSpawns.RemoveAt(i); }
            foreach (var g in gone) { deadSince.Remove(g); respawnShown.Remove(g); }
            ReleaseOrphanBots();
            foreach (var av in PlayerAvatar.All)
            {
                if (av == null || !av.IsSpawned) continue;
                if (av.alive.Value) { deadSince.Remove(av); continue; }
                if (takenBots.ContainsKey(av)) continue; // a player is in this bot's body
                if (!deadSince.TryGetValue(av, out double t))
                {
                    deadSince[av] = NetTime;
                    continue;
                }
                double dead = NetTime - t;
                bool hold = av.holdRespawn.Value && dead < RespawnHoldMax;
                if (dead < RespawnDelay || hold) continue;
                Vector3 pos = ChooseSpawn(av, recentSpawns, out Quaternion rot);
                recentSpawns.Add(pos);
                recentSpawnAt.Add(NetTime);
                deadSince.Remove(av);
                av.ServerRevive(pos, rot, mapSeed.Value, Mode == GameMode.Equipe); // team deathmatch: spawn protection
            }
            foreach (var av in PlayerAvatar.All)
                if (av != null && av.IsSpawned) av.ServerTickShield(NetTime);

            if (Mode == GameMode.Conquista) TickZones(dt);

            // score limit
            int limit = ScoreLimit;
            if (FreeForAll)
            {
                var lead = LeaderAvatar(out int kills, out _);
                if (kills >= limit) EndContinuous(WinnerPlayer, lead);
            }
            else if (scoreA.Value >= limit || scoreB.Value >= limit)
                EndContinuous(scoreA.Value == scoreB.Value ? WinnerDraw : scoreA.Value > scoreB.Value ? (sbyte)0 : (sbyte)1, null);
        }

        void TickZones(float dt)
        {
            var z = zones.Value;
            int n = z.count;
            bool changed = false;
            int own0 = 0, own1 = 0;
            int main = ConquestZone.MainIndex;
            for (int i = 0; i < n; i++)
            {
                if (i != main) continue; // one point per map
                var zone = ConquestZone.Get(i);
                if (zone == null) continue;
                int in0 = 0, in1 = 0;
                foreach (var av in PlayerAvatar.All)
                {
                    if (av == null || !av.IsSpawned || !av.alive.Value) continue;
                    if (!zone.Contains(av.move != null ? av.move.Center : av.transform.position)) continue;
                    if (av.team.Value == 0) in0++; else if (av.team.Value == 1) in1++;
                }
                float c = capture[i];
                int o = owner[i];
                if (in0 > 0 && in1 == 0 || in1 > 0 && in0 == 0)
                {
                    int team = in0 > 0 ? 0 : 1;
                    float dir = team == 0 ? -1f : 1f;
                    float speed = Mathf.Min(1f + 0.35f * ((in0 + in1) - 1), 2f) / ConquestZone.CaptureTime;
                    c = Mathf.Clamp(c + dir * speed * dt, -1f, 1f);
                    if (o >= 0 && o != team && (o == 0 ? c >= 0f : c <= 0f)) { o = -1; NeutralizedRpc(i, team); } // neutralized
                    if (o != team && Mathf.Abs(c) >= 1f) { o = team; CapturedRpc(i, team); }
                }
                else if (in0 == 0 && in1 == 0 && o >= 0)
                {
                    // nobody there: an interrupted take slowly fades back to the owner
                    c = Mathf.MoveTowards(c, o == 0 ? -1f : 1f, dt / (ConquestZone.CaptureTime * 2f));
                }
                else if (in0 == 0 && in1 == 0 && o < 0)
                    c = Mathf.MoveTowards(c, 0f, dt / (ConquestZone.CaptureTime * 2f));
                capture[i] = c;
                owner[i] = o;
                if (o == 0) own0++; else if (o == 1) own1++;
                int ci = Mathf.RoundToInt(c * 100f);
                if (z.Owner(i) != o || z.Capture(i) != ci) { z.Set(i, o, ci); changed = true; }
            }
            if (changed) zones.Value = z;

            pointClock += dt;
            while (pointClock >= 1f)
            {
                pointClock -= 1f;
                if (own0 > 0) scoreA.Value += own0;
                if (own1 > 0) scoreB.Value += own1;
            }
        }

        /// <summary>Deathmatch leader: most kills (bots included).</summary>
        public static void Leader(out string name, out int kills, out bool tie)
        {
            var lead = LeaderAvatar(out kills, out tie);
            name = lead != null ? lead.DisplayName : "";
        }

        /// <summary>Deathmatch leader without building its name (the host checks this every frame).</summary>
        public static PlayerAvatar LeaderAvatar(out int kills, out bool tie)
        {
            PlayerAvatar lead = null;
            kills = -1;
            tie = false;
            foreach (var av in PlayerAvatar.All)
            {
                if (av == null || !av.IsSpawned) continue;
                int k = av.IsBot ? av.botKills.Value : av.Session != null ? av.Session.kills.Value : 0;
                if (k > kills) { kills = k; lead = av; tie = false; }
                else if (k == kills) tie = true;
            }
            kills = Mathf.Max(0, kills);
            return lead;
        }

        void EndContinuousTimeout()
        {
            if (FreeForAll)
            {
                var lead = LeaderAvatar(out _, out bool tie);
                EndContinuous(tie ? WinnerDraw : WinnerPlayer, tie ? null : lead);
            }
            else EndContinuous(scoreA.Value == scoreB.Value ? WinnerDraw : scoreA.Value > scoreB.Value ? (sbyte)0 : (sbyte)1, null);
        }

        void EndContinuous(sbyte winner, PlayerAvatar lead)
        {
            string name = lead != null ? lead.DisplayName : "";
            matchWinner.Value = winner;
            winnerName.Value = Str.Fixed32(name);
            SetPhase(MatchPhase.MatchEnd, MatchEndTime);
            MatchEndRpc(winner, Str.Fixed32(name), lead != null ? lead.NetworkObjectId : ulong.MaxValue);
        }

        void CountAlive(out int aAlive, out int bAlive, out int aTotal, out int bTotal, out int aHp, out int bHp)
        {
            aAlive = bAlive = aTotal = bTotal = aHp = bHp = 0;
            foreach (var av in PlayerAvatar.All)
            {
                if (av == null || !av.IsSpawned) continue;
                bool alive = av.alive.Value;
                if (av.team.Value == 0) { aTotal++; if (alive) { aAlive++; aHp += av.health.Value; } }
                else { bTotal++; if (alive) { bAlive++; bHp += av.health.Value; } }
            }
        }

        void CheckElimination()
        {
            CountAlive(out int aA, out int bA, out int aT, out int bT, out _, out _);
            if (aT + bT == 0) return;
            if (aT == 0 || bT == 0)
            {
                if (aA + bA == 0) EndRound(-1); // solo practice: round ends when you die
                return;
            }
            if (aA == 0 && bA == 0) EndRound(-1);
            else if (aA == 0) EndRound(1);
            else if (bA == 0) EndRound(0);
        }

        void EndRoundTimeout()
        {
            CountAlive(out int aA, out int bA, out _, out _, out int aHp, out int bHp);
            if (aA != bA) EndRound(aA > bA ? 0 : 1);
            else if (aHp != bHp) EndRound(aHp > bHp ? 0 : 1);
            else EndRound(-1);
        }

        void EndRound(int winner)
        {
            if (winner == 0) scoreA.Value++;
            else if (winner == 1) scoreB.Value++;
            roundWinner.Value = (sbyte)winner;
            if (scoreA.Value >= RoundsToWin) matchWinner.Value = 0;
            else if (scoreB.Value >= RoundsToWin) matchWinner.Value = 1;
            SetPhase(MatchPhase.RoundEnd, RoundEndTime);
            RoundEndRpc(winner, matchWinner.Value);
        }

        public void ServerOnKill(PlayerAvatar attacker, PlayerAvatar victim, int weaponId, bool head, bool wall = false)
        {
            if (victim.IsBot) victim.botDeaths.Value++;
            else if (victim.Session != null) victim.Session.deaths.Value++;
            if (AutoTest.Requested)
                Debug.Log("[GrappleStrike] kill: " + (attacker != null ? attacker.DisplayName : "-") + " -> " + victim.DisplayName + " weapon=" + weaponId + " at " + victim.transform.position.ToString("0") + " t=" + Time.time.ToString("0"));
            if (attacker != null && attacker != victim)
            {
                if (attacker.IsBot) attacker.botKills.Value++;
                else if (attacker.Session != null) attacker.Session.kills.Value++;
                // team deathmatch: every kill is a point for the killer's team
                if (Mode == GameMode.Equipe && CurrentPhase == MatchPhase.Live && attacker.team.Value != victim.team.Value)
                {
                    if (attacker.team.Value == 0) scoreA.Value++;
                    else if (attacker.team.Value == 1) scoreB.Value++;
                }
            }
            if (Continuous) { deadSince[victim] = NetTime; respawnShown[victim] = NetTime + RespawnDelay; }
            // a player who had taken over a bot died: the bot comes back on its own (continuous modes: after the same delay)
            PlayerAvatar freed = null;
            foreach (var kv in takenBots) if (kv.Value == victim) { freed = kv.Key; break; }
            if (freed != null)
            {
                takenBots.Remove(freed);
                freed.takenBy.Value = default;
                if (Continuous) deadSince[freed] = NetTime;
            }
            ServerHighlight(attacker, victim, weaponId);
            string an = attacker != null && attacker != victim ? attacker.DisplayName : "";
            int at = attacker != null ? attacker.team.Value : -1;
            // no killer (fall, out of the map): no name in the feed (Fixed32 would turn "" into "Jogador")
            KillFeedRpc(an.Length > 0 ? Str.Fixed32(an) : default, Str.Fixed32(victim.DisplayName), at, victim.team.Value, weaponId, head, wall);
            if (Continuous) RespawnTimerRpc(victim.NetworkObjectId, (float)RespawnDelay);
        }

        // ---------------- play of the match (JOGADA DA PARTIDA) ----------------
        // The kill made at the highest movement speed, of each side (elimination) and of the whole match. The host only
        // says which kill it is; every machine keeps its own footage of it (KillReplay) and shows it at the side swap
        // and at the end of the match.
        int sideBestUps, matchBestUps;

        void ServerHighlight(PlayerAvatar attacker, PlayerAvatar victim, int weaponId)
        {
            if (attacker == null || victim == null || attacker == victim || CurrentPhase != MatchPhase.Live) return;
            if (!FreeForAll && attacker.team.Value == victim.team.Value) return;
            Vector3 v = attacker.visuals != null ? attacker.visuals.Velocity : Vector3.zero;
            v -= Vector3.Project(v, attacker.transform.up); // horizontal in the player's own frame (gravity turns on Lapso)
            float mps = Mathf.Max(v.magnitude, attacker.move != null ? attacker.move.HorizontalSpeed : 0f);
            int ups = Mathf.RoundToInt(mps / SourceMovement.U);
            bool side = !Continuous && ups > sideBestUps;
            bool match = ups > matchBestUps;
            if (!side && !match) return;
            if (side) sideBestUps = ups;
            if (match) matchBestUps = ups;
            if (AutoTest.Requested) Debug.Log("[GrappleStrike] highlight: " + attacker.DisplayName + " " + ups + " u/s side=" + side + " match=" + match);
            HighlightRpc(attacker.NetworkObjectId, Str.Fixed32(attacker.DisplayName), ups, weaponId, side, match);
        }

        [Rpc(SendTo.Everyone)]
        void HighlightRpc(ulong killerId, FixedString32Bytes killer, int ups, int weaponId, bool side, bool match)
        {
            if (KillReplay.Instance != null) KillReplay.Instance.OnHighlightKill(killerId, killer.ToString(), ups, weaponId, side, match);
        }

        static void ShowHighlight(bool match)
        {
            if (KillReplay.Instance != null) KillReplay.Instance.PlayHighlight(match);
        }

        /// <summary>
        /// Server: a dead player takes over a living bot of their own team (E, like CS), in every mode. The bot steps out
        /// quietly and the player comes back in its place with its health, weapons and ammo; in the respawn modes this
        /// replaces the wait. The bot stays out until that player dies.
        /// </summary>
        public void ServerTakeOver(PlayerAvatar player, PlayerAvatar bot)
        {
            if (!IsServer || player == null || bot == null || !player.IsSpawned || !bot.IsSpawned) return;
            if (CurrentPhase != MatchPhase.Live && CurrentPhase != MatchPhase.Freeze) return;
            if (!CanTakeOver(player, bot)) return;
            bot.ServerStepOutForTakeover(player.DisplayName);
            takenBots[bot] = player;
            deadSince.Remove(bot);
            deadSince.Remove(player);
            respawnShown.Remove(player);
            player.ServerTakeOverBody(bot);
        }

        /// <summary>Whether this dead player may take over that bot right now (also used by the HUD hint).</summary>
        public static bool CanTakeOver(PlayerAvatar player, PlayerAvatar bot)
        {
            if (player == null || bot == null || player.IsBot || player.alive.Value) return false;
            if (!bot.IsBot || !bot.alive.Value || bot.team.Value != player.team.Value) return false;
            return bot.takenBy.Value.Length == 0;
        }

        /// <summary>A player who took over a bot left the match: the bot is free to come back.</summary>
        void ReleaseOrphanBots()
        {
            List<PlayerAvatar> free = null;
            foreach (var kv in takenBots)
                if (kv.Value == null || !kv.Value.IsSpawned) (free ??= new List<PlayerAvatar>()).Add(kv.Key);
            if (free == null) return;
            foreach (var b in free)
            {
                takenBots.Remove(b);
                if (b == null) continue;
                b.takenBy.Value = default;
                if (Continuous) deadSince[b] = NetTime;
            }
        }

        void OnClientLeft(ulong clientId)
        {
            CheckTeams(clientId);
        }

        /// <summary>A team whose humans all left forfeits; nobody left at all goes back to the lobby.</summary>
        void CheckTeams(ulong clientId)
        {
            if (!InMatch || CurrentPhase == MatchPhase.MatchEnd) return;
            // Count connected sessions per team, excluding the leaver (its objects may not be despawned yet).
            int a = 0, b = 0;
            foreach (var s in PlayerSession.All)
            {
                if (s == null || s.OwnerClientId == clientId) continue;
                if (s.team.Value == 0) a++; else b++;
            }
            if (FreeForAll)
            {
                if (a + b == 0) ServerReturnToLobby();
                return;
            }
            if (a + b == 0) { ServerReturnToLobby(); return; }
            // a team whose humans all left forfeits, unless it has bots to keep playing
            if (a > 0 && b == 0 && startedWithHumans[1] && botsTeam1.Value == 0) Forfeit(0);
            else if (b > 0 && a == 0 && startedWithHumans[0] && botsTeam0.Value == 0) Forfeit(1);
        }

        void Forfeit(int winner)
        {
            matchWinner.Value = (sbyte)winner;
            SetPhase(MatchPhase.MatchEnd, MatchEndTime);
            RoundEndRpc(winner, winner);
        }

        /// <summary>Text for the winner of the match (end screen).</summary>
        public string WinnerText()
        {
            int w = matchWinner.Value;
            if (w == WinnerDraw) return Loc.T("EMPATE");
            if (w == WinnerPlayer) return winnerName.Value.ToString() + Loc.T(" VENCEU O MATA-MATA");
            if (w == 0 || w == 1) return AvatarVisuals.TeamName(w) + Loc.T(" VENCERAM A PARTIDA");
            return "";
        }

        // ---------------- client notifications ----------------

        [Rpc(SendTo.Everyone)]
        void RoundStartRpc(int r, bool halftime)
        {
            Effects.ClearCorpses();
            AudioPool.Play2D("round_start", 0.5f, 0f);
            if (r == 0)
            {
                string goal = FreeForAll ? ScoreLimit + Loc.T(" abates vencem")
                    : Mode == GameMode.Equipe ? ScoreLimit + Loc.T(" abates do time vencem")
                    : ScoreLimit + Loc.T(" pontos vencem  •  segure o ponto");
                GameUI.Announce(Loc.T(ModeNames[(int)Mode]).ToUpperInvariant(), goal + Loc.T("  •  armas [B]"), 3f);
                if (GameUI.I != null) GameUI.I.OpenLoadoutAuto();
                return;
            }
            string sub = halftime ? Loc.T("TROCA DE LADOS") : Loc.T("Escolha suas armas [B]");
            GameUI.Announce(Loc.T("ROUND ") + r, sub, 2.5f);
            if (halftime) ShowHighlight(false);
            if (GameUI.I != null && r == 1) GameUI.I.OpenLoadoutAuto();
        }

        [Rpc(SendTo.Everyone)]
        void GoRpc()
        {
            AudioPool.Play2D("beep", 0.6f, 0f);
            GameUI.Announce(Loc.T("VALENDO!"), "", 1.2f);
        }

        [Rpc(SendTo.Everyone)]
        void RoundEndRpc(int winner, int matchWin)
        {
            var me = PlayerSession.Local;
            int myTeam = me != null ? me.team.Value : -1;
            if (winner >= 0) AudioPool.Play2D(winner == myTeam ? "win" : "lose", 0.6f, 0f);
            string big = winner < 0 ? Loc.T("EMPATE") : AvatarVisuals.TeamName(winner) + Loc.T(" VENCEM O ROUND");
            string sub = matchWin >= 0 ? AvatarVisuals.TeamName(matchWin) + Loc.T(" VENCEM A PARTIDA!") : "";
            GameUI.Announce(big, sub, 4f);
            if (matchWin >= 0) ShowHighlight(true);
        }

        [Rpc(SendTo.Everyone)]
        void MatchEndRpc(sbyte winner, FixedString32Bytes name, ulong winnerId)
        {
            var mine = PlayerAvatar.Local;
            // by object id: two players can share a name
            bool won = winner == WinnerPlayer ? mine != null && mine.NetworkObjectId == winnerId
                : (winner == 0 || winner == 1) && mine != null && mine.team.Value == winner;
            AudioPool.Play2D(winner == WinnerDraw ? "lose" : won ? "win" : "lose", 0.6f, 0f);
            string big = winner == WinnerDraw ? Loc.T("EMPATE") : winner == WinnerPlayer ? name.ToString() + Loc.T(" VENCEU!") : AvatarVisuals.TeamName(winner) + Loc.T(" VENCERAM!");
            GameUI.Announce(big, Loc.T("Fim da partida"), 5f);
            ShowHighlight(true);
        }

        [Rpc(SendTo.Everyone)]
        void RespawnTimerRpc(ulong avatarId, float seconds)
        {
            if (IsServer) return;
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(avatarId, out var no))
            {
                var av = no.GetComponent<PlayerAvatar>();
                if (av != null) respawnShown[av] = NetTime + seconds;
            }
        }

        [Rpc(SendTo.Everyone)]
        void CapturedRpc(int zone, int team)
        {
            var me = PlayerAvatar.Local;
            bool mine = me != null && me.team.Value == team;
            AudioPool.Play2D(mine ? "win" : "lose", 0.35f, 0f);
            GameUI.Announce(Loc.T("ZONA ") + (char)('A' + zone) + (mine ? Loc.T(" CONQUISTADA") : Loc.T(" PERDIDA")), AvatarVisuals.TeamName(team) + Loc.T(" tomaram a zona"), 2f);
        }

        [Rpc(SendTo.Everyone)]
        void NeutralizedRpc(int zone, int team)
        {
            GameUI.Announce(Loc.T("ZONA ") + (char)('A' + zone) + Loc.T(" NEUTRALIZADA"), "", 1.4f);
        }

        [Rpc(SendTo.Everyone)]
        void KillFeedRpc(FixedString32Bytes attacker, FixedString32Bytes victim, int attackerTeam, int victimTeam, int weaponId, bool head, bool wall)
        {
            GameUI.AddKill(attacker.ToString(), victim.ToString(), attackerTeam, victimTeam, weaponId, head, wall);
        }
    }
}

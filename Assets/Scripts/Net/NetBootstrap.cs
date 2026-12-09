using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Owns the NetworkManager and the two P2P connection paths:
    ///  - Online: Unity Relay via Multiplayer Services sessions (room code, NAT traversal, host = player).
    ///  - Direct: host listens on a UDP port, others join by IP (LAN, port forwarding, Radmin/ZeroTier...).
    /// </summary>
    public class NetBootstrap : MonoBehaviour
    {
        public static NetBootstrap I;
        public const int MaxPlayers = GameState.MaxTeamSize * 2;

        /// <summary>Web: the PC host listens by WebSocket so browsers (the WebGL build served from this PC) can join.</summary>
        public enum ConnMode { None, Relay, Direct, Steam, Offline, Web }
        /// <summary>Port of the WebSocket host (HOSPEDAR NA REDE) and of the web page server (Tools/serve-web.ps1).</summary>
        public const ushort WebPort = 7777, PagePort = 8080;
        public static bool IsBrowser => Application.platform == RuntimePlatform.WebGLPlayer;
        public bool Offline => Mode == ConnMode.Offline;
        /// <summary>Reopens the offline lobby when the menu comes back (after EXPLORAR).</summary>
        public bool ReopenOffline;

        public NetworkManager Net { get; private set; }
        public ConnMode Mode { get; private set; }
        public string Status = "";
        public bool Busy;
        public string RoomCode = "";
        public string DirectInfo = "";
        public bool PracticeStart;
        public int PracticeMap;
        public int PracticeBotEnemies, PracticeBotAllies, PracticeBotSkill = 1;
        public int PracticeRoundsToWin = 5, PracticeRoundTime = 105;
        /// <summary>Practice game mode (GameMode); score limit 0 = the mode default.</summary>
        public int PracticeMode, PracticeScoreLimit, PracticeMinutes = 10;

        UnityTransport utp;
        SteamTransport steamTransport;
        LocalTransport localTransport;
        ISession session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("[GrappleStrike]");
            DontDestroyOnLoad(go);
            I = go.AddComponent<NetBootstrap>();
            go.AddComponent<GameUI>();
            go.AddComponent<SteamLobby>();
            go.AddComponent<LobbyPreview>();
            PerfMonitor.Attach(go);
            AutoTest.TryStart(go);
            if (!AutoTest.Requested || AutoTest.Has("-gs-intro")) IntroSequence.Begin(go);
        }

        void Awake()
        {
            I = this;
            Application.runInBackground = true;
            Application.targetFrameRate = IsBrowser ? -1 : 300; // the browser paces frames itself
            GameSettings.ApplyGraphics();
            AudioListener.volume = GameSettings.Volume;
            // always a borderless window covering the whole screen (tests may still ask for a window with -screen-fullscreen 0)
            if (!Application.isEditor && !IsBrowser && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-fullscreen") < 0)
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            Layers.ApplyCollisionMatrix();
            CreateNetworkManager();
        }

        void CreateNetworkManager()
        {
            var res = GSResources.I;
            if (res == null)
            {
                Status = Loc.T("GSResources não encontrado. Rode o menu GrappleStrike > Rebuild Everything no editor.");
                Debug.LogError(Status);
                return;
            }
            var go = new GameObject("NetworkManager");
            go.SetActive(false);
            DontDestroyOnLoad(go);
            utp = go.AddComponent<UnityTransport>();
            steamTransport = go.AddComponent<SteamTransport>();
            localTransport = go.AddComponent<LocalTransport>();
            Net = go.AddComponent<NetworkManager>();
            Net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                PlayerPrefab = res.sessionPrefab,
                TickRate = 60,
                ConnectionApproval = true,
                EnableSceneManagement = true,
                ClientConnectionBufferTimeout = 15,
            };
            foreach (var p in new[] { res.sessionPrefab, res.avatarPrefab, res.gameStatePrefab })
                Net.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = p });
            go.SetActive(true);
            Net.ConnectionApprovalCallback = Approve;
            Net.OnServerStarted += OnServerStarted;
            Net.OnClientConnectedCallback += OnClientConnected;
            Net.OnClientDisconnectCallback += OnClientDisconnected;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse resp)
        {
            bool isHost = req.ClientNetworkId == NetworkManager.ServerClientId;
            var gs = GameState.Instance;
            resp.CreatePlayerObject = true;
            resp.Pending = false;
            if (!isHost && gs != null && gs.CurrentPhase != MatchPhase.Lobby)
            {
                resp.Approved = false;
                resp.Reason = Loc.T("Partida em andamento. Tente quando voltarem ao lobby.");
                return;
            }
            if (!isHost && Mode == ConnMode.Offline)
            {
                resp.Approved = false;
                resp.Reason = Loc.T("Partida offline.");
                return;
            }
            if (!isHost && Net.ConnectedClientsIds.Count >= MaxPlayers)
            {
                resp.Approved = false;
                resp.Reason = Loc.T("Sala cheia.");
                return;
            }
            resp.Approved = true;
        }

        void OnServerStarted()
        {
            var go = Instantiate(GSResources.I.gameStatePrefab);
            go.GetComponent<NetworkObject>().Spawn(false);
            if (PracticeStart || Mode == ConnMode.Offline)
            {
                bool start = PracticeStart;
                PracticeStart = false;
                StartCoroutine(StartPracticeNextFrame(start));
            }
        }

        /// <summary>Offline lobby: keeps its settings for the next time (and for coming back from EXPLORAR).</summary>
        public void SaveOfflineSettings(GameState gs)
        {
            if (gs == null) return;
            PracticeMap = gs.mapIndex.Value;
            PracticeMode = gs.mode.Value;
            PracticeBotSkill = gs.botSkill.Value;
            var me = PlayerSession.Local;
            PracticeTeam = me != null ? me.team.Value : 0;
            PracticeBots0 = gs.botsTeam0.Value;
            PracticeBots1 = gs.botsTeam1.Value;
            PracticeRoundsToWin = gs.roundsToWin.Value;
            PracticeRoundTime = gs.roundTime.Value;
            PracticeScoreLimit = gs.scoreLimit.Value;
            PracticeMinutes = gs.matchMinutes.Value;
            OfflineSaved = true;
        }
        public int PracticeTeam, PracticeBots0, PracticeBots1 = 4;
        public bool OfflineSaved;

        IEnumerator StartPracticeNextFrame(bool start)
        {
            yield return null;
            yield return null;
            var gs = GameState.Instance;
            if (gs == null) yield break;
            if (!start)
            {
                // offline lobby: last settings (or defaults), bots counted per team, nothing starts by itself
                gs.fixedBotCounts = true;
                var pm0 = (GameMode)Mathf.Clamp(PracticeMode, 0, 3);
                gs.mapIndex.Value = (byte)Mathf.Clamp(PracticeMap, 0, MapInfo.Maps.Length - 1);
                gs.ServerSetMode(pm0);
                gs.botSkill.Value = (byte)Mathf.Clamp(PracticeBotSkill, 0, 2);
                var me0 = PlayerSession.Local;
                int team = Mathf.Clamp(PracticeTeam, 0, 1);
                if (me0 != null) me0.team.Value = team;
                gs.botsTeam0.Value = (byte)Mathf.Clamp(PracticeBots0, 0, GameState.MaxTeamSize - (team == 0 ? 1 : 0));
                gs.botsTeam1.Value = (byte)Mathf.Clamp(PracticeBots1, 0, GameState.MaxTeamSize - (team == 1 ? 1 : 0));
                if (OfflineSaved)
                {
                    gs.roundsToWin.Value = (byte)Mathf.Clamp(PracticeRoundsToWin, GameState.MinRoundsToWin, GameState.MaxRoundsToWin);
                    gs.roundTime.Value = (ushort)Mathf.Clamp(PracticeRoundTime, GameState.MinRoundTime, GameState.MaxRoundTime);
                    if (PracticeScoreLimit > 0) gs.scoreLimit.Value = (ushort)Mathf.Clamp(PracticeScoreLimit, GameState.LimitMin(pm0), GameState.LimitMax(pm0));
                    gs.matchMinutes.Value = (byte)Mathf.Clamp(PracticeMinutes, GameState.MinMinutes, GameState.MaxMinutes);
                }
                yield break;
            }
            gs.mapIndex.Value = (byte)Mathf.Clamp(PracticeMap, 0, MapInfo.Maps.Length - 1);
            // Practice vs bots: the human is on team 0 (FALCÕES), enemy bots on team 1.
            var me = PlayerSession.Local;
            if (me != null) me.team.Value = 0;
            gs.fixedBotCounts = true;
            gs.botSkill.Value = (byte)Mathf.Clamp(PracticeBotSkill, 0, 2);
            var pm = (GameMode)Mathf.Clamp(PracticeMode, 0, 3);
            if (pm == GameMode.MataMata)
            {
                // deathmatch: up to 19 opponents; the lobby teams are just slots there
                int total = Mathf.Clamp(PracticeBotEnemies, 0, 2 * GameState.MaxTeamSize - 1);
                gs.botsTeam1.Value = (byte)Mathf.Min(total, GameState.MaxTeamSize);
                gs.botsTeam0.Value = (byte)(total - gs.botsTeam1.Value);
            }
            else
            {
                gs.botsTeam0.Value = (byte)Mathf.Clamp(PracticeBotAllies, 0, GameState.MaxTeamSize - 1);
                gs.botsTeam1.Value = (byte)Mathf.Clamp(PracticeBotEnemies, 0, GameState.MaxTeamSize);
            }
            gs.roundsToWin.Value = (byte)Mathf.Clamp(PracticeRoundsToWin, GameState.MinRoundsToWin, GameState.MaxRoundsToWin);
            gs.roundTime.Value = (ushort)Mathf.Clamp(PracticeRoundTime, GameState.MinRoundTime, GameState.MaxRoundTime);
            if (pm == GameMode.Conquista && !MapInfo.Maps[gs.mapIndex.Value].conquest) pm = GameMode.Equipe;
            gs.ServerSetMode(pm);
            if (PracticeScoreLimit > 0) gs.scoreLimit.Value = (ushort)Mathf.Clamp(PracticeScoreLimit, GameState.LimitMin(pm), GameState.LimitMax(pm));
            gs.matchMinutes.Value = (byte)Mathf.Clamp(PracticeMinutes, GameState.MinMinutes, GameState.MaxMinutes);
            gs.ServerStartMatch();
        }

        void OnClientConnected(ulong id)
        {
            if (Net != null && id == Net.LocalClientId)
            {
                Busy = false;
                Status = "";
            }
        }

        void OnClientDisconnected(ulong id)
        {
            if (Net == null || Net.IsServer) return;
            if (id != Net.LocalClientId && id != NetworkManager.ServerClientId) return;
            string reason = Net.DisconnectReason;
            if (string.IsNullOrEmpty(reason))
                reason = Busy && (Mode == ConnMode.Direct || Mode == ConnMode.Web) ? Loc.T("Não foi possível conectar. Confira IP, porta e firewall.")
                       : Busy && Mode == ConnMode.Steam ? Loc.T("Não foi possível conectar ao host pela Steam.")
                       : Loc.T("Desconectado do host.");
            Leave(reason);
        }

        // ---------------- direct IP ----------------

        public void HostDirect(ushort port, bool practice = false)
        {
            if (Busy || Net == null) return;
            Mode = ConnMode.Direct;
            Net.NetworkConfig.NetworkTransport = utp;
            utp.UseWebSockets = false;
            utp.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            DirectInfo = string.Join("  |  ", LocalIPv4()) + "  :" + port;
            PracticeStart = practice;
            if (!Net.StartHost())
            {
                Status = Loc.T("Falha ao hospedar (porta ") + port + Loc.T(" em uso?).");
                Mode = ConnMode.None;
                PracticeStart = false;
            }
            else Status = "";
        }

        /// <summary>CONTRA MÁQUINA: a host with no network at all (<see cref="LocalTransport"/>): no port, nobody else
        /// can join. Works in the browser too. Opens the offline lobby, or starts the practice match right away (autotests).</summary>
        public void HostOffline(bool startNow = false)
        {
            if (Busy || Net == null || Net.IsListening) return;
            Mode = ConnMode.Offline;
            Net.NetworkConfig.NetworkTransport = localTransport;
            DirectInfo = "";
            PracticeStart = startNow;
            if (Net.StartHost()) { Status = ""; return; }
            PracticeStart = false;
            Mode = ConnMode.None;
            Status = Loc.T("Falha ao abrir a partida contra a máquina.");
        }

        // ---------------- web: browsers join a PC host ----------------

        /// <summary>HOSPEDAR NA REDE (PC only): a host that listens by WebSocket on <see cref="WebPort"/>, so the browser
        /// version (served from this PC by Tools/serve-web.ps1) and other PCs of the network can join.</summary>
        public void HostWeb()
        {
            if (Busy || Net == null || IsBrowser) return;
            Mode = ConnMode.Web;
            Net.NetworkConfig.NetworkTransport = utp;
            utp.UseWebSockets = true;
            utp.SetConnectionData("127.0.0.1", WebPort, "0.0.0.0");
            var ips = LocalIPv4();
            DirectInfo = "http://" + ips[0] + ":" + PagePort;
            if (!Net.StartHost())
            {
                Status = Loc.T("Falha ao hospedar (porta ") + WebPort + Loc.T(" em uso?).");
                Mode = ConnMode.None;
            }
            else Status = "";
        }

        /// <summary>ENTRAR NA SALA DO PC: joins a <see cref="HostWeb"/> host by WebSocket (from the browser or a PC).</summary>
        public void JoinWeb(string host)
        {
            if (Busy || Net == null) return;
            host = (host ?? "").Trim();
            if (host.Length == 0) { Status = Loc.T("Digite o IP do PC que hospeda."); return; }
            Mode = ConnMode.Web;
            Net.NetworkConfig.NetworkTransport = utp;
            utp.UseWebSockets = true;
            utp.SetConnectionData(host, WebPort);
            Busy = true;
            Status = Loc.T("Conectando a ") + host + ":" + WebPort + "...";
            if (!Net.StartClient())
            {
                Busy = false;
                Status = Loc.T("Falha ao iniciar o cliente.");
                Mode = ConnMode.None;
            }
        }

        /// <summary>Browser: the PC that served this page (its address bar host), the natural place to join.</summary>
        public static string PageHost()
        {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return "";
            try { return new Uri(url).Host; } catch (Exception) { return ""; }
        }

        /// <summary>Offline lobby → EXPLORAR: closes the local host and flies the map; Esc there comes back to the lobby.</summary>
        public void ExploreFromOffline(string scene, string mapName)
        {
            ReopenOffline = true;
            afterShutdown = () => Spectator.Begin(scene, mapName);
            Leave();
        }
        Action afterShutdown;

        public void JoinDirect(string ip, ushort port)
        {
            if (Busy || Net == null) return;
            Mode = ConnMode.Direct;
            Net.NetworkConfig.NetworkTransport = utp;
            utp.UseWebSockets = false;
            utp.SetConnectionData(ip.Trim(), port);
            Busy = true;
            Status = Loc.T("Conectando a ") + ip + ":" + port + "...";
            if (!Net.StartClient())
            {
                Busy = false;
                Status = Loc.T("Falha ao iniciar o cliente.");
                Mode = ConnMode.None;
            }
        }

        public static List<string> LocalIPv4()
        {
            var list = new List<string>();
            try
            {
                foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)) list.Add(ip.ToString());
            }
            catch (Exception) { }
            if (list.Count == 0) list.Add("127.0.0.1");
            return list;
        }

        // ---------------- Unity Relay ----------------

        async Task EnsureServices()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var opts = new InitializationOptions();
                // Unique profile per process so two instances on the same PC get different player IDs.
                opts.SetProfile("p" + UnityEngine.Random.Range(0, 99999999));
                await UnityServices.InitializeAsync(opts);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async void HostRelay()
        {
            if (Busy || Net == null) return;
            Busy = true;
            Status = Loc.T("Conectando aos serviços Unity...");
            try
            {
                await EnsureServices();
                Status = Loc.T("Criando sala online...");
                Mode = ConnMode.Relay;
                Net.NetworkConfig.NetworkTransport = utp;
                // secure WebSocket on every platform: the browser can only use it, and whoever joins uses the host's protocol
                utp.UseWebSockets = true;
#pragma warning disable CS0618 // the protocol argument is kept by the package for compatibility
                var relay = new RelayNetworkOptions(RelayProtocol.WSS);
#pragma warning restore CS0618
                var options = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork(relay);
                session = await MultiplayerService.Instance.CreateSessionAsync(options);
                RoomCode = session.Code;
                Status = "";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Mode = ConnMode.None;
                Status = Loc.T("Falha ao criar a sala online: ") + Short(e) + Loc.T("\nO projeto precisa estar vinculado ao Unity Cloud com o Relay ativo (veja o README).");
            }
            Busy = false;
        }

        public async void JoinRelay(string code)
        {
            if (Busy || Net == null) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length < 4) { Status = Loc.T("Digite o código da sala."); return; }
            Busy = true;
            Status = Loc.T("Entrando na sala ") + code + "...";
            try
            {
                await EnsureServices();
                Mode = ConnMode.Relay;
                Net.NetworkConfig.NetworkTransport = utp;
                // the joiner's relay data uses its own platform's protocol (WSS in the browser, UDP on desktop); Relay bridges the two
                utp.UseWebSockets = IsBrowser;
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                RoomCode = code;
                Status = Loc.T("Conectando...");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Mode = ConnMode.None;
                Status = Loc.T("Não foi possível entrar: ") + Short(e);
            }
            Busy = false;
        }

        // ---------------- Steam ----------------

        public void HostSteam()
        {
            if (Busy || Net == null) return;
            if (!SteamLobby.TryInit()) { Status = Loc.T("Steam indisponível: ") + SteamLobby.InitError; return; }
            Busy = true;
            Status = Loc.T("Criando lobby na Steam...");
            SteamLobby.I.CreateLobby(ok =>
            {
                Busy = false;
                if (!ok) { Status = Loc.T("Falha ao criar o lobby na Steam."); return; }
                Mode = ConnMode.Steam;
                Net.NetworkConfig.NetworkTransport = steamTransport;
                RoomCode = SteamLobby.I.Code;
                if (!Net.StartHost())
                {
                    Status = Loc.T("Falha ao hospedar pela Steam.");
                    SteamLobby.I.LeaveLobby();
                    Mode = ConnMode.None;
                }
                else Status = "";
            });
        }

        public void JoinSteamLobby(ulong lobbyId)
        {
            if (Net == null || Net.IsServer || Net.IsClient) return;
            if (!SteamLobby.TryInit()) { Status = Loc.T("Steam indisponível: ") + SteamLobby.InitError; return; }
            Busy = true;
            Status = Loc.T("Entrando no lobby Steam...");
            SteamLobby.I.JoinLobby(lobbyId, hostId =>
            {
                Mode = ConnMode.Steam;
                steamTransport.targetSteamId = hostId;
                Net.NetworkConfig.NetworkTransport = steamTransport;
                RoomCode = SteamLobby.I.Code;
                Status = Loc.T("Conectando ao host pela Steam...");
                if (!Net.StartClient())
                {
                    Busy = false;
                    Status = Loc.T("Falha ao iniciar o cliente Steam.");
                    SteamLobby.I.LeaveLobby();
                    Mode = ConnMode.None;
                }
            }, err =>
            {
                Busy = false;
                Status = err;
            });
        }

        /// <summary>ENTRAR: finds the lobby with this 6-digit code and joins it.</summary>
        public void JoinSteamCode(string code)
        {
            if (Busy || Net == null || Net.IsServer || Net.IsClient) return;
            code = (code ?? "").Trim();
            if (code.Length != SteamLobby.CodeLength) { Status = Loc.T("O código da sala tem 6 números."); return; }
            if (!SteamLobby.TryInit()) { Status = Loc.T("Steam indisponível: ") + SteamLobby.InitError; return; }
            Busy = true;
            Status = Loc.T("Procurando a sala ") + code + "...";
            SteamLobby.I.FindByCode(code, id => { Busy = false; JoinSteamLobby(id); }, err => { Busy = false; Status = err; });
        }

        static string Short(Exception e)
        {
            string m = e.InnerException != null ? e.InnerException.Message : e.Message;
            if (m.Length > 140) m = m.Substring(0, 140) + "...";
            return m;
        }

        // ---------------- leave ----------------

        public async void Leave(string reason = null)
        {
            var s = session;
            session = null;
            if (Mode == ConnMode.Offline && GameState.Instance != null && GameState.Instance.IsServer) SaveOfflineSettings(GameState.Instance);
            if (Net != null && (Net.IsServer || Net.IsClient)) Net.Shutdown();
            if (Mode == ConnMode.Steam && SteamLobby.I != null) SteamLobby.I.LeaveLobby();
            Mode = ConnMode.None;
            RoomCode = "";
            DirectInfo = "";
            Busy = false;
            Status = reason ?? "";
            StartCoroutine(ResetAfterShutdown());
            if (s != null)
            {
                try { await s.LeaveAsync(); }
                catch (Exception e) { Debug.LogWarning("Leave session: " + e.Message); }
            }
        }

        IEnumerator ResetAfterShutdown()
        {
            yield return null;
            while (Net != null && Net.ShutdownInProgress) yield return null;
            if (Net != null) Destroy(Net.gameObject);
            Net = null;
            yield return null;
            PlayerSession.All.Clear();
            PlayerSession.Local = null;
            PlayerAvatar.All.Clear();
            PlayerAvatar.Local = null;
            CreateNetworkManager();
            var after = afterShutdown;
            afterShutdown = null;
            if (after != null) after();
            else if (SceneManager.GetActiveScene().name != MapInfo.MenuScene) SceneManager.LoadScene(MapInfo.MenuScene);
        }

        void OnApplicationQuit()
        {
            if (session != null)
            {
                try { session.LeaveAsync(); } catch (Exception) { }
            }
        }
    }
}

#if !UNITY_WEBGL // the browser build has no Steam: see SteamStubs.cs
using System;
using Steamworks;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Steam pairing: initializes Steamworks (AppID 480 "Spacewar" for development), creates friends-only lobbies,
    /// opens the overlay invite dialog and handles "Join game" / invite acceptance from the friends list.
    /// The lobby only exchanges the host SteamID; gameplay traffic goes through <see cref="SteamTransport"/>.
    /// </summary>
    public class SteamLobby : MonoBehaviour
    {
        public const uint DevAppId = 480;
        public static bool Initialized;
        public static string InitError = "";
        public static SteamLobby I;

        public CSteamID Lobby = CSteamID.Nil;
        public bool InLobby => Lobby.IsValid() && Lobby != CSteamID.Nil;

        Callback<GameLobbyJoinRequested_t> joinRequested;
        CallResult<LobbyCreated_t> createdResult;
        CallResult<LobbyEnter_t> enteredResult;
        CallResult<LobbyMatchList_t> listResult;
        ulong pendingLaunchLobby;

        void Awake()
        {
            I = this;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "+connect_lobby") ulong.TryParse(args[i + 1], out pendingLaunchLobby);
            if (pendingLaunchLobby != 0) TryInit();
        }

        public static bool TryInit()
        {
            if (Initialized) return true;
            try
            {
                if (!Packsize.Test()) { InitError = Loc.T("Steamworks.NET: Packsize incorreto para esta plataforma."); return false; }
                if (!DllCheck.Test()) { InitError = Loc.T("steam_api64.dll com versão errada."); return false; }
                var r = SteamAPI.InitEx(out string err);
                Initialized = r == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
                InitError = Initialized ? "" : Loc.T("Steam não iniciou (") + r + Loc.T("). Abra o cliente da Steam e faça login. ") + err;
            }
            catch (DllNotFoundException) { InitError = Loc.T("steam_api64.dll não encontrado."); }
            catch (Exception e) { InitError = e.Message; }
            if (Initialized && I != null) I.SetupCallbacks();
            return Initialized;
        }

        void SetupCallbacks()
        {
            if (joinRequested != null) return;
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(cb => NetBootstrap.I.JoinSteamLobby(cb.m_steamIDLobby.m_SteamID));
            createdResult = CallResult<LobbyCreated_t>.Create();
            enteredResult = CallResult<LobbyEnter_t>.Create();
            listResult = CallResult<LobbyMatchList_t>.Create();
        }

        void Update()
        {
            if (!Initialized) return;
            SteamAPI.RunCallbacks();
            if (pendingLaunchLobby != 0 && NetBootstrap.I != null && NetBootstrap.I.Net != null)
            {
                ulong id = pendingLaunchLobby;
                pendingLaunchLobby = 0;
                NetBootstrap.I.JoinSteamLobby(id);
            }
        }

        public void CreateLobby(Action<bool> done)
        {
            if (!TryInit()) { done(false); return; }
            SetupCallbacks();
            // public so the 6-digit code can be found by search (nobody sees it without typing the code: the list
            // is only ever filtered by game and code); friends still join through invites
            var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, NetBootstrap.MaxPlayers);
            createdResult.Set(call, (res, ioFail) =>
            {
                if (ioFail || res.m_eResult != EResult.k_EResultOK) { done(false); return; }
                Lobby = new CSteamID(res.m_ulSteamIDLobby);
                Code = UnityEngine.Random.Range(100000, 1000000).ToString();
                SteamMatchmaking.SetLobbyData(Lobby, "gs_game", "grapplestrike");
                SteamMatchmaking.SetLobbyData(Lobby, "gs_code", Code);
                SteamMatchmaking.SetLobbyData(Lobby, "gs_host", SteamUser.GetSteamID().m_SteamID.ToString());
                SteamFriends.SetRichPresence("connect", "+connect_lobby " + Lobby.m_SteamID);
                SteamFriends.SetRichPresence("status", "Hospedando Grapple Strike");
                done(true);
            });
        }

        public void JoinLobby(ulong lobbyId, Action<ulong> onHost, Action<string> onFail)
        {
            if (!TryInit()) { onFail(InitError); return; }
            SetupCallbacks();
            var call = SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
            enteredResult.Set(call, (res, ioFail) =>
            {
                if (ioFail || res.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                {
                    onFail(Loc.T("Não foi possível entrar no lobby Steam (") + (ioFail ? Loc.T("erro de rede") : ((EChatRoomEnterResponse)res.m_EChatRoomEnterResponse).ToString()) + ").");
                    return;
                }
                Lobby = new CSteamID(res.m_ulSteamIDLobby);
                Code = SteamMatchmaking.GetLobbyData(Lobby, "gs_code");
                string host = SteamMatchmaking.GetLobbyData(Lobby, "gs_host");
                if (!ulong.TryParse(host, out ulong hostId) || hostId == 0)
                {
                    LeaveLobby();
                    onFail(Loc.T("Lobby Steam sem host do Grapple Strike."));
                    return;
                }
                SteamFriends.SetRichPresence("connect", "+connect_lobby " + Lobby.m_SteamID);
                onHost(hostId);
            });
        }

        /// <summary>6-digit room code of the lobby (shown in the lobby, typed in ENTRAR).</summary>
        public string Code = "";
        public const int CodeLength = 6;

        /// <summary>Finds the lobby with this room code (Grapple Strike lobbies only, worldwide).</summary>
        public void FindByCode(string code, Action<ulong> found, Action<string> fail)
        {
            if (!TryInit()) { fail(InitError); return; }
            SetupCallbacks();
            SteamMatchmaking.AddRequestLobbyListStringFilter("gs_game", "grapplestrike", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("gs_code", code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(5);
            var call = SteamMatchmaking.RequestLobbyList();
            listResult.Set(call, (res, ioFail) =>
            {
                if (ioFail) { fail(Loc.T("Erro de rede ao procurar a sala.")); return; }
                if (res.m_nLobbiesMatching == 0) { fail(Loc.T("Nenhuma sala com o código ") + code + "."); return; }
                found(SteamMatchmaking.GetLobbyByIndex(0).m_SteamID);
            });
        }

        public void InviteFriends()
        {
            if (Initialized && InLobby) SteamFriends.ActivateGameOverlayInviteDialog(Lobby);
        }

        public void LeaveLobby()
        {
            if (!Initialized) return;
            if (InLobby) SteamMatchmaking.LeaveLobby(Lobby);
            Lobby = CSteamID.Nil;
            Code = "";
            SteamFriends.ClearRichPresence();
        }

        void OnApplicationQuit()
        {
            if (!Initialized) return;
            LeaveLobby();
            SteamAPI.Shutdown();
            Initialized = false;
        }
    }
}
#endif

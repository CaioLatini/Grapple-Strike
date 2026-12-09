#if UNITY_WEBGL
using System;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Browser build: Steam does not exist there. Same surface as the real <c>SteamLobby</c> so the rest of the code
    /// compiles unchanged; everything reports "unavailable". Multiplayer in the browser joins a PC host by WebSocket
    /// (<see cref="NetBootstrap.JoinWeb"/>).
    /// </summary>
    public class SteamLobby : MonoBehaviour
    {
        public const uint DevAppId = 480;
        public const int CodeLength = 6;
        public static bool Initialized => false;
        public static string InitError => Loc.T("a Steam não funciona no navegador");
        public static SteamLobby I;
        public string Code = "";

        void Awake() => I = this;
        public static bool TryInit() => false;
        public void CreateLobby(Action<bool> done) => done?.Invoke(false);
        public void JoinLobby(ulong lobbyId, Action<ulong> onHost, Action<string> onFail) => onFail?.Invoke(InitError);
        public void FindByCode(string code, Action<ulong> found, Action<string> fail) => fail?.Invoke(InitError);
        public void InviteFriends() { }
        public void LeaveLobby() { }
    }

    public class SteamTransport : NetworkTransport
    {
        public ulong targetSteamId;
        public override ulong ServerClientId => 0;
        public override bool IsSupported => false;
        public override void Initialize(NetworkManager networkManager = null) { }
        public override bool StartServer() => false;
        public override bool StartClient() => false;
        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery delivery) { }
        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            clientId = 0;
            payload = default;
            receiveTime = Time.realtimeSinceStartup;
            return NetworkEvent.Nothing;
        }
        public override void DisconnectRemoteClient(ulong clientId) { }
        public override void DisconnectLocalClient() { }
        public override ulong GetCurrentRtt(ulong clientId) => 0;
        public override void Shutdown() { }
    }
}
#endif

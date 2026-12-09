#if !UNITY_WEBGL // the browser build has no Steam: see SteamStubs.cs
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Netcode for GameObjects transport over Steam's ISteamNetworkingSockets (P2P by SteamID, NAT traversal and
    /// Valve relay handled by Steam). The host listens; clients connect to the host's SteamID.
    /// NGO client ids are the remote SteamID64 values (the host is <see cref="ServerClientId"/> = 0).
    /// </summary>
    public class SteamTransport : NetworkTransport
    {
        public ulong targetSteamId;

        struct Pending
        {
            public NetworkEvent type;
            public ulong clientId;
        }

        readonly Queue<Pending> events = new Queue<Pending>();
        readonly Dictionary<ulong, HSteamNetConnection> clientConns = new Dictionary<ulong, HSteamNetConnection>();
        readonly Dictionary<uint, ulong> connToClient = new Dictionary<uint, ulong>();
        readonly IntPtr[] msgBuf = new IntPtr[256];
        byte[] recvBuf = new byte[64 * 1024];
        Callback<SteamNetConnectionStatusChangedCallback_t> statusCb;
        HSteamListenSocket listen = HSteamListenSocket.Invalid;
        HSteamNetPollGroup poll = HSteamNetPollGroup.Invalid;
        HSteamNetConnection serverConn = HSteamNetConnection.Invalid;
        bool isServer, running;
        int pendingMsgs, pendingIdx;

        public override ulong ServerClientId => 0;
        public override bool IsSupported => SteamLobby.Initialized;

        public override void Initialize(NetworkManager networkManager = null)
        {
            if (statusCb == null) statusCb = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus);
        }

        public override bool StartServer()
        {
            if (!SteamLobby.Initialized) return false;
            SteamNetworkingUtils.InitRelayNetworkAccess();
            isServer = true;
            listen = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            poll = SteamNetworkingSockets.CreatePollGroup();
            running = listen != HSteamListenSocket.Invalid;
            return running;
        }

        public override bool StartClient()
        {
            if (!SteamLobby.Initialized || targetSteamId == 0) return false;
            SteamNetworkingUtils.InitRelayNetworkAccess();
            isServer = false;
            var id = new SteamNetworkingIdentity();
            id.SetSteamID(new CSteamID(targetSteamId));
            serverConn = SteamNetworkingSockets.ConnectP2P(ref id, 0, 0, null);
            running = serverConn != HSteamNetConnection.Invalid;
            return running;
        }

        void OnStatus(SteamNetConnectionStatusChangedCallback_t cb)
        {
            if (!running) return;
            var conn = cb.m_hConn;
            var info = cb.m_info;
            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (isServer && info.m_hListenSocket == listen)
                    {
                        if (SteamNetworkingSockets.AcceptConnection(conn) == EResult.k_EResultOK)
                            SteamNetworkingSockets.SetConnectionPollGroup(conn, poll);
                        else SteamNetworkingSockets.CloseConnection(conn, 0, "accept failed", false);
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (isServer)
                    {
                        ulong cid = info.m_identityRemote.GetSteamID64();
                        // quick rejoin (crash + relaunch): the old connection is dropped first, so its timeout cannot kick the new one
                        if (clientConns.TryGetValue(cid, out var old) && old != conn)
                        {
                            connToClient.Remove(old.m_HSteamNetConnection);
                            SteamNetworkingSockets.CloseConnection(old, 0, "replaced", false);
                            events.Enqueue(new Pending { type = NetworkEvent.Disconnect, clientId = cid });
                        }
                        clientConns[cid] = conn;
                        connToClient[conn.m_HSteamNetConnection] = cid;
                        events.Enqueue(new Pending { type = NetworkEvent.Connect, clientId = cid });
                    }
                    else if (conn == serverConn)
                        events.Enqueue(new Pending { type = NetworkEvent.Connect, clientId = ServerClientId });
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    if (isServer)
                    {
                        if (connToClient.TryGetValue(conn.m_HSteamNetConnection, out var cid))
                        {
                            connToClient.Remove(conn.m_HSteamNetConnection);
                            if (clientConns.TryGetValue(cid, out var cur) && cur == conn)
                            {
                                clientConns.Remove(cid);
                                events.Enqueue(new Pending { type = NetworkEvent.Disconnect, clientId = cid });
                            }
                        }
                    }
                    else if (conn == serverConn)
                    {
                        serverConn = HSteamNetConnection.Invalid;
                        events.Enqueue(new Pending { type = NetworkEvent.Disconnect, clientId = ServerClientId });
                    }
                    SteamNetworkingSockets.CloseConnection(conn, 0, "closed", false);
                    break;
            }
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery delivery)
        {
            HSteamNetConnection conn;
            if (isServer)
            {
                if (!clientConns.TryGetValue(clientId, out conn)) return;
            }
            else conn = serverConn;
            if (conn == HSteamNetConnection.Invalid) return;

            int flags = delivery == NetworkDelivery.Unreliable || delivery == NetworkDelivery.UnreliableSequenced
                ? Constants.k_nSteamNetworkingSend_UnreliableNoNagle
                : Constants.k_nSteamNetworkingSend_ReliableNoNagle;
            var handle = GCHandle.Alloc(payload.Array, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = handle.AddrOfPinnedObject() + payload.Offset;
                SteamNetworkingSockets.SendMessageToConnection(conn, ptr, (uint)payload.Count, flags, out _);
            }
            finally { handle.Free(); }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            receiveTime = Time.realtimeSinceStartup;
            payload = default;
            clientId = 0;
            if (events.Count > 0)
            {
                var e = events.Dequeue();
                clientId = e.clientId;
                return e.type;
            }
            if (!running) return NetworkEvent.Nothing;

            if (pendingIdx >= pendingMsgs)
            {
                pendingIdx = 0;
                // dispatch Steam callbacks first: a new connection's "connected" event must be known before its first
                // messages are read, or the host would drop the join request (NGO polls before SteamLobby.Update runs them)
                SteamAPI.RunCallbacks();
                if (events.Count > 0)
                {
                    var e = events.Dequeue();
                    clientId = e.clientId;
                    return e.type;
                }
                if (!running) return NetworkEvent.Nothing;
                if (isServer) pendingMsgs = poll != HSteamNetPollGroup.Invalid ? SteamNetworkingSockets.ReceiveMessagesOnPollGroup(poll, msgBuf, msgBuf.Length) : 0;
                else pendingMsgs = serverConn != HSteamNetConnection.Invalid ? SteamNetworkingSockets.ReceiveMessagesOnConnection(serverConn, msgBuf, msgBuf.Length) : 0;
                if (pendingMsgs <= 0) { pendingMsgs = 0; return NetworkEvent.Nothing; }
            }

            IntPtr p = msgBuf[pendingIdx++];
            var msg = SteamNetworkingMessage_t.FromIntPtr(p);
            if (msg.m_cbSize > recvBuf.Length) recvBuf = new byte[Mathf.NextPowerOfTwo(msg.m_cbSize)];
            Marshal.Copy(msg.m_pData, recvBuf, 0, msg.m_cbSize);
            int size = msg.m_cbSize;
            var from = msg.m_conn;
            SteamNetworkingMessage_t.Release(p);

            if (isServer)
            {
                if (!connToClient.TryGetValue(from.m_HSteamNetConnection, out clientId)) return NetworkEvent.Nothing;
            }
            else clientId = ServerClientId;
            // NGO copies the payload before the next poll, so reusing the buffer is safe.
            payload = new ArraySegment<byte>(recvBuf, 0, size);
            return NetworkEvent.Data;
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (clientConns.TryGetValue(clientId, out var conn))
            {
                SteamNetworkingSockets.CloseConnection(conn, 0, "kicked", true);
                clientConns.Remove(clientId);
                connToClient.Remove(conn.m_HSteamNetConnection);
            }
        }

        public override void DisconnectLocalClient()
        {
            if (serverConn != HSteamNetConnection.Invalid) SteamNetworkingSockets.CloseConnection(serverConn, 0, "leave", true);
            serverConn = HSteamNetConnection.Invalid;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            HSteamNetConnection conn = isServer ? (clientConns.TryGetValue(clientId, out var c) ? c : HSteamNetConnection.Invalid) : serverConn;
            if (conn == HSteamNetConnection.Invalid) return 0;
            var status = new SteamNetConnectionRealTimeStatus_t();
            var lane = new SteamNetConnectionRealTimeLaneStatus_t();
            if (SteamNetworkingSockets.GetConnectionRealTimeStatus(conn, ref status, 0, ref lane) == EResult.k_EResultOK) return (ulong)Mathf.Max(0, status.m_nPing);
            return 0;
        }

        public override void Shutdown()
        {
            if (!SteamLobby.Initialized) { running = false; return; }
            for (int i = pendingIdx; i < pendingMsgs; i++) SteamNetworkingMessage_t.Release(msgBuf[i]);
            foreach (var c in clientConns.Values) SteamNetworkingSockets.CloseConnection(c, 0, "shutdown", false);
            clientConns.Clear();
            connToClient.Clear();
            if (serverConn != HSteamNetConnection.Invalid) SteamNetworkingSockets.CloseConnection(serverConn, 0, "shutdown", false);
            if (listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(listen);
            if (poll != HSteamNetPollGroup.Invalid) SteamNetworkingSockets.DestroyPollGroup(poll);
            serverConn = HSteamNetConnection.Invalid;
            listen = HSteamListenSocket.Invalid;
            poll = HSteamNetPollGroup.Invalid;
            events.Clear();
            pendingMsgs = pendingIdx = 0;
            running = false;
        }

        void OnDestroy()
        {
            statusCb?.Dispose();
            statusCb = null;
        }
    }
}
#endif

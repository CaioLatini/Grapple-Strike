using System;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// CONTRA MÁQUINA: a host that never touches the network (no port, no socket). The host's own client is local to
    /// NGO, so nothing ever goes through the transport and nobody else can connect. Used on every platform (the
    /// browser cannot open ports at all, and the desktop no longer needs a free one).
    /// </summary>
    public class LocalTransport : NetworkTransport
    {
        public override ulong ServerClientId => 0;
        public override bool IsSupported => true;
        public override void Initialize(NetworkManager networkManager = null) { }
        public override bool StartServer() => true;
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

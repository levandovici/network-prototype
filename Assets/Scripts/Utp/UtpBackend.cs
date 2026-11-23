using NetProto.Core;
using NetProto.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace NetProto.Utp
{
    /// <summary>
    /// Unity Transport over IP:port. This is the only place that knows about
    /// UnityTransport — a future Steam backend would implement the same four
    /// members over Steam Networking Sockets without touching any game code.
    /// </summary>
    public sealed class UtpBackend : INetworkBackend
    {
        // Optional built-in UTP debug simulator (set from -sim=delay,jitter,drop).
        public int SimDelayMs;
        public int SimJitterMs;
        public float SimDropRate;

        UnityTransport _transport;

        public string Id => "utp";

        public NetworkTransport InstallTransport(NetworkManager manager)
        {
            _transport = manager.GetComponent<UnityTransport>();
            if (_transport == null)
                _transport = manager.gameObject.AddComponent<UnityTransport>();
            ApplySimulator();
            return _transport;
        }

        public void ConfigureForHost(in SessionConfig cfg)
        {
            _transport.SetConnectionData("0.0.0.0", cfg.Port);
        }

        public void ConfigureForClient(in SessionConfig cfg)
        {
            _transport.SetConnectionData(cfg.Address, cfg.Port);
        }

        public byte[] BuildConnectionPayload(in SessionConfig cfg)
        {
            var req = new ConnectRequest
            {
                BuildVersion = cfg.BuildVersion,
                PlayerId = cfg.PlayerId,
                PlayerName = cfg.PlayerName
            };
            return ConnectionProtocol.Encode(req);
        }

        void ApplySimulator()
        {
            if (SimDelayMs <= 0 && SimJitterMs <= 0 && SimDropRate <= 0f) return;
            _transport.SetDebugSimulatorParameters(SimDelayMs, SimJitterMs, (int)SimDropRate);
            Debug.Log($"[UtpBackend] Debug simulator: delay={SimDelayMs} jitter={SimJitterMs} drop={(int)SimDropRate}");
        }
    }
}

using NetProto.Core;
using NetProto.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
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
            _transport = manager.GetComponent<SequencedUtpTransport>();
            if (_transport == null)
                _transport = manager.gameObject.AddComponent<SequencedUtpTransport>();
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
            if (SimDelayMs <= 0 && SimJitterMs <= 0 && SimDropRate <= 0f)
            {
                if (UnityTransport.s_DriverConstructor is SimulatedUtpDriverConstructor)
                    UnityTransport.s_DriverConstructor = null;
                return;
            }

            UnityTransport.s_DriverConstructor = new SimulatedUtpDriverConstructor(SimDelayMs, SimJitterMs, SimDropRate);
            Debug.Log($"[UtpBackend] Network simulator: send delay={SimDelayMs}ms jitter={SimJitterMs}ms drop={SimDropRate}%");
        }
    }

    /// <summary>
    /// Driver constructor that enables Unity Transport's network simulator layer.
    /// Unlike the removed UnityTransport debug-simulator shim, this affects real
    /// driver traffic below the reliability layer, so dropped reliable packets
    /// are retransmitted instead of permanently losing NGO messages.
    /// </summary>
    sealed class SimulatedUtpDriverConstructor : INetworkStreamDriverConstructor
    {
        readonly int _delayMs;
        readonly int _jitterMs;
        readonly float _dropPercent;

        public SimulatedUtpDriverConstructor(int delayMs, int jitterMs, float dropPercent)
        {
            _delayMs = Mathf.Max(0, delayMs);
            _jitterMs = Mathf.Max(0, jitterMs);
            _dropPercent = Mathf.Clamp(dropPercent, 0f, 100f);
        }

        public void CreateDriver(
            UnityTransport transport,
            out NetworkDriver driver,
            out NetworkPipeline unreliableFragmentedPipeline,
            out NetworkPipeline unreliableSequencedFragmentedPipeline,
            out NetworkPipeline reliableSequencedPipeline)
        {
            var settings = transport.GetDefaultNetworkSettings();
            settings.WithNetworkSimulatorParameters(
                receivePacketLossPercent: 0f,
                sendPacketLossPercent: _dropPercent,
                sendDelayMS: (uint)_delayMs,
                sendJitterMS: (uint)_jitterMs);

            driver = transport.UseWebSockets
                ? NetworkDriver.Create(new WebSocketNetworkInterface(), settings)
                : NetworkDriver.Create(new UDPNetworkInterface(), settings);

            transport.GetDefaultPipelineConfigurations(
                ref driver,
                out var unreliableFragmentedPipelineStages,
                out var unreliableSequencedFragmentedPipelineStages,
                out var reliableSequencedPipelineStages);

            unreliableFragmentedPipeline = driver.CreatePipeline(unreliableFragmentedPipelineStages);
            unreliableSequencedFragmentedPipeline = driver.CreatePipeline(unreliableSequencedFragmentedPipelineStages);
            reliableSequencedPipeline = driver.CreatePipeline(reliableSequencedPipelineStages);
        }
    }
}

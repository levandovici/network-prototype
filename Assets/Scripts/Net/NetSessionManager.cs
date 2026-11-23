using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetProto.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NetProto.Net
{
    /// <summary>
    /// Session orchestrator living next to NetworkManager (created by the composition
    /// root). Implements <see cref="ISessionService"/>: host/join, connection
    /// approval, synchronized scene loads (including late-join), disconnect/kick
    /// handling and RTT reporting. Knows nothing about transports beyond
    /// <see cref="INetworkBackend"/> and nothing about gameplay beyond
    /// <see cref="ISessionHooks"/>.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class NetSessionManager : MonoBehaviour, ISessionService
    {
        const string KickMessageName = "NetProto.KickNotice";
        const float KickDisconnectDelay = 0.35f;
        const string SessionSyncPrefabPath = "Prefabs/SessionSync";

        NetworkManager _nm;
        INetworkBackend _backend;
        NetworkTransport _transport;
        SessionConfig _cfg;
        bool _hasCfg;
        NetSessionSync _sync;

        TaskCompletionSource<JoinResult> _joinTcs;
        bool _sessionActive;
        bool _intentionalLeave;
        bool _kickReceived;
        bool _joinTimedOut;

        // Server-side approval bookkeeping.
        readonly Dictionary<ulong, string> _namesByClient = new Dictionary<ulong, string>();
        readonly Dictionary<ulong, string> _playerIdsByClient = new Dictionary<ulong, string>();
        readonly HashSet<string> _bannedPlayerIds = new HashSet<string>();

        // Clients we are still waiting on to finish a scene load (server-side).
        readonly HashSet<ulong> _pendingLoads = new HashSet<ulong>();

        public bool IsActive => _sessionActive;
        public bool IsHost => _sessionActive && _nm.IsServer;
        public int MaxPlayers => _hasCfg ? _cfg.MaxPlayers : SessionProtocol.DefaultMaxPlayers;

        public event Action SessionStarted;
        public event Action<SessionEndInfo> SessionEnded;

        public void Init(INetworkBackend backend)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _nm = GetComponent<NetworkManager>();
            if (_nm.NetworkConfig != null) _nm.NetworkConfig.ConnectionApproval = true;
            _nm.ConnectionApprovalCallback = OnApproval;
            _nm.OnClientConnectedCallback += OnClientConnected;
            _nm.OnClientDisconnectCallback += OnClientDisconnected;
        }

        /// <summary>
        /// CustomMessagingManager and SceneManager are created inside
        /// StartHost/StartClient, so these hooks are installed right after a
        /// successful start (and re-installed after every Shutdown).
        /// </summary>
        void PostStartInit()
        {
            _nm.CustomMessagingManager.RegisterNamedMessageHandler(KickMessageName, OnKickNotice);
            _nm.SceneManager.OnSceneEvent += OnSceneEvent;
        }

        // ---------------------------------------------------------------- host/join

        public Task<JoinResult> HostAsync(SessionConfig cfg, CancellationToken ct = default)
        {
            if (_sessionActive || _nm.IsListening)
                return Task.FromResult(JoinResult.Fail(SessionEndReason.TransportError, "Session already active"));

            _cfg = cfg;
            _hasCfg = true;
            EnsureTransport();
            _backend.ConfigureForHost(cfg);
            _nm.NetworkConfig.ConnectionData = _backend.BuildConnectionPayload(cfg);

            _intentionalLeave = false;
            _kickReceived = false;
            _joinTimedOut = false;
            _joinTcs = new TaskCompletionSource<JoinResult>();
            // The host's own approval+connect fires synchronously inside
            // StartHost and clears _joinTcs — capture the task up front.
            var task = _joinTcs.Task;

            if (!_nm.StartHost())
            {
                _joinTcs.TrySetResult(JoinResult.Fail(SessionEndReason.TransportError, "Failed to start host"));
                return task;
            }
            PostStartInit();
            return task;
        }

        public Task<JoinResult> JoinAsync(SessionConfig cfg, CancellationToken ct = default)
        {
            if (_sessionActive || _nm.IsListening)
                return Task.FromResult(JoinResult.Fail(SessionEndReason.TransportError, "Session already active"));

            _cfg = cfg;
            _hasCfg = true;
            EnsureTransport();
            _backend.ConfigureForClient(cfg);
            _nm.NetworkConfig.ConnectionData = _backend.BuildConnectionPayload(cfg);

            _intentionalLeave = false;
            _kickReceived = false;
            _joinTimedOut = false;
            _joinTcs = new TaskCompletionSource<JoinResult>();
            var task = _joinTcs.Task;

            StartCoroutine(JoinTimeoutWatchdog(cfg, 15f));
            if (!_nm.StartClient())
            {
                _joinTcs.TrySetResult(JoinResult.Fail(SessionEndReason.TransportError, "Failed to start client"));
                return task;
            }
            PostStartInit();
            return task;
        }

        IEnumerator JoinTimeoutWatchdog(SessionConfig cfg, float seconds)
        {
            var tcs = _joinTcs;
            yield return new WaitForSecondsRealtime(seconds);
            if (tcs != null && !tcs.Task.IsCompleted)
            {
                _joinTimedOut = true;
                if (_nm.IsClient) _nm.Shutdown();
                tcs.TrySetResult(JoinResult.Fail(SessionEndReason.ConnectionTimeout,
                    ReasonText.Describe(SessionEndReason.ConnectionTimeout)));
            }
        }

        void EnsureTransport()
        {
            if (_transport != null) return;
            _transport = _backend.InstallTransport(_nm);
            _nm.NetworkConfig.NetworkTransport = _transport;
        }

        public void Leave()
        {
            _intentionalLeave = true;
            if (_nm.IsListening)
            {
                _nm.Shutdown();
            }
            else if (!_sessionActive)
            {
                EmitSessionEnded(new SessionEndInfo { Reason = SessionEndReason.LeftBySelf, WasActive = false });
                return;
            }
            // If shutdown did not fire the disconnect callback (edge cases), end locally.
            if (_sessionActive)
            {
                EmitSessionEnded(new SessionEndInfo { Reason = SessionEndReason.LeftBySelf, WasActive = true });
            }
        }

        // ---------------------------------------------------------------- approval

        void OnApproval(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            res.CreatePlayerObject = false;
            res.Approved = false;

            void Reject(RejectReason reason)
            {
                res.Reason = reason.ToString();
                Debug.Log($"[NetSessionManager] Rejected client {req.ClientNetworkId}: {reason}");
            }

            if (!ConnectionProtocol.TryDecode(req.Payload, out var cr))
            {
                Reject(RejectReason.BadPayload);
                return;
            }
            if (!string.Equals(cr.BuildVersion, _cfg.BuildVersion, StringComparison.Ordinal))
            {
                Reject(RejectReason.VersionMismatch);
                return;
            }
            if (_bannedPlayerIds.Contains(cr.PlayerId))
            {
                Reject(RejectReason.Kicked);
                return;
            }
            foreach (var kv in _playerIdsByClient)
            {
                if (kv.Value == cr.PlayerId)
                {
                    Reject(RejectReason.DuplicatePlayer);
                    return;
                }
            }
            if (_nm.ConnectedClientsIds.Count >= MaxPlayers)
            {
                Reject(RejectReason.SessionFull);
                return;
            }

            res.Approved = true;
            _namesByClient[req.ClientNetworkId] = cr.PlayerName;
            _playerIdsByClient[req.ClientNetworkId] = cr.PlayerId;
            Debug.Log($"[NetSessionManager] Approved '{cr.PlayerName}' ({cr.PlayerId}) as client {req.ClientNetworkId}");
        }

        // ---------------------------------------------------------------- connect/disconnect

        void OnClientConnected(ulong clientId)
        {
            if (_nm.IsServer)
            {
                var name = _namesByClient.TryGetValue(clientId, out var n) ? n : "Player";
                _pendingLoads.Add(clientId);
                if (Services.TryGet<ISessionHooks>(out var hooks))
                    hooks.ServerClientJoined(clientId, name);
            }

            if (clientId != _nm.LocalClientId) return;

            // Local endpoint is up (host's own client or a joined client).
            _sessionActive = true;
            if (_nm.IsServer)
            {
                SpawnSessionSyncObject();
                // Move everyone into the networked lobby scene.
                _nm.SceneManager.LoadScene(SessionProtocol.LobbyScene, LoadSceneMode.Single);
            }
            else
            {
                // Until the host tells us the synchronized load finished, stay on
                // the loading overlay (covers both lobby join and late-join).
                if (Services.TryGet<ILoadingScreen>(out var screen))
                    screen.Show("Joining session...");
            }

            _joinTcs?.TrySetResult(JoinResult.Ok());
            _joinTcs = null;
            SessionStarted?.Invoke();
        }

        void SpawnSessionSyncObject()
        {
            if (_sync != null) return;
            var prefab = Resources.Load<GameObject>(SessionSyncPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[NetSessionManager] Missing prefab at Resources/{SessionSyncPrefabPath}");
                return;
            }
            var go = Instantiate(prefab);
            go.GetComponent<NetworkObject>().Spawn(destroyWithScene: false);
            _sync = go.GetComponent<NetSessionSync>();
        }

        void OnClientDisconnected(ulong clientId)
        {
            Debug.Log($"[NetSessionManager] Client {clientId} disconnected (server={_nm.IsServer})");
            if (_nm.IsServer)
            {
                _namesByClient.Remove(clientId);
                _playerIdsByClient.Remove(clientId);
                _pendingLoads.Remove(clientId);
                if (Services.TryGet<ISessionHooks>(out var hooks))
                    hooks.ServerClientLeft(clientId);
                MaybeFinishLoad();
            }

            if (clientId != _nm.LocalClientId) return;

            var wasJoining = _joinTcs != null && !_joinTcs.Task.IsCompleted;
            var info = BuildEndInfo(wasJoining);
            _sessionActive = false;

            if (wasJoining)
            {
                _joinTcs.TrySetResult(JoinResult.Fail(info.Reason, info.Message));
                _joinTcs = null;
            }
            EmitSessionEnded(info);
        }

        SessionEndInfo BuildEndInfo(bool wasJoining)
        {
            if (_intentionalLeave)
                return new SessionEndInfo { Reason = SessionEndReason.LeftBySelf, WasActive = _sessionActive };
            if (_kickReceived)
                return new SessionEndInfo { Reason = SessionEndReason.Kicked, Message = ReasonText.Describe(SessionEndReason.Kicked), WasActive = _sessionActive };
            if (_joinTimedOut)
                return new SessionEndInfo { Reason = SessionEndReason.ConnectionTimeout, Message = ReasonText.Describe(SessionEndReason.ConnectionTimeout), WasActive = false };
            if (wasJoining)
            {
                var reason = ParseRejectReason(_nm.DisconnectReason);
                return new SessionEndInfo { Reason = SessionEndReason.ConnectionRefused, Message = reason, WasActive = false };
            }
            return new SessionEndInfo { Reason = SessionEndReason.HostDisconnected, Message = ReasonText.Describe(SessionEndReason.HostDisconnected), WasActive = _sessionActive };
        }

        static string ParseRejectReason(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return ReasonText.Describe(SessionEndReason.ConnectionRefused);
            if (Enum.TryParse<RejectReason>(raw, out var r)) return ReasonText.Describe(r);
            return raw;
        }

        void EmitSessionEnded(SessionEndInfo info)
        {
            _sessionActive = false;
            _pendingLoads.Clear();
            _sync = null;
            if (Services.TryGet<ILoadingScreen>(out var screen)) screen.Hide();
            SessionEnded?.Invoke(info);
        }

        // ---------------------------------------------------------------- scene sync

        public void StartGame()
        {
            if (!IsHost) return;
            if (_sync != null) _sync.ShowLoadingRpc("Loading game...");
            _pendingLoads.Clear();
            foreach (var id in _nm.ConnectedClientsIds) _pendingLoads.Add(id);
            _pendingLoads.Add(_nm.LocalClientId);
            _nm.SceneManager.LoadScene(SessionProtocol.GameScene, LoadSceneMode.Single);
        }

        void OnSceneEvent(SceneEvent sceneEvent)
        {
            if (!_nm.IsServer) return;
            if (sceneEvent.SceneEventType != SceneEventType.LoadComplete) return;

            _pendingLoads.Remove(sceneEvent.ClientId);

            bool isGame = string.Equals(SceneManager.GetActiveScene().name, SessionProtocol.GameScene, StringComparison.Ordinal);
            if (isGame && Services.TryGet<ISessionHooks>(out var hooks))
            {
                Debug.Log($"[NetSessionManager] Client {sceneEvent.ClientId} loaded game scene");
                hooks.ServerClientLoadedGame(sceneEvent.ClientId);
            }

            MaybeFinishLoad();
        }

        void MaybeFinishLoad()
        {
            if (!_nm.IsServer) return;
            if (_pendingLoads.Count != 0) return;
            if (_sync == null || !_sync.IsSpawned) return;
            _sync.HideLoadingRpc();
        }

        // ---------------------------------------------------------------- kick / ping

        public void KickPlayer(ulong clientId)
        {
            if (!IsHost || clientId == _nm.LocalClientId) return;
            if (!_nm.ConnectedClientsIds.Contains(clientId)) return;

            if (_playerIdsByClient.TryGetValue(clientId, out var pid))
                _bannedPlayerIds.Add(pid);

            using (var writer = new FastBufferWriter(4, Allocator.Temp))
            {
                _nm.CustomMessagingManager.SendNamedMessage(KickMessageName, clientId, writer, NetworkDelivery.Reliable);
            }
            StartCoroutine(DelayedDisconnect(clientId));
        }

        IEnumerator DelayedDisconnect(ulong clientId)
        {
            // Give the reliable kick notice a moment to flush before closing the socket.
            yield return new WaitForSecondsRealtime(KickDisconnectDelay);
            if (_nm != null && _nm.IsServer && _nm.ConnectedClientsIds.Contains(clientId))
                _nm.DisconnectClient(clientId);
        }

        void OnKickNotice(ulong senderClientId, FastBufferReader reader)
        {
            _kickReceived = true;
        }

        public int GetPingMs(ulong clientId)
        {
            if (_transport == null || !_sessionActive) return 0;
            try
            {
                var rtt = _transport.GetCurrentRtt(clientId);
                return (int)Math.Min(rtt, int.MaxValue);
            }
            catch
            {
                return 0;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;

namespace NetProto.Core
{
    /// <summary>Stable player identity. LocalGuid impl now; Steam impl returns SteamID later.</summary>
    public interface IPlayerIdentity
    {
        string PlayerId { get; }
        string DisplayName { get; set; }
    }

    /// <summary>
    /// The transport seam. Everything transport-specific (UTP socket setup today,
    /// Steam SDR + lobbies later) lives behind this interface. Swapping backends
    /// happens in one place (AppInstaller / -backend arg) and never touches game code.
    /// </summary>
    public interface INetworkBackend
    {
        string Id { get; }
        /// <summary>Adds/configures the concrete NetworkTransport on the NetworkManager GO.</summary>
        NetworkTransport InstallTransport(NetworkManager manager);
        void ConfigureForHost(in SessionConfig cfg);
        void ConfigureForClient(in SessionConfig cfg);
        /// <summary>Payload sent inside the NGO connection request (approval data).</summary>
        byte[] BuildConnectionPayload(in SessionConfig cfg);
    }

    public sealed class JoinResult
    {
        public bool Success;
        public SessionEndReason Reason;
        public string Message = string.Empty;

        public static JoinResult Ok() => new JoinResult { Success = true };
        public static JoinResult Fail(SessionEndReason reason, string message) =>
            new JoinResult { Success = false, Reason = reason, Message = message };
    }

    public sealed class SessionEndInfo
    {
        public SessionEndReason Reason;
        public string Message = string.Empty;
        public bool WasActive;
    }

    /// <summary>Session lifecycle facade consumed by UI and game code. Backend-agnostic.</summary>
    public interface ISessionService
    {
        bool IsActive { get; }
        bool IsHost { get; }
        int MaxPlayers { get; }

        event Action SessionStarted;
        event Action<SessionEndInfo> SessionEnded;

        Task<JoinResult> HostAsync(SessionConfig cfg, CancellationToken ct = default);
        Task<JoinResult> JoinAsync(SessionConfig cfg, CancellationToken ct = default);
        void Leave();

        /// <summary>Host only: synchronized switch of all clients to the game scene.</summary>
        void StartGame();
        /// <summary>Host only.</summary>
        void KickPlayer(ulong clientId);
        /// <summary>RTT in ms to the given client (host) or to the host (client). 0 if unknown.</summary>
        int GetPingMs(ulong clientId);
    }

    /// <summary>
    /// Server-side callbacks the Net layer raises so game code can react to session
    /// events without the Net layer referencing gameplay types. Implemented in
    /// NetProto.Game, registered in Services by the composition root.
    /// All methods run on the host only.
    /// </summary>
    public interface ISessionHooks
    {
        /// <summary>A client passed approval and connected. Spawn its roster entry here.</summary>
        void ServerClientJoined(ulong clientId, string playerName);
        /// <summary>A client left (or was dropped). Release anything it held here.</summary>
        void ServerClientLeft(ulong clientId);
        /// <summary>A client finished loading the game scene. Spawn its character here.</summary>
        void ServerClientLoadedGame(ulong clientId);
    }

    public struct PlayerEntry
    {
        public ulong ClientId;
        public string Name;
        public int ColorIndex;
        public int PingMs;
        public bool IsHost;
        public bool IsLocal;
    }

    /// <summary>Read model over the replicated player roster. Rebuilt from PlayerStateObjects.</summary>
    public interface IPlayerDirectory
    {
        IReadOnlyList<PlayerEntry> Players { get; }
        event Action Changed;
    }

    /// <summary>
    /// Steam-style stats/achievements seam. Stub logs today; a Steam implementation
    /// would map names to API stats and call StoreStats() on session end / milestones.
    /// </summary>
    public interface IStatsService
    {
        void AddStat(string name, int delta);
        void StoreStats();
    }

    /// <summary>
    /// Lobby seam. NullLobbyService for direct-IP; a Steam implementation would own
    /// SteamLobby creation, join-by-lobby-id, overlay invites and rich presence.
    /// Session flow already goes through ISessionService, so a real lobby service
    /// only has to produce a SessionConfig/address for the active backend.
    /// </summary>
    public interface ILobbyService
    {
        bool SupportsLobbies { get; }
    }

    /// <summary>Blocking overlay shown during synchronized scene loads.</summary>
    public interface ILoadingScreen
    {
        bool Visible { get; }
        void Show(string message);
        void Hide();
    }
}

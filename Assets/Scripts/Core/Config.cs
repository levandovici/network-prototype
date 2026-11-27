namespace NetProto.Core
{
    public static class SessionProtocol
    {
        public const string BuildVersion = "1.0.0";
        public const int DefaultPort = 7777;
        public const int DefaultMaxPlayers = 4;
        public const int AbsoluteMaxPlayers = 8;

        public const string BootstrapScene = "Bootstrap";
        public const string MenuScene = "Menu";
        public const string LobbyScene = "Lobby";
        public const string GameScene = "Game";
    }

    public enum BackendKind
    {
        Utp = 0,
        Steam = 1
    }

    /// <summary>Headless-testing knobs, set from CLI args by the composition root.</summary>
    public static class Automation
    {
        /// <summary>Owner characters auto-request an item spawn every N seconds. 0 = off.</summary>
        public static float ItemSpawnInterval;
        /// <summary>Owner characters run a deterministic spawn/grab/throw/color/movement demo script.</summary>
        public static bool DemoActions;
    }

    /// <summary>Everything a session needs to start, resolved from CLI args / menu input.</summary>
    public readonly struct SessionConfig
    {
        public readonly string Address;
        public readonly ushort Port;
        public readonly int MaxPlayers;
        public readonly string PlayerName;
        public readonly string PlayerId;
        public readonly string BuildVersion;

        public SessionConfig(string address, ushort port, int maxPlayers, string playerName, string playerId)
        {
            Address = address;
            Port = port;
            MaxPlayers = maxPlayers;
            PlayerName = playerName;
            PlayerId = playerId;
            BuildVersion = SessionProtocol.BuildVersion;
        }
    }

    /// <summary>Approval rejection reasons, in the order the assignment lists them.</summary>
    public enum RejectReason : byte
    {
        None = 0,
        SessionFull = 1,
        VersionMismatch = 2,
        DuplicatePlayer = 3,
        Kicked = 4,
        Timeout = 5,
        BadPayload = 6
    }

    public enum SessionEndReason
    {
        LeftBySelf,
        HostDisconnected,
        Kicked,
        ConnectionRefused,
        ConnectionTimeout,
        TransportError
    }

    public static class ReasonText
    {
        public static string Describe(SessionEndReason reason) => reason switch
        {
            SessionEndReason.LeftBySelf => "Left the session",
            SessionEndReason.HostDisconnected => "Host disconnected",
            SessionEndReason.Kicked => "You were kicked",
            SessionEndReason.ConnectionRefused => "Connection refused",
            SessionEndReason.ConnectionTimeout => "Connection timed out",
            _ => "Connection error"
        };

        public static string Describe(RejectReason reason) => reason switch
        {
            RejectReason.SessionFull => "Session is full",
            RejectReason.VersionMismatch => "Different build version",
            RejectReason.DuplicatePlayer => "Player is already in this session",
            RejectReason.Kicked => "You were kicked",
            RejectReason.Timeout => "Connection timed out",
            _ => "Connection refused"
        };
    }
}

using System;
using NetProto.Core;
using UnityEngine;

namespace NetProto.App
{
    /// <summary>
    /// Command-line configuration. Supported:
    ///   -name=Alice -ip=127.0.0.1 -port=7777 -maxplayers=4 -backend=utp
    ///   -host | -join                      (auto start on menu load)
    ///   -sim=delay,jitter,drop             (UTP send simulator, e.g. -sim=75,15,5)
    /// </summary>
    public sealed class CliArgs
    {
        public static CliArgs Current { get; set; } = new CliArgs();

        public string PlayerName = "Player";
        public string PlayerIdOverride;
        public string Address = "127.0.0.1";
        public ushort Port = SessionProtocol.DefaultPort;
        public int MaxPlayers = SessionProtocol.DefaultMaxPlayers;
        public string Backend = "utp";
        public bool AutoHost;
        public bool AutoJoin;
        /// <summary>Delay the automatic join by N seconds while staying on the menu. Testing aid.</summary>
        public float AutoJoinDelay;
        /// <summary>Host: auto-press Start N seconds after entering the lobby. Testing aid.</summary>
        public float AutoStartGameDelay;
        /// <summary>Auto-leave the session N seconds after joining. Testing aid.</summary>
        public float AutoLeaveDelay;
        /// <summary>Auto-spawn a physics item every N seconds. Testing aid.</summary>
        public float AutoSpawnItems;
        /// <summary>Run a deterministic grab/throw/color/movement script after character spawn. Testing aid.</summary>
        public bool DemoActions;
        /// <summary>Host: auto-kick the latest non-host client N seconds after hosting. Testing aid.</summary>
        public float AutoKickDelay;
        public int SimDelay;
        public int SimJitter;
        public float SimDrop;

        public static CliArgs Parse()
        {
            var args = new CliArgs();
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (!arg.StartsWith("-", StringComparison.Ordinal)) continue;
                var body = arg.Substring(1);
                var eq = body.IndexOf('=');
                var key = eq >= 0 ? body.Substring(0, eq).ToLowerInvariant() : body.ToLowerInvariant();
                var val = eq >= 0 ? body.Substring(eq + 1) : string.Empty;
                switch (key)
                {
                    case "name": args.PlayerName = val; break;
                    case "id": args.PlayerIdOverride = val; break;
                    case "ip": args.Address = val; break;
                    case "port": if (ushort.TryParse(val, out var p)) args.Port = p; break;
                    case "maxplayers": if (int.TryParse(val, out var mp)) args.MaxPlayers = Mathf.Clamp(mp, 1, SessionProtocol.AbsoluteMaxPlayers); break;
                    case "backend": args.Backend = val; break;
                    case "host": args.AutoHost = true; break;
                    case "join": args.AutoJoin = true; break;
                    case "joindelay": if (float.TryParse(val, out var jd)) args.AutoJoinDelay = jd; break;
                    case "startgame": if (float.TryParse(val, out var sg)) args.AutoStartGameDelay = sg; break;
                    case "leave": if (float.TryParse(val, out var lv)) args.AutoLeaveDelay = lv; break;
                    case "spawn": if (float.TryParse(val, out var sp)) args.AutoSpawnItems = sp; break;
                    case "demo": args.DemoActions = true; break;
                    case "kickat": if (float.TryParse(val, out var kk)) args.AutoKickDelay = kk; break;
                    case "sim":
                        var parts = val.Split(',');
                        if (parts.Length > 0) int.TryParse(parts[0], out args.SimDelay);
                        if (parts.Length > 1) int.TryParse(parts[1], out args.SimJitter);
                        if (parts.Length > 2) float.TryParse(parts[2], out args.SimDrop);
                        break;
                }
            }
            return args;
        }

        public SessionConfig ToConfig(IPlayerIdentity identity, string displayNameOverride = null)
        {
            var name = !string.IsNullOrWhiteSpace(displayNameOverride) ? displayNameOverride : PlayerName;
            var playerId = !string.IsNullOrWhiteSpace(PlayerIdOverride) ? PlayerIdOverride : identity.PlayerId;
            return new SessionConfig(Address, Port, Mathf.Clamp(MaxPlayers, 1, SessionProtocol.AbsoluteMaxPlayers), name, playerId);
        }
    }

    /// <summary>One-shot message channel: session end reasons shown on the menu.</summary>
    public static class SessionMessages
    {
        public static string LastSessionEnd = string.Empty;
    }
}

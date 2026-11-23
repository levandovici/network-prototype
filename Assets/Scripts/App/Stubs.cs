using System.Collections.Generic;
using System.IO;
using NetProto.Core;
using UnityEngine;

namespace NetProto.App
{
    /// <summary>
    /// Player identity for the direct-IP backend: a GUID persisted next to the
    /// player data. The Steam implementation returns the SteamID instead — same
    /// interface, same approval flow.
    /// </summary>
    public sealed class LocalGuidIdentity : IPlayerIdentity
    {
        const string FileName = "player_id.txt";

        public string PlayerId { get; }
        public string DisplayName { get; set; } = "Player";

        public LocalGuidIdentity()
        {
            var path = Path.Combine(Application.persistentDataPath, FileName);
            if (File.Exists(path))
            {
                PlayerId = File.ReadAllText(path).Trim();
            }
            if (string.IsNullOrEmpty(PlayerId))
            {
                PlayerId = System.Guid.NewGuid().ToString("N");
                try { File.WriteAllText(path, PlayerId); } catch { /* read-only fs: ephemeral id */ }
            }
        }
    }

    /// <summary>Direct-IP mode has no lobby concept; Steam backend fills this in.</summary>
    public sealed class NullLobbyService : ILobbyService
    {
        public bool SupportsLobbies => false;
    }

    /// <summary>
    /// Stats/achievements stub: the seam the assignment asks for. A Steam
    /// implementation would forward to ISteamUserStats and call StoreStats()
    /// at the same points (spawn/throw are already instrumented on the host).
    /// </summary>
    public sealed class StubStatsService : IStatsService
    {
        readonly Dictionary<string, int> _stats = new Dictionary<string, int>();

        public void AddStat(string name, int delta)
        {
            _stats.TryGetValue(name, out var cur);
            _stats[name] = cur + delta;
        }

        public void StoreStats()
        {
            foreach (var kv in _stats)
                Debug.Log($"[Stats] {kv.Key} = {kv.Value}");
        }
    }
}

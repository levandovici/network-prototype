using System;
using System.Collections.Generic;
using NetProto.Core;
using Unity.Netcode;

namespace NetProto.Game
{
    /// <summary>
    /// IPlayerDirectory implementation: a read model rebuilt locally on every peer
    /// from the replicated PlayerStateObjects. No extra traffic — NetworkVariables
    /// already carry name/color/ping, and spawn/despawn drives membership.
    /// </summary>
    public sealed class PlayerDirectory : IPlayerDirectory, IDisposable
    {
        readonly List<PlayerEntry> _players = new List<PlayerEntry>();

        public IReadOnlyList<PlayerEntry> Players => _players;
        public event Action Changed;

        public PlayerDirectory()
        {
            PlayerStateObject.Spawned += OnStateEvent;
            PlayerStateObject.Despawned += OnStateEvent;
            PlayerStateObject.Changed += OnStateEvent;
        }

        public void Dispose()
        {
            PlayerStateObject.Spawned -= OnStateEvent;
            PlayerStateObject.Despawned -= OnStateEvent;
            PlayerStateObject.Changed -= OnStateEvent;
        }

        void OnStateEvent(PlayerStateObject state) => Rebuild();

        void Rebuild()
        {
            _players.Clear();
            var nm = NetworkManager.Singleton;
            ulong localId = nm != null ? nm.LocalClientId : 0;
            bool connected = nm != null && nm.IsListening;

            var sorted = new List<PlayerStateObject>(PlayerStateObject.All);
            sorted.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            foreach (var s in sorted)
            {
                _players.Add(new PlayerEntry
                {
                    ClientId = s.OwnerClientId,
                    Name = s.DisplayName,
                    ColorIndex = s.ColorIndex.Value,
                    PingMs = s.PingMs.Value,
                    IsHost = connected && s.OwnerClientId == NetworkManager.ServerClientId,
                    IsLocal = connected && s.OwnerClientId == localId
                });
            }
            Changed?.Invoke();
        }
    }
}

using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Per-player session entry. Spawned by the host on connect with
    /// destroyWithScene:false, so it exists from lobby through the game scene and
    /// replicates everything a late-joiner needs (name, color, ping).
    /// Owned by the client it describes; values are server-written.
    /// </summary>
    public sealed class PlayerStateObject : NetworkBehaviour
    {
        public static readonly Color[] Palette =
        {
            new Color(0.90f, 0.30f, 0.30f), new Color(0.30f, 0.60f, 0.95f),
            new Color(0.35f, 0.85f, 0.45f), new Color(0.95f, 0.80f, 0.25f),
            new Color(0.75f, 0.45f, 0.95f), new Color(0.95f, 0.55f, 0.25f),
            new Color(0.40f, 0.90f, 0.85f), new Color(0.95f, 0.50f, 0.70f)
        };

        static readonly List<PlayerStateObject> _all = new List<PlayerStateObject>();
        public static IReadOnlyList<PlayerStateObject> All => _all;

        public static event Action<PlayerStateObject> Spawned;
        public static event Action<PlayerStateObject> Despawned;
        public static event Action<PlayerStateObject> Changed;

        public readonly NetworkVariable<FixedString64Bytes> PlayerName =
            new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> ColorIndex =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<int> PingMs =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public Color CurrentColor => Palette[((ColorIndex.Value % Palette.Length) + Palette.Length) % Palette.Length];
        public string DisplayName => PlayerName.Value.ToString();

        public static PlayerStateObject Find(ulong ownerClientId)
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i].OwnerClientId == ownerClientId) return _all[i];
            return null;
        }

        public override void OnNetworkSpawn()
        {
            _all.Add(this);
            PlayerName.OnValueChanged += OnAnyChanged;
            ColorIndex.OnValueChanged += OnAnyChanged;
            PingMs.OnValueChanged += OnAnyChanged;
            Spawned?.Invoke(this);
            Changed?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            _all.Remove(this);
            PlayerName.OnValueChanged -= OnAnyChanged;
            ColorIndex.OnValueChanged -= OnAnyChanged;
            PingMs.OnValueChanged -= OnAnyChanged;
            Despawned?.Invoke(this);
        }

        void OnAnyChanged<T>(T prev, T cur) => Changed?.Invoke(this);

        /// <summary>Called by the owning client (hotkey). Server is the only writer.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void CycleColorRpc()
        {
            ColorIndex.Value = (ColorIndex.Value + 1) % Palette.Length;
        }
    }
}

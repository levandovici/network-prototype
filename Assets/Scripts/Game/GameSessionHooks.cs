using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Bridges session events (raised by NetProto.Net on the host) to gameplay:
    /// roster entry spawn, held-item cleanup on disconnect, character spawn once a
    /// client reports the game scene loaded.
    /// </summary>
    public sealed class GameSessionHooks : ISessionHooks
    {
        const string PlayerStatePrefabPath = "Prefabs/PlayerState";
        const string CharacterPrefabPath = "Prefabs/PlayerCharacter";

        public void ServerClientJoined(ulong clientId, string playerName)
        {
            var prefab = Resources.Load<GameObject>(PlayerStatePrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[GameSessionHooks] Missing prefab at Resources/{PlayerStatePrefabPath}");
                return;
            }
            var go = Object.Instantiate(prefab);
            var netObj = go.GetComponent<NetworkObject>();
            netObj.Spawn(destroyWithScene: false);
            netObj.ChangeOwnership(clientId);
            var state = go.GetComponent<PlayerStateObject>();
            state.PlayerName.Value = playerName;
            state.ColorIndex.Value = (int)(clientId % (ulong)PlayerStateObject.Palette.Length);
        }

        public void ServerClientLeft(ulong clientId)
        {
            // Whatever they held drops where it was; their owned objects are
            // despawned by Netcode automatically.
            NetworkItem.ReleaseAllFor(clientId);
        }

        public void ServerClientLoadedGame(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (nm.SpawnManager.GetPlayerNetworkObject(clientId) != null) return; // already has a body

            var prefab = Resources.Load<GameObject>(CharacterPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[GameSessionHooks] Missing prefab at Resources/{CharacterPrefabPath}");
                return;
            }
            Vector3 pos = GameScene.Instance != null
                ? GameScene.Instance.GetSpawnPoint(clientId)
                : new Vector3(0f, 1.2f, 0f);
            var go = Object.Instantiate(prefab, pos, Quaternion.identity);
            go.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, destroyWithScene: true);
        }
    }
}

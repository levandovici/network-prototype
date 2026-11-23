using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>Host-side item factory. Items are always server-owned and outlive their creator.</summary>
    public static class ItemServer
    {
        const string ItemPrefabPath = "Prefabs/PhysicsItem";

        public static NetworkItem Spawn(Vector3 position)
        {
            var prefab = Resources.Load<GameObject>(ItemPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[ItemServer] Missing prefab at Resources/{ItemPrefabPath}");
                return null;
            }
            var go = Object.Instantiate(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            var item = go.GetComponent<NetworkItem>();
            item.TintIndex.Value = Random.Range(0, PlayerStateObject.Palette.Length);

            if (Services.TryGet<IStatsService>(out var stats))
            {
                stats.AddStat("items_spawned", 1);
                stats.StoreStats();
            }
            return item;
        }
    }
}

using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Persistent host-side ping writer. Lives outside any scene so roster RTT is
    /// populated in the lobby as well as in the game scene.
    /// </summary>
    public sealed class PingReporter : MonoBehaviour
    {
        const float RefreshInterval = 1f;

        float _timer;

        public static void Create()
        {
            var go = new GameObject(nameof(PingReporter));
            DontDestroyOnLoad(go);
            go.AddComponent<PingReporter>();
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            _timer += Time.deltaTime;
            if (_timer < RefreshInterval) return;
            _timer = 0f;

            if (!Services.TryGet<ISessionService>(out var session)) return;
            foreach (var state in PlayerStateObject.All)
                state.PingMs.Value = session.GetPingMs(state.OwnerClientId);
        }
    }
}

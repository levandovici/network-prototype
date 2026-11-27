using NetProto.Core;
using NetProto.Game;
using NetProto.Net;
using NetProto.Utp;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NetProto.App
{
    /// <summary>
    /// Composition root (Bootstrap scene). Builds the DI registry, creates the
    /// NetworkManager + session manager, picks the network backend in exactly
    /// one place, then moves to the menu scene.
    /// </summary>
    public sealed class AppInstaller : MonoBehaviour
    {
        static readonly string[] NetworkPrefabPaths =
        {
            "Prefabs/SessionSync",
            "Prefabs/PlayerState",
            "Prefabs/PlayerCharacter",
            "Prefabs/PhysicsItem"
        };

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;

            CliArgs.Current = CliArgs.Parse();
            var cli = CliArgs.Current;
            Automation.ItemSpawnInterval = cli.AutoSpawnItems;
            Automation.DemoActions = cli.DemoActions;

            var registry = Services.Registry;
            registry.Register<IPlayerIdentity>(new LocalGuidIdentity());
            registry.Register<IStatsService>(new StubStatsService());
            registry.Register<ILobbyService>(new NullLobbyService());
            registry.Register<IPlayerDirectory>(new PlayerDirectory());
            registry.Register<ISessionHooks>(new GameSessionHooks());

            // Backend selection: the single place a transport swap happens.
            var backend = CreateBackend(cli);
            registry.Register<INetworkBackend>(backend);

            var nmGo = new GameObject("NetworkManager");
            DontDestroyOnLoad(nmGo);
            var nm = nmGo.AddComponent<NetworkManager>();
            // NetworkConfig is a serialized field: it is null on a runtime-created
            // NetworkManager, so create it before registering prefabs/transport.
            if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
            RegisterNetworkPrefabs(nm);

            var session = nmGo.AddComponent<NetSessionManager>();
            session.Init(backend);
            registry.Register<ISessionService>(session);
            session.SessionEnded += OnSessionEnded;
            session.SessionStarted += () => StartCoroutine(AutomationTimers(session));

            LoadingOverlay.Create();
            PingReporter.Create();

            SceneManager.LoadScene(SessionProtocol.MenuScene);
        }

        static INetworkBackend CreateBackend(CliArgs cli)
        {
            switch (cli.Backend.ToLowerInvariant())
            {
                case "steam":
                    Debug.LogWarning("[AppInstaller] Steam backend not implemented; falling back to UTP");
                    goto default;
                default:
                    return new UtpBackend
                    {
                        SimDelayMs = cli.SimDelay,
                        SimJitterMs = cli.SimJitter,
                        SimDropRate = cli.SimDrop
                    };
            }
        }

        static void RegisterNetworkPrefabs(NetworkManager nm)
        {
            foreach (var path in NetworkPrefabPaths)
            {
                var prefab = Resources.Load<GameObject>(path);
                if (prefab == null)
                    Debug.LogError($"[AppInstaller] Missing network prefab Resources/{path}");
                else
                    nm.AddNetworkPrefab(prefab);
            }
        }

        static System.Collections.IEnumerator AutomationTimers(ISessionService session)
        {
            var cli = CliArgs.Current;
            if (session.IsHost && cli.AutoStartGameDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(cli.AutoStartGameDelay);
                if (session.IsHost) session.StartGame();
            }
            if (session.IsHost && cli.AutoKickDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(cli.AutoKickDelay);
                var nm = NetworkManager.Singleton;
                if (session.IsHost && nm != null)
                {
                    ulong target = 0;
                    bool found = false;
                    foreach (var id in nm.ConnectedClientsIds)
                    {
                        if (id == nm.LocalClientId) continue;
                        if (!found || id > target)
                        {
                            target = id;
                            found = true;
                        }
                    }
                    if (found) session.KickPlayer(target);
                }
            }
            if (cli.AutoLeaveDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(cli.AutoLeaveDelay);
                session.Leave();
            }
        }

        static void OnSessionEnded(SessionEndInfo info)
        {
            SessionMessages.LastSessionEnd = string.IsNullOrEmpty(info.Message)
                ? ReasonText.Describe(info.Reason)
                : info.Message;

            if (SceneManager.GetActiveScene().name != SessionProtocol.MenuScene)
                SceneManager.LoadScene(SessionProtocol.MenuScene);
        }
    }
}

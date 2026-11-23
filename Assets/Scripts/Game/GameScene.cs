using NetProto.Core;
using Unity.Netcode;
using UnityEngine;

namespace NetProto.Game
{
    /// <summary>
    /// Root of the Game scene. Builds the test level procedurally (art is not
    /// graded), exposes spawn points, and refreshes the ping column once a second
    /// on the host.
    /// </summary>
    public sealed class GameScene : MonoBehaviour
    {
        public static GameScene Instance { get; private set; }

        const float SpawnRingRadius = 4f;
        const float PingRefreshInterval = 1f;

        float _pingTimer;

        void Awake()
        {
            Instance = this;
            BuildLevel();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector3 GetSpawnPoint(ulong clientId)
        {
            // Golden-angle spread keeps spawns apart regardless of client ids.
            float angle = (clientId * 137.5f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle) * SpawnRingRadius, 1.1f, Mathf.Sin(angle) * SpawnRingRadius);
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            _pingTimer += Time.deltaTime;
            if (_pingTimer < PingRefreshInterval) return;
            _pingTimer = 0f;

            if (!Services.TryGet<ISessionService>(out var session)) return;
            foreach (var state in PlayerStateObject.All)
                state.PingMs.Value = session.GetPingMs(state.OwnerClientId);
        }

        // ---------------------------------------------------------------- level

        void BuildLevel()
        {
            if (FindObjectsByType<Light>(FindObjectsSortMode.None).Length == 0)
            {
                var lightGo = new GameObject("Sun");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(4f, 1f, 4f); // 40x40 m
            Tint(floor, new Color(0.45f, 0.48f, 0.50f));

            // Boundary walls so items stay on the arena.
            Tint(MakeBox("WallN", new Vector3(0f, 1f, 20f), new Vector3(41f, 2f, 1f)), new Color(0.35f, 0.35f, 0.38f));
            Tint(MakeBox("WallS", new Vector3(0f, 1f, -20f), new Vector3(41f, 2f, 1f)), new Color(0.35f, 0.35f, 0.38f));
            Tint(MakeBox("WallE", new Vector3(20f, 1f, 0f), new Vector3(1f, 2f, 41f)), new Color(0.35f, 0.35f, 0.38f));
            Tint(MakeBox("WallW", new Vector3(-20f, 1f, 0f), new Vector3(1f, 2f, 41f)), new Color(0.35f, 0.35f, 0.38f));

            // A few static obstacles to throw items against.
            var rng = new System.Random(12345);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                float r = 8f + (float)rng.NextDouble() * 6f;
                var pos = new Vector3(Mathf.Cos(a) * r, 0.6f, Mathf.Sin(a) * r);
                var size = new Vector3(1f + (float)rng.NextDouble() * 2f, 1.2f, 1f + (float)rng.NextDouble() * 2f);
                Tint(MakeBox($"Obstacle{i}", pos, size), new Color(0.55f, 0.45f, 0.40f));
            }
        }

        static GameObject MakeBox(string name, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = size;
            return go;
        }

        static void Tint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", color);
            renderer.SetPropertyBlock(mpb);
        }
    }
}

using System.IO;
using NetProto.App;
using NetProto.Game;
using NetProto.Net;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NetProto.EditorTools
{
    /// <summary>
    /// Generates every asset the project needs (network prefabs, scenes, build
    /// settings, input backend flag) so a fresh clone is one menu click —
    /// or one -executeMethod NetProto.EditorTools.ProjectSetup.SetupAll —
    /// away from running. Kept in the repo on purpose: asset generation is code.
    /// </summary>
    public static class ProjectSetup
    {
        const string PrefabDir = "Assets/Resources/Prefabs";
        const string SceneDir = "Assets/Scenes";

        [MenuItem("NetProto/Setup Project")]
        public static void SetupAll()
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(SceneDir);

            CreateSessionSyncPrefab();
            CreatePlayerStatePrefab();
            CreatePlayerCharacterPrefab();
            CreatePhysicsItemPrefab();

            CreateScene("Bootstrap", go => go.AddComponent<AppInstaller>());
            CreateScene("Menu", go => go.AddComponent<MenuController>());
            CreateScene("Lobby", go => go.AddComponent<LobbyController>());
            CreateScene("Game", go =>
            {
                go.AddComponent<GameScene>();
                go.AddComponent<GameHudController>();
            });

            ConfigureBuildSettings();
            ConfigureInputBackend();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[NetProto] Project setup complete.");
        }

        // ---------------------------------------------------------------- prefabs

        static void Save(GameObject go, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
        }

        static void CreateSessionSyncPrefab()
        {
            var go = new GameObject("SessionSync");
            go.AddComponent<NetworkObject>();
            go.AddComponent<NetSessionSync>();
            Save(go, "SessionSync");
        }

        static void CreatePlayerStatePrefab()
        {
            var go = new GameObject("PlayerState");
            go.AddComponent<NetworkObject>();
            go.AddComponent<PlayerStateObject>();
            Save(go, "PlayerState");
        }

        static void CreatePlayerCharacterPrefab()
        {
            var go = new GameObject("PlayerCharacter");
            go.AddComponent<NetworkObject>();
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            go.AddComponent<PlayerCharacter>();

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<CapsuleCollider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);

            Save(go, "PlayerCharacter");
        }

        static void CreatePhysicsItemPrefab()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PhysicsItem";
            go.transform.localScale = Vector3.one * 0.35f;
            var netObj = go.AddComponent<NetworkObject>();
            netObj.DontDestroyWithOwner = true;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            go.AddComponent<NetworkItem>();
            Save(go, "PhysicsItem");
        }

        // ---------------------------------------------------------------- scenes

        static void CreateScene(string name, System.Action<GameObject> configure)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(name);
            configure(go);
            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{name}.unity");
        }

        static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{SceneDir}/Bootstrap.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/Menu.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/Lobby.unity", true),
                new EditorBuildSettingsScene($"{SceneDir}/Game.unity", true)
            };
        }

        /// <summary>activeInputHandler: 0=legacy, 1=new Input System, 2=both.</summary>
        static void ConfigureInputBackend()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null) return;
            prop.intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

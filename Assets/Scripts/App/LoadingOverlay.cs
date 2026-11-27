using NetProto.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>
    /// Persistent full-screen loading overlay, driven by NetSessionSync RPCs so it
    /// hides for everyone at once (and for a late-joiner when they alone finish).
    /// </summary>
    public sealed class LoadingOverlay : MonoBehaviour, ILoadingScreen
    {
        Text _message;

        public bool Visible { get; private set; }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Visible) return;
            if (scene.name == SessionProtocol.LobbyScene || scene.name == SessionProtocol.GameScene)
                Hide();
        }

        void Update()
        {
            if (!Visible) return;
            var sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == SessionProtocol.GameScene ||
                (sceneName == SessionProtocol.LobbyScene && _message.text == "Joining session..."))
                Hide();
        }

        public static LoadingOverlay Create()
        {
            var go = new GameObject("LoadingOverlay");
            DontDestroyOnLoad(go);
            var overlay = go.AddComponent<LoadingOverlay>();
            Services.Registry.Register<ILoadingScreen>(overlay);

            var canvas = UiFactory.CreateCanvas("LoadingCanvas", sortOrder: 100);
            canvas.transform.SetParent(go.transform, false);
            UiFactory.Panel(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.92f));
            overlay._message = UiFactory.Label(canvas.transform, "Loading...", 28, TextAnchor.MiddleCenter);
            overlay._message.rectTransform.anchorMin = new Vector2(0.25f, 0.4f);
            overlay._message.rectTransform.anchorMax = new Vector2(0.75f, 0.6f);
            canvas.gameObject.SetActive(false);
            overlay._canvas = canvas.gameObject;
            return overlay;
        }

        GameObject _canvas;

        public void Show(string message)
        {
            _message.text = message;
            _canvas.SetActive(true);
            Visible = true;
        }

        public void Hide()
        {
            _canvas.SetActive(false);
            Visible = false;
        }
    }
}

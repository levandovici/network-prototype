using NetProto.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>
    /// In-game HUD: control hints, crosshair dot and the Esc pause menu
    /// (player roster + leave). The loading overlay itself is driven by
    /// session RPCs, not here.
    /// </summary>
    public sealed class GameHudController : MonoBehaviour
    {
        ISessionService _session;
        GameObject _pausePanel;
        PlayerListView _pauseList;
        InputAction _pauseAction;
        bool _paused;

        void Start()
        {
            _session = Services.Get<ISessionService>();
            BuildUi();

            _pauseAction = new InputAction("PauseMenu", InputActionType.Button, "<Keyboard>/escape");
            _pauseAction.performed += _ => TogglePause();
            _pauseAction.Enable();
        }

        void OnDestroy()
        {
            _pauseAction?.Dispose();
            SetPaused(false);
        }

        void BuildUi()
        {
            var canvas = UiFactory.CreateCanvas("HudCanvas");
            var hints = UiFactory.Label(canvas.transform,
                "WASD move · Space jump · E grab/drop · LMB throw · X delete · F spawn item · C color · Esc menu",
                14, TextAnchor.MiddleLeft);
            hints.rectTransform.anchorMin = new Vector2(0f, 0f);
            hints.rectTransform.anchorMax = new Vector2(1f, 0.06f);
            hints.color = new Color(1f, 1f, 1f, 0.65f);

            var dot = UiFactory.Label(canvas.transform, "+", 24, TextAnchor.MiddleCenter);
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(30, 30);

            // Pause menu (hidden by default).
            _pausePanel = UiFactory.PanelAt(canvas.transform, new Vector2(0.3f, 0.15f), new Vector2(0.7f, 0.85f), new Color(0.10f, 0.11f, 0.14f, 0.97f)).gameObject;
            var layout = UiFactory.Layout(_pausePanel.transform, "PauseForm", Vector2.zero, Vector2.one, 8f);
            UiFactory.Label(layout, "Session", 24, TextAnchor.MiddleCenter);

            var listRt = UiFactory.Rect(layout, "PlayerRows");
            var le = listRt.gameObject.AddComponent<LayoutElement>();
            le.flexibleHeight = 1;
            var vlg = listRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4;
            vlg.childForceExpandHeight = false;
            vlg.childControlHeight = true;
            _pauseList = listRt.gameObject.AddComponent<PlayerListView>();
            _pauseList.Init(listRt);

            UiFactory.Button(layout, "Resume", TogglePause);
            UiFactory.Button(layout, "Leave Session", () => _session.Leave());
            _pausePanel.SetActive(false);
        }

        void TogglePause() => SetPaused(!_paused);

        void SetPaused(bool paused)
        {
            _paused = paused;
            if (_pausePanel != null) _pausePanel.SetActive(paused);
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }
    }
}

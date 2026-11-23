using NetProto.Core;
using UnityEngine;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>
    /// Networked lobby: replicated roster (same widget as the pause menu), host
    /// Start button, Leave for everyone.
    /// </summary>
    public sealed class LobbyController : MonoBehaviour
    {
        ISessionService _session;
        Text _status;

        void Start()
        {
            _session = Services.Get<ISessionService>();
            BuildUi();
        }

        void BuildUi()
        {
            var canvas = UiFactory.CreateCanvas("LobbyCanvas");
            UiFactory.Panel(canvas.transform, "Bg", new Color(0.08f, 0.09f, 0.11f, 1f));
            var center = UiFactory.PanelAt(canvas.transform, new Vector2(0.3f, 0.1f), new Vector2(0.7f, 0.9f), new Color(0.14f, 0.15f, 0.18f, 0.95f));
            var layout = UiFactory.Layout(center, "LobbyForm", Vector2.zero, Vector2.one, 8f);

            UiFactory.Label(layout, "Lobby", 26, TextAnchor.MiddleCenter);
            _status = UiFactory.Label(layout, "", 14, TextAnchor.MiddleCenter);
            _status.color = new Color(1f, 1f, 1f, 0.6f);
            _status.text = _session.IsHost
                ? $"Players ({Services.Get<IPlayerDirectory>().Players.Count}/{_session.MaxPlayers}) — press Start when ready"
                : "Waiting for host to start...";

            var listRt = UiFactory.Rect(layout, "PlayerRows");
            var le = listRt.gameObject.AddComponent<LayoutElement>();
            le.flexibleHeight = 1;
            var vlg = listRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4;
            vlg.childForceExpandHeight = false;
            vlg.childControlHeight = true;
            var list = listRt.gameObject.AddComponent<PlayerListView>();
            list.Init(listRt);

            if (_session.IsHost)
                UiFactory.Button(layout, "Start", () => _session.StartGame());
            UiFactory.Button(layout, "Leave", () => _session.Leave());
        }
    }
}

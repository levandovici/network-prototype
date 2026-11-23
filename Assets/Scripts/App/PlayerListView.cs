using NetProto.Core;
using NetProto.Game;
using UnityEngine;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>
    /// Shared roster widget: name, ping, host/kick affordances. Used by the lobby
    /// screen and the in-game pause menu. Rebuilds on IPlayerDirectory.Changed.
    /// </summary>
    public sealed class PlayerListView : MonoBehaviour
    {
        RectTransform _rowsRoot;
        ISessionService _session;

        public void Init(RectTransform rowsRoot)
        {
            _rowsRoot = rowsRoot;
            _session = Services.Get<ISessionService>();
            Services.Get<IPlayerDirectory>().Changed += Rebuild;
            Rebuild();
        }

        void OnDestroy()
        {
            if (Services.TryGet<IPlayerDirectory>(out var dir)) dir.Changed -= Rebuild;
        }

        public void Rebuild()
        {
            if (_rowsRoot == null) return;
            for (int i = _rowsRoot.childCount - 1; i >= 0; i--)
                Destroy(_rowsRoot.GetChild(i).gameObject);

            foreach (var p in Services.Get<IPlayerDirectory>().Players)
            {
                var row = UiFactory.Rect(_rowsRoot, "Row");
                var le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 28;

                var swatch = UiFactory.PanelAt(row, new Vector2(0f, 0.15f), new Vector2(0.05f, 0.85f), PlayerStateObject.Palette[p.ColorIndex % PlayerStateObject.Palette.Length]);

                var suffix = p.IsHost ? " (host)" : p.IsLocal ? " (you)" : "";
                var name = UiFactory.Label(row, $"{p.Name}{suffix}", 16);
                name.rectTransform.anchorMin = new Vector2(0.07f, 0f);
                name.rectTransform.anchorMax = new Vector2(0.7f, 1f);
                name.rectTransform.offsetMin = name.rectTransform.offsetMax = Vector2.zero;

                var ping = UiFactory.Label(row, $"{p.PingMs} ms", 14, TextAnchor.MiddleRight);
                ping.rectTransform.anchorMin = new Vector2(0.7f, 0f);
                ping.rectTransform.anchorMax = new Vector2(_session.IsHost && !p.IsLocal ? 0.85f : 1f, 1f);
                ping.rectTransform.offsetMin = ping.rectTransform.offsetMax = Vector2.zero;
                ping.color = new Color(1f, 1f, 1f, 0.7f);

                if (_session.IsHost && !p.IsLocal)
                {
                    ulong id = p.ClientId;
                    var kick = UiFactory.Button(row, "Kick", () => _session.KickPlayer(id), 13);
                    var krt = kick.GetComponent<RectTransform>();
                    krt.anchorMin = new Vector2(0.86f, 0.08f);
                    krt.anchorMax = new Vector2(1f, 0.92f);
                    krt.offsetMin = krt.offsetMax = Vector2.zero;
                    kick.GetComponent<Image>().color = new Color(0.7f, 0.2f, 0.2f, 0.95f);
                    Destroy(kick.GetComponent<LayoutElement>());
                }
            }
        }
    }
}

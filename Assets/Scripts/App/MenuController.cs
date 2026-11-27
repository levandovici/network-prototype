using System.Collections;
using NetProto.Core;
using UnityEngine;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>Main menu: name/ip/port, host & join, status line. Direct-IP flow.</summary>
    public sealed class MenuController : MonoBehaviour
    {
        ISessionService _session;
        IPlayerIdentity _identity;
        InputField _nameField, _ipField, _portField, _maxField;
        Text _status;
        Button _hostBtn, _joinBtn;
        bool _busy;
        static bool _autoStarted;

        void Start()
        {
            _session = Services.Get<ISessionService>();
            _identity = Services.Get<IPlayerIdentity>();
            _session.SessionEnded += OnSessionEnded;
            BuildUi();

            if (!string.IsNullOrEmpty(SessionMessages.LastSessionEnd))
            {
                _status.text = SessionMessages.LastSessionEnd;
                SessionMessages.LastSessionEnd = string.Empty;
            }

            var cli = CliArgs.Current;
            if (!_autoStarted && (cli.AutoHost || cli.AutoJoin))
            {
                _autoStarted = true;
                var cfg = cli.ToConfig(_identity);
                if (cli.AutoHost) Host(cfg);
                else if (cli.AutoJoinDelay > 0f) StartCoroutine(DelayedJoin(cfg, cli.AutoJoinDelay));
                else Join(cfg);
            }
        }

        void OnDestroy()
        {
            if (_session != null) _session.SessionEnded -= OnSessionEnded;
        }

        void OnSessionEnded(SessionEndInfo info)
        {
            SetBusy(false);
            if (!string.IsNullOrEmpty(info.Message)) _status.text = info.Message;
        }

        void BuildUi()
        {
            var canvas = UiFactory.CreateCanvas("MenuCanvas");
            UiFactory.Panel(canvas.transform, "Bg", new Color(0.08f, 0.09f, 0.11f, 1f));
            var center = UiFactory.PanelAt(canvas.transform, new Vector2(0.32f, 0.18f), new Vector2(0.68f, 0.88f), new Color(0.14f, 0.15f, 0.18f, 0.95f));
            var layout = UiFactory.Layout(center, "Form", Vector2.zero, Vector2.one, 8f);

            UiFactory.Label(layout, "NetProto — Co-op Prototype", 26, TextAnchor.MiddleCenter);
            UiFactory.Label(layout, "ARTDOCK test assignment", 13, TextAnchor.MiddleCenter).color = new Color(1f, 1f, 1f, 0.5f);

            _nameField = UiFactory.Input(layout, "Name", _identity.DisplayName);
            _ipField = UiFactory.Input(layout, "IP", CliArgs.Current.Address);
            _portField = UiFactory.Input(layout, "Port", CliArgs.Current.Port.ToString());
            _maxField = UiFactory.Input(layout, "Max players", CliArgs.Current.MaxPlayers.ToString());

            _hostBtn = UiFactory.Button(layout, "Host", OnHost);
            _joinBtn = UiFactory.Button(layout, "Join", OnJoin);

            _status = UiFactory.Label(layout, "", 14, TextAnchor.MiddleCenter);
            _status.color = new Color(1f, 0.75f, 0.4f);
        }

        SessionConfig ReadConfig()
        {
            var cli = CliArgs.Current;
            if (ushort.TryParse(_portField.text, out var p)) cli.Port = p;
            if (int.TryParse(_maxField.text, out var mp)) cli.MaxPlayers = Mathf.Clamp(mp, 1, SessionProtocol.AbsoluteMaxPlayers);
            cli.Address = string.IsNullOrWhiteSpace(_ipField.text) ? "127.0.0.1" : _ipField.text.Trim();
            return cli.ToConfig(_identity, _nameField.text.Trim());
        }

        IEnumerator DelayedJoin(SessionConfig cfg, float delay)
        {
            _status.text = $"Joining in {delay:0}s...";
            yield return new WaitForSecondsRealtime(delay);
            Join(cfg);
        }

        void OnHost() => Host(ReadConfig());
        void OnJoin() => Join(ReadConfig());

        async void Host(SessionConfig cfg)
        {
            SetBusy(true);
            _status.text = "Starting host...";
            var result = await _session.HostAsync(cfg);
            if (!result.Success && _status != null) { _status.text = result.Message; SetBusy(false); }
        }

        async void Join(SessionConfig cfg)
        {
            SetBusy(true);
            _status.text = "Connecting...";
            var result = await _session.JoinAsync(cfg);
            if (!result.Success && _status != null) { _status.text = result.Message; SetBusy(false); }
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            if (_hostBtn != null) _hostBtn.interactable = !busy;
            if (_joinBtn != null) _joinBtn.interactable = !busy;
        }
    }
}

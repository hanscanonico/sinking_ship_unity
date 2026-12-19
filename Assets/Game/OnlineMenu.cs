using SinkingShip.Core;
using SinkingShip.Core.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The Online screen (SH12), the Godot game's OnlineMenu, on a plate where the menu's own
    /// stands: the server, a display name — the rule the server holds it to under it — then
    /// Create a room, Join one by its code, or Quick game: play with everyone else asking for
    /// one. The Godot game never asks for the server, playing on its release's public one; this
    /// game has none yet, so the server is a field, this machine's own at first (`make serve`),
    /// or the one --connect names, and never remembered.
    /// What the player chose becomes an OnlineLink, checked as every link is, and only a link
    /// with no problem starts a session (OnlineSession); the name is remembered for the next
    /// run (OnlineSettings). What went wrong on the way — a refusal, the connection never made
    /// or lost — comes back here as a short sentence, with Rejoin when there is a room to go
    /// back to. Back leaves for the menu's own plate.
    ///
    /// The room code is the Godot game's code picker (CodePicker): its letters typed, or each
    /// slot pressed and turned by a pad alone.
    /// </summary>
    public sealed class OnlineMenu
    {
        /// <summary>The link the command line asked for (--connect), played as the menu first opens; null when none.</summary>
        public static OnlineLink? Launch { get; set; }

        private readonly VisualElement _plate;
        private readonly TextField _server;
        private readonly TextField _name;
        private readonly CodePicker _code;
        private readonly Label _rule;
        private readonly Label _status;
        private readonly Button _create;
        private readonly Button _join;
        private readonly Button _quick;
        private readonly Button _rejoin;
        private readonly Button _back;
        private readonly ServerRules _serverRules;
        private readonly MatchRules _matchRules;
        private readonly NetRules _netRules;
        private readonly OnlineSettings _settings;
        private readonly string _settingsPath;
        private System.Action? _closed;
        private string _rejoinCode = "";
        private bool _problem;

        /// <summary>The server played on, as the field has it.</summary>
        public string ServerUrl => _server.value.Trim();

        public OnlineMenu(VisualElement menu, ServerRules serverRules, MatchRules matchRules, NetRules netRules, string settingsPath)
        {
            _plate = menu.Q<VisualElement>("online");
            _server = menu.Q<TextField>("onlineServer");
            _name = menu.Q<TextField>("onlineName");
            _rule = menu.Q<Label>("nameRule");
            _status = menu.Q<Label>("onlineStatus");
            _create = menu.Q<Button>("onlineCreate");
            _join = menu.Q<Button>("onlineJoin");
            _quick = menu.Q<Button>("onlineQuick");
            _rejoin = menu.Q<Button>("onlineRejoin");
            _back = menu.Q<Button>("onlineBack");
            _code = new CodePicker(menu.Q<VisualElement>("onlineCode"), _join);
            _serverRules = serverRules;
            _matchRules = matchRules;
            _netRules = netRules;
            _settingsPath = settingsPath;
            _settings = OnlineSettings.Read(settingsPath, serverRules);
            _server.SetValueWithoutNotify(OnlineLink.OwnServer(serverRules));
            _name.maxLength = serverRules.NameLength;
            _name.SetValueWithoutNotify(_settings.player_name);
            _create.clicked += () => Submit(true, "", true, false);
            _join.clicked += () => Submit(false, _code.Code, true, false);
            _quick.clicked += () => Submit(false, "", true, true);
            _rejoin.clicked += () =>
            {
                _code.SetCode(_rejoinCode);
                Submit(false, _rejoinCode, true, false);
            };
            _back.clicked += Back;
            // A problem shown is about the code and name it was asked with: editing either takes it away.
            _name.RegisterValueChangedCallback(_ => ClearProblem());
            _server.RegisterValueChangedCallback(_ => ClearProblem());
            _code.Edited += ClearProblem;
            Reword();
        }

        public bool Up => !_plate.ClassListContains("hidden");

        /// <summary>The name's rule in the language in use.</summary>
        public void Reword()
        {
            _rule.text = OnlineLink.NameRule(_serverRules);
        }

        /// <summary>
        /// Shows the screen, a note — what went wrong, if anything — under the choices, and
        /// Rejoin when a room is named to go back to, its code in the field; closed calls back
        /// once Back leaves it.
        /// </summary>
        public void Open(System.Action closed, string note = "", string rejoin = "")
        {
            _closed = closed;
            _rejoinCode = rejoin;
            SetBusy(false);
            _rejoin.EnableInClassList("hidden", rejoin.Length == 0);
            if (rejoin.Length != 0)
            {
                _code.SetCode(rejoin);
            }

            Say(note, true);
            _plate.RemoveFromClassList("hidden");
            if (rejoin.Length != 0)
            {
                _rejoin.Focus();
            }
            else if (_name.value.Trim().Length == 0)
            {
                _name.Focus();
            }
            else
            {
                _create.Focus();
            }
        }

        /// <summary>Puts the plate away, the menu's own showing again.</summary>
        public void Close()
        {
            _plate.AddToClassList("hidden");
            System.Action? closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        /// <summary>Back pressed on the screen: lets go of a code's slot taken up, if one is (CodePicker.Drop); whether it did, and so Back is spent.</summary>
        public bool DropSlot() => _code.Drop();

        /// <summary>Hides the plate for the room's, keeping where Back goes.</summary>
        public void Hide()
        {
            _plate.AddToClassList("hidden");
        }

        /// <summary>
        /// Takes up a launch's link: played at once when it has no problem and the player's name
        /// is known — the link's own, or the one remembered when it gives none —, its problem
        /// shown otherwise (a name it gives that is refused too, never swapped for the one
        /// remembered: #377), or the name asked for.
        /// </summary>
        public void TakeLink(OnlineLink link)
        {
            if (link.ServerUrl.Length != 0)
            {
                _server.SetValueWithoutNotify(link.ServerUrl);
            }

            if (link.PlayerName.Length != 0)
            {
                _name.SetValueWithoutNotify(link.PlayerName);
            }

            _code.SetCode(link.Room);
            bool unnamed = !link.NameGiven && _name.value.Trim().Length != 0;
            if (link.Problems.Count != 0 && !unnamed)
            {
                Say(link.Problems[0], true);
                return;
            }

            if (_name.value.Trim().Length == 0)
            {
                Say(Language.T(link.Create ? "Choose a name to play under, then create the room." : "Choose a name to play under, then join."));
                _name.Focus();
                return;
            }

            Submit(link.Create, link.Room, true, false);
        }

        /// <summary>While the session connects: the choices wait, and Back gives up on it.</summary>
        public void ShowConnecting()
        {
            SetBusy(true);
            _rejoin.AddToClassList("hidden");
            Say(Language.T("Connecting to the server…"));
            _plate.RemoveFromClassList("hidden");
            _back.Focus();
        }

        /// <summary>
        /// Asks to play what the player chose — creating a room, joining a code's, or a quick
        /// game — when it can be played, remembering the name; says what is wrong otherwise.
        /// </summary>
        private void Submit(bool creating, string code, bool remember, bool quick)
        {
            if (OnlineSession.Current != null && !OnlineSession.Current.Ended)
            {
                return;
            }

            OnlineLink link = OnlineLink.FromMenu(ServerUrl, creating, code, _name.value, _serverRules, quick);
            if (link.Problems.Count != 0)
            {
                Say(link.Problems[0], true);
                return;
            }

            if (remember)
            {
                _settings.player_name = link.PlayerName;
                _settings.Save(_settingsPath);
            }

            OnlineSession.Start(new OnlineSession(link, _matchRules, _netRules, _serverRules, Now));
            ShowConnecting();
        }

        /// <summary>Back: gives up on a session still connecting, or leaves for the menu's plate.</summary>
        private void Back()
        {
            if (OnlineSession.Current != null)
            {
                OnlineSession.Forget();
                SetBusy(false);
                Say("");
                return;
            }

            Close();
        }

        /// <summary>The time in milliseconds, as a session counts it: the unscaled time since the game started.</summary>
        public static long Now()
        {
            return (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
        }

        private void SetBusy(bool busy)
        {
            _server.isReadOnly = busy;
            _name.isReadOnly = busy;
            _code.SetEnabled(!busy);
            _create.SetEnabled(!busy);
            _join.SetEnabled(!busy);
            _quick.SetEnabled(!busy);
            _rejoin.SetEnabled(!busy);
        }

        private void ClearProblem()
        {
            if (_problem)
            {
                Say("");
            }
        }

        /// <summary>A line under the choices — as a problem when it is one — or nothing.</summary>
        private void Say(string text, bool problem = false)
        {
            _problem = problem && text.Length != 0;
            _status.text = text;
            _status.EnableInClassList("problem", _problem);
            _status.EnableInClassList("hidden", text.Length == 0);
        }
    }
}

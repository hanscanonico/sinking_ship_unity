using System.Collections.Generic;
using SinkingShip.Core.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// A room on a server, as its players wait in it (SH12), the Godot game's RoomScreen, on a
    /// plate where the menu's own stands: its code, large, to read out or copy, and who is
    /// aboard, seat by seat — the host and "you" marked, the seats nobody holds as the bots
    /// that will take them, and under them whoever watches rather than plays. Watch has this
    /// player watch the match without a seat. The host's Start asks for the match once per
    /// showing, and is dead for everyone else, who wait for the host, and while everyone in
    /// the room watches; pressed while the match just ended still lingers, it is asked for as
    /// soon as the room opens. A quick game counts down to the moment it starts on its own.
    /// Leave room leaves. Every name in it is another player's typing, shown as it is, never
    /// translated.
    /// </summary>
    public sealed class RoomScreen
    {
        private readonly VisualElement _plate;
        private readonly Label _code;
        private readonly Button _copy;
        private readonly Label _status;
        private readonly Label _note;
        private readonly Label _aboard;
        private readonly VisualElement _rows;
        private readonly Toggle _watch;
        private readonly Button _start;
        private readonly Button _leave;

        private OnlineSession? _session;
        private RoomRoster? _shown;
        private string _shownNote = "";
        private string _shownStatus = "";
        private bool _asked;
        private bool _queued;
        private float _copiedUntil = -1f;

        public RoomScreen(VisualElement menu)
        {
            _plate = menu.Q<VisualElement>("room");
            _code = menu.Q<Label>("roomCode");
            _copy = menu.Q<Button>("roomCopy");
            _status = menu.Q<Label>("roomStatus");
            _note = menu.Q<Label>("roomNote");
            _aboard = menu.Q<Label>("roomAboard");
            _rows = menu.Q<VisualElement>("roomRows");
            _watch = menu.Q<Toggle>("roomWatch");
            _start = menu.Q<Button>("roomStart");
            _leave = menu.Q<Button>("roomLeave");
            _copy.clicked += Copy;
            _start.clicked += Start;
            _leave.clicked += () => _session?.Leave();
            _watch.RegisterValueChangedCallback(changed => _session?.Watch(changed.newValue));
        }

        public bool Up => !_plate.ClassListContains("hidden");

        public void Hide()
        {
            _plate.AddToClassList("hidden");
            _shown = null;
        }

        /// <summary>
        /// The session's room as its roster last came, said again where anything shown has
        /// changed: the roster, the note under it, or the seconds a quick game has left.
        /// </summary>
        public void Show(OnlineSession session, long nowMs)
        {
            RoomRoster? roster = session.Roster;
            if (roster == null)
            {
                return;
            }

            bool entering = !Up || _session != session;
            _session = session;
            bool ended = session.JustEnded && roster.Playing;
            if (!roster.Playing)
            {
                session.JustEnded = false;
            }

            bool begun = session.Beginning && !ended;
            long ends = RoomText.QuickEndsMs(roster, session.RosterHeardMs);
            int left = ends >= 0 ? RoomText.SecondsUntil(ends, nowMs) : -1;
            string status = RoomText.Status(roster, ended, begun, left);
            if (_copiedUntil >= 0f && Time.unscaledTime >= _copiedUntil)
            {
                _copiedUntil = -1f;
                _copy.text = Language.T("Copy code");
            }

            if (!entering && ReferenceEquals(roster, _shown) && status == _shownStatus && session.RoomNote == _shownNote)
            {
                return;
            }

            if (!ReferenceEquals(roster, _shown) || session.RoomNote != _shownNote)
            {
                // A new roster, or a refusal, is the server's answer: the host may ask again.
                _asked = false;
            }

            bool startNow = _queued && !roster.Playing && roster.YouHost();
            _queued = _queued && ended && roster.YouHost();
            _shown = roster;
            _shownStatus = status;
            _shownNote = session.RoomNote;
            _code.text = roster.Code;
            _status.text = status;
            _note.text = session.RoomNote;
            _note.EnableInClassList("hidden", session.RoomNote.Length == 0);
            bool nobodyPlays = roster.Seated().Count == 0;
            _start.text = Language.T(_queued || _asked ? "Starting…" : "Start");
            _start.SetEnabled(!(roster.Playing && !ended) && roster.YouHost() && !_queued && !_asked && !nobodyPlays);
            _watch.SetValueWithoutNotify(roster.YouWatch());
            _watch.SetEnabled(!roster.Playing);
            Seats(roster, session.Seats);
            _plate.RemoveFromClassList("hidden");
            if (entering)
            {
                (_start.enabledSelf ? _start : _copy).Focus();
            }

            if (startNow)
            {
                Start();
            }
        }

        private void Start()
        {
            RoomRoster? roster = _shown;
            if (_session == null || roster == null || !roster.YouHost() || _asked)
            {
                return;
            }

            bool ended = _session.JustEnded && roster.Playing;
            if (roster.Playing && !ended)
            {
                return;
            }

            _asked = true;
            _start.SetEnabled(false);
            _start.text = Language.T("Starting…");
            if (roster.Playing)
            {
                _queued = true;
                return;
            }

            _session.StartMatch();
        }

        private void Copy()
        {
            if (_shown == null)
            {
                return;
            }

            GUIUtility.systemCopyBuffer = _shown.Code;
            _copy.text = Language.T("Copied");
            _copiedUntil = Time.unscaledTime + 1.5f;
        }

        /// <summary>Every seat of the match, a line each: the players in seat order, then the bots' — and after them a line for each who watches.</summary>
        private void Seats(RoomRoster roster, int seats)
        {
            _rows.Clear();
            List<RoomRoster.Player> seated = roster.Seated();
            int players = Mathf.Min(seated.Count, seats);
            _aboard.text = RoomText.Aboard(players, seats);
            for (int seat = 0; seat < seats; seat++)
            {
                VisualElement row = Row((seat + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (seat >= players)
                {
                    row.Add(Name(Language.T("A bot takes this seat"), "room-bot"));
                    continue;
                }

                Player(row, seated[seat], roster);
            }

            foreach (RoomRoster.Player player in roster.Players)
            {
                if (player.Watching)
                {
                    VisualElement row = Row("·");
                    Player(row, player, roster);
                    row.Add(Tag(Language.T("watching"), null));
                }
            }
        }

        private VisualElement Row(string lead)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("room-row");
            Label seat = new Label(lead);
            seat.AddToClassList("room-seat");
            row.Add(seat);
            _rows.Add(row);
            return row;
        }

        private static void Player(VisualElement row, RoomRoster.Player player, RoomRoster roster)
        {
            bool isYou = roster.You >= 0 && roster.You < roster.Players.Count && ReferenceEquals(roster.Players[roster.You], player);
            row.Add(Name(player.Name, isYou ? "room-you" : null));
            if (player.Bot)
            {
                row.Add(Tag(Language.T("gone · a bot plays"), null));
            }

            if (player.Host)
            {
                row.Add(Tag(Language.T("host"), "room-host"));
            }

            if (isYou)
            {
                row.Add(Tag(Language.T("you"), "room-host"));
            }
        }

        private static Label Name(string text, string? kind)
        {
            Label name = new Label(text);
            name.AddToClassList("room-name");
            if (kind != null)
            {
                name.AddToClassList(kind);
            }

            return name;
        }

        private static Label Tag(string text, string? kind)
        {
            Label tag = new Label(text);
            tag.AddToClassList("room-tag");
            if (kind != null)
            {
                tag.AddToClassList(kind);
            }

            return tag;
        }
    }
}

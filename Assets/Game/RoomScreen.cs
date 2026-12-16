using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SinkingShip.Core;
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
    ///
    /// Beside it stands the room's match (the Rust port's ADR 0120, amended): its ship, seats,
    /// bots, rules and time of day. The host of a room of its own changes them while it waits,
    /// on the main menu's fields — the fleet and the bot tiers as tiles (TilePicker) — each
    /// change sent to the server (OnlineSession.Choose); everyone else, and everyone in a quick
    /// game, whose match is the server's, or while the match is on, reads it as lines of words
    /// (RoomText.Choices), as the Rust port's guests do, never a field that does nothing. Both
    /// follow the room's roster as it comes, and again when the server refuses a choice.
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
        private readonly VisualElement _match;
        private readonly VisualElement _choose;
        private readonly VisualElement _read;
        private readonly TilePicker _ship;
        private readonly DropdownField _seats;
        private readonly TilePicker _tier;
        private readonly DropdownField _time;
        private readonly Toggle _fast;
        private readonly Toggle _bonuses;

        /// <summary>The ships and tiers the main menu offers, by name; the seats each ship takes, read once.</summary>
        private List<string> _shipNames = new List<string>();
        private List<string> _tierNames = new List<string>();
        private Fleet? _fleet;
        private readonly Dictionary<string, ShipLayout?> _layouts = new Dictionary<string, ShipLayout?>();

        /// <summary>The ships and tiers the fields list as shown, the room's own among them.</summary>
        private List<string> _shownShips = new List<string>();
        private List<string> _shownTiers = new List<string>();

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
            _match = menu.Q<VisualElement>("roomMatch");
            _choose = menu.Q<VisualElement>("roomChoose");
            _read = menu.Q<VisualElement>("roomShown");
            _ship = new TilePicker(menu.Q<VisualElement>("roomFleet"));
            _seats = menu.Q<DropdownField>("roomSeats");
            _tier = new TilePicker(menu.Q<VisualElement>("roomTiers"));
            _time = menu.Q<DropdownField>("roomTime");
            _fast = menu.Q<Toggle>("roomFast");
            _bonuses = menu.Q<Toggle>("roomBonuses");
            _ship.Picked += () => Choose(true);
            _seats.RegisterValueChangedCallback(_ => Choose(false));
            _tier.Picked += () => Choose(false);
            _time.RegisterValueChangedCallback(_ => Choose(false));
            _fast.RegisterValueChangedCallback(_ => Choose(false));
            _bonuses.RegisterValueChangedCallback(_ => Choose(false));
        }

        /// <summary>The ships and bot tiers the main menu offers, a host's to choose from: its fleet's, read once.</summary>
        public void Offer(List<string> ships, List<string> tiers, Fleet fleet)
        {
            _shipNames = new List<string>(ships);
            _tierNames = new List<string>(tiers);
            _fleet = fleet;
        }

        /// <summary>Has the room said again on its next showing: the language changed.</summary>
        public void Reword()
        {
            _shown = null;
            _ship.Reword();
            _tier.Reword();
        }

        public bool Up => !_plate.ClassListContains("hidden");

        public void Hide()
        {
            _plate.AddToClassList("hidden");
            _match.AddToClassList("hidden");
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
            Seats(roster, roster.Choices.Seats);
            ShowMatch(roster);
            _plate.RemoveFromClassList("hidden");
            _match.RemoveFromClassList("hidden");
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

        /// <summary>
        /// The room's match as the roster has it: on the host's fields in a room of its own that
        /// waits, and as lines to read for everyone else.
        /// </summary>
        private void ShowMatch(RoomRoster roster)
        {
            RoomChoices choices = roster.Choices;
            bool hosts = roster.YouHost() && !roster.Quick && !roster.Playing;
            _choose.EnableInClassList("hidden", !hosts);
            _read.EnableInClassList("hidden", hosts);
            if (!hosts)
            {
                Read(choices);
                return;
            }

            Offer(_ship, ref _shownShips, Listing(_shipNames, choices.Ship), choices.Ship);
            ShipLayout? layout = Layout(choices.Ship);
            List<int> counts = layout != null ? MenuText.SeatCounts(layout.MinSeats, layout.MaxSeats) : new List<int>();
            if (!counts.Contains(choices.Seats))
            {
                counts.Add(choices.Seats);
            }

            _seats.choices = counts.ConvertAll(count => count.ToString(CultureInfo.InvariantCulture));
            _seats.SetValueWithoutNotify(choices.Seats.ToString(CultureInfo.InvariantCulture));
            Offer(_tier, ref _shownTiers, Listing(_tierNames, choices.BotTier), choices.BotTier);
            _time.choices = new List<string>(Array.ConvertAll(Dusk.Names, name => Language.T(name)));
            int time = Array.IndexOf(RoomChoices.Times, choices.Time);
            _time.SetValueWithoutNotify(time >= 0 && time < _time.choices.Count ? _time.choices[time] : choices.Time);
            _fast.SetValueWithoutNotify(choices.Fast);
            _bonuses.SetValueWithoutNotify(choices.Bonuses);
        }

        /// <summary>Tiles to the names listed, laid anew only when the names change (a tile keeps the focus), the room's own picked.</summary>
        private static void Offer(TilePicker tiles, ref List<string> shown, List<string> listed, string picked)
        {
            if (!listed.SequenceEqual(shown))
            {
                shown = listed;
                tiles.Offer(shown, Math.Max(0, shown.IndexOf(picked)));
                return;
            }

            tiles.Pick(Math.Max(0, shown.IndexOf(picked)), false);
        }

        /// <summary>The room's match as lines to read: each choice's name, and what was chosen.</summary>
        private void Read(RoomChoices choices)
        {
            _read.Clear();
            foreach (KeyValuePair<string, string> line in RoomText.Choices(choices))
            {
                VisualElement row = new VisualElement();
                row.AddToClassList("choice");
                row.AddToClassList("room-line");
                Label name = new Label(line.Key);
                name.AddToClassList("choice-name");
                Label value = new Label(line.Value);
                value.AddToClassList("room-value");
                row.Add(name);
                row.Add(value);
                _read.Add(row);
            }
        }

        /// <summary>The names a field offers: the menu's, and the room's own where the menu has it not.</summary>
        private static List<string> Listing(List<string> offered, string own)
        {
            List<string> listed = new List<string>(offered);
            if (own.Length != 0 && !listed.Contains(own))
            {
                listed.Add(own);
            }

            return listed;
        }

        /// <summary>A ship of the fleet by name, read once; null for none.</summary>
        private ShipLayout? Layout(string ship)
        {
            if (_fleet == null || ship.Length == 0)
            {
                return null;
            }

            if (!_layouts.TryGetValue(ship, out ShipLayout? layout))
            {
                layout = _fleet.Layout(ship);
                _layouts[ship] = layout;
            }

            return layout;
        }

        /// <summary>
        /// The host's fields as they stand, sent as the room's match: a new ship's seats as near
        /// those chosen as she takes them.
        /// </summary>
        private void Choose(bool shipChanged)
        {
            RoomRoster? roster = _shown;
            if (_session == null || roster == null || !roster.YouHost() || roster.Quick || roster.Playing)
            {
                return;
            }

            string ship = _ship.Value.Length != 0 ? _ship.Value : roster.Choices.Ship;
            int seats = int.TryParse(_seats.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed) ? typed : 0;
            ShipLayout? layout = Layout(ship);
            if (shipChanged && layout != null)
            {
                seats = layout.SeatsNear(seats);
            }

            MatchChoices choices = new MatchChoices
            {
                Ship = ship,
                Seats = seats,
                BotTier = _tier.Value.Length != 0 ? _tier.Value : roster.Choices.BotTier,
                Fast = _fast.value,
                Bonuses = _bonuses.value,
            };
            int time = Math.Max(0, Math.Min(_time.index, RoomChoices.Times.Length - 1));
            _session.Choose(choices, RoomChoices.Times[time]);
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

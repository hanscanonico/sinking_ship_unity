using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Game
{
    /// <summary>
    /// A person playing on a server (SH12), the Godot game's OnlinePlay without its scenes: it
    /// connects where an OnlineLink says, creates the room, joins it by its code or asks for a
    /// quick game, and holds the room while its players wait, the host starting the match. It
    /// outlives the scene, which is loaded anew for every match and for the menu (MatchLoop):
    /// the one Current session, polled every frame by whichever MatchLoop is up. The menu shows
    /// its room (RoomScreen) and, once it is over, why (OnlineMenu); a match begun is played
    /// from it (TakeBegun), its seat this player's keys (LocalInputSource) through the server's
    /// RemoteMatch — or, for a player who chose to watch, no seat at all.
    ///
    /// A BEGIN outside a room is not one an honest server sends, and plays nothing; nor one
    /// sooner than MinBuildGapMs after the last, as a server's matches come a whole match
    /// apart. Every way out — a refusal outside a room, the room closed, the connection never
    /// made or lost, the player leaving — hangs up and says so once (Ended, EndNote, Rejoin).
    /// A frame as long as the server's silence_timeout after the one before — a stalled
    /// machine, a load — is remembered, and the end of the connection that follows within
    /// AwayGraceMs is told as that.
    ///
    /// Not ported: the feed's lines for a player leaving mid-match, and the results' count
    /// down to a quick game's next match.
    /// </summary>
    public sealed class OnlineSession
    {
        public const long MinBuildGapMs = 1000;
        public const long AwayGraceMs = 3000;

        public const string NoConnection = "Could not reach the server: try again later.";
        public const string Lost = "The connection to the server was lost.";
        public const string Away = "This game stalled too long, and the server let it go.";

        /// <summary>What the player is told of each refusal, in a sentence, by RoomCodec.Refusal.</summary>
        public static readonly string[] Refusals =
        {
            "This game is another version than the server's: update it.",
            "This game's match data is not the server's: update it.",
            "The server could not read what this game sent it.",
            "The server does not take that name: choose another.",
            "The server stopped hearing from this game and let it go.",
            "Too many tries at room codes: wait a minute and try again.",
            "This game sent the server too much at once and was let go.",
            "This game fell behind the server and was let go.",
            "The server's sinking did not check out: this game left it.",
            "The server is full: try again later.",
            "No room has that code: check it with the room's host.",
            "That room is full.",
            "That room's match is on: try again once it ends.",
            "Only the room's host can start the match.",
            "This game is in a room already.",
            "The room has closed.",
            "The server is busy: try again in a moment.",
            "Everyone here watches: someone has to play.",
            "The server does not play that match: choose another.",
        };

        /// <summary>The session in play, across the scene's loads; null when none is.</summary>
        public static OnlineSession? Current { get; private set; }

        public readonly OnlineLink Link;

        private readonly RoomClient _room;
        private readonly WebSocketTransport? _socket;
        private readonly Func<long> _clock;
        private readonly long _silenceMs;
        private long _builtMs = -1;
        private long _frameMs = -1;
        private long _awayMs = -1;
        private bool _welcomed;

        /// <summary>A match begun and not yet taken up by a MatchLoop; null while none waits.</summary>
        private Begun? _begun;

        /// <summary>The code of the room last shown: Rejoin's, should the connection drop.</summary>
        public string Code { get; private set; } = "";

        /// <summary>When the room's roster last came, by the session's clock: a quick game counts down from then.</summary>
        public long RosterHeardMs { get; private set; } = -1;

        /// <summary>A refusal heard in a room, for the room to show under it; "" for none.</summary>
        public string RoomNote { get; set; } = "";

        /// <summary>Whether a match scene of this session's is up: refusals and rosters then change nothing shown.</summary>
        public bool Playing { get; set; }

        /// <summary>
        /// Whether the player has come back to the room from the results of its match, which the
        /// server holds a moment (ServerRules.finished_linger) before the room waits again.
        /// </summary>
        public bool JustEnded { get; set; }

        /// <summary>Whether the session is over, why, and the room it offers to rejoin ("" for none).</summary>
        public bool Ended { get; private set; }
        public string EndNote { get; private set; } = "";
        public string Rejoin { get; private set; } = "";

        /// <summary>Whether the player had been in a room when the session ended.</summary>
        public bool WasInRoom => Code.Length != 0;

        /// <summary>Something shown changed: the room, or the session's end.</summary>
        public event Action? Changed;

        /// <summary>
        /// A match begun, as RoomClient handed it: its config, this player's seat (-1 to watch),
        /// the match to step and its source, and the time of day its room chose it drawn in.
        /// </summary>
        public sealed class Begun
        {
            public readonly MatchConfig Config;
            public readonly int Seat;
            public readonly RemoteMatch Match;
            public readonly LocalInputSource? Local;
            public readonly string[] Names;
            public readonly TimeOfDay Time;

            public Begun(MatchConfig config, int seat, RemoteMatch match, LocalInputSource? local, string[] names, TimeOfDay time)
            {
                Config = config;
                Seat = seat;
                Match = match;
                Local = local;
                Names = names;
                Time = time;
            }
        }

        /// <summary>
        /// A session where a link says, over a room client — one on a wire of its own a test
        /// hands in, or one dialled here when none is — timed by a clock in milliseconds.
        /// </summary>
        public OnlineSession(OnlineLink link, MatchRules matchRules, NetRules netRules, ServerRules serverRules, Func<long> clock, RoomClient? room = null)
        {
            Link = link;
            _clock = clock;
            _silenceMs = (long)(serverRules.SilenceTimeout * 1000.0);
            if (room == null)
            {
                _socket = new WebSocketTransport();
                _socket.Dial(link.ServerUrl);
                room = new RoomClient(_socket, matchRules, netRules, link.PlayerName, new ThreadWork());
            }

            _room = room;
            _room.Welcomed += OnWelcomed;
            _room.Refused += OnRefused;
            _room.RosterChanged += OnRosterChanged;
            _room.Began += OnBegan;
            _room.Closed += OnClosed;
        }

        /// <summary>Starts a session as the current one, hanging up any before it.</summary>
        public static OnlineSession Start(OnlineSession session)
        {
            Current?.HangUp();
            Current = session;
            return session;
        }

        /// <summary>Lets the current session go once its end has been shown.</summary>
        public static void Forget()
        {
            Current?.HangUp();
            Current = null;
        }

        /// <summary>The room as its roster last came; null outside one.</summary>
        public RoomRoster? Roster => _room.Roster;

        /// <summary>
        /// Whether this player's next match has begun and is still being made — her sinking
        /// baked here on a thread of its own (ThreadWork), or her scene loaded —: the room says
        /// it is coming.
        /// </summary>
        public bool Beginning => _begun != null || (_room.State == RoomClient.ClientState.Playing && !Playing);

        /// <summary>Whether a match begun waits to be taken up.</summary>
        public bool MatchWaiting => _begun != null;

        /// <summary>What has come since the last frame read; the session's end noticed as it comes.</summary>
        public void Poll()
        {
            if (Ended)
            {
                return;
            }

            long now = _clock();
            if (_welcomed && _frameMs >= 0 && now - _frameMs >= _silenceMs)
            {
                _awayMs = now;
            }

            _frameMs = now;
            _socket?.Poll();
            _room.Poll();
        }

        /// <summary>The match begun, handed over once.</summary>
        public Begun? TakeBegun()
        {
            Begun? begun = _begun;
            _begun = null;
            return begun;
        }

        public void StartMatch()
        {
            if (!Ended)
            {
                _room.StartMatch();
            }
        }

        public void Watch(bool on)
        {
            if (!Ended)
            {
                _room.Watch(on);
            }
        }

        /// <summary>Asks for the room's match to be the one choices make, drawn at a time of day: the host's, in a room of its own that waits.</summary>
        public void Choose(MatchChoices choices, string timeOfDay)
        {
            if (!Ended)
            {
                _room.Choose(choices, timeOfDay);
            }
        }

        /// <summary>Leaves, for the Online screen, saying nothing.</summary>
        public void Leave()
        {
            End("", "");
        }

        /// <summary>What the player is told of a refusal.</summary>
        public static string Refusal(int reason)
        {
            return Language.T(reason >= 0 && reason < Refusals.Length ? Refusals[reason] : "The server refused this game.");
        }

        private void OnWelcomed()
        {
            _welcomed = true;
            if (Link.Create)
            {
                _room.CreateRoom();
            }
            else if (Link.Quick)
            {
                _room.QuickGame();
            }
            else
            {
                _room.JoinRoom(Link.Room);
            }
        }

        private void OnRefused(int reason)
        {
            // What is refused while a match is on — a second START sent before its BEGIN came,
            // say — changes nothing of it.
            if (Playing)
            {
                return;
            }

            if (_room.Roster != null)
            {
                RoomNote = Refusal(reason);
                Changed?.Invoke();
            }
            else
            {
                End(Refusal(reason), "");
            }
        }

        private void OnRosterChanged(RoomRoster? roster)
        {
            RosterHeardMs = _clock();
            if (Playing)
            {
                return;
            }

            if (roster == null)
            {
                End(Refusal((int)RoomCodec.Refusal.RoomClosed), "");
                return;
            }

            Code = roster.Code;
            Changed?.Invoke();
        }

        private void OnBegan(MatchConfig config, int seat)
        {
            if (_room.Roster == null)
            {
                return;
            }

            long now = _clock();
            if (_builtMs >= 0 && now - _builtMs < MinBuildGapMs)
            {
                return;
            }

            _builtMs = now;
            LocalInputSource? local = seat >= 0 ? new LocalInputSource(seat, 0.0) : null;
            RemoteMatch played = _room.Play(local);
            if (local != null)
            {
                local.Yaw = played.Client.Sim.State.Seats[seat].Facing;
            }
            TimeOfDay time = Dusk.Parse(_room.Played.Time) ?? TimeOfDay.Afternoon;
            _begun = new Begun(config, seat, played, local, SeatNames(config.Seats, seat), time);
            RoomNote = "";
            Changed?.Invoke();
        }

        private void OnClosed(int reason)
        {
            string note = Language.T(_welcomed ? Lost : NoConnection);
            bool away = _awayMs >= 0 && _clock() - _awayMs < AwayGraceMs;
            if (away && (reason < 0 || reason == (int)RoomCodec.Refusal.Timeout))
            {
                note = Language.T(Away);
            }
            else if (reason >= 0)
            {
                note = Refusal(reason);
            }

            bool dropped = reason < 0 || reason == (int)RoomCodec.Refusal.Timeout;
            End(note, dropped && RoomLivesOn() ? Code : "");
        }

        /// <summary>
        /// Whether the room this player was dropped from is still there to rejoin: the server
        /// closes a room as its last player goes, so only while another player still holds it.
        /// </summary>
        private bool RoomLivesOn()
        {
            RoomRoster? roster = _room.Roster;
            if (roster == null)
            {
                return false;
            }

            for (int index = 0; index < roster.Players.Count; index++)
            {
                if (index != roster.You && !roster.Players[index].Bot)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hangs up and says why, once, whatever comes after.</summary>
        private void End(string note, string rejoin)
        {
            if (Ended)
            {
                return;
            }

            HangUp();
            EndNote = note;
            Rejoin = rejoin;
            Changed?.Invoke();
        }

        /// <summary>Hangs up without a word.</summary>
        private void HangUp()
        {
            if (Ended)
            {
                return;
            }

            Ended = true;
            _begun = null;
            _room.Welcomed -= OnWelcomed;
            _room.Refused -= OnRefused;
            _room.RosterChanged -= OnRosterChanged;
            _room.Began -= OnBegan;
            _room.Closed -= OnClosed;
            _room.HangUp();
            _socket?.Poll();
        }

        /// <summary>
        /// Every seat's name as the room listed its players who play — seat order, a watcher
        /// never a seat — this player's as "You", and the seats nobody holds as their bots.
        /// </summary>
        private string[] SeatNames(int seats, int seat)
        {
            List<RoomRoster.Player> players = _room.Roster?.Seated() ?? new List<RoomRoster.Player>();
            string[] names = new string[seats];
            for (int each = 0; each < seats; each++)
            {
                names[each] = each == seat ? Language.T("You")
                    : each < players.Count ? players[each].Name
                    : Language.F("Bot %d", each);
            }

            return names;
        }
    }
}

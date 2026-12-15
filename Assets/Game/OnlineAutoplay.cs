using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Game
{
    /// <summary>
    /// `--connect=ws://HOST:PORT --create|--room=CODE --name=NAME --autoplay [--start-at=N]`: a
    /// player on a server with nobody at the keys (the Godot game's OnlineAutoplay), a dev tool
    /// for filling a room. It goes through RoomClient as the Online screen does: says hello,
    /// creates a room or joins one by its code, and — the room's creator — chooses its match as
    /// the command line asks (--ship=, --seats=, --tier=, --fast, --no-bonuses, --time=) and
    /// starts it once StartAt players are in. A bot of the match's tier plays its seat from the client, and
    /// the match is stepped at 30 Hz as the scene steps one (Frame). It says what happens to it,
    /// a line each, and is Done — Status 0, or 1 for anything gone wrong — as the match ends or
    /// the connection does. No scene is built for it (MatchLoop).
    /// </summary>
    public sealed class OnlineAutoplay
    {
        public const string DefaultName = "Player";

        /// <summary>Players in the room created before its creator starts the match.</summary>
        public readonly int StartAt;

        private readonly OnlineLink _link;
        private readonly RoomClient? _room;
        private readonly WebSocketTransport? _socket;
        private readonly string _dataRoot;
        private readonly Action<string> _say;
        private readonly Action<string> _complain;

        /// <summary>The match its room's creator asks for, and the time of day; null to play the room's as it is.</summary>
        private readonly MatchChoices? _choices;
        private readonly string _time;
        private bool _chosen;
        private RemoteMatch? _match;
        private int _seat = -1;
        private bool _started;
        private double _accumulator;

        /// <summary>Whether it has finished, and how: 0 for a match played to its end, 1 for anything else.</summary>
        public bool Done { get; private set; }
        public int Status { get; private set; }

        /// <summary>
        /// An autoplay where a link says, over a room client — one on a wire of its own a test
        /// hands in, or one dialled here when none is —, saying its lines to say and its
        /// problems to complain — and, the room's creator, asking for the match choices make at a
        /// time of day ("" for the room's), when they are given.
        /// </summary>
        public OnlineAutoplay(
            OnlineLink link, int startAt, MatchRules matchRules, NetRules netRules, string dataRoot,
            Action<string> say, Action<string> complain, RoomClient? room = null, MatchChoices? choices = null, string time = "")
        {
            _link = link;
            _choices = choices;
            _time = time;
            StartAt = Math.Max(1, startAt);
            _dataRoot = dataRoot;
            _say = say;
            _complain = complain;
            if (link.Problems.Count != 0 || (!link.Create && link.Room.Length == 0))
            {
                _room = room;
                Quit(link.Problems.Count != 0 ? "online: " + link.Problems[0] : "online: --connect needs --create or --room=CODE", 1);
                return;
            }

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
            Say("connecting to " + link.ServerUrl);
        }

        /// <summary>The link the command line names, with a name to play under when it names none.</summary>
        public static OnlineLink LinkOf(MatchArguments args, ServerRules rules)
        {
            if (args.Name.Length == 0)
            {
                args.Name = DefaultName;
            }

            return OnlineLink.FromArgs(args, rules);
        }

        /// <summary>A frame of so many seconds: what has come read, and the match stepped by its beats at 30 Hz.</summary>
        public void Frame(double delta)
        {
            Poll();
            if (_match == null || Done)
            {
                return;
            }

            _accumulator = Math.Min(_accumulator + delta, Ticks.SecondsPerTick * 8);
            while (_accumulator >= Ticks.SecondsPerTick && !Done)
            {
                _accumulator -= Ticks.SecondsPerTick;
                Beat();
            }
        }

        /// <summary>What has come since the last frame read.</summary>
        public void Poll()
        {
            if (Done)
            {
                return;
            }

            _socket?.Poll();
            _room?.Poll();
        }

        /// <summary>One beat of the match, if one is played: its frame sent, what came taken in, a seat gone out said; its end said, and the connection hung up.</summary>
        public void Beat()
        {
            if (_match == null || Done)
            {
                return;
            }

            List<SimEvent> events = _match.Step();
            _socket?.Poll();
            foreach (SimEvent happened in events)
            {
                if (happened.Kind == SimEvent.EventKind.SeatOut)
                {
                    Say(MatchTranscript.Clock(happened.Tick) + " seat " + happened.Seat + " out · place " + happened.Place);
                }
            }

            if (!_match.Client.IsOver())
            {
                return;
            }

            Dictionary<string, object> view = _match.Client.View();
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)view["seats"];
            int place = _seat >= 0 && _seat < seats.Count ? (int)seats[_seat]["place"] : 0;
            string line = "match over at " + MatchTranscript.Clock((int)view["tick"]) + " · seat " + _seat + " placed " + place + " of " + seats.Count;
            Quit(line, 0);
        }

        private void OnWelcomed()
        {
            if (_link.Create)
            {
                _room!.CreateRoom();
            }
            else
            {
                _room!.JoinRoom(_link.Room);
            }
        }

        private void OnRefused(int reason)
        {
            Quit("refused: " + RefusalName(reason), 1);
        }

        private void OnRosterChanged(RoomRoster? roster)
        {
            if (roster == null)
            {
                return;
            }

            List<string> names = new List<string>();
            foreach (RoomRoster.Player player in roster.Players)
            {
                names.Add(player.Name + (player.Host ? " (host)" : "") + (player.Bot ? " (bot)" : ""));
            }

            Say("in room " + roster.Code + (roster.Playing ? " · playing" : "") + ": " + string.Join(", ", names)
                + " · " + roster.Choices.Ship + " · " + roster.Choices.Seats + " seats · " + roster.Choices.Time);
            if (_choices != null && !_chosen && roster.YouHost() && !roster.Quick && !roster.Playing)
            {
                _chosen = true;
                _room!.Choose(_choices, _time.Length != 0 ? _time : roster.Choices.Time);
            }

            if (roster.YouHost() && !roster.Playing && !_started && roster.Players.Count >= StartAt)
            {
                _started = true;
                _room!.StartMatch();
            }
        }

        private void OnBegan(MatchConfig config, int seat)
        {
            _seat = seat;
            Say("match begins · seed " + config.MatchSeed + " · " + config.Seats + " seats · playing seat " + seat);
            BotProfile? profile = BotProfile.ForTier(_dataRoot, config.BotTier);
            if (profile == null)
            {
                Quit("no bots of the tier " + config.BotTier + " in " + _dataRoot, 1);
                return;
            }

            _match = _room!.Play(seat >= 0 ? new BotInputSource(seat, profile, config) : null);
            _accumulator = 0.0;
        }

        private void OnClosed(int reason)
        {
            if (!Done)
            {
                Quit("connection closed: " + (reason < 0 ? "lost" : RefusalName(reason)), 1);
            }
        }

        private static string RefusalName(int reason)
        {
            return Enum.IsDefined(typeof(RoomCodec.Refusal), reason) ? ((RoomCodec.Refusal)reason).ToString() : reason.ToString();
        }

        /// <summary>Done, with a line said — or complained of, for anything gone wrong — and the connection hung up.</summary>
        private void Quit(string line, int status)
        {
            Done = true;
            Status = status;
            if (status == 0)
            {
                Say(line);
            }
            else
            {
                _complain(_link.PlayerName + " " + line);
            }

            _room?.HangUp();
            _socket?.Poll();
        }

        private void Say(string line)
        {
            _say(DateTime.Now.ToString("HH:mm:ss") + " " + _link.PlayerName + " " + line);
        }
    }
}

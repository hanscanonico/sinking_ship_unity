using System;
using System.Collections.Generic;
using System.Diagnostics;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Crowd
{
    /// <summary>
    /// One room's players, played on one thread: a quick game each, or a room made, chosen
    /// and started by its first player and joined by code by the rest; each seat walked by a
    /// Wanderer, or a bot, through the client's own prediction.
    /// </summary>
    public sealed class CrowdRoom
    {
        private sealed class Player
        {
            public readonly WebSocketTransport End;
            public readonly RoomClient Room;
            public RemoteMatch? Game;
            public bool Asked;
            public int LastTick = -1;
            public readonly Stopwatch SinceNew = Stopwatch.StartNew();
            public int WindowTicks;
            public double StallMs;
            public long Resims;
            public long Beats;

            public Player(WebSocketTransport end, RoomClient room)
            {
                End = end;
                Room = room;
            }
        }

        private readonly CrowdArgs _args;
        private readonly List<Player> _players = new List<Player>();
        private readonly RoomSeen _seen = new RoomSeen();
        private string _code = "";
        private bool _chosen;
        private Stopwatch? _started;

        /// <summary>Dials a room's count of players, named R{index}P{at}.</summary>
        public CrowdRoom(CrowdArgs args, int index, int count, MatchRules matchRules, NetRules netRules)
        {
            _args = args;
            for (int at = 0; at < count; at++)
            {
                WebSocketTransport end = new WebSocketTransport();
                end.Dial(args.Server);
                RoomClient room = new RoomClient(end, matchRules, netRules, "R" + index + "P" + at, new ThreadWork());
                Player player = new Player(end, room);
                room.Refused += why => Tally(_seen.Refused, RoomCodec.RefusalNames, why);
                room.Closed += why => Tally(_seen.Closed, RoomCodec.RefusalNames, why);
                room.Began += (config, seat) =>
                {
                    player.Game = room.Play(seat >= 0 ? Source(config, seat) : null);
                    player.LastTick = -1;
                    player.SinceNew.Restart();
                };
                _players.Add(player);
            }
        }

        /// <summary>Takes in what every player's socket heard.</summary>
        public void Read()
        {
            foreach (Player player in _players)
            {
                player.End.Poll();
                player.Room.Poll();
            }
        }

        /// <summary>Quick, or made, chosen, joined and started by its first player.</summary>
        public void Script()
        {
            RoomRoster? hostRoster = _players[0].Room.Roster;
            if (hostRoster != null)
            {
                _code = hostRoster.Code;
            }

            for (int at = 0; at < _players.Count; at++)
            {
                Player player = _players[at];
                if (player.Room.State != RoomClient.ClientState.Lobby || player.Asked)
                {
                    continue;
                }

                if (_args.Quick)
                {
                    player.Room.QuickGame();
                }
                else if (at == 0)
                {
                    player.Room.CreateRoom();
                }
                else if (_code.Length > 0)
                {
                    player.Room.JoinRoom(_code);
                }
                else
                {
                    continue;
                }

                player.Asked = true;
            }

            if (_args.Quick || _code.Length == 0)
            {
                return;
            }

            Player host = _players[0];
            if (!_chosen && host.Room.State == RoomClient.ClientState.Room)
            {
                MatchChoices choices = new MatchChoices { Ship = _args.Ship, Seats = _args.Seats };
                host.Room.Choose(choices, RoomChoices.Times[0]);
                _chosen = true;
            }

            RoomRoster? roster = host.Room.Roster;
            bool waiting = roster != null && !roster.Playing && Humans(roster) == _players.Count;
            bool again = _started == null || _started.Elapsed.TotalSeconds > 3.0;
            if (_chosen && waiting && host.Game == null && again)
            {
                host.Room.StartMatch();
                _started = Stopwatch.StartNew();
            }
        }

        /// <summary>One beat of every playing player's match.</summary>
        public void Beat()
        {
            Stopwatch timed = Stopwatch.StartNew();
            foreach (Player player in _players)
            {
                if (player.Game == null)
                {
                    continue;
                }

                player.Game.Step();
                MatchClient client = player.Game.Client;
                player.Resims += client.ResimTicks;
                player.Beats += 1;
                int tick = client.HostTick();
                if (tick > player.LastTick)
                {
                    if (player.LastTick >= 0)
                    {
                        player.WindowTicks += tick - player.LastTick;
                        player.StallMs = Math.Max(player.StallMs, player.SinceNew.Elapsed.TotalMilliseconds);
                    }

                    player.LastTick = tick;
                    player.SinceNew.Restart();
                }

                if (client.IsOver())
                {
                    _seen.Ended += 1;
                    player.Game = null;
                }
            }

            _seen.StepMs = Math.Max(_seen.StepMs, timed.Elapsed.TotalMilliseconds);
        }

        /// <summary>The window of span seconds just ended, and the next begun.</summary>
        public RoomSeen Window(double span)
        {
            RoomSeen seen = new RoomSeen
            {
                Refused = new SortedDictionary<string, int>(_seen.Refused),
                Closed = new SortedDictionary<string, int>(_seen.Closed),
                Ended = _seen.Ended,
                StepMs = _seen.StepMs,
            };
            _seen.StepMs = 0.0;
            foreach (Player player in _players)
            {
                if (player.Room.State != RoomClient.ClientState.Closed)
                {
                    seen.Connected += 1;
                }

                if (player.Game != null && player.WindowTicks > 0)
                {
                    seen.Playing += 1;
                    seen.Rates.Add(player.WindowTicks / span);
                    seen.StallMs = Math.Max(seen.StallMs, player.StallMs);
                    seen.ResimMean = Math.Max(seen.ResimMean, (double)player.Resims / Math.Max(1, player.Beats));
                }

                player.WindowTicks = 0;
                player.StallMs = 0.0;
                player.Resims = 0;
                player.Beats = 0;
            }

            return seen;
        }

        /// <summary>Every player hung up and its socket shut.</summary>
        public void HangUp()
        {
            foreach (Player player in _players)
            {
                player.Room.HangUp();
                player.End.Shut();
                player.End.Poll();
            }
        }

        private InputSource Source(MatchConfig config, int seat)
        {
            if (!_args.Bots)
            {
                return new Wanderer(seat);
            }

            BotProfile? profile = BotProfile.ForTier(_args.Data, config.BotTier);
            return profile == null ? new Wanderer(seat) : new BotInputSource(seat, profile, config);
        }

        private static int Humans(RoomRoster roster)
        {
            int count = 0;
            foreach (RoomRoster.Player player in roster.Players)
            {
                count += player.Bot ? 0 : 1;
            }

            return count;
        }

        private static void Tally(SortedDictionary<string, int> into, string[] names, int why)
        {
            string name = why >= 0 && why < names.Length ? names[why] : why.ToString(System.Globalization.CultureInfo.InvariantCulture);
            into.TryGetValue(name, out int held);
            into[name] = held + 1;
        }
    }
}

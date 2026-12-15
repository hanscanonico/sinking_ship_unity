using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// One room of a server (SH12): its code, the players in it — the first of them its host
    /// — and, once the host starts it, one match: a MatchHost whose seats are the players', in
    /// the order they joined, and bots' after them (D10). A member who watches takes no seat:
    /// the match is sent to them, and nothing of theirs reaches it. A player who goes
    /// mid-match leaves their seat to a bot that has watched it all along (ClientSeat); the
    /// match never waits for anyone. Once it is over the room waits again for its host. The
    /// room keeps what it measures — each tick's time, and in its wire what it sent each
    /// player — for the server's log.
    ///
    /// A match whose sinking is baked is made ready apart from the server's beat where its
    /// MatchWork runs work so (ADR 0118's amendment in the Rust port): the room is Starting
    /// meanwhile, its roster as it waits, and its match begins once the making is done.
    ///
    /// A tick's time is read from the clock the server is given (Godot reads the engine's
    /// Time.get_ticks_usec): the sim reads none of its own.
    /// </summary>
    public sealed class Room
    {
        public enum RoomPhase
        {
            Waiting,

            /// <summary>Its match being made ready apart from the beat (Making): BEGIN not yet sent.</summary>
            Starting,
            Playing,
            Finished,
        }

        /// <summary>A player in the room.</summary>
        public sealed class Member
        {
            public readonly int Peer;
            public readonly string Name;

            /// <summary>The seat the match gives this player; -1 while the room waits, and for one who watches.</summary>
            public int Seat = -1;

            /// <summary>Whether this member only watches the room's matches (GLOSSARY: Watch).</summary>
            public bool Watching;

            /// <summary>Whether the client has gone mid-match, its seat a bot's.</summary>
            public bool Gone;

            public Member(int peerId, string displayName)
            {
                Peer = peerId;
                Name = displayName;
            }
        }

        public readonly string Code;
        public RoomPhase Phase = RoomPhase.Waiting;

        /// <summary>
        /// Whether the room is a quick game's (RoomServer, QUICK): it starts on its own at
        /// StartsAt, or once it is full, and anyone asking for a quick game is put in.
        /// </summary>
        public bool Quick;

        /// <summary>The server beat a waiting quick game starts at; -1 for any other room.</summary>
        public int StartsAt = -1;

        /// <summary>The match it plays, as its host chose it or the server for a quick game (RoomServer, CHOICES).</summary>
        public RoomChoices Choices = new RoomChoices();

        /// <summary>Whether its match, starting or on, is of a heavy ship's (ServerRules.HeavyShips).</summary>
        public bool Heavy;
        public readonly List<Member> Members = new List<Member>();

        /// <summary>The match while it plays and lingers; null while the room waits.</summary>
        public MatchHost? Host;

        /// <summary>The room's share of the server's transport: its players' inputs in, its snapshots out.</summary>
        public readonly SharedTransport Wire;
        public MatchTranscript? Transcript;

        /// <summary>Its match being made ready while the room is Starting; null otherwise.</summary>
        public Making<ReadyMatch>? Making;

        /// <summary>The server beat its match began at: what its players' loading is counted from.</summary>
        public int Begun;

        /// <summary>
        /// Whether every player of its match has sent a frame, or LoadTimeout is over since it
        /// began: it steps only then, so a player whose bake is slow plays from the countdown's
        /// first tick.
        /// </summary>
        public bool Loaded;

        /// <summary>The server beat the room last changed at: what idles it, or ends its linger.</summary>
        public int Since;

        /// <summary>Microseconds each tick of the match took to step, bots, sim and snapshots.</summary>
        public readonly List<long> StepUsec = new List<long>();

        /// <summary>Seat → the ClientSeat a player's frames come through.</summary>
        private readonly Dictionary<int, ClientSeat> _seats = new Dictionary<int, ClientSeat>();
        private readonly Func<long> _microseconds;

        /// <summary>A room under a code over a share of a transport, made on a beat, its ticks timed by a clock in microseconds — none, all zero.</summary>
        public Room(string roomCode, Transport through, int beat, Func<long>? microseconds = null)
        {
            Code = roomCode;
            Wire = new SharedTransport(through);
            Since = beat;
            _microseconds = microseconds ?? (() => 0L);
        }

        /// <summary>The players whose clients are still here, in seat order.</summary>
        public List<Member> Present()
        {
            List<Member> here = new List<Member>();
            foreach (Member member in Members)
            {
                if (!member.Gone)
                {
                    here.Add(member);
                }
            }

            return here;
        }

        /// <summary>The peer that starts the match: the first player still here; -1 with none.</summary>
        public int HostPeer()
        {
            List<Member> here = Present();
            return here.Count > 0 ? here[0].Peer : -1;
        }

        public Member? MemberOf(int peer)
        {
            foreach (Member each in Members)
            {
                if (each.Peer == peer)
                {
                    return each;
                }
            }

            return null;
        }

        public void Add(int peer, string displayName, int beat)
        {
            Members.Add(new Member(peer, displayName));
            Since = beat;
        }

        /// <summary>
        /// A wanted name as one no member of the room goes by, in any case: itself when it is
        /// free, else with the first number from 2 that frees it after it — "Bea 2" — cut to fit
        /// so many letters. Two players under one name would read as one in the room, the match
        /// and its results.
        /// </summary>
        public string FreeName(string wanted, int longest)
        {
            HashSet<string> taken = new HashSet<string>();
            foreach (Member each in Members)
            {
                taken.Add(each.Name.ToLowerInvariant());
            }

            string given = wanted;
            int number = 2;
            while (taken.Contains(given.ToLowerInvariant()))
            {
                string suffix = " " + number.ToString(CultureInfo.InvariantCulture);
                int keep = SimMath.Min(SimMath.Max(longest - suffix.Length, 1), wanted.Length);
                given = ServerRules.StripEdges(wanted.Substring(0, keep)) + suffix;
                number += 1;
            }

            return given;
        }

        /// <summary>
        /// Takes a peer out of the room: struck from the list while it waits, its seat handed
        /// to a bot while its match is on.
        /// </summary>
        public void Remove(int peer, int beat)
        {
            Member? leaving = MemberOf(peer);
            if (leaving == null)
            {
                return;
            }

            Since = beat;
            if (Phase == RoomPhase.Waiting || Phase == RoomPhase.Starting)
            {
                Members.Remove(leaving);
                return;
            }

            leaving.Gone = true;
            Host?.Release(peer);
            if (_seats.TryGetValue(leaving.Seat, out ClientSeat? seat))
            {
                seat.HandToBot();
            }
        }

        /// <summary>Whether the room has a member who plays rather than watches: a match needs one.</summary>
        public bool HasPlayers()
        {
            foreach (Member each in Members)
            {
                if (!each.Watching)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How many of its members play rather than watch: each takes a seat.</summary>
        public int Players()
        {
            int count = 0;
            foreach (Member each in Members)
            {
                count += each.Watching ? 0 : 1;
            }

            return count;
        }

        /// <summary>
        /// Starts a match made ready: a seat for each player who does not watch, in the order
        /// they joined, from its bots — one per seat, by id — the rest of them bots; each watcher
        /// sent the match without a seat. It speaks a codec, the room protocol's
        /// (RoomServer.DataHash) — or, with none, the match's own.
        /// </summary>
        public void Start(ReadyMatch ready, NetRules netRules, int beat, WireCodec? codec = null)
        {
            MatchConfig config = ready.Config;
            List<InputSource> bots = ready.Bots;
            List<InputSource> sources = new List<InputSource>(bots);
            _seats.Clear();
            int index = 0;
            foreach (Member player in Members)
            {
                player.Seat = -1;
                if (player.Watching)
                {
                    continue;
                }

                player.Seat = index;
                ClientSeat seat = new ClientSeat(new SeatBuffer(index), bots[index]);
                _seats[index] = seat;
                sources[index] = seat;
                index += 1;
            }

            Host = new MatchHost(new MatchRunner(ready.Sim, sources), Wire, netRules, codec);
            foreach (Member player in Members)
            {
                Host.Admit(player.Peer, _seats.TryGetValue(player.Seat, out ClientSeat? seat) ? seat.Buffer : null);
            }

            Wire.SentBytes.Clear();
            Wire.SentPackets.Clear();
            StepUsec.Clear();
            Transcript = new MatchTranscript();
            Transcript.Hit(Host.Runner.Sim.Schedule);
            Transcript.Bonuses(config);
            Making = null;
            Phase = RoomPhase.Playing;
            Since = beat;
            Begun = beat;
            Loaded = false;
        }

        /// <summary>Whether a seat of the match on is played by a bot.</summary>
        public bool IsBot(int seat)
        {
            return !_seats.TryGetValue(seat, out ClientSeat? played) || played.HandedOver;
        }

        /// <summary>
        /// One tick of the match, timed: it plays on, or — finished — sends its last snapshot
        /// again. Returns the tick's events.
        /// </summary>
        public List<SimEvent> Step(int beat)
        {
            long started = _microseconds();
            List<SimEvent> events = Host!.Step();
            if (Phase == RoomPhase.Playing)
            {
                StepUsec.Add(_microseconds() - started);
                Transcript!.Add(events);
                if (Host.IsOver())
                {
                    Transcript.Finish(Host.Runner);
                    Phase = RoomPhase.Finished;
                    Since = beat;
                }
            }

            return events;
        }

        /// <summary>Back to waiting for the host, the players who went struck off.</summary>
        public void Reopen(int beat)
        {
            Members.RemoveAll(member => member.Gone);
            foreach (Member player in Members)
            {
                player.Seat = -1;
            }

            Host = null;
            Making = null;
            _seats.Clear();
            Phase = RoomPhase.Waiting;
            Since = beat;
        }

        /// <summary>The roster as a peer is shown it: a watcher who went is left out, having no seat to hand a bot.</summary>
        public RoomRoster RosterFor(int peer)
        {
            RoomRoster roster = new RoomRoster();
            roster.Code = Code;
            roster.Playing = Phase == RoomPhase.Playing || Phase == RoomPhase.Finished;
            roster.Quick = Quick;
            roster.Choices = Choices.Copy();
            int hosting = HostPeer();
            foreach (Member player in Members)
            {
                if (player.Gone && player.Watching)
                {
                    continue;
                }

                if (player.Peer == peer)
                {
                    roster.You = roster.Players.Count;
                }

                roster.Players.Add(new RoomRoster.Player(player.Name, player.Peer == hosting, player.Gone, player.Watching));
            }

            return roster;
        }
    }
}

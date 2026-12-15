using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The results screen's numbers, built from the match's events and nothing else
    /// (D5): places, time dry and how each seat went out from SeatOut and MatchEnded,
    /// shoves landed from ShoveLanded, and knock-outs and who shoved each seat out from the
    /// credit each SeatOut carries.
    /// </summary>
    public sealed class MatchStats
    {
        public sealed class SeatStats
        {
            public int Seat;

            /// <summary>0 until the seat is out or the match has ended.</summary>
            public int Place;

            /// <summary>
            /// Ticks from the start of the brawl to going out or to the end; -1 while still
            /// dry in a match that has not ended.
            /// </summary>
            public int DryTicks = -1;

            /// <summary>One per shove that hit, however many bodies it hit.</summary>
            public int ShovesLanded;

            /// <summary>Seats out with this one's shove as their credit.</summary>
            public int Knockouts;

            /// <summary>The seat whose shove sent this one out — its SeatOut's credit — or -1.</summary>
            public int OutBy = -1;

            /// <summary>How it went out — its SeatOut's cause — or None while it is in.</summary>
            public PlayerState.Cause OutCause = PlayerState.Cause.None;

            public SeatStats(int seatId)
            {
                Seat = seatId;
            }

            public Dictionary<string, object> ToDict()
            {
                return new Dictionary<string, object>
                {
                    { "seat", Seat },
                    { "place", Place },
                    { "dry_ticks", DryTicks },
                    { "shoves_landed", ShovesLanded },
                    { "knockouts", Knockouts },
                    { "out_by", OutBy },
                    { "out_cause", (int)OutCause },
                };
            }
        }

        public List<SeatStats> Seats = new List<SeatStats>();
        public bool Ended;

        /// <summary>The tick the match ended on — was won, though play may go on — -1 before then.</summary>
        public int EndedTick = -1;

        /// <summary>The last seat dry once the match has ended; -1 before then, or for a draw.</summary>
        public int Winner = -1;

        /// <summary>The tick the brawl starts on, after the countdown: time dry counts from here.</summary>
        private readonly int _liveFrom;

        /// <summary>
        /// Each seat's last tick with a landed shove, so a shove hitting two bodies counts
        /// once.
        /// </summary>
        private readonly int[] _landedAt;

        public MatchStats(int seatCount, int liveFromTick)
        {
            _liveFrom = liveFromTick;
            for (int seat = 0; seat < seatCount; seat++)
            {
                Seats.Add(new SeatStats(seat));
            }

            _landedAt = new int[seatCount];
            for (int seat = 0; seat < seatCount; seat++)
            {
                _landedAt[seat] = -1;
            }
        }

        /// <summary>
        /// Counts a tick's events, up to the one that ends the match: once it is won, play may
        /// go on (the epilogue), but nothing in it changes the result (Rust ADR 0107).
        /// </summary>
        public void Add(List<SimEvent> events)
        {
            foreach (SimEvent simEvent in events)
            {
                if (Ended)
                {
                    // Won, play may go on (the epilogue), but nothing in it changes the result
                    // (Rust ADR 0107).
                    return;
                }

                switch (simEvent.Kind)
                {
                    case SimEvent.EventKind.ShoveLanded:
                        if (_landedAt[simEvent.Seat] != simEvent.Tick)
                        {
                            _landedAt[simEvent.Seat] = simEvent.Tick;
                            Seats[simEvent.Seat].ShovesLanded += 1;
                        }

                        break;
                    case SimEvent.EventKind.SeatOut:
                        SeatStats gone = Seats[simEvent.Seat];
                        gone.Place = simEvent.Place;
                        gone.DryTicks = DryUntil(simEvent.Tick);
                        gone.OutBy = simEvent.Credit;
                        gone.OutCause = simEvent.Cause;
                        if (simEvent.Credit != -1)
                        {
                            Seats[simEvent.Credit].Knockouts += 1;
                        }

                        break;
                    case SimEvent.EventKind.MatchEnded:
                        Ended = true;
                        EndedTick = simEvent.Tick;
                        Winner = simEvent.Seat;
                        if (Winner != -1)
                        {
                            Seats[Winner].Place = simEvent.Place;
                            Seats[Winner].DryTicks = DryUntil(simEvent.Tick);
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// The seat among candidates doing best so far: the most knock-outs credited, then
        /// the most shoves landed, then the lowest seat id; -1 when there are none.
        /// </summary>
        public int BestOf(List<int> candidates)
        {
            int best = -1;
            foreach (int seat in candidates)
            {
                if (best == -1 || Ahead(Seats[seat], Seats[best]))
                {
                    best = seat;
                }
            }

            return best;
        }

        /// <summary>
        /// Every seat, best place first; seats still without a place come last, in seat
        /// order. The order is total — the seat settles any tie — so the sort's own way with
        /// ties never shows.
        /// </summary>
        public List<SeatStats> Standings()
        {
            List<SeatStats> ranked = new List<SeatStats>(Seats);
            ranked.Sort((a, b) => PlacedBefore(a, b) ? -1 : (PlacedBefore(b, a) ? 1 : 0));
            return ranked;
        }

        public Dictionary<string, object> ToDict()
        {
            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();
            foreach (SeatStats line in Seats)
            {
                entries.Add(line.ToDict());
            }

            return new Dictionary<string, object> { { "ended", Ended }, { "winner", Winner }, { "seats", entries } };
        }

        private int DryUntil(int tick)
        {
            return SimMath.Max(tick - _liveFrom, 0);
        }

        private static bool Ahead(SeatStats a, SeatStats b)
        {
            if (a.Knockouts != b.Knockouts)
            {
                return a.Knockouts > b.Knockouts;
            }

            if (a.ShovesLanded != b.ShovesLanded)
            {
                return a.ShovesLanded > b.ShovesLanded;
            }

            return a.Seat < b.Seat;
        }

        private static bool PlacedBefore(SeatStats a, SeatStats b)
        {
            if ((a.Place == 0) != (b.Place == 0))
            {
                return b.Place == 0;
            }

            if (a.Place != b.Place)
            {
                return a.Place < b.Place;
            }

            return a.Seat < b.Seat;
        }
    }
}

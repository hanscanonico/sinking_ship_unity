using System;
using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Everything about a match that changes as it is played. MatchSim mutates it;
    /// ToDict() is the snapshot's state (D5).
    /// </summary>
    public sealed class MatchState
    {
        public enum MatchPhase
        {
            Countdown,
            Live,
            Ended,
        }

        /// <summary>The next tick to be stepped.</summary>
        public int Tick;

        public MatchPhase Phase = MatchPhase.Countdown;
        public long MatchSeed;

        /// <summary>The match stream (spawn shuffle). Its state is part of the snapshot.</summary>
        public SimRng Rng = null!;

        /// <summary>Indexed by seat id, ascending.</summary>
        public List<PlayerState> Seats = new List<PlayerState>();

        /// <summary>The ship's loose cargo, indexed as ShipLayout.Props (SH10).</summary>
        public List<PropState> Props = new List<PropState>();

        /// <summary>
        /// The bonuses lying in the match (#307) — at spots, loose, afloat (Rust ADR 0105) — in the
        /// order they came.
        /// </summary>
        public List<BonusState> Bonuses = new List<BonusState>();

        /// <summary>The id the next bonus to come gets (BonusState.Id): one more for each.</summary>
        public int BonusIds;

        /// <summary>Per railing of the layout, the hits it has left; a span at 0 is broken (SH10).</summary>
        public double[] RailingHp = Array.Empty<double>();

        /// <summary>
        /// Per piece of her (Pieces, SH33; the whole ship alone while she does not break),
        /// which of its axes the match stands on there as up (Faces.Up, SH32): whose faces are
        /// floors, and the frame the facing, look and move of every seat on it are in; -1 for a
        /// piece she has not broken into yet.
        /// </summary>
        public List<int> Up = new List<int> { (int)Faces.Up.Deck };

        /// <summary>The last stepped tick's events: hints for presentation, not state.</summary>
        public List<SimEvent> Events = new List<SimEvent>();

        /// <summary>
        /// BrokenRailings()'s last answer, and the hits it was worked out from: RailingHp is
        /// written in place by whoever hits a span, so the cache is kept by the hits it read.
        /// </summary>
        private List<int> _broken = new List<int>();
        private double[] _brokenFrom = Array.Empty<double>();

        /// <summary>
        /// The railings' hits as the last snapshot handed them out (ToDict): the next hands out
        /// the very same array while RailingHp is the same to the bit — a liner has more than a
        /// thousand railings, a snapshot is made every tick and a hit is rare. Never edited: a
        /// changed hit makes a new one, and nothing writes into a snapshot's.
        /// </summary>
        private double[]? _hpShown;

        /// <summary>A fresh id for a bonus coming now (BonusState.Id).</summary>
        public int NextBonusId()
        {
            BonusIds += 1;
            return BonusIds - 1;
        }

        public int Remaining()
        {
            int count = 0;
            foreach (PlayerState player in Seats)
            {
                if (!player.IsOut())
                {
                    count += 1;
                }
            }

            return count;
        }

        /// <summary>
        /// The winner once the match is won or over (MatchVerdict.Place, Rust ADR 0107): the one
        /// seat placed first alone, out or not — it keeps its place going out after its win —;
        /// -1 while playing, for a top place shared, and when the one seat of a match of one
        /// went out.
        /// </summary>
        public int Winner()
        {
            int first = -1;
            foreach (PlayerState player in Seats)
            {
                if (player.Place == 1)
                {
                    first = first == -1 ? player.Seat : -2;
                }
            }

            if (first < 0)
            {
                return -1;
            }

            return Seats.Count == 1 && Seats[first].IsOut() ? -1 : first;
        }

        /// <summary>
        /// Whether the match has its result: won, or over (Rust ADR 0107). Play may go on after
        /// it, the epilogue, and nothing in it changes the result.
        /// </summary>
        public bool Decided()
        {
            return Phase == MatchPhase.Ended || Winner() != -1;
        }

        /// <summary>The frame the seat of an entry — a seat of a snapshot — stands in: its piece's (Faces.Up).</summary>
        public static int UpOf(Dictionary<string, object> snapshot, Dictionary<string, object> entry)
        {
            return ((List<int>)snapshot["up"])[(int)entry["piece"]];
        }

        /// <summary>
        /// The entry of a seat among seats — a snapshot's, listed by id and maybe only some of
        /// them (SH22) — or none: null, where the Godot game hands back an empty dictionary.
        /// </summary>
        public static Dictionary<string, object>? EntryOf(List<Dictionary<string, object>> seats, int seat)
        {
            foreach (Dictionary<string, object> entry in seats)
            {
                if ((int)entry["seat"] == seat)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>
        /// The railings, by index, that the match has broken: worked out again only when
        /// RailingHp has changed since. Shared with every caller, so read it, never edit it.
        /// </summary>
        public List<int> BrokenRailings()
        {
            if (!Same(RailingHp, _brokenFrom))
            {
                _broken = BrokenIn(RailingHp);
                _brokenFrom = (double[])RailingHp.Clone();
            }

            return _broken;
        }

        /// <summary>Whether two lists of hits are the same, number for number, as Godot compares packed arrays.</summary>
        private static bool Same(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The railings' hits for a snapshot: the last one's while none has changed to the bit
        /// (_hpShown).
        /// </summary>
        private double[] HpShown()
        {
            if (_hpShown == null || !SameBits(RailingHp, _hpShown))
            {
                _hpShown = (double[])RailingHp.Clone();
            }

            return _hpShown;
        }

        /// <summary>Whether two lists of hits are the same bit for bit: what a snapshot shares.</summary>
        private static bool SameBits(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (BitConverter.DoubleToInt64Bits(a[index]) != BitConverter.DoubleToInt64Bits(b[index]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The railings, by index, broken in hp — a snapshot's "railing_hp".</summary>
        public static List<int> BrokenIn(double[] hp)
        {
            List<int> broken = new List<int>();
            for (int index = 0; index < hp.Length; index++)
            {
                if (hp[index] <= 0.0)
                {
                    broken.Add(index);
                }
            }

            return broken;
        }

        /// <summary>What ToDict() carries, one row per key in its order (SnapshotField).</summary>
        public static readonly IReadOnlyList<SnapshotField.Row> Fields = new[]
        {
            new SnapshotField.Row(
                "v", SnapshotField.Kind.Int, digest: false, why: "the snapshot format's version, not match state"),
            new SnapshotField.Row("tick", SnapshotField.Kind.Int),
            new SnapshotField.Row("match_seed", SnapshotField.Kind.Int, key: "seed"),
            new SnapshotField.Row("phase", SnapshotField.Kind.Int),
            new SnapshotField.Row("rng", SnapshotField.Kind.Int),
            new SnapshotField.Row("seats", SnapshotField.Kind.Records, fields: PlayerState.Fields),
            new SnapshotField.Row("props", SnapshotField.Kind.Records, fields: PropState.Fields),
            new SnapshotField.Row("bonuses", SnapshotField.Kind.Records, fields: BonusState.Fields),
            new SnapshotField.Row("bonus_ids", SnapshotField.Kind.Int),
            new SnapshotField.Row("railing_hp", SnapshotField.Kind.Amounts),
            new SnapshotField.Row("up", SnapshotField.Kind.Ints),
            new SnapshotField.Row(
                "events",
                SnapshotField.Kind.Records,
                fields: SimEvent.Fields,
                digest: false,
                why: "a report of the tick, not state; the golden transcripts pin them"),
        };

        /// <summary>
        /// The snapshot's state: its seed and its generator's state 64-bit numbers, its seats,
        /// props, bonuses and events lists of their entries, its railings' hits a double[] and
        /// its frames a list of ints. Each list is made as long as it will be at once: a liner's
        /// crates are hundreds, and a snapshot is made every tick.
        /// </summary>
        public Dictionary<string, object> ToDict(int version)
        {
            List<Dictionary<string, object>> seatEntries = new List<Dictionary<string, object>>(Seats.Count);
            foreach (PlayerState player in Seats)
            {
                seatEntries.Add(player.ToDict());
            }

            List<Dictionary<string, object>> propEntries = new List<Dictionary<string, object>>(Props.Count);
            foreach (PropState crate in Props)
            {
                propEntries.Add(crate.ToDict());
            }

            List<Dictionary<string, object>> bonusEntries = new List<Dictionary<string, object>>(Bonuses.Count);
            foreach (BonusState bonus in Bonuses)
            {
                bonusEntries.Add(bonus.ToDict());
            }

            List<Dictionary<string, object>> eventEntries = new List<Dictionary<string, object>>(Events.Count);
            foreach (SimEvent simEvent in Events)
            {
                eventEntries.Add(simEvent.ToDict());
            }

            return new Dictionary<string, object>
            {
                { "v", version },
                { "tick", Tick },
                { "seed", MatchSeed },
                { "phase", (int)Phase },
                { "rng", Rng.State },
                { "seats", seatEntries },
                { "props", propEntries },
                { "bonuses", bonusEntries },
                { "bonus_ids", BonusIds },
                { "railing_hp", HpShown() },
                { "up", new List<int>(Up) },
                { "events", eventEntries },
            };
        }

        /// <summary>
        /// The state a snapshot — a ToDict() of one — holds again, without the last tick's
        /// events: a report of that tick, not state. Of kept, the crates of the state it
        /// follows, each the snapshot has as it stands is its own again
        /// (PropState.FromSnapshot); those made anew go in made.
        /// </summary>
        public static MatchState FromDict(
            Dictionary<string, object> snapshot, List<PropState>? kept = null, List<PropState>? made = null)
        {
            MatchState state = new MatchState();
            state.Tick = (int)snapshot["tick"];
            state.Phase = (MatchPhase)(int)snapshot["phase"];
            state.MatchSeed = (long)snapshot["seed"];
            state.Rng = SeedStreams.Derive(state.MatchSeed, "match");
            state.Rng.State = (long)snapshot["rng"];
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["seats"])
            {
                state.Seats.Add(PlayerState.FromDict(entry));
            }

            state.Props = PropState.FromSnapshot(snapshot, kept, made);
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["bonuses"])
            {
                state.Bonuses.Add(BonusState.FromDict(entry));
            }

            state.BonusIds = (int)snapshot["bonus_ids"];
            state.RailingHp = (double[])((double[])snapshot["railing_hp"]).Clone();
            state.Up = new List<int>((List<int>)snapshot["up"]);
            return state;
        }
    }
}

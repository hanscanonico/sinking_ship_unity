using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// How bonuses come aboard (#307), the match data's (MatchRules.BonusRules): the kinds a
    /// bonus may be and their odds, when the first comes, how far apart the next ones come and
    /// by how much that varies, with no ceiling on how many lie aboard (Rust ADR 0104); and how
    /// they come loose (Rust ADR 0105) — on her open decks, knocked out of hands, dropped going
    /// out, spilled by her events, afloat alongside her — and how long one knocked loose
    /// settles (Rust ADR 0113). A seat takes any number of them, of any kind, each adding the
    /// whole of what one gives (SeatRules). Every time is on her sinking's clock, quickened with
    /// her on the fast clock (BonusPlan). The loose knobs default to off, the reference's rules,
    /// which a file without them (the reference's) plays. A match without bonuses has none.
    /// </summary>
    public sealed class BonusRules
    {
        /// <summary>
        /// The kinds a bonus may be, and per kind its odds: a weight, each kind's chance its
        /// share of their sum.
        /// </summary>
        public List<BonusKind> Kinds = new List<BonusKind>();

        public double[] Odds = System.Array.Empty<double>();

        /// <summary>
        /// When the first bonus comes, in seconds after the start; then the seconds from one to
        /// the next, give or take up to jitter.
        /// </summary>
        public double First;

        public double Interval;
        public double Jitter;

        /// <summary>
        /// Whether a planned bonus may come on her open decks — at a spawn of hers, dry and
        /// standing — as well as at the bonus spots of her rooms.
        /// </summary>
        public bool DeckSpots;

        /// <summary>
        /// How many of a seat's bonuses a landed, unbraced shove knocks loose (which, drawn from
        /// a stream of their own; as many as it has at most), and how far each flies along the
        /// shove, in metres, before it lies there or floats.
        /// </summary>
        public int KnockedLoose;

        public double KnockFlight = 1.5;

        /// <summary>
        /// Seconds a bonus knocked loose lies before anyone may take it, and before the seat it
        /// was knocked from and its shover may (Rust ADR 0113): each the longer of its own and
        /// the settle.
        /// </summary>
        public double LooseSettle;

        public double LoserWaits;
        public double KnockerWaits;

        /// <summary>Whether a seat going out drops every bonus it has where it was.</summary>
        public bool DropOnOut;

        /// <summary>
        /// The chance, 0…1, that one of her events spills bonuses: a funnel landing, her hull
        /// parting, water first pouring through an opening, an opening giving way, a crate lifted
        /// off its floor; then how many at most (1 to that), and how far round it they land, in m.
        /// </summary>
        public double SpillFunnel;

        public double SpillParted;
        public double SpillPour;
        public double SpillGaveWay;
        public double SpillCargo;
        public int SpillMost = 1;
        public double SpillSpread = 2.0;

        /// <summary>
        /// How far over an event's point its bonuses fall from, in metres (a deck's height, so
        /// they land on the floor there or the next under it); how high over her keel a parting's
        /// do (over all her decks); and between which shares of a fallen funnel's length from its
        /// base, 0…1 (Rust #117: the constants of Rust ADR 0105 put in the data).
        /// </summary>
        public double SpillLift = 1.5;

        public double PartedFrom = 100.0;
        public double SpillAlongNear = 0.3;
        public double SpillAlongFar = 1.0;

        /// <summary>
        /// How near another a bonus planned for her open decks may come, in metres (one a spawn);
        /// how little water under one afloat sets it down on the floor there; and how far over
        /// where a loose one falls from the floor it lands on is looked for.
        /// </summary>
        public double DeckClear = 0.5;

        public double AgroundDepth = 0.05;
        public double FallLift = 0.5;

        /// <summary>
        /// How far off another seat the Finder still shows what it carries, in metres (Rust ADR
        /// 0112): the game's drawing alone reads it, so it is no number of the match's.
        /// </summary>
        [Unhashed]
        public double FinderSeatRange = 30.0;

        /// <summary>
        /// From this share of her sinking on, a planned bonus comes afloat alongside her while
        /// fewer than SeaLeast float there; one with no place open comes so at any time while
        /// SeaLeast is above 0. It comes SeaOff metres off her side.
        /// </summary>
        public double SeaFrom = 1.0;

        public int SeaLeast;
        public double SeaOff = 3.0;

        /// <summary>
        /// How fast a bonus afloat off her drifts away from her, in m/s, and how far off her side
        /// or ends, in metres, it is lost.
        /// </summary>
        public double SeaDrift;

        public double AdriftAt = 30.0;

        /// <summary>
        /// A copy of the rules, their kinds the same ones, for a test to change without changing
        /// the loaded data.
        /// </summary>
        public BonusRules Copy()
        {
            BonusRules made = (BonusRules)MemberwiseClone();
            made.Kinds = new List<BonusKind>(Kinds);
            made.Odds = (double[])Odds.Clone();
            return made;
        }

        /// <summary>
        /// The kinds of the bonuses held names among the rules' kinds — a seat's
        /// (PlayerState.Bonuses), two of a kind listed twice — in its order; none in a match
        /// without bonuses (null rules).
        /// </summary>
        public static List<BonusKind> KindsOf(BonusRules? rules, IReadOnlyList<int> held)
        {
            List<BonusKind> found = new List<BonusKind>();
            if (rules != null)
            {
                foreach (int index in held)
                {
                    found.Add(rules.Kinds[index]);
                }
            }

            return found;
        }

        /// <summary>
        /// The kinds of the bonuses a seat has in a snapshot — whose seats are listed by id,
        /// maybe only some of them (SH22) — of a match played with the rules (KindsOf); none for
        /// a seat with none, or one the snapshot does not list.
        /// </summary>
        public static List<BonusKind> OfSeat(BonusRules? rules, Dictionary<string, object> snapshot, int seat)
        {
            Dictionary<string, object>? entry =
                MatchState.EntryOf((List<Dictionary<string, object>>)snapshot["seats"], seat);
            return entry != null ? KindsOf(rules, (List<int>)entry["bonuses"]) : new List<BonusKind>();
        }

        /// <summary>
        /// Every reason these rules cannot be played — their kinds' beside brawlRules, the
        /// match's, when they are given, for one of each and so for any number
        /// (BonusKind.Problems), and those of a seat holding one of every kind at once; empty
        /// when they can.
        /// </summary>
        public List<string> Problems(BrawlRules? brawlRules = null)
        {
            List<string> found = new List<string>();
            if (Kinds.Count == 0 || Odds.Length != Kinds.Count)
            {
                found.Add("bonus rules: a kind or more, and odds for each");
            }

            double total = 0.0;
            foreach (double odd in Odds)
            {
                if (odd < 0.0)
                {
                    found.Add("bonus rules: odds are 0 or more");
                }

                total += odd;
            }

            if (total <= 0.0)
            {
                found.Add("bonus rules: odds that sum to more than 0");
            }

            if (First < 0.0)
            {
                found.Add("bonus rules: the first bonus comes at the start or later");
            }

            if (Interval <= 0.0 || Jitter < 0.0 || Jitter >= Interval)
            {
                found.Add("bonus rules: a positive interval, its jitter 0 or more and under it");
            }

            double[] chances = { SpillFunnel, SpillParted, SpillPour, SpillGaveWay, SpillCargo };
            bool chanceOut = false;
            foreach (double chance in chances)
            {
                chanceOut = chanceOut || chance < 0.0 || chance > 1.0;
            }

            if (chanceOut || SpillMost < 1 || SpillSpread < 0.0)
            {
                found.Add("bonus rules: spill chances within 0…1, one or more a spill, a spread of 0 or more");
            }

            if (SpillLift < 0.0
                || PartedFrom <= 0.0
                || !(0.0 <= SpillAlongNear && SpillAlongNear <= SpillAlongFar && SpillAlongFar <= 1.0))
            {
                found.Add("bonus rules: a spill's lift of 0 or more, a parting's above 0, along a funnel within 0…1 nearest first");
            }

            if (DeckClear < 0.0 || AgroundDepth < 0.0 || FallLift < 0.0 || FinderSeatRange < 0.0)
            {
                found.Add("bonus rules: a deck's clearance, aground depth, fall lift and finder range of 0 or more");
            }

            if (KnockedLoose < 0 || KnockFlight < 0.0)
            {
                found.Add("bonus rules: a shove knocks 0 or more loose, 0 or more metres");
            }

            if (LooseSettle < 0.0 || LoserWaits < 0.0 || KnockerWaits < 0.0)
            {
                found.Add("bonus rules: a bonus knocked loose waits 0 or more seconds");
            }

            if (SeaFrom < 0.0 || SeaFrom > 1.0 || SeaLeast < 0 || SeaOff <= 0.0 || SeaDrift < 0.0 || AdriftAt <= SeaOff)
            {
                found.Add("bonus rules: afloat from a share 0…1, 0 or more kept, off her side and lost further off");
            }

            List<BonusKind> everything = new List<BonusKind>();
            foreach (BonusKind kind in Kinds)
            {
                if (kind == null)
                {
                    found.Add("bonus rules: a kind is missing");
                    continue;
                }

                found.AddRange(kind.Problems(brawlRules));
                everything.Add(kind);
            }

            if (brawlRules != null && found.Count == 0)
            {
                foreach (string problem in SeatRules.Of(brawlRules, null, everything).Problems(brawlRules))
                {
                    found.Add("bonus rules: a seat with every kind: " + problem);
                }
            }

            return found;
        }
    }
}

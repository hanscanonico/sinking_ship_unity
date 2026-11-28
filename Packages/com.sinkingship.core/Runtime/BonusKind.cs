using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a kind of bonus is (#307), the same for every one of it: its title, for the feed
    /// and the HUD; its size, which a Grab press reaches it by and its model stays inside; the
    /// colour it is drawn in, and the icon it is shown by; and what it gives the seat that
    /// takes it, through a rule there already is — a field a kind leaves unset leaves that
    /// rule as the brawl rules have it. One file per kind, Data/bonuses/NAME.json, as the prop
    /// kinds are. What a seat with it plays by is SeatRules'.
    /// </summary>
    public sealed class BonusKind
    {
        /// <summary>
        /// The file it was read from, under the Data folder, or none for one written inline or
        /// made in code: what tells a kind two readers each read from one file as the same kind
        /// (BotProfile.WorthOf), as the Godot game's one resource a file is.
        /// </summary>
        [Unsaved]
        public string ResourcePath = "";

        /// <summary>What the feed and the HUD call it.</summary>
        public string Title = "";

        /// <summary>
        /// The size every bonus of the kind is, in metres: what a Grab press reaches it by, and
        /// what its model stays inside.
        /// </summary>
        public double Radius;

        public double Height;

        /// <summary>The colour a bonus of the kind is drawn in: red, green, blue and alpha.</summary>
        public Vec4 Mark = new Vec4(1.0, 1.0, 1.0, 1.0);

        /// <summary>
        /// The icon a bonus of the kind is shown by, in its colour, by name: a glyph the scenes
        /// draw (BonusIcons); none, its colour alone.
        /// </summary>
        public string Icon = "";

        /// <summary>
        /// Whether it gives its taker a spare cold meter (Double life): when the taker's meter
        /// runs out in the sea it fills again, once, and the bonus is spent.
        /// </summary>
        public bool SpareMeter;

        /// <summary>
        /// How high its taker's jump lifts its feet, in metres (High jump;
        /// BrawlRules.JumpHeight), at the stamina a jump costs anyone; 0 leaves the brawl
        /// rules'. A railing holds back no body whose feet are over its top, so a jump higher
        /// than one stands clears it.
        /// </summary>
        public double JumpHeight;

        /// <summary>
        /// The combined deck slope its taker holds at standing idle, and the tilt past which a
        /// face is no floor to it, in degrees (Sure footing; BrawlRules.GripAngleDeg,
        /// BrawlRules.StandLimitDeg); 0 leaves the brawl rules'. The brace's hold, and the floor
        /// it flips to past it, stay theirs (brace_holds_to): the same for every seat.
        /// </summary>
        public double GripAngleDeg;

        public double StandLimitDeg;

        /// <summary>
        /// The share of a shove's knockback its taker takes, quick or charged, before a brace
        /// takes its own share off (Steady); 1, the whole of it, as the brawl rules have it.
        /// 0…1. Nothing but a shove is touched: a crate's knockback, a falling funnel's and a
        /// body bowling it over are as they are for anyone.
        /// </summary>
        public double KnockbackShare = 1.0;

        /// <summary>
        /// The highest a ledge may stand above the sea for its taker to climb onto it, in
        /// metres (Strong arms; BrawlRules.ClimbReach), 0 leaving the brawl rules' — never
        /// lower than theirs; and how many times their ladder_speed it goes up a ladder at, 1
        /// as they have it. The climb's least time and the cold a climber knocked back in loses
        /// stay theirs.
        /// </summary>
        public double ClimbReach;

        public double LadderSpeedMult = 1.0;

        /// <summary>
        /// What each further one of the kind gives its taker, as a share of what the one before
        /// it gave: a seat takes any number of a kind, and every one moves the rules its kind
        /// sets further (SeatRules), by less each time, toward the furthest any number of them
        /// brings them (StackedMost). 0…1: at 0 only the first gives anything; 1, every one the
        /// whole of it, is only for a kind that sets no rule (Double life: each a spare meter
        /// of its own), as rules moved so would have no furthest.
        /// </summary>
        public double StackShare = 0.5;

        /// <summary>A copy of the kind, for a test to change without changing the loaded data.</summary>
        public BonusKind Copy()
        {
            return (BonusKind)MemberwiseClone();
        }

        /// <summary>
        /// How many times what one of the kind gives count of it give together: the first the
        /// whole of it, each further one stack_share of the one before.
        /// </summary>
        public double Stacked(int count)
        {
            double total = 0.0;
            double gain = 1.0;
            for (int copy = 0; copy < count; copy++)
            {
                total += gain;
                gain *= StackShare;
            }

            return total;
        }

        /// <summary>
        /// How many times what one of the kind gives any number of it come to at most
        /// (Stacked): the furthest its rules ever go. Infinite at a stack_share of 1.
        /// </summary>
        public double StackedMost()
        {
            return StackShare < 1.0 ? 1.0 / (1.0 - StackShare) : double.PositiveInfinity;
        }

        /// <summary>
        /// What one more of the kind gives a seat with held of it, as a share of what the first
        /// gave: what a bot weighs the next one by.
        /// </summary>
        public double NextShare(int held)
        {
            double gain = 1.0;
            for (int copy = 0; copy < held; copy++)
            {
                gain *= StackShare;
            }

            return gain;
        }

        /// <summary>
        /// Whether the kind moves a rule of its taker's (SeatRules): a jump, a slope, a shove's
        /// share, a climb reach or a ladder's pace.
        /// </summary>
        public bool SetsARule()
        {
            return JumpHeight > 0.0
                || GripAngleDeg > 0.0
                || StandLimitDeg > 0.0
                || KnockbackShare != 1.0
                || ClimbReach > 0.0
                || LadderSpeedMult != 1.0;
        }

        /// <summary>
        /// Every reason this kind cannot be played — beside rules, the match's brawl rules, when
        /// they are given, for a seat holding one of it, and for one holding any number
        /// (SeatRules.AtMost, SeatRules.Problems); empty when it can.
        /// </summary>
        public List<string> Problems(BrawlRules? rules = null)
        {
            List<string> found = new List<string>();
            if (Title.Trim().Length == 0)
            {
                found.Add("bonus kind: a title");
            }

            if (Radius <= 0.0 || Height <= 0.0)
            {
                found.Add("bonus kind: a size is a radius and a height, both positive");
            }

            if (KnockbackShare < 0.0 || KnockbackShare > 1.0)
            {
                found.Add("bonus kind: a shove share within 0…1");
            }

            if (JumpHeight < 0.0 || ClimbReach < 0.0 || LadderSpeedMult <= 0.0)
            {
                found.Add("bonus kind: a jump and a climb reach of 0 or more, a ladder pace above 0");
            }

            if (GripAngleDeg < 0.0 || StandLimitDeg < 0.0)
            {
                found.Add("bonus kind: a grip angle and a stand limit of 0 or more");
            }

            if (StackShare < 0.0 || StackShare > 1.0)
            {
                found.Add("bonus kind: a stack share within 0…1");
                return found;
            }

            if (StackShare == 1.0 && SetsARule())
            {
                found.Add("bonus kind: a stack share under 1 for a kind that sets a rule");
                return found;
            }

            if (rules == null)
            {
                return found;
            }

            if (StandLimitDeg >= rules.BraceHoldsTo)
            {
                found.Add("bonus kind: a stand limit under the brace's hold");
            }

            List<BonusKind> held = new List<BonusKind> { this };
            foreach (SeatRules seat in new[] { SeatRules.Of(rules, null, held), SeatRules.AtMost(rules, held) })
            {
                foreach (string problem in seat.Problems(rules))
                {
                    if (!found.Contains(problem))
                    {
                        found.Add(problem);
                    }
                }
            }

            return found;
        }
    }
}

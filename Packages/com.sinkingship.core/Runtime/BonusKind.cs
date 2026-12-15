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
        /// How many fewer of its holder's bonuses a shove knocks loose (Steady; Rust ADR 0139): a
        /// whole number, 0 or more, copies adding up.
        /// </summary>
        public int KeepsHeld;

        /// <summary>A copy of the kind, for a test to change without changing the loaded data.</summary>
        public BonusKind Copy()
        {
            return (BonusKind)MemberwiseClone();
        }

        /// <summary>
        /// Whether the kind moves a rule of its taker's (SeatRules): a jump, a slope, a shove's
        /// share, a climb reach, a ladder's pace or what a shove knocks loose.
        /// </summary>
        public bool SetsARule()
        {
            return JumpHeight > 0.0
                || GripAngleDeg > 0.0
                || StandLimitDeg > 0.0
                || KnockbackShare != 1.0
                || ClimbReach > 0.0
                || LadderSpeedMult != 1.0
                || KeepsHeld > 0;
        }

        /// <summary>
        /// Every reason this kind cannot be played — beside rules, the match's brawl rules, when
        /// they are given, for a seat holding one of it (SeatRules.Problems), and so any number:
        /// every copy adds the whole of what one gives (Rust ADR 0104), so a rule the kind
        /// moves moves one way only — a jump, a grip angle, a stand limit or a climb reach no
        /// lower than theirs, a ladder no slower — and its grip angle rises no faster than its
        /// stand limit, which keeps a stack's grip under its stand; empty when it can.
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

            if (KeepsHeld < 0)
            {
                found.Add("bonus kind: a count kept of 0 or more");
            }

            if (rules == null)
            {
                return found;
            }

            if (Below(JumpHeight, rules.JumpHeight)
                || Below(GripAngleDeg, rules.GripAngleDeg)
                || Below(StandLimitDeg, rules.StandLimitDeg)
                || Below(ClimbReach, rules.ClimbReach)
                || LadderSpeedMult < 1.0)
            {
                found.Add("bonus kind: a rule it sets no lower than the brawl rules'");
            }

            if (Rise(GripAngleDeg, rules.GripAngleDeg) > Rise(StandLimitDeg, rules.StandLimitDeg))
            {
                found.Add("bonus kind: a grip angle rising no faster than its stand limit");
            }

            List<BonusKind> held = new List<BonusKind> { this };
            foreach (string problem in SeatRules.Of(rules, null, held).Problems(rules))
            {
                if (!found.Contains(problem))
                {
                    found.Add(problem);
                }
            }

            return found;
        }

        /// <summary>Whether a rule a kind sets (above 0) is lower than the brawl rules' own.</summary>
        private static bool Below(double set, double theirs)
        {
            return set > 0.0 && set < theirs;
        }

        /// <summary>How far a rule a kind sets (above 0) moves the brawl rules' own; 0 for one unset.</summary>
        private static double Rise(double set, double theirs)
        {
            return set > 0.0 ? set - theirs : 0.0;
        }
    }
}

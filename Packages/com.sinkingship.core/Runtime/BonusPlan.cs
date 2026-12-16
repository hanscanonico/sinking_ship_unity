using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The bonuses a match plans to bring (#307): for each, the tick it comes, its kind by the
    /// bonus rules' odds, how far along the open places its pick lands and where alongside her it
    /// would come afloat; and the bonuses her events spill (Rust ADR 0105) — drawn once at the
    /// start from streams of their own (SeedStreams' "bonus", "bonus sea", "bonus spill"), so
    /// turning bonuses on or off moves no other draw: a pure function of the match's bonus rules,
    /// seed and sinking, as her sinking is (D4, D7). The first comes the rules' first seconds in, each next an interval
    /// on, give or take its jitter, until her sinking's end, every time on her sinking's clock:
    /// quickened with her on the fast clock. Nothing is drawn once it is made, so none of it is
    /// in the snapshot: a match continued from one draws it again.
    /// </summary>
    public sealed class BonusPlan
    {
        /// <summary>
        /// Per planned bonus, in the order they come: its tick, its kind — by its index among the
        /// bonus rules' kinds — and its pick, 0…1.
        /// </summary>
        public List<int> Ticks = new List<int>();
        public List<int> Kinds = new List<int>();
        public List<double> Picks = new List<double>();

        /// <summary>Per planned bonus, where along her and on which side it comes afloat, 0…1, if it does.</summary>
        public List<double> Seas = new List<double>();

        /// <summary>The bonuses her events spill, in the order of their ticks (Spilled).</summary>
        public List<Spill> Spills = new List<Spill>();

        /// <summary>
        /// How far over the point of an event its bonuses fall from, in metres: a deck's height, so
        /// they land on the floor there or the next under it.
        /// </summary>
        public const double SpillLift = 1.5;

        /// <summary>
        /// How high over her keel a parting spills from: over all her decks, so they land on the
        /// highest there.
        /// </summary>
        public const double PartedFrom = 100.0;

        /// <summary>
        /// A bonus one of her events spills: on its tick, of its kind, falling from a point of her
        /// space onto whatever is under it — a deck, or the water.
        /// </summary>
        public sealed class Spill
        {
            public int Tick;
            public int Kind;
            public Vec3 From;

            public Spill(int tick, int kind, Vec3 from)
            {
                Tick = tick;
                Kind = kind;
                From = from;
            }
        }

        /// <summary>
        /// The plan of a match on rules — seeded matchSeed, her sinking played on clock
        /// (SinkScenario.Clock) and over on endTick — or none, for no rules, or rules with
        /// problems (BonusRules.Problems).
        /// </summary>
        public static BonusPlan Drawn(BonusRules? rules, long matchSeed, double clock, int endTick)
        {
            BonusPlan plan = new BonusPlan();
            if (rules == null || rules.Problems().Count != 0 || clock <= 0.0)
            {
                return plan;
            }

            SimRng stream = SeedStreams.Derive(matchSeed, "bonus");

            // Which side of her each comes afloat on, if it does, from a stream of its own: the
            // plan's own draws stay the reference's (Rust ADR 0105).
            SimRng seas = SeedStreams.Derive(matchSeed, "bonus sea");
            double total = 0.0;
            foreach (double odd in rules.Odds)
            {
                total += odd;
            }

            double seconds = rules.First;
            int tick = Core.Ticks.FromSeconds(seconds / clock);
            while (tick <= endTick)
            {
                plan.Ticks.Add(tick);
                plan.Kinds.Add(Kind(rules.Odds, stream.Randf() * total));
                plan.Picks.Add(stream.Randf());
                plan.Seas.Add(seas.Randf());
                seconds += rules.Interval + stream.RandfRange(-rules.Jitter, rules.Jitter);
                tick = Core.Ticks.FromSeconds(seconds / clock);
            }

            return plan;
        }

        /// <summary>
        /// The plan with the bonuses her events spill under the rules, from a stream of its own:
        /// each funnel landing, her hull parting, an opening first pouring or giving way, by its
        /// chance, spills 1 to spill_most round where it happened — a funnel's along where it
        /// fell. None without her physics, or rules with problems.
        /// </summary>
        public BonusPlan Spilled(BonusRules? rules, long matchSeed, SinkSchedule schedule)
        {
            SinkTimeline? timeline = schedule.Timeline();
            if (rules == null || timeline == null || rules.Problems().Count != 0)
            {
                return this;
            }

            ShipStructure structure = schedule.StructureOf(0);
            HitDamage? damage = schedule.Damage();
            SimRng stream = SeedStreams.Derive(matchSeed, "bonus spill");
            double total = 0.0;
            foreach (double odd in rules.Odds)
            {
                total += odd;
            }

            List<Spill> found = new List<Spill>();
            foreach (SinkTimeline.Event timelineEvent in timeline.Events)
            {
                double chance;
                Vec3 at;
                Vec2 along = Vec2.Zero;
                double seconds = timelineEvent.Seconds;
                switch (timelineEvent.Kind)
                {
                    case SinkTimeline.EventKind.FunnelFalling:
                        ShipFitting? funnel = FittingOf(structure, timelineEvent.Name);
                        if (funnel == null)
                        {
                            continue;
                        }

                        chance = rules.SpillFunnel;
                        at = funnel.Base;
                        along = timelineEvent.Along * funnel.Height;
                        seconds = timelineEvent.Seconds + timelineEvent.Lasts;
                        break;
                    case SinkTimeline.EventKind.Parted:
                        Vec3? cut = CutOf(schedule, timelineEvent.Piece);
                        if (cut == null)
                        {
                            continue;
                        }

                        chance = rules.SpillParted;
                        at = cut.Value;
                        break;
                    case SinkTimeline.EventKind.Spilling:
                    case SinkTimeline.EventKind.GaveWay:
                        Vec3? centre = OpeningAt(structure, damage, timelineEvent.Name);
                        if (centre == null)
                        {
                            continue;
                        }

                        chance = timelineEvent.Kind == SinkTimeline.EventKind.Spilling ? rules.SpillPour : rules.SpillGaveWay;
                        at = centre.Value;
                        break;
                    default:
                        continue;
                }

                int tick = schedule.PhysicsTick(seconds);
                if (tick < 0 || chance <= 0.0 || stream.Randf() >= chance)
                {
                    continue;
                }

                int count = stream.RandiRange(1, rules.SpillMost);
                for (int made = 0; made < count; made++)
                {
                    int kind = Kind(rules.Odds, stream.Randf() * total);
                    double share = stream.RandfRange(0.3, 1.0);
                    double acrossX = stream.RandfRange(-rules.SpillSpread, rules.SpillSpread);
                    double acrossZ = stream.RandfRange(-rules.SpillSpread, rules.SpillSpread);
                    Vec2 over = new Vec2(at.X, at.Z) + (along * share) + new Vec2(acrossX, acrossZ);
                    found.Add(new Spill(tick, kind, new Vec3(over.X, at.Y + SpillLift, over.Y)));
                }
            }

            // In the order of their ticks, those of one tick in the order they were drawn.
            Spills = new List<Spill>();
            foreach (Spill spill in found)
            {
                int at = Spills.Count;
                while (at > 0 && Spills[at - 1].Tick > spill.Tick)
                {
                    at--;
                }

                Spills.Insert(at, spill);
            }

            return this;
        }

        /// <summary>The spills due on a tick, by their index in the plan, in its order.</summary>
        public List<int> SpillsDue(int tick)
        {
            List<int> found = new List<int>();
            for (int index = 0; index < Spills.Count; index++)
            {
                if (Spills[index].Tick == tick)
                {
                    found.Add(index);
                }
                else if (Spills[index].Tick > tick)
                {
                    break;
                }
            }

            return found;
        }

        /// <summary>The last fitting of her structure of a name, or null.</summary>
        private static ShipFitting? FittingOf(ShipStructure structure, string name)
        {
            for (int index = structure.Fittings.Count - 1; index >= 0; index--)
            {
                if (structure.Fittings[index].Name == name)
                {
                    return structure.Fittings[index];
                }
            }

            return null;
        }

        /// <summary>The centre of the first opening of a name, of her structure's then the hit's; null for none.</summary>
        private static Vec3? OpeningAt(ShipStructure structure, HitDamage? damage, string name)
        {
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Name == name)
                {
                    return opening.Centre;
                }
            }

            if (damage != null)
            {
                foreach (ShipOpening opening in damage.Openings)
                {
                    if (opening.Name == name)
                    {
                        return opening.Centre;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Where a piece of her parted, at her top: on the line between its two children,
        /// amidships; null for a piece that never did.
        /// </summary>
        private static Vec3? CutOf(SinkSchedule schedule, int piece)
        {
            int count = schedule.PieceCount();
            for (int other = 0; other < count; other++)
            {
                if (schedule.ParentOf(other) == piece)
                {
                    double x = schedule.SpanOf(other).Y;
                    if (double.IsNaN(x) || double.IsInfinity(x))
                    {
                        return null;
                    }

                    return new Vec3(x, PartedFrom, 0.0);
                }
            }

            return null;
        }

        /// <summary>The planned bonuses due on a tick, by their index in the plan, in its order.</summary>
        public List<int> Due(int tick)
        {
            List<int> found = new List<int>();
            int at = 0;
            int end = Ticks.Count;
            while (at < end)
            {
                int middle = (at + end) / 2;
                if (Ticks[middle] < tick)
                {
                    at = middle + 1;
                }
                else
                {
                    end = middle;
                }
            }

            while (at < Ticks.Count && Ticks[at] == tick)
            {
                found.Add(at);
                at++;
            }

            return found;
        }

        /// <summary>
        /// The spot of open — spots by their index in her layout, none empty — that a planned
        /// bonus's pick lands on.
        /// </summary>
        public int SpotOf(int planned, List<int> open)
        {
            return open[SimMath.Min(SimMath.FloorToInt(Picks[planned] * open.Count), open.Count - 1)];
        }

        /// <summary>
        /// The kind among odds a roll over their sum lands on: the first whose odds, added to
        /// those before it, pass it — the last with any, for a roll of the whole sum.
        /// </summary>
        public static int Kind(double[] odds, double roll)
        {
            int landed = -1;
            double reached = 0.0;
            for (int index = 0; index < odds.Length; index++)
            {
                if (odds[index] <= 0.0)
                {
                    continue;
                }

                landed = index;
                reached += odds[index];
                if (roll < reached)
                {
                    break;
                }
            }

            return landed;
        }
    }
}

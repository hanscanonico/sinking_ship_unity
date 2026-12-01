using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A ship under sail rigged as a barque, worked out from her data where the Godot game
    /// draws her masts as a steamer's (DeckWorks.rigging; an improvement on it): a ship is
    /// under sail when nothing of hers is a funnel and a mast of hers stands SailTall times
    /// her breadth (UnderSail). Every mast but her aftmost is square-rigged — a top at its
    /// lower masthead, five yards fore of it with their sails furled on them and lifts to the
    /// mast over each —, her aftmost fore-and-aft — a spanker boom over her poop, a gaff, the
    /// sail brailed in to both. Each mast is stayed: lower and topmast shrouds with their
    /// ratlines and futtock shrouds, backstays aft of them, each shroud and backstay down to
    /// a pair of deadeyes on a channel at her side; stays from each mast's heads forward to
    /// the next mast's, and from her foremast's out to a bowsprit and jib-boom over her stem
    /// with her headsails furled along them and a bobstay down to her stem. Every line and
    /// spar keeps a body's height and jump clear of what a body stands on under it
    /// (RigFittings.Clears) but where it stands outboard of the rail a body is kept inside
    /// (Line.Outside): a shroud's foot, a bowsprit. Drawn only (D6): the masts are her data's
    /// cylinders, the rest parts of tools/models/sails.py and rigging.py.
    /// </summary>
    public static class SailRig
    {
        public const string Yard = "yard";
        public const string Furl = "furled_sail";
        public const string Top = "mast_top";
        public const string Deadeyes = "deadeyes";
        public const string Channel = "channel";

        private static readonly string[] Parts = { Yard, Furl, Top, Deadeyes, Channel };

        /// <summary>The thickness each part is made at (sails.py), and how long its deadeyes are.</summary>
        public const double YardMade = 0.2;
        public const double FurlMade = 0.32;
        public const double DeadeyeSpan = 0.5;
        public const double DeadeyesThick = 0.2;

        /// <summary>A mast at least this many times her breadth carries sail.</summary>
        public const double SailTall = 2.0;

        /// <summary>Where up a mast its top stands, and its topgallant masthead, as shares of its height; its crosstrees are MastFittings'.</summary>
        public const double TopAt = 0.42;
        public const double TopgallantAt = 0.9;

        /// <summary>How far the top's deck stands over its pivot, and how far out athwart its rim is (sails.py).</summary>
        public const double TopDeck = 0.24;
        public const double TopHalf = 1.25;

        /// <summary>Each yard: how far up its mast, its half length over her half-breadth, its thickness and its furled sail's.</summary>
        public static readonly double[] YardsAt = { 0.38, 0.5, 0.63, 0.82, 0.92 };
        public static readonly double[] YardsReach = { 1.85, 1.65, 1.45, 1.1, 0.8 };
        public const double CourseYard = 0.24;
        public const double CourseFurl = 0.38;

        /// <summary>The shrouds: how many a side, how far apart along her their feet are, and how far forward of the mast the first.</summary>
        public const int Shrouds = 4;
        public const double ShroudApart = 0.75;
        public const double ShroudLead = 0.4;
        public const int TopmastShrouds = 3;

        /// <summary>How far aft of the mast its backstays' feet are, the first and then each after.</summary>
        public const double BackstayAft = 2.9;
        public const double BackstayApart = 0.6;

        /// <summary>The channel: how high over the deck it stands, and how far out of her side its deadeyes are.</summary>
        public const double ChannelUp = 0.8;
        public const double ChannelHighest = 2.4;

        /// <summary>
        /// How far down her side a chain plate runs from its deadeye, and how thick; how far out
        /// of her side the deadeyes stand on their channel, and how far the channel past them.
        /// Spread so wide, a shroud is a body's height and jump over her deck at her rail with
        /// her channel no higher than her bulwark's top, as a ship's are.
        /// </summary>
        public const double ChainDown = 1.5;
        public const double ChainThick = 0.04;
        public const double DeadeyesOut = 0.5;
        public const double ChannelPast = 0.1;

        /// <summary>How far out of her side the channel part is made (sails.py, CHANNEL_OUT).</summary>
        public const double ChannelMade = 0.35;

        /// <summary>How far apart ratlines are, and each line's thickness: a shroud, a stay, a ratline, a lift.</summary>
        public const double RatlineApart = 0.4;
        public const double ShroudThick = 0.035;
        public const double StayThick = 0.04;
        public const double RatlineThick = 0.016;
        public const double LiftThick = 0.022;

        /// <summary>The spanker: its boom's rise aft, thickness and overhang past her taffrail; its gaff's peak, length over the boom's and thickness.</summary>
        public const double BoomRise = 4.0;
        public const double BoomThick = 0.24;
        public const double BoomOver = 0.6;
        public const double GaffPeak = 32.0;
        public const double GaffShare = 0.6;
        public const double GaffThick = 0.2;
        public const double SpankerFurl = 0.3;

        /// <summary>The bowsprit: its steeve, its reach past her stem and the jib-boom's past it, as shares of her length; their thicknesses.</summary>
        public const double Steeve = 14.0;
        public const double BowspritReach = 0.16;
        public const double JibBoomReach = 0.13;
        public const double BowspritThick = 0.42;

        /// <summary>How far forward of her rail her knightheads stand either side of her bowsprit, and how thick.</summary>
        public const double Knighthead = 0.3;
        public const double KnightheadThick = 0.2;
        public const double JibBoomThick = 0.24;

        /// <summary>A part set down whole: its name and place.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
        }

        public static bool Has(ModelKit? kit)
        {
            if (kit == null)
            {
                return false;
            }

            foreach (string part in Parts)
            {
                if (!kit.Has(part))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Her masts, aft to fore.</summary>
        public static List<ShipBlocker> Masts(ShipLayout layout)
        {
            List<ShipBlocker> masts = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (MastFittings.IsMast(layout, blocker))
                {
                    masts.Add(blocker);
                }
            }

            masts.Sort((a, b) => a.Centre.X.CompareTo(b.Centre.X));
            return masts;
        }

        /// <summary>
        /// Whether she goes under sail: no funnel in her structure's fittings nor among her
        /// spars, and a mast SailTall times her breadth — a steamer's masts carry signals and
        /// derricks, and are not so tall. Her data says nothing of a sail plan, so it is read
        /// from her form; the same answer for a piece of her that keeps a mast.
        /// </summary>
        public static bool UnderSail(ShipLayout layout)
        {
            if (layout.Structure == null)
            {
                return false;
            }

            foreach (SinkingShip.Core.Sinking.ShipFitting fitting in layout.Structure.Fittings)
            {
                if (fitting.Kind == SinkingShip.Core.Sinking.ShipFitting.FittingKind.Funnel)
                {
                    return false;
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder && blocker.Name.Length == 0 && !VentFittings.IsVent(blocker) && MastFittings.IsFunnel(layout, blocker))
                {
                    return false;
                }
            }

            double breadth = 2.0 * HalfBreadth(layout, null, double.NaN);
            foreach (ShipBlocker mast in Masts(layout))
            {
                if (mast.Top - mast.Bottom >= SailTall * breadth)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Her rig's lines and spars, each that clears a body.</summary>
        public static List<RigFittings.Line> Lines(ShipLayout layout, BrawlRules rules)
        {
            return Rig(layout, rules, null);
        }

        /// <summary>Her rig set down: its lines and spars, her tops and her channels.</summary>
        public static void Dress(Fittings fittings, BrawlRules rules)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            List<Placed> whole = new List<Placed>();
            foreach (RigFittings.Line line in Rig(fittings.Layout, rules, whole))
            {
                fittings.Add(line.Part, RigFittings.Place(line), false);
            }

            foreach (Placed placed in whole)
            {
                fittings.Add(placed.Part, placed.Place, false);
            }
        }

        private static List<RigFittings.Line> Rig(ShipLayout layout, BrawlRules rules, List<Placed>? whole)
        {
            List<RigFittings.Line> lines = new List<RigFittings.Line>();
            List<ShipBlocker> masts = Masts(layout);
            if (masts.Count == 0)
            {
                return lines;
            }

            HullShape? shell = layout.Structure != null && layout.Structure.Sections.Count > 1 ? HullShape.Of(layout) : null;
            List<RigFittings.Line> all = new List<RigFittings.Line>();
            for (int index = 0; index < masts.Count; index++)
            {
                ShipBlocker mast = masts[index];
                bool square = masts.Count > 1 && index > 0;
                Standing(layout, rules, shell, mast, all, whole);
                if (square)
                {
                    Yards(layout, shell, mast, all);
                }
                else
                {
                    Spanker(layout, rules, mast, all);
                }
            }

            for (int index = 0; index + 1 < masts.Count; index++)
            {
                Stays(layout, rules, masts[index], masts[index + 1], all);
            }

            if (shell != null && !shell.TornFore)
            {
                Bowsprit(layout, rules, shell, masts[masts.Count - 1], all);
            }

            foreach (RigFittings.Line line in all)
            {
                if (RigFittings.Clears(layout, rules, line))
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        private static RigFittings.Line Make(Vec3 from, Vec3 to, double thickness, string part, string kind, ShipBlocker mast, Func<Vec2, bool>? outside = null)
        {
            return new RigFittings.Line { From = from, To = to, Thickness = thickness, Part = part, Kind = kind, Spars = new List<ShipBlocker> { mast }, Outside = outside };
        }

        private static double Level(ShipBlocker mast, double share)
        {
            return mast.Bottom + ((mast.Top - mast.Bottom) * share);
        }

        private static double Crosstree(ShipBlocker mast)
        {
            return Level(mast, 1.0 - MastFittings.CrosstreeDown);
        }

        /// <summary>Her half-breadth at x, her drawn shell's at a height; at no x, her widest.</summary>
        public static double HalfBreadth(ShipLayout layout, HullShape? shell, double x, double height = double.NaN)
        {
            if (shell != null && !double.IsNaN(x))
            {
                double at = shell.Breadth(x, double.IsNaN(height) ? shell.Sheer(x) - 0.05 : height, 1);
                if (!double.IsNaN(at))
                {
                    return Math.Abs(at);
                }
            }

            double widest = 0.0;
            if (layout.Structure != null)
            {
                foreach (SinkingShip.Core.Sinking.HullSection section in layout.Structure.Sections)
                {
                    if (!double.IsNaN(x) && Math.Abs(section.X - x) > section.Length * 0.5)
                    {
                        continue;
                    }

                    foreach (Vec2 point in section.Outline)
                    {
                        widest = Math.Max(widest, Math.Abs(point.X));
                    }
                }
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (double.IsNaN(x) || (platform.Area.Position.X <= x && platform.Area.End.X >= x))
                {
                    widest = Math.Max(widest, Math.Max(Math.Abs(platform.Area.Position.Y), Math.Abs(platform.Area.End.Y)));
                }
            }

            return widest;
        }

        /// <summary>The height of the highest deck under a point of her plan; none, at the given height.</summary>
        private static double DeckAt(ShipLayout layout, double x, double z, double none)
        {
            double highest = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.HasPoint(new Vec2(x, z)))
                {
                    highest = Math.Max(highest, platform.Height);
                }
            }

            return double.IsNegativeInfinity(highest) ? none : highest;
        }

        /// <summary>
        /// Where a body is kept inside her on a side: past the railing that side has along her
        /// at a point's x — nothing stands there for a line to keep clear of. No railing, no such place.
        /// </summary>
        private static Func<Vec2, bool> OutboardOf(ShipLayout layout, double side)
        {
            return at =>
            {
                double rail = double.PositiveInfinity;
                foreach (ShipRailing railing in layout.Railings)
                {
                    if (Math.Abs(railing.From.Y - railing.To.Y) > 1e-6 || railing.From.Y * side <= 0.0)
                    {
                        continue;
                    }

                    double low = Math.Min(railing.From.X, railing.To.X);
                    double high = Math.Max(railing.From.X, railing.To.X);
                    if (at.X >= low && at.X <= high)
                    {
                        rail = Math.Min(rail, Math.Abs(railing.From.Y));
                    }
                }

                return at.Y * side >= rail;
            };
        }

        /// <summary>A mast's top, shrouds, ratlines, futtock shrouds and backstays either side, on their channels.</summary>
        private static void Standing(ShipLayout layout, BrawlRules rules, HullShape? shell, ShipBlocker mast, List<RigFittings.Line> lines, List<Placed>? whole)
        {
            Vec2 centre = mast.Centre;
            double radius = mast.Radius;
            double top = Level(mast, TopAt);
            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            if (whole != null)
            {
                float across = (float)(radius / MastFittings.MadeFor);
                whole.Add(new Placed { Part = Top, Place = Fittings.Stand(Axes.Point(new Vec3(centre.X, top - TopDeck, centre.Y)), starboard, bow, Vector3.up, new Vector3(across, across, 1f)) });
            }

            double deck = mast.Bottom;

            // Her feet go no further aft than her deck at her side runs level with the mast's.
            double aftmost = centre.X - BackstayAft - BackstayApart;
            double limit = centre.X;
            double breadth = HalfBreadth(layout, shell, centre.X, deck);
            while (limit > aftmost - 0.01 && Math.Abs(DeckAt(layout, limit, breadth - 0.5, deck) - deck) < 0.05 && Math.Abs(DeckAt(layout, limit, -(breadth - 0.5), deck) - deck) < 0.05)
            {
                limit -= 0.05;
            }

            double shift = Math.Max(0.0, (limit + 0.25) - aftmost);
            List<double> feet = new List<double>();
            for (int index = 0; index < Shrouds; index++)
            {
                feet.Add(centre.X + ShroudLead - (index * (ShroudApart - (shift / (Shrouds + 1)))));
            }

            List<double> backs = new List<double> { centre.X - BackstayAft + shift, centre.X - BackstayAft - BackstayApart + shift };

            // The channels as low over her deck as lets every shroud and backstay clear a body inside her rail.
            double channel = deck + ChannelUp;
            for (; channel < deck + ChannelHighest; channel += 0.05)
            {
                List<RigFittings.Line> tried = new List<RigFittings.Line>();
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    Side(layout, shell, mast, side, channel, feet, backs, tried, null);
                }

                if (tried.TrueForAll(line => (line.Kind != "shroud" && line.Kind != "backstay") || RigFittings.Clears(layout, rules, line)))
                {
                    break;
                }
            }

            foreach (double side in new[] { -1.0, 1.0 })
            {
                Side(layout, shell, mast, side, channel, feet, backs, lines, whole);
            }
        }

        /// <summary>A mast's standing rigging on a side, its channel so high.</summary>
        private static void Side(ShipLayout layout, HullShape? shell, ShipBlocker mast, double side, double channel, List<double> feet, List<double> backs, List<RigFittings.Line> lines, List<Placed>? whole)
        {
            Vec2 centre = mast.Centre;
            double radius = mast.Radius;
            double top = Level(mast, TopAt);
            double cross = Crosstree(mast);
            double topgallant = Level(mast, TopgallantAt);
            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Func<Vec2, bool> outside = OutboardOf(layout, side);
            double fore = feet[0] + 0.4;
            double aft = backs[1] - 0.3;
            double plank = HalfBreadth(layout, shell, centre.X, channel);
            if (whole != null)
            {
                Vector3 at = Axes.Point(new Vec3(aft, channel, centre.Y + (side * plank)));
                Vector3 outward = Axes.Point(new Vec3(0.0, 0.0, side));
                whole.Add(new Placed { Part = Channel, Place = Fittings.Stand(at, bow, outward, Vector3.up, new Vector3((float)(fore - aft), (float)((DeadeyesOut + ChannelPast) / ChannelMade), 1f)) });
            }

            Vec3 Foot(double x)
            {
                return new Vec3(x, channel, centre.Y + (side * (plank + DeadeyesOut)));
            }

            void Shroud(Vec3 head, double x, string kind)
            {
                Vec3 foot = Foot(x);
                Vec3 up = (head - foot).Normalized() * DeadeyeSpan;
                lines.Add(Make(foot, foot + up, DeadeyesThick, Deadeyes, "deadeyes", mast, outside));
                lines.Add(Make(foot + up, head, ShroudThick, RigFittings.Wire, kind, mast, outside));

                // Its chain plate in to her side under the channel's edge and down it, on her drawn plating.
                double low = channel - ChainDown;
                Vec3 edge = new Vec3(x, channel - 0.1, centre.Y + (side * (plank + 0.04)));
                Vec3 bolt = new Vec3(x, low, centre.Y + (side * (HalfBreadth(layout, shell, x, low) + 0.03)));
                lines.Add(Make(foot, edge, ChainThick, RigFittings.Wire, "chain", mast, outside));
                lines.Add(Make(edge, bolt, ChainThick, RigFittings.Wire, "chain", mast, outside));
            }

            // The lower shrouds from under the top, a ratline across them every so often.
            List<Vec3> heads = new List<Vec3>();
            for (int index = 0; index < Shrouds; index++)
            {
                Vec3 head = new Vec3(centre.X + ((1.5 - index) * 0.12), top - 0.35, centre.Y + (side * radius));
                heads.Add(head);
                Shroud(head, feet[index], "shroud");
            }

            Vec3 firstFoot = Foot(feet[0]);
            Vec3 lastFoot = Foot(feet[Shrouds - 1]);
            Vec3 Along(Vec3 from, Vec3 to, double height)
            {
                return from + ((to - from) * ((height - from.Y) / (to.Y - from.Y)));
            }

            for (double height = channel + DeadeyeSpan + RatlineApart; height < top - 0.9; height += RatlineApart)
            {
                lines.Add(Make(Along(firstFoot, heads[0], height), Along(lastFoot, heads[Shrouds - 1], height), RatlineThick, RigFittings.Wire, "ratline", mast, outside));
            }

            // The topmast shrouds from under the crosstrees to the top's rim, the futtock shrouds under it.
            List<Vec3> rim = new List<Vec3>();
            List<Vec3> under = new List<Vec3>();
            for (int index = 0; index < TopmastShrouds; index++)
            {
                Vec3 at = new Vec3(centre.X + 0.3 - (index * 0.35), top + 0.04, centre.Y + (side * (TopHalf - 0.08) * radius / MastFittings.MadeFor));
                Vec3 head = new Vec3(centre.X + ((1 - index) * 0.1), cross - 0.3, centre.Y + (side * radius));
                rim.Add(at);
                under.Add(head);
                lines.Add(Make(at, head, ShroudThick * 0.8, RigFittings.Wire, "topmast shroud", mast));
                lines.Add(Make(at, new Vec3(centre.X + ((1 - index) * 0.12), top - 1.4, centre.Y + (side * radius)), ShroudThick * 0.8, RigFittings.Wire, "futtock", mast));
            }

            for (double height = top + 0.04 + RatlineApart; height < cross - 1.0; height += RatlineApart)
            {
                lines.Add(Make(Along(rim[0], under[0], height), Along(rim[TopmastShrouds - 1], under[TopmastShrouds - 1], height), RatlineThick, RigFittings.Wire, "ratline", mast));
            }

            // The backstays from the topmast's and the topgallant's heads, aft of the shrouds.
            Shroud(new Vec3(centre.X - radius, cross - 0.2, centre.Y + (side * radius * 0.5)), backs[0], "backstay");
            Shroud(new Vec3(centre.X - radius, topgallant, centre.Y + (side * radius * 0.5)), backs[1], "backstay");
        }

        /// <summary>A square-rigged mast's yards, each sail furled on it, and their lifts.</summary>
        private static void Yards(ShipLayout layout, HullShape? shell, ShipBlocker mast, List<RigFittings.Line> lines)
        {
            Vec2 centre = mast.Centre;
            double breadth = HalfBreadth(layout, shell, centre.X);
            for (int index = 0; index < YardsAt.Length; index++)
            {
                double share = YardsReach[index] / YardsReach[0];
                double height = Level(mast, YardsAt[index]);
                double half = breadth * YardsReach[index];
                double thick = CourseYard * Math.Max(0.5, share);
                double furl = CourseFurl * Math.Max(0.45, share);
                double x = centre.X + mast.Radius + (thick * 0.5);
                lines.Add(Make(new Vec3(x, height, centre.Y - half), new Vec3(x, height, centre.Y + half), thick, Yard, "yard", mast));
                double on = height + (thick * 0.5) + (furl * 0.35);
                lines.Add(Make(new Vec3(x + 0.03, on, centre.Y - (half * 0.9)), new Vec3(x + 0.03, on, centre.Y + (half * 0.9)), furl, Furl, "furled", mast));

                // Its lifts up to the mast under the next yard, or under the truck.
                double over = index + 1 < YardsAt.Length ? Level(mast, YardsAt[index + 1]) - 0.4 : mast.Top - 0.3;
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    lines.Add(Make(new Vec3(x, height, centre.Y + (side * (half - 0.15))), new Vec3(centre.X + mast.Radius, over, centre.Y + (side * mast.Radius * 0.5)), LiftThick, RigFittings.Wire, "lift", mast));
                }
            }
        }

        /// <summary>A fore-and-aft mast's spanker: a boom as low as clears a body and aft past her taffrail, a gaff, the sail brailed in.</summary>
        private static void Spanker(ShipLayout layout, BrawlRules rules, ShipBlocker mast, List<RigFittings.Line> lines)
        {
            Vec2 centre = mast.Centre;
            double stern = double.PositiveInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                stern = Math.Min(stern, platform.Area.Position.X);
            }

            double end = stern - BoomOver;
            double heel = centre.X - mast.Radius;
            if (end >= heel - 1.0)
            {
                return;
            }

            double length = heel - end;
            double rise = length * Math.Tan(BoomRise * Math.PI / 180.0);
            double top = Level(mast, TopAt);
            RigFittings.Line? boom = null;
            for (double low = mast.Bottom + rules.BodyHeight + rules.JumpHeight; low < top - 2.0; low += 0.1)
            {
                RigFittings.Line tried = Make(new Vec3(heel, low, centre.Y), new Vec3(end, low + rise, centre.Y), BoomThick, RigFittings.Boom, "spanker boom", mast);
                if (RigFittings.Clears(layout, rules, tried))
                {
                    boom = tried;
                    break;
                }
            }

            if (boom == null)
            {
                return;
            }

            lines.Add(boom);
            double jaws = Math.Max(top - 0.5, boom.From.Y + 3.0);
            double gaff = length * GaffShare;
            double peak = GaffPeak * Math.PI / 180.0;
            Vec3 throat = new Vec3(heel, jaws, centre.Y);
            Vec3 tip = new Vec3(heel - (gaff * Math.Cos(peak)), jaws + (gaff * Math.Sin(peak)), centre.Y);
            lines.Add(Make(throat, tip, GaffThick, RigFittings.Boom, "gaff", mast));

            // The sail brailed in under the gaff and along the mast, and furled on the boom's foot.
            Vec3 under = new Vec3(0.0, -(GaffThick * 0.5) - (SpankerFurl * 0.4), 0.0);
            lines.Add(Make(throat.Lerp(tip, 0.08) + under, throat.Lerp(tip, 0.92) + under, SpankerFurl, Furl, "furled", mast));
            Vec3 luff = new Vec3(-(mast.Radius + (SpankerFurl * 0.4)), 0.0, 0.0);
            lines.Add(Make(new Vec3(centre.X, boom.From.Y + 0.4, centre.Y) + luff, new Vec3(centre.X, jaws - 0.3, centre.Y) + luff, SpankerFurl * 0.8, Furl, "furled", mast));

            // The topping lift from the boom's end up to under the crosstrees.
            lines.Add(Make(boom.To, new Vec3(heel, Crosstree(mast) - 0.4, centre.Y), LiftThick, RigFittings.Wire, "lift", mast));
        }

        /// <summary>The stays from a mast's heads forward to the next mast's, the lowest as low on it as clears a body.</summary>
        private static void Stays(ShipLayout layout, BrawlRules rules, ShipBlocker aft, ShipBlocker fore, List<RigFittings.Line> lines)
        {
            Vec3 From(double height)
            {
                return new Vec3(aft.Centre.X + aft.Radius, height, aft.Centre.Y);
            }

            Vec3 To(double height)
            {
                return new Vec3(fore.Centre.X - fore.Radius, height, fore.Centre.Y);
            }

            RigFittings.Line Stay(Vec3 from, Vec3 to)
            {
                RigFittings.Line stay = Make(from, to, StayThick, RigFittings.Wire, "stay", aft);
                stay.Spars.Add(fore);
                return stay;
            }

            double foreTop = Level(fore, TopAt);
            Vec3 lower = From(Level(aft, TopAt) - 0.3);
            for (double height = fore.Bottom + 1.0; height < foreTop - 0.5; height += 0.25)
            {
                RigFittings.Line tried = Stay(lower, To(height));
                if (RigFittings.Clears(layout, rules, tried))
                {
                    lines.Add(tried);
                    break;
                }
            }

            lines.Add(Stay(From(Crosstree(aft) - 0.25), To(foreTop + 0.3)));
            lines.Add(Stay(From(Level(aft, TopgallantAt)), To(Crosstree(fore) - 0.1)));
            lines.Add(Stay(From(aft.Top - 0.25), To(Level(fore, TopgallantAt) - 0.1)));
        }

        /// <summary>Her bowsprit and jib-boom out over her stem, her headsails furled along them, her foremast's stays out to them, the bobstay under.</summary>
        private static void Bowsprit(ShipLayout layout, BrawlRules rules, HullShape shell, ShipBlocker foremast, List<RigFittings.Line> lines)
        {
            double stem = shell.Stations[shell.Stations.Count - 1];
            double length = stem - shell.Stations[0];
            double deck = double.NegativeInfinity;
            double foremost = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.End.X > foremost + 1e-6 || (Math.Abs(platform.Area.End.X - foremost) <= 1e-6 && platform.Height > deck))
                {
                    foremost = platform.Area.End.X;
                    deck = platform.Height;
                }
            }

            // Its heel at her rail across her bow, where a body is kept inside her; none, past her deck's grown edge.
            double rail = foremost + rules.BodyRadius;
            foreach (ShipRailing railing in layout.Railings)
            {
                if (Math.Abs(railing.From.X - railing.To.X) <= 1e-6 && Math.Abs(railing.From.X - foremost) <= 0.05)
                {
                    rail = railing.From.X;
                }
            }

            if (rail >= stem)
            {
                return;
            }

            Func<Vec2, bool> outside = at => at.X >= rail - 1e-6;
            double steeve = Steeve * Math.PI / 180.0;
            Vec3 way = new Vec3(Math.Cos(steeve), Math.Sin(steeve), 0.0);
            double sheer = shell.Sheer(rail);
            // Its heel over her rail across her bow, not through it, held between knightheads.
            double over = Math.Max(Math.Max(deck, double.IsNaN(sheer) ? deck : sheer), deck + rules.RailingHeight + 0.05);
            Vec3 heel = new Vec3(rail, over + (BowspritThick * 0.5), 0.0);
            double reach = (stem + (length * BowspritReach) - rail) / way.X;
            Vec3 cap = heel + (way * reach);
            RigFittings.Line Spar(Vec3 from, Vec3 to, double thick, string part, string kind)
            {
                return Make(from, to, thick, part, kind, foremast, outside);
            }

            lines.Add(Spar(heel, cap, BowspritThick, RigFittings.Boom, "bowsprit"));
            double head = rail + Knighthead;
            double foot = shell.Sheer(head);
            foot = double.IsNaN(foot) ? deck : Math.Min(foot, heel.Y);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double z = side * ((BowspritThick * 0.5) + (KnightheadThick * 0.5));
                lines.Add(Spar(new Vec3(head, foot - 0.3, z), new Vec3(head, heel.Y + (BowspritThick * 0.5) + 0.15, z), KnightheadThick, RigFittings.Boom, "knighthead"));
            }

            Vec3 lift = new Vec3(0.0, (BowspritThick + JibBoomThick) * 0.5, 0.0);
            Vec3 jibHeel = heel.Lerp(cap, 0.55) + lift;
            Vec3 jibEnd = cap + lift + (way * (length * JibBoomReach / way.X));
            lines.Add(Spar(jibHeel, jibEnd, JibBoomThick, RigFittings.Boom, "jib-boom"));

            // Her headsails furled along the jib-boom and the bowsprit's end.
            Vec3 on = new Vec3(0.0, (JibBoomThick * 0.5) + 0.08, 0.0);
            lines.Add(Spar(jibHeel.Lerp(jibEnd, 0.5) + on, jibHeel.Lerp(jibEnd, 0.95) + on, 0.2, Furl, "furled"));
            lines.Add(Spar(jibHeel.Lerp(jibEnd, 0.05) + on, jibHeel.Lerp(jibEnd, 0.45) + on, 0.26, Furl, "furled"));

            // The bobstay from the cap down to her head knee's fore edge (HeadKnee), or her drawn stem, over her waterline; the foremast's stays out.
            double waterline = layout.Structure != null ? layout.Structure.WaterlineY : 0.0;
            double low = waterline + 0.5;
            double cutwater = HeadKnee.ForeAt(shell, waterline, low);
            if (double.IsNaN(cutwater))
            {
                cutwater = stem;
                while (cutwater > stem - 8.0 && double.IsNaN(shell.Breadth(cutwater, low, 1)))
                {
                    cutwater -= 0.05;
                }
            }

            lines.Add(Spar(cap, new Vec3(cutwater, low, 0.0), StayThick * 1.5, RigFittings.Wire, "bobstay"));
            Vec3 face = new Vec3(foremast.Centre.X + foremast.Radius, 0.0, foremast.Centre.Y);
            lines.Add(Spar(face.WithY(Level(foremast, TopAt) - 0.3), heel.Lerp(cap, 0.75), StayThick, RigFittings.Wire, "stay"));
            lines.Add(Spar(face.WithY(Crosstree(foremast) - 0.25), cap + lift, StayThick, RigFittings.Wire, "stay"));
            lines.Add(Spar(face.WithY(Level(foremast, TopgallantAt)), jibHeel.Lerp(jibEnd, 0.6), StayThick, RigFittings.Wire, "stay"));
            lines.Add(Spar(face.WithY(foremast.Top - 0.25), jibEnd, StayThick, RigFittings.Wire, "stay"));
        }
    }
}

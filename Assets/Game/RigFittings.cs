using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her rigging over her decks, worked out from her data as the Godot game's
    /// DeckWorks.rigging: a signal halyard from each arm of a mast's crosstree (MastFittings)
    /// down to its cleat on that side; a stay from a mast's head to the next spar's along
    /// her, a mast's or a funnel's, and from mast to mast over what stands between; on a ship
    /// of two masts the wireless aerial between their heads, a spreader athwart each; and a
    /// cargo derrick on a mast over the hatch it works (DeckFurniture's hatches within
    /// DerrickNear and DerrickFar of it along her, on its line), its boom heeled on a
    /// gooseneck band and topped up toward the hatch's middle, its topping lift up to the
    /// mast and its runner down to a hook block. Every line keeps a body's height and jump
    /// clear over every top a body can stand on under it (Clears), or it is not drawn: no
    /// stay comes down to her deck. Each line is a part of tools/models/rigging.py drawn out
    /// from one end to the other and across to its thickness. A ship under sail is rigged as
    /// a barque instead (SailRig), its lines and spars drawn the same way. Drawn only (D6).
    /// </summary>
    public static class RigFittings
    {
        public const string Rope = "rig_rope";
        public const string Wire = "rig_wire";
        public const string Boom = "derrick_boom";
        public const string Hook = "hook_block";
        public const string Band = "gooseneck_band";
        public const string Spreader = "aerial_spreader";

        private static readonly string[] Parts = { Rope, Wire, Boom, Hook, Band, Spreader };

        /// <summary>The thickness each part is made at (rigging.py), and its mast's for a band.</summary>
        public const double LineMade = 0.025;
        public const double BoomMade = 0.14;
        public const double BandMade = 0.2;
        public const double SpreaderMade = 0.08;

        /// <summary>Each line's thickness: a halyard's rope, a stay's wire, an aerial's wire and its spreader.</summary>
        public const double Halyard = 0.025;
        public const double Stay = 0.04;
        public const double AerialWire = 0.02;
        public const double AerialSpreader = 0.08;

        /// <summary>A halyard is rove through the crosstree's arm this far in from its end, and leads down the mast this far off its face.</summary>
        public const double HalyardInboard = 0.05;
        public const double HalyardOff = 0.06;

        /// <summary>How far past a mast of MastFittings.MadeFor's radius its crosstree's arms reach (masts.py's REACH).</summary>
        public const double CrosstreeReach = 1.1;

        /// <summary>A stay is made fast this far under a mast's top, on its face; on a funnel this far under its top.</summary>
        public const double StayUnder = 0.3;
        public const double FunnelUnder = 0.12;

        /// <summary>The aerial's spreaders under the mastheads, and its wires either side of her centre line.</summary>
        public const double AerialUnder = 0.8;
        public static readonly double[] AerialWires = { -0.6, -0.2, 0.2, 0.6 };

        /// <summary>How near the face of a spar it is fixed to a line may come, and how far apart along it its points are tried.</summary>
        public const double Tolerance = 0.12;
        public const double Step = 0.1;

        /// <summary>A derrick works a hatch on its mast's line this far fore or aft of it; its boom, its band, its topping and its gear.</summary>
        public const double DerrickNear = 3.0;
        public const double DerrickFar = 12.0;
        public const double Derrick = 0.14;
        public const double GooseneckOut = 0.05;
        public const double GooseneckTall = 0.16;
        public const double DerrickTopped = 25.0;
        public const double LiftUnder = 0.6;
        public const double Lift = 0.03;
        public const double Runner = 0.025;
        public const double HookTall = 0.25;
        public const double HookThick = 0.12;

        /// <summary>One line of her rigging: from one point of her ship space to another, so thick, as a part, fixed to its spars.</summary>
        public sealed class Line
        {
            public Vec3 From;
            public Vec3 To;
            public double Thickness;
            public string Part = Rope;
            public string Kind = string.Empty;
            public List<ShipBlocker> Spars = new List<ShipBlocker>();

            /// <summary>Where on her plan no body stands for the line to keep clear of — outboard of her rail —, or null.</summary>
            public Func<Vec2, bool>? Outside;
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

        public static void Dress(Fittings fittings, BrawlRules rules)
        {
            if (!Has(fittings.Kit) || !fittings.Kit.Has(MastFittings.Crosstree))
            {
                return;
            }

            if (SailRig.UnderSail(fittings.Layout))
            {
                SailRig.Dress(fittings, rules);
                return;
            }

            foreach (Line line in Lines(fittings.Layout, rules))
            {
                fittings.Add(line.Part, Place(line), false);
            }
        }

        /// <summary>Where a line's part is set down: its first end at the pivot, its +X drawn out to the other, across to its thickness.</summary>
        public static Matrix4x4 Place(Line line)
        {
            Vector3 from = Axes.Point(line.From);
            Vector3 to = Axes.Point(line.To);
            Vector3 along = to - from;
            float length = along.magnitude;
            Vector3 way = length > 1e-6f ? along / length : Vector3.up;
            Vector3 side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 other = Vector3.Cross(way, side);
            float thick;
            float drawn = length;
            switch (line.Part)
            {
                case Boom:
                    thick = (float)(line.Thickness / BoomMade);
                    break;
                case Band:
                    thick = (float)(line.Thickness / BandMade);
                    drawn = 1f;
                    break;
                case Spreader:
                    thick = (float)(line.Thickness / SpreaderMade);
                    side = Vector3.up;
                    other = Vector3.Cross(way, side);
                    break;
                case SailRig.Yard:
                case SailRig.Furl:
                    thick = (float)(line.Thickness / (line.Part == SailRig.Yard ? SailRig.YardMade : SailRig.FurlMade));
                    Upright(way, ref side, ref other);
                    break;
                case SailRig.Deadeyes:
                    // Made at its length, along the shroud up from its channel.
                    thick = 1f;
                    drawn = 1f;
                    Upright(way, ref side, ref other);
                    break;
                case Hook:
                    // Its pivot at the top, its hook down -X: drawn from its foot up, unscaled.
                    thick = 1f;
                    drawn = 1f;
                    way = Vector3.up;
                    side = Vector3.right;
                    other = Vector3.forward;
                    break;
                default:
                    thick = (float)(line.Thickness / LineMade);
                    break;
            }

            Matrix4x4 place = Matrix4x4.identity;
            place.SetColumn(0, way * drawn);
            place.SetColumn(1, side * thick);
            place.SetColumn(2, other * thick);
            place.SetColumn(3, new Vector4(from.x, from.y, from.z, 1f));
            return place;
        }

        /// <summary>A part's up (+Z in Blender) kept as near her up as its line lets it.</summary>
        private static void Upright(Vector3 way, ref Vector3 side, ref Vector3 other)
        {
            Vector3 up = Vector3.up - (way * Vector3.Dot(Vector3.up, way));
            if (up.sqrMagnitude < 1e-6f)
            {
                return;
            }

            side = up.normalized;
            other = Vector3.Cross(way, side);
        }

        /// <summary>Every line of her rigging that clears a body, as the Godot game's rigging; a ship under sail's, SailRig's.</summary>
        public static List<Line> Lines(ShipLayout layout, BrawlRules rules)
        {
            if (SailRig.UnderSail(layout))
            {
                return SailRig.Lines(layout, rules);
            }

            List<ShipBlocker> spars = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder && blocker.Name.Length == 0 && !VentFittings.IsVent(blocker))
                {
                    spars.Add(blocker);
                }
            }

            spars.Sort((a, b) => a.Centre.X.CompareTo(b.Centre.X));
            List<ShipBlocker> masts = spars.FindAll(spar => !MastFittings.IsFunnel(layout, spar));
            List<Line> lines = new List<Line>();
            foreach (ShipBlocker mast in masts)
            {
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    lines.AddRange(Halyards(layout, rules, mast, side));
                }
            }

            for (int index = 0; index + 1 < spars.Count; index++)
            {
                if (masts.Contains(spars[index]) || masts.Contains(spars[index + 1]))
                {
                    lines.Add(StayBetween(layout, spars[index], spars[index + 1]));
                }
            }

            for (int index = 0; index + 1 < masts.Count; index++)
            {
                if (spars.IndexOf(masts[index + 1]) - spars.IndexOf(masts[index]) > 1)
                {
                    lines.Add(StayBetween(layout, masts[index], masts[index + 1]));
                }
            }

            if (masts.Count == 2)
            {
                lines.AddRange(Aerial(masts[0], masts[1]));
            }

            List<Line> clear = lines.FindAll(line => Clears(layout, rules, line));
            Dictionary<ShipBlocker, ShipBlocker> worked = new Dictionary<ShipBlocker, ShipBlocker>();
            foreach (DeckFurniture.Found found in DeckFurniture.Of(layout))
            {
                if (found.Piece != DeckFurniture.Piece.Hatch)
                {
                    continue;
                }

                ShipBlocker hatch = found.Blocker;
                Vec2 middle = hatch.Area.GetCenter();
                ShipBlocker? nearest = null;
                foreach (ShipBlocker mast in masts)
                {
                    double off = Math.Abs(middle.X - mast.Centre.X);
                    bool onLine = hatch.Area.Position.Y <= mast.Centre.Y && hatch.Area.End.Y >= mast.Centre.Y;
                    if (!onLine || off < DerrickNear || off > DerrickFar)
                    {
                        continue;
                    }

                    if (nearest == null || off < Math.Abs(middle.X - nearest.Centre.X))
                    {
                        nearest = mast;
                    }
                }

                if (nearest != null)
                {
                    worked[hatch] = nearest;
                }
            }

            foreach (KeyValuePair<ShipBlocker, ShipBlocker> pair in worked)
            {
                clear.AddRange(DerrickOver(layout, rules, pair.Value, pair.Key));
            }

            return clear;
        }

        private static Line Make(Vec3 from, Vec3 to, double thickness, string part, string kind, params ShipBlocker[] spars)
        {
            return new Line { From = from, To = to, Thickness = thickness, Part = part, Kind = kind, Spars = new List<ShipBlocker>(spars) };
        }

        private static List<Line> Halyards(ShipLayout layout, BrawlRules rules, ShipBlocker mast, double side)
        {
            Vec2 centre = mast.Centre;
            double yard = mast.Top - ((mast.Top - mast.Bottom) * MastFittings.CrosstreeDown);
            double reach = (mast.Radius / MastFittings.MadeFor * (MastFittings.MadeFor + CrosstreeReach)) - HalyardInboard;
            Vec3 arm = new Vec3(centre.X, yard, centre.Y + (side * reach));
            double off = centre.Y + (side * (mast.Radius + HalyardOff));
            List<(Rect2 Area, double Height)> tops = TopsUnder(layout, rules, arm, new Vec3(centre.X, arm.Y, off), mast);
            double under = double.NegativeInfinity;
            foreach ((Rect2 _, double height) in tops)
            {
                under = Math.Max(under, height);
            }

            double cleat = mast.Bottom + MastFittings.Cleat;
            double lead = Math.Max(under + rules.BodyHeight + rules.JumpHeight + (Halyard * 0.5), cleat);
            if (lead >= yard)
            {
                return new List<Line>();
            }

            Vec3 turn = new Vec3(centre.X, lead, off);
            return new List<Line>
            {
                Make(arm, turn, Halyard, Rope, "halyard", mast),
                Make(turn, new Vec3(centre.X, cleat, off), Halyard, Rope, "halyard", mast),
            };
        }

        private static Line StayBetween(ShipLayout layout, ShipBlocker aft, ShipBlocker fore)
        {
            Vec3 End(ShipBlocker spar, double sign)
            {
                double under = MastFittings.IsFunnel(layout, spar) ? FunnelUnder : StayUnder;
                return new Vec3(spar.Centre.X + (sign * spar.Radius), spar.Top - under, spar.Centre.Y);
            }

            return Make(End(aft, 1.0), End(fore, -1.0), Stay, Wire, "stay", aft, fore);
        }

        private static List<Line> Aerial(ShipBlocker aft, ShipBlocker fore)
        {
            Vec3 End(ShipBlocker spar, double sign)
            {
                return new Vec3(spar.Centre.X + (sign * (spar.Radius + (AerialSpreader * 0.5))), spar.Top - AerialUnder, spar.Centre.Y);
            }

            Vec3[] ends = { End(aft, 1.0), End(fore, -1.0) };
            List<Line> lines = new List<Line>();
            double span = AerialWires[AerialWires.Length - 1] + AerialSpreader;
            foreach (Vec3 at in ends)
            {
                Vec3 across = new Vec3(0.0, 0.0, span);
                lines.Add(Make(at - across, at + across, AerialSpreader, Spreader, "spreader", aft, fore));
            }

            foreach (double wire in AerialWires)
            {
                Vec3 across = new Vec3(0.0, -AerialSpreader, wire);
                lines.Add(Make(ends[0] + across, ends[1] + across, AerialWire, Wire, "aerial", aft, fore));
            }

            return lines;
        }

        private static List<Line> DerrickOver(ShipLayout layout, BrawlRules rules, ShipBlocker mast, ShipBlocker hatch)
        {
            Vec2 middle = hatch.Area.GetCenter();
            Vec2 toward = (middle - mast.Centre) / (middle - mast.Centre).Length();
            Vec2 face = mast.Centre + (toward * mast.Radius);
            double headroom = rules.BodyHeight + rules.JumpHeight;
            double under = double.NegativeInfinity;
            foreach ((Rect2 _, double height) in TopsUnder(layout, rules, new Vec3(face.X, 0.0, face.Y), new Vec3(middle.X, 0.0, middle.Y), mast))
            {
                under = Math.Max(under, height);
            }

            double band = under + headroom;
            Vec3 heel = new Vec3(face.X, band + (Derrick * 0.5), face.Y);
            double reach = face.DistanceTo(middle);
            Vec3 head = new Vec3(middle.X, heel.Y + (reach * ExactTan(DerrickTopped)), middle.Y);
            Vec3 lift = new Vec3(face.X, mast.Top - LiftUnder, face.Y);
            if (head.Y >= lift.Y)
            {
                return new List<Line>();
            }

            double hook = under + headroom + HookTall + HookThick;
            Vec3 axis = new Vec3(mast.Centre.X, 0.0, mast.Centre.Y);
            List<Line> lines = new List<Line>
            {
                Make(axis + new Vec3(0.0, band, 0.0), axis + new Vec3(0.0, band + GooseneckTall, 0.0), mast.Radius, Band, "gooseneck", mast),
                Make(heel, head, Derrick, Boom, "boom", mast),
                Make(head, lift, Lift, Wire, "lift", mast),
                Make(head, new Vec3(head.X, hook, head.Z), Runner, Rope, "runner", mast),
                Make(new Vec3(head.X, hook, head.Z), new Vec3(head.X, hook - HookTall, head.Z), HookThick, Hook, "hook", mast),
            };
            foreach (Line line in lines)
            {
                if (line.Kind != "gooseneck" && !Clears(layout, rules, line))
                {
                    return new List<Line>();
                }
            }

            return lines;
        }

        private static double ExactTan(double degrees)
        {
            return SimMath.Tan(SimMath.DegToRad(degrees));
        }

        /// <summary>
        /// Whether every point of a line stands within Tolerance of the face of a spar it is
        /// fixed to, where no body stands (Line.Outside), or a body's height and jump over
        /// every top a body can stand on under it.
        /// </summary>
        public static bool Clears(ShipLayout layout, BrawlRules rules, Line line)
        {
            double half = line.Thickness * 0.5;
            double headroom = rules.BodyHeight + rules.JumpHeight;
            List<(Rect2 Area, double Height)> tops = TopsUnder(layout, rules, line.From, line.To, true, line.Spars.ToArray());
            double length = (line.To - line.From).Length();
            int steps = Math.Max(1, (int)Math.Ceiling(length / Step));
            for (int step = 0; step <= steps; step++)
            {
                Vec3 point = line.From + ((line.To - line.From) * ((double)step / steps));
                Vec2 at = new Vec2(point.X, point.Z);
                bool held = false;
                foreach (ShipBlocker spar in line.Spars)
                {
                    held = held || at.DistanceTo(spar.Centre) + half <= spar.Radius + Tolerance;
                }

                if (held || (line.Outside != null && line.Outside(at)))
                {
                    continue;
                }

                double highest = double.NegativeInfinity;
                foreach ((Rect2 area, double height) in tops)
                {
                    if (height > highest && area.HasPoint(at))
                    {
                        highest = height;
                    }
                }

                if (point.Y - half < highest + headroom)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>How long a slice of a stair's run is taken as one top, as high as its upper end.</summary>
        public const double RampSlice = 0.25;

        /// <summary>
        /// Every top a body can stand on whose round reaches over her plan between two points —
        /// a deck's, a stair's slice by slice, a blocker's but the spars' and a stair's side
        /// rails — grown by a body's radius.
        /// </summary>
        private static List<(Rect2 Area, double Height)> TopsUnder(ShipLayout layout, BrawlRules rules, Vec3 from, Vec3 to, params ShipBlocker[] spars)
        {
            return TopsUnder(layout, rules, from, to, false, spars);
        }

        /// <summary>The highest deck under a blocker's middle, no higher than its foot: what a body would jump onto it from; its foot, over none.</summary>
        private static double Floor(ShipLayout layout, ShipBlocker blocker)
        {
            Vec2 middle = blocker.Shape == ShipBlocker.BlockerShape.Cylinder ? blocker.Centre : blocker.Area.GetCenter();
            double floor = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= blocker.Bottom + 0.01 && platform.Area.HasPoint(middle))
                {
                    floor = Math.Max(floor, platform.Height);
                }
            }

            return double.IsNegativeInfinity(floor) ? blocker.Bottom : floor;
        }

        /// <summary>
        /// The tops under a line a body stands on; standing, a blocker too tall over its foot
        /// for a body's jump to reach — a charthouse on her poop — as only its own top, which a
        /// line clears but a body is never on, its height and jump taken off it.
        /// </summary>
        private static List<(Rect2 Area, double Height)> TopsUnder(ShipLayout layout, BrawlRules rules, Vec3 from, Vec3 to, bool standing, params ShipBlocker[] spars)
        {
            double reach = rules.BodyRadius;
            Rect2 under = new Rect2(Math.Min(from.X, to.X), Math.Min(from.Z, to.Z), Math.Abs(from.X - to.X), Math.Abs(from.Z - to.Z)).Grow(reach);
            List<(Rect2 Area, double Height)> near = new List<(Rect2 Area, double Height)>();
            void Add(Rect2 area, double height)
            {
                Rect2 grown = area.Grow(reach);
                if (grown.Intersects(under, true))
                {
                    near.Add((grown, height));
                }
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                Add(platform.Area, platform.Height);
            }

            // A stair in slices along its run, each as high as its upper end.
            foreach (ShipRamp ramp in layout.Ramps)
            {
                bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
                Rect2 area = ramp.Area;
                double run = alongX ? area.Size.X : area.Size.Y;
                int slices = Math.Max(1, (int)Math.Ceiling(run / RampSlice));
                for (int slice = 0; slice < slices; slice++)
                {
                    double low = run * slice / slices;
                    double high = run * (slice + 1) / slices;
                    Rect2 part = alongX
                        ? new Rect2(area.Position.X + low, area.Position.Y, high - low, area.Size.Y)
                        : new Rect2(area.Position.X, area.Position.Y + low, area.Size.X, high - low);
                    double top = Math.Max(ramp.HeightAt(part.Position.X, part.Position.Y), ramp.HeightAt(part.End.X, part.End.Y));
                    Add(part, top);
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                // Only what stands under the line is asked any more of: a Titanic's eleven
                // thousand blockers each went through her stairs and her decks for every line,
                // fifteen seconds of her load (#298).
                Rect2 area = blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                    ? new Rect2(blocker.Centre.X - blocker.Radius, blocker.Centre.Y - blocker.Radius, blocker.Radius * 2.0, blocker.Radius * 2.0)
                    : blocker.Area;
                if (!area.Grow(reach).Intersects(under, true))
                {
                    continue;
                }

                // A stair's side rail is a railing a body holds to, no top it stands on.
                if (Array.IndexOf(spars, blocker) >= 0 || StairFittings.IsSideRail(layout, blocker))
                {
                    continue;
                }

                bool reached = blocker.Top - Floor(layout, blocker) <= rules.JumpHeight + rules.StepHeight;
                Add(area, standing && !reached ? blocker.Top - (rules.BodyHeight + rules.JumpHeight) : blocker.Top);
            }

            return near;
        }
    }
}

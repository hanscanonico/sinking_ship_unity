using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where water pours through an opening inside her, and how hard (the Godot game's
    /// InnerWater: _find_wet, _show_pour, _blow, and InnerWaterSheets.rooms): wherever one
    /// side's water stands over the opening's bottom and Pours higher than the other's, a sheet
    /// hangs from where it leaves the higher side to where it meets the lower — or the floor
    /// there —, falling along the world's down and thrown out as a jet is by the head over it;
    /// through a hole in a deck or a porthole a second sheet across the first; froth where it
    /// lands; each kept inside the cell it falls into. What is shut until it fails pours once
    /// the pose has it given way — a thin trickle while it only leaks —; a watertight door
    /// pours through what its leaf has not covered. Never through the gash, a deck's gaps or a
    /// leak, nor down through a well's open top (the sea comes aboard a well over its edges).
    /// And a cell whose water reaches an opening's top blows its air out there, a burst of
    /// bubbles on its water. Presentation only (D5): it reads the poses and the openings and
    /// moves no water; everything is in her ship space, on the sim's axes, and engine-free.
    /// </summary>
    public sealed class PourPlan
    {
        /// <summary>How far under its highest corner a pour's side may stand and still be drawn over its bottom.</summary>
        public const double Shows = 0.02;

        /// <summary>The least difference across an opening that pours, in metres, and the fall at which a pour is a solid sheet where the pose has no flow through it.</summary>
        public const double Pours = 0.03;
        public const double Flood = 1.0;

        /// <summary>The water through an opening, in m³ a second per metre of its width, at which its pour is a solid sheet; and the least strength one is drawn at.</summary>
        public const double FlowFull = 2.0;
        public const double Thinnest = 0.15;

        /// <summary>
        /// How far into the lower side a pour hangs off its opening, clear of the wall: a wall's
        /// half thickness and a little; for an opening in her shell, the shell and the lining
        /// inside it — or, where her data lines the room further in (ShellLining), OffWall off
        /// that lining's face, so the jet is seen from the room.
        /// </summary>
        public const double OffWall = 0.12;
        public const double OffShell = 0.4;

        /// <summary>The furthest a pour is thrown out from its opening as it falls, in metres.</summary>
        public const double MostThrow = 1.6;

        /// <summary>How much of its width a leaking opening's trickle is.</summary>
        public const double Trickle = 0.12;

        /// <summary>The froth where a pour lands: how far out along its fall it spreads, at the least and at a full flood; how much wider than the pour; how far over the water.</summary>
        public const double LandingLeast = 0.5;
        public const double LandingMost = 1.1;
        public const double LandingWider = 0.4;
        public const double FrothLift = 0.015;

        /// <summary>The air a cell blows out through an opening as its water reaches the top: a burst this wide, standing this far into the side it comes out of.</summary>
        public const double BurstWidth = 1.4;
        public const double BurstIn = 0.4;

        /// <summary>How far under both poses' heights an opening's middle may stand on the ship drawn between them: far more than a tick's turn moves it.</summary>
        public const double TickSlack = 0.05;

        /// <summary>The cell a side of an opening has for the sea or the sky.</summary>
        public const int Sea = -1;

        /// <summary>The room of a pour that falls into the sea: everywhere.</summary>
        public static readonly Aabb Anywhere = new Aabb(new Vec3(-1e9, -1e9, -1e9), new Vec3(2e9, 2e9, 2e9));

        /// <summary>What crosses a pour: nothing, a second sheet across a hole in a deck, or one edge-on to a round jet's.</summary>
        public enum Crossing
        {
            None,
            Deck,
            Round,
        }

        /// <summary>
        /// A pour as drawn at a moment, in her ship space: a sheet Width across along Across and
        /// Tall down along the world's down (Up its up), its middle at Middle, Normal pointing
        /// into the side it falls into; thrown Thrown metres out along Normal by its foot; as
        /// hard as Strength (Thinnest…1); lit by the sky where Outdoor. Its crossing, if any, as
        /// wide as CrossWidth; its froth at Lands, LandingAcross along Across by LandingAlong
        /// along Normal. All kept in Room.
        /// </summary>
        public struct Sheet
        {
            public Vec3 Middle;
            public Vec3 Across;
            public Vec3 Up;
            public Vec3 Normal;
            public double Width;
            public double Tall;
            public double Thrown;
            public double Strength;
            public bool Outdoor;
            public Crossing Crossing;
            public double CrossWidth;
            public Vec3 Lands;
            public double LandingAcross;
            public double LandingAlong;
            public Aabb Room;
        }

        /// <summary>
        /// Air blown out of a cell through an opening as its water reaches the top, or a pocket's
        /// as it goes free (PocketPlan): the cell whose water it breaks — Sea for the sea's —, the
        /// point of hers it breaks the water over, where that water stands in the world, and how
        /// wide the burst is.
        /// </summary>
        public readonly struct Burst
        {
            public readonly int Cell;
            public readonly Vec3 At;
            public readonly double Level;
            public readonly double Width;

            public Burst(int cell, Vec3 at, double level, double width = BurstWidth)
            {
                Cell = cell;
                At = at;
                Level = level;
                Width = width;
            }
        }

        private readonly ShipStructure _structure;
        private readonly int[] _sides;
        private readonly double[] _floors;
        private readonly Aabb[] _spans;
        private readonly Aabb[] _rooms;
        private readonly Vec3[] _centres;
        private readonly double[] _reaches;
        private readonly bool[] _drawn;
        private readonly bool[] _shut;

        /// <summary>Per opening, how far into her a pour in from the sea hangs off it (OffShell, or off her lining's face).</summary>
        private readonly double[] _offShell;

        /// <summary>Per opening, whether it has ever been open: one shut until it fails pours from the first pose that has it given way.</summary>
        private readonly bool[] _opened;

        /// <summary>Per opening, the world heights of its two sides' water when last told: a side reaching its top blows its air out.</summary>
        private readonly double[] _lastHeads;
        private readonly List<int> _wet = new List<int>();
        private ShipPose? _wetThen;
        private ShipPose? _wetNow;

        /// <summary>The names of the openings the poses last had flows for, and per opening where its flow lies among them, -1 for none.</summary>
        private List<string>? _flowNames;
        private int[] _flowAt = Array.Empty<int>();

        /// <summary>The ship as drawn at the moment shown: the world's up in her axes, and the world height of her origin.</summary>
        private Vec3 _up = Vec3.Up;
        private double _rise;

        /// <summary>
        /// The pours of a structure through the openings water can pass after the hit
        /// (SinkSchedule.Passages) and, once each gives way, those shut until it fails
        /// (SinkSchedule.Failing): a ship's whole, or a piece's kept (AirVents.Kept); with her
        /// layout, a pour in from the sea hangs off the lining of the room inside (ShellLining).
        /// </summary>
        public PourPlan(ShipStructure structure, IList<ShipOpening> passages, IList<ShipOpening> failing, ShipLayout? layout = null)
        {
            _structure = structure;
            List<ShipOpening> openings = new List<ShipOpening>(passages);
            openings.AddRange(failing);
            Openings = openings;
            int count = openings.Count;
            _sides = new int[count * 2];
            _floors = new double[count * 2];
            _spans = new Aabb[count];
            _rooms = new Aabb[count * 2];
            _centres = new Vec3[count];
            _reaches = new double[count];
            _drawn = new bool[count];
            _shut = new bool[count];
            _opened = new bool[count];
            _lastHeads = new double[count * 2];
            _offShell = new double[count];
            for (int index = 0; index < count; index++)
            {
                ShipOpening opening = openings[index];
                _shut[index] = index >= passages.Count;
                _opened[index] = !_shut[index];
                _lastHeads[index * 2] = double.NegativeInfinity;
                _lastHeads[(index * 2) + 1] = double.NegativeInfinity;
                for (int side = 0; side < 2; side++)
                {
                    int cell = side < opening.Joins.Count ? structure.CellNamed(opening.Joins[side]) : Sea;
                    _sides[(index * 2) + side] = cell;
                    _floors[(index * 2) + side] = cell == Sea ? double.NegativeInfinity : structure.Cells[cell].Low.Y;
                }

                _spans[index] = new Aabb(opening.Centre - (opening.Size * 0.5), opening.Size);
                _centres[index] = opening.Centre;
                _reaches[index] = (opening.Size.Length() * 0.5) + TickSlack;
                _drawn[index] = Drawn(opening);
                for (int side = 0; side < 2; side++)
                {
                    _rooms[(index * 2) + side] = RoomOf(structure, _sides[(index * 2) + side], _spans[index]);
                }

                _offShell[index] = OffShell;
                int inside = _sides[index * 2] != Sea ? _sides[index * 2] : _sides[(index * 2) + 1];
                if (layout != null && inside != Sea && opening.Facing() == 2)
                {
                    double inward = MiddleOf(inside, 2) - opening.Centre.Z;
                    _offShell[index] = Math.Max(OffShell, ShellLining.Depth(layout, opening, inward) + OffWall);
                }
            }
        }

        /// <summary>The openings, by index: the passages', then those shut until they fail.</summary>
        public IReadOnlyList<ShipOpening> Openings { get; }

        /// <summary>The openings whose pours may show between the two poses last found for (Find), by index.</summary>
        public IReadOnlyList<int> Wet => _wet;

        /// <summary>Whether an opening is ever drawn pouring: never the gash, a deck's gaps or a leak, nor a space's open top.</summary>
        public static bool Drawn(ShipOpening opening)
        {
            ShipOpening.OpeningKind kind = opening.Kind;
            return kind != ShipOpening.OpeningKind.Gash
                && kind != ShipOpening.OpeningKind.FloorGaps
                && kind != ShipOpening.OpeningKind.Leak
                && !OpenTop(opening);
        }

        /// <summary>
        /// Whether an opening is a space's open top — a working deck between bulwarks, open to
        /// the sky. The sea comes aboard such a well over its edges (ShippedWater), never down
        /// through its sky: heeled, its top's low corner dips under the sea long before its
        /// middle does, and a pour hung there would stand over the deck from metres up.
        /// </summary>
        public static bool OpenTop(ShipOpening opening)
        {
            return opening.Kind == ShipOpening.OpeningKind.Open && opening.Joins.Contains(ShipOpening.Sky);
        }

        /// <summary>
        /// The box a pour falling into a side of an opening is drawn in, ship space: the cell's
        /// own and the opening's span — to its faces and no further —; everywhere for the sea.
        /// </summary>
        public static Aabb RoomOf(ShipStructure structure, int cell, Aabb span)
        {
            if (cell == Sea)
            {
                return Anywhere;
            }

            FloodCell flood = structure.Cells[cell];

            // A span's size is as its opening was written: a screen's runs down from its top.
            Vec3 low = new Vec3(
                Math.Min(span.Position.X, span.End.X), Math.Min(span.Position.Y, span.End.Y), Math.Min(span.Position.Z, span.End.Z));
            Vec3 high = new Vec3(
                Math.Max(span.Position.X, span.End.X), Math.Max(span.Position.Y, span.End.Y), Math.Max(span.Position.Z, span.End.Z));
            Vec3 from = new Vec3(Math.Min(flood.Low.X, low.X), Math.Min(flood.Low.Y, low.Y), Math.Min(flood.Low.Z, low.Z));
            Vec3 to = new Vec3(Math.Max(flood.High.X, high.X), Math.Max(flood.High.Y, high.Y), Math.Max(flood.High.Z, high.Z));
            return new Aabb(from, to - from);
        }

        /// <summary>How far into her a pour in from the sea through an opening hangs off it.</summary>
        public double OffShellOf(int index)
        {
            return _offShell[index];
        }

        /// <summary>The box a pour falling into side 0 or 1 of an opening is kept in.</summary>
        public Aabb Room(int index, int side)
        {
            return _rooms[(index * 2) + side];
        }

        /// <summary>The cell on side 0 or 1 of an opening, Sea for the sea or the sky.</summary>
        public int Side(int index, int side)
        {
            return _sides[(index * 2) + side];
        }

        /// <summary>
        /// How hard a pour is drawn pouring, Thinnest…1: from the water passing its opening in m³
        /// a second (ShipPose.Flows) over the opening's width; where the pose has none (flow
        /// below 0), from the height its water falls.
        /// </summary>
        public static double Strength(double drop, double flow, double width)
        {
            if (flow < 0.0)
            {
                return Clamp(drop / Flood, Thinnest, 1.0);
            }

            return Clamp(flow / (Math.Max(width, 0.1) * FlowFull), Thinnest, 1.0);
        }

        /// <summary>How wide an opening's water pours: across a wall, its width along it; through a deck, its longer side.</summary>
        public static double WidthOf(ShipOpening opening)
        {
            int axis = opening.Facing();
            if (axis == 1)
            {
                return Math.Max(opening.Size.X, opening.Size.Z);
            }

            return opening.Size[axis == 0 ? 2 : 0];
        }

        /// <summary>
        /// The openings whose pours may show between two poses — every frame draws only those —,
        /// worked out once for the pair (a tick), and the air those that do not pour blow out
        /// since last told, into bursts, their water standing now at the world heights levels has
        /// (the cells', interpolated as drawn). One that pours at no moment between the two poses,
        /// as their sides' water lerps between them, and whose top no cell's water crosses, is
        /// left out. Where an opening stands is bounded by its middle and its reach either way.
        /// Asked again of the same two poses, it does nothing.
        /// </summary>
        public void Find(ShipPose then, ShipPose now, double[] levels, Vec3 up, double rise, List<Burst> bursts)
        {
            if (ReferenceEquals(then, _wetThen) && ReferenceEquals(now, _wetNow))
            {
                return;
            }

            _wetThen = then;
            _wetNow = now;
            _up = up;
            _rise = rise;
            _wet.Clear();
            Vec3 rowThen = then.Transform.Basis.Row1;
            Vec3 rowNow = now.Transform.Basis.Row1;
            double riseThen = then.Transform.Origin.Y;
            double riseNow = now.Transform.Origin.Y;
            for (int index = 0; index < Openings.Count; index++)
            {
                if (!_opened[index])
                {
                    if (!now.Opened.TryGetValue(Openings[index].Name, out int failed) || failed == 0)
                    {
                        continue;
                    }

                    _opened[index] = true;
                }

                if (!_drawn[index])
                {
                    continue;
                }

                int first = _sides[index * 2];
                int second = _sides[(index * 2) + 1];
                double firstThen = LevelOf(then, first);
                double firstNow = LevelOf(now, first);
                double secondThen = LevelOf(then, second);
                double secondNow = LevelOf(now, second);
                Vec3 centre = _centres[index];
                double middleThen = rowThen.Dot(centre) + riseThen;
                double middleNow = rowNow.Dot(centre) + riseNow;
                double lowest = Math.Min(middleThen, middleNow) - _reaches[index];
                double highest = Math.Max(middleThen, middleNow) + _reaches[index];
                bool pours =
                    Math.Max(Math.Max(firstThen, secondThen), Math.Max(firstNow, secondNow)) > lowest + Shows
                    && Math.Max(Math.Abs(firstThen - secondThen), Math.Abs(firstNow - secondNow)) >= Pours
                    && Math.Min(Math.Min(firstThen, secondThen), Math.Min(firstNow, secondNow)) < highest - Pours;
                bool crosses =
                    (first != Sea && Math.Max(firstThen, firstNow) >= lowest && Math.Min(firstThen, firstNow) <= highest)
                    || (second != Sea && Math.Max(secondThen, secondNow) >= lowest && Math.Min(secondThen, secondNow) <= highest);
                if (pours || crosses)
                {
                    _wet.Add(index);
                    continue;
                }

                double headFirst = Head(levels, first);
                double headSecond = Head(levels, second);
                double lastFirst = _lastHeads[index * 2];
                double lastSecond = _lastHeads[(index * 2) + 1];
                if (!double.IsNegativeInfinity(lastFirst)
                    && ((first != Sea && lastFirst < highest && headFirst >= lowest)
                        || (second != Sea && lastSecond < highest && headSecond >= lowest)))
                {
                    Blow(index, headFirst, headSecond, Reach(_spans[index]).Y, bursts);
                }
                else
                {
                    _lastHeads[index * 2] = headFirst;
                    _lastHeads[(index * 2) + 1] = headSecond;
                }
            }
        }

        /// <summary>
        /// The pour through an opening found wet (Find), at the moment drawn: the cells' water
        /// at the world heights levels has, the sea at 0, under the pose now, on the ship as
        /// drawn — the world's up in her axes and the world height of her origin. Whether it
        /// pours, and if so its sheet; and the air blown out of a side whose water has just
        /// reached its top, into bursts.
        /// </summary>
        public bool Plan(int index, double[] levels, ShipPose pose, Vec3 up, double rise, List<Burst> bursts, out Sheet sheet)
        {
            sheet = default;
            _up = up;
            _rise = rise;
            ShipOpening opening = Openings[index];
            int first = _sides[index * 2];
            int second = _sides[(index * 2) + 1];
            double headFirst = Head(levels, first);
            double headSecond = Head(levels, second);
            Vec2 span = Reach(_spans[index]);
            double bottom = span.X;
            double top = span.Y;
            if (_drawn[index])
            {
                Blow(index, headFirst, headSecond, top, bursts);
            }

            if (!_drawn[index] || !_opened[index] || Math.Max(headFirst, headSecond) <= bottom + Shows)
            {
                return false;
            }

            int axis = opening.Facing();
            double open = 1.0 - (pose.DoorsShut.TryGetValue(opening.Name, out double shut) ? shut : 0.0);
            int failed = pose.Opened.TryGetValue(opening.Name, out int given) ? given : 0;
            if (failed == 2)
            {
                open = 1.0;
            }
            else if (failed == 1)
            {
                open = Math.Max(_shut[index] ? 0.0 : open, Trickle);
            }
            else if (_shut[index])
            {
                open = 0.0;
            }

            int high = headFirst >= headSecond ? 0 : 1;
            int low = 1 - high;
            double headHigh = high == 0 ? headFirst : headSecond;
            double headLow = high == 0 ? headSecond : headFirst;
            int sideHigh = high == 0 ? first : second;
            int sideLow = high == 0 ? second : first;

            // The floor of the lower side under the opening, as high as it stands in the world.
            Vec3 under = new Vec3(opening.Centre.X, _floors[(index * 2) + low], opening.Centre.Z);
            double floorUnder = sideLow == Sea ? double.NegativeInfinity : Height(under);
            if (open <= 0.0 || headHigh <= bottom + Shows || headHigh - headLow < Pours)
            {
                return false;
            }

            double from = Math.Min(headHigh, top);
            double to = Math.Max(headLow, floorUnder);
            double strength = Strength(headHigh - to, FlowOf(index, pose), WidthOf(opening));
            Vec3 centre = opening.Centre;
            double width;
            Vec3 across;
            Vec3 normal;
            if (axis == 1)
            {
                // A hole in a deck: water falls through it from over the hole, if the higher
                // side is over it, down the hole's longer way.
                if (!Over(sideHigh, opening.Centre.Y))
                {
                    return false;
                }

                from = Height(centre);
                int along = opening.Size.X >= opening.Size.Z ? 0 : 2;
                width = opening.Size[along];
                across = Unit(along);
                normal = Unit(2 - along);
            }
            else if (axis == 0 || axis == 2)
            {
                int along = axis == 0 ? 2 : 0;
                width = opening.Size[along] * open;
                across = Unit(along);
                normal = Unit(axis) * Math.Sign(MiddleOf(sideLow, axis) - centre[axis]);
                centre += normal * (sideHigh == Sea ? _offShell[index] : OffWall);

                // A sliding door's opening is what its leaf has not covered.
                centre += across * (opening.Size[along] * (1.0 - open) * 0.5);
            }
            else
            {
                return false;
            }

            if (from - to < Pours || width <= 0.0 || normal == Vec3.Zero)
            {
                return false;
            }

            double tall = from - to;

            // Through a wall it leaves at the speed the head over it drives and arcs on into the
            // lower side as it falls: thrown 2 √(head × fall) out, a jet from a porthole under the
            // sea, barely a lip off a weir. Pouring in through a deck from the open sky, the sky
            // lights it.
            double thrown = 0.0;
            if (axis != 1)
            {
                double head = Math.Max(headHigh - ((from + Math.Max(bottom, headLow)) * 0.5), 0.0);
                thrown = Math.Min(2.0 * Math.Sqrt(head * tall), MostThrow);
            }

            double shortSide = opening.Size[MostAlong(normal)];
            across = Flat(across);
            normal = Flat(normal);

            // Level with the world, across and out from the opening square to each other.
            normal = (normal - (across * normal.Dot(across))).Normalized();
            sheet.Middle = AtHeight(centre, (from + to) * 0.5);
            sheet.Across = across;
            sheet.Up = _up;
            sheet.Normal = normal;
            sheet.Width = width;
            sheet.Tall = tall;
            sheet.Thrown = thrown;
            sheet.Strength = strength;
            sheet.Outdoor = axis == 1 && sideHigh == Sea;
            sheet.Lands = AtHeight(centre + (normal * thrown), to + FrothLift);
            sheet.LandingAcross = width + LandingWider;
            sheet.LandingAlong = LandingLeast + ((LandingMost - LandingLeast) * strength);
            if (axis == 1)
            {
                sheet.Crossing = Crossing.Deck;
                sheet.CrossWidth = shortSide;
                sheet.LandingAlong = shortSide + LandingWider;
            }
            else if (opening.Kind == ShipOpening.OpeningKind.Porthole)
            {
                // A round jet: a second sheet edge-on to the first, arcing out the same way, so it
                // has a body seen from beside it too.
                sheet.Crossing = Crossing.Round;
                sheet.CrossWidth = width;
            }

            sheet.Room = _rooms[(index * 2) + (headFirst >= headSecond ? 1 : 0)];
            return true;
        }

        /// <summary>The world height a point of hers stands at on the ship as drawn.</summary>
        public double Height(Vec3 point)
        {
            return _up.Dot(point) + _rise;
        }

        /// <summary>A point of hers moved along the world's up to a world height on the ship as drawn.</summary>
        public Vec3 AtHeight(Vec3 point, double height)
        {
            return point + (_up * (height - Height(point)));
        }

        /// <summary>The lowest and highest world heights a box of hers reaches on the ship as drawn (CellSurface.reach).</summary>
        public Vec2 Reach(Aabb box)
        {
            double low = _rise;
            double high = _rise;
            for (int axis = 0; axis < 3; axis++)
            {
                double a = _up[axis] * box.Position[axis];
                double b = _up[axis] * box.End[axis];
                low += Math.Min(a, b);
                high += Math.Max(a, b);
            }

            return new Vec2(low, high);
        }

        /// <summary>
        /// The air out of an opening on the water of each side whose water, at its world
        /// height, has just reached the opening's top since last told: bubbles breaking its
        /// surface beside the opening.
        /// </summary>
        private void Blow(int index, double headFirst, double headSecond, double top, List<Burst> bursts)
        {
            for (int side = 0; side < 2; side++)
            {
                double last = _lastHeads[(index * 2) + side];
                double head = side == 0 ? headFirst : headSecond;
                _lastHeads[(index * 2) + side] = head;
                int cell = _sides[(index * 2) + side];
                if (cell == Sea || double.IsNegativeInfinity(last) || !(last < top && head >= top))
                {
                    continue;
                }

                ShipOpening opening = Openings[index];
                Vec3 at = opening.Centre;
                int axis = opening.Facing();
                if (axis == 0 || axis == 2)
                {
                    at += Unit(axis) * (Math.Sign(MiddleOf(cell, axis) - at[axis]) * BurstIn);
                }

                bursts.Add(new Burst(cell, at, head));
            }
        }

        /// <summary>The water passing an opening under a pose, in m³ a second, or -1 where the pose has no flow for it.</summary>
        private double FlowOf(int index, ShipPose pose)
        {
            if (pose.Flows.Length == 0)
            {
                return -1.0;
            }

            if (!ReferenceEquals(pose.Passages, _flowNames))
            {
                _flowNames = pose.Passages;
                _flowAt = new int[Openings.Count];
                for (int at = 0; at < Openings.Count; at++)
                {
                    _flowAt[at] = pose.Passages.IndexOf(Openings[at].Name);
                }
            }

            int found = _flowAt[index];
            return found != -1 && found < pose.Flows.Length ? pose.Flows[found] : -1.0;
        }

        /// <summary>A cell's water's world height under a pose — its floor's, dry, for a pose that keeps no cells —; the sea's 0.</summary>
        private double LevelOf(ShipPose pose, int cell)
        {
            if (cell == Sea)
            {
                return 0.0;
            }

            return cell < pose.Levels.Length ? pose.Levels[cell] : pose.WorldHeight(_structure.Cells[cell].Low);
        }

        private static double Head(double[] levels, int cell)
        {
            return cell == Sea ? 0.0 : (cell < levels.Length ? levels[cell] : double.NegativeInfinity);
        }

        /// <summary>Whether a side — the sea for Sea — stands over a height of hers.</summary>
        private bool Over(int side, double at)
        {
            return side == Sea || _structure.Cells[side].Low.Y >= at - 0.01;
        }

        /// <summary>The middle of a side along an axis; far out for the sea.</summary>
        private double MiddleOf(int side, int axis)
        {
            if (side == Sea)
            {
                return 1e3;
            }

            FloodCell cell = _structure.Cells[side];
            return (cell.Low[axis] + cell.High[axis]) * 0.5;
        }

        /// <summary>A direction of hers laid level with the world, a unit long.</summary>
        private Vec3 Flat(Vec3 direction)
        {
            return (direction - (_up * direction.Dot(_up))).Normalized();
        }

        private static int MostAlong(Vec3 direction)
        {
            double x = Math.Abs(direction.X);
            double y = Math.Abs(direction.Y);
            double z = Math.Abs(direction.Z);
            return x >= y && x >= z ? 0 : (y >= z ? 1 : 2);
        }

        private static Vec3 Unit(int axis)
        {
            return axis == 0 ? new Vec3(1.0, 0.0, 0.0) : (axis == 1 ? Vec3.Up : new Vec3(0.0, 0.0, 1.0));
        }

        private static double Clamp(double value, double low, double high)
        {
            return value < low ? low : (value > high ? high : value);
        }
    }
}

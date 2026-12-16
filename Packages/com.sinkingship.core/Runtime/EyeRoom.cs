using System;
using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Her solids as the eye meets them (EyeClearance, the Rust game's ADR 0054 and 0079), over a
    /// layout — hers, a piece's, or a frame's (Faces) — on a grid of square cells, so a question
    /// looks only at those near its point. Built once a layout; each cell's solids in layout
    /// order. How high over its feet an eye may stand (EyeHeightAt), how high it may as it goes
    /// (EyeHeightAhead), and whether a solid clips an eye (Clipped).
    /// </summary>
    public sealed class EyeRoom
    {
        /// <summary>The side of a cell, in metres.</summary>
        public const double Cell = 2.0;

        private static readonly Func<int, double, double> AsLaid = EyeClearance.AsLaid;

        private readonly double _originX;
        private readonly double _originZ;
        private readonly int _columns;
        private readonly int _rows;
        private readonly List<EyeClearance.Solid>[] _cells;

        /// <summary>The lowest solid over a point, and how far its underside is over the point.</summary>
        public readonly struct Overhead
        {
            public readonly EyeClearance.Solid Solid;
            public readonly double Headroom;

            public Overhead(EyeClearance.Solid solid, double headroom)
            {
                Solid = solid;
                Headroom = headroom;
            }
        }

        /// <summary>
        /// A solid an eye is in or within Near of, and the eye's height over its underside there
        /// (positive where the eye is above it: through its underside) and under its top.
        /// </summary>
        public readonly struct Clip
        {
            public readonly EyeClearance.Solid Solid;
            public readonly double OverUnderside;
            public readonly double UnderTop;

            public Clip(EyeClearance.Solid solid, double overUnderside, double underTop)
            {
                Solid = solid;
                OverUnderside = overUnderside;
                UnderTop = underTop;
            }
        }

        public EyeRoom(ShipLayout layout)
        {
            Layout = layout;
            double lowX = double.PositiveInfinity;
            double lowZ = double.PositiveInfinity;
            double highX = double.NegativeInfinity;
            double highZ = double.NegativeInfinity;
            foreach (EyeClearance.Solid solid in EyeClearance.Solids(layout))
            {
                Rect2 area = EyeClearance.Footprint(layout, solid);
                lowX = SimMath.Min(lowX, area.Position.X - EyeClearance.DuckReach);
                lowZ = SimMath.Min(lowZ, area.Position.Y - EyeClearance.DuckReach);
                highX = SimMath.Max(highX, area.End.X + EyeClearance.DuckReach);
                highZ = SimMath.Max(highZ, area.End.Y + EyeClearance.DuckReach);
            }

            if (lowX > highX)
            {
                lowX = lowZ = highX = highZ = 0.0;
            }

            _originX = lowX;
            _originZ = lowZ;
            _columns = (int)SimMath.Floor((highX - lowX) / Cell) + 1;
            _rows = (int)SimMath.Floor((highZ - lowZ) / Cell) + 1;
            _cells = new List<EyeClearance.Solid>[_columns * _rows];
            for (int cell = 0; cell < _cells.Length; cell++)
            {
                _cells[cell] = new List<EyeClearance.Solid>();
            }

            foreach (EyeClearance.Solid solid in EyeClearance.Solids(layout))
            {
                Rect2 area = EyeClearance.Footprint(layout, solid);
                int c0 = Column(area.Position.X - EyeClearance.DuckReach);
                int r0 = Row(area.Position.Y - EyeClearance.DuckReach);
                int c1 = Column(area.End.X + EyeClearance.DuckReach);
                int r1 = Row(area.End.Y + EyeClearance.DuckReach);
                for (int row = r0; row <= r1; row++)
                {
                    for (int column = c0; column <= c1; column++)
                    {
                        _cells[(row * _columns) + column].Add(solid);
                    }
                }
            }
        }

        /// <summary>The layout it was built of.</summary>
        public ShipLayout Layout { get; }

        /// <summary>
        /// The solids whose footprints, grown by DuckReach, reach the cell of a point, in layout
        /// order: every one that may be over it, or round it as near as an eye ducks for.
        /// </summary>
        public IReadOnlyList<EyeClearance.Solid> Near(double x, double z)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(z) || double.IsInfinity(z))
            {
                return Array.Empty<EyeClearance.Solid>();
            }

            return _cells[(Row(z) * _columns) + Column(x)];
        }

        /// <summary>
        /// The lowest underside of her solids more than underfoot over a point (layout space, up
        /// y) and how far over it that is, null with none; the eye has its room at Needed or more.
        /// A deck's edge within Near beside the eye is not over it: that is Clipped's.
        /// </summary>
        public Overhead? Headroom(Vec3 feet, double underfoot)
        {
            Overhead? lowest = null;
            foreach (EyeClearance.Solid solid in Near(feet.X, feet.Z))
            {
                if (!Over(solid, feet.X, feet.Z, 0.0))
                {
                    continue;
                }

                double room = Drawn(solid, feet.X, feet.Z, 0.0, AsLaid).Low - feet.Y;
                if (room > underfoot && (lowest == null || room < lowest.Value.Headroom))
                {
                    lowest = new Overhead(solid, room);
                }
            }

            return lowest;
        }

        /// <summary>
        /// The first of her solids, in layout order, an eye is in or within Near of (in her
        /// layout's space): what the camera would draw from inside, or cut open. Null where the
        /// eye is clear of all of them.
        /// </summary>
        public Clip? Clipped(Vec3 eye)
        {
            return Clipped(eye, AsLaid);
        }

        /// <summary>
        /// Clipped with each blocker standing to the top topOf gives it (its index, its layout's
        /// top): as a pose has her funnels, a fallen one's blocker standing only to where it broke
        /// off (FallenFunnels.TopOf).
        /// </summary>
        public Clip? Clipped(Vec3 eye, Func<int, double, double> topOf)
        {
            foreach (EyeClearance.Solid solid in Near(eye.X, eye.Z))
            {
                if (!Over(solid, eye.X, eye.Z, EyeClearance.Near))
                {
                    continue;
                }

                (double low, double high) = Drawn(solid, eye.X, eye.Z, EyeClearance.Near, topOf);
                low -= EyeClearance.Near;
                high += EyeClearance.Near;
                if (eye.Y >= low && eye.Y <= high)
                {
                    return new Clip(solid, eye.Y - (low + EyeClearance.Near), (high - EyeClearance.Near) - eye.Y);
                }
            }

            return null;
        }

        /// <summary>
        /// How high over its feet an eye may stand: EyeHeight where it has room, and under what is
        /// drawn low over the feet, more than underfoot up, Near and DuckClear under its
        /// underside; never under CrawlEye. Eased in from DuckReach off its edge, so its height has
        /// no jump as the feet come under it.
        /// </summary>
        public double EyeHeightAt(Vec3 feet, double underfoot)
        {
            return EyeHeightAt(feet, underfoot, AsLaid);
        }

        /// <summary>EyeHeightAt with each blocker standing to the top topOf gives it, as Clipped has them.</summary>
        public double EyeHeightAt(Vec3 feet, double underfoot, Func<int, double, double> topOf)
        {
            return Under(feet, underfoot, topOf, double.NegativeInfinity);
        }

        /// <summary>
        /// The lowest an eye may stand from its feet on along its going (metres a second) for
        /// LookAhead seconds, Looked at the most: what the view starts to duck for before it is
        /// under it. Ahead, only what it stoops under (Stoop); sampled DuckFull apart.
        /// </summary>
        public double EyeHeightAhead(Vec3 feet, Vec3 going, double underfoot, Func<int, double, double> topOf)
        {
            double lowest = EyeHeightAt(feet, underfoot, topOf);
            double length = going.Length() * EyeClearance.LookAhead;
            if (double.IsNaN(length) || double.IsInfinity(length) || length < 1e-6)
            {
                return lowest;
            }

            Vec3 way = going * (EyeClearance.LookAhead * SimMath.Min(1.0, EyeClearance.Looked / length));
            int steps = SimMath.CeilToInt(SimMath.Min(length, EyeClearance.Looked) / EyeClearance.DuckFull);
            for (int step = 1; step <= steps; step++)
            {
                Vec3 at = feet + (way * ((double)step / steps));
                lowest = SimMath.Min(lowest, Under(at, underfoot, topOf, EyeClearance.Stoop));
            }

            return lowest;
        }

        /// <summary>The height an eye may stand at under her solids near its feet, those it would stand lower than least under left out.</summary>
        private double Under(Vec3 feet, double underfoot, Func<int, double, double> topOf, double least)
        {
            double height = EyeClearance.EyeHeight;
            foreach (EyeClearance.Solid solid in Near(feet.X, feet.Z))
            {
                double away = Away(solid, feet.X, feet.Z);
                if (away >= EyeClearance.DuckReach)
                {
                    continue;
                }

                double low = Drawn(solid, feet.X, feet.Z, EyeClearance.Near, topOf).Low;

                // What the feet stand on or step onto is not over them.
                if (low - feet.Y <= underfoot)
                {
                    continue;
                }

                double under = low - EyeClearance.Near - EyeClearance.DuckClear - feet.Y;
                if (under >= height || under < least)
                {
                    continue;
                }

                double off = Eased((away - EyeClearance.DuckFull) / (EyeClearance.DuckReach - EyeClearance.DuckFull));
                height = SimMath.Min(height, under + ((EyeClearance.EyeHeight - under) * off));
            }

            return SimMath.Max(height, EyeClearance.CrawlEye);
        }

        /// <summary>The column of the grid an x is in, held to the grid.</summary>
        private int Column(double x)
        {
            return Held((x - _originX) / Cell, _columns);
        }

        private int Row(double z)
        {
            return Held((z - _originZ) / Cell, _rows);
        }

        private static int Held(double cells, int count)
        {
            double at = SimMath.Max(SimMath.Floor(cells), 0.0);
            return at >= count - 1 ? count - 1 : (int)at;
        }

        /// <summary>0 at 0 or under, 1 at 1 or over, eased between with no corner at either end.</summary>
        private static double Eased(double t)
        {
            t = SimMath.Clamp(t, 0.0, 1.0);
            return t * t * (3.0 - (2.0 * t));
        }

        private static bool Holds(Rect2 area, double x, double z, double grow)
        {
            Vec2 end = area.End;
            return x >= area.Position.X - grow && x <= end.X + grow && z >= area.Position.Y - grow && z <= end.Y + grow;
        }

        /// <summary>Whether a solid's footprint, grown by a margin all round, is over a point.</summary>
        private bool Over(EyeClearance.Solid solid, double x, double z, double grow)
        {
            switch (solid.Kind)
            {
                case EyeClearance.SolidKind.Platform:
                    return Holds(Layout.Platforms[solid.Index].Area, x, z, grow);
                case EyeClearance.SolidKind.Ramp:
                    return Holds(Layout.Ramps[solid.Index].Area, x, z, grow);
                default:
                    ShipBlocker blocker = Layout.Blockers[solid.Index];
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                    {
                        return Holds(blocker.Area, x, z, grow);
                    }

                    return new Vec2(x, z).DistanceTo(blocker.Centre) <= blocker.Radius + grow;
            }
        }

        /// <summary>How far a solid's footprint must be grown to be over a point: 0 within it.</summary>
        private double Away(EyeClearance.Solid solid, double x, double z)
        {
            if (solid.Kind == EyeClearance.SolidKind.Blocker)
            {
                ShipBlocker blocker = Layout.Blockers[solid.Index];
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    return SimMath.Max(new Vec2(x, z).DistanceTo(blocker.Centre) - blocker.Radius, 0.0);
                }
            }

            Rect2 area = EyeClearance.Footprint(Layout, solid);
            Vec2 end = area.End;
            double dx = SimMath.Max(area.Position.X - x, x - end.X);
            double dz = SimMath.Max(area.Position.Y - z, z - end.Y);
            return SimMath.Max(SimMath.Max(dx, dz), 0.0);
        }

        /// <summary>
        /// A solid's underside and top as drawn at the point of it nearest a point: a stair's
        /// lowest and highest within a margin along its run. A blocker's top is topOf's.
        /// </summary>
        private (double Low, double High) Drawn(EyeClearance.Solid solid, double x, double z, double grow, Func<int, double, double> topOf)
        {
            switch (solid.Kind)
            {
                case EyeClearance.SolidKind.Platform:
                    ShipPlatform deck = Layout.Platforms[solid.Index];
                    return (deck.Height - Layout.DeckThickness, deck.Height);
                case EyeClearance.SolidKind.Ramp:
                    ShipRamp ramp = Layout.Ramps[solid.Index];
                    double a = ramp.Axis == ShipRamp.RampAxis.X ? ramp.HeightAt(x - grow, z) : ramp.HeightAt(x, z - grow);
                    double b = ramp.Axis == ShipRamp.RampAxis.X ? ramp.HeightAt(x + grow, z) : ramp.HeightAt(x, z + grow);
                    return (SimMath.Min(a, b) - EyeClearance.StairDepth, SimMath.Max(a, b));
                default:
                    ShipBlocker blocker = Layout.Blockers[solid.Index];
                    return (blocker.Bottom, SimMath.Max(topOf(solid.Index, blocker.Top), blocker.Bottom));
            }
        }
    }
}

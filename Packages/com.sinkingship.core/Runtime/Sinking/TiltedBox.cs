using System;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// One cell's water at any attitude (§5b.1): its box cut by a surface level with the
    /// world, so in a listing ship the water piles into the box's low corner. Seen along
    /// the world's up, the box's points are three even spreads added up, one per axis, as
    /// wide as the box reaches up on that axis; the share of the box under a surface is the
    /// share of that sum under it — exact, from the box's eight corners (a corner's
    /// simplex, added or taken away) — and so are the water's centre and the height that
    /// holds a given volume. A spread too narrow to divide by is taken as one at its
    /// middle: the share shifts by half its width, and the water's centre across it by the
    /// first term of how it leans that way. Heights are measured along the world's up from
    /// her origin, as the sea's is (Hydrostatics.Sea). Only +, −, ×, ÷ and square roots on
    /// 64-bit floats run here (D4, R21). Ship-local metres.
    /// The Godot game's Turning — an up many boxes follow, for the extension's loops — and
    /// frame() are not here: only the extension's path used them.
    /// </summary>
    public sealed class TiltedBox
    {
        /// <summary>
        /// All three spreads are counted while the middle one times the narrowest's square is
        /// at least NarrowThree of the widest's cube; else two while the middle one's square is
        /// at least NarrowTwo of the widest's; else one — so each sum below keeps its digits.
        /// </summary>
        public const double NarrowThree = 1e-9;
        public const double NarrowTwo = 1e-8;

        /// <summary>
        /// How near the solved height comes, as a share of the box's height along the up, and
        /// the most steps it takes.
        /// </summary>
        public const double Tolerance = 1e-12;
        public const int SolveSteps = 60;

        /// <summary>The box's least corner and its extent, x, y, z.</summary>
        private readonly double[] _low = { 0.0, 0.0, 0.0 };
        private readonly double[] _size = { 0.0, 0.0, 0.0 };

        /// <summary>
        /// The water it holds full, in m³, and the thin surface over its ceiling once it is
        /// full (§5b.1), in m² per metre of head.
        /// </summary>
        private readonly double _capacity;
        private readonly double _fullArea;

        /// <summary>The share of its water's shift across her, athwartships, that counts (FloodCell.Sideways).</summary>
        private readonly double _sideways = 1.0;

        /// <summary>
        /// At the attitude it was last turned to: whether each axis runs up (1) or down (0)
        /// along the world's up; the height of its lowest and highest corner; the axes widest
        /// first and their widths a ≥ b ≥ c; how many of them count (3, 2 or 1); and how far
        /// the dropped ones shift the share.
        /// </summary>
        private readonly byte[] _rising = { 1, 1, 1 };
        private readonly double[] _widths = { 0.0, 0.0, 0.0 };
        private double _bottom;
        private double _top;
        private readonly int[] _order = { 1, 0, 2 };
        private double _a;
        private double _b;
        private double _c;
        private int _counted = 1;
        private double _shift;

        /// <summary>The rate the share rises at, as ShareRising last found it.</summary>
        private double _slope;

        /// <summary>Where along each axis CentreInto finds the water's centre, worked in place.</summary>
        private readonly double[] _along = { 0.5, 0.5, 0.5 };

        /// <summary>
        /// The up it was last turned to; and the water last asked its height of at it, and that
        /// height: asked again, the same (Height). And the water asked before it, and its height:
        /// a step taken over from the state it left asks that state's water again (SinkStepper's
        /// halvings, the bake's landings). The same for the volume under the last two heights
        /// asked at it (Volume): a solve asks it again of every head that stands.
        /// </summary>
        private readonly double[] _up = { double.NaN, double.NaN, double.NaN };
        private double _asked = double.NaN;
        private double _answer = double.NaN;
        private double _askedBefore = double.NaN;
        private double _answerBefore = double.NaN;
        private double _under = double.NaN;
        private double _volume = double.NaN;
        private double _underBefore = double.NaN;
        private double _volumeBefore = double.NaN;

        /// <summary>
        /// The box from low to high holding capacity m³ of water, with fullArea of
        /// surface over its ceiling once full, its water's shift across her
        /// counted at sideways of itself; turned level.
        /// </summary>
        public TiltedBox(Vec3 low, Vec3 high, double capacity, double fullArea, double sideways = 1.0)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                _low[axis] = low[axis];
                _size[axis] = high[axis] - low[axis];
            }

            _capacity = capacity;
            _fullArea = fullArea;
            _sideways = sideways;
            Turn(0.0, 1.0, 0.0);
        }

        /// <summary>
        /// A cell's box under the sea's constants: the water its permeability and shape leave
        /// room for, the thin surface over its ceiling once full, and its sideways share.
        /// </summary>
        public static TiltedBox Of(FloodCell cell, SeaPhysics sea)
        {
            double plan = (cell.High.X - cell.Low.X) * (cell.High.Z - cell.Low.Z);
            double area = plan * cell.PermeabilityIn(sea) * cell.Shape;
            double capacity = area * (cell.High.Y - cell.Low.Y);
            return new TiltedBox(cell.Low, cell.High, capacity, area * sea.FullSurface, cell.Sideways);
        }

        /// <summary>
        /// Turns the box to the attitude where the world's up is (upX, upY, upZ) in the
        /// ship's axes, a unit vector.
        /// </summary>
        public void Turn(double upX, double upY, double upZ)
        {
            // Turned there already: as it stands, to the last bit — a 0 to the same side of 0.
            if (upX == _up[0] && upY == _up[1] && upZ == _up[2])
            {
                if ((upX != 0.0 || 1.0 / upX == 1.0 / _up[0]) && (upY != 0.0 || 1.0 / upY == 1.0 / _up[1]))
                {
                    if (upZ != 0.0 || 1.0 / upZ == 1.0 / _up[2])
                    {
                        return;
                    }
                }
            }

            _up[0] = upX;
            _up[1] = upY;
            _up[2] = upZ;
            _asked = double.NaN;
            _askedBefore = double.NaN;
            _under = double.NaN;
            _underBefore = double.NaN;
            double reachX = upX * _size[0];
            double reachY = upY * _size[1];
            double reachZ = upZ * _size[2];
            _rising[0] = (byte)(reachX >= 0.0 ? 1 : 0);
            _rising[1] = (byte)(reachY >= 0.0 ? 1 : 0);
            _rising[2] = (byte)(reachZ >= 0.0 ? 1 : 0);
            _widths[0] = SimMath.Abs(reachX);
            _widths[1] = SimMath.Abs(reachY);
            _widths[2] = SimMath.Abs(reachZ);
            _bottom =
                (upX * _low[0])
                + (upY * _low[1])
                + (upZ * _low[2])
                + SimMath.Min(reachX, 0.0)
                + SimMath.Min(reachY, 0.0)
                + SimMath.Min(reachZ, 0.0);
            double[] widths = _widths;
            _top = _bottom + widths[0] + widths[1] + widths[2];

            // The axes widest first, in a fixed order where two are as wide.
            int a = 0;
            int b = 1;
            int c = 2;
            if (widths[b] > widths[a])
            {
                a = 1;
                b = 0;
            }

            if (widths[c] > widths[b])
            {
                int swap = b;
                b = c;
                c = swap;
                if (widths[b] > widths[a])
                {
                    swap = a;
                    a = b;
                    b = swap;
                }
            }

            _order[0] = a;
            _order[1] = b;
            _order[2] = c;
            _a = widths[a];
            _b = widths[b];
            _c = widths[c];
            if (_b * _c * _c >= NarrowThree * _a * _a * _a)
            {
                _counted = 3;
                _shift = 0.0;
            }
            else if (_b * _b >= NarrowTwo * _a * _a)
            {
                _counted = 2;
                _shift = _c * 0.5;
            }
            else
            {
                _counted = 1;
                _shift = (_b + _c) * 0.5;
            }
        }

        /// <summary>The height of its lowest and of its highest corner.</summary>
        public double Bottom()
        {
            return _bottom;
        }

        public double Top()
        {
            return _top;
        }

        /// <summary>
        /// The water it holds full, in m³, and the surface over its ceiling once full, in m²
        /// per metre of head.
        /// </summary>
        public double Capacity()
        {
            return _capacity;
        }

        public double FullArea()
        {
            return _fullArea;
        }

        /// <summary>The share of its water's shift across her that counts (FloodCell.Sideways).</summary>
        public double Sideways()
        {
            return _sideways;
        }

        /// <summary>
        /// The water under a surface at a height, in m³: over its ceiling, its capacity
        /// and the thin surface's.
        /// </summary>
        public double Volume(double height)
        {
            if (height <= _bottom)
            {
                return 0.0;
            }

            if (height >= _top)
            {
                return _capacity + (_fullArea * (height - _top));
            }

            if (height != _under)
            {
                if (height == _underBefore)
                {
                    _underBefore = _under;
                    _under = height;
                    double was = _volumeBefore;
                    _volumeBefore = _volume;
                    _volume = was;
                }
                else
                {
                    _underBefore = _under;
                    _volumeBefore = _volume;
                    _under = height;
                    _volume = _capacity * Share(height - _bottom - _shift);
                }
            }

            return _volume;
        }

        /// <summary>
        /// The height its surface stands at holding water m³: worked out again only for
        /// other water than the last two asked, or once it has turned.
        /// </summary>
        public double Height(double water)
        {
            if (water != _asked)
            {
                if (water == _askedBefore)
                {
                    _askedBefore = _asked;
                    _asked = water;
                    double was = _answerBefore;
                    _answerBefore = _answer;
                    _answer = was;
                }
                else
                {
                    _askedBefore = _asked;
                    _answerBefore = _answer;
                    _asked = water;
                    _answer = HeightWorked(water);
                }
            }

            return _answer;
        }

        /// <summary>The height its surface stands at holding water m³, worked out.</summary>
        private double HeightWorked(double water)
        {
            if (water <= 0.0)
            {
                return _bottom;
            }

            if (water >= _capacity)
            {
                return _top + ((water - _capacity) / _fullArea);
            }

            double share = water / _capacity;
            if (_counted == 1)
            {
                return _bottom + _shift + (share * _a);
            }

            if (_counted == 2)
            {
                // Two spreads: a square rise over the first b, straight up to a, a square
                // fill to a + b — each solved back with one root.
                double t = 0.0;
                if (share * 2.0 * _a <= _b)
                {
                    t = SimMath.Sqrt(2.0 * _a * _b * share);
                }
                else if (share <= 1.0 - (_b / (2.0 * _a)))
                {
                    t = (share * _a) + (_b * 0.5);
                }
                else
                {
                    t = _a + _b - SimMath.Sqrt(2.0 * _a * _b * (1.0 - share));
                }

                return _bottom + _shift + t;
            }

            double spread = _b + _c;
            if (_a >= spread && share * 2.0 * _a >= spread && (1.0 - share) * 2.0 * _a >= spread)
            {
                // Its surface across every edge up the widest: the share rises straight.
                return _bottom + (share * _a) + (spread * 0.5);
            }

            // Three: Newton on the cubic pieces, kept within its bracket.
            double low = 0.0;
            double high = _top - _bottom;
            double close = Tolerance * high;
            double at = share * high;
            for (int step = 0; step < SolveSteps; step++)
            {
                double off = ShareRising(at) - share;
                if (off < 0.0)
                {
                    low = at;
                }
                else
                {
                    high = at;
                }

                double slope = _slope;
                double next = slope > 0.0 ? at - (off / slope) : double.NaN;
                next = next > low && next < high ? next : (low + high) * 0.5;
                double moved = next - at;
                at = next;
                if ((moved < close && moved > -close) || high - low < close)
                {
                    break;
                }
            }

            return _bottom + at;
        }

        /// <summary>
        /// Where the water under a height has its centre, x, y, z: along a spread that
        /// counts, where its share of the sum's mean lies; across one that does not, its middle
        /// less its width times the rate the share rises at over twelve times the share — how
        /// the water leans across it, to first order. A full box's is its middle. Athwartships,
        /// its way from the box's middle counts at the box's sideways share.
        /// </summary>
        public double[] Centre(double height)
        {
            double[] found = { 0.0, 0.0, 0.0 };
            CentreInto(height, found);
            return found;
        }

        /// <summary>
        /// Centre() written into found, x, y, z: what her motion asks of every cell's water three
        /// times a step (ShipMotion.Loaded), worked in a place of the box's own.
        /// </summary>
        public void CentreInto(double height, double[] found)
        {
            double[] along = _along;
            along[0] = 0.5;
            along[1] = 0.5;
            along[2] = 0.5;
            double t = height - _bottom - _shift;
            if (height > _bottom && height < _top && t > 0.0)
            {
                if (_counted == 3)
                {
                    Spreads(along, t);
                }
                else
                {
                    double share = Share(t);
                    double rate = 0.0;
                    if (_counted == 1)
                    {
                        along[_order[0]] = SimMath.Min(t, _a) / (2.0 * _a);
                        rate = t < _a ? 1.0 / _a : 0.0;
                    }
                    else
                    {
                        Spread(along, t);
                        rate = Rise(t);
                    }

                    for (int narrow = _counted; narrow < 3; narrow++)
                    {
                        double width = narrow == 1 ? _b : _c;
                        along[_order[narrow]] = SimMath.Clamp(0.5 - (width * rate / (12.0 * share)), 0.0, 1.0);
                    }
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                double share = _rising[axis] == 1 ? along[axis] : 1.0 - along[axis];
                if (axis == 2 && _sideways != 1.0)
                {
                    share = 0.5 + ((share - 0.5) * _sideways);
                }

                found[axis] = _low[axis] + (_size[axis] * share);
            }
        }

        /// <summary>The share of the box under t over its lowest corner, less the shift.</summary>
        private double Share(double t)
        {
            if (t <= 0.0)
            {
                return 0.0;
            }

            if (_counted == 1)
            {
                return SimMath.Min(t / _a, 1.0);
            }

            double a = _a;
            double b = _b;
            double past;
            if (_counted == 2)
            {
                double square = t * t;
                past = t - a;
                square -= past > 0.0 ? past * past : 0.0;
                past = t - b;
                square -= past > 0.0 ? past * past : 0.0;
                past = t - a - b;
                square += past > 0.0 ? past * past : 0.0;
                return square / (2.0 * a * b);
            }

            double c = _c;
            double cube = t * t * t;
            past = t - a;
            cube -= past > 0.0 ? past * past * past : 0.0;
            past = t - b;
            cube -= past > 0.0 ? past * past * past : 0.0;
            past = t - c;
            cube -= past > 0.0 ? past * past * past : 0.0;
            past = t - a - b;
            cube += past > 0.0 ? past * past * past : 0.0;
            past = t - a - c;
            cube += past > 0.0 ? past * past * past : 0.0;
            past = t - b - c;
            cube += past > 0.0 ? past * past * past : 0.0;
            past = t - a - b - c;
            cube -= past > 0.0 ? past * past * past : 0.0;
            return cube / (6.0 * a * b * c);
        }

        /// <summary>How fast the share rises with t, two spreads counted.</summary>
        private double Rise(double t)
        {
            double flat = t > 0.0 ? t : 0.0;
            double past = t - _a;
            flat -= past > 0.0 ? past : 0.0;
            past = t - _b;
            flat -= past > 0.0 ? past : 0.0;
            past = t - _a - _b;
            flat += past > 0.0 ? past : 0.0;
            return flat / (_a * _b);
        }

        /// <summary>
        /// How fast the share rises with t, three spreads counted, kept in
        /// _slope, and the share under it (Share): both worked from the same corners, each to
        /// the last bit as its own would be — a term that is not there taken away as 0 is none,
        /// as neither sum is ever -0.
        /// </summary>
        private double ShareRising(double t)
        {
            double a = _a;
            double b = _b;
            double c = _c;
            double square = t > 0.0 ? t * t : 0.0;
            double cube = t * t * t;
            double past = t - a;
            if (past > 0.0)
            {
                square -= past * past;
                cube -= past * past * past;
            }

            past = t - b;
            if (past > 0.0)
            {
                square -= past * past;
                cube -= past * past * past;
            }

            past = t - c;
            if (past > 0.0)
            {
                square -= past * past;
                cube -= past * past * past;
            }

            past = t - a - b;
            if (past > 0.0)
            {
                square += past * past;
                cube += past * past * past;
            }

            past = t - a - c;
            if (past > 0.0)
            {
                square += past * past;
                cube += past * past * past;
            }

            past = t - b - c;
            if (past > 0.0)
            {
                square += past * past;
                cube += past * past * past;
            }

            past = t - a - b - c;
            if (past > 0.0)
            {
                square -= past * past;
                cube -= past * past * past;
            }

            _slope = square / (2.0 * a * b * c);
            return t > 0.0 ? cube / (6.0 * a * b * c) : 0.0;
        }

        /// <summary>
        /// Into along, where the water's centre lies along the two counted spreads under
        /// t: each corner's triangle, added or taken away, by its area and its moment.
        /// </summary>
        private void Spread(double[] along, double t)
        {
            double area = 0.0;
            double momentA = 0.0;
            double momentB = 0.0;
            for (int corner = 0; corner < 4; corner++)
            {
                int onA = corner & 1;
                int onB = corner >> 1;
                double past = t - (onA * _a) - (onB * _b);
                if (past <= 0.0)
                {
                    continue;
                }

                double sign = (onA + onB) % 2 == 0 ? 1.0 : -1.0;
                double square = past * past * 0.5;
                double tip = square * past / 3.0;
                area += sign * square;
                momentA += sign * ((onA * _a * square) + tip);
                momentB += sign * ((onB * _b * square) + tip);
            }

            along[_order[0]] = momentA / (area * _a);
            along[_order[1]] = momentB / (area * _b);
        }

        /// <summary>
        /// Into along, where the water's centre lies along the three spreads under
        /// t: each corner's simplex, added or taken away, by its volume and moment.
        /// </summary>
        private void Spreads(double[] along, double t)
        {
            double volume = 0.0;
            double momentA = 0.0;
            double momentB = 0.0;
            double momentC = 0.0;
            for (int corner = 0; corner < 8; corner++)
            {
                int onA = corner & 1;
                int onB = (corner >> 1) & 1;
                int onC = corner >> 2;
                double past = t - (onA * _a) - (onB * _b) - (onC * _c);
                if (past <= 0.0)
                {
                    continue;
                }

                double sign = (onA + onB + onC) % 2 == 0 ? 1.0 : -1.0;
                double cube = past * past * past / 6.0;
                double tip = cube * past * 0.25;
                volume += sign * cube;
                momentA += sign * ((onA * _a * cube) + tip);
                momentB += sign * ((onB * _b * cube) + tip);
                momentC += sign * ((onC * _c * cube) + tip);
            }

            along[_order[0]] = momentA / (volume * _a);
            along[_order[1]] = momentB / (volume * _b);
            along[_order[2]] = momentC / (volume * _c);
        }

        /// <summary>
        /// The one level at which boxes a and b together hold total m³, breaks their
        /// floors and ceilings: bracketed between the two breaks either side
        /// of it, then found between them by false position, its stale end halved; level, the
        /// volumes rise straight between the breaks and the first guess is the level.
        /// The breaks are sorted where they stand, as the Godot game sorts them.
        /// </summary>
        public static double CommonLevel(TiltedBox a, TiltedBox b, double[] breaks, double total)
        {
            Array.Sort(breaks);
            double below = breaks[0];
            double held = 0.0;
            foreach (double at in breaks)
            {
                double holds = a.Volume(at) + b.Volume(at);
                if (holds >= total)
                {
                    if (holds <= held)
                    {
                        return at;
                    }

                    return Between(a, b, total, below, held, at, holds);
                }

                below = at;
                held = holds;
            }

            return below + ((total - held) / (a.FullArea() + b.FullArea()));
        }

        /// <summary>
        /// The level between low holding lowHeld and high holding highHeld at which
        /// boxes a and b hold total.
        /// </summary>
        private static double Between(
            TiltedBox a,
            TiltedBox b,
            double total,
            double low,
            double lowHeld,
            double high,
            double highHeld)
        {
            double lowOff = lowHeld - total;
            double highOff = highHeld - total;
            double at = low;
            int stale = 0;
            for (int step = 0; step < SolveSteps; step++)
            {
                at = low + ((high - low) * lowOff / (lowOff - highOff));
                double off = a.Volume(at) + b.Volume(at) - total;
                if (SimMath.Abs(off) <= Tolerance * total)
                {
                    return at;
                }

                if (off < 0.0)
                {
                    low = at;
                    lowOff = off;
                    if (stale == -1)
                    {
                        highOff *= 0.5;
                    }

                    stale = -1;
                }
                else
                {
                    high = at;
                    highOff = off;
                    if (stale == 1)
                    {
                        lowOff *= 0.5;
                    }

                    stale = 1;
                }
            }

            return at;
        }
    }
}

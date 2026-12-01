using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot's way over the floor to the portal its route goes through next (D10, #491), or to
    /// its target in its own zone (#497). The walk graph routes as if a zone's floor were open
    /// from portal to portal, and it is not always: a passage holds the solid side of the stair
    /// down into it and, beside it, the hole of the stair on down; a staircase's room walls in its
    /// lift well; a house stands on an open deck, and her gear on her forecastle and poop.
    /// While a body could walk straight at the point its route gives — the next Look metres of
    /// that walk on a floor, or the leg's own stair, clear of all that holds a body back — the
    /// bot walks straight there; else round by the floor: the shortest way to the portal, or the
    /// target, over a grid of Cell squares, each one a body could stand on, never a stair but its
    /// own — through whatever zones the floor runs through, and over squares Finer of Cell
    /// across where none is found over Cell's — then along that way as far as it could walk
    /// straight. To an end further off than Narrow the search settles its Most squares long
    /// before it gets there: the way round is then as much of one as the search found, to the
    /// square it settled nearest that end, kept to the zone the bot stands in — a room nearer
    /// the end is no way to it — and from its end the bot looks again. So it comes out of a
    /// pocket of the floor a walk straight at a far stair runs into, as the Titanic's boat
    /// deck has between her officers' house and the winch beside it; and where that walk would
    /// hold but leave its zone short of its portal — into a room beside her C deck's promenade,
    /// whose route is back out by the door it came in by — it keeps to its zone's floor
    /// instead (Leaves). A bot that makes no headway asks for a way round whatever it found
    /// before (RoundAbout). It looks once a think, the bot's own think period, and walks at what
    /// it found in between. Asked of the Surfaces of the frame it stands in; nothing here rolls
    /// the bot's stream. The Godot game runs the search in its extension where that is loaded,
    /// square for square (#410); this is its GDScript, the only path here.
    /// </summary>
    public sealed class BotFloorWay
    {
        /// <summary>The side of a square of the floor a way round is found over, in metres.</summary>
        public const double Cell = 0.25;

        /// <summary>How far along a walk straight at its point the bot looks before it trusts it, in metres.</summary>
        public const double Look = 2.0;

        /// <summary>How far round the box of the bot and the portal a way round is looked for, in metres.</summary>
        public const double Margin = 6.0;

        /// <summary>The most squares a search for a way round settles before it gives up.</summary>
        public const int Most = 4096;

        /// <summary>
        /// The side of a square, as a part of Cell, a way round none was found for over Cell's
        /// squares is looked for again over, as far round: a doorway the #360 rule's 0.9 m clear
        /// leaves a body's middle a lane narrower than Cell, which no square's middle need fall in.
        /// </summary>
        public const double Finer = 0.5;

        /// <summary>
        /// How near its end a way none was found to over Cell's squares must be for it to look
        /// again over Finer's: a doorway's clear width is what keeps a near end from a body, and a
        /// search over a far one's floor finer still settles too many squares to find it.
        /// </summary>
        public const double Narrow = Margin;

        /// <summary>
        /// How near the way round it found the bot keeps to it: further off, it looks again — and how
        /// far its target may move off the end of a way round to it before that way is for where the
        /// target stood.
        /// </summary>
        public const double Near = 1.0;

        /// <summary>The squares ahead along the way that it tries to walk straight to, furthest first.</summary>
        public static readonly IReadOnlyList<int> Ahead = new[] { 12, 8, 4, 2, 1 };

        /// <summary>
        /// A body's radius by this is what a square holds: a doorway a body's width wide still lets
        /// one through.
        /// </summary>
        public const double Snug = 0.95;

        /// <summary>
        /// A body's radius by this is what a walk straight is looked along by, a step of twice it at
        /// a time: the jamb of a doorway it lines up on (WalkGraph.Toward) stands in no walk's way, a
        /// stair's side or a wall does.
        /// </summary>
        public const double Lean = 0.5;

        /// <summary>
        /// The most ways round it looks for along one leg — or one walk at its target in its own
        /// zone — once off the last it found.
        /// </summary>
        public const int Finds = 4;

        private readonly WalkGraph _walkGraph;
        private readonly Surfaces _surfaces;
        private readonly BrawlRules _rules;

        /// <summary>What a square holds, and what a walk straight is looked along by (Snug, Lean).</summary>
        private readonly double _snug;
        private readonly double _lean;

        /// <summary>Ticks between its looks: the bot's think period.</summary>
        private readonly int _every;

        /// <summary>
        /// Ticks to its next look, and where it walks till then: Vec3.Inf for the point its route
        /// gives.
        /// </summary>
        private int _wait = 0;
        private Vec3 _aim = Vec3.Inf;

        /// <summary>
        /// The way round it found last, its points from where it stood to the portal or the target,
        /// the leg it is for — null for its target in its own zone — and how many more it may look for
        /// along that leg; empty for none. Where that way was looked for to, and whether it stops
        /// short of there: as far toward it as the search got (Find).
        /// </summary>
        private List<Vec3> _way = new List<Vec3>();
        private WalkGraph.Portal? _wayLeg = null;
        private int _finds = Finds;
        private Vec3 _wayTo = Vec3.Inf;
        private bool _short = false;

        /// <summary>
        /// Whether the bot, making no headway, has asked for a way round since its last search
        /// (RoundAbout): it looks for one though a walk straight holds.
        /// </summary>
        private bool _asked = false;

        /// <summary>
        /// Whether a search over Cell's squares found no way round along this leg from further than
        /// Narrow off its end, where it does not look over Finer's: it looks again only once within
        /// Narrow of it (#567).
        /// </summary>
        private bool _beyond = false;

        /// <summary>How many squares its last search settled.</summary>
        private int _settled = 0;

        /// <summary>
        /// What a search keeps per square (Find), kept from search to search and grown to the
        /// most squares one has needed, so a search makes none of it: a square holds what this
        /// search put there only while its mark is the search's own (Fresh), and is read as
        /// unasked, unreached and unsettled till then. The squares still open, likewise.
        /// </summary>
        private int[] _marks = System.Array.Empty<int>();
        private byte[] _stands = System.Array.Empty<byte>();
        private double[] _cost = System.Array.Empty<double>();
        private int[] _came = System.Array.Empty<int>();
        private byte[] _done = System.Array.Empty<byte>();
        private double[] _off = System.Array.Empty<double>();
        private int _search = 0;
        private readonly WalkGraph.OpenSet _open = new WalkGraph.OpenSet();

        public BotFloorWay(WalkGraph walkGraph, BrawlRules rules, int thinkPeriod)
        {
            _walkGraph = walkGraph;
            _surfaces = walkGraph.Surfaces();
            _rules = rules;
            _snug = rules.BodyRadius * Snug;
            _lean = rules.BodyRadius * Lean;
            _every = thinkPeriod;
        }

        /// <summary>How many squares its last search settled.</summary>
        public int Settled()
        {
            return _settled;
        }

        /// <summary>
        /// Where a body at a point on a surface walks to go on along a leg toward to — the walk
        /// graph's point for it (WalkGraph.Toward) — or, with no leg, to to in its own zone, where
        /// its target stands: to itself while a walk straight at it holds, or the bot is off its
        /// feet; else the furthest point along the way round to the leg's entry, or to to, that it
        /// could walk straight to — to once that is the way's end, or with no way round found.
        /// Between its looks, the same. On the leg's own stair, as it reckons, to: the way round
        /// ends at the stair's near end, and it is through it (#550). A railing beside the stair
        /// holds its reckoned body off the stair as it holds its body (BotReckoning.BySteps, #557).
        /// </summary>
        public Vec3 Toward(Vec3 from, int surface, WalkGraph.Portal? leg, Vec3 to)
        {
            if (surface == Core.Surfaces.None)
            {
                return to;
            }

            if (!ReferenceEquals(_wayLeg, leg))
            {
                _way.Clear();
                _wayLeg = leg;
                _finds = Finds;
                _beyond = false;
                _asked = false;
                _wait = 0;
            }
            else if (leg == null && _way.Count != 0 && Flat(_wayTo, to) > Near)
            {
                // Its target has moved on from where the way round to it ends.
                _way.Clear();
                _wait = 0;
            }

            if (leg != null && leg.Ramp != WalkGraph.None && surface == _surfaces.RampSurface(leg.Ramp))
            {
                _wait = 0;
                return to;
            }

            if (_wait > 0)
            {
                _wait -= 1;
                return _aim == Vec3.Inf ? to : _aim;
            }

            _wait = _every - 1;
            _aim = LookFor(from, surface, leg, to);
            return _aim == Vec3.Inf ? to : _aim;
        }

        /// <summary>
        /// The bot makes no headway (BotBrain): at its next look it looks for a way round afresh,
        /// whatever it found or did not find before along this leg, and though a walk straight
        /// holds as far as it looks.
        /// </summary>
        public void RoundAbout()
        {
            _asked = true;
            _beyond = false;
            _finds = SimMath.Max(_finds, 1);
            _way.Clear();
            _wait = 0;
        }

        /// <summary>
        /// Whether a body at a point is on the way round it holds for a leg, within Near
        /// of a point of it: through whatever zones that way takes it, it is still on its leg.
        /// </summary>
        public bool Holds(WalkGraph.Portal? leg, Vec3 from)
        {
            return leg != null && ReferenceEquals(leg, _wayLeg) && Nearest(from) != -1;
        }

        /// <summary>
        /// One look (Toward): Vec3.Inf to walk at to, else the point of the way round to
        /// walk to. At the end of a way that stops short of where it was looked for to, it looks
        /// again from there, as often as along a fresh leg: it has come on. A walk straight that
        /// holds is taken — but to an end further off than Narrow where it leaves the bot's zone
        /// for another than its leg leads into (Leaves), or the bot has asked (RoundAbout). None
        /// found, it looks for none again along the leg — unless it looked from where no
        /// body could stand, where its reckoning, carried on by a walk that a blocker stopped, puts
        /// it: none from there says nothing of the leg, and it looks again next think; or from
        /// further than Narrow off its end, where it looks again once within Narrow (#567).
        /// </summary>
        private Vec3 LookFor(Vec3 from, int surface, WalkGraph.Portal? leg, Vec3 to)
        {
            List<int> keep = new List<int> { surface };
            if (leg != null && leg.Ramp != WalkGraph.None)
            {
                keep.Add(_surfaces.RampSurface(leg.Ramp));
            }

            Vec3 heads = Heads(from, leg, to);
            int near = Nearest(from);
            if (near != -1 && _short && Flat(from, _way[_way.Count - 1]) <= Near)
            {
                near = -1;
                _finds = Finds;
            }

            if (near == -1)
            {
                _way.Clear();
                if (!Seek(from, surface, leg, to, heads, keep))
                {
                    return Vec3.Inf;
                }

                near = 0;
            }

            int last = _way.Count - 1;
            foreach (int ahead in Ahead)
            {
                int at = SimMath.Min(near + ahead, last);
                if (Walks(from, _way[at], keep, double.PositiveInfinity))
                {
                    if (at == last && !_short && HoldsStraight(from, to, heads, keep))
                    {
                        return Vec3.Inf;
                    }

                    return _way[at];
                }
            }

            return _way[SimMath.Min(near + 1, last)];
        }

        /// <summary>
        /// Looks for a way round for LookFor, which holds none the bot is on, and keeps it (_way):
        /// whether it found one.
        /// </summary>
        private bool Seek(Vec3 from, int surface, WalkGraph.Portal? leg, Vec3 to, Vec3 heads, List<int> keep)
        {
            if (_finds == 0)
            {
                return false;
            }

            Vec3 end = leg == null ? to : leg.Entry;
            bool narrow = Flat(from, end) <= Narrow;
            if (HoldsStraight(from, to, heads, keep))
            {
                if (narrow || !(_asked || Leaves(from, surface, leg, heads)))
                {
                    return false;
                }
            }

            if (_beyond && !narrow)
            {
                return false;
            }

            _asked = false;
            _way = TowardEnd(from, surface, end, keep, false, narrow);
            if (_way.Count == 0)
            {
                // Over Finer's squares: a doorway's lane on the way to a far end too, as the
                // 0.94 m doorways in the after wall of the Titanic's C deck promenade.
                _way = TowardEnd(from, surface, end, keep, true, narrow);
            }

            _wayTo = end;
            _short = _way.Count != 0 && _way[_way.Count - 1] != end;
            bool ends = _way.Count == 0 && Stands(from, surface, keep, _snug);
            if (ends && !narrow)
            {
                // A doorway's lane may fall between Cell's squares: none found over them says
                // nothing of the leg till Finer's are looked over too, within Narrow.
                _beyond = true;
            }
            else
            {
                _finds = ends ? 0 : _finds - 1;
            }

            return _way.Count != 0;
        }

        /// <summary>
        /// Whether a walk straight from a point at to holds, as far as Look (Walks), and
        /// walked on to heads (Heads), as far as Look, never steps onto a stair not of
        /// keep (Strays): off a stair's foot or head a walk is taken up or down it, into a
        /// zone whose route is back the way it came.
        /// </summary>
        private bool HoldsStraight(Vec3 from, Vec3 to, Vec3 heads, List<int> keep)
        {
            if (!Walks(from, to, keep, Look))
            {
                return false;
            }

            return heads == to || !Strays(from, heads, keep, Look);
        }

        /// <summary>
        /// The way round from a point on a surface to an end (Find, fine):
        /// the whole of it to an end within Narrow (narrow); to one further off, as much of
        /// it as the search found and the bot's zone holds (InItsZone).
        /// </summary>
        private List<Vec3> TowardEnd(Vec3 from, int surface, Vec3 end, List<int> keep, bool fine, bool narrow)
        {
            List<Vec3> way = Find(from, end, keep, fine, narrow ? 0.0 : Look);
            if (way.Count != 0 && way[way.Count - 1] != end)
            {
                way = InItsZone(way, from, surface, end);
            }

            return way;
        }

        /// <summary>
        /// Whether a walk straight from a point on a surface at heads, as far as
        /// Look and its feet carried as Strays carries them, steps out of the zone it starts in
        /// into another than the leg leads into: on from there its route is another, and back
        /// the way it came where that zone's way on is through the one it left.
        /// </summary>
        private bool Leaves(Vec3 from, int surface, WalkGraph.Portal? leg, Vec3 heads)
        {
            int zone = _walkGraph.ZoneAt(from, surface);
            if (zone == WalkGraph.None)
            {
                return false;
            }

            Vec2 flat = new Vec2(heads.X - from.X, heads.Z - from.Z);
            double length = SimMath.Min(flat.Length(), Look);
            int steps = SimMath.CeilToInt(length / (_lean * 2.0));
            double feet = from.Y;
            for (int index = 1; index < steps + 1; index++)
            {
                Vec2 at = new Vec2(from.X, from.Z) + (flat.Normalized() * (length * index / steps));
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int on = _surfaces.Under(point, _rules.StepHeight);
                if (on == Core.Surfaces.None)
                {
                    return false;
                }

                feet = _surfaces.HeightAt(on, point);
                int into = _walkGraph.ZoneAt(new Vec3(at.X, feet, at.Y), on);
                if (into != zone && into != WalkGraph.None && (leg == null || into != leg.ToZone))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// As much of a way, one that stops short of its end (Find), as lies in the zone
        /// a body at a point on a surface stands in: none of it once that leaves it less
        /// than Look nearer the end than it stands.
        /// </summary>
        private List<Vec3> InItsZone(List<Vec3> way, Vec3 from, int surface, Vec3 end)
        {
            int zone = _walkGraph.ZoneAt(from, surface);
            List<Vec3> kept = new List<Vec3>();
            foreach (Vec3 point in way)
            {
                int on = _surfaces.Under(point, _rules.StepHeight);
                if (_walkGraph.ZoneAt(point, on) != zone)
                {
                    break;
                }

                kept.Add(point);
            }

            if (kept.Count == 0 || Flat(kept[kept.Count - 1], end) > Flat(from, end) - Look)
            {
                kept.Clear();
            }

            return kept;
        }

        /// <summary>
        /// Where a body at a point walking at to, the point the walk graph gives it for
        /// a leg (WalkGraph.Toward), heads: in front of the leg's way through, that point stays
        /// a body's width on along the body's own line, which it walks on to where that line crosses
        /// the way through (WalkGraph.Line); else to itself, and to once it lies
        /// further.
        /// </summary>
        private Vec3 Heads(Vec3 from, WalkGraph.Portal? leg, Vec3 to)
        {
            if (leg == null)
            {
                return to;
            }

            Vec2 offset = new Vec2(from.X - leg.Entry.X, from.Z - leg.Entry.Z);
            if (offset.Dot(leg.Along) >= 0.0)
            {
                return to;
            }

            double room = SimMath.Max(leg.HalfWidth - (_rules.BodyRadius * 2.0), 0.0);
            Vec2 across = leg.Along.Orthogonal();
            Vec2 side = across * SimMath.Clamp(offset.Dot(across), -room, room);
            Vec3 crossing = leg.Entry + new Vec3(side.X, 0.0, side.Y);
            return Flat(from, crossing) > Flat(from, to) ? crossing : to;
        }

        /// <summary>
        /// The index of the point of the way round held that lies nearest a point, within
        /// Near of it; -1 when none does, or none is held.
        /// </summary>
        private int Nearest(Vec3 from)
        {
            int best = -1;
            double bestDistance = Near;
            for (int index = 0; index < _way.Count; index++)
            {
                double distance = new Vec2(_way[index].X - from.X, _way[index].Z - from.Z).Length();
                if (distance <= bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether a body could walk straight from a point at to, as far as
        /// reach metres of it: its feet carried along it a step at a time — up and down a
        /// stair on keep — every one where a body Lean of its radius round could stand
        /// (Stands).
        /// </summary>
        private bool Walks(Vec3 from, Vec3 to, List<int> keep, double reach)
        {
            Vec2 flat = new Vec2(to.X - from.X, to.Z - from.Z);
            double length = SimMath.Min(flat.Length(), reach);
            double stride = _lean * 2.0;
            if (length < stride)
            {
                return true;
            }

            Vec2 way = flat.Normalized();
            int steps = SimMath.CeilToInt(length / stride);
            double feet = from.Y;
            for (int index = 1; index < steps + 1; index++)
            {
                Vec2 at = new Vec2(from.X, from.Z) + (way * (length * index / steps));
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int surface = _surfaces.Under(point, _rules.StepHeight);
                if (!Stands(point, surface, keep, _lean))
                {
                    return false;
                }

                feet = _surfaces.HeightAt(surface, point);
            }

            return true;
        }

        /// <summary>
        /// Whether a walk straight from a point at to, as far as reach metres of
        /// it, its feet carried along it a step at a time as Walks carries them, steps onto a stair
        /// not of keep before it leaves every surface.
        /// </summary>
        private bool Strays(Vec3 from, Vec3 to, List<int> keep, double reach)
        {
            Vec2 flat = new Vec2(to.X - from.X, to.Z - from.Z);
            double length = SimMath.Min(flat.Length(), reach);
            int steps = SimMath.CeilToInt(length / (_lean * 2.0));
            double feet = from.Y;
            for (int index = 1; index < steps + 1; index++)
            {
                Vec2 at = new Vec2(from.X, from.Z) + (flat.Normalized() * (length * index / steps));
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int surface = _surfaces.Under(point, _rules.StepHeight);
                if (surface == Core.Surfaces.None)
                {
                    return false;
                }

                if (_surfaces.IsRamp(surface) && !keep.Contains(surface))
                {
                    return true;
                }

                feet = _surfaces.HeightAt(surface, point);
            }

            return false;
        }

        /// <summary>
        /// Whether a body radius round could stand with its feet at a point on
        /// a surface: a floor, not a stair but one of keep, and nothing there holding
        /// it back, as the sim holds a body on its feet — no blocker, stair side or deck edge too
        /// high to step onto, crate or railing.
        /// </summary>
        private bool Stands(Vec3 point, int surface, List<int> keep, double radius)
        {
            if (surface == Core.Surfaces.None || (_surfaces.IsRamp(surface) && !keep.Contains(surface)))
            {
                return false;
            }

            Vec3 feet = new Vec3(point.X, _surfaces.HeightAt(surface, point), point.Z);
            if (_surfaces.AnyObstacle(
                feet, radius, _rules.BodyHeight, _rules.StepHeight, Core.Surfaces.None, _rules.CrawlHeight))
            {
                return false;
            }

            return !_surfaces.AnyRail(feet, radius, surface, _rules.StepHeight, _rules.RailingHeight);
        }

        /// <summary>
        /// The shortest way round by the floor from a point to an end — a leg's entry, or
        /// the bot's target — over the squares of a grid round the two, Margin past their box, that a
        /// body could stand on with its feet at the point's height (Stands, keep), eight
        /// ways — never across a corner — as points from the middle of its first square on to
        /// the end; empty when the search settles Most squares, or all it can reach, before it
        /// comes within a square and a half of the end — and with no shortBy, at once when no
        /// square that near stands (Ends): the search could only settle all it can reach. Fine, over squares Finer of
        /// Cell across, as many more of them as cover as much floor. With shortBy over 0, a
        /// search that ends so gives the way to the square it settled nearest the end — the
        /// first such — when that is at least shortBy metres nearer it than the point:
        /// that way ends at the square's middle, not at the end.
        /// Of two ways as long the one whose cost comes out a hair less is taken, and where the
        /// way then turns says what a bot walks at: the grid, the squares' middles and every
        /// distance summed are worked as Godot's 32-bit vectors work them (Held, Apart, Diagonal),
        /// or the ways are as long and not the same squares (BotFloorWayGoldenTests).
        /// </summary>
        public List<Vec3> Find(Vec3 from, Vec3 end, List<int> keep, bool fine = false, double shortBy = 0.0)
        {
            double side = fine ? Cell * Finer : Cell;
            int most = fine ? (int)(Most / (Finer * Finer)) : Most;
            Vec2 start = new Vec2(from.X, from.Z).Held();
            Vec2 goal = new Vec2(end.X, end.Z).Held();
            Rect2 box = new Rect2(start, Vec2.Zero).Expand(goal).Grow(Margin);
            Vec2 origin = ((box.Position / side).Held().Floor() * side).Held();
            int width = SimMath.CeilToInt((box.End.X - origin.X) / side);
            int height = SimMath.CeilToInt((box.End.Y - origin.Y) / side);
            int cells = width * height;
            int first = CellOf(start, origin, width, side);

            // Per square: 0 not yet asked, 1 a body stands there, 2 it does not; the cost to it, the
            // square it was reached from, and whether it is settled (Fresh).
            Begin(cells);
            byte[] stands = _stands;
            double[] cost = _cost;
            int[] came = _came;
            byte[] done = _done;
            Fresh(first);
            stands[first] = 1;
            cost[first] = 0.0;
            if (shortBy <= 0.0 && !Ends(first, origin, width, height, side, goal, from.Y, keep))
            {
                // No square round the end that the search could settle: it would settle every
                // one it can reach and give no way, as long a search as there is.
                _settled = 0;
                return new List<Vec3>();
            }

            WalkGraph.OpenSet open = _open;
            open.Clear();
            open.Push(Apart(start, goal), first);
            int settled = 0;
            int reached = -1;
            int nearest = -1;
            double nearestOff = double.PositiveInfinity;
            while (!open.IsEmpty() && settled < most)
            {
                int cell = open.Pop();
                if (done[cell] == 1)
                {
                    continue;
                }

                done[cell] = 1;
                settled += 1;
                double off = OffOf(cell, origin, width, side, goal);
                if (off <= side * 1.5)
                {
                    reached = cell;
                    break;
                }

                if (off < nearestOff)
                {
                    nearest = cell;
                    nearestOff = off;
                }

                int x = cell % width;
                int z = cell / width;
                for (int dz = -1; dz < 2; dz++)
                {
                    for (int dx = -1; dx < 2; dx++)
                    {
                        int nx = x + dx;
                        int nz = z + dz;
                        if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= width || nz >= height)
                        {
                            continue;
                        }

                        int next = (nz * width) + nx;
                        Fresh(next);
                        if (done[next] == 1 || !Square(next, origin, width, side, from.Y, keep))
                        {
                            continue;
                        }

                        // Never across a corner: both squares it passes between stand too.
                        if (dx != 0
                            && dz != 0
                            && !(Square((z * width) + nx, origin, width, side, from.Y, keep)
                                && Square((nz * width) + x, origin, width, side, from.Y, keep)))
                        {
                            continue;
                        }

                        double through = cost[cell] + (side * (dx != 0 && dz != 0 ? Diagonal : 1.0));
                        if (through < cost[next])
                        {
                            cost[next] = through;
                            came[next] = cell;
                            open.Push(through + OffOf(next, origin, width, side, goal), next);
                        }
                    }
                }
            }

            _settled = settled;
            List<Vec3> way = new List<Vec3>();
            if (reached == -1)
            {
                if (shortBy <= 0.0 || nearest == -1 || nearestOff > Apart(start, goal) - shortBy)
                {
                    return way;
                }

                reached = nearest;
            }
            else
            {
                way.Add(end);
            }

            int back = reached;
            while (back != -1)
            {
                Vec2 middle = Middle(back, origin, width, side);
                way.Add(new Vec3(middle.X, from.Y, middle.Y));
                back = came[back];
            }

            way.Reverse();
            return way;
        }

        /// <summary>
        /// Whether a search from a first square could ever end (Find): the first square is within
        /// a square and a half of the goal, or another there that a body could stand on. A search
        /// settles the first square and only squares a body stands on, and ends at the first it
        /// settles within that reach: with none, it ends only once it has settled every square it
        /// can reach. Those within it are a square or two either side of the goal's, asked as the
        /// search asks them (Square).
        /// </summary>
        private bool Ends(int first, Vec2 origin, int width, int height, double side, Vec2 goal, double feet, List<int> keep)
        {
            double reach = side * 1.5;
            if (OffOf(first, origin, width, side, goal) <= reach)
            {
                return true;
            }

            Vec2 at = ((goal - origin).Held() / side).Held().Floor();
            int x = (int)at.X;
            int z = (int)at.Y;
            for (int row = SimMath.Max(z - Around, 0); row <= SimMath.Min(z + Around, height - 1); row++)
            {
                for (int column = SimMath.Max(x - Around, 0); column <= SimMath.Min(x + Around, width - 1); column++)
                {
                    int cell = (row * width) + column;
                    Fresh(cell);
                    if (OffOf(cell, origin, width, side, goal) <= reach && Square(cell, origin, width, side, feet, keep))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>How many squares either side of the goal's Ends looks over: more than the square and a half it asks of, for the rounding.</summary>
        private const int Around = 3;

        /// <summary>
        /// Whether a body could stand on a square of the grid from an origin,
        /// so many squares wide, each side across, with its feet at a height
        /// (Stands): asked once, then read from stands.
        /// </summary>
        private bool Square(int cell, Vec2 origin, int width, double side, double feet, List<int> keep)
        {
            Fresh(cell);
            byte[] stands = _stands;
            if (stands[cell] == 0)
            {
                Vec2 middle = Middle(cell, origin, width, side);
                Vec3 point = new Vec3(middle.X, feet, middle.Y);
                int surface = _surfaces.Under(point, _rules.StepHeight);
                stands[cell] = (byte)(Stands(point, surface, keep, _snug) ? 1 : 2);
            }

            return stands[cell] == 1;
        }

        /// <summary>
        /// Starts a search over so many squares (Find): room for them all, and a mark of its
        /// own that no square holds yet.
        /// </summary>
        private void Begin(int cells)
        {
            if (_marks.Length < cells)
            {
                _marks = new int[cells];
                _stands = new byte[cells];
                _cost = new double[cells];
                _came = new int[cells];
                _done = new byte[cells];
                _off = new double[cells];
                _search = 0;
            }

            if (_search == int.MaxValue)
            {
                System.Array.Clear(_marks, 0, _marks.Length);
                _search = 0;
            }

            _search += 1;
        }

        /// <summary>
        /// A square as this search first finds it, the first time it is asked of: not yet asked
        /// whether a body stands there, unreached and unsettled.
        /// </summary>
        private void Fresh(int cell)
        {
            if (_marks[cell] != _search)
            {
                _marks[cell] = _search;
                _stands[cell] = 0;
                _cost[cell] = double.PositiveInfinity;
                _came[cell] = -1;
                _done[cell] = 0;
                _off[cell] = double.NaN;
            }
        }

        /// <summary>
        /// How far a square's middle is from the goal (Apart), worked once a search: a square
        /// is weighed as often as a neighbour of it settles.
        /// </summary>
        private double OffOf(int cell, Vec2 origin, int width, double side, Vec2 goal)
        {
            double off = _off[cell];
            if (double.IsNaN(off))
            {
                off = Apart(Middle(cell, origin, width, side), goal);
                _off[cell] = off;
            }

            return off;
        }

        private static double Flat(Vec3 a, Vec3 b)
        {
            return new Vec2(a.X - b.X, a.Z - b.Z).Length();
        }

        private static int CellOf(Vec2 point, Vec2 origin, int width, double side)
        {
            Vec2 at = ((point - origin).Held() / side).Held().Floor();
            return ((int)at.Y * width) + (int)at.X;
        }

        /// <summary>The length of a step to a square corner to corner, in squares, as a 32-bit vector's length gives it.</summary>
        private static readonly double Diagonal = SimMath.RoundToSingle(SimMath.Sqrt(2.0));

        /// <summary>
        /// How far apart two points of the grid are as Godot's 32-bit vectors measure it: each
        /// difference, square, sum and the root rounded to a 32-bit float as it is worked out.
        /// </summary>
        private static double Apart(Vec2 a, Vec2 b)
        {
            double x = SimMath.RoundToSingle(a.X - b.X);
            double y = SimMath.RoundToSingle(a.Y - b.Y);
            double squares = SimMath.RoundToSingle(SimMath.RoundToSingle(x * x) + SimMath.RoundToSingle(y * y));
            return SimMath.RoundToSingle(SimMath.Sqrt(squares));
        }

        private static Vec2 Middle(int cell, Vec2 origin, int width, double side)
        {
            Vec2 at = new Vec2(cell % width, cell / width);
            return (origin + ((at + new Vec2(0.5, 0.5)) * side).Held()).Held();
        }
    }
}

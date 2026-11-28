using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The water moving round her openings (#616, D12): the flow the bake found through each
    /// (ShipPose.Flows, m³ a second, either way) drives a current about it — drawn in on the
    /// side whose water stands higher and thrown out as a jet on the other — that carries a
    /// swimmer, pushes a wader and drifts a prop afloat (Movement, Hazards). One per piece of
    /// her, of that piece's structure, read under that piece's pose (ShipPose.OfPiece); its
    /// points that piece's ship space. Nothing here is match state: every answer is the pose's
    /// and the point's, so a snapshot and the digest hold none of it (D5).
    ///
    /// Through an opening passing Q the water goes at u0 = Q / A_wet, A_wet its flow area —
    /// as far as it is open — times the share of it under the water upstream (the whole of a
    /// hole in a floor), never faster than √(2 g Δh) across it. Upstream, at a body r from
    /// its nearest point with the water h deep there, it is drawn in: through a wall at
    /// Q / (π r h), a half-plane's sink spread over the depth; into a hole in a floor at
    /// Q / (2 π r h), from every side; from the open sea into her at Q / (2 π r²), a
    /// hemisphere's sink — each at most u0. Downstream a wall opening b wide throws a jet
    /// along its normal: u0 · min(1, √(5 b / d)) at d out on its axis, nothing outside a
    /// half-width of b / 2 + 0.1 d; a hole in a floor throws none sideways. The sky over her
    /// decks is her outside as the sea is (SinkOpenings): a deckhouse's door or window under
    /// the sea in the plunge draws the sea in as a gash does. An opening that seeps rather
    /// than pours (Leak, FloorGaps, Vent) and one passing less than current_least_flow move
    /// nothing. Every opening within current_reach adds in
    /// passage order (D4), the sum at most the fastest u0 among them; under current_least it
    /// is none.
    ///
    /// Her openings are kept on a grid (SpatialIndex) by how far their currents reach, built
    /// once: a point asks only those whose reach it is in, and an opening's u0 is found once
    /// a pose, the first time a point near it asks.
    ///
    /// Water falling through a hole in a floor — a stairwell's, a hatch's — from the side over
    /// it lands on the deck below: Pours() names each one pouring so (Falls, #631).
    /// </summary>
    public sealed class Currents
    {
        /// <summary>The kinds of opening that seep rather than pour: they move no water a body feels.</summary>
        public static readonly IReadOnlyList<ShipOpening.OpeningKind> Seeps = new[]
        {
            ShipOpening.OpeningKind.Leak, ShipOpening.OpeningKind.FloorGaps, ShipOpening.OpeningKind.Vent,
        };

        /// <summary>The kinds of opening in a floor whose water falls onto the deck below (Pours).</summary>
        public static readonly IReadOnlyList<ShipOpening.OpeningKind> FallsThrough = new[]
        {
            ShipOpening.OpeningKind.Stairwell, ShipOpening.OpeningKind.Hatch,
        };

        /// <summary>
        /// How far over a point its cell is looked for: a wader's feet stand on its floor's top,
        /// which belongs to the space over it already, and a crate's underside likewise.
        /// </summary>
        public const double Lift = 0.05;

        /// <summary>
        /// The shallowest water a sink's speed is spread over, in metres: a film over a floor
        /// would draw at any speed, which u0 caps anyway.
        /// </summary>
        public const double Shallowest = 0.05;

        /// <summary>A body nearer an opening than this, in metres, is at it: no way to it but through it.</summary>
        public const double AtIt = 0.01;

        /// <summary>The side of the grid's squares, in current_reach: an opening's reach covers a few.</summary>
        public const double GridShare = 0.5;

        private readonly BrawlRules? _rules;
        private readonly double _gravity;

        /// <summary>
        /// The openings that may pour, each once by name; per one its two sides — a cell of the
        /// structure, or -1 for the sea — and the way along its axis from its first side to its
        /// second, +1 or -1.
        /// </summary>
        private readonly List<ShipOpening> _openings = new List<ShipOpening>();
        private readonly List<int> _sides = new List<int>();
        private readonly List<double> _onward = new List<double>();

        /// <summary>
        /// Per opening, for a hole in a floor water may fall through (FallsThrough): where across
        /// her plane its pour may land — the cell under it, x/z — and the farthest it may fall
        /// there, that cell's diagonal; an empty rectangle and 0 for any other.
        /// </summary>
        private readonly List<Rect2> _landing = new List<Rect2>();
        private readonly List<double> _drop = new List<double>();

        /// <summary>
        /// The passages' names the openings were last matched against (ShipPose.Passages), and,
        /// in passage order, those of the openings that are among them, by index, with their
        /// passages; and the grid of their reaches, numbered in that order, with each one's reach.
        /// </summary>
        private List<string> _names = new List<string>();
        private readonly List<int> _used = new List<int>();
        private readonly List<int> _passage = new List<int>();
        private SpatialIndex? _index;
        private List<Rect2> _reaches = new List<Rect2>();

        /// <summary>
        /// Per used opening, under the pose last asked about: the speed through it — u0; NaN until
        /// first asked, 0 for none — and its upstream side, 0 or 1.
        /// </summary>
        private ShipPose? _pose;
        private double[] _speed = Array.Empty<double>();
        private byte[] _upstream = Array.Empty<byte>();

        /// <summary>
        /// The used openings in a floor water may fall through (FallsThrough), and those pouring
        /// under the pose last asked about (Pours), and that pose.
        /// </summary>
        private readonly List<int> _holes = new List<int>();
        private List<Pour> _pours = new List<Pour>();
        private ShipPose? _poured;

        /// <summary>
        /// Water falling through a hole in a floor onto the deck below (Pours): the hole, the m³ a
        /// second through it, how fast it goes through — u0 — and the side under it, a cell or -1
        /// for the sea.
        /// </summary>
        public sealed class Pour
        {
            public ShipOpening Opening = null!;
            public double Flow;
            public double Speed;
            public int Lower;
        }

        /// <summary>
        /// One of its openings among a pose's passages (Joined): the opening, its passage's
        /// place among them, its first side and its second — a cell, or -1 for the sea.
        /// </summary>
        public sealed class Joining
        {
            public readonly ShipOpening Opening;
            public readonly int Passage;
            public readonly int First;
            public readonly int Second;

            public Joining(ShipOpening opening, int passage, int first, int second)
            {
                Opening = opening;
                Passage = passage;
                First = first;
                Second = second;
            }
        }

        /// <summary>
        /// The currents of a structure's openings and more — a hit's, the panels of its walls —
        /// each of them that joins two of its cells or one and the sea, under the rules, water
        /// falling at a gravity (SeaPhysics).
        /// </summary>
        public Currents(BrawlRules? rules, ShipStructure structure, List<ShipOpening>? more = null, double gravity = 9.81)
        {
            _rules = rules;
            _gravity = gravity;
            HashSet<string> named = new HashSet<string>();
            List<ShipOpening> all = new List<ShipOpening>(structure.Openings);
            if (more != null)
            {
                all.AddRange(more);
            }

            foreach (ShipOpening opening in all)
            {
                if (named.Contains(opening.Name) || Contains(Seeps, opening.Kind) || opening.Joins.Count != 2)
                {
                    continue;
                }

                if (opening.Facing() == -1)
                {
                    continue;
                }

                int first = SideOf(structure, opening.Joins[0]);
                int second = SideOf(structure, opening.Joins[1]);
                if (first == -2 || second == -2 || first == second)
                {
                    continue;
                }

                named.Add(opening.Name);
                _openings.Add(opening);
                _sides.Add(first);
                _sides.Add(second);
                int axis = opening.Facing();
                double onward;
                if (second != -1)
                {
                    onward = SimMath.Sign(Middle(structure, second, axis) - opening.Centre[axis]);
                }
                else
                {
                    onward = -SimMath.Sign(Middle(structure, first, axis) - opening.Centre[axis]);
                }

                _onward.Add(onward != 0.0 ? onward : 1.0);
                int lower = onward < 0.0 ? second : first;
                if (axis == 1 && Contains(FallsThrough, opening.Kind) && lower != -1)
                {
                    FloodCell box = structure.Cells[lower];
                    _landing.Add(new Rect2(box.Low.X, box.Low.Z, box.High.X - box.Low.X, box.High.Z - box.Low.Z));
                    _drop.Add((box.High - box.Low).Length());
                }
                else
                {
                    _landing.Add(new Rect2(0.0, 0.0, 0.0, 0.0));
                    _drop.Add(0.0);
                }
            }
        }

        /// <summary>
        /// The currents of a piece of a config's match, under a schedule: null without a
        /// structure — no cells, no openings, nothing moves.
        /// </summary>
        public static Currents? OfPiece(MatchConfig config, SinkSchedule schedule, int piece)
        {
            ShipStructure? structure = piece == 0 ? config.Ship.Structure : schedule.StructureOf(piece);
            if (structure == null)
            {
                return null;
            }

            List<ShipOpening> more = new List<ShipOpening>();
            if (schedule.Damage() != null)
            {
                more.AddRange(schedule.Damage()!.Openings);
            }

            more.AddRange(schedule.Failing());
            return new Currents(config.Rules, structure, more, config.Sea().Gravity);
        }

        /// <summary>
        /// Its openings among a pose's passages (ShipPose.Passages), in passage order: per one,
        /// the opening, its passage's place among them, its first side, its second — a cell, or
        /// -1 for the sea — as the currents match them (WaterFronts).
        /// </summary>
        public List<Joining> Joined(List<string> passages)
        {
            Dictionary<string, int> at = new Dictionary<string, int>();
            for (int index = 0; index < _openings.Count; index++)
            {
                at[_openings[index].Name] = index;
            }

            List<Joining> found = new List<Joining>();
            for (int passage = 0; passage < passages.Count; passage++)
            {
                if (at.TryGetValue(passages[passage], out int index))
                {
                    found.Add(new Joining(_openings[index], passage, _sides[index * 2], _sides[(index * 2) + 1]));
                }
            }

            return found;
        }

        /// <summary>
        /// A cell of a structure by its name, -1 for her outside — the sea or the sky over her
        /// decks, whose water is the sea's — -2 for a cell it has not.
        /// </summary>
        private static int SideOf(ShipStructure structure, string place)
        {
            if (place == ShipOpening.Sea || place == ShipOpening.Sky)
            {
                return -1;
            }

            int cell = structure.CellNamed(place);
            return cell != -1 ? cell : -2;
        }

        /// <summary>The middle of a structure's cell along an axis.</summary>
        private static double Middle(ShipStructure structure, int cell, int axis)
        {
            FloodCell box = structure.Cells[cell];
            return (box.Low[axis] + box.High[axis]) * 0.5;
        }

        /// <summary>
        /// The current, x/z in ship space, at a point — a body's feet or a crate's underside,
        /// in the water — under a pose, this piece's.
        /// </summary>
        public Vec2 At(ShipPose pose, Vec3 point)
        {
            if (pose.Flows.Length == 0 || _openings.Count == 0 || pose.Levels.Length == 0)
            {
                return Vec2.Zero;
            }

            ReadyFor(pose);
            if (_used.Count == 0)
            {
                return Vec2.Zero;
            }

            List<int> found = _index!.Near(new Rect2(new Vec2(point.X, point.Z), Vec2.Zero));
            if (found.Count == 0)
            {
                return Vec2.Zero;
            }

            int cell = pose.CellAt(point + (Vec3.Up * Lift));
            double depth = -1.0;
            Vec2 sum = Vec2.Zero;
            double fastest = 0.0;
            foreach (int used in found)
            {
                int index = _used[used];

                // Only an opening with the point's cell on one side of it moves it (below): asked
                // first, the rest are passed over before any of their sums.
                if (cell != _sides[index * 2] && cell != _sides[(index * 2) + 1])
                {
                    continue;
                }

                double through = Through(pose, used);
                if (through <= 0.0)
                {
                    continue;
                }

                ShipOpening opening = _openings[index];
                Vec3 half = opening.Size * 0.5;
                Vec3 near = opening.Centre + (point - opening.Centre).Clamp(-half, half);
                Vec2 toward = new Vec2(near.X - point.X, near.Z - point.Z);
                double away = toward.Length();
                if (away > _rules!.CurrentReach)
                {
                    continue;
                }

                int up = _upstream[used];
                int axis = opening.Facing();

                // The way the water goes through it, and how far past it downstream the point is.
                double onward = up == 0 ? _onward[index] : -_onward[index];
                double past = (point[axis] - opening.Centre[axis]) * onward;
                Vec2 moved = Vec2.Zero;
                if (cell == _sides[(index * 2) + up] && (axis == 1 || past < 0.0))
                {
                    if (depth < 0.0 && cell != -1)
                    {
                        depth = SimMath.Max(pose.WaterHeight(point) - pose.Cells!.FloorOf(cell), Shallowest);
                    }

                    moved = Drawn(used, cell, point, near, toward, away, depth);
                }
                else if (cell == _sides[(index * 2) + 1 - up] && axis != 1 && past > 0.0)
                {
                    moved = Jet(opening, axis, onward, through, past, point);
                }

                if (moved != Vec2.Zero)
                {
                    sum += moved;
                    fastest = SimMath.Max(fastest, through);
                }
            }

            sum = sum.LimitLength(fastest);
            return sum.Length() >= _rules!.CurrentLeast ? sum : Vec2.Zero;
        }

        /// <summary>
        /// The fastest the water anywhere in an area — across her plane, this piece's ship
        /// space — can carry a body under a pose, this piece's (ContactWatch): x the fastest u0
        /// of an opening whose current reaches into it, the most any sum of currents there goes
        /// (At); y the fastest a hole's pour landing in it can hit the deck — u0 and a fall of
        /// its lower cell's diagonal — which throws a body under it at current_wade_share of
        /// that (Falls, Movement). Bounds, not answers: the sim never asks it.
        /// </summary>
        public Vec2 FastestIn(ShipPose pose, Rect2 area)
        {
            if (pose.Flows.Length == 0 || _openings.Count == 0 || pose.Levels.Length == 0)
            {
                return Vec2.Zero;
            }

            ReadyFor(pose);
            double mostX = 0.0;
            double mostY = 0.0;
            if (_used.Count == 0)
            {
                return Vec2.Zero;
            }

            foreach (int used in _index!.Near(area))
            {
                if (!_reaches[used].Intersects(area, true))
                {
                    continue;
                }

                double through = Through(pose, used);
                if (through <= 0.0)
                {
                    continue;
                }

                mostX = SimMath.Max(mostX, through);
                double drop = _drop[_used[used]];
                if (drop > 0.0)
                {
                    mostY = SimMath.Max(mostY, SimMath.Sqrt((through * through) + (2.0 * _gravity * drop)));
                }
            }

            return new Vec2(mostX, mostY);
        }

        /// <summary>
        /// The holes in a floor water falls through under a pose, this piece's: each of
        /// FallsThrough passing at least current_least_flow, the water over it standing higher
        /// than under it.
        /// </summary>
        public List<Pour> Pours(ShipPose pose)
        {
            if (ReferenceEquals(pose, _poured))
            {
                return _pours;
            }

            _poured = pose;
            _pours = new List<Pour>();
            if (pose.Flows.Length == 0 || _openings.Count == 0 || pose.Levels.Length == 0)
            {
                return _pours;
            }

            ReadyFor(pose);
            foreach (int used in _holes)
            {
                double through = Through(pose, used);
                int index = _used[used];
                int upper = _onward[index] > 0.0 ? 1 : 0;
                if (through <= 0.0 || _upstream[used] != upper)
                {
                    continue;
                }

                Pour pour = new Pour();
                pour.Opening = _openings[index];
                pour.Flow = pose.Flows[_passage[used]];
                pour.Speed = through;
                pour.Lower = _sides[(index * 2) + 1 - upper];
                _pours.Add(pour);
            }

            return _pours;
        }

        /// <summary>
        /// The pull toward a used opening of a body at a point on its upstream side — a cell, or
        /// the sea — so far across from its nearest point that way, in water so deep there.
        /// </summary>
        private Vec2 Drawn(int used, int side, Vec3 point, Vec3 near, Vec2 toward, double away, double depth)
        {
            if (away <= AtIt)
            {
                return Vec2.Zero;
            }

            double through = _speed[used];
            double flow = _pose!.Flows[_passage[used]];
            double speed;
            if (side == -1)
            {
                double r = point.DistanceTo(near);
                speed = flow / (SimMath.Tau * r * r);
            }
            else
            {
                double spread = _openings[_used[used]].Facing() == 1 ? SimMath.Tau : SimMath.Pi;
                speed = flow / (spread * away * depth);
            }

            return toward / away * SimMath.Min(speed, through);
        }

        /// <summary>
        /// The jet out of a wall opening, flat across an axis, going onward along it so fast,
        /// at a body so many metres out of it at a point: none outside its spread or past
        /// current_reach.
        /// </summary>
        private Vec2 Jet(ShipOpening opening, int axis, double onward, double through, double @out, Vec3 point)
        {
            if (@out > _rules!.CurrentReach)
            {
                return Vec2.Zero;
            }

            int along = axis == 0 ? 2 : 0;
            double wide = opening.Size[along];
            if (SimMath.Abs(point[along] - opening.Centre[along]) > (wide * 0.5) + (0.1 * @out))
            {
                return Vec2.Zero;
            }

            double speed = through * SimMath.Min(1.0, SimMath.Sqrt(5.0 * wide / @out));
            Vec2 normal = axis == 0 ? new Vec2(onward, 0.0) : new Vec2(0.0, onward);
            return normal * speed;
        }

        /// <summary>
        /// The speed water goes through a used opening under a pose — u0 — found once a pose,
        /// with its upstream side: 0 where it passes none a body feels.
        /// </summary>
        private double Through(ShipPose pose, int used)
        {
            if (!double.IsNaN(_speed[used]))
            {
                return _speed[used];
            }

            _speed[used] = 0.0;
            double flow = pose.Flows[_passage[used]];
            if (flow < _rules!.CurrentLeastFlow)
            {
                return 0.0;
            }

            int index = _used[used];
            ShipOpening opening = _openings[index];
            double first = Level(pose, _sides[index * 2]);
            double second = Level(pose, _sides[(index * 2) + 1]);
            _upstream[used] = (byte)(first >= second ? 0 : 1);
            double high = SimMath.Max(first, second);
            Vec3 bottom = opening.Centre - (Vec3.Up * opening.Size.Y * 0.5);
            double share = 1.0;
            if (opening.Facing() != 1)
            {
                double top = pose.HeightOf(high, opening.Centre);
                share = SimMath.Clamp((top - bottom.Y) / opening.Size.Y, 0.0, 1.0);
            }

            double open = 1.0 - (pose.DoorsShut.TryGetValue(opening.Name, out double shut) ? shut : 0.0);
            double area = opening.FlowArea();
            int failed = pose.Opened.TryGetValue(opening.Name, out int state) ? state : 0;
            if (failed == 2)
            {
                open = 1.0;
            }
            else if (failed == 1 && opening.LeakArea > 0.0)
            {
                area = opening.LeakArea;
                open = 1.0;
            }

            double wet = area * share * open;
            double head = high - SimMath.Max(SimMath.Min(first, second), pose.WorldHeight(bottom));
            if (wet <= 0.0 || head <= 0.0)
            {
                return 0.0;
            }

            _speed[used] = SimMath.Min(flow / wet, SimMath.Sqrt(2.0 * _gravity * head));
            return _speed[used];
        }

        /// <summary>
        /// The world height the water of a side stands at under a pose: its cell's, or the
        /// sea's 0.
        /// </summary>
        private static double Level(ShipPose pose, int side)
        {
            return side == -1 ? 0.0 : pose.Levels[side];
        }

        /// <summary>
        /// Matches the openings to a pose's passages the first time they are asked of
        /// (ShipPose.Passages: the bake's, the one list every pose of a match shares), and
        /// forgets the speeds of the pose before.
        /// </summary>
        private void ReadyFor(ShipPose pose)
        {
            if (!ReferenceEquals(pose.Passages, _names))
            {
                Match(pose.Passages);
                _pose = null;
            }

            if (ReferenceEquals(pose, _pose))
            {
                return;
            }

            _pose = pose;
            for (int used = 0; used < _speed.Length; used++)
            {
                _speed[used] = double.NaN;
            }
        }

        /// <summary>
        /// The openings among the passages, in their order, and the grid of how far each one's
        /// current reaches: its rectangle across her plane, current_reach round it.
        /// </summary>
        private void Match(List<string> passages)
        {
            _names = passages;
            _used.Clear();
            _passage.Clear();
            _holes.Clear();
            Dictionary<string, int> at = new Dictionary<string, int>();
            for (int index = 0; index < _openings.Count; index++)
            {
                at[_openings[index].Name] = index;
            }

            for (int passage = 0; passage < passages.Count; passage++)
            {
                if (at.TryGetValue(passages[passage], out int index))
                {
                    if (_openings[index].Facing() == 1 && Contains(FallsThrough, _openings[index].Kind))
                    {
                        _holes.Add(_used.Count);
                    }

                    _used.Add(index);
                    _passage.Add(passage);
                }
            }

            Array.Resize(ref _speed, _used.Count);
            Array.Resize(ref _upstream, _used.Count);
            double reach = _rules!.CurrentReach;
            List<Rect2> areas = new List<Rect2>();
            Rect2 bounds = new Rect2(0.0, 0.0, 0.0, 0.0);
            for (int used = 0; used < _used.Count; used++)
            {
                ShipOpening opening = _openings[_used[used]];
                Vec3 low = opening.Centre - (opening.Size * 0.5);
                Rect2 area = new Rect2(low.X, low.Z, opening.Size.X, opening.Size.Z).Grow(reach);
                if (_drop[_used[used]] > 0.0)
                {
                    area = area.Merge(_landing[_used[used]]);
                }

                areas.Add(area);
                bounds = used == 0 ? area : bounds.Merge(area);
            }

            _index = new SpatialIndex(bounds, reach * GridShare);
            _reaches = areas;
            for (int used = 0; used < areas.Count; used++)
            {
                _index.Insert(used, areas[used]);
            }
        }

        private static bool Contains(IReadOnlyList<ShipOpening.OpeningKind> kinds, ShipOpening.OpeningKind kind)
        {
            for (int index = 0; index < kinds.Count; index++)
            {
                if (kinds[index] == kind)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

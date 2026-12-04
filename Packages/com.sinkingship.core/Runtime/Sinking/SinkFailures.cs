using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Things that give way (§5b.1; steps 3, 9 and 10 of the physics; SH31): SinkStepper's
    /// failures stage. Every shut door, hatch, window and porthole that can fail, every
    /// watertight door once the ship has shut it, and every panel of a watertight wall —
    /// where it parts two cells — starts to leak at one head of water across it and gives way
    /// at another, for good: a collapse is one-way. A hinged door opens at its leak head with
    /// the flow and holds against it to its collapse head. A wall the hit ended beside, and
    /// every door in it, gives way at the share of its strength — its collapse head — the hit
    /// left it (HitDamage); its seals leak where they did.
    /// The heads are the stepper's, read across each opening as its flow reads them. It
    /// holds the rest of the fittings the physics fails too — her funnels (FunnelStays), her
    /// generator, emergency power, lights and pumps (ShipPower) — and her bending
    /// (HullGirder), and gives the bake how far she stands from every threshold, so a step
    /// lands where each is first passed (Gaps): every failure is a threshold on the bake's
    /// own state, never a draw (D4). Only +, −, ×, ÷ and square roots on 64-bit floats run
    /// here (R21). Heads in metres of sea.
    /// The Godot game's branches on the extension (SinkNative) and its Watched, which hands
    /// the extension the watched openings, are not here: this is the path they stood in for.
    /// </summary>
    public sealed class SinkFailures
    {
        /// <summary>
        /// Water this close to a threshold, in metres — or a sine, or a second — has reached
        /// it: the bake's millimetre (SinkBake.REACHED), so a step it lands there fails it.
        /// </summary>
        public const double Reached = 1e-3;

        /// <summary>What an opening's failure leaves it (FloodState.Opened): given way.</summary>
        public const double GaveWay = 1.0;

        /// <summary>
        /// Per opening that can fail, in the stepper's order: its index there, the seconds the
        /// ship takes to shut it (SinkOpenings.OpenShare: under 0 for one shut from the start) —
        /// none fails before it is shut — the heads at which it leaks and gives way — 0 for
        /// never — its leak's share of its area, and for a hinged door the side it opens toward,
        /// 1 its second, -1 its first, 0 for none.
        /// </summary>
        private readonly List<int> _index = new List<int>();
        private readonly List<double> _shutTime = new List<double>();
        private readonly List<double> _leak = new List<double>();
        private readonly List<double> _collapse = new List<double>();
        private readonly List<double> _leakShare = new List<double>();
        private readonly List<int> _toward = new List<int>();

        /// <summary>Per opening that can fail, its first side and its second there: a cell, or the sea.</summary>
        private readonly List<int> _first = new List<int>();
        private readonly List<int> _second = new List<int>();
        private readonly ShipStructure _structure;
        private readonly HitDamage _damage;

        /// <summary>Her pockets' pressures: a test puts another air here, as the Godot game's do.</summary>
        private SinkAir _air;

        /// <summary>The heads across every watched opening at the state last asked of, and that state.</summary>
        private double[] _across = Array.Empty<double>();
        private FloodState? _acrossState;
        private readonly FunnelStays _funnels;
        private readonly ShipPower _power;
        private readonly HullGirder? _girder;

        /// <summary>
        /// The failures of a structure after a hit that did damage, under
        /// the sea's constants, her pockets' pressures the air's; her bending measured as
        /// motion moves her, with the bending stage on and a strength to measure it
        /// against.
        /// </summary>
        public SinkFailures(
            ShipStructure structure, HitDamage damage, SeaPhysics sea, ShipMotion? motion, SinkAir air)
        {
            _structure = structure;
            _damage = damage;
            _air = air;
            _funnels = new FunnelStays(structure, sea);
            _power = new ShipPower(structure, sea);
            if (sea.Bending && motion != null && structure.Strength != null)
            {
                _girder = new HullGirder(structure, sea, motion);
            }
        }

        /// <summary>
        /// What of a structure is shut and can fail after the damage, in her data's
        /// order: every opening that starts shut, can fail and the hit did not leave open; then
        /// every panel of her watertight walls (Panels). A door the ship shuts at the hit is
        /// among her openings already (Watch).
        /// </summary>
        public static List<ShipOpening> Shut(ShipStructure structure, HitDamage damage)
        {
            List<ShipOpening> found = new List<ShipOpening>();
            foreach (ShipOpening opening in structure.Openings)
            {
                bool leftOpen = damage.LeftOpen.Contains(opening.Name);
                if (opening.Starts == ShipOpening.OpeningStart.Shut && !leftOpen && opening.CanFail())
                {
                    found.Add(opening);
                }
            }

            found.AddRange(Panels(structure));
            return found;
        }

        /// <summary>
        /// A panel for every pair of cells a watertight wall of a structure parts, where
        /// their faces meet on it: shut, leaking and giving way at the wall's heads.
        /// </summary>
        public static List<ShipOpening> Panels(ShipStructure structure)
        {
            List<ShipOpening> made = new List<ShipOpening>();
            foreach (ShipWall wall in structure.Walls)
            {
                int axis = wall.Axis == ShipWall.WallAxis.Across ? 0 : 2;
                int other = 2 - axis;
                foreach (string before in wall.Cells)
                {
                    FloodCell low = structure.Cells[structure.CellNamed(before)];
                    if (!SimMath.IsEqualApprox(low.High[axis], wall.At))
                    {
                        continue;
                    }

                    foreach (string after in wall.Cells)
                    {
                        FloodCell high = structure.Cells[structure.CellNamed(after)];
                        if (!SimMath.IsEqualApprox(high.Low[axis], wall.At))
                        {
                            continue;
                        }

                        double from = SimMath.Max(SimMath.Max(low.Low[other], high.Low[other]), wall.Span.X);
                        double to = SimMath.Min(SimMath.Min(low.High[other], high.High[other]), wall.Span.Y);
                        double bottom = SimMath.Max(SimMath.Max(low.Low.Y, high.Low.Y), wall.Bottom);
                        double top = SimMath.Min(SimMath.Min(low.High.Y, high.High.Y), wall.Top);
                        if (to <= from || top <= bottom)
                        {
                            continue;
                        }

                        List<string> joins = new List<string> { before, after };
                        double along = (from + to) * 0.5;
                        Vec3 centre = axis == 0
                            ? new Vec3(wall.At, (bottom + top) * 0.5, along)
                            : new Vec3(along, (bottom + top) * 0.5, wall.At);
                        Vec3 size = axis == 0
                            ? new Vec3(0.0, top - bottom, to - from)
                            : new Vec3(to - from, top - bottom, 0.0);
                        ShipOpening panel = new ShipOpening();
                        panel.Name = "panel_" + wall.Name + "_" + before + "_" + after;
                        panel.Kind = ShipOpening.OpeningKind.Panel;
                        panel.Joins = joins;
                        panel.Centre = centre;
                        panel.Size = size;
                        panel.Starts = ShipOpening.OpeningStart.Shut;
                        panel.LeakHead = wall.LeakHead;
                        panel.CollapseHead = wall.CollapseHead;
                        panel.LeakArea = wall.LeakArea;
                        made.Add(panel);
                    }
                }
            }

            return made;
        }

        /// <summary>
        /// Watches an opening, the stepper's index, whose sides there are
        /// sides and which the ship takes shutTime to shut — one shut until it
        /// fails, or a door the ship shuts at the hit and did not jam: the heads it leaks and
        /// gives way at — in a wall the hit weakened, the share of its collapse head the hit left
        /// it, never leaking later than that — and the side a hinged door opens toward.
        /// </summary>
        public void Watch(int index, ShipOpening opening, Vec2i sides, double shutTime)
        {
            double kept = KeptShare(_structure, _damage, opening);
            _index.Add(index);
            _first.Add(sides.X);
            _second.Add(sides.Y);
            _shutTime.Add(shutTime);
            double collapse = opening.CollapseHead * kept;
            _leak.Add(collapse > 0.0 ? SimMath.Min(opening.LeakHead, collapse) : opening.LeakHead);
            _collapse.Add(collapse);
            _leakShare.Add(SimMath.Min(opening.LeakArea / opening.FlowArea(), 1.0));
            int toward = 0;
            if (opening.OpensToward.Length != 0)
            {
                int cell = _structure.CellNamed(opening.OpensToward);
                toward = (cell != -1 ? cell : SinkStepper.Outside) == sides.Y ? 1 : -1;
            }

            _toward.Add(toward);
        }

        /// <summary>Whether the stepper's opening index is one that can fail.</summary>
        public bool Watches(int index)
        {
            return _index.Contains(index);
        }

        /// <summary>
        /// Fills a state, at the hit, with nothing given way: her funnels standing, her
        /// generator running and her lights on, her bending measured.
        /// </summary>
        public void Start(FloodState state)
        {
            _funnels.Start(state);
            _power.Start(state);
            Measure(state);
        }

        /// <summary>
        /// Measures a state's bending into it (HullGirder), with the bending stage on: the
        /// bake asks it of every state it keeps — it moves nothing, so a step tried and not kept
        /// never pays for it.
        /// </summary>
        public void Measure(FloodState state)
        {
            if (_girder != null)
            {
                _girder.Measure(state);
            }
        }

        /// <summary>
        /// Fails into the next state — a state stepped seconds by the stepper,
        /// which stands turned to it — whatever its heads and attitude have brought to a
        /// threshold: each opening at its heads, her funnels, her power and lights; and lifts
        /// out to the sea what her pumps lifted over the step while her generator ran, her
        /// motion meeting the lighter water in the next step.
        /// </summary>
        public void Follow(FloodState state, FloodState next, double seconds, SinkStepper stepper)
        {
            double[] pumped = _power.Pumping(state);
            for (int at = 0; at < pumped.Length; at += 2)
            {
                int cell = (int)pumped[at];
                double amount = SimMath.Min(pumped[at + 1] * seconds, SimMath.Max(next.Water[cell], 0.0));
                next.Water[cell] -= amount;
                next.SeaGiven -= amount;
                next.Heads[cell] = stepper.Head(cell, next.Water[cell]);
            }

            double[] heads = HeadsAcross(next, stepper);
            Fail(next, heads);
            _funnels.Follow(next);
            _power.Follow(state, next, seconds);
        }

        /// <summary>
        /// Fails into the next state each watched opening shut that its head across,
        /// heads, brings to its giving way or its leak (Follow).
        /// </summary>
        private void Fail(FloodState next, double[] heads)
        {
            double[] opened = next.Opened;
            for (int watched = 0; watched < _index.Count; watched++)
            {
                int index = _index[watched];

                // What has given way stays so, shut or not: asked first, as the cheaper.
                if (opened[index] >= GaveWay)
                {
                    continue;
                }

                bool shut = SinkOpenings.OpenShare(_shutTime[watched], next.Seconds) <= 0.0;
                if (!shut)
                {
                    continue;
                }

                double across = heads[watched];
                if (GivesWayGap(watched, across) <= Reached)
                {
                    next.Opened[index] = GaveWay;
                }
                else if (
                    next.Opened[index] == 0.0
                    && _leak[watched] > 0.0
                    && _leak[watched] - SimMath.Abs(across) <= Reached)
                {
                    next.Opened[index] = _leakShare[watched];
                }
            }
        }

        /// <summary>
        /// How far under each threshold a state stands — per opening that can fail its
        /// leak's, then its giving way's; then her funnels' and her power's (FunnelStays,
        /// ShipPower) — under 0 past it, whether it has failed there or not, so the bake lands a
        /// step where it is first passed; infinity for none to come. Her lamps are none of these:
        /// they never move the physics, so no step lands on them (ShipPower.LampGaps).
        /// </summary>
        public double[] Gaps(FloodState state, SinkStepper stepper)
        {
            double[] found = new double[GapCount()];
            GapsInto(state, stepper, found, 0);
            return found;
        }

        /// <summary>How many gaps Gaps gives: two per watched opening, then her funnels' and her power's.</summary>
        public int GapCount()
        {
            return (_index.Count * 2) + _funnels.Fittings().Count + ShipPower.GapCount;
        }

        /// <summary>
        /// Gaps() written into found from its place from on, GapCount() of them: what the bake
        /// asks at every step, after a piece's own (BakePiece.GapsOf).
        /// </summary>
        public void GapsInto(FloodState state, SinkStepper stepper, double[] found, int from)
        {
            double[] heads = HeadsAcross(state, stepper);
            int put = OpeningGaps(heads, found, from);
            double[] funnels = _funnels.Gaps(state);
            Array.Copy(funnels, 0, found, put, funnels.Length);
            put += funnels.Length;
            double[] power = _power.Gaps(state);
            Array.Copy(power, 0, found, put, power.Length);
        }

        /// <summary>
        /// Per watched opening, how far under its leak and its giving way the heads across
        /// it stand (Gaps), written into found from its place from on; where they end.
        /// </summary>
        private int OpeningGaps(double[] heads, double[] found, int from)
        {
            int put = from;
            for (int watched = 0; watched < _index.Count; watched++)
            {
                double across = SimMath.Abs(heads[watched]);
                bool leaks = _leak[watched] > 0.0 && _leakShare[watched] > 0.0;
                found[put] = leaks ? _leak[watched] - across : double.PositiveInfinity;
                found[put + 1] = GivesWayGap(watched, heads[watched]);
                put += 2;
            }

            return put;
        }

        /// <summary>Her funnels and her power, for the bake's events.</summary>
        public FunnelStays Funnels()
        {
            return _funnels;
        }

        public ShipPower Power()
        {
            return _power;
        }

        /// <summary>Her hull as a girder, or null where nothing measures her bending.</summary>
        public HullGirder? Girder()
        {
            return _girder;
        }

        /// <summary>
        /// The head across every watched opening at a state, the stepper turned to
        /// it: each side's push — the sea's outside — lifted by its pocket's as the stepper's
        /// flow is, no higher than any surface in her, and no lower than its sill, its first's less
        /// its second's; none dry on both sides. Worked out once for each state, which a step's
        /// failures and the bake's landing both ask of.
        /// </summary>
        private double[] HeadsAcross(FloodState state, SinkStepper stepper)
        {
            if (ReferenceEquals(state, _acrossState))
            {
                return _across;
            }

            _acrossState = state;
            if (_across.Length != _index.Count)
            {
                _across = new double[_index.Count];
            }

            // The head each side truly pushes with: the sea's, or a cell's own but over its
            // ceiling no higher than the surface drives it — past that it is only water over its
            // box on the thin surface, a step's slip reading as metres of head. Worked here, the
            // stepper's arrays read once: this runs over every watched opening for every state.
            double[] heads = state.Heads;
            double[] ceilings = stepper.Ceilings();
            double[] sills = stepper.Sills();
            double surface = HighestSurface(state, ceilings);
            for (int watched = 0; watched < _index.Count; watched++)
            {
                int first = _first[watched];
                int second = _second[watched];
                double sill = sills[_index[watched]];
                double pushing = first == SinkStepper.Outside
                    ? state.Sea
                    : SimMath.Min(heads[first], SimMath.Max(ceilings[first], surface));
                double pushed = second == SinkStepper.Outside
                    ? state.Sea
                    : SimMath.Min(heads[second], SimMath.Max(ceilings[second], surface));
                _across[watched] = 0.0;
                if (pushing > sill || pushed > sill)
                {
                    pushing = SimMath.Min(pushing + _air.Lift(first, second, heads), surface);
                    pushed = SimMath.Min(pushed + _air.Lift(second, first, heads), surface);
                    _across[watched] = SimMath.Max(pushing, sill) - SimMath.Max(pushed, sill);
                }
            }

            return _across;
        }

        /// <summary>
        /// The highest any water of a state stands with a surface of its own: the sea, or a
        /// cell wet and not full — a dry cell's head is only its floor. Nothing in her pushes
        /// higher, a pocket no more than the water squeezing it: past that it is a step's slip.
        /// The ceilings are the stepper's (SinkStepper.Ceilings).
        /// </summary>
        private static double HighestSurface(FloodState state, double[] ceilings)
        {
            double highest = state.Sea;
            double[] heads = state.Heads;
            double[] water = state.Water;
            for (int cell = 0; cell < heads.Length; cell++)
            {
                if (water[cell] > 0.0 && heads[cell] < ceilings[cell])
                {
                    highest = SimMath.Max(highest, heads[cell]);
                }
            }

            return highest;
        }

        /// <summary>
        /// How far under the head at which a watched opening gives way the head
        /// across it (HeadsAcross) stands: a hinged door pushed the way it opens
        /// gives way at its leak head; infinity for one that never does.
        /// </summary>
        private double GivesWayGap(int watched, double across)
        {
            bool withFlow = _toward[watched] != 0 && across * _toward[watched] > 0.0;
            double head = _collapse[watched];
            if (withFlow && _leak[watched] > 0.0)
            {
                head = _leak[watched];
            }

            if (head <= 0.0)
            {
                return double.PositiveInfinity;
            }

            return head - SimMath.Abs(across);
        }

        /// <summary>
        /// The share of its heads an opening of a structure keeps after
        /// the damage: what the hit left a watertight wall it ended beside, for a panel of it
        /// or an opening in it — flat across its axis, on its plane, between two of the cells it
        /// parts — and all of them for any other.
        /// </summary>
        public static double KeptShare(ShipStructure structure, HitDamage damage, ShipOpening opening)
        {
            foreach (ShipWall wall in structure.Walls)
            {
                if (damage.Weakened.Contains(wall.Name) && InWall(wall, opening))
                {
                    return damage.WeakenedTo;
                }
            }

            return 1.0;
        }

        /// <summary>
        /// Whether an opening is a panel of a wall or an opening in it: flat across its
        /// axis, on its plane, between two of the cells it parts.
        /// </summary>
        public static bool InWall(ShipWall wall, ShipOpening opening)
        {
            int axis = wall.Axis == ShipWall.WallAxis.Across ? 0 : 2;
            if (opening.Facing() != axis || !SimMath.IsEqualApprox(opening.Centre[axis], wall.At))
            {
                return false;
            }

            return wall.Cells.Contains(opening.Joins[0]) && wall.Cells.Contains(opening.Joins[1]);
        }
    }
}

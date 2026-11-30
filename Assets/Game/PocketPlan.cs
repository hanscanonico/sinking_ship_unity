using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The air of her pockets in the water inside her (SH29; the Godot game's
    /// InnerWaterPockets): bubbles popping on the water over each pocket that leaks its air
    /// (SinkAir) through its top, a burst on the water at the opening each goes out by as it
    /// goes free with air to blow out (AirVents.WayOut, the match's blast's), and the light the
    /// sea gives up through the water into the pocket an eye is in. Frame by frame it walks only
    /// the cells holding air in the pose drawn or in the last. Presentation only (D5): it reads
    /// the poses, in her ship space on the sim's axes, engine-free.
    /// </summary>
    public sealed class PocketPlan
    {
        /// <summary>A pocket leaking its air: bubbles popping on the water over its cell's top, this wide; so many pockets at once at most; how hard they boil.</summary>
        public const double Leak = 1.2;
        public const int Leaks = 6;
        public const double LeakStrength = 0.45;

        /// <summary>A pocket gone with at least Vents metres of air over its water went free — blown out, a burst VentBurst wide — rather than leaking or being squeezed away.</summary>
        public const double Vents = 0.1;
        public const double VentBurst = 2.4;

        /// <summary>The light cast up into a pocket round an eye there: its reach as a share of the cell's longer side, at least and at most.</summary>
        public const double Span = 0.8;
        public const double ReachLeast = 3.0;
        public const double ReachMost = 8.0;

        /// <summary>Bubbles over a leaking pocket: the pocket's cell, the point of hers they break the water at, the room they are kept in, and whether they lie on the open sea.</summary>
        public readonly struct Bubbles
        {
            public readonly int Cell;
            public readonly Vec3 At;
            public readonly Aabb Room;
            public readonly bool Outdoor;

            public Bubbles(int cell, Vec3 at, Aabb room, bool outdoor)
            {
                Cell = cell;
                At = at;
                Room = room;
                Outdoor = outdoor;
            }
        }

        private readonly ShipStructure _structure;
        private readonly AirVents _vents;
        private readonly IList<ShipOpening> _ways;

        /// <summary>Per cell, how much air stood over its water when last drawn, -1 for none.</summary>
        private readonly double[] _airs;

        private ShipPose? _heldOf;
        private readonly List<int> _held = new List<int>();
        private readonly List<int> _walk = new List<int>();
        private readonly List<int> _lastHeld = new List<int>();

        /// <summary>The pockets of a structure, which go out by the ways AirVents has through the passages and, once given way, those shut until they fail.</summary>
        public PocketPlan(ShipStructure structure, List<ShipOpening> passages, List<ShipOpening> failing)
        {
            _structure = structure;
            _vents = new AirVents(structure, passages, failing);
            _ways = _vents.Openings();
            _airs = new double[structure.Cells.Count];
            for (int cell = 0; cell < _airs.Length; cell++)
            {
                _airs[cell] = -1.0;
            }
        }

        /// <summary>The cells holding a pocket's air in the pose last found for, ascending.</summary>
        public IReadOnlyList<int> Held => _held;

        /// <summary>
        /// The pockets of a pose drawn — its cells' water at the world heights levels has, on the
        /// ship as drawn, the world's up in her axes and her origin's world height —: bubbles
        /// over each that leaks into water standing over the middle of its top, at most Leaks,
        /// into leaks; and a burst at the way out of each gone free since last drawn, into vents.
        /// </summary>
        public void Find(ShipPose pose, double[] levels, Vec3 up, double rise, List<Bubbles> leaks, List<PourPlan.Burst> vents)
        {
            if (!ReferenceEquals(pose, _heldOf))
            {
                _heldOf = pose;
                _held.Clear();
                for (int cell = 0; cell < pose.Pockets.Length && cell < _airs.Length; cell++)
                {
                    if (pose.Pockets[cell] > 0.0)
                    {
                        _held.Add(cell);
                    }
                }
            }

            Walk(_held, _lastHeld, _walk);
            foreach (int cell in _walk)
            {
                FloodCell flood = _structure.Cells[cell];
                Aabb box = new Aabb(flood.Low, flood.High - flood.Low);
                bool held = cell < pose.Pockets.Length && pose.Pockets[cell] > 0.0;
                if (!held)
                {
                    if (_airs[cell] >= Vents)
                    {
                        Vent(cell, levels, pose, vents);
                    }

                    _airs[cell] = -1.0;
                    continue;
                }

                double level = cell < levels.Length ? levels[cell] : double.NegativeInfinity;
                _airs[cell] = Top(box, up, rise) - level;
                Vec3 top = new Vec3(box.Position.X + (box.Size.X * 0.5), box.End.Y, box.Position.Z + (box.Size.Z * 0.5));
                Vec3 over = top + (Vec3.Up * CellMap.Dry);
                double above = pose.WaterLevel(over);
                if (leaks.Count >= Leaks || flood.LeakArea <= 0.0 || above <= up.Dot(top) + rise)
                {
                    continue;
                }

                int outside = pose.CellAt(over);
                Aabb room = outside == CellMap.None
                    ? PourPlan.Anywhere
                    : new Aabb(_structure.Cells[outside].Low, _structure.Cells[outside].High - _structure.Cells[outside].Low);
                Vec3 on = top + (up * (above + PourPlan.FrothLift - (up.Dot(top) + rise)));
                leaks.Add(new Bubbles(cell, on, room, outside == CellMap.None));
            }

            _lastHeld.Clear();
            _lastHeld.AddRange(_held);
        }

        /// <summary>
        /// The cells a frame walks, ascending, into walk: those held in the pose it draws and
        /// those held in the last, each ascending. Any other cell holds no air and has none to
        /// vent, as a walk of every cell would leave it (the Godot game's pocket_walk).
        /// </summary>
        public static void Walk(IReadOnlyList<int> held, IReadOnlyList<int> lastHeld, List<int> walk)
        {
            walk.Clear();
            int at = 0;
            int last = 0;
            while (at < held.Count || last < lastHeld.Count)
            {
                int now = at < held.Count ? held[at] : int.MaxValue;
                int was = last < lastHeld.Count ? lastHeld[last] : int.MaxValue;
                walk.Add(Math.Min(now, was));
                at += now <= was ? 1 : 0;
                last += was <= now ? 1 : 0;
            }
        }

        /// <summary>
        /// The light cast up into the pocket a point of hers is in, under a pose: where it hangs,
        /// on the water amid the cell's floor, and how far it reaches; false where the point is in
        /// no pocket's cell.
        /// </summary>
        public bool Lit(ShipPose pose, double[] levels, Vec3 up, double rise, Vec3 eye, out Vec3 at, out double reach)
        {
            at = Vec3.Zero;
            reach = 0.0;
            int cell = pose.CellAt(eye);
            if (cell == CellMap.None || cell >= pose.Pockets.Length || pose.Pockets[cell] <= 0.0 || cell >= levels.Length)
            {
                return false;
            }

            FloodCell flood = _structure.Cells[cell];
            Vec3 middle = new Vec3((flood.Low.X + flood.High.X) * 0.5, flood.Low.Y, (flood.Low.Z + flood.High.Z) * 0.5);
            at = middle + (up * (levels[cell] + PourPlan.FrothLift - (up.Dot(middle) + rise)));
            double longer = Math.Max(flood.High.X - flood.Low.X, flood.High.Z - flood.Low.Z) * Span;
            reach = longer < ReachLeast ? ReachLeast : (longer > ReachMost ? ReachMost : longer);
            return true;
        }

        /// <summary>
        /// Bursts a cell's pocket's air out as it goes free: on the water at the top of the opening
        /// it goes out by, over whichever side's water stands higher there, clear of the wall or
        /// the shell the opening is in.
        /// </summary>
        private void Vent(int cell, double[] levels, ShipPose pose, List<PourPlan.Burst> vents)
        {
            int best = _vents.WayOut(cell, pose);
            if (best == -1 || cell >= levels.Length)
            {
                return;
            }

            ShipOpening opening = _ways[best];
            int beyond = _vents.Beyond(best, cell);
            double beyondLevel = beyond == -1 || beyond >= levels.Length ? 0.0 : levels[beyond];
            int under = levels[cell] >= beyondLevel ? cell : beyond;
            double level = Math.Max(levels[cell], beyondLevel);
            Vec3 at = opening.Centre;
            int axis = opening.Facing();
            if (axis == 0 || axis == 2)
            {
                FloodCell flood = _structure.Cells[cell];
                double middle = (flood.Low[axis] + flood.High[axis]) * 0.5;
                double way = Math.Sign(middle - at[axis]) * (under == cell ? 1.0 : -1.0);
                at = axis == 0 ? new Vec3(at.X + (way * VentBurst * 0.4), at.Y, at.Z) : new Vec3(at.X, at.Y, at.Z + (way * VentBurst * 0.4));
            }

            vents.Add(new PourPlan.Burst(under == -1 ? PourPlan.Sea : under, at, level, VentBurst));
        }

        /// <summary>The highest world height a box of hers reaches on the ship as drawn.</summary>
        private static double Top(Aabb box, Vec3 up, double rise)
        {
            double high = rise;
            for (int axis = 0; axis < 3; axis++)
            {
                high += Math.Max(up[axis] * box.Position[axis], up[axis] * box.End[axis]);
            }

            return high;
        }
    }
}

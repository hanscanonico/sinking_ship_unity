using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The way a pocket's air goes out as it goes free (SinkTimeline's Vented, SH29): the
    /// opening of its cell, not shut, whose top stands highest in the world — the last its
    /// water reaches. One answer for the match, whose blast blows swimmers clear of it (Falls,
    /// #631), and for InnerWater, which bursts the air out on the water there (D13). Ship
    /// space; nothing here is match state (D5).
    /// </summary>
    public sealed class AirVents
    {
        /// <summary>
        /// The openings water can pass, those shut until they fail after them (SinkSchedule):
        /// per one, its two sides — a cell, or -1 for the sea or the sky — its box, and 1 where it
        /// is shut until it fails; and per cell, the openings that touch it, by index.
        /// </summary>
        private readonly List<ShipOpening> _openings;
        private readonly List<int> _sides = new List<int>();
        private readonly List<Aabb> _spans = new List<Aabb>();
        private readonly List<byte> _shut = new List<byte>();
        private readonly List<int>[] _touching;

        /// <summary>
        /// The ways out of a structure's cells: through its passages, the openings water can
        /// pass after the hit, and those failing, shut until they fail, in that order.
        /// </summary>
        public AirVents(ShipStructure structure, List<ShipOpening> passages, List<ShipOpening> failing)
        {
            _openings = new List<ShipOpening>(passages);
            _openings.AddRange(failing);
            _touching = new List<int>[structure.Cells.Count];
            for (int cell = 0; cell < _touching.Length; cell++)
            {
                _touching[cell] = new List<int>();
            }

            for (int index = 0; index < _openings.Count; index++)
            {
                ShipOpening opening = _openings[index];
                _shut.Add((byte)(index >= passages.Count ? 1 : 0));
                _spans.Add(new Aabb(opening.Centre - (opening.Size * 0.5), opening.Size));
                foreach (string place in opening.Joins)
                {
                    int cell = structure.CellNamed(place);
                    _sides.Add(cell);
                    if (cell != -1 && !_touching[cell].Contains(index))
                    {
                        _touching[cell].Add(index);
                    }
                }
            }
        }

        /// <summary>
        /// Of some openings, those of the piece a structure is whose stretch is a span
        /// (SinkSchedule.SpanOf): every cell they join its, their middle on it — the ways out
        /// of a piece of her once she breaks, as ShipPieces draws its water.
        /// </summary>
        public static List<ShipOpening> Kept(List<ShipOpening> openings, ShipStructure structure, Vec2 span)
        {
            List<ShipOpening> found = new List<ShipOpening>();
            foreach (ShipOpening opening in openings)
            {
                bool ours = opening.Centre.X >= span.X && opening.Centre.X <= span.Y;
                foreach (string place in opening.Joins)
                {
                    if (place != ShipOpening.Sea && place != ShipOpening.Sky)
                    {
                        ours = ours && structure.CellNamed(place) != -1;
                    }
                }

                if (ours)
                {
                    found.Add(opening);
                }
            }

            return found;
        }

        /// <summary>The openings, by index, as WayOut names them: the passages', then the failing.</summary>
        public List<ShipOpening> Openings()
        {
            return _openings;
        }

        /// <summary>
        /// The way a cell's air goes out under a pose — its piece's: the index of the opening
        /// of the cell, not shut — or given way — whose top stands highest in the world, the
        /// first of those as high; -1 for none.
        /// </summary>
        public int WayOut(int cell, ShipPose pose)
        {
            if (cell < 0 || cell >= _touching.Length)
            {
                return -1;
            }

            int best = -1;
            double highest = double.NegativeInfinity;
            foreach (int index in _touching[cell])
            {
                string passage = _openings[index].Name;
                bool shut = _shut[index] == 1
                    || (pose.DoorsShut.TryGetValue(passage, out double share) ? share : 0.0) >= 1.0;
                if (shut && (pose.Opened.TryGetValue(passage, out int failed) ? failed : 0) < 2)
                {
                    continue;
                }

                double top = TopOf(pose.Transform, _spans[index]);
                if (top > highest)
                {
                    best = index;
                    highest = top;
                }
            }

            return best;
        }

        /// <summary>
        /// The side of an opening across it from a cell: a cell, or -1 for the sea or the sky.
        /// </summary>
        public int Beyond(int index, int cell)
        {
            return _sides[index * 2] == cell ? _sides[(index * 2) + 1] : _sides[index * 2];
        }

        /// <summary>
        /// The world height the highest corner of a box stands at on a ship at a transform: its
        /// middle's and how far its half extents reach up.
        /// </summary>
        public static double TopOf(Transform3D ship, Aabb box)
        {
            Basis basis = ship.Basis;
            Vec3 half = box.Size * 0.5;
            double spread = (SimMath.Abs(basis.X.Y) * half.X) + (SimMath.Abs(basis.Y.Y) * half.Y)
                + (SimMath.Abs(basis.Z.Y) * half.Z);
            return (ship * box.GetCenter()).Y + spread;
        }
    }
}

using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The physics' view of a ship (§5b.2, D6): the same hull as its ShipLayout, in the
    /// same ship-local metres — the outline of everything enclosed, cut across in
    /// sections; the cells water and air fill; the watertight walls; every opening
    /// between two cells or a cell and the outside; her mass and where it sits; and her
    /// fittings.
    /// Generated with the layout (the Godot game's tools/gen_NAME.py). The sinking physics
    /// reads it (SinkStepper, D13); the Godot game's `make ship-check` proves she floats on
    /// it, level, where she is said to, and founders on her sure hit.
    /// </summary>
    public sealed class ShipStructure
    {
        /// <summary>How far inside a body's radius of her shell OffHull() leaves a climber be.</summary>
        public const double HullSlack = 0.001;

        /// <summary>Where the intact ship floats, level, and the bottom of her hull.</summary>
        public double WaterlineY;
        public double KeelY;

        /// <summary>Aft to fore, each standing for its own stretch of the hull.</summary>
        public List<HullSection> Sections = new List<HullSection>();

        /// <summary>
        /// How far a section's shell, taken at its middle and held all along it, may stand off
        /// her lines anywhere along it: her generator cuts them finer where she tapers until
        /// each keeps to it (#318). 0 for a hull not cut to one.
        /// </summary>
        public double SectionTolerance = 0.0;
        public List<FloodCell> Cells = new List<FloodCell>();
        public List<ShipWall> Walls = new List<ShipWall>();
        public List<ShipOpening> Openings = new List<ShipOpening>();
        public List<MassItem> Mass = new List<MassItem>();

        /// <summary>
        /// How her mass is spread for turning: radii of gyration about her length (a roll)
        /// and across her (a pitch), in metres.
        /// </summary>
        public double RollRadius;
        public double PitchRadius;

        /// <summary>The water that moves with her, as a share of her mass, adding to her inertia.</summary>
        public double AddedMass;

        /// <summary>How fast a heave, a roll and a pitch die away, as shares of critical damping.</summary>
        public double HeaveDamping;
        public double RollDamping;
        public double PitchDamping;

        /// <summary>
        /// What she carries that the sinking acts on: her lifeboats (SH27), her funnels, her
        /// generator and her pumps (SH31).
        /// </summary>
        public List<ShipFitting> Fittings = new List<ShipFitting>();

        /// <summary>How much bending her hull carries (SH31); null for a hull nobody measures.</summary>
        public GirderStrength? Strength;

        /// <summary>Where along her (x) and up her shell (y) an iceberg's gash can be at all.</summary>
        public Vec2 HitZoneX;
        public Vec2 HitZoneY;

        /// <summary>
        /// The must-sink rule's last rung (§5b.1): a hit, with every watertight door and
        /// porthole shut, that the Godot game's `make ship-check` proves sinks her within the
        /// bake's cap.
        /// </summary>
        public IcebergHit? SureHit;

        /// <summary>SectionAt()'s index over her sections (SectionEnds()); null until first asked.</summary>
        private Ends? _ends;

        /// <summary>The index of the cell of a name, or -1.</summary>
        public int CellNamed(string cellName)
        {
            for (int index = 0; index < Cells.Count; index++)
            {
                if (Cells[index] != null && Cells[index].Name == cellName)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The section standing for the hull at an x, or null past her ends: the first in
        /// order whose stretch, its after end in and its fore end out, holds x.
        /// </summary>
        public HullSection? SectionAt(double x)
        {
            Ends? ends = SectionEnds();
            return ends == null ? SectionAtByScan(x) : Held(ends, x);
        }

        /// <summary>
        /// SectionAt()'s answers for as long as nothing changes her sections: its index taken
        /// once, and not held to her sections again at each call as SectionAt() holds it — a walk
        /// over every one of them, most of what finding the cell a point of a Titanic is in cost
        /// her drawing, which asks it of millions of points of a structure nothing changes while
        /// it reads (CellMap, #312).
        /// </summary>
        public Func<double, HullSection?> SectionsAsTheyStand()
        {
            Ends? ends = SectionEnds();
            if (ends == null)
            {
                return SectionAtByScan;
            }

            return x => Held(ends, x);
        }

        /// <summary>The section an index of her sections' ends holds at an x (SectionAt()), or null.</summary>
        private static HullSection? Held(Ends ends, double x)
        {
            // Both ends run aft to fore, so the sections whose fore end is past x are a tail of
            // them, and its first is the only one that can hold x before any other does.
            double[] fore = ends.Fore;
            int low = 0;
            int high = fore.Length;
            while (low < high)
            {
                int middle = (low + high) >> 1;
                if (fore[middle] > x)
                {
                    high = middle;
                }
                else
                {
                    low = middle + 1;
                }
            }

            if (low == fore.Length || !(ends.Aft[low] <= x))
            {
                return null;
            }

            return ends.Held[low];
        }

        /// <summary>
        /// SectionAt() by walking every section in order: its answer, for any x and any
        /// sections.
        /// </summary>
        public HullSection? SectionAtByScan(double x)
        {
            foreach (HullSection section in Sections)
            {
                if (section == null)
                {
                    continue;
                }

                double half = section.Length * 0.5;
                if (x >= section.X - half && x < section.X + half)
                {
                    return section;
                }
            }

            return null;
        }

        /// <summary>
        /// SectionAt()'s index over her sections: their after and fore ends, and the sections
        /// themselves, nulls left out, and HalfBreadth()'s, their middles (FirstNotAftOf()),
        /// none where a section is missing or a middle is out of order; null where it cannot
        /// bisect them (an end out of order or not a number). Rebuilt when her sections or any
        /// section's x or length change: the index keeps what it was built from and is held
        /// to it at every call, where the Godot game hashes her sections and counts every
        /// section's edits in a static.
        /// </summary>
        private Ends? SectionEnds()
        {
            Ends? ends = _ends;
            if (ends == null || !ends.Stands(Sections))
            {
                ends = IndexEnds();
                _ends = ends;
            }

            return ends.Sorted ? ends : null;
        }

        private Ends IndexEnds()
        {
            List<double> aft = new List<double>();
            List<double> fore = new List<double>();
            List<HullSection> held = new List<HullSection>();
            List<double> middles = new List<double>();
            bool sorted = true;
            bool bisected = true;
            foreach (HullSection section in Sections)
            {
                if (section == null)
                {
                    bisected = false;
                    continue;
                }

                if (double.IsNaN(section.X) || (middles.Count != 0 && section.X < middles[middles.Count - 1]))
                {
                    bisected = false;
                }

                middles.Add(section.X);
                double half = section.Length * 0.5;
                double afterEnd = section.X - half;
                double foreEnd = section.X + half;
                if (double.IsNaN(afterEnd) || double.IsNaN(foreEnd))
                {
                    sorted = false;
                }
                else if (aft.Count != 0 && (afterEnd < aft[aft.Count - 1] || foreEnd < fore[fore.Count - 1]))
                {
                    sorted = false;
                }

                aft.Add(afterEnd);
                fore.Add(foreEnd);
                held.Add(section);
            }

            if (!bisected)
            {
                middles.Clear();
            }

            return new Ends(Sections, sorted, aft.ToArray(), fore.ToArray(), held.ToArray(), middles.ToArray());
        }

        /// <summary>
        /// Her length overall, in metres: from her first section's after end to her last's fore
        /// end; 0 for a hull with no sections.
        /// </summary>
        public double Length()
        {
            int count = Sections.Count;
            if (count == 0)
            {
                return 0.0;
            }

            HullSection last = Sections[count - 1];
            return last.X + (last.Length * 0.5) - (Sections[0].X - (Sections[0].Length * 0.5));
        }

        /// <summary>
        /// Her shell's half breadth at (x, y) on the side a way points to — 1 for
        /// starboard, -1 for port: the shell between the two sections whose middles stand
        /// either side of x, closing onto her stem past her last section's middle; 0 past her
        /// ends or where her shell does not reach y. The dressed art lofts the same shell
        /// (SectionHull).
        /// </summary>
        public double HalfBreadth(double x, double y, int way)
        {
            int count = Sections.Count;
            if (count == 0)
            {
                return 0.0;
            }

            double aftEnd = Sections[0].X - (Sections[0].Length * 0.5);
            HullSection last = Sections[count - 1];
            if (x < aftEnd || x > last.X + (last.Length * 0.5))
            {
                return 0.0;
            }

            int index = FirstNotAftOf(x);
            if (index == -1)
            {
                return HalfBreadthByScan(x, y, way);
            }

            return BreadthAt(index, x, y, way);
        }

        /// <summary>
        /// HalfBreadth() by walking her sections in order to the first whose middle is not aft
        /// of x: its answer, for any x and any sections.
        /// </summary>
        public double HalfBreadthByScan(double x, double y, int way)
        {
            int count = Sections.Count;
            if (count == 0)
            {
                return 0.0;
            }

            HullSection last = Sections[count - 1];
            if (x < Sections[0].X - (Sections[0].Length * 0.5) || x > last.X + (last.Length * 0.5))
            {
                return 0.0;
            }

            for (int index = 0; index < count; index++)
            {
                if (x > Sections[index].X && index < count - 1)
                {
                    continue;
                }

                return BreadthAt(index, x, y, way);
            }

            return 0.0;
        }

        /// <summary>
        /// HalfBreadth() between the sections at an index less one and at it, the first
        /// whose middle x is not aft of, or her last.
        /// </summary>
        private double BreadthAt(int index, double x, double y, int way)
        {
            int count = Sections.Count;
            HullSection last = Sections[count - 1];
            HullSection section = Sections[index];
            double here = Reach(section, y, way);
            if (index == 0 && x <= section.X)
            {
                return here;
            }

            if (x > section.X)
            {
                return here * (1.0 - ((x - section.X) / (last.Length * 0.5)));
            }

            HullSection before = Sections[index - 1];
            double t = (x - before.X) / (section.X - before.X);
            return SimMath.Lerp(Reach(before, y, way), here, t);
        }

        /// <summary>
        /// The first section whose middle does not stand aft of an x, her last when every
        /// one does, by bisecting their middles (SectionEnds()); -1 where they cannot be
        /// bisected, HalfBreadth() then walking them in order to the same answer.
        /// </summary>
        private int FirstNotAftOf(double x)
        {
            Ends? ends = SectionEnds();
            if (ends == null)
            {
                return -1;
            }

            double[] middles = ends.Middles;
            if (middles.Length == 0)
            {
                return -1;
            }

            int low = 0;
            int high = middles.Length;
            while (low < high)
            {
                int middle = (low + high) >> 1;
                if (x > middles[middle])
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return SimMath.Min(low, middles.Length - 1);
        }

        private static double Reach(HullSection section, double y, int way)
        {
            double z = section.ShellAt(y, way);
            return double.IsNaN(z) ? 0.0 : SimMath.Abs(z);
        }

        /// <summary>
        /// Where a climber up her side has moved its feet to from where they were,
        /// kept a body's radius outboard of her shell at its height
        /// (HalfBreadth()), so it hangs outside her flare as it climbs, never inside her
        /// plating. One whose feet stood inside her shell before — in a pocket,
        /// climbing onto a dry face in her — keeps where it moved to as it is; so does one set
        /// against her side by a sum that rounds, HullSlack in.
        /// </summary>
        public Vec3 OffHull(Vec3 before, Vec3 after, double radius)
        {
            int way = after.Z >= 0.0 ? 1 : -1;
            if (SimMath.Abs(before.Z) < HalfBreadth(before.X, before.Y, way))
            {
                return after;
            }

            double shell = HalfBreadth(after.X, after.Y, way);
            if (shell > 0.0 && SimMath.Abs(after.Z) < shell + radius - HullSlack)
            {
                after = after.WithZ((shell + radius) * way);
            }

            return after;
        }

        /// <summary>Her whole weight, in kilograms.</summary>
        public double TotalMass()
        {
            double total = 0.0;
            foreach (MassItem item in Mass)
            {
                total += item.Mass;
            }

            return total;
        }

        /// <summary>Her centre of mass: x, y, z.</summary>
        public double[] MassCentre()
        {
            double[] moment = { 0.0, 0.0, 0.0 };
            foreach (MassItem item in Mass)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    moment[axis] += item.Mass * item.Centre[axis];
                }
            }

            double total = TotalMass();
            for (int axis = 0; axis < 3; axis++)
            {
                moment[axis] /= total;
            }

            return moment;
        }

        /// <summary>Every reason this structure cannot be read; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (KeelY >= WaterlineY)
            {
                found.Add("structure: the keel must stand under the waterline");
            }

            if (Sections.Count == 0 || Cells.Count == 0 || Mass.Count == 0)
            {
                found.Add("structure: sections, cells and mass are all needed");
            }

            double aft = double.NegativeInfinity;
            foreach (HullSection section in Sections)
            {
                if (section == null)
                {
                    found.Add("structure: a section is missing");
                    continue;
                }

                found.AddRange(section.Problems());
                if (section.X - (section.Length * 0.5) < aft - 0.001)
                {
                    found.Add("structure: sections must run aft to fore without overlapping");
                }

                aft = section.X + (section.Length * 0.5);
            }

            List<string> names = new List<string> { ShipOpening.Sea, ShipOpening.Sky };
            foreach (FloodCell cell in Cells)
            {
                if (cell == null)
                {
                    found.Add("structure: a cell is missing");
                    continue;
                }

                found.AddRange(cell.Problems());
                if (names.Contains(cell.Name))
                {
                    found.Add("structure: two cells are called " + cell.Name);
                }

                names.Add(cell.Name);
            }

            foreach (ShipWall wall in Walls)
            {
                if (wall == null)
                {
                    found.Add("structure: a wall is missing");
                    continue;
                }

                found.AddRange(wall.Problems());
                foreach (string cellName in wall.Cells)
                {
                    if (CellNamed(cellName) == -1)
                    {
                        found.Add("structure: wall " + wall.Name + " parts no cell called " + cellName);
                    }
                }
            }

            foreach (ShipOpening opening in Openings)
            {
                if (opening == null)
                {
                    found.Add("structure: an opening is missing");
                    continue;
                }

                found.AddRange(opening.Problems());
                foreach (string place in opening.Joins)
                {
                    if (!names.Contains(place))
                    {
                        found.Add("structure: opening " + opening.Name + " joins no " + place);
                    }
                }
            }

            foreach (MassItem item in Mass)
            {
                if (item == null)
                {
                    found.Add("structure: a mass item is missing");
                    continue;
                }

                found.AddRange(item.Problems());
            }

            foreach (ShipFitting fitting in Fittings)
            {
                if (fitting == null)
                {
                    found.Add("structure: a fitting is missing");
                    continue;
                }

                found.AddRange(fitting.Problems());
                List<string> named = new List<string> { fitting.Cell };
                named.AddRange(fitting.EmergencyCells);
                foreach (string name in named)
                {
                    if (name.Length != 0 && CellNamed(name) == -1)
                    {
                        found.Add("structure: fitting " + fitting.Name + " names no cell " + name);
                    }
                }
            }

            if (Strength != null)
            {
                found.AddRange(Strength.Problems());
            }

            if (RollRadius <= 0.0 || PitchRadius <= 0.0 || AddedMass < 0.0)
            {
                found.Add("structure: radii of gyration must be positive, added mass not negative");
            }

            if (HeaveDamping < 0.0 || RollDamping < 0.0 || PitchDamping < 0.0)
            {
                found.Add("structure: damping must not be negative");
            }

            if (HitZoneX.Y <= HitZoneX.X || HitZoneY.Y <= HitZoneY.X)
            {
                found.Add("structure: the hit zone must run from its least to its most");
            }

            if (SureHit == null || SureHit.Length <= 0.0 || SureHit.Width <= 0.0)
            {
                found.Add("structure: she needs a sure hit that opens something");
            }

            return found;
        }

        /// <summary>
        /// What SectionEnds() keeps: the index, and the sections, x and length it was built
        /// from. Never changed once built, so a reader on another thread sees a whole one.
        /// </summary>
        private sealed class Ends
        {
            public readonly bool Sorted;
            public readonly double[] Aft;
            public readonly double[] Fore;
            public readonly HullSection[] Held;
            public readonly double[] Middles;

            private readonly HullSection[] _sections;
            private readonly long[] _xs;
            private readonly long[] _lengths;

            public Ends(
                List<HullSection> sections, bool sorted, double[] aft, double[] fore, HullSection[] held, double[] middles)
            {
                Sorted = sorted;
                Aft = aft;
                Fore = fore;
                Held = held;
                Middles = middles;
                _sections = sections.ToArray();
                _xs = new long[_sections.Length];
                _lengths = new long[_sections.Length];
                for (int index = 0; index < _sections.Length; index++)
                {
                    HullSection section = _sections[index];
                    if (section != null)
                    {
                        _xs[index] = BitConverter.DoubleToInt64Bits(section.X);
                        _lengths[index] = BitConverter.DoubleToInt64Bits(section.Length);
                    }
                }
            }

            /// <summary>Whether these are still the sections, each where and as long as it was.</summary>
            public bool Stands(List<HullSection> sections)
            {
                if (sections.Count != _sections.Length)
                {
                    return false;
                }

                for (int index = 0; index < _sections.Length; index++)
                {
                    HullSection section = sections[index];
                    if (!ReferenceEquals(section, _sections[index]))
                    {
                        return false;
                    }

                    if (section != null
                        && (BitConverter.DoubleToInt64Bits(section.X) != _xs[index]
                            || BitConverter.DoubleToInt64Bits(section.Length) != _lengths[index]))
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}

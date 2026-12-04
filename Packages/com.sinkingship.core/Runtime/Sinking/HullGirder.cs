using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Her hull as a girder (§5b.1, "Bending and breaking"; step 9 of the physics): along
    /// her, weight and lift do not match station by station — a flooded bow is heavy at one
    /// end while lift holds up the stern. Her stations are her sections; on each bear her own
    /// weight, as her mass items spread it along the stretch each bears on, the water in
    /// every cell, spread along the cell, and the lift of the section's part under the sea
    /// (ShipMotion.LiftUnder), each turned to bear across her keel as her attitude has it.
    /// Adding up the mismatch from her stern gives the shear; adding up the shear gives the
    /// bending moment, positive hogging — her middle up, her ends down — and what she does
    /// not bring to rest by her ends, moving as she is, is taken off along her evenly
    /// (Moments). Each station's moment over her strength (GirderStrength) is all that
    /// decides a break: the worst share is reported, and from SH33 one at a weak spot of hers
    /// at 1 of what the spot keeps starts a hinge there (HullBreak, ShareAt).
    /// Only +, −, ×, ÷ on 64-bit floats run here (D4, R21). Loads as volumes of sea,
    /// moments as volumes of sea times metres; ship-local metres.
    /// The Godot game's NativeGirder and native_off are not here: this is the path they
    /// stood in for.
    /// </summary>
    public sealed class HullGirder
    {
        private readonly ShipMotion _motion;

        /// <summary>
        /// Her stations' ends, aft to fore — one more than there are stations — and per station
        /// her own weight on it, as a volume of sea.
        /// </summary>
        private readonly double[] _bounds;
        private readonly double[] _own;

        /// <summary>
        /// Per cell, the share of its water on each station, its stations from the first it
        /// reaches: _first[cell], then _counts[cell] shares from _starts[cell] in _shares.
        /// </summary>
        private readonly int[] _first;
        private readonly int[] _counts;
        private readonly int[] _starts;
        private readonly double[] _shares;

        /// <summary>Her strength hogging and sagging, as volumes of sea times metres.</summary>
        private readonly double _hog;
        private readonly double _sag;

        /// <summary>
        /// Each section's lift, filled by ShipMotion each time she is measured; and the moment at
        /// each station's ends then. What a measure works in — each station's load, the shear at
        /// each end — is kept from one to the next, as these are: the bake measures every state.
        /// </summary>
        private readonly double[] _lift;
        private readonly double[] _moments;
        private readonly double[] _loads;
        private readonly double[] _shear;

        /// <summary>A structure's hull under the sea's constants, moving as motion moves her.</summary>
        public HullGirder(ShipStructure structure, SeaPhysics sea, ShipMotion motion)
        {
            _motion = motion;
            double weight = sea.SeaDensity * sea.Gravity;
            _hog = structure.Strength!.Hog / weight;
            _sag = structure.Strength!.Sag / weight;
            int count = structure.Sections.Count;
            _bounds = new double[count + 1];
            _bounds[0] = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
            for (int section = 0; section < count; section++)
            {
                _bounds[section + 1] = structure.Sections[section].X + (structure.Sections[section].Length * 0.5);
            }

            _own = new double[count];
            _lift = new double[count];
            _loads = new double[count];
            _shear = new double[count + 1];
            _moments = new double[count + 1];
            foreach (MassItem item in structure.Mass)
            {
                double[] shares = Spread(item.Along.X, item.Along.Y);
                for (int station = 0; station < shares.Length; station++)
                {
                    _own[station] += item.Mass / sea.SeaDensity * shares[station];
                }
            }

            _first = new int[structure.Cells.Count];
            _counts = new int[structure.Cells.Count];
            _starts = new int[structure.Cells.Count];
            List<double> allShares = new List<double>();
            for (int cell = 0; cell < structure.Cells.Count; cell++)
            {
                double[] shares = Spread(structure.Cells[cell].Low.X, structure.Cells[cell].High.X);
                int first = 0;
                while (first < count - 1 && shares[first] == 0.0)
                {
                    first += 1;
                }

                int last = count - 1;
                while (last > first && shares[last] == 0.0)
                {
                    last -= 1;
                }

                _first[cell] = first;
                _counts[cell] = last - first + 1;
                _starts[cell] = allShares.Count;
                for (int station = first; station < last + 1; station++)
                {
                    allShares.Add(shares[station]);
                }
            }

            _shares = allShares.ToArray();
        }

        /// <summary>
        /// Measures a state's bending into it: the share of her strength at her worst
        /// station, and where along her it is (FloodState.Bending, BendingX).
        /// </summary>
        public void Measure(FloodState state)
        {
            _motion.LiftKept(state.Rotation, state.Sea, _lift);
            double[] loads = _loads;
            Array.Copy(_own, loads, loads.Length);
            for (int cell = 0; cell < state.Water.Length; cell++)
            {
                double water = state.Water[cell];
                if (water <= 0.0)
                {
                    continue;
                }

                int from = _starts[cell];
                for (int at = 0; at < _counts[cell]; at++)
                {
                    loads[_first[cell] + at] += water * _shares[from + at];
                }
            }

            // Weight and lift bear on her across her keel as far as her up stands up the world's.
            double across = state.Rotation[4];
            for (int station = 0; station < loads.Length; station++)
            {
                loads[station] = (loads[station] - _lift[station]) * across;
            }

            double[] bending = MomentsInto(_bounds, loads, _shear, _moments);
            double worst = 0.0;
            double where = 0.0;
            for (int at = 0; at < bending.Length; at++)
            {
                double share = bending[at] >= 0.0 ? bending[at] / _hog : bending[at] / _sag;
                if (SimMath.Abs(share) > SimMath.Abs(worst))
                {
                    worst = share;
                    where = _bounds[at];
                }
            }

            state.Bending = worst;
            state.BendingX = where;
        }

        /// <summary>
        /// The bending at x along her at the state last measured, as a share of
        /// kept of her strength there — positive hogging (SH33, HullBreak): the moment
        /// read straight between the ends of the station it falls in.
        /// </summary>
        public double ShareAt(double x, double kept)
        {
            int station = 0;
            int last = _bounds.Length - 2;
            while (station < last && _bounds[station + 1] < x)
            {
                station += 1;
            }

            double low = _bounds[station];
            double span = _bounds[station + 1] - low;
            double weight = SimMath.Clamp((x - low) / span, 0.0, 1.0);
            double moment = _moments[station] + ((_moments[station + 1] - _moments[station]) * weight);
            return moment >= 0.0 ? moment / (_hog * kept) : moment / (_sag * kept);
        }

        /// <summary>
        /// The bending moment at each of bounds — the ends of stations aft to fore —
        /// under loads, per station what bears down on it past its lift, spread evenly
        /// along it: the shear from her stern added up along her, and the moment from the shear,
        /// positive hogging. A girder that is not at rest — a load not met by its lift, or met
        /// off its middle — leaves shear and moment at her far end; those are taken off along
        /// her, the shear as an even load, the moment growing evenly from her stern, so her ends
        /// carry none.
        /// </summary>
        public static double[] Moments(double[] bounds, double[] loads)
        {
            return MomentsInto(bounds, loads, new double[loads.Length + 1], new double[loads.Length + 1]);
        }

        /// <summary>
        /// Moments() worked in shear and into moment, one more place each than there are
        /// loads, whatever they held before: moment.
        /// </summary>
        private static double[] MomentsInto(double[] bounds, double[] loads, double[] shear, double[] moment)
        {
            int count = loads.Length;
            shear[0] = 0.0;
            moment[0] = 0.0;
            for (int station = 0; station < count; station++)
            {
                double length = bounds[station + 1] - bounds[station];
                double before = shear[station];
                shear[station + 1] = before + loads[station];
                moment[station + 1] = moment[station] + (before * length) + (loads[station] * length * 0.5);
            }

            double start = bounds[0];
            double span = bounds[count] - start;
            double leftShear = shear[count];
            double leftMoment = moment[count] - (leftShear * span * 0.5);
            for (int at = 0; at < count + 1; at++)
            {
                double along = bounds[at] - start;
                moment[at] -= (leftShear * along * along / (2.0 * span)) + (leftMoment * along / span);
            }

            return moment;
        }

        /// <summary>
        /// The share of a load spread evenly from from to to along her that
        /// each station carries; all of it on the station nearest, where it spreads along none.
        /// </summary>
        private double[] Spread(double from, double to)
        {
            int count = _bounds.Length - 1;
            double[] shares = new double[count];
            double low = SimMath.Clamp(from, _bounds[0], _bounds[count]);
            double high = SimMath.Clamp(to, _bounds[0], _bounds[count]);
            if (high - low <= 0.0)
            {
                int station = 0;
                while (station < count - 1 && _bounds[station + 1] <= low)
                {
                    station += 1;
                }

                shares[station] = 1.0;
                return shares;
            }

            for (int station = 0; station < count; station++)
            {
                double overlap = SimMath.Min(high, _bounds[station + 1]) - SimMath.Max(low, _bounds[station]);
                if (overlap > 0.0)
                {
                    shares[station] = overlap / (high - low);
                }
            }

            return shares;
        }
    }
}

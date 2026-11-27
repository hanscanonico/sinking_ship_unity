using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Her lights and pumps (§5b.1, "Things that give way"; step 10 of the physics): her
    /// generator runs while the water over its foot is under the depth that drowns it — for
    /// good once it is not — and she lists and trims within what machinery tolerates; past
    /// either limit it stops, and runs again only once she is back recovers_deg within both
    /// (the hysteresis). While it does not run her emergency power lights the cells it names
    /// for its minutes, then nothing does. A cell's lights burn while what powers them runs
    /// and its water has not reached its lamps, lamp_drop under its ceiling's middle — once it
    /// has, they are out for good. Her pumps lift water out of their cells to the sea while
    /// the generator runs. Without a generator she is lit throughout. Heights along the
    /// world's up from her origin, as the stepper's heads; list and trim as sines read off
    /// her rotation (R21). Only +, −, ×, ÷ and square roots on 64-bit floats run here (D4).
    /// </summary>
    public sealed class ShipPower
    {
        /// <summary>What lights her: nothing, her emergency power, or her generator.</summary>
        public enum Power
        {
            Dark,
            Emergency,
            Main,
        }

        private readonly bool _on;
        private readonly ShipFitting? _generator;

        /// <summary>
        /// The generator's cell; the sines of its list and trim limits, and of each less its
        /// margin; the seconds its emergency power lasts.
        /// </summary>
        private readonly int _cell = -1;
        private readonly double _list;
        private readonly double _trim;
        private readonly double _backList;
        private readonly double _backTrim;
        private readonly double _emergency = 0.0;

        /// <summary>
        /// Whether boilers raise her generator's steam; and per one aboard, its cell and its
        /// floor's middle, x, y, z.
        /// </summary>
        private readonly bool _steamed = false;
        private readonly int[] _boilers;
        private readonly double[] _floors;

        /// <summary>
        /// Per cell: its lamps' place, x, y, z — NaN for a cell without any — and 1 where her
        /// emergency power lights it.
        /// </summary>
        private readonly double[] _lamps;
        private readonly byte[] _emergencyCells;

        /// <summary>Per pump: its cell and the water it lifts a second.</summary>
        private readonly double[] _pumps;

        /// <summary>The power of a structure under the sea's constants: on only with the failures stage.</summary>
        public ShipPower(ShipStructure structure, SeaPhysics sea)
        {
            _on = sea.Failures;
            List<int> boilers = new List<int>();
            List<double> floors = new List<double>();
            List<double> pumps = new List<double>();
            _lamps = new double[structure.Cells.Count * 3];
            for (int index = 0; index < structure.Cells.Count; index++)
            {
                FloodCell cell = structure.Cells[index];
                Vec3 middle = (cell.Low + cell.High) * 0.5;
                bool lit = cell.Rooms.Count != 0;
                _lamps[index * 3] = lit ? middle.X : double.NaN;
                _lamps[(index * 3) + 1] = lit ? cell.High.Y - sea.LampDrop : double.NaN;
                _lamps[(index * 3) + 2] = lit ? middle.Z : double.NaN;
            }

            _emergencyCells = new byte[structure.Cells.Count];
            if (_on)
            {
                foreach (ShipFitting fitting in structure.Fittings)
                {
                    if (fitting.Kind == ShipFitting.FittingKind.Pump)
                    {
                        pumps.Add(structure.CellNamed(fitting.Cell));
                        pumps.Add(fitting.Rate);
                    }

                    if (fitting.Kind != ShipFitting.FittingKind.Generator || _generator != null)
                    {
                        continue;
                    }

                    _generator = fitting;
                    _cell = structure.CellNamed(fitting.Cell);
                    _list = Attitude.SineOfDegrees(fitting.ListLimitDeg);
                    _trim = Attitude.SineOfDegrees(fitting.TrimLimitDeg);
                    _backList = Attitude.SineOfDegrees(fitting.ListLimitDeg - fitting.RecoversDeg);
                    _backTrim = Attitude.SineOfDegrees(fitting.TrimLimitDeg - fitting.RecoversDeg);
                    _emergency = fitting.EmergencyMinutes * 60.0;
                    foreach (string named in fitting.EmergencyCells)
                    {
                        _emergencyCells[structure.CellNamed(named)] = 1;
                    }

                    _steamed = fitting.BoilerCells.Count != 0;
                    foreach (string named in fitting.BoilerCells)
                    {
                        int boiler = structure.CellNamed(named);
                        if (boiler < 0)
                        {
                            continue;
                        }

                        FloodCell cell = structure.Cells[boiler];
                        boilers.Add(boiler);
                        floors.Add((cell.Low.X + cell.High.X) * 0.5);
                        floors.Add(cell.Low.Y);
                        floors.Add((cell.Low.Z + cell.High.Z) * 0.5);
                    }
                }
            }

            _boilers = boilers.ToArray();
            _floors = floors.ToArray();
            _pumps = pumps.ToArray();
        }

        /// <summary>Her generator, or null.</summary>
        public ShipFitting? Generator()
        {
            return _generator;
        }

        /// <summary>
        /// A state at the hit: her generator running, her emergency power full, every
        /// cell's lamps dry and lit.
        /// </summary>
        public void Start(FloodState state)
        {
            state.Power = (int)Power.Main;
            state.Drowned = false;
            state.Battery = _emergency;
            state.Shorted = new byte[_lamps.Length / 3];
            Light(state);
        }

        /// <summary>
        /// Follows a state stepped seconds to the next: the generator drowned
        /// once the water over its foot reaches its depth; stopped past a limit and running
        /// again back within its margins; the emergency power's minutes spent while the
        /// generator does not run — under none once they are; each cell's lamps out once its
        /// water reaches them.
        /// </summary>
        public void Follow(FloodState state, FloodState next, double seconds)
        {
            if (_generator == null)
            {
                Light(next);
                return;
            }

            if (state.Power != (int)Power.Main)
            {
                next.Battery = state.Battery - seconds;
            }

            double[] gaps = GapsOf(next);
            next.Drowned = next.Drowned || gaps[0] <= SinkFailures.Reached;
            bool running = state.Power == (int)Power.Main;
            if (running)
            {
                running = SimMath.Min(gaps[1], gaps[2]) > SinkFailures.Reached;
            }
            else
            {
                running = gaps[3] <= SinkFailures.Reached;
            }

            if (next.Drowned || !running)
            {
                next.Power = next.Battery > SinkFailures.Reached ? (int)Power.Emergency : (int)Power.Dark;
            }
            else
            {
                next.Power = (int)Power.Main;
            }

            Light(next);
        }

        /// <summary>
        /// How far a state stands from each threshold of her power — the water drowning
        /// her generator, in metres; her list and her trim stopping it and her coming back
        /// within its margins, as sines; her emergency power running out, in seconds — under 0
        /// past it, infinity for none to come. These gate her pumps, so the bake lands a step on
        /// each; her lamps do not (LampGaps).
        /// </summary>
        public double[] Gaps(FloodState state)
        {
            double[] found =
            {
                double.PositiveInfinity,
                double.PositiveInfinity,
                double.PositiveInfinity,
                double.PositiveInfinity,
                double.PositiveInfinity,
            };
            if (_generator != null)
            {
                double[] gapsNow = GapsOf(state);
                for (int at = 0; at < 4; at++)
                {
                    found[at] = gapsNow[at];
                }

                found[4] = state.Power != (int)Power.Main ? state.Battery : double.PositiveInfinity;
            }

            return found;
        }

        /// <summary>
        /// Per cell of a state, how far its water stands under its lamps, in metres: under
        /// 0 past them, infinity for a cell without any. Lamps only light her and never move the
        /// physics, so no step lands on them (#112): the bake reads these only to place a
        /// cell's short inside the step that reached it.
        /// </summary>
        public double[] LampGaps(FloodState state)
        {
            double[] found = new double[state.Shorted.Length];
            double[] up = Attitude.Up(state.Rotation);
            for (int cell = 0; cell < state.Shorted.Length; cell++)
            {
                int lamp = cell * 3;
                if (double.IsNaN(_lamps[lamp]))
                {
                    found[cell] = double.PositiveInfinity;
                    continue;
                }

                double height = (up[0] * _lamps[lamp]) + (up[1] * _lamps[lamp + 1]) + (up[2] * _lamps[lamp + 2]);
                found[cell] = height - state.Heads[cell];
            }

            return found;
        }

        /// <summary>
        /// Her pumps' cells and rates, cell then rate, while her generator runs at
        /// a state; none while it does not.
        /// </summary>
        public double[] Pumping(FloodState state)
        {
            return state.Power == (int)Power.Main ? _pumps : Array.Empty<double>();
        }

        /// <summary>
        /// How far a state stands from drowning her generator, from stopping it by her
        /// list and her trim, and from her being back within its margins (under 0 once she is):
        /// her list and trim as sines, so past her beam ends or on end — her up turned under
        /// the world's level — she stands past every limit. The Godot game's _gaps.
        /// </summary>
        private double[] GapsOf(FloodState state)
        {
            double[] rotation = state.Rotation;
            Vec3 foundation = _generator!.Base;
            double foot = (rotation[3] * foundation.X) + (rotation[4] * foundation.Y) + (rotation[5] * foundation.Z);
            double list = SimMath.Abs(rotation[7]);
            double trim = SimMath.Abs(rotation[3]);
            double upright = rotation[4];
            double drowning = foot + _generator.DrownsAt - state.Heads[_cell];
            if (_steamed)
            {
                // Her driest boiler room's furnaces: a metre under them when none is aboard.
                double steam = -1.0;
                for (int at = 0; at < _boilers.Length; at++)
                {
                    double floorAt =
                        (rotation[3] * _floors[at * 3])
                        + (rotation[4] * _floors[(at * 3) + 1])
                        + (rotation[5] * _floors[(at * 3) + 2]);
                    steam = SimMath.Max(steam, floorAt + _generator.DrownsAt - state.Heads[_boilers[at]]);
                }

                drowning = SimMath.Min(drowning, steam);
            }

            return new double[]
            {
                drowning,
                SimMath.Min(_list - list, upright),
                SimMath.Min(_trim - trim, upright),
                SimMath.Max(SimMath.Max(list - _backList, trim - _backTrim), -upright),
            };
        }

        /// <summary>
        /// Each cell's lamps of a state out once its water reaches them, then what lights
        /// each: its power, while its lamps burn — the emergency power only where it reaches.
        /// </summary>
        private void Light(FloodState state)
        {
            int cells = state.Shorted.Length;
            if (state.Lit.Length != cells)
            {
                byte[] lit = new byte[cells];
                Array.Copy(state.Lit, lit, SimMath.Min(state.Lit.Length, cells));
                state.Lit = lit;
            }

            double[] up = Attitude.Up(state.Rotation);
            for (int cell = 0; cell < cells; cell++)
            {
                int lamp = cell * 3;
                if (double.IsNaN(_lamps[lamp]))
                {
                    state.Lit[cell] = (byte)Power.Dark;
                    continue;
                }

                double height = (up[0] * _lamps[lamp]) + (up[1] * _lamps[lamp + 1]) + (up[2] * _lamps[lamp + 2]);
                if (_on && state.Heads[cell] >= height - SinkFailures.Reached)
                {
                    state.Shorted[cell] = 1;
                }

                int power = state.Power;
                if (power == (int)Power.Emergency && _emergencyCells[cell] == 0)
                {
                    power = (int)Power.Dark;
                }

                state.Lit[cell] = state.Shorted[cell] == 1 ? (byte)Power.Dark : (byte)power;
            }
        }
    }
}

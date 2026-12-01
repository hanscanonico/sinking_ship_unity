using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// How wet her plating is over the sea: the dark band a hull afloat shows just over where
    /// the sea meets her. Each side of her drawn shell is a grid of patches, Column along her by
    /// Row up her side, keel to sheer; a patch the sea stands within Reach of — its lap at her
    /// plating — is wet, and dries over DrySeconds once the sea has drawn down off it, so the
    /// band follows her draft, her heel and her trim, and a side she lifts out of the sea shows
    /// its plating wet and drying slowly. Read off the schedule's pose by the match's ticks, as
    /// DeckWetness is, a share of her length each tick; once her hull has parted, each patch as
    /// the piece of her it is on stands (FxPieces). Presentation only: nothing it does reaches
    /// the sim.
    /// </summary>
    public sealed class HullWetness
    {
        /// <summary>A patch: how long along her, how high up her side, in metres.</summary>
        public const double Column = 0.5;
        public const double Row = 0.1;

        /// <summary>How far over the sea's face its lap wets her plating, in metres.</summary>
        public const double Reach = 0.6;

        /// <summary>How long plating the sea has left takes to dry, in seconds: painted steel in the sea air, slower than a deck's planks.</summary>
        public const double DrySeconds = 150.0;

        /// <summary>The steps wetness is told in, so drying plating changes its picture seldom.</summary>
        public const int Levels = 15;

        /// <summary>How many of her columns are looked at a tick, at least: each is looked at again within Round ticks.</summary>
        public const int ColumnsPerTick = 48;
        public const int Round = 10;

        /// <summary>One side of her: 1 starboard, -1 port; per patch, column by column up her side, how wet it shows.</summary>
        public sealed class Side
        {
            public int Way;

            /// <summary>Per column, how far out her shell stands at her waterline as built: where the sea meets her.</summary>
            public double[] Out = Array.Empty<double>();

            /// <summary>Per column, the highest row the sea is within Reach of now, -1 for none.</summary>
            public int[] Sea = Array.Empty<int>();

            /// <summary>Per column, the highest row ever wet: drying is looked for no higher.</summary>
            public int[] Highest = Array.Empty<int>();

            /// <summary>Per patch (column * Rows + row), the tick it was last wet, -1 for never.</summary>
            public int[] WetAt = Array.Empty<int>();

            /// <summary>Per patch, how wet it shows, in Levels.</summary>
            public byte[] Shown = Array.Empty<byte>();

            public bool Changed;
        }

        private readonly SinkSchedule _schedule;
        private readonly Side[] _sides;
        private int _next;

        /// <summary>Over the drawn shell of a ship (none for a ship with no shell to wet).</summary>
        public HullWetness(ShipLayout layout, SinkSchedule schedule)
        {
            _schedule = schedule;
            ShipStructure? structure = layout.Structure;
            if (structure == null || structure.Sections.Count < 2)
            {
                _sides = Array.Empty<Side>();
                return;
            }

            HullShape shell = new HullShape(structure);
            Aft = shell.Stations[0];
            Fore = shell.Stations[shell.Stations.Count - 1];
            Bottom = double.PositiveInfinity;
            Top = double.NegativeInfinity;
            foreach (System.Collections.Generic.List<Vec2[]> lines in shell.Lines)
            {
                foreach (Vec2[] line in lines)
                {
                    foreach (Vec2 point in line)
                    {
                        Bottom = Math.Min(Bottom, point.Y);
                        Top = Math.Max(Top, point.Y);
                    }
                }
            }

            Columns = Math.Max(1, (int)Math.Ceiling((Fore - Aft) / Column));
            Rows = Math.Max(1, (int)Math.Ceiling((Top - Bottom) / Row));
            _sides = new[] { Make(shell, structure, 1), Make(shell, structure, -1) };
        }

        /// <summary>Where along her the grid starts and ends, and how high it reaches, ship space.</summary>
        public double Aft { get; }

        public double Fore { get; }

        public double Bottom { get; }

        public double Top { get; }

        public int Columns { get; }

        public int Rows { get; }

        /// <summary>Starboard, then port; none for a ship with no shell.</summary>
        public System.Collections.Generic.IReadOnlyList<Side> Sides => _sides;

        private Side Make(HullShape shell, ShipStructure structure, int way)
        {
            Side side = new Side
            {
                Way = way,
                Out = new double[Columns],
                Sea = new int[Columns],
                Highest = new int[Columns],
                WetAt = new int[Columns * Rows],
                Shown = new byte[Columns * Rows],
                Changed = true,
            };
            for (int column = 0; column < Columns; column++)
            {
                double breadth = shell.Breadth(X(column), structure.WaterlineY, way);
                side.Out[column] = way * (double.IsNaN(breadth) ? 0.0 : breadth);
                side.Sea[column] = -1;
                side.Highest[column] = -1;
            }

            for (int index = 0; index < side.WetAt.Length; index++)
            {
                side.WetAt[index] = -1;
            }

            return side;
        }

        /// <summary>The middle of a column along her, ship space.</summary>
        public double X(int column)
        {
            return Aft + ((column + 0.5) * Column);
        }

        /// <summary>The row a height up her side is in, as far as -1 under her keel and Rows over her sheer.</summary>
        public int RowOf(double y)
        {
            return (int)Math.Max(-1.0, Math.Min(Rows, Math.Floor((y - Bottom) / Row)));
        }

        /// <summary>How wet a patch last wet at one tick is at another, in Levels steps: Levels soaked, 0 dry.</summary>
        public static byte Level(int wetAt, int tick)
        {
            if (wetAt < 0)
            {
                return 0;
            }

            double dried = (tick - wetAt) / (DrySeconds * Ticks.Rate);
            return (byte)Math.Max(0, Math.Min(Levels, (int)Math.Ceiling((1.0 - dried) * Levels)));
        }

        /// <summary>The match at a tick: a share of her columns looked at again, each patch the sea is within Reach of wet, the rest drying.</summary>
        public void Step(int tick)
        {
            if (_sides.Length == 0)
            {
                return;
            }

            ShipPose pose = _schedule.PoseAt(tick);
            int looked = Math.Max(ColumnsPerTick, (Columns + Round - 1) / Round);
            for (int count = 0; count < looked && count < Columns; count++)
            {
                int column = _next;
                _next = (_next + 1) % Columns;
                foreach (Side side in _sides)
                {
                    Look(side, column, pose, tick);
                }
            }
        }

        private void Look(Side side, int column, ShipPose pose, int tick)
        {
            // The sea's face where it meets her side at this column, in the space of the piece
            // of her the column is on, and its lap over it.
            Vec3 at = new Vec3(X(column), 0.0, side.Out[column]);
            ShipPose on = FxPieces.At(_schedule, pose, at);
            int sea = Math.Min(Rows - 1, RowOf(on.HeightOf(0.0, at) + Reach));
            int was = side.Sea[column];
            int first = column * Rows;

            // What the sea has drawn down off was last wet now.
            for (int row = sea + 1; row <= was; row++)
            {
                side.WetAt[first + row] = tick;
            }

            side.Sea[column] = sea;
            side.Highest[column] = Math.Max(side.Highest[column], sea);
            for (int row = 0; row <= side.Highest[column]; row++)
            {
                byte level = row <= sea ? (byte)Levels : Level(side.WetAt[first + row], tick);
                if (level != side.Shown[first + row])
                {
                    side.Shown[first + row] = level;
                    side.Changed = true;
                }
            }
        }

        /// <summary>Her plating dry again: a replay sought.</summary>
        public void Clear()
        {
            foreach (Side side in _sides)
            {
                for (int column = 0; column < Columns; column++)
                {
                    side.Sea[column] = -1;
                    side.Highest[column] = -1;
                }

                for (int index = 0; index < side.WetAt.Length; index++)
                {
                    side.WetAt[index] = -1;
                    side.Shown[index] = 0;
                }

                side.Changed = true;
            }
        }
    }
}

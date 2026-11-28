using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Points of her that never move in her (D6) — a doorway's ends, a room's middle, a
    /// floor's corners — asked about the water of pose after pose, as a walk graph asks it
    /// of every tick's (D7): the cell of a pose's CellMap each lies in, and the cells under
    /// it down to the sea (CellMap.CellsUnder), found once for that CellMap; and all their
    /// heights in the world under a pose worked out at once, the pose's transform taking
    /// every one together — the same arithmetic as one at a time. The answers are those
    /// ShipPose.WorldHeight, Surfaces.Wet and ShipPose.AboveWater give for each point,
    /// without looking for a cell or a height again.
    ///
    /// The Godot game hands the loops over every point to its extension where that is
    /// loaded; here they run as written, the only path.
    /// </summary>
    public sealed class StillPoints
    {
        private readonly Vec3[] _points;

        /// <summary>The CellMap the cells below were found in, and whether they have been yet.</summary>
        private CellMap? _map;
        private bool _located = false;
        private bool _chained = false;

        /// <summary>
        /// Per point, its cell (CellMap.None outside her, or for a pose that keeps no cells),
        /// and the point straight down on that cell's floor (the point itself outside her).
        /// </summary>
        private int[] _cells = Array.Empty<int>();
        private Vec3[] _ownFloors = Array.Empty<Vec3>();

        /// <summary>
        /// Per point, from _chainFrom[point] to _chainFrom[point + 1], the cells under it and
        /// the points of their floors under it.
        /// </summary>
        private readonly List<int> _chainFrom = new List<int>();
        private readonly List<int> _chainCells = new List<int>();
        private readonly List<Vec3> _chainPoints = new List<Vec3>();

        /// <summary>
        /// The pose read, and the points and their floors as it sets them in the world: empty
        /// until a height of them is first asked.
        /// </summary>
        private ShipPose? _pose;
        private Vec3[] _world = Array.Empty<Vec3>();
        private Vec3[] _worldFloors = Array.Empty<Vec3>();
        private bool _floorsSet = false;
        private Vec3[] _worldOwnFloors = Array.Empty<Vec3>();

        public StillPoints(Vec3[] points)
        {
            _points = points;
        }

        public int Size()
        {
            return _points.Length;
        }

        /// <summary>A point, ship-local.</summary>
        public Vec3 Point(int index)
        {
            return _points[index];
        }

        /// <summary>
        /// Answers for a pose from now on: a pose is a value, so the same one keeps its
        /// answers.
        /// </summary>
        public void Read(ShipPose pose)
        {
            if (ReferenceEquals(pose, _pose))
            {
                return;
            }

            _pose = pose;
            _world = Array.Empty<Vec3>();
            _worldFloors = Array.Empty<Vec3>();
            _floorsSet = false;
            _worldOwnFloors = Array.Empty<Vec3>();
            if (!ReferenceEquals(pose.Cells, _map))
            {
                _map = pose.Cells;
                _located = false;
                _chained = false;
            }
        }

        /// <summary>
        /// How high a point stands in the world under the pose read (ShipPose.WorldHeight).
        /// </summary>
        public double WorldHeight(int index)
        {
            if (_world.Length == 0)
            {
                _world = Set(_points);
            }

            return _world[index].Y;
        }

        /// <summary>The cell a point lies in by the cell map of the pose read (CellMap.CellAt).</summary>
        public int Cell(int index)
        {
            if (!_located)
            {
                Locate();
            }

            return _cells[index];
        }

        /// <summary>
        /// Every point's cell by the cell map of the pose read, as Cell() has them one by one:
        /// for a caller that asks of them all.
        /// </summary>
        public int[] Cells()
        {
            if (!_located)
            {
                Locate();
            }

            return _cells;
        }

        /// <summary>
        /// Every point as the pose read sets it in the world, whose y WorldHeight reads: for a
        /// caller that asks of them all.
        /// </summary>
        public Vec3[] WorldPoints()
        {
            if (_world.Length == 0)
            {
                _world = Set(_points);
            }

            return _world;
        }

        /// <summary>Whether a point is under the water of the pose read (Surfaces.Wet).</summary>
        public bool Wet(int index)
        {
            if (!_located)
            {
                Locate();
            }

            return _pose!.WetAt(_points[index], WorldHeight(index), _cells[index]);
        }

        /// <summary>
        /// Per point, 1 where it is under the water of the pose read (Wet): every point at
        /// once, for a caller that asks of them all — those over every water there is passed
        /// over without asking their cells, the rest judged as ShipPose.WetAt judges them, their
        /// floors' heights worked out together.
        /// </summary>
        public byte[] WetAll()
        {
            if (!_located)
            {
                Locate();
            }

            if (_world.Length == 0)
            {
                _world = Set(_points);
            }

            double highest = _pose!.HighestWater();
            double[] levels = _pose.Levels;

            // A pose that keeps no cells has her inside the sea's water, as CellAt says.
            bool keeps = levels.Length != 0;
            if (keeps && _worldOwnFloors.Length == 0)
            {
                _worldOwnFloors = Set(_ownFloors);
            }

            byte[] found = new byte[_points.Length];
            for (int index = 0; index < _points.Length; index++)
            {
                double height = _world[index].Y;
                if (height >= highest)
                {
                    continue;
                }

                int cell = keeps ? _cells[index] : CellMap.None;
                if (cell == CellMap.None)
                {
                    found[index] = (byte)(height < 0.0 ? 1 : 0);
                    continue;
                }

                double level = levels[cell];
                if (height < level && level > _worldOwnFloors[index].Y + CellMap.Dry)
                {
                    found[index] = 1;
                }
            }

            return Unreached(found);
        }

        /// <summary>
        /// found (WetAll) with every point its cell's water has not yet run to dry
        /// (ShipPose.Reached): as found, while no cell is spreading.
        /// </summary>
        private byte[] Unreached(byte[] found)
        {
            if (_pose!.Spreading.Length == 0)
            {
                return found;
            }

            for (int index = 0; index < found.Length; index++)
            {
                if (found[index] == 1 && _cells[index] != CellMap.None)
                {
                    if (!_pose.Reached(_cells[index], _points[index]))
                    {
                        found[index] = 0;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// How far a point stands above the water under it under the pose read
        /// (ShipPose.AboveWater).
        /// </summary>
        public double AboveWater(int index)
        {
            if (!_chained)
            {
                Chain();
            }

            if (!_floorsSet)
            {
                _worldFloors = Set(_chainPoints.ToArray());
                _floorsSet = true;
            }

            return _pose!.AboveWaterSeen(
                WorldHeight(index), _chainCells, _worldFloors, _chainFrom[index], _chainFrom[index + 1]);
        }

        /// <summary>
        /// Per group of points — from groups[group] to groups[group + 1] — the
        /// least of their AboveWater, infinity for none.
        /// </summary>
        public double[] LowestOf(int[] groups)
        {
            if (!_chained)
            {
                Chain();
            }

            if (!_floorsSet)
            {
                _worldFloors = Set(_chainPoints.ToArray());
                _floorsSet = true;
            }

            if (_world.Length == 0)
            {
                _world = Set(_points);
            }

            double[] lowest = new double[SimMath.Max(groups.Length - 1, 0)];
            for (int group = 0; group < lowest.Length; group++)
            {
                lowest[group] = double.PositiveInfinity;
                for (int index = groups[group]; index < groups[group + 1]; index++)
                {
                    lowest[group] = SimMath.Min(lowest[group], AboveWater(index));
                }
            }

            return lowest;
        }

        /// <summary>Every point set in the world under the pose read.</summary>
        public Vec3[] WorldAll()
        {
            if (_world.Length == 0)
            {
                _world = Set(_points);
            }

            return _world;
        }

        /// <summary>Some points as the pose read sets them in the world, each as one alone is set.</summary>
        private Vec3[] Set(Vec3[] points)
        {
            Vec3[] world = new Vec3[points.Length];
            Transform3D transform = _pose!.Transform;
            for (int index = 0; index < points.Length; index++)
            {
                world[index] = transform * points[index];
            }

            return world;
        }

        private void Locate()
        {
            _cells = new int[_points.Length];
            _ownFloors = new Vec3[_points.Length];
            for (int index = 0; index < _points.Length; index++)
            {
                Vec3 at = _points[index];
                // The cell the Godot game's 32-bit point lies in: a room's middle on its floor, at
                // the very height her cell's floor is drawn at, stands a hair inside that cell
                // there and in the one under it as a double (test_walk_graph's crawl space).
                int cell = _map == null ? CellMap.None : _map.CellAt(at.Held());
                _cells[index] = cell;
                _ownFloors[index] = cell == CellMap.None ? at : new Vec3(at.X, _map!.FloorOf(cell), at.Z);
            }

            _located = true;
            _worldOwnFloors = Array.Empty<Vec3>();
        }

        private void Chain()
        {
            _chainFrom.Clear();
            _chainCells.Clear();
            _chainPoints.Clear();

            // A point met again — a corner rooms share — has the cells found for it first.
            Dictionary<Vec3, List<int>> found = new Dictionary<Vec3, List<int>>();
            foreach (Vec3 at in _points)
            {
                _chainFrom.Add(_chainCells.Count);
                if (_map == null)
                {
                    continue;
                }

                if (!found.TryGetValue(at, out List<int>? under))
                {
                    under = _map.CellsUnder(at);
                    found[at] = under;
                }

                foreach (int cell in under)
                {
                    _chainCells.Add(cell);
                    _chainPoints.Add(new Vec3(at.X, _map.FloorOf(cell), at.Z));
                }
            }

            _chainFrom.Add(_chainCells.Count);
            _chained = true;
            _floorsSet = false;
        }
    }
}

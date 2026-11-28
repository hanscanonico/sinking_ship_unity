using System;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The water inside her, from the sim and nothing else (D7): each cell's at the world
    /// height the pose has for it (ShipPose.Levels), a flat sheet level with the world
    /// however she lies, cut to the cell's box — where the level stands between its floor
    /// and its ceiling — and to her shell. Crude: one sheet a cell, seen from above only; no
    /// first water running across a floor (WaterFronts), no pour through an opening, and a
    /// cell full to its ceiling shows nothing of its own.
    /// </summary>
    public sealed class InnerWater
    {
        /// <summary>How long a strip of a cell's sheet is, along her.</summary>
        public const double Step = 0.5;

        /// <summary>How far inside her shell a sheet stops.</summary>
        public const double Inset = 0.03;

        public readonly Mesh Mesh = new Mesh { name = "inner water" };

        private readonly ShipStructure _structure;
        private readonly CellMap _cells;
        private readonly MeshBuilder _builder = new MeshBuilder(1);

        public InnerWater(ShipStructure structure)
        {
            _structure = structure;
            _cells = new CellMap(structure);
            Mesh.MarkDynamic();
        }

        /// <summary>
        /// Draws every cell's water at its level — the world heights a pose has, one per cell —
        /// in the space of a ship standing at a place in the world.
        /// </summary>
        public void Show(double[] levels, Vector3 shipPosition, Quaternion shipRotation)
        {
            _builder.Clear();

            // The world's up in her space: a point of hers stands at the height up·p + her origin's.
            Vector3 up = Quaternion.Inverse(shipRotation) * Vector3.up;
            if (up.y > 0.05f)
            {
                for (int cell = 0; cell < _cells.Count() && cell < levels.Length; cell++)
                {
                    Sheet(cell, levels[cell] - shipPosition.y, up);
                }
            }

            _builder.Into(Mesh);
        }

        /// <summary>One cell's sheet: strips along her, each from where the water meets one side of the cell to the other.</summary>
        private void Sheet(int cell, double level, Vector3 up)
        {
            Core.Aabb box = _cells.BoxOf(cell);
            double floor = box.Position.Y + CellMap.Dry;
            double ceiling = box.End.Y;
            int strips = Math.Max(1, (int)Math.Ceiling(box.Size.X / Step));
            bool joined = false;
            Vector3 beforePort = Vector3.zero;
            Vector3 beforeStarboard = Vector3.zero;
            for (int strip = 0; strip <= strips; strip++)
            {
                double bow = box.Position.X + (box.Size.X * strip / strips);

                // Her local height of the water over (bow, z): rest + slope·z.
                double rest = (level - (up.z * bow)) / up.y;
                double slope = -up.x / up.y;
                double port = box.Position.Z;
                double starboard = box.End.Z;
                bool wet = true;
                if (Math.Abs(slope) < 1e-6)
                {
                    wet = rest > floor && rest < ceiling;
                }
                else
                {
                    double atFloor = (floor - rest) / slope;
                    double atCeiling = (ceiling - rest) / slope;
                    port = Math.Max(port, Math.Min(atFloor, atCeiling));
                    starboard = Math.Min(starboard, Math.Max(atFloor, atCeiling));
                }

                if (wet)
                {
                    double height = rest + (slope * (port + starboard) * 0.5);
                    double shellPort = _structure.HalfBreadth(bow, height, -1);
                    double shellStarboard = _structure.HalfBreadth(bow, height, 1);
                    if (shellPort > 0.0)
                    {
                        port = Math.Max(port, Inset - shellPort);
                    }

                    if (shellStarboard > 0.0)
                    {
                        starboard = Math.Min(starboard, shellStarboard - Inset);
                    }

                    wet = starboard - port > Inset;
                }

                if (!wet)
                {
                    joined = false;
                    continue;
                }

                Vector3 nowPort = Axes.Point(bow, rest + (slope * port), port);
                Vector3 nowStarboard = Axes.Point(bow, rest + (slope * starboard), starboard);
                if (joined)
                {
                    _builder.Quad(0, beforePort, beforeStarboard, nowStarboard, nowPort, up);
                }

                joined = true;
                beforePort = nowPort;
                beforeStarboard = nowStarboard;
            }
        }
    }
}

using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Godot tests' fixture tests/fixtures/held_pose.gd. A sinking held at one pose, for
    /// the suites that try rules against the water and air in a ship's cells (SH29's swimming
    /// and bots) without a bake: the steamer level, sunk so far, some of her cells holding
    /// water and some of those a pocket over it, every other cell dry. Test data, never a
    /// match's: a match's pose is its bake's (D7).
    /// </summary>
    public sealed class HeldPose : SinkSchedule
    {
        private readonly ShipPose _held;

        public HeldPose(ShipPose pose)
            : base(TestData.Calm(), 0.0, new SimRng())
        {
            _held = pose;
        }

        protected override ShipPose Posed(int tick)
        {
            return _held;
        }

        /// <summary>A match's sinking held at a pose, its surfaces honouring it.</summary>
        public static void Hold(MatchSim matchSim, ShipPose pose)
        {
            matchSim.Schedule = new HeldPose(pose);
            matchSim.Surfaces.Honour(pose);
        }

        /// <summary>
        /// A layout level, sunk until the sea stands so many metres over her main deck: each
        /// cell named in the waters holds water up to the ship-local height its entry gives
        /// first, and with a second, a pocket over it whose air stands that many metres of sea
        /// over the atmosphere's; every other cell is dry.
        /// </summary>
        public static ShipPose Flooded(ShipLayout layout, double sea, Dictionary<string, double[]> waters)
        {
            double origin = -sea;
            ShipPose pose = new ShipPose(
                layout.Freeboard + sea, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, origin, 0.0).Held()));
            ShipStructure structure = layout.Structure!;
            SeaPhysics physics = TestData.Sea();
            double atmosphere = physics.AirPressure / (physics.SeaDensity * physics.Gravity);
            pose.Cells = new CellMap(structure);
            List<double> levels = new List<double>();
            List<double> pockets = new List<double>();
            foreach (FloodCell cell in structure.Cells)
            {
                if (!waters.TryGetValue(cell.Name, out double[]? water))
                {
                    water = new[] { cell.Low.Y };
                }

                levels.Add(water[0] + origin);
                pockets.Add(water.Length > 1 ? atmosphere + water[1] : 0.0);
            }

            pose.Levels = levels.ToArray();
            pose.Pockets = pockets.ToArray();
            return pose;
        }
    }
}

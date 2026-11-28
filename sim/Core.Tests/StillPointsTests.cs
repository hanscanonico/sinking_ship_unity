using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_still_points.gd, test for test. StillPoints
    /// answers for every point of her what ShipPose and Surfaces answer for it (D7): its
    /// height in the world, whether it is wet and how far it stands above its water, pose after
    /// pose — level and heeled, dry, flooded and with no cells at all — and again for a pose
    /// it read before, or one with another CellMap.
    /// </summary>
    public class StillPointsTests
    {
        /// <summary>
        /// Points through the steamer and round her, a metre apart along, half a metre up and
        /// across: in her cells, on their floors and ceilings, and out in the sea.
        /// </summary>
        private static Vec3[] Points()
        {
            List<Vec3> points = new List<Vec3>();
            for (int along = 0; along < 44; along++)
            {
                for (int up = 0; up < 28; up++)
                {
                    for (int across = 0; across < 26; across++)
                    {
                        points.Add(new Vec3(-21.5 + along, -6.5 + (up * 0.5), -6.5 + (across * 0.5)));
                    }
                }
            }

            return points.ToArray();
        }

        /// <summary>A turn with every number of it the 32-bit float a Godot Basis keeps.</summary>
        private static Basis Held(Basis turn)
        {
            return new Basis(turn.Row0.Held(), turn.Row1.Held(), turn.Row2.Held());
        }

        /// <summary>
        /// Godot's Basis.from_euler(Vector3(x, 0, z)): the turn about z, then the one about x.
        /// </summary>
        private static Basis Turn(double xRad, double zRad)
        {
            return Held(new Basis(Vec3.Right, xRad) * new Basis(new Vec3(0.0, 0.0, 1.0), zRad));
        }

        /// <summary>
        /// The steamer's cells flooded in turn to their middles and a hand over their floors,
        /// the sea so many metres over her main deck, the pose turned by a heel and a trim
        /// about her middle.
        /// </summary>
        private static ShipPose Pose(ShipLayout layout, double sea, double heelDeg, double trimDeg)
        {
            Dictionary<string, double[]> waters = new Dictionary<string, double[]>();
            ShipStructure structure = layout.Structure!;
            for (int index = 0; index < structure.Cells.Count; index++)
            {
                FloodCell cell = structure.Cells[index];
                if (index % 3 == 0)
                {
                    waters[cell.Name] = new[] { SimMath.Lerp(cell.Low.Y, cell.High.Y, 0.5) };
                }
                else if (index % 3 == 1)
                {
                    waters[cell.Name] = new[] { cell.Low.Y + 0.1 };
                }
            }

            ShipPose held = HeldPose.Flooded(layout, sea, waters);
            Basis turn = Turn(SimMath.DegToRad(heelDeg), SimMath.DegToRad(trimDeg));
            ShipPose pose = new ShipPose(held.Sink, trimDeg, heelDeg, new Transform3D(turn, held.Transform.Origin));
            pose.Cells = held.Cells;
            pose.Levels = held.Levels;
            pose.Pockets = held.Pockets;
            return pose;
        }

        /// <summary>
        /// How many points a StillPoints answers otherwise than a pose and surfaces do, having
        /// read the pose.
        /// </summary>
        private static int Differing(StillPoints still, Vec3[] points, ShipPose pose, Surfaces surfaces)
        {
            still.Read(pose);
            int differing = 0;
            for (int index = 0; index < points.Length; index++)
            {
                Vec3 point = points[index];
                if (still.WorldHeight(index) != pose.WorldHeight(point)
                    || still.Wet(index) != surfaces.Wet(point, pose)
                    || still.AboveWater(index) != pose.AboveWater(point)
                    || (pose.Levels.Length != 0 && still.Cell(index) != pose.CellAt(point)))
                {
                    differing += 1;
                }
            }

            return differing;
        }

        [Test]
        public void EveryPointAnswersAsThePoseAndItsSurfacesDo()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            Vec3[] points = Points();
            StillPoints still = new StillPoints(points);
            ShipPose[] poses =
            {
                HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>()),
                Pose(layout, -2.0, 0.0, 0.0),
                Pose(layout, -1.0, 7.0, -2.5),
                Pose(layout, 0.5, -12.0, 4.0),
            };
            int wet = 0;
            foreach (ShipPose pose in poses)
            {
                Assert.That(Differing(still, points, pose, surfaces), Is.EqualTo(0), "the same answers everywhere");
                for (int index = 0; index < points.Length; index++)
                {
                    wet += still.Wet(index) ? 1 : 0;
                }
            }

            Assert.That(wet, Is.GreaterThan(points.Length / 10), "a fair share of the points are wet");
            Assert.That(Differing(still, points, poses[1], surfaces), Is.EqualTo(0), "and for a pose read again");
        }

        [Test]
        public void APoseWithNoCellsHasHerInTheSea()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Vec3[] points = Points();
            StillPoints still = new StillPoints(points);
            ShipPose pose = new ShipPose(
                0.0, 0.0, 3.0, new Transform3D(Held(new Basis(Vec3.Right, 0.05)), Vec3.Zero));
            Assert.That(
                Differing(still, points, pose, TestData.Surfaces(layout)), Is.EqualTo(0), "the sea's water, as theirs");
        }

        [Test]
        public void AnotherCellMapIsLookedThroughAfresh()
        {
            // A piece of her, or another frame, reads its own CellMap: the points' cells are
            // found again in it, not taken from the last.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            Vec3[] points = Points();
            StillPoints still = new StillPoints(points);
            ShipPose first = Pose(layout, -1.0, 3.0, 1.0);
            Assert.That(Differing(still, points, first, surfaces), Is.EqualTo(0), "in its own cells");
            ShipPose other = Pose(layout, -1.0, 3.0, 1.0);
            other.Cells = new CellMap(layout.Structure!, Held(new Basis(Vec3.Up, SimMath.Pi)));
            Assert.That(Differing(still, points, other, surfaces), Is.EqualTo(0), "and in another's");
        }

        [Test]
        public void EveryPointReadAtOnceIsWetAsEachAskedAlone()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Vec3[] points = Points();
            StillPoints still = new StillPoints(points);
            int wet = 0;
            foreach (ShipPose pose in new[] { Pose(layout, -2.0, 0.0, 0.0), Pose(layout, 0.5, -12.0, 4.0) })
            {
                still.Read(pose);
                byte[] all = still.WetAll();
                int differing = 0;
                for (int index = 0; index < points.Length; index++)
                {
                    differing += (all[index] == 1) != still.Wet(index) ? 1 : 0;
                    wet += all[index];
                }

                Assert.That(differing, Is.EqualTo(0), "every point as asked alone");
            }

            Assert.That(wet, Is.GreaterThan(0), "some of them wet");
        }
    }
}

using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The water inside her as InnerWater draws it while a cell's first water runs across its
    /// floor (FrontMask): only where the sim has it wet (ShipPose.Reached, WaterFronts.Margin),
    /// with a lip of white water at each front's edge.
    /// </summary>
    public class InnerWaterTests
    {
        [Test]
        public void SpansMergeWhereFrontsOverlap()
        {
            List<Vec4> rects = new List<Vec4> { new Vec4(0, 0, 1, 1), new Vec4(0, 1.5, 1, 2), new Vec4(0, 5, 1, 6) };
            List<double> reaches = new List<double> { 0.5, 0.5, 0.25 };
            List<double> spans = new List<double>();
            Assert.That(FrontMask.Spans(rects, reaches, 0.5, spans), Is.EqualTo(2));
            Assert.That(spans, Is.EqualTo(new List<double> { -0.5, 2.5, 4.75, 6.25 }));

            // Out past a rectangle's end its front narrows as a disc does, and is gone past its reach.
            Assert.That(FrontMask.Spans(rects, reaches, 1.3, spans), Is.EqualTo(1));
            Assert.That(spans[0], Is.EqualTo(-0.4).Within(1e-9));
            Assert.That(spans[1], Is.EqualTo(2.4).Within(1e-9));
            Assert.That(FrontMask.Spans(rects, reaches, 1.6, spans), Is.EqualTo(0));

            // A front not yet started holds no water.
            reaches[0] = -1.0;
            reaches[1] = -1.0;
            Assert.That(FrontMask.Spans(rects, reaches, 0.5, spans), Is.EqualTo(1));
        }

        [Test]
        public void ALipIsAFrontsWaterLessTheWaterBehindIt()
        {
            List<double> left = new List<double>();
            Assert.That(FrontMask.Less(new List<double> { 0, 4, 6, 9 }, new List<double> { 1, 2, 3, 7 }, left), Is.EqualTo(3));
            Assert.That(left, Is.EqualTo(new List<double> { 0, 1, 2, 3, 7, 9 }));
            Assert.That(FrontMask.Less(new List<double> { 0, 4 }, new List<double> { -1, 5 }, left), Is.EqualTo(0));
            Assert.That(FrontMask.Less(new List<double> { 0, 4 }, new List<double>(), left), Is.EqualTo(1));
        }

        [Test]
        public void ASpreadingCellIsDrawnOnlyWhereItsFrontsHaveRun()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchConfig config = new MatchChoices().WithSeed("1701").Config(rules)!;
            MatchSim sim = MatchSim.Create(config);
            SinkSchedule schedule = sim.Schedule;
            ShipStructure structure = config.Ship.Structure!;
            InnerWater water = new InnerWater(structure);
            CellMap cells = new CellMap(structure);
            int seen = 0;
            int lips = 0;
            int checkedCount = 0;
            for (int tick = schedule.HitTick() + 1; tick < schedule.HitTick() + (600 * Ticks.Rate) && seen < 40; tick += 5)
            {
                ShipPose pose = schedule.PoseAt(tick);
                if (pose.SpreadCells.Count == 0)
                {
                    continue;
                }

                seen++;
                water.Show(pose.Levels, Axes.Point(pose.Transform.Origin), Axes.Rotation(pose.Transform.Basis), pose, pose, 1.0);

                // Every triangle drawn of a spreading cell lies within a front of it, to a strip's
                // length; a lip's, within its width of the front's edge too.
                Vector3[] corners = water.Mesh.vertices;
                for (int sub = 0; sub < water.Mesh.subMeshCount; sub++)
                {
                    int[] triangles = water.Mesh.GetTriangles(sub);
                    lips += sub == InnerWater.LipPaint ? triangles.Length / 3 : 0;
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 middle = (corners[triangles[t]] + corners[triangles[t + 1]] + corners[triangles[t + 2]]) / 3f;
                        // Asked a little over the sheet: its first water lies a centimetre over the floor, at the cell's edge.
                        Vec3 ship = Axes.ToSim(middle) + new Vec3(0.0, 0.05, 0.0);
                        int cell = cells.CellAt(ship);
                        if (cell >= 0 && cell < pose.Spreading.Length && pose.Spreading[cell] == 1)
                        {
                            checkedCount++;
                            double margin = pose.Fronts!.Margin(cell, ship.X, ship.Z, pose.Reaches);
                            Assert.That(margin, Is.GreaterThan(-InnerWater.Fine), $"tick {tick}, cell {cell}");
                            if (sub == InnerWater.LipPaint)
                            {
                                Assert.That(margin, Is.LessThan(InnerWater.Lip + InnerWater.Fine), $"tick {tick}, cell {cell}");
                            }
                        }
                    }
                }
            }

            Assert.That(lips, Is.GreaterThan(0), "a front's lip is drawn");
            Assert.That(checkedCount, Is.GreaterThan(100), "the water of spreading cells is drawn and held to their fronts");
            Assert.That(seen, Is.GreaterThan(0), "the steamer's water spreads over some floor");
        }
    }
}

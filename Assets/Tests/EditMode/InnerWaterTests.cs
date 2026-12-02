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

        /// <summary>
        /// Her water seen from far off is all drawn the first time, and kept as drawn between
        /// the frames each far cell is drawn again in turn (InnerWater.Every): the same sheets
        /// as drawn with no eye at all while the pose holds.
        /// </summary>
        [Test]
        public void FarWaterIsDrawnInTurnAndKeptBetween()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchConfig config = new MatchChoices().WithSeed("1701").Config(rules)!;
            SinkSchedule schedule = MatchSim.Create(config).Schedule;
            ShipStructure structure = config.Ship.Structure!;
            ShipPose pose = schedule.PoseAt(schedule.HitTick() + (240 * Ticks.Rate));
            Vector3 at = Axes.Point(pose.Transform.Origin);
            Quaternion turn = Axes.Rotation(pose.Transform.Basis);
            InnerWater whole = new InnerWater(structure);
            whole.Show(pose.Levels, at, turn, pose, pose, 1.0);
            Vector3[] drawn = whole.Mesh.vertices;
            Assert.That(drawn.Length, Is.GreaterThan(0), "she has water in her by then");

            InnerWater seen = new InnerWater(structure);
            Vec3 far = new Vec3(1e4, 0.0, 0.0);
            for (int frame = 0; frame < InnerWater.Every * 2; frame++)
            {
                seen.Show(pose.Levels, at, turn, pose, pose, 1.0, double.NaN, far);
                Assert.That(seen.Mesh.vertexCount, Is.EqualTo(drawn.Length), $"frame {frame}");
            }

            // Out of the eye's way, a dry or full cell asks nothing of her shell and draws nothing:
            // the same sheets every way.
            Vector3[] kept = seen.Mesh.vertices;
            for (int corner = 0; corner < drawn.Length; corner++)
            {
                Assert.That(kept[corner], Is.EqualTo(drawn[corner]));
            }
        }

        /// <summary>
        /// Her water stays inside her shell as it is drawn: none of her aft peak's under her
        /// counter, where her data's hull goes on down into the sea and her drawn one does not
        /// (HullShape.Counter).
        /// </summary>
        [Test]
        public void NoWaterStandsPastHerCounter()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("barque")!;
            ShipStructure structure = layout.Structure!;
            HullShape shell = HullShape.Of(layout);
            double[] levels = new double[structure.Cells.Count];
            for (int cell = 0; cell < levels.Length; cell++)
            {
                FloodCell flooded = structure.Cells[cell];
                levels[cell] = flooded.Name == "aft_peak" ? flooded.High.Y - 0.5 : -1000.0;
            }

            Assert.That(Past(new InnerWater(structure), levels, shell), Is.GreaterThan(0), "her data's hull holds water under her counter");
            Assert.That(Past(new InnerWater(structure, shell), levels, shell), Is.EqualTo(0), "her water past her drawn counter");
        }

        /// <summary>How many corners of the water drawn stand under her drawn keel or out past her drawn side.</summary>
        private static int Past(InnerWater water, double[] levels, HullShape shell)
        {
            water.Show(levels, Vector3.zero, Quaternion.identity);
            int past = 0;
            foreach (Vector3 corner in water.Mesh.vertices)
            {
                Vec3 at = Axes.ToSim(corner);
                double keel = shell.Keel(at.X);
                double breadth = shell.Breadth(at.X, at.Y, at.Z >= 0.0 ? 1 : -1);
                past += at.Y < keel - 0.01 || (!double.IsNaN(breadth) && System.Math.Abs(at.Z) > breadth + 0.01) ? 1 : 0;
            }

            return past;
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

        /// <summary>
        /// Her water's paints let the floor under them show, shallow more than deep: at 0.86 a
        /// cell's deep water read as a black slab laid on her deck (#227).
        /// </summary>
        [Test]
        public void HerWaterShowsTheFloorUnderIt()
        {
            Material? shallow = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/InnerWaterShallow.mat");
            Material? deep = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/InnerWater.mat");
            Material? pocket = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/InnerWaterPocket.mat");
            Assert.That(shallow, Is.Not.Null);
            Assert.That(deep, Is.Not.Null);
            Assert.That(pocket, Is.Not.Null);
            Assert.That(deep!.GetColor("_BaseColor").a, Is.LessThan(0.7f), "deep water lets the floor show");
            Assert.That(pocket!.GetColor("_BaseColor").a, Is.LessThan(0.7f), "under a pocket too");
            Assert.That(shallow!.GetColor("_BaseColor").a, Is.LessThan(deep.GetColor("_BaseColor").a), "shallow more than deep");
        }
    }
}

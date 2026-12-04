using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A large ship's body is shared out between workers in runs (BodyRun), each drawn into
    /// builders of its own and appended in turn (Bodywork): the faces one builder draws, in the
    /// same order, to the bit — most of a Titanic's load was her body on one worker (#312).
    /// </summary>
    public class BodyworkTests
    {
        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        /// <summary>The boxes her models draw, which her body leaves out, as MatchView has them with every model of the kit.</summary>
        private static HashSet<ShipBlocker> Furnished(ShipLayout layout)
        {
            HashSet<ShipBlocker> found = FurnitureFittings.Furnished(layout);
            CabinFittings.Drawn(layout, found);
            ServiceFittings.Drawn(layout, found);
            GearFittings.Drawn(layout, found);
            DeckFittings.Drawn(layout, found);
            Machinery.Drawn(layout, found);
            LowerFittings.Drawn(layout, found);
            return found;
        }

        /// <summary>Her body in many small runs on workers against one builder's, with her stairs, boats and ventilators drawn or left to their models.</summary>
        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        public void ItsRunsOnWorkersDrawWhatOneBuilderDraws(bool stairs, bool boats, bool vents)
        {
            ShipLayout layout = Ship("small_titanic");
            List<BodyRun> runs = BodyRun.Of(layout, 40, 300);
            Assert.That(runs.Count, Is.GreaterThan(6), "her body shared out in runs");
            Bodywork shared = Bodywork.Of(layout, null, stairs, boats, vents, null, runs);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            ShipDrawing.Body(layout, open, indoor, unsea, null, stairs, boats, vents);
            Assert.That(open.IsEmpty() || indoor.IsEmpty(), Is.False, "a body drawn");
            Assert.That(shared.Open.Digest(), Is.EqualTo(open.Digest()), "out of doors");
            Assert.That(shared.Indoor.Digest(), Is.EqualTo(indoor.Digest()), "indoors");
            Assert.That(shared.Unsea.Digest(), Is.EqualTo(unsea.Digest()), "the sea's excluder");
        }

        /// <summary>
        /// Every ship's body as the game draws it — what is drawn apart, her stairs, boats,
        /// ventilators and furnished boxes left to their models — in runs on workers, however
        /// small she is, against one builder's.
        /// </summary>
        [TestCase("barque")]
        [TestCase("ferry")]
        [TestCase("freighter")]
        [TestCase("small_titanic")]
        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("tug")]
        public void EveryShipsRunsDrawWhatOneBuilderDraws(string name)
        {
            ShipLayout layout = Ship(name);
            HashSet<ShipBlocker> furnished = Furnished(layout);
            List<BodyRun> runs = BodyRun.Of(layout, 24, 0);
            Assert.That(runs.Count, Is.GreaterThan(6), name + "'s body shared out in runs");
            Bodywork shared = Bodywork.Of(layout, DrawnApart.Of(layout, null), false, true, true, furnished, runs);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            ShipDrawing.Body(layout, open, indoor, unsea, DrawnApart.Of(layout, null), false, true, true, furnished);
            Assert.That(open.IsEmpty() && indoor.IsEmpty(), Is.False, name + "'s body drawn");
            Assert.That(shared.Open.Digest(), Is.EqualTo(open.Digest()), name + " out of doors");
            Assert.That(shared.Indoor.Digest(), Is.EqualTo(indoor.Digest()), name + " indoors");
            Assert.That(shared.Unsea.Digest(), Is.EqualTo(unsea.Digest()), name + " the sea's excluder");
        }

        /// <summary>
        /// Her runs hold every deck and every blocker of hers once, in her layout's order; her
        /// rooms' beams and cornices, each room once, in order; her stairs, ladders and stern
        /// once each; and every stretch of her lofts once, aft to fore: all in Body's order.
        /// </summary>
        [Test]
        public void HerRunsHoldEverythingOnceInOrder()
        {
            ShipLayout layout = Ship("titanic");
            List<BodyRun> runs = BodyRun.Of(layout);
            Assert.That(runs.Count, Is.GreaterThan(BodyRun.Shares / 2), "the Titanic shared out");
            int decks = 0;
            int beams = 0;
            int cornices = 0;
            int stairs = 0;
            int blockers = 0;
            int ladders = 0;
            int lofts = 0;
            int sterns = 0;
            int stage = 0;
            void Next(int to)
            {
                Assert.That(stage, Is.LessThanOrEqualTo(to), "in Body's order");
                stage = to;
            }

            foreach (BodyRun run in runs)
            {
                Assert.That(run.Weight, Is.GreaterThanOrEqualTo(0.0), "a weight");
                int from = run.PlatformsFrom;
                int to = Math.Min(run.PlatformsTo, layout.Platforms.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(decks), "her decks in order");
                    Next(0);
                    decks = to;
                }

                from = run.BeamsFrom;
                to = Math.Min(run.BeamsTo, layout.Rooms.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(beams), "her rooms' beams in order");
                    Next(1);
                    beams = to;
                }

                from = run.CornicesFrom;
                to = Math.Min(run.CornicesTo, layout.Rooms.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(cornices), "her rooms' cornices in order");
                    Next(2);
                    cornices = to;
                }

                if (run.Stairs)
                {
                    Next(3);
                    stairs++;
                }

                from = run.BlockersFrom;
                to = Math.Min(run.BlockersTo, layout.Blockers.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(blockers), "her blockers in order");
                    Next(4);
                    blockers = to;
                }

                if (run.Ladders)
                {
                    Next(5);
                    ladders++;
                }

                if (run.LoftsTo > run.LoftsFrom)
                {
                    Assert.That(run.LoftsFrom, Is.EqualTo(lofts), "her lofts in order");
                    Next(6);
                    lofts = run.LoftsTo;
                }

                if (run.Stern)
                {
                    Next(7);
                    sterns++;
                }
            }

            Assert.That(decks, Is.EqualTo(layout.Platforms.Count), "every deck");
            Assert.That(beams, Is.EqualTo(layout.Rooms.Count), "every room's beams");
            Assert.That(cornices, Is.EqualTo(layout.Rooms.Count), "every room's cornices");
            Assert.That(stairs, Is.EqualTo(1), "her stairs once");
            Assert.That(blockers, Is.EqualTo(layout.Blockers.Count), "every blocker");
            Assert.That(ladders, Is.EqualTo(1), "her ladders once");
            Assert.That(lofts, Is.EqualTo(BodyRun.LoftShares), "all her lofts");
            Assert.That(sterns, Is.EqualTo(1), "her stern once");
        }

        /// <summary>A ship of a few hundred blockers is drawn whole, on one worker.</summary>
        [Test]
        public void ASmallShipIsDrawnWhole()
        {
            List<BodyRun> runs = BodyRun.Of(Ship("steamer"));
            Assert.That(runs.Count, Is.EqualTo(1));
            Assert.That(runs[0], Is.SameAs(BodyRun.Whole));
        }

        /// <summary>
        /// The seams her frame finds on workers at once, each sorting with its own eaves, cut
        /// every face of her decks and boxes where one sorting's seams cut it (ShipDrawing.Seams).
        /// </summary>
        [TestCase("titanic")]
        [TestCase("small_titanic")]
        [TestCase("steamer")]
        public void HerSeamsFoundOnWorkersAreThoseOneSortingFinds(string name)
        {
            ShipLayout layout = Ship(name);
            Action<Vector3, Vector3, Vector3, List<float>, List<float>>? shared = ShipDrawing.BodyFrame.Of(layout)!.Seams;
            Action<Vector3, Vector3, Vector3, List<float>, List<float>>? one = ShipDrawing.Seams(layout, ShipDrawing.Indoors(layout));
            Assert.That(shared == null, Is.EqualTo(one == null), name + "'s seams found on workers or not as by one sorting");
            if (one == null)
            {
                return;
            }

            List<(Vector3 Low, Vector3 High)> boxes = new List<(Vector3 Low, Vector3 High)>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                boxes.Add((Axes.Point(platform.Area.Position.X, platform.Height - ShipDrawing.DeckThickness, platform.Area.Position.Y), Axes.Point(platform.Area.End.X, platform.Height, platform.Area.End.Y)));
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    boxes.Add((Axes.Point(blocker.Area.Position.X, blocker.Bottom, blocker.Area.Position.Y), Axes.Point(blocker.Area.End.X, blocker.Top, blocker.Area.End.Y)));
                }
            }

            int cut = 0;
            foreach ((Vector3 a, Vector3 b) in boxes)
            {
                Vector3 low = Vector3.Min(a, b);
                Vector3 size = Vector3.Max(a, b) - low;
                Vector3[] edges = { new Vector3(size.x, 0f, 0f), new Vector3(0f, size.y, 0f), new Vector3(0f, 0f, size.z) };
                for (int axis = 0; axis < 3; axis++)
                {
                    Vector3 across = edges[(axis + 1) % 3];
                    Vector3 up = edges[(axis + 2) % 3];
                    foreach (Vector3 corner in new[] { low, low + edges[axis] })
                    {
                        List<float> columns = new List<float> { 0f, 1f };
                        List<float> rows = new List<float> { 0f, 1f };
                        one(corner, across, up, columns, rows);
                        List<float> sharedColumns = new List<float> { 0f, 1f };
                        List<float> sharedRows = new List<float> { 0f, 1f };
                        shared!(corner, across, up, sharedColumns, sharedRows);
                        Assert.That(sharedColumns, Is.EqualTo(columns), name + ": a face from " + corner + " cut across");
                        Assert.That(sharedRows, Is.EqualTo(rows), name + ": a face from " + corner + " cut up");
                        cut += columns.Count + rows.Count - 4;
                    }
                }
            }

            Assert.That(cut, Is.GreaterThan(0), name + "'s faces cut at her seams");
        }
    }
}

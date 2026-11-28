using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_spatial_index.gd, test for test. The spatial index (SH18):
    /// a uniform grid in ship space behind Surfaces, the bodies' contacts and the shoves'
    /// candidates, whose answers are a scan's in a scan's order — it changes how fast the sim
    /// answers, never what (D4).
    /// The Godot suite changes the one shared IndexRules for a match and puts it back; a
    /// config reads its own here (MatchConfig.Grid), so the test's match's own is changed.
    /// </summary>
    public class SpatialIndexTests
    {
        private static readonly double[] Levels = { -5.6, -2.8, 0.0, 2.8, 5.6 };

        /// <summary>
        /// The grids the brute-force check builds, metres a cell: finer than the bodies, the
        /// data's, and coarser than the steamer's rooms.
        /// </summary>
        private static readonly double[] Sides = { 0.5, 1.0, 2.5 };

        /// <summary>Their bands, metres high: finer than a step, about a deck, and one band.</summary>
        private static readonly double[] Bands = { 0.5, 3.0, double.PositiveInfinity };

        /// <summary>How many cells a query reaches before it scans: always, a short line's, never.</summary>
        private static readonly double[] Scans = { 0.0, 8.0, double.PositiveInfinity };

        /// <summary>
        /// The data's grid with every cell so many metres square — infinity for one cell — in
        /// bands so high, scanning past so many cells.
        /// </summary>
        private static IndexRules Grid(
            double side, double band = double.PositiveInfinity, double scan = double.PositiveInfinity)
        {
            IndexRules made = new IndexRules();
            made.SurfaceCell = side;
            made.BodyCell = side;
            made.SurfaceBand = band;
            made.ScanOver = scan;
            return made;
        }

        /// <summary>Godot's snappedf: a value on the nearest whole step.</summary>
        private static double Snapped(double value, double step)
        {
            return Math.Floor((value / step) + 0.5) * step;
        }

        /// <summary>
        /// A dice's draw from low to high on a quarter-metre: edges and points on the grid's
        /// lines and on each other's.
        /// </summary>
        private static double Quarter(SimRng dice, double low, double high)
        {
            return Snapped(dice.RandfRange(low, high), 0.25);
        }

        /// <summary>
        /// A layout of a dice's: decks, stairs, walls and funnels anywhere, overlapping, with
        /// railings along some of the decks' edges.
        /// </summary>
        private static ShipLayout RandomLayout(SimRng dice)
        {
            ShipLayout made = new ShipLayout();
            for (int count = 0; count < 12; count++)
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Name = "p" + count;
                double cornerX = Quarter(dice, -20.0, 15.0);
                double cornerZ = Quarter(dice, -8.0, 5.0);
                double sizeX = Quarter(dice, 1.0, 8.0);
                double sizeZ = Quarter(dice, 1.0, 6.0);
                platform.Area = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                platform.Height = Levels[dice.RandiRange(0, Levels.Length - 1)];
                made.Platforms.Add(platform);
                if (dice.RandiRange(0, 1) == 0)
                {
                    ShipRailing railing = new ShipRailing();
                    railing.Platform = count;
                    railing.From = platform.Area.Position;
                    railing.To = new Vec2(platform.Area.End.X, platform.Area.Position.Y);
                    made.Railings.Add(railing);
                }
            }

            for (int count = 0; count < 5; count++)
            {
                ShipRamp ramp = new ShipRamp();
                double cornerX = Quarter(dice, -20.0, 15.0);
                double cornerZ = Quarter(dice, -8.0, 5.0);
                double sizeX = Quarter(dice, 1.0, 5.0);
                double sizeZ = Quarter(dice, 1.0, 3.0);
                ramp.Area = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                ramp.Axis = dice.RandiRange(0, 1) == 0 ? ShipRamp.RampAxis.X : ShipRamp.RampAxis.Z;
                ramp.StartHeight = Levels[dice.RandiRange(0, Levels.Length - 1)];
                ramp.EndHeight = ramp.StartHeight + Quarter(dice, 0.5, 2.8);
                made.Ramps.Add(ramp);
            }

            for (int count = 0; count < 15; count++)
            {
                ShipBlocker blocker = new ShipBlocker();
                if (dice.RandiRange(0, 2) == 0)
                {
                    blocker.Shape = ShipBlocker.BlockerShape.Cylinder;
                    double centreX = Quarter(dice, -20.0, 20.0);
                    double centreZ = Quarter(dice, -8.0, 8.0);
                    blocker.Centre = new Vec2(centreX, centreZ);
                    blocker.Radius = Quarter(dice, 0.25, 2.0);
                }
                else
                {
                    blocker.Shape = ShipBlocker.BlockerShape.Box;
                    double cornerX = Quarter(dice, -20.0, 18.0);
                    double cornerZ = Quarter(dice, -8.0, 6.0);
                    double sizeX = Quarter(dice, 0.25, 6.0);
                    double sizeZ = Quarter(dice, 0.25, 3.0);
                    blocker.Area = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                }

                blocker.Bottom = Levels[dice.RandiRange(0, Levels.Length - 1)];
                blocker.Top = blocker.Bottom + Quarter(dice, 0.25, 3.0);
                made.Blockers.Add(blocker);
            }

            return made;
        }

        /// <summary>
        /// A point of a dice's over the layout and past its edges, above and below its decks,
        /// on a quarter-metre one time in two and level with a deck one time in four.
        /// </summary>
        private static Vec3 Point(SimRng dice)
        {
            double x = dice.RandfRange(-24.0, 24.0);
            double y = dice.RandfRange(-7.0, 9.0);
            double z = dice.RandfRange(-12.0, 12.0);
            Vec3 point = new Vec3(x, y, z);
            if (dice.RandiRange(0, 3) == 0)
            {
                point = point.WithY(Levels[dice.RandiRange(0, Levels.Length - 1)]).Held();
            }

            if (dice.RandiRange(0, 1) == 0)
            {
                return new Vec3(Snapped(point.X, 0.25), Snapped(point.Y, 0.25), Snapped(point.Z, 0.25)).Held();
            }

            return point;
        }

        /// <summary>A number to its last bit, as text.</summary>
        private static string Bits(double value)
        {
            return BitConverter.DoubleToInt64Bits(value).ToString("x16");
        }

        /// <summary>Some contacts as values to compare.</summary>
        private static string Told(List<Surfaces.Contact> contacts)
        {
            List<string> told = new List<string>();
            foreach (Surfaces.Contact contact in contacts)
            {
                told.Add(
                    "[" + Bits(contact.Normal.X) + " " + Bits(contact.Normal.Y) + ", " + Bits(contact.Depth) + ", "
                    + contact.Railing + "]");
            }

            return "[" + string.Join(", ", told) + "]";
        }

        /// <summary>Every query the index stands behind, asked of a ship's Surfaces at two points.</summary>
        private static string[] Answers(Surfaces surfaces, Vec3 from, Vec3 to, ShipPose pose)
        {
            BrawlRules rules = TestData.Rules();
            double step = rules.StepHeight;
            double radius = rules.BodyRadius;
            double tall = rules.BodyHeight;
            Vec3 eye = (Vec3.Up * rules.HeadHeight()).Held();
            return new[]
            {
                surfaces.Under(from, step).ToString(),
                surfaces.Landing(from).ToString(),
                Bits(surfaces.Ceiling(from, step)),
                Told(surfaces.ObstacleContacts(from, radius, tall, step)),
                surfaces.Blocked(from, to, tall, step).ToString(),
                surfaces.LineOfSight((from + eye).Held(), (to + eye).Held(), pose).ToString(),
                Told(surfaces.AirborneRailContacts(from, new Vec2(to.X, to.Z), radius, tall, rules.RailingHeight)),
            };
        }

        [Test]
        public void QueriesMatchBruteForceOnRandomLayouts()
        {
            SimRng dice = new SimRng();
            dice.Seed = 1801;
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            List<string> kinds = new List<string>();
            foreach (double side in Sides)
            {
                foreach (double band in Bands)
                {
                    foreach (double scan in Scans)
                    {
                        kinds.Add(
                            TestData.Text(side) + " m cells, " + TestData.Text(band) + " m bands, scan over "
                            + TestData.Text(scan));
                    }
                }
            }

            for (int layoutCount = 0; layoutCount < 6; layoutCount++)
            {
                ShipLayout layout = RandomLayout(dice);
                Surfaces scan = new Surfaces(layout, Grid(double.PositiveInfinity));
                List<Surfaces> grids = new List<Surfaces>();
                foreach (double side in Sides)
                {
                    foreach (double band in Bands)
                    {
                        foreach (double over in Scans)
                        {
                            grids.Add(new Surfaces(layout, Grid(side, band, over)));
                        }
                    }
                }

                for (int query = 0; query < 150; query++)
                {
                    Vec3 from = Point(dice);
                    double alongX = dice.RandfRange(-6.0, 6.0);
                    double alongZ = dice.RandfRange(-6.0, 6.0);
                    Vec3 to = (from + new Vec3(alongX, 0.0, alongZ)).Held();
                    if (dice.RandiRange(0, 3) == 0)
                    {
                        to = to.WithY(Levels[dice.RandiRange(0, Levels.Length - 1)]).Held();
                    }

                    string[] expected = Answers(scan, from, to, pose);
                    for (int grid = 0; grid < grids.Count; grid++)
                    {
                        string[] answered = Answers(grids[grid], from, to, pose);
                        Assert.That(
                            answered,
                            Is.EqualTo(expected),
                            "layout " + layoutCount + ", " + kinds[grid] + ": " + TestData.Text(from));
                    }
                }
            }

            // The grid itself against a scan of every item: near() holds every item whose area
            // meets the box and whose heights meet the query's, and they are a scan's, in a scan's
            // order.
            foreach (double side in Sides)
            {
                foreach (double band in Bands)
                {
                    foreach (double over in Scans)
                    {
                        SpatialIndex index = new SpatialIndex(
                            new Rect2(-20.0, -8.0, 40.0, 16.0), side, new Vec2(-6.0, 6.0), band, over);
                        List<Rect2> areas = new List<Rect2>();
                        List<Vec2> heights = new List<Vec2>();
                        for (int item = 0; item < 80; item++)
                        {
                            double cornerX = Quarter(dice, -26.0, 26.0);
                            double cornerZ = Quarter(dice, -12.0, 12.0);
                            double sizeX = Quarter(dice, 0.0, 4.0);
                            double sizeZ = Quarter(dice, 0.0, 4.0);
                            double bottom = Quarter(dice, -8.0, 8.0);
                            areas.Add(new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ)));
                            heights.Add(new Vec2(bottom, bottom + Quarter(dice, 0.0, 4.0)));
                            index.Insert(item, areas[item], heights[item].X, heights[item].Y);
                        }

                        for (int query = 0; query < 300; query++)
                        {
                            double cornerX = Quarter(dice, -28.0, 28.0);
                            double cornerZ = Quarter(dice, -14.0, 14.0);
                            double sizeX = Quarter(dice, 0.0, 8.0);
                            double sizeZ = Quarter(dice, 0.0, 3.0);
                            Rect2 box = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                            double low = Quarter(dice, -9.0, 9.0);
                            double high = low + Quarter(dice, 0.0, 3.0);
                            List<int> scanned = new List<int>();
                            for (int item = 0; item < areas.Count; item++)
                            {
                                bool meets = heights[item].X <= high && heights[item].Y >= low;
                                if (meets && areas[item].Intersects(box, true))
                                {
                                    scanned.Add(item);
                                }
                            }

                            List<int> met = new List<int>();
                            foreach (int item in index.Near(box, low, high))
                            {
                                bool meets = heights[item].X <= high && heights[item].Y >= low;
                                if (meets && areas[item].Intersects(box, true))
                                {
                                    met.Add(item);
                                }
                            }

                            Assert.That(
                                met,
                                Is.EqualTo(scanned),
                                TestData.Text(side) + " m, " + TestData.Text(band) + " m, " + TestData.Text(over) + ": box "
                                + TestData.Text(box));
                        }
                    }
                }
            }
        }

        [Test]
        public void IterationOrderIsDeterministic()
        {
            SimRng dice = new SimRng();
            dice.Seed = 1802;
            List<SpatialIndex> built = new List<SpatialIndex>();
            for (int count = 0; count < 2; count++)
            {
                built.Add(new SpatialIndex(new Rect2(0.0, 0.0, 30.0, 10.0), 2.0));
            }

            for (int item = 0; item < 60; item++)
            {
                double cornerX = dice.RandfRange(-2.0, 30.0);
                double cornerZ = dice.RandfRange(-2.0, 10.0);
                double sizeX = dice.RandfRange(0.0, 5.0);
                double sizeZ = dice.RandfRange(0.0, 5.0);
                Rect2 area = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                foreach (SpatialIndex index in built)
                {
                    index.Insert(item, area);
                }
            }

            for (int cell = 0; cell < built[0].CellCount(); cell++)
            {
                List<int> listed = built[0].InCell(cell);
                for (int at = 1; at < listed.Count; at++)
                {
                    Assert.That(listed[at - 1], Is.LessThan(listed[at]), "a cell lists its items as they went in");
                }
            }

            for (int query = 0; query < 200; query++)
            {
                double cornerX = dice.RandfRange(-4.0, 32.0);
                double cornerZ = dice.RandfRange(-4.0, 12.0);
                double sizeX = dice.RandfRange(0.0, 9.0);
                double sizeZ = dice.RandfRange(0.0, 4.0);
                Rect2 box = new Rect2(new Vec2(cornerX, cornerZ), new Vec2(sizeX, sizeZ));
                List<int> first = new List<int>(built[0].Near(box));
                for (int at = 1; at < first.Count; at++)
                {
                    Assert.That(first[at - 1], Is.LessThan(first[at]), "ascending, each once");
                }

                Assert.That(built[1].Near(box), Is.EqualTo(first), "a second grid built the same answers the same");
                Assert.That(built[0].Near(box), Is.EqualTo(first), "asked again — a block it keeps — the same");
            }

            // Bodies pressed together push apart pair by pair in seat order, each push moving
            // the next pair: a crowd on a grid of the data's cells ends every tick exactly
            // where it ends with one cell, a scan of every pair. Each pair below stands across
            // a line of the grid, out of touch as the pass begins. Of the first three, the
            // first two overlap by 0.1 m, and pushing apart carries the second into the third,
            // a hair farther than touching; the next three stand on one spot, and their first
            // two pushes carry the second 0.7 m into the fourth, 1.25 m off. The last walks
            // and shoves.
            double bodyCell = IndexRules.LoadDefault(TestData.Root).BodyCell;
            double line = -15.0 + (8.0 * bodyCell);
            Vec3 spot = new Vec3(line - 0.825, 0.0, 0.0).Held();
            double next = line + (bodyCell * 2.0);
            Vec3[] spots =
            {
                new Vec3(next - 1.115, 0.0, 3.0),
                new Vec3(next - 0.415, 0.0, 3.0),
                new Vec3(next + 0.415, 0.0, 3.0),
                spot,
                spot,
                spot,
                (spot + new Vec3(1.25, 0.0, 0.0)).Held(),
                new Vec3(next + 4.0, 0.0, -2.0),
            };
            List<Dictionary<string, object>>[] snapshots =
            {
                new List<Dictionary<string, object>>(), new List<Dictionary<string, object>>(),
            };
            for (int way = 0; way < 2; way++)
            {
                MatchConfig config = TestData.Config(8);
                if (way == 1)
                {
                    IndexRules grid = config.Grid();
                    grid.SurfaceCell = double.PositiveInfinity;
                    grid.BodyCell = double.PositiveInfinity;
                    grid.SurfaceBand = double.PositiveInfinity;
                    grid.ScanOver = double.PositiveInfinity;
                }

                MatchSim sim = MatchSim.Create(config);
                for (int seat = 0; seat < 8; seat++)
                {
                    Sims.Place(sim, seat, spots[seat], 90.0 * seat);
                }

                InputFrame frame = Sims.Frame(7, Vec2.Left, InputFrame.Shove);
                for (int tick = 0; tick < 45; tick++)
                {
                    Sims.Step(sim, frame);
                    snapshots[way].Add(sim.Snapshot());
                }
            }

            for (int tick = 0; tick < snapshots[0].Count; tick++)
            {
                Assert.That(
                    Snapshots.Differs(snapshots[0][tick], snapshots[1][tick]),
                    Is.Empty,
                    "the crowd moves, pushes and shoves as without the index, tick " + tick);
            }
        }

        [Test]
        public void BodyCrossingCellsIsFoundFromBoth()
        {
            SpatialIndex index = new SpatialIndex(new Rect2(0.0, 0.0, 10.0, 10.0), 2.0);

            // Its circle's square from 3.7 to 4.5 along x crosses the line at 4, and the corner
            // at (4, 6) too.
            index.Insert(0, new Rect2(3.7, 5.7, 0.8, 0.8));
            index.Insert(1, new Rect2(8.0, 8.0, 0.8, 0.8));
            foreach (Rect2 box in new[]
            {
                new Rect2(3.0, 5.0, 0.5, 0.5),
                new Rect2(4.5, 5.0, 0.5, 0.5),
                new Rect2(3.0, 6.5, 0.5, 0.5),
                new Rect2(4.5, 6.5, 0.5, 0.5),
            })
            {
                Assert.That(index.Near(box), Is.EqualTo(new[] { 0 }), "found from the cell of " + TestData.Text(box));
            }

            // Two bodies touching across a line of the bodies' grid — the flat deck's cells
            // run from x -15, every 2 m — are pushed apart, and a shove from one side lands
            // across it.
            MatchSim sim = Sims.Sim(2);
            double line = -15.0 + (8.0 * IndexRules.LoadDefault(TestData.Root).BodyCell);
            Sims.Place(sim, 0, new Vec3(line - 0.3, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(line + 0.3, 0.0, 0.0));
            Sims.Step(sim);
            double apart = sim.State.Seats[1].Pos.X - sim.State.Seats[0].Pos.X;
            Assert.That(apart, Is.EqualTo(TestData.Rules().BodyRadius * 2.0).Within(0.0001), "pushed apart");
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            events.AddRange(Sims.Step(sim, Sims.Frame(0), 12));
            Assert.That(
                Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count, Is.EqualTo(1), "the shove lands across the line");

            // A shove at nearly its full reach lands on a body whose square is wholly in the
            // next cell: the candidates come from a box grown by the reach, not by a body alone.
            MatchSim far = Sims.Sim(2);
            Sims.Place(far, 0, new Vec3(line - 0.6, 0.0, 0.0));
            Sims.Place(far, 1, new Vec3(line + 1.0, 0.0, 0.0));
            List<SimEvent> reached = Sims.Step(far, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
            reached.AddRange(Sims.Step(far, Sims.Frame(0), 12));
            Assert.That(
                Sims.Of(reached, SimEvent.EventKind.ShoveLanded).Count,
                Is.EqualTo(1),
                "a shove 0.8 m past both edges lands in the next cell");
        }

        [Test]
        public void SurfaceSpanningBandsIsFoundFromEither()
        {
            SpatialIndex index = new SpatialIndex(new Rect2(0.0, 0.0, 10.0, 10.0), 2.0, new Vec2(0.0, 6.0), 3.0);

            // Bands every 3 m from 0, the last at 6 m and over: the first item reaches from the
            // lowest into the next, the second from the next into the last, the third the lowest.
            index.Insert(0, new Rect2(1.0, 1.0, 2.0, 2.0), 2.0, 4.0);
            index.Insert(1, new Rect2(1.0, 1.0, 2.0, 2.0), 5.0, 6.0);
            index.Insert(2, new Rect2(1.0, 1.0, 2.0, 2.0), 0.0, 1.0);
            Rect2 box = new Rect2(1.5, 1.5, 0.0, 0.0);
            Assert.That(index.Near(box, 0.5, 1.5), Is.EqualTo(new[] { 0, 2 }), "from the lower band");
            Assert.That(index.Near(box, 4.5, 5.5), Is.EqualTo(new[] { 0, 1 }), "from the upper band");
            Assert.That(index.Near(box, 2.5, 3.5), Is.EqualTo(new[] { 0, 1, 2 }), "from both, each once");
            Assert.That(index.Near(box, -9.0, -8.0), Is.EqualTo(new[] { 0, 2 }), "under them all: the lowest");
            Assert.That(index.Near(box, 9.0, double.PositiveInfinity), Is.EqualTo(new[] { 1 }), "over them all: the highest");

            // A caller's own sum may round a hair past a band's foot: a query starting just over it
            // still meets an item whose top is just under it.
            index.Insert(3, new Rect2(1.0, 1.0, 2.0, 2.0), 2.9999999, 2.9999999);
            Assert.That(index.Near(box, 3.0000004, 3.5), Does.Contain(3), "a hair under the query's foot, a band down");

            // A stair from a deck up to the next crosses the bands between, and a wall stands
            // through them: a body finds the stair under its feet from either end, and the wall
            // holds it back with its feet at the wall's foot or a jump up its face.
            ShipLayout layout = new ShipLayout();
            foreach (double height in new[] { 0.0, 2.8 })
            {
                ShipPlatform deck = new ShipPlatform();
                deck.Name = "deck " + TestData.Text(height);
                deck.Area = new Rect2(height == 0.0 ? -6.0 : 4.0, -2.0, 2.0, 4.0);
                deck.Height = height;
                layout.Platforms.Add(deck);
            }

            ShipRamp stair = new ShipRamp();
            stair.Area = new Rect2(-4.0, -1.0, 8.0, 2.0);
            stair.Axis = ShipRamp.RampAxis.X;
            stair.StartHeight = 0.0;
            stair.EndHeight = 2.8;
            layout.Ramps.Add(stair);
            ShipBlocker wall = new ShipBlocker();
            wall.Area = new Rect2(-4.0, 6.0, 8.0, 0.2);
            wall.Bottom = 0.0;
            wall.Top = 2.8;
            layout.Blockers.Add(wall);
            BrawlRules rules = TestData.Rules();
            Surfaces banded = new Surfaces(layout, Grid(1.0, 0.5));
            foreach (double x in new[] { -3.9, 3.9 })
            {
                Vec3 feet = new Vec3(x, stair.HeightAt(x, 0.0), 0.0).Held();
                Assert.That(
                    banded.Under(feet, rules.StepHeight), Is.EqualTo(banded.RampSurface(0)), "on it at " + TestData.Text(x));
            }

            foreach (double y in new[] { 0.0, 2.0 })
            {
                Vec3 beside = new Vec3(0.0, y, 6.0 - (rules.BodyRadius * 0.5)).Held();
                List<Surfaces.Contact> contacts = banded.ObstacleContacts(
                    beside, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
                Assert.That(contacts.Count, Is.EqualTo(1), "the wall holds back feet at " + TestData.Text(y) + " m");
            }
        }

        [Test]
        public void LongLineScansAsTheGridGathers()
        {
            // The fixture's surfaces, each from its foot to its top, on a grid of bands and on one
            // that scans every line past eight cells.
            ShipLayout layout = TitanicScale.Layout();
            Rect2 bounds = SpatialIndex.BoundsOf(layout);
            Vec2 heights = SpatialIndex.HeightsOf(layout);
            SpatialIndex grid = new SpatialIndex(bounds, 1.0, heights, 3.0);
            SpatialIndex scans = new SpatialIndex(bounds, 1.0, heights, 3.0, 8.0);
            List<Rect2> areas = new List<Rect2>();
            List<Vec2> extents = new List<Vec2>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                areas.Add(platform.Area);
                extents.Add(new Vec2(platform.Height, platform.Height).Held());
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                areas.Add(ramp.Area);
                extents.Add(new Vec2(ramp.StartHeight, ramp.EndHeight).Held());
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Vec2 square = new Vec2(blocker.Radius, blocker.Radius).Held();
                Rect2 round = new Rect2(blocker.Centre - square, square * 2.0);
                areas.Add(blocker.Shape == ShipBlocker.BlockerShape.Box ? blocker.Area : round);
                extents.Add(new Vec2(blocker.Bottom, blocker.Top).Held());
            }

            for (int item = 0; item < areas.Count; item++)
            {
                grid.Insert(item, areas[item], extents[item].X, extents[item].Y);
                scans.Insert(item, areas[item], extents[item].X, extents[item].Y);
            }

            SimRng dice = new SimRng();
            dice.Seed = 1803;
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            Vec3 eye = (Vec3.Up * TestData.Rules().HeadHeight()).Held();
            Surfaces scan = new Surfaces(layout, Grid(double.PositiveInfinity));
            Surfaces banded = new Surfaces(layout, Grid(1.0, 3.0));
            Surfaces fallingBack = new Surfaces(layout, Grid(1.0, 3.0, 8.0));
            for (int line = 0; line < 60; line++)
            {
                int level = dice.RandiRange(0, TitanicScale.Decks - 1) - TitanicScale.Main;
                double deck = level * TitanicScale.DeckSpacing;
                double fromX = dice.RandfRange(-130.0, 70.0);
                double fromZ = dice.RandfRange(-13.0, 13.0);
                Vec3 from = new Vec3(fromX, deck, fromZ).Held();
                double alongX = dice.RandfRange(10.0, 60.0);
                double alongZ = dice.RandfRange(-6.0, 6.0);
                Vec3 to = (from + new Vec3(alongX, 0.0, alongZ)).Held();
                Rect2 box = new Rect2(new Vec2(from.X, from.Z), Vec2.Zero).Expand(new Vec2(to.X, to.Z));
                List<int> scanned = scans.Near(box, deck, deck + 1.7);
                Assert.That(scanned.Count, Is.EqualTo(areas.Count), "a line past eight cells is handed everything");
                List<int>[] met = { new List<int>(), new List<int>() };
                for (int way = 0; way < 2; way++)
                {
                    foreach (int item in way == 0 ? grid.Near(box, deck, deck + 1.7) : scanned)
                    {
                        bool meets = extents[item].X <= deck + 1.7 && extents[item].Y >= deck;
                        if (meets && areas[item].Intersects(box, true))
                        {
                            met[way].Add(item);
                        }
                    }
                }

                Assert.That(
                    met[1],
                    Is.EqualTo(met[0]),
                    "a " + box.Size.X.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)
                    + " m line meets the same, in the same order");
                bool seen = scan.LineOfSight((from + eye).Held(), (to + eye).Held(), pose);
                Assert.That(banded.LineOfSight((from + eye).Held(), (to + eye).Held(), pose), Is.EqualTo(seen), "through the grid");
                Assert.That(fallingBack.LineOfSight((from + eye).Held(), (to + eye).Held(), pose), Is.EqualTo(seen), "scanning");
            }
        }

        [Test]
        public void AlongALineEveryItemMeetingItIsAmongThoseFound()
        {
            // along() hands a long line the items of its stretches' boxes, a short one near()'s
            // own: every item whose area meets the line and whose heights meet the band is there,
            // whatever the line's length and slant.
            SimRng dice = new SimRng();
            dice.Seed = 2026;
            Rect2 bounds = new Rect2(0.0, 0.0, 60.0, 30.0);
            SpatialIndex grid = new SpatialIndex(bounds, 1.0, new Vec2(0.0, 12.0), 2.8, 256.0);
            List<Rect2> areas = new List<Rect2>();
            List<Vec2> extents = new List<Vec2>();
            for (int item = 0; item < 400; item++)
            {
                double atX = dice.RandfRange(0.0, 58.0);
                double atZ = dice.RandfRange(0.0, 28.0);
                double sizeX = dice.RandfRange(0.05, 6.0);
                double sizeZ = dice.RandfRange(0.05, 3.0);
                double bottom = dice.RandfRange(0.0, 10.0);
                areas.Add(new Rect2(new Vec2(atX, atZ), new Vec2(sizeX, sizeZ)));
                extents.Add(new Vec2(bottom, bottom + dice.RandfRange(0.0, 2.0)).Held());
                grid.Insert(item, areas[item], extents[item].X, extents[item].Y);
            }

            int longLines = 0;
            for (int line = 0; line < 300; line++)
            {
                double startX = dice.RandfRange(0.0, 60.0);
                double startZ = dice.RandfRange(0.0, 30.0);
                Vec2 start = new Vec2(startX, startZ);
                double endX = dice.RandfRange(0.0, 60.0);
                double endZ = dice.RandfRange(0.0, 30.0);
                Vec2 end = new Vec2(endX, endZ);
                if (line % 3 == 0)
                {
                    end = (start + (end - start).Held().LimitLength(1.5).Held()).Held();
                }

                double low = dice.RandfRange(0.0, 9.0);
                double high = low + 1.7;
                List<int> found = grid.Along(start, end, low, high);
                if (start.DistanceTo(end) <= 2.0)
                {
                    Rect2 box = new Rect2(start, Vec2.Zero).Expand(end);
                    Assert.That(found, Is.EqualTo(grid.Near(box, low, high)), "a short line: its box's own");
                    continue;
                }

                longLines += 1;
                for (int item = 0; item < areas.Count; item++)
                {
                    if (extents[item].Y < low || extents[item].X > high)
                    {
                        continue;
                    }

                    if (PlaneShapes.SegmentMeetsRect(start, end, areas[item]))
                    {
                        Assert.That(found.Contains(item), Is.True, "line " + line + " meets item " + item + ": found");
                    }
                }
            }

            Assert.That(longLines, Is.GreaterThan(100), "long lines among them");
        }
    }
}

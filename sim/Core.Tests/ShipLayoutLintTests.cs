using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ship_layout_lint.gd. §5's layout lint, run
    /// over every layout under Data/ships/: it holds the shape of a ship, not any one ship's
    /// numbers. The Godot lint also runs over every ship's baked authoring scene
    /// (ShipSceneBake, the Godot editor's): there is none here, so a layout is her data's.
    /// Left out until its units are ported:
    /// test_lifebuoys_hang_on_sea_facing_spans_fewer_than_her_seats (ShipSpace, RailBuoys,
    /// ShipArt).
    /// </summary>
    [Category("Long")]
    public class ShipLayoutLintTests
    {
        private const string Ships = "ships";

        /// <summary>§5: doors are openings about 1.1 m wide; none narrower than a metre.</summary>
        private const double MinDoor = 1.0;

        /// <summary>A wall is a box blocker this thin, or thinner (§5: walls are 0.2 m).</summary>
        private const double Wall = 0.2;

        /// <summary>How far apart the clear width rule looks along a room.</summary>
        private const double HeadroomStep = 0.25;

        /// <summary>How near two heights are to be one: a Vec3 holds a point's in single precision.</summary>
        private const double Level = 0.0001;

        private List<KeyValuePair<string, ShipLayout>> _loaded = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _loaded = new List<KeyValuePair<string, ShipLayout>>();
            List<string> files = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, Ships), "*.json"))
            {
                files.Add(Path.GetFileNameWithoutExtension(file));
            }

            files.Sort(StringComparer.Ordinal);
            foreach (string file in files)
            {
                _loaded.Add(new KeyValuePair<string, ShipLayout>(Ships + "/" + file + ".json", TestData.Layout(file)));
            }
        }

        /// <summary>
        /// Every layout under Data/ships/, by path, each loaded once as Godot's load() hands
        /// one out: no test here changes one.
        /// </summary>
        private List<KeyValuePair<string, ShipLayout>> Layouts()
        {
            return _loaded;
        }

        private bool Has(string path)
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                if (entry.Key == path)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The thin box blockers of a layout: its walls, and the lintels over doors.</summary>
        private static List<ShipBlocker> Walls(ShipLayout layout)
        {
            List<ShipBlocker> walls = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Vec2 size = blocker.Area.Size;
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && SimMath.Min(size.X, size.Y) <= Wall + 0.001)
                {
                    walls.Add(blocker);
                }
            }

            return walls;
        }

        /// <summary>
        /// Every room of a layout's narrower than a body (#414), described: a space narrower
        /// than a body is a solid block, not a room (#360). A room's clear width is its narrowest
        /// walkable span across its short side between the faces of its walls, looked across every
        /// HeadroomStep along it (a wall's thickness in from either end): past a side with no wall
        /// the span runs on into the room beyond, up to a body's breadth, so two rectangles that
        /// open into each other count together. Its walls are those on its sides or beyond them,
        /// standing where a crawling body would meet them; a closet's sides standing inside it, and
        /// a wall across it, which a line across it runs along, narrow nothing.
        /// </summary>
        private static List<string> ClearWidthProblems(ShipLayout layout)
        {
            BrawlRules rules = TestData.Rules();
            double body = rules.BodyRadius * 2.0;
            List<ShipBlocker> walls = Walls(layout);
            List<string> found = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                Rect2 area = room.Area;
                int across = area.Size.X < area.Size.Y ? 0 : 1;
                int along = 1 - across;
                double low = area.Position[across];
                double high = area.End[across];
                List<Rect2> roundIt = new List<Rect2>();
                foreach (ShipBlocker wall in walls)
                {
                    Rect2 box = wall.Area;
                    if (!PlaneShapes.Overlaps(room.FloorHeight, rules.CrawlHeight, rules.StepHeight, wall.Bottom, wall.Top)
                        || !box.Intersects(area.Grow(body))
                        || box.Size[across] > box.Size[along]
                        || (box.Position[across] > low + Wall && box.End[across] < high - Wall))
                    {
                        continue;
                    }

                    roundIt.Add(box);
                }

                double first = area.Position[along] + Wall;
                double last = area.End[along] - Wall;
                if (first > last)
                {
                    first = (area.Position[along] + area.End[along]) * 0.5;
                    last = first;
                }

                double at = first;
                while (at <= last + Level)
                {
                    List<Vec2> cuts = new List<Vec2>();
                    foreach (Rect2 box in roundIt)
                    {
                        if (box.Position[along] <= at && at <= box.End[along])
                        {
                            cuts.Add(new Vec2(box.Position[across], box.End[across]));
                        }
                    }

                    cuts.Sort(Vec2.Compare);
                    double widest = 0.0;
                    double reached = low - body;
                    cuts.Add(new Vec2(high + body, high + body).Held());
                    foreach (Vec2 cut in cuts)
                    {
                        if (cut.X > reached && cut.X > low && reached < high)
                        {
                            widest = SimMath.Max(widest, cut.X - reached);
                        }

                        reached = SimMath.Max(reached, cut.Y);
                    }

                    if (widest < body)
                    {
                        found.Add(
                            room.Name + " at " + TestData.Text(area.Position) + ": " + TestData.Hundredths(widest)
                            + " m clear, narrower than a body (" + TestData.Hundredths(body) + " m)");
                        break;
                    }

                    at += HeadroomStep;
                }
            }

            return found;
        }

        /// <summary>
        /// Every reason a bonus spot of a layout's (#308) is not where a bonus can lie,
        /// described: each lies in one of her rooms below her main deck — a room whose floor
        /// stands under zero — inside its area at its floor's height, on a platform there, on no
        /// stair or ramp and in no blocker or wall.
        /// </summary>
        private static List<string> SpotProblems(ShipLayout layout)
        {
            double step = TestData.Rules().StepHeight;
            Surfaces surfaces = TestData.Surfaces(layout);
            List<string> found = new List<string>();
            for (int index = 0; index < layout.BonusSpots.Count; index++)
            {
                ShipBonusSpot spot = layout.BonusSpots[index];
                string named = "bonus spot " + index + " at " + TestData.Text(spot.Point);
                if (spot.Room < 0 || spot.Room >= layout.Rooms.Count)
                {
                    found.Add(named + ": in no room of hers");
                    continue;
                }

                ShipRoom room = layout.Rooms[spot.Room];
                if (room.FloorHeight >= 0.0)
                {
                    found.Add(named + ": in " + room.Name + ", not below her main deck");
                }

                if (!room.Holds(spot.Point, step))
                {
                    found.Add(named + ": outside " + room.Name);
                }

                int under = surfaces.Under(spot.Point, step);
                bool onRamp = under != Surfaces.None && surfaces.IsRamp(under);
                if (onRamp || OnAStair(layout, spot.Point, step))
                {
                    found.Add(named + ": on a stair or a ramp");
                }
                else if (InABlocker(layout, spot.Point, step))
                {
                    found.Add(named + ": inside a blocker or a wall");
                }
                else if (under == Surfaces.None
                    || under >= surfaces.PlatformCount()
                    || SimMath.Abs(surfaces.HeightAt(under, spot.Point) - spot.Point.Y) > Level)
                {
                    found.Add(named + ": on no floor");
                }
            }

            return found;
        }

        /// <summary>
        /// Whether a point lies on or under one of a layout's stairs and ramps: inside its
        /// plan, from a step under its foot up to a step over it there.
        /// </summary>
        private static bool OnAStair(ShipLayout layout, Vec3 point, double step)
        {
            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (ramp.Contains(point.X, point.Z)
                    && point.Y >= ramp.Base() - step
                    && point.Y <= ramp.HeightAt(point.X, point.Z) + step)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a point lies in one of a layout's blockers: inside its plan, standing from
        /// no higher than a step over the point to above it — one flush under its floor is
        /// under it.
        /// </summary>
        private static bool InABlocker(ShipLayout layout, Vec3 point, double step)
        {
            Vec2 at = new Vec2(point.X, point.Z);
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                bool inside = blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                    ? at.DistanceTo(blocker.Centre) < blocker.Radius
                    : blocker.Area.HasPoint(at);
                if (inside && blocker.Bottom <= point.Y + step && blocker.Top > point.Y + Level)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Every room of a layout's below her main deck — its floor under zero — without
        /// exactly one bonus spot (#312), described: each such room has one, and one only.
        /// </summary>
        private static List<string> RoomSpotProblems(ShipLayout layout)
        {
            int[] spots = new int[layout.Rooms.Count];
            foreach (ShipBonusSpot spot in layout.BonusSpots)
            {
                if (spot.Room >= 0 && spot.Room < layout.Rooms.Count)
                {
                    spots[spot.Room] += 1;
                }
            }

            List<string> found = new List<string>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                if (room.FloorHeight < 0.0 && spots[index] != 1)
                {
                    found.Add("room " + index + ", " + room.Name + ": " + spots[index] + " bonus spots, not one");
                }
            }

            return found;
        }

        [Test]
        public void LayoutsAreFound()
        {
            Assert.That(Has(Ships + "/flat_deck.json"), Is.True);
            Assert.That(Has(Ships + "/steamer.json"), Is.True);
        }

        [Test]
        public void RampsJoinPlatformsAtTheirHeights()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
                {
                    int[] joined = surfaces.Joins(surfaces.RampSurface(ramp));
                    double[] heights = { layout.Ramps[ramp].StartHeight, layout.Ramps[ramp].EndHeight };
                    for (int end = 0; end < 2; end++)
                    {
                        Assert.That(
                            joined[end], Is.Not.EqualTo(Surfaces.None), path + ": ramp " + ramp + " end " + end + " joins nothing");
                        if (joined[end] != Surfaces.None)
                        {
                            Assert.That(layout.Platforms[joined[end]].Height, Is.EqualTo(heights[end]));
                        }
                    }

                    Assert.That(joined[0], Is.Not.EqualTo(joined[1]), path + ": ramp " + ramp + " joins two platforms");
                }
            }
        }

        [Test]
        public void SpawnsStandOnPlatforms()
        {
            double step = TestData.Rules().StepHeight;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                foreach (Vec3 spawn in layout.Spawns)
                {
                    int surface = surfaces.Under(spawn, step);
                    string named = path + ": spawn " + TestData.Text(spawn);
                    Assert.That(surface, Is.Not.EqualTo(Surfaces.None), named + " stands on nothing");
                    if (surface == Surfaces.None)
                    {
                        continue;
                    }

                    Assert.That(surfaces.IsRamp(surface), Is.False, named + " is on a ramp");
                    Assert.That(surfaces.HeightAt(surface, spawn), Is.EqualTo(spawn.Y).Within(0.0001), named);
                }
            }
        }

        /// <summary>
        /// A body set down at a seat stands clear: no blocker, crate or edge — a table, a
        /// bench, a wall — holds it back where it starts.
        /// </summary>
        [Test]
        public void SpawnsStandClearOfEveryBlocker()
        {
            BrawlRules rules = TestData.Rules();
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                foreach (Vec3 spawn in layout.Spawns)
                {
                    List<Surfaces.Contact> contacts = surfaces.ObstacleContacts(
                        spawn, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
                    Assert.That(contacts.Count == 0, Is.True, path + ": spawn " + TestData.Text(spawn) + " is held back");
                }
            }
        }

        [Test]
        public void NoOverlappingSameHeightPlatforms()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                List<ShipPlatform> platforms = entry.Value.Platforms;
                for (int first = 0; first < platforms.Count; first++)
                {
                    for (int second = first + 1; second < platforms.Count; second++)
                    {
                        ShipPlatform a = platforms[first];
                        ShipPlatform b = platforms[second];
                        bool sameHeight = SimMath.IsEqualApprox(a.Height, b.Height);

                        // Rectangles are single precision: two that abut may meet by a hair.
                        if (sameHeight && a.Area.Grow(-0.001).Intersects(b.Area))
                        {
                            Assert.Fail(path + ": platforms " + first + " and " + second + " overlap");
                        }
                    }
                }
            }
        }

        [Test]
        public void EveryRoomHasADoor()
        {
            // Or a stair up out of it: the steamer's stokehold is left by the stairs to its
            // galleries (#74). A door is any gap a body gets through, crawling if it must.
            BrawlRules rules = TestData.Rules();
            int rooms = 0;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                foreach (ShipRoom room in layout.Rooms)
                {
                    rooms += 1;
                    int wide = 0;
                    foreach (ShipRoom.Door door in room.Doors(surfaces, rules.CrawlHeight, rules.StepHeight))
                    {
                        if (door.Width() >= rules.BodyRadius * 2.0)
                        {
                            wide += 1;
                        }
                    }

                    foreach (ShipRamp ramp in layout.Ramps)
                    {
                        int low = ramp.StartHeight < ramp.EndHeight ? 0 : 1;
                        if (room.Holds(ramp.EndPoint(low), rules.StepHeight))
                        {
                            wide += 1;
                        }
                    }

                    Assert.That(wide, Is.GreaterThan(0), path + ": " + room.Name + " has no door");
                }
            }

            Assert.That(rooms, Is.GreaterThan(0), "the steamer has rooms");
        }

        [Test]
        public void DoorsAreAtLeastAMetreWide()
        {
            BrawlRules rules = TestData.Rules();
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                foreach (ShipRoom room in layout.Rooms)
                {
                    foreach (ShipRoom.Door door in room.Doors(surfaces, rules.CrawlHeight, rules.StepHeight))
                    {
                        if (!(door.Width() >= MinDoor))
                        {
                            Assert.Fail(
                                path + ": " + room.Name + " has a gap of " + TestData.Hundredths(door.Width()) + " m at "
                                + TestData.Text(door.Middle()));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Every floor of a layout's rooms that takes no body, described: somewhere under the
        /// rules' crawl_height, or between that and standing and not marked a crawl space — and
        /// a room marked one that has nowhere too low to stand. It looks every HeadroomStep
        /// over the floor of each room, on its platforms, where a body's middle can be: a body's
        /// radius in from the middle of its walls. The feet are a Godot vector's there, held so
        /// here.
        /// </summary>
        private static List<string> HeadroomProblems(ShipLayout layout)
        {
            BrawlRules rules = TestData.Rules();
            double step = rules.StepHeight;
            Surfaces surfaces = TestData.Surfaces(layout);
            List<string> found = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                Rect2 inner = room.Area.Grow(-(rules.BodyRadius + (Wall * 0.5)));
                bool crawled = false;
                double x = inner.Position.X;
                while (x <= inner.End.X)
                {
                    double z = inner.Position.Y;
                    while (z <= inner.End.Y)
                    {
                        Vec3 feet = new Vec3(x, room.FloorHeight, z).Held();
                        int under = surfaces.Under(feet, step);
                        z += HeadroomStep;
                        if (under == Surfaces.None || under >= surfaces.PlatformCount())
                        {
                            continue;
                        }

                        feet = feet.WithY(surfaces.HeightAt(under, feet)).Held();
                        double headroom = rules.Headroom(surfaces, feet);
                        if (headroom < rules.CrawlHeight)
                        {
                            found.Add(
                                room.Name + ": " + TestData.Hundredths(headroom) + " m over " + TestData.Text(feet)
                                + ", too low to crawl");
                        }
                        else if (headroom < rules.BodyHeight && !room.CrawlSpace)
                        {
                            found.Add(
                                room.Name + ": " + TestData.Hundredths(headroom) + " m over " + TestData.Text(feet)
                                + ", not a crawl space");
                        }

                        crawled = crawled || headroom < rules.BodyHeight;
                    }

                    x += HeadroomStep;
                }

                if (room.CrawlSpace && !crawled)
                {
                    found.Add(room.Name + ": a crawl space with headroom to stand everywhere");
                }
            }

            return found;
        }

        [Test]
        public void EveryFloorInARoomHasHeadroomToStandOrIsACrawlSpace()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                Assert.That(HeadroomProblems(entry.Value), Is.Empty, entry.Key);
            }
        }

        [Test]
        public void TheHeadroomRuleBites()
        {
            // The flat deck with a roof over x 0…4 and a room under it — test data. A metre's
            // headroom is a crawl space's, 0.6 m nobody's; a room in the open is no crawl space.
            Func<double, bool, ShipLayout> roofed = (roofHeight, crawlSpace) =>
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                layout.Platforms = new List<ShipPlatform>(layout.Platforms);
                ShipPlatform roof = new ShipPlatform();
                roof.Area = new Rect2(0.0, -4.0, 4.0, 8.0);
                roof.Height = roofHeight;
                layout.Platforms.Add(roof);
                ShipRoom room = new ShipRoom();
                room.Name = "under the roof";
                room.Area = roof.Area;
                room.CrawlSpace = crawlSpace;
                layout.Rooms = new List<ShipRoom> { room };
                return layout;
            };
            Assert.That(HeadroomProblems(roofed(1.0, true)), Is.Empty, "a crawl space");
            List<string> unmarked = HeadroomProblems(roofed(1.0, false));
            Assert.That(unmarked, Is.Not.Empty, "unmarked, it is too low");
            Assert.That(unmarked[0], Does.Contain("not a crawl space"));
            List<string> low = HeadroomProblems(roofed(0.6, true));
            Assert.That(low, Is.Not.Empty, "under crawl_height, it takes nobody");
            Assert.That(low[0], Does.Contain("too low to crawl"));
            Assert.That(
                HeadroomProblems(roofed(3.0, true)),
                Is.EqualTo(new List<string> { "under the roof: a crawl space with headroom to stand everywhere" }));
        }

        [Test]
        public void EveryRoomIsAtLeastABodyWide()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                Assert.That(ClearWidthProblems(entry.Value), Is.Empty, entry.Key);
            }
        }

        [Test]
        public void TheClearWidthRuleBites()
        {
            // The flat deck with a strip along her and a room beside it, test data: walled both
            // sides at walls' middles 0.85 m apart, 0.2 m walls leave it 0.65 m clear; open along
            // one side into the room beside it, it counts that room's floor too; 1.2 m apart, it is
            // wide enough itself. A closet's sides standing in a room, or a wall across one, narrow
            // nothing.
            Func<double, bool, ShipLayout> strip = (width, walledBeside) =>
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                List<ShipBlocker> blockers = new List<ShipBlocker>();
                List<double> sides = new List<double> { 0.0, width + 1.2 };
                if (walledBeside)
                {
                    sides.Add(width);
                }

                foreach (double z in sides)
                {
                    ShipBlocker wall = new ShipBlocker();
                    wall.Area = new Rect2(-3.0, z - (Wall * 0.5), 6.0, Wall);
                    wall.Top = 2.5;
                    blockers.Add(wall);
                }

                layout.Blockers = blockers;
                ShipRoom room = new ShipRoom();
                room.Name = "strip";
                room.Area = new Rect2(-3.0, 0.0, 6.0, width);
                ShipRoom beside = new ShipRoom();
                beside.Name = "beside";
                beside.Area = new Rect2(-3.0, width, 6.0, 1.2);
                List<ShipRoom> rooms = new List<ShipRoom> { room, beside };
                layout.Rooms = rooms;
                return layout;
            };
            Assert.That(
                ClearWidthProblems(strip(0.85, true)),
                Is.EqualTo(new List<string> { "strip at (-3.0, 0.0): 0.65 m clear, narrower than a body (0.80 m)" }),
                "walled both sides");
            Assert.That(ClearWidthProblems(strip(0.85, false)), Is.Empty, "open beside");
            Assert.That(ClearWidthProblems(strip(1.2, true)), Is.Empty, "wide enough");
            ShipLayout closeted = strip(1.6, true);
            foreach (Rect2 box in new[]
                { new Rect2(-1.0, 0.6, 1.0, 0.06), new Rect2(-1.0, 0.6, 0.06, 0.5), new Rect2(2.0, 0.0, 0.06, 1.6) })
            {
                ShipBlocker side = new ShipBlocker();
                side.Area = box;
                side.Top = 2.5;
                closeted.Blockers.Add(side);
            }

            Assert.That(ClearWidthProblems(closeted), Is.Empty, "a closet, a wall across");
        }

        [Test]
        public void EveryBonusSpotLiesOnAFloorInARoomBelowHerMainDeck()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                Assert.That(SpotProblems(entry.Value), Is.Empty, entry.Key);
            }
        }

        /// <summary>
        /// Every ship has one bonus spot in each room below her main deck, written by her generator
        /// and carried by her authoring scene where she has one (#312), so bonuses come aboard
        /// whichever ship is picked.
        /// </summary>
        [Test]
        public void EveryRoomBelowHerMainDeckHasOneBonusSpot()
        {
            int below = 0;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                ShipLayout layout = entry.Value;
                Assert.That(RoomSpotProblems(layout), Is.Empty, entry.Key);
                foreach (ShipRoom room in layout.Rooms)
                {
                    below += room.FloorHeight < 0.0 ? 1 : 0;
                }
            }

            Assert.That(below, Is.GreaterThan(0), "her rooms below her main deck");
        }

        [Test]
        public void TheBonusSpotRuleBites()
        {
            // The flat deck with a hold under it, test data: its floor running on aft of it and
            // stopping short of its fore end, a stair up out of it to port, a wall across it and
            // a girder under it, flush with its floor, and a deckhouse on her main deck. One spot
            // where a bonus can lie, over the girder, then one of each place it cannot. The hold's
            // floor is as deep as the steamer's tank top, a height single precision holds a hair
            // under the girder's top.
            Func<Vec3, int, ShipLayout> spotted = (point, room) =>
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                ShipPlatform floor = new ShipPlatform();
                floor.Name = "hold";
                floor.Area = new Rect2(-8.0, -3.0, 12.0, 6.0);
                floor.Height = -4.4;
                layout.Platforms.Add(floor);
                ShipRamp stair = new ShipRamp();
                stair.Area = new Rect2(-3.0, 1.9, 3.0, 1.1);
                stair.StartHeight = -4.4;
                List<ShipRamp> ramps = new List<ShipRamp> { stair };
                layout.Ramps = ramps;
                ShipBlocker wall = new ShipBlocker();
                wall.Area = new Rect2(1.9, -3.0, 0.2, 3.0);
                wall.Bottom = -4.4;
                ShipBlocker girder = new ShipBlocker();
                girder.Area = new Rect2(-6.0, -1.1, 12.0, 0.2);
                girder.Bottom = -5.3;
                girder.Top = -4.4;
                List<ShipBlocker> blockers = new List<ShipBlocker> { wall, girder };
                layout.Blockers = blockers;
                ShipRoom hold = new ShipRoom();
                hold.Name = "hold";
                hold.Area = new Rect2(-6.0, -3.0, 12.0, 6.0);
                hold.FloorHeight = -4.4;
                ShipRoom deckhouse = new ShipRoom();
                deckhouse.Name = "deckhouse";
                deckhouse.Area = new Rect2(8.0, -3.0, 4.0, 6.0);
                List<ShipRoom> rooms = new List<ShipRoom> { hold, deckhouse };
                layout.Rooms = rooms;
                ShipBonusSpot spot = new ShipBonusSpot();
                spot.Point = point;
                spot.Room = room;
                List<ShipBonusSpot> spots = new List<ShipBonusSpot> { spot };
                layout.BonusSpots = spots;
                return layout;
            };
            Assert.That(SpotProblems(spotted(new Vec3(-2.0, -4.4, -1.0).Held(), 0)), Is.Empty, "on the hold's floor");
            (Vec3 Point, int Room, string Told)[] cases =
            {
                (new Vec3(5.0, -4.4, 0.0).Held(), 0, "on no floor"),
                (new Vec3(2.0, -4.4, -1.0).Held(), 0, "inside a blocker or a wall"),
                (new Vec3(-2.8, -4.4, 2.5).Held(), 0, "on a stair or a ramp"),
                (new Vec3(-7.0, -4.4, 0.0).Held(), 0, "outside hold"),
                (new Vec3(10.0, 0.0, 0.0), 1, "in deckhouse, not below her main deck"),
                (new Vec3(-2.0, -4.4, -1.0).Held(), 2, "in no room of hers"),
            };
            foreach ((Vec3 Point, int Room, string Told) @case in cases)
            {
                Vec3 point = @case.Point;
                Assert.That(
                    SpotProblems(spotted(point, @case.Room)),
                    Is.EqualTo(new List<string> { "bonus spot 0 at " + TestData.Text(point) + ": " + @case.Told }));
            }
        }

        /// <summary>
        /// A room below her main deck has one bonus spot (#312): with none, or with two, the lint
        /// fails it; a room on her main deck needs none. The flat deck with a deckhouse on her main
        /// deck and a hold under it, test data.
        /// </summary>
        [Test]
        public void TheOneSpotPerRoomRuleBites()
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipRoom deckhouse = new ShipRoom();
            deckhouse.Name = "deckhouse";
            deckhouse.Area = new Rect2(8.0, -3.0, 4.0, 6.0);
            ShipRoom hold = new ShipRoom();
            hold.Name = "hold";
            hold.Area = new Rect2(-6.0, -3.0, 12.0, 6.0);
            hold.FloorHeight = -4.4;
            List<ShipRoom> rooms = new List<ShipRoom> { deckhouse, hold };
            layout.Rooms = rooms;
            List<string>[] told =
            {
                new List<string> { "room 1, hold: 0 bonus spots, not one" },
                new List<string>(),
                new List<string> { "room 1, hold: 2 bonus spots, not one" },
            };
            for (int count = 0; count < told.Length; count++)
            {
                List<ShipBonusSpot> spots = new List<ShipBonusSpot>();
                for (int made = 0; made < count; made++)
                {
                    ShipBonusSpot spot = new ShipBonusSpot();
                    spot.Point = new Vec3(-2.0, -4.4, -1.0).Held();
                    spot.Room = 1;
                    spots.Add(spot);
                }

                layout.BonusSpots = spots;
                Assert.That(RoomSpotProblems(layout), Is.EqualTo(told[count]), count + " in the hold");
            }
        }

        [Test]
        public void NoWallCrossesAStairOrAnOpening()
        {
            // Nothing thin and solid stands where a body on a stair would meet it — on the
            // stair, in the opening over it, or in a body's width before either end.
            BrawlRules rules = TestData.Rules();
            double lead = rules.BodyRadius * 2.0;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                List<ShipBlocker> walls = Walls(layout);
                for (int index = 0; index < layout.Ramps.Count; index++)
                {
                    ShipRamp ramp = layout.Ramps[index];
                    Rect2 area = ramp.Area;
                    Rect2 before;
                    Rect2 past;
                    if (ramp.Axis == ShipRamp.RampAxis.X)
                    {
                        before = new Rect2(area.Position.X - lead, area.Position.Y, lead, area.Size.Y);
                        past = new Rect2(area.End.X, area.Position.Y, lead, area.Size.Y);
                    }
                    else
                    {
                        before = new Rect2(area.Position.X, area.Position.Y - lead, area.Size.X, lead);
                        past = new Rect2(area.Position.X, area.End.Y, area.Size.X, lead);
                    }

                    foreach (ShipBlocker wall in walls)
                    {
                        foreach (Rect2 where in new[] { area, before, past })
                        {
                            if (!where.Grow(-0.001).Intersects(wall.Area))
                            {
                                continue;
                            }

                            // The heights a body's feet take there: along the stair, or held at
                            // the height of the end it stands beyond.
                            Rect2 overlap = Intersection(where, wall.Area);
                            double one = ramp.HeightAt(overlap.Position.X, overlap.Position.Y);
                            double other = ramp.HeightAt(overlap.End.X, overlap.End.Y);
                            double low = SimMath.Min(one, other);
                            double high = SimMath.Max(one, other);
                            if (wall.Bottom < high + rules.BodyHeight && wall.Top > low + rules.StepHeight)
                            {
                                Assert.Fail(path + ": the wall at " + TestData.Text(wall.Area) + " crosses ramp " + index);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Godot's Rect2.intersection: what two rectangles share, an empty one where they do
        /// not meet.
        /// </summary>
        private static Rect2 Intersection(Rect2 a, Rect2 b)
        {
            if (!a.Intersects(b))
            {
                return new Rect2(0.0, 0.0, 0.0, 0.0);
            }

            Vec2 position = new Vec2(SimMath.Max(a.Position.X, b.Position.X), SimMath.Max(a.Position.Y, b.Position.Y));
            Vec2 aEnd = a.End;
            Vec2 bEnd = b.End;
            Vec2 end = new Vec2(SimMath.Min(aEnd.X, bEnd.X), SimMath.Min(aEnd.Y, bEnd.Y));
            return new Rect2(position, end - position);
        }

        /// <summary>How far the spans a–b and c–d run together along one line; 0 when they do not share it.</summary>
        private static double Shared(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            Vec2 along = (b - a).Held().Normalized().Held();
            Vec2 across = new Vec2(-along.Y, along.X);
            Vec2 toC = (c - a).Held();
            Vec2 toD = (d - a).Held();
            if (SimMath.Abs(toC.Dot(across)) > 0.01 || SimMath.Abs(toD.Dot(across)) > 0.01)
            {
                return 0.0;
            }

            double from = SimMath.Min(toC.Dot(along), toD.Dot(along));
            double to = SimMath.Max(toC.Dot(along), toD.Dot(along));
            return SimMath.Max(0.0, SimMath.Min(to, a.DistanceTo(b)) - SimMath.Max(from, 0.0));
        }

        [Test]
        public void NoRailingCrossesAStairEnd()
        {
            // A stair's end is open onto the deck at its height: no railing on that deck runs
            // across it (the Titanic's forecastle stairs, railed over at their heads).
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                for (int index = 0; index < layout.Ramps.Count; index++)
                {
                    ShipRamp ramp = layout.Ramps[index];
                    for (int end = 0; end < 2; end++)
                    {
                        Vec2[] edge = ramp.EndEdge(end);
                        double height = end == 0 ? ramp.StartHeight : ramp.EndHeight;
                        foreach (ShipRailing railing in layout.Railings)
                        {
                            if (!SimMath.IsEqualApprox(layout.Platforms[railing.Platform].Height, height))
                            {
                                continue;
                            }

                            if (!(Shared(edge[0], edge[1], railing.From, railing.To) < 0.05))
                            {
                                Assert.Fail(
                                    path + ": the railing " + TestData.Text(railing.From) + "–" + TestData.Text(railing.To)
                                    + " crosses ramp " + index + "'s end " + end);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Every prop of hers (#273) starts where it can: on the deck, on a surface at its height
        /// and held back by no blocker, wall or deck edge; hung, on its span's line between its
        /// ends, at its deck's height.
        /// </summary>
        [Test]
        public void PropsStartOnASurfaceClearOfBlockersOrOnTheirSpan()
        {
            double step = TestData.Rules().StepHeight;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                for (int index = 0; index < layout.Props.Count; index++)
                {
                    ShipProp prop = layout.Props[index];
                    string named = path + ": prop " + index + " at " + TestData.Text(prop.Pos);
                    if (prop.Railing != -1)
                    {
                        ShipRailing span = layout.Railings[prop.Railing];
                        Vec2 at = new Vec2(prop.Pos.X, prop.Pos.Z);
                        Vec2 on = Geometry2D.GetClosestPointToSegment(at, span.From, span.To);
                        Assert.That(on.DistanceTo(at), Is.EqualTo(0.0).Within(0.001), named + ": on its span");
                        double deck = layout.Platforms[span.Platform].Height;
                        Assert.That(prop.Pos.Y, Is.EqualTo(deck).Within(0.001), named + ": at its deck's height");
                        continue;
                    }

                    int surface = surfaces.Under(prop.Pos, step, index);
                    Assert.That(surface, Is.Not.EqualTo(Surfaces.None), named + " stands on nothing");
                    if (surface != Surfaces.None)
                    {
                        Assert.That(surfaces.HeightAt(surface, prop.Pos), Is.EqualTo(prop.Pos.Y).Within(0.0001), named);
                    }

                    List<Surfaces.Contact> contacts = surfaces.ObstacleContacts(
                        prop.Pos, prop.Radius, prop.Height, step, index);
                    Assert.That(contacts.Count == 0, Is.True, named + " is held back");
                }
            }
        }

        /// <summary>
        /// How many ramps join each open deck of a layout — the platforms of one
        /// height that touch — by the deck's zone in a graph.
        /// </summary>
        private static int[] Routes(ShipLayout layout, Surfaces surfaces, WalkGraph graph)
        {
            int[] routes = new int[graph.ZoneCount()];
            for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
            {
                foreach (int platform in surfaces.Joins(surfaces.RampSurface(ramp)))
                {
                    if (platform != Surfaces.None)
                    {
                        routes[graph.DeckOf(platform)] += 1;
                    }
                }
            }

            return routes;
        }

        private static WalkGraph Graph(ShipLayout layout, Surfaces surfaces)
        {
            return new WalkGraph(layout, surfaces, TestData.Rules());
        }

        /// <summary>
        /// Every flight of a layout's a body cannot walk end to end (#360), described: one
        /// stacked under another, or under a floor too low to crawl under, looked every
        /// WayThrough.Stride along it; or one a solid stands in, more than a step over
        /// its treads, whose face a body walks into (WayThrough.SolidIn, #541).
        /// </summary>
        private static List<string> FlightProblems(ShipLayout layout)
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(layout);
            List<string> found = new List<string>();
            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                string fault = WayThrough.FlightFault(surfaces, rules, layout, index);
                if (fault == "")
                {
                    Vec3 held = WayThrough.SolidIn(surfaces, rules, layout, index);
                    if (held != Vec3.Inf)
                    {
                        fault = "a solid stands in its run at " + TestData.Text(held);
                    }
                }

                if (fault != "")
                {
                    found.Add("ramp " + index + " at " + TestData.Text(layout.Ramps[index].Area.Position) + ": " + fault);
                }
            }

            return found;
        }

        /// <summary>
        /// Every room of a layout's with a doorway onto a floor and none a body goes out
        /// through, or none it comes in through, described: a doorway whose mouth a flight's
        /// side or high end fills, or that opens onto a solid's face, is no way. A doorway onto
        /// a flight, and a flight's end in the room, are its ways both ways; a doorway onto no
        /// floor is not counted.
        /// </summary>
        private static List<string> RoomWayProblems(ShipLayout layout)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            List<string> found = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                bool ontoFloor = false;
                bool goesOut = false;
                bool comesIn = false;
                foreach (ShipRamp ramp in layout.Ramps)
                {
                    for (int end = 0; end < 2; end++)
                    {
                        if (room.Holds(ramp.EndPoint(end), rules.StepHeight))
                        {
                            goesOut = true;
                            comesIn = true;
                        }
                    }
                }

                foreach (ShipRoom.Door door in room.Doors(surfaces, rules.CrawlHeight, rules.StepHeight))
                {
                    Vec2 lead = door.Middle() + (door.Outward * rules.BodyRadius * 2.0);
                    int onto = surfaces.Under(new Vec3(lead.X, room.FloorHeight, lead.Y), rules.StepHeight);
                    if (door.Width() < rules.BodyRadius * 2.0 || onto == Surfaces.None)
                    {
                        continue;
                    }

                    if (surfaces.IsRamp(onto))
                    {
                        goesOut = true;
                        comesIn = true;
                        continue;
                    }

                    ontoFloor = true;
                    if (!double.IsNaN(WayThrough.Doorway(surfaces, rules, door, room.FloorHeight, door.Outward)))
                    {
                        goesOut = true;
                    }

                    if (!double.IsNaN(WayThrough.Doorway(surfaces, rules, door, room.FloorHeight, -door.Outward)))
                    {
                        comesIn = true;
                    }
                }

                List<string> missing = new List<string>();
                if (!goesOut)
                {
                    missing.Add("out");
                }

                if (!comesIn)
                {
                    missing.Add("in");
                }

                if (ontoFloor && missing.Count != 0)
                {
                    found.Add(
                        room.Name + " at " + TestData.Text(room.Area.Position) + ": no doorway a body goes "
                        + string.Join(" or ", missing) + " through");
                }
            }

            return found;
        }

        /// <summary>The first platform standing at the main deck's height — the origin's (D6).</summary>
        private static int MainDeck(ShipLayout layout)
        {
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                if (SimMath.IsZeroApprox(layout.Platforms[index].Height))
                {
                    return index;
                }
            }

            return Surfaces.None;
        }

        [Test]
        public void EveryElevatedPlatformHasARamp()
        {
            // A deck may be several platforms that touch (the main deck round its stair
            // openings): the deck needs a ramp, not each of its rectangles.
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                WalkGraph graph = Graph(layout, surfaces);
                int[] routes = Routes(layout, surfaces, graph);
                double lowest = double.PositiveInfinity;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    lowest = Math.Min(lowest, platform.Height);
                }

                for (int index = 0; index < layout.Platforms.Count; index++)
                {
                    if (layout.Platforms[index].Height > lowest)
                    {
                        Assert.That(
                            routes[graph.DeckOf(index)],
                            Is.GreaterThan(0),
                            entry.Key + ": platform " + index + " has no ramp");
                    }
                }
            }
        }

        [Test]
        public void PoopDeckHasTwoRoutes()
        {
            int poopDecks = 0;
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                WalkGraph graph = Graph(layout, surfaces);
                int[] routes = Routes(layout, surfaces, graph);
                for (int index = 0; index < layout.Platforms.Count; index++)
                {
                    if (layout.Platforms[index].Name == "poop deck")
                    {
                        poopDecks += 1;
                        Assert.That(
                            routes[graph.DeckOf(index)],
                            Is.GreaterThanOrEqualTo(2),
                            entry.Key + ": the poop deck needs two routes");
                    }
                }
            }

            Assert.That(poopDecks, Is.GreaterThan(0), "the steamer has a poop deck");
        }

        /// <summary>
        /// The perches of a layout under a scenario's sinking with fewer than two
        /// routes, by name. A perch is a platform that, at some second of the sinking, is the
        /// highest one standing and dry.
        /// </summary>
        private static List<string> LonePerches(ShipLayout layout, SinkScenario scenario)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int[] routes = Routes(layout, surfaces, graph);
            SinkSchedule schedule = new SinkSchedule(
                scenario, layout.Freeboard, SeedStreams.Derive(1, "sink"), layout.Structure, null, null, TestData.Root);
            List<string> lone = new List<string>();
            for (int tick = 0; tick < schedule.EndTick(); tick += Ticks.Rate)
            {
                ShipPose pose = schedule.PoseAt(tick);
                surfaces.Honour(pose);
                int perch = surfaces.HighestPlatform(pose);
                if (perch == Surfaces.None || surfaces.Flooded(perch, pose))
                {
                    continue;
                }

                string perchName = layout.Platforms[perch].Name;
                if (routes[graph.DeckOf(perch)] < 2 && !lone.Contains(perchName))
                {
                    lone.Add(perchName);
                }
            }

            return lone;
        }

        [Test]
        public void NoSingleRoutePerch()
        {
            // Q6, from SH26: nothing times a perch's fall any more, so every perch the sinking
            // leaves highest has two ways up — the steamer's bridge, its two stairs
            // side by side down its forward face; from SH27, by the stern, her forecastle, its
            // two stairs.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea").Copy();
            scenario.ExplicitHit = TestData.Hit("fast");
            Assert.That(LonePerches(layout, scenario), Is.Empty);
            ShipLayout oneWay = TestData.Layout("steamer");
            List<ShipRamp> ramps = new List<ShipRamp>();
            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (!(SimMath.IsEqualApprox(ramp.StartHeight, 4.7) && ramp.Area.Position.Y > 0.0))
                {
                    ramps.Add(ramp);
                }
            }

            Assert.That(ramps.Count, Is.EqualTo(layout.Ramps.Count - 1), "the bridge has its starboard stair");
            oneWay.Ramps = ramps;
            Assert.That(
                LonePerches(oneWay, scenario), Is.EqualTo(new List<string> { "bridge" }), "without it, the rule bites");
        }

        [Test]
        public void NoSealedRoom()
        {
            // Every room, and every platform, can be walked to from the main deck: through
            // doorways and up and down ramps, on a level ship.
            BrawlRules rules = TestData.Rules();
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                string path = entry.Key;
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                WalkGraph graph = Graph(layout, surfaces);

                // Level, every cell of hers dry: a deck under her waterline is dry inside her
                // (the trawler's lower deck, rev 4).
                ShipPose level = layout.Structure != null
                    ? HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>())
                    : new SinkSchedule(
                        TestData.Calm(), layout.Freeboard, SeedStreams.Derive(1, "sink"), null, null, null, TestData.Root)
                        .PoseAt(0);
                int mainDeck = MainDeck(layout);
                Assert.That(mainDeck, Is.Not.EqualTo(Surfaces.None), path + ": a main deck");
                if (mainDeck == Surfaces.None)
                {
                    continue;
                }

                Vec2 middle = layout.Platforms[mainDeck].Area.GetCenter();
                Vec3 start = new Vec3(middle.X, 0.0, middle.Y);
                int startSurface = surfaces.Under(start, rules.StepHeight);
                int startZone = graph.ZoneAt(start, startSurface);
                bool[] reached = new bool[graph.ZoneCount()];
                for (int zone = 0; zone < graph.ZoneCount(); zone++)
                {
                    List<WalkGraph.Portal> route = graph.Route(start, startSurface, zone, level);
                    reached[zone] = zone == startZone || route.Count != 0;
                }

                for (int room = 0; room < layout.Rooms.Count; room++)
                {
                    Assert.That(reached[room], Is.True, path + ": " + layout.Rooms[room].Name + " is sealed");
                }

                for (int index = 0; index < layout.Platforms.Count; index++)
                {
                    ShipPlatform platform = layout.Platforms[index];
                    bool walkable = reached[graph.DeckOf(index)];
                    for (int room = 0; room < layout.Rooms.Count; room++)
                    {
                        ShipRoom onIt = layout.Rooms[room];
                        if (SimMath.IsEqualApprox(onIt.FloorHeight, platform.Height))
                        {
                            walkable = walkable || (reached[room] && onIt.Area.Intersects(platform.Area));
                        }
                    }

                    Assert.That(walkable, Is.True, path + ": platform " + index + " cannot be walked to");
                }
            }
        }

        [Test]
        public void EveryFlightIsWalkedEndToEnd()
        {
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                Assert.That(FlightProblems(entry.Value), Is.Empty, entry.Key);
            }
        }

        [Test]
        public void TheFlightRuleBites()
        {
            // The flat deck with a flight up a metre over x 0…4 — test data — under a roof, or with
            // another flight stacked over it on up from its head to two metres.
            Func<double, bool, ShipLayout> built = (roofHeight, stacked) =>
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                layout.Platforms = new List<ShipPlatform>(layout.Platforms);
                ShipPlatform roof = new ShipPlatform();
                roof.Area = new Rect2(0.0, -4.0, 4.0, 8.0);
                roof.Height = roofHeight;
                layout.Platforms.Add(roof);
                List<ShipRamp> ramps = new List<ShipRamp>();
                List<Vec2> flights = new List<Vec2> { new Vec2(0.0, 1.0) };
                if (stacked)
                {
                    flights.Add(new Vec2(2.0, 1.0));
                }

                foreach (Vec2 heights in flights)
                {
                    ShipRamp ramp = new ShipRamp();
                    ramp.Area = new Rect2(0.0, -1.0, 4.0, 2.0);
                    ramp.Axis = ShipRamp.RampAxis.X;
                    ramp.StartHeight = heights.X;
                    ramp.EndHeight = heights.Y;
                    ramps.Add(ramp);
                }

                layout.Ramps = ramps;
                return layout;
            };
            Assert.That(FlightProblems(built(3.0, false)), Is.Empty, "a roof high over it");
            List<string> low = FlightProblems(built(1.6, false));
            Assert.That(low.Count, Is.EqualTo(1), "0.6 m over its head is too low for anybody");
            if (low.Count != 0)
            {
                Assert.That(low[0], Does.Contain("too low to crawl"));
            }

            List<string> stackedFound = FlightProblems(built(3.0, true));
            Assert.That(
                stackedFound, Is.EqualTo(new List<string> { "ramp 0 at (0.0, -1.0): stacked under another flight" }));

            // And a block across its run over x 1.5…2.5, from the deck up to a metre: more than a step
            // over the treads there, so a body walks into its face (#541).
            ShipLayout blocked = built(3.0, false);
            ShipBlocker block = new ShipBlocker();
            block.Area = new Rect2(1.5, -1.2, 1.0, 2.4);
            block.Top = 1.0;
            blocked.Blockers = new List<ShipBlocker> { block };
            List<string> solid = FlightProblems(blocked);
            Assert.That(solid.Count, Is.EqualTo(1), "a solid standing in its run");
            if (solid.Count != 0)
            {
                Assert.That(solid[0], Does.Contain("a solid stands in its run"));
            }
        }

        [Test]
        public void EveryRoomHasADoorwayABodyGoesOutAndInThrough()
        {
            // The rule bites: the flat deck with a cabin walled round over x -3…0, z -3…0, its one
            // door to starboard, and a flight down along her outside it, test data: beside the door,
            // its side fills the door's mouth; a metre further out, a body walks out and back in.
            Func<double, ShipLayout> cabin = flightAt =>
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                List<ShipBlocker> blockers = new List<ShipBlocker>();
                Rect2[] boxes =
                {
                    new Rect2(-3.1, -3.1, 3.2, Wall),
                    new Rect2(-3.1, -3.1, Wall, 3.2),
                    new Rect2(-0.1, -3.1, Wall, 3.2),
                    new Rect2(-3.1, -0.1, 1.05, Wall),
                    new Rect2(-0.95, -0.1, 1.05, Wall),
                };
                foreach (Rect2 box in boxes)
                {
                    ShipBlocker wall = new ShipBlocker();
                    wall.Area = box;
                    wall.Top = 2.5;
                    blockers.Add(wall);
                }

                layout.Blockers = blockers;
                ShipRoom room = new ShipRoom();
                room.Name = "cabin";
                room.Area = new Rect2(-3.0, -3.0, 3.0, 3.0);
                layout.Rooms = new List<ShipRoom> { room };
                ShipRamp ramp = new ShipRamp();
                ramp.Area = new Rect2(-3.0, flightAt, 4.0, 1.2);
                ramp.Axis = ShipRamp.RampAxis.X;
                ramp.StartHeight = 1.6;
                ramp.EndHeight = 0.0;
                layout.Ramps = new List<ShipRamp> { ramp };
                return layout;
            };
            Assert.That(
                RoomWayProblems(cabin(0.1)),
                Is.EqualTo(new List<string> { "cabin at (-3.0, -3.0): no doorway a body goes out or in through" }),
                "the flight's side in the door's mouth");
            Assert.That(RoomWayProblems(cabin(1.1)), Is.Empty, "clear of it");
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                Assert.That(RoomWayProblems(entry.Value), Is.Empty, entry.Key);
            }
        }

        /// <summary>
        /// Two stairs out of one deck whose heads stand nearer than this are one way up (the Rust
        /// game's ADR 0117): a fight at one corks the other.
        /// </summary>
        private const double OneWay = 3.0;

        /// <summary>A deck of less floor than this may have one way up (ADR 0117): a store or a passage.</summary>
        private const double SmallDeck = 20.0;

        /// <summary>
        /// Ships whose decks and stairs are as the reference laid them out (ADR 0117): a deck of
        /// theirs needs two stairs up, side by side or not, as the Godot game's lint had it.
        /// </summary>
        private static readonly string[] LaidOutByTheReference = { "ships/titanic.json", "ships/small_titanic.json" };

        /// <summary>The middle of a stair's upper edge, in plan.</summary>
        private static Vec2 StairHead(ShipRamp ramp)
        {
            Rect2 area = ramp.Area;
            bool climbsToEnd = ramp.EndHeight > ramp.StartHeight;
            if (ramp.Axis == ShipRamp.RampAxis.X)
            {
                return new Vec2(climbsToEnd ? area.End.X : area.Position.X, area.GetCenter().Y);
            }

            return new Vec2(area.GetCenter().X, climbsToEnd ? area.End.Y : area.Position.Y);
        }

        /// <summary>How many ways up the heads of a deck's stairs make: heads nearer than OneWay, one to the next, are one way.</summary>
        private static int WaysUp(List<Vec2> heads)
        {
            int[] way = new int[heads.Count];
            for (int at = 0; at < way.Length; at++)
            {
                way[at] = at;
            }

            int Root(int at)
            {
                while (way[at] != at)
                {
                    at = way[at];
                }

                return at;
            }

            for (int a = 0; a < heads.Count; a++)
            {
                for (int b = a + 1; b < heads.Count; b++)
                {
                    if ((heads[a] - heads[b]).Length() < OneWay)
                    {
                        way[Root(a)] = Root(b);
                    }
                }
            }

            int ways = 0;
            for (int at = 0; at < way.Length; at++)
            {
                if (Root(at) == at)
                {
                    ways += 1;
                }
            }

            return ways;
        }

        [Test]
        public void StairsSideBySideAreOneWayUp()
        {
            Assert.That(WaysUp(new List<Vec2> { new Vec2(0.0, -0.65), new Vec2(0.0, 0.65) }), Is.EqualTo(1), "a pair that touches");
            Assert.That(WaysUp(new List<Vec2> { new Vec2(0.0, -2.55), new Vec2(0.0, 2.55) }), Is.EqualTo(2), "port and starboard");
            Assert.That(
                WaysUp(new List<Vec2> { new Vec2(0.0, 0.0), new Vec2(2.0, 0.0), new Vec2(4.0, 0.0) }),
                Is.EqualTo(1),
                "a row of heads, each near the next");
            Assert.That(WaysUp(new List<Vec2>()), Is.EqualTo(0));
        }

        /// <summary>
        /// A lower deck needs two ways up, not two stairs (the Rust game's ADR 0117): stairs whose
        /// heads stand within OneWay of each other are one way, and a deck of less floor than
        /// SmallDeck needs one. The Titanics, laid out as the reference had them, keep the Godot
        /// game's count of stairs, side by side or not.
        /// </summary>
        [Test]
        public void EveryLowerDeckHasTwoWaysUp()
        {
            int lowerDecks = 0;
            List<string> wanting = new List<string>();
            foreach (KeyValuePair<string, ShipLayout> entry in Layouts())
            {
                ShipLayout layout = entry.Value;
                Surfaces surfaces = TestData.Surfaces(layout);
                WalkGraph graph = Graph(layout, surfaces);
                bool asLaid = Array.IndexOf(LaidOutByTheReference, entry.Key) >= 0;

                // Per deck below the main deck, its floor and the heads of the stairs out of it.
                SortedDictionary<int, double> floor = new SortedDictionary<int, double>();
                for (int index = 0; index < layout.Platforms.Count; index++)
                {
                    if (layout.Platforms[index].Height < 0.0)
                    {
                        int deck = graph.DeckOf(index);
                        floor.TryGetValue(deck, out double area);
                        floor[deck] = area + layout.Platforms[index].Area.GetArea();
                    }
                }

                Dictionary<int, List<Vec2>> heads = new Dictionary<int, List<Vec2>>();
                for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
                {
                    int[] joined = surfaces.Joins(surfaces.RampSurface(ramp));
                    if (Array.IndexOf(joined, Surfaces.None) >= 0)
                    {
                        continue;
                    }

                    int low = layout.Ramps[ramp].StartHeight < layout.Ramps[ramp].EndHeight ? 0 : 1;
                    int deck = graph.DeckOf(joined[low]);
                    if (floor.ContainsKey(deck))
                    {
                        if (!heads.TryGetValue(deck, out List<Vec2>? held))
                        {
                            held = new List<Vec2>();
                            heads[deck] = held;
                        }

                        held.Add(StairHead(layout.Ramps[ramp]));
                    }
                }

                foreach (KeyValuePair<int, double> deck in floor)
                {
                    lowerDecks += 1;
                    List<Vec2> deckHeads = heads.TryGetValue(deck.Key, out List<Vec2>? found) ? found : new List<Vec2>();
                    int ways = asLaid ? deckHeads.Count : WaysUp(deckHeads);
                    int needed = deck.Value < SmallDeck && !asLaid ? 1 : 2;
                    if (ways < needed)
                    {
                        wanting.Add(
                            entry.Key + ": the deck of zone " + deck.Key + " (" + SimText.Fixed(deck.Value, 1) + " m²) needs "
                            + needed + " ways up, stairs whose heads stand " + OneWay + " m apart; it has " + ways);
                    }
                }
            }

            Assert.That(lowerDecks, Is.GreaterThan(0), "the steamer has a lower deck");
            Assert.That(wanting, Is.Empty, string.Join("\n", wanting));
        }
    }
}

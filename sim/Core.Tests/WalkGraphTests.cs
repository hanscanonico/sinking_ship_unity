using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_walk_graph.gd: the bots' walk graph: rooms and
    /// open decks are zones, doorways and ramps the portals between them; flooded zones are
    /// never on a route, and a route crosses a wall only through a doorway.
    /// </summary>
    [Category("Bots")]
    public class WalkGraphTests
    {
        private const double Inf = double.PositiveInfinity;

        private static WalkGraph Graph(ShipLayout layout, Surfaces surfaces)
        {
            return new WalkGraph(layout, surfaces, TestData.Rules());
        }

        private static SinkSchedule Schedule(ShipLayout layout, SinkScenario scenario)
        {
            return new SinkSchedule(
                scenario, layout.Freeboard, SeedStreams.Derive(1, "sink"), null, null, null, TestData.Root);
        }

        private static ShipPose Pose(ShipLayout layout, SinkScenario scenario)
        {
            return Schedule(layout, scenario).PoseAt(0);
        }

        private static SinkScenario Rows(params double[][] rows)
        {
            return TestData.ScenarioOf(rows);
        }

        private static ShipPose Dry(ShipLayout layout)
        {
            return HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>());
        }

        private static bool Approx(Vec3 one, Vec3 other)
        {
            return SimMath.IsEqualApprox(one.X, other.X)
                && SimMath.IsEqualApprox(one.Y, other.Y)
                && SimMath.IsEqualApprox(one.Z, other.Z);
        }

        /// <summary>The zones a route arrives in, in order.</summary>
        private static List<int> ZonesOn(List<WalkGraph.Portal> route)
        {
            List<int> visited = new List<int>();
            foreach (WalkGraph.Portal leg in route)
            {
                visited.Add(leg.ToZone);
            }

            return visited;
        }

        private static int Room(ShipLayout layout, string roomName)
        {
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                if (layout.Rooms[index].Name == roomName)
                {
                    return index;
                }
            }

            return WalkGraph.None;
        }

        /// <summary>
        /// Seat 0 of a sim walks a graph's steer points toward a goal for up to so many
        /// seconds, or until it stands in that zone off any ramp; returns the zones it passed
        /// through, in order.
        /// </summary>
        private static List<int> Walk(MatchSim sim, WalkGraph graph, int goal, double seconds)
        {
            ShipPose calm = sim.Pose();
            List<int> passed = new List<int>();
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                PlayerState walker = sim.State.Seats[0];
                int zone = graph.ZoneAt(walker.Pos, walker.Surface);
                if (zone != WalkGraph.None && (passed.Count == 0 || passed[passed.Count - 1] != zone))
                {
                    passed.Add(zone);
                }

                if (zone == goal && !sim.Surfaces.IsRamp(walker.Surface))
                {
                    break;
                }

                Vec3[] toward = graph.Steer(walker.Pos, walker.Surface, goal, calm);
                Vec2 move = Vec2.Zero;
                if (toward.Length != 0)
                {
                    move = new Vec2(toward[0].X - walker.Pos.X, toward[0].Z - walker.Pos.Z).Normalized();
                }

                Sims.Step(sim, Sims.Frames(Sims.Frame(0, move)));
            }

            return passed;
        }

        private static ShipPlatform Platform(string name, Rect2 area, double height)
        {
            ShipPlatform platform = new ShipPlatform();
            platform.Name = name;
            platform.Area = area;
            platform.Height = height;
            return platform;
        }

        private static ShipRamp Ramp(Rect2 area, ShipRamp.RampAxis axis, double start, double end)
        {
            ShipRamp ramp = new ShipRamp();
            ramp.Area = area;
            ramp.Axis = axis;
            ramp.StartHeight = start;
            ramp.EndHeight = end;
            return ramp;
        }

        /// <summary>
        /// A ground deck with a high platform in the middle, reached two ways: up by the
        /// bow through one mid-height platform, or up by the stern through another.
        /// </summary>
        private static ShipLayout TwoWayLayout()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 1.0;
            layout.MinSeats = 1;
            layout.MaxSeats = 1;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("ground", new Rect2(-16.0, -6.0, 32.0, 12.0), 0.0),
                Platform("bow perch", new Rect2(10.0, -2.0, 4.0, 4.0), 1.0),
                Platform("stern perch", new Rect2(-14.0, -2.0, 4.0, 4.0), 1.0),
                Platform("top", new Rect2(-2.0, -2.0, 4.0, 4.0), 2.0),
            };
            layout.Ramps = new List<ShipRamp>
            {
                Ramp(new Rect2(11.0, 2.0, 2.0, 3.0), ShipRamp.RampAxis.Z, 1.0, 0.0),
                Ramp(new Rect2(2.0, -1.0, 8.0, 2.0), ShipRamp.RampAxis.X, 2.0, 1.0),
                Ramp(new Rect2(-13.0, 2.0, 2.0, 3.0), ShipRamp.RampAxis.Z, 1.0, 0.0),
                Ramp(new Rect2(-10.0, -1.0, 8.0, 2.0), ShipRamp.RampAxis.X, 1.0, 2.0),
            };
            return layout;
        }

        [Test]
        public void PathFromMainDeckToTheBridge()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int boatDeck = graph.DeckOf(TestData.PlatformNamed(layout, "boat deck"));
            int bridge = graph.DeckOf(TestData.PlatformNamed(layout, "bridge"));
            ShipPose calm = Pose(layout, TestData.Calm());
            Vec3 start = new Vec3(-10.5, 0.0, 2.5);
            int on = surfaces.Under(start, TestData.Rules().StepHeight);
            List<WalkGraph.Portal> route = graph.Route(start, on, bridge, calm);
            Assert.That(ZonesOn(route), Is.EqualTo(new List<int> { boatDeck, bridge }), "up to the boat deck, then on up");
            Vec3 top = new Vec3(-2.5, 4.7, 0.0).Held();
            Assert.That(graph.Route(top, surfaces.Under(top, 0.1), bridge, calm), Is.Empty, "already there");

            // Walked in the sim, one steer point at a time from the foredeck, where nothing
            // stands between it and the first ramp, the route gets a body there.
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, new Vec3(10.5, 0.0, 3.0));
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 0.0));
            Walk(sim, graph, bridge, 20.0);
            PlayerState walker = sim.State.Seats[0];
            Assert.That(graph.ZoneAt(walker.Pos, walker.Surface), Is.EqualTo(bridge), "the walk reached the bridge");
            Assert.That(walker.Pos.Y, Is.EqualTo(4.7).Within(0.0001));
        }

        [Test]
        public void PathFromTheHoldToThePoopDeck()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int hold = Room(layout, "forward hold");
            int poopDeck = graph.DeckOf(TestData.PlatformNamed(layout, "poop deck"));
            ShipPose calm = Pose(layout, TestData.Calm());
            Vec3 start = new Vec3(8.0, -2.6, -2.0).Held();
            int on = surfaces.Under(start, TestData.Rules().StepHeight);
            Assert.That(graph.ZoneAt(start, on), Is.EqualTo(hold), "it starts in the hold");
            List<WalkGraph.Portal> route = graph.Route(start, on, poopDeck, calm);
            Assert.That(route, Is.Not.Empty, "there is a way up");
            Assert.That(route[0].FromZone, Is.EqualTo(hold));
            Assert.That(route[route.Count - 1].ToZone, Is.EqualTo(poopDeck), "it ends on the poop deck");
            int climbs = 0;
            foreach (WalkGraph.Portal leg in route)
            {
                if (leg.Ramp != WalkGraph.None && leg.Exit.Y > leg.Entry.Y && leg.Entry.Y < 0.0)
                {
                    climbs += 1;
                }
            }

            Assert.That(climbs, Is.EqualTo(1), "one stair up out of the lower deck");

            // Walked in the sim, the steer points take a body out of the hold, up a stair and
            // onto the main deck. (On deck, going round the deckhouse is local steering — a
            // bot's, not the graph's.)
            int mainDeck = graph.DeckOf(TestData.PlatformNamed(layout, "main deck"));
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 3.0));
            List<int> passed = Walk(sim, graph, mainDeck, 20.0);
            Assert.That(passed, Is.EqualTo(new List<int> { hold, mainDeck }), "out of the hold and up on deck");
            Assert.That(sim.State.Seats[0].Pos.Y, Is.EqualTo(0.0));
        }

        [Test]
        public void AWayOutOfTheStokeholdAndNoneBackIntoItFlooded()
        {
            // The steamer's stokehold, down on her tank top (#74): a body under its galleries
            // finds its way out up a stair to them, round them, through a bulkhead's doorway and
            // up on deck; once its floor is under, no route goes down into it, though its
            // galleries stay dry. Dry inside her, though under her waterline, as the physics has
            // her before the hit.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int stokehold = Room(layout, "stokehold");
            List<int> galleries = new List<int>();
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                // Her galleries are named as they are since the Rust game's ADR 0117.
                string name = layout.Rooms[index].Name;
                if (name == "engine room" || name.EndsWith("engine room gallery", StringComparison.Ordinal))
                {
                    galleries.Add(index);
                }
            }

            Assert.That(galleries.Count, Is.EqualTo(4), "aft, forward and either side of the opening");
            int mainDeck = graph.DeckOf(TestData.PlatformNamed(layout, "main deck"));
            ShipPose dry = Dry(layout);
            Vec3 start = new Vec3(-1.5, -4.6, -2.0).Held();
            int on = surfaces.Under(start, step);
            Assert.That(graph.ZoneAt(start, on), Is.EqualTo(stokehold), "it starts in the stokehold");
            List<WalkGraph.Portal> route = graph.Route(start, on, mainDeck, dry);
            Assert.That(route, Is.Not.Empty, "there is a way up out of it");
            Assert.That(galleries, Does.Contain(route[0].ToZone), "up a stair to its galleries");
            Assert.That(route[route.Count - 1].ToZone, Is.EqualTo(mainDeck), "and on up to the main deck");

            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 3.0));
            HeldPose.Hold(sim, dry);
            List<int> passed = Walk(sim, graph, mainDeck, 20.0);
            Assert.That(passed[0], Is.EqualTo(stokehold));
            Assert.That(passed[passed.Count - 1], Is.EqualTo(mainDeck), "walked out of it and up on deck");

            // A metre of water over its floor, a metre under its galleries.
            ShipPose flooded = HeldPose.Flooded(
                layout, -layout.Freeboard, new Dictionary<string, double[]> { { "engine_room", new[] { -3.6 } } });
            Assert.That(graph.Flooded(stokehold, flooded), Is.True, "its floor under");
            foreach (int room in galleries)
            {
                Assert.That(graph.Flooded(room, flooded), Is.False, "its galleries dry");
            }

            Vec3 gallery = new Vec3(-2.0, -2.6, 2.5).Held();
            int onGallery = surfaces.Under(gallery, step);
            Assert.That(graph.ZoneAt(gallery, onGallery), Is.EqualTo(Room(layout, "engine room")));
            Assert.That(graph.Route(gallery, onGallery, stokehold, dry), Is.Not.Empty, "down it, dry");
            Assert.That(graph.Route(gallery, onGallery, stokehold, flooded), Is.Empty, "never flooded");
        }

        [Test]
        public void PathsCrossWallsOnlyThroughDoors()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int doorways = 0;
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                Vec3 along = new Vec3(portal.Along.X, 0.0, portal.Along.Y);
                Vec3 before = (portal.Entry - (along * rules.BodyRadius * 2.0)).Held();
                Vec3 past = (portal.Exit + (along * rules.BodyRadius * 2.0)).Held();
                if (portal.Ramp == WalkGraph.None)
                {
                    doorways += 1;

                    // A doorway is a gap at least a body wide, and nothing stands across the
                    // walk straight through its middle.
                    Assert.That(portal.HalfWidth * 2.0, Is.GreaterThanOrEqualTo(rules.BodyRadius * 2.0));
                    Assert.That(
                        surfaces.Blocked(before, past, rules.BodyHeight, rules.StepHeight),
                        Is.False,
                        "doorway at " + portal.Entry + " is clear");
                }

                Assert.That(portal.FromZone, Is.Not.EqualTo(portal.ToZone));
            }

            Assert.That(doorways, Is.GreaterThan(0));

            // Rooms that share a wall and no doorway have no way between them: a lower deck cabin
            // is entered from the corridor or up a scuttle from the shaft tunnel under it (#148),
            // the aft port one also by the watertight door from the aft stores (the Rust game's
            // ADR 0117), never through a wall.
            List<int> cabins = new List<int>
            {
                Room(layout, "aft port cabin"), Room(layout, "middle port cabin"), Room(layout, "forward port cabin"),
            };
            int corridor = Room(layout, "cabin corridor");
            int under = Room(layout, "shaft tunnel");
            int aftStores = Room(layout, "aft stores");
            bool Way(int cabin, int other, bool upFromUnder)
            {
                return other == corridor || (other == under && upFromUnder) || (cabin == cabins[0] && other == aftStores);
            }

            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                bool upFromUnder = portal.Ramp != WalkGraph.None;
                if (cabins.Contains(portal.FromZone))
                {
                    Assert.That(
                        Way(portal.FromZone, portal.ToZone, upFromUnder),
                        Is.True,
                        "out of a cabin only into the corridor, down to the shaft tunnel or aft to the aft stores");
                }

                if (cabins.Contains(portal.ToZone))
                {
                    Assert.That(
                        Way(portal.ToZone, portal.FromZone, upFromUnder),
                        Is.True,
                        "into a cabin only from the corridor, up from the shaft tunnel or from the aft stores");
                }
            }

            // And a walk from the engine room to the saloon goes up the inner stair and through
            // doorways — the straight line between them crosses walls and decks.
            int engineRoom = Room(layout, "engine room");
            int saloon = Room(layout, "saloon");
            Vec3 start = new Vec3(-2.0, -2.6, -3.5).Held();
            ShipPose calm = Pose(layout, TestData.Calm());
            List<WalkGraph.Portal> route = graph.Route(start, surfaces.Under(start, rules.StepHeight), saloon, calm);
            Assert.That(route, Is.Not.Empty);
            Assert.That(route[0].FromZone, Is.EqualTo(engineRoom));
            Assert.That(route[route.Count - 1].ToZone, Is.EqualTo(saloon));
            Assert.That(route[route.Count - 1].Ramp, Is.EqualTo(WalkGraph.None), "into the saloon through a doorway");
        }

        /// <summary>
        /// Just short of the head of the steamer's port stair from the boat deck down to the main
        /// deck, within its width but a hand outside the line a body walks down it lined up, a body
        /// walks on onto the stair, closing on that line as it goes: it is at the head (#543). On
        /// main it turned square to the stair there, to the middle of its head, and a bot down off
        /// the bridge reversed its walk at the head on its way on down. A body as far short of the
        /// head but too far out to the side to line up by it, its shoulder over the stair's side,
        /// still goes to the head's middle first.
        /// </summary>
        [Test]
        public void ABodyAtAStairsHeadWithinItsWidthWalksOnOntoIt()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            Vec3 head = new Vec3(3.0, 2.5, -2.7).Held();
            WalkGraph.Portal? leg = null;
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                if (portal.Ramp != WalkGraph.None && Approx(portal.Entry, head))
                {
                    leg = portal;
                }
            }

            Assert.That(leg, Is.Not.Null, "the stair down from the boat deck's head there");
            double step = TestData.Rules().StepHeight;
            Vec3 at = (head + new Vec3(-0.05, 0.0, 0.31).Held()).Held();
            double linedUp = leg!.HalfWidth - TestData.Rules().BodyRadius;
            Assert.That(Math.Abs(at.Z - head.Z), Is.GreaterThan(linedUp), "outside the line a body walks it lined up");
            Assert.That(Math.Abs(at.Z - head.Z), Is.LessThan(leg.HalfWidth), "within its width");
            Vec3 aim = graph.Toward(leg, at, surfaces.Under(at, step));
            Vec2 walk = new Vec2(aim.X - at.X, aim.Z - at.Z).Normalized();
            Assert.That(walk.Dot(leg.Along), Is.GreaterThan(0.8), "on along the stair: " + walk);
            Assert.That(walk.Y * Math.Sign(at.Z - head.Z), Is.LessThan(0.0), "closing on its line");
            Vec3 further = (head + new Vec3(-0.05, 0.0, leg.HalfWidth - 0.05).Held()).Held();
            aim = graph.Toward(leg, further, surfaces.Under(further, step));
            walk = new Vec2(aim.X - further.X, aim.Z - further.Z).Normalized();
            Assert.That(walk.Dot(leg.Along), Is.LessThan(0.5), "from further out, to the head's middle: " + walk);
        }

        [Test]
        public void PathAvoidsARampWhoseFootIsUnder()
        {
            ShipLayout layout = TestData.Layout("steamer");
            int mainDeck = TestData.PlatformNamed(layout, "main deck");
            int boatDeck = TestData.PlatformNamed(layout, "boat deck");
            int poopDeck = TestData.PlatformNamed(layout, "poop deck");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);

            // Down by the head far enough that the sea stands over the feet of the ramps up
            // to the boat deck, while the middles of the main deck and the boat deck are dry.
            ShipPose byTheHead = Pose(layout, Rows(new[] { 0.0, 2.4, 8.0, 0.0 }));
            Assert.That(graph.Flooded(graph.DeckOf(mainDeck), byTheHead), Is.False);
            Assert.That(graph.Flooded(graph.DeckOf(boatDeck), byTheHead), Is.False);
            int feet = 0;
            for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
            {
                int[] joined = surfaces.Joins(surfaces.RampSurface(ramp));
                int found = Array.IndexOf(joined, boatDeck);
                if (found != -1 && layout.Platforms[joined[1 - found]].Height == 0.0)
                {
                    feet += 1;
                    Vec3 foot = layout.Ramps[ramp].EndPoint(1 - found);
                    Assert.That(surfaces.Wet(foot, byTheHead), Is.True, "ramp " + ramp + "'s foot is under");
                }
            }

            Assert.That(feet, Is.GreaterThan(0));

            Vec3 abaft = new Vec3(-10.5, 0.0, 2.5);
            int on = surfaces.Under(abaft, TestData.Rules().StepHeight);
            Assert.That(graph.Route(abaft, on, graph.DeckOf(boatDeck), byTheHead), Is.Empty, "no way up");
            Assert.That(
                graph.HighestReachable(abaft, on, byTheHead),
                Is.EqualTo(graph.DeckOf(poopDeck)),
                "the high ground it can still reach");
        }

        /// <summary>
        /// Down by the head, the bridge stands highest now. Seen settling further by the head
        /// over its window, the water under the bridge and the decks forward of it has come up
        /// faster than under the poop deck, and the bot marks them down by what it saw: the
        /// poop deck is its refuge — read off what it has seen, never her lean carried on. A
        /// level ship seen settling evenly keeps the highest ground.
        /// </summary>
        [Test]
        public void TheRefugeIsMarkedDownByTheWaterSeenRising()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int bridge = graph.DeckOf(TestData.PlatformNamed(layout, "bridge"));
            int poopDeck = graph.DeckOf(TestData.PlatformNamed(layout, "poop deck"));
            Vec3 abaft = new Vec3(-10.5, 0.0, 2.5);
            int on = surfaces.Under(abaft, TestData.Rules().StepHeight);
            BotProfile normal = TestData.Bot();
            SinkSchedule settling = Schedule(
                layout, Rows(new[] { 0.0, 0.0, 2.0, 0.0 }, new[] { 10.0, 1.5, 7.0, 0.0 }));
            BotRefuge refuge = new BotRefuge(graph, normal);
            ShipPose then = settling.PoseAt(0);
            refuge.Choose(graph.Search(abaft, on, then), then, 0, WalkGraph.None);
            ShipPose now = settling.PoseAt(Ticks.FromSeconds(10.0));
            WalkSearch found = graph.Search(abaft, on, now);
            Assert.That(graph.HighestIn(found, now), Is.EqualTo(bridge), "the bridge stands highest now");
            Assert.That(
                refuge.Choose(found, now, Ticks.FromSeconds(10.0), WalkGraph.None),
                Is.EqualTo(poopDeck),
                "the water seen rising, the poop deck");
            SinkSchedule even = Schedule(
                layout, Rows(new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 10.0, 0.6, 0.0, 0.0 }));
            BotRefuge level = new BotRefuge(graph, normal);
            ShipPose first = even.PoseAt(0);
            level.Choose(graph.Search(abaft, on, first), first, 0, WalkGraph.None);
            ShipPose last = even.PoseAt(Ticks.FromSeconds(10.0));
            WalkSearch allOfIt = graph.Search(abaft, on, last);
            Assert.That(
                level.Choose(allOfIt, last, Ticks.FromSeconds(10.0), WalkGraph.None),
                Is.EqualTo(graph.HighestIn(allOfIt, last)),
                "settling evenly, the highest ground");
        }

        /// <summary>
        /// A deck with a perch either side, one height, each up its own stair: the deck leans
        /// to neither by more than its heel, so which perch it rises by is a coin a heel
        /// swinging across would flip.
        /// </summary>
        private static ShipLayout TwoPerchLayout()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("deck", new Rect2(-8.0, -12.0, 16.0, 24.0), 0.0),
                Platform("port perch", new Rect2(-2.0, -10.0, 4.0, 4.0), 1.0),
                Platform("starboard perch", new Rect2(-2.0, 6.0, 4.0, 4.0), 1.0),
            };
            layout.Ramps = new List<ShipRamp>
            {
                Ramp(new Rect2(2.0, -10.0, 3.0, 4.0), ShipRamp.RampAxis.X, 1.0, 0.0),
                Ramp(new Rect2(2.0, 6.0, 3.0, 4.0), ShipRamp.RampAxis.X, 1.0, 0.0),
            };
            return layout;
        }

        /// <summary>
        /// A refuge once made for holds while the heel swings across by a little, and through
        /// a lurch however far: neither is the way she founders.
        /// </summary>
        [Test]
        public void ARefugeHoldsThroughAHeelSwingingAcross()
        {
            ShipLayout layout = TwoPerchLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            BotProfile normal = TestData.Bot();
            Vec3 start = new Vec3(-5.0, 0.0, 0.0);
            int on = surfaces.Under(start, TestData.Rules().StepHeight);
            List<int> refuges = new List<int>();
            foreach (double heelDeg in new[] { 3.0, -3.0 })
            {
                ShipPose pose = Pose(layout, Sims.Tilted(0.0, heelDeg));
                BotRefuge afresh = new BotRefuge(graph, normal);
                refuges.Add(afresh.Choose(graph.Search(start, on, pose), pose, 0, WalkGraph.None));
            }

            Assert.That(refuges[0], Is.Not.EqualTo(refuges[1]), "afresh, each heel has the other perch higher");
            BotRefuge refuge = new BotRefuge(graph, normal);
            ShipPose swung = Pose(layout, Sims.Tilted(0.0, -0.3));
            WalkSearch found = graph.Search(start, on, swung);
            Assert.That(refuge.Choose(found, swung, 0, refuges[0]), Is.EqualTo(refuges[0]), "kept");
            SinkScenario lurch = TestData.WithEvents(
                Sims.Tilted(0.0, 3.0), new List<SinkEvent> { TestData.Lurch(0.0, -15.0, 3.0, 0.0) });
            ShipPose lurching = Schedule(layout, lurch).PoseAt(45);
            Assert.That(lurching.Lurch, Is.Not.EqualTo(0.0), "a lurch is under way");
            found = graph.Search(start, on, lurching);
            Assert.That(
                new BotRefuge(graph, normal).Choose(found, lurching, 45, WalkGraph.None),
                Is.EqualTo(refuges[1]),
                "the lurch heels it the second way");
            Assert.That(refuge.Choose(found, lurching, 45, refuges[0]), Is.EqualTo(refuges[0]), "kept through it");
        }

        [Test]
        public void PathAvoidsFloodedPlatforms()
        {
            ShipLayout layout = TwoWayLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int ground = TestData.PlatformNamed(layout, "ground");
            int bowPerch = graph.DeckOf(TestData.PlatformNamed(layout, "bow perch"));
            int sternPerch = graph.DeckOf(TestData.PlatformNamed(layout, "stern perch"));
            int top = graph.DeckOf(TestData.PlatformNamed(layout, "top"));
            Assert.That(layout.Problems(1).Count, Is.EqualTo(1), "only the missing spawn is wrong with it");
            ShipPose calm = Pose(layout, TestData.Calm());

            // Down by the head and level otherwise: the bow perch is under at its middle,
            // the stern perch and the top are not.
            ShipPose byTheHead = Pose(layout, Rows(new[] { 0.0, 0.0, 10.0, 0.0 }));
            Assert.That(graph.Flooded(bowPerch, byTheHead), Is.True);
            Assert.That(graph.Flooded(sternPerch, byTheHead), Is.False);
            Assert.That(graph.Flooded(top, byTheHead), Is.False);

            Vec3 forward = new Vec3(12.0, 0.0, 5.5);
            List<int> dry = ZonesOn(graph.Route(forward, ground, top, calm));
            Assert.That(dry, Is.EqualTo(new List<int> { bowPerch, top }), "dry: the short way, by the bow");
            List<int> flooded = ZonesOn(graph.Route(forward, ground, top, byTheHead));
            Assert.That(flooded, Is.EqualTo(new List<int> { sternPerch, top }), "flooded: round by the stern");
            Assert.That(graph.Route(forward, ground, bowPerch, byTheHead), Is.Empty, "never onto it");
        }

        [Test]
        public void RoutesNeverEndOnADeckGivingWay()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int bridge = graph.DeckOf(TestData.PlatformNamed(layout, "bridge"));
            int boatDeck = TestData.PlatformNamed(layout, "boat deck");
            Vec3 from = new Vec3(-5.0, 2.5, -2.0);
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(4.0, "bridge", 2.0) });
            SinkSchedule schedule = Schedule(layout, scenario);
            ShipPose standing = schedule.PoseAt(0);
            Assert.That(graph.HighestReachable(from, boatDeck, standing), Is.EqualTo(bridge), "while it stands");
            Assert.That(graph.Route(from, boatDeck, bridge, standing), Is.Not.Empty);
            foreach (int tick in new[] { Ticks.FromSeconds(3.0), Ticks.FromSeconds(5.0) })
            {
                ShipPose pose = schedule.PoseAt(tick);
                Assert.That(graph.Doomed(bridge, pose), Is.True);
                Assert.That(graph.HighestReachable(from, boatDeck, pose), Is.Not.EqualTo(bridge), "tick " + tick);
                Assert.That(graph.Route(from, boatDeck, bridge, pose), Is.Empty, "tick " + tick);
            }
        }

        [Test]
        public void RouteLeadsOutFromUnderAStair()
        {
            // Under the inner stair's head in the engine room, where bots used to stand pressing
            // into it: the steer points take a body out to the stair's side, round to its foot,
            // and up it into the deckhouse hall.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            Vec3 start = new Vec3(-0.7, -2.6, -2.0).Held();
            Assert.That(graph.ZoneAt(start, surfaces.Under(start, 0.1)), Is.EqualTo(Room(layout, "engine room")));
            int hall = Room(layout, "deckhouse hall");
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 0.0));
            List<int> passed = Walk(sim, graph, hall, 10.0);
            Assert.That(passed[passed.Count - 1], Is.EqualTo(hall), "up in the deckhouse hall");
        }

        /// <summary>
        /// The cheapest way to every zone from a point, by the plainest Dijkstra
        /// there is — every zone looked at for the cheapest each round — over the same
        /// portals, rules and pose as the graph's own search.
        /// </summary>
        private static double[] ReferenceCosts(WalkGraph graph, Surfaces surfaces, Vec3 fromPos, ShipPose pose)
        {
            double[] cost = new double[graph.ZoneCount()];
            Array.Fill(cost, Inf);
            Vec3[] arrived = new Vec3[graph.ZoneCount()];
            bool[] done = new bool[graph.ZoneCount()];
            int start = graph.ZoneAt(fromPos, surfaces.Under(fromPos, 0.1));
            cost[start] = 0.0;
            arrived[start] = fromPos;
            while (true)
            {
                int zone = -1;
                for (int index = 0; index < graph.ZoneCount(); index++)
                {
                    if (!done[index] && cost[index] < Inf && (zone == -1 || cost[index] < cost[zone]))
                    {
                        zone = index;
                    }
                }

                if (zone == -1)
                {
                    return cost;
                }

                done[zone] = true;
                foreach (WalkGraph.Portal portal in graph.Portals())
                {
                    int other = portal.ToZone;
                    if (portal.FromZone != zone || done[other])
                    {
                        continue;
                    }

                    if (graph.Flooded(other, pose) || graph.Doomed(other, pose))
                    {
                        continue;
                    }

                    if (surfaces.Wet(portal.Entry, pose) || surfaces.Wet(portal.Exit, pose))
                    {
                        continue;
                    }

                    double through = cost[zone]
                        + arrived[zone].DistanceTo(portal.Entry)
                        + portal.Entry.DistanceTo(portal.Exit);
                    if (through < cost[other])
                    {
                        cost[other] = through;
                        arrived[other] = portal.Exit;
                    }
                }
            }
        }

        [Test]
        public void DetourGoesRoundThroughTheDeckhouse()
        {
            // From the pocket forward of the deckhouse, the starboard strip lies behind the side
            // of the stair up to the boat deck: the way round is in at the deckhouse's forward
            // doorway and out at one on its starboard side — never back out the way it came.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            ShipPose calm = Pose(layout, TestData.Calm());
            Vec3 pocket = new Vec3(3.4, 0.0, 1.5).Held();
            Vec3 strip = new Vec3(1.5, 0.0, 4.2).Held();
            int deck = graph.ZoneAt(pocket, surfaces.Under(pocket, TestData.Rules().StepHeight));
            Assert.That(graph.ZoneAt(strip, surfaces.Under(strip, 0.35)), Is.EqualTo(deck), "one open deck");
            List<WalkGraph.Portal> legs = graph.Detour(pocket, surfaces.Under(pocket, 0.35), strip, calm);
            Assert.That(legs.Count, Is.GreaterThan(1), "a way round");
            Assert.That(legs[0].FromZone, Is.EqualTo(deck), "out of the deck");
            Assert.That(legs[0].ToZone, Is.EqualTo(Room(layout, "saloon")), "into the saloon");
            Assert.That(legs[legs.Count - 1].ToZone, Is.EqualTo(deck), "back onto the deck");
            Assert.That(legs[legs.Count - 1].Exit.Z, Is.GreaterThan(3.0), "by a starboard doorway");
            foreach (WalkGraph.Portal leg in legs)
            {
                Assert.That(leg.Ramp, Is.EqualTo(WalkGraph.None), "through doorways only");
            }
        }

        private static readonly Vec3[] Starts =
        {
            new Vec3(-10.5, 0.0, 2.5), new Vec3(-2.0, -2.6, -3.5).Held(), new Vec3(-17.0, 1.2, 0.0).Held(),
        };

        [Test]
        public void OneSearchFindsTheCheapestRoutesAndTheHighGround()
        {
            // One search a think: from it, every route and the highest zone are what a search
            // per question used to give, and its costs are a plain Dijkstra's — dry, and with the
            // lower deck flooding.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            ShipPose flooding = Pose(layout, Rows(new[] { 0.0, layout.Freeboard - 2.0, 4.0, 0.0 }));
            foreach (ShipPose pose in new[] { Pose(layout, TestData.Calm()), flooding })
            {
                foreach (Vec3 start in Starts)
                {
                    int on = surfaces.Under(start, 0.1);
                    WalkSearch found = graph.Search(start, on, pose);
                    double[] reference = ReferenceCosts(graph, surfaces, start, pose);
                    for (int zone = 0; zone < graph.ZoneCount(); zone++)
                    {
                        if (double.IsPositiveInfinity(reference[zone]))
                        {
                            Assert.That(found.Costs()[zone], Is.EqualTo(Inf), start + " to " + zone);
                        }
                        else
                        {
                            Assert.That(
                                found.Costs()[zone], Is.EqualTo(reference[zone]).Within(0.0001), start + " to " + zone);
                        }

                        Assert.That(
                            graph.RouteIn(found, zone), Is.EqualTo(graph.Route(start, on, zone, pose)), "route " + zone);
                    }

                    Assert.That(graph.HighestIn(found, pose), Is.EqualTo(graph.HighestReachable(start, on, pose)));
                }
            }
        }

        [Test]
        public void ASearchAskedLazilyAnswersAsOneRunToItsEnd()
        {
            // The think asks a search a few zones' costs and ways, and which zones it reaches:
            // asked in any order, settling only so far, it answers as one run to its end — and
            // what it reaches is every zone that run gives a cost.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            ShipPose flooding = Pose(layout, Rows(new[] { 0.0, layout.Freeboard - 2.0, 4.0, 0.0 }));
            SimRng rng = new SimRng(410);
            foreach (ShipPose pose in new[] { Pose(layout, TestData.Calm()), flooding })
            {
                foreach (Vec3 start in Starts)
                {
                    int on = surfaces.Under(start, 0.1);
                    WalkSearch whole = graph.Search(start, on, pose);
                    double[] costs = whole.Costs();
                    WalkSearch lazy = graph.Search(start, on, pose);
                    byte[] reached = lazy.Reached();
                    int[] order = new int[graph.ZoneCount()];
                    for (int at = 0; at < order.Length; at++)
                    {
                        order[at] = at;
                    }

                    for (int at = 0; at < order.Length; at++)
                    {
                        int other = rng.RandiRange(at, order.Length - 1);
                        int swap = order[at];
                        order[at] = order[other];
                        order[other] = swap;
                    }

                    foreach (int zone in order)
                    {
                        Assert.That(reached[zone] == 1, Is.EqualTo(costs[zone] < Inf), "reaches " + zone);
                        double within = rng.RandfRange(0.0, 40.0);
                        double near = lazy.CostTo(zone, within);
                        Assert.That(near, Is.EqualTo(costs[zone] <= within ? costs[zone] : Inf), "within " + zone);
                        Assert.That(lazy.CostTo(zone), Is.EqualTo(costs[zone]), "cost to " + zone);
                        Assert.That(lazy.WayTo(zone), Is.EqualTo(whole.WayTo(zone)), "way to " + zone);
                    }

                    Assert.That(lazy.Costs(), Is.EqualTo(costs));
                }
            }
        }

        [Test]
        public void FloodAnswersAreWorkedOutAfreshForEachPose()
        {
            // The graph keeps what a pose says of its zones for as long as it is asked about that
            // pose: the next pose is never answered from the last one.
            ShipLayout layout = TwoWayLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int bowPerch = graph.DeckOf(TestData.PlatformNamed(layout, "bow perch"));
            ShipPose calm = Pose(layout, TestData.Calm());
            ShipPose byTheHead = Pose(layout, Rows(new[] { 0.0, 0.0, 10.0, 0.0 }));
            for (int round = 0; round < 2; round++)
            {
                Assert.That(graph.Flooded(bowPerch, calm), Is.False, "calm, round " + round);
                Assert.That(graph.Flooded(bowPerch, byTheHead), Is.True, "by the head, round " + round);
                Assert.That(graph.WorldHeight(bowPerch, calm), Is.GreaterThan(graph.WorldHeight(bowPerch, byTheHead)));
                Assert.That(
                    graph.LowestAboveWater(bowPerch, calm), Is.GreaterThan(graph.LowestAboveWater(bowPerch, byTheHead)));
            }
        }

        [Test]
        public void NoZonesMeetWithinJumpHeightSoBotsNeverJump()
        {
            // A hop would be a portal between two zones whose platforms meet at an edge too high
            // to step and low enough to jump: the steamer has none — its hatch is a perch inside
            // one zone — so the graph has no hop to offer, and bots never press jump.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            for (int first = 0; first < layout.Platforms.Count; first++)
            {
                for (int second = 0; second < layout.Platforms.Count; second++)
                {
                    ShipPlatform a = layout.Platforms[first];
                    ShipPlatform b = layout.Platforms[second];
                    double rise = b.Height - a.Height;
                    if (rise <= rules.StepHeight || rise > rules.JumpHeight)
                    {
                        continue;
                    }

                    if (graph.DeckOf(first) == graph.DeckOf(second))
                    {
                        continue;
                    }

                    Assert.That(a.Area.Grow(0.001).Intersects(b.Area), Is.False, a.Name + " meets " + b.Name + " a hop up");
                }
            }

            MatchConfig config = TestData.Config(8, TestData.Scenario("steamer_open_sea"), 1701, layout);
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, TestData.Bot()));
            runner.Run(20 * Ticks.Rate);
            for (int tick = runner.InputLog.FirstTick; tick < runner.InputLog.LastTick() + 1; tick++)
            {
                for (int seat = 0; seat < config.Seats; seat++)
                {
                    if (runner.InputLog.Frame(tick, seat)!.Value.IsHeld(InputFrame.Jump))
                    {
                        Assert.Fail("seat " + seat + " jumped at tick " + tick);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// The steamer with a roof a metre over the floor of her aft port cabin, aft of
        /// x −10.4, the cabin marked a crawl space — test data, no ship has one yet.
        /// </summary>
        private static ShipLayout CrawlCabinLayout()
        {
            ShipLayout layout = TestData.Layout("steamer");
            layout.Platforms.Add(Platform("cabin roof", new Rect2(-12.9, -4.7, 2.5, 4.0), -1.6));
            int cabin = Room(layout, "aft port cabin");
            ShipRoom crawlSpace = layout.Rooms[cabin].Copy();
            crawlSpace.CrawlSpace = true;
            layout.Rooms[cabin] = crawlSpace;
            return layout;
        }

        [Test]
        public void AWayOutOfACrawlSpaceToTheMainDeckAndNoneIntoItFlooded()
        {
            // A body crawling under the cabin's roof finds its way out of the cabin, crawling
            // then walking, and on up to the main deck — and walks it; once the cabin's floor is
            // under, no route goes back into it.
            ShipLayout layout = CrawlCabinLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int cabin = Room(layout, "aft port cabin");
            int mainDeck = graph.DeckOf(TestData.PlatformNamed(layout, "main deck"));
            ShipPose dry = Dry(layout);
            Vec3 start = new Vec3(-11.5, -2.6, -1.5).Held();
            int on = surfaces.Under(start, step);
            Assert.That(graph.ZoneAt(start, on), Is.EqualTo(cabin), "it starts in the crawl space");
            List<WalkGraph.Portal> route = graph.Route(start, on, mainDeck, dry);
            Assert.That(route, Is.Not.Empty, "there is a way out of it");
            Assert.That(route[route.Count - 1].ToZone, Is.EqualTo(mainDeck), "up to the main deck");

            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 3.0));
            HeldPose.Hold(sim, dry);
            List<int> passed = Walk(sim, graph, mainDeck, 30.0);
            Assert.That(passed[0], Is.EqualTo(cabin));
            Assert.That(passed[passed.Count - 1], Is.EqualTo(mainDeck), "crawled out of it and walked up on deck");

            Vec3 deck = new Vec3(-10.5, 0.0, 2.5);
            int onDeck = surfaces.Under(deck, step);
            Assert.That(graph.Route(deck, onDeck, cabin, dry), Is.Not.Empty, "down into it, dry");
            ShipPose flooded = HeldPose.Flooded(
                layout, -layout.Freeboard, new Dictionary<string, double[]> { { "aft_cabins", new[] { -2.0 } } });
            Assert.That(graph.Flooded(cabin, flooded), Is.True, "its floor under");
            Assert.That(graph.Route(deck, onDeck, cabin, flooded), Is.Empty, "never flooded");
        }

        [Test]
        public void ACrawlSpaceIsCostedAtCrawlSpeed()
        {
            // The flat deck with a room under a roof over x 0…4, open at both ends — test data. A
            // body a metre in from its aft end is a metre's walk from the deck, or that metre at
            // crawl_speed when the room is a crawl space: walk_speed / crawl_speed metres walked.
            BrawlRules rules = TestData.Rules();
            foreach (bool crawlSpace in new[] { false, true })
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                ShipPlatform roof = new ShipPlatform();
                roof.Area = new Rect2(0.0, -4.0, 4.0, 8.0);
                roof.Height = 1.0;
                layout.Platforms.Add(roof);
                ShipRoom room = new ShipRoom();
                room.Name = "crawlway";
                room.Area = roof.Area;
                room.CrawlSpace = crawlSpace;
                layout.Rooms = new List<ShipRoom> { room };
                Surfaces surfaces = TestData.Surfaces(layout);
                WalkGraph graph = Graph(layout, surfaces);
                Vec3 start = new Vec3(1.0, 0.0, 0.0);
                int on = surfaces.Under(start, rules.StepHeight);
                Assert.That(graph.ZoneAt(start, on), Is.EqualTo(0), "in the room");
                WalkSearch found = graph.Search(start, on, Pose(layout, TestData.Calm()));
                double pace = crawlSpace ? rules.WalkSpeed / rules.CrawlSpeed : 1.0;
                Assert.That(
                    found.Costs()[graph.DeckOf(0)], Is.EqualTo(pace).Within(0.0001), "crawl space " + crawlSpace);
            }
        }

        private static void ShutEvery(ShipLayout layout, ShipPose pose, bool givenWay = false)
        {
            foreach (ShipOpening door in layout.Structure!.Openings)
            {
                if (door.ShutsAtHit)
                {
                    pose.DoorsShut[door.Name] = 1.0;
                    if (givenWay)
                    {
                        pose.Opened[door.Name] = 2;
                    }
                }
            }
        }

        [Test]
        public void AWadeGoesThroughWaterButNeverAShutDoorOrAFloodedZone()
        {
            // The wade out (BotRefuge) goes through doorways and stair feet under water, never
            // a watertight door shut across its doorway nor into a zone flooded. Dry, it finds
            // just what the walk finds, its doors open or shut — shut, they cut both short. The
            // engine room a hand under, it reaches past the water that stops the walk, and still
            // into no zone flooded, though a swim goes on into one.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            Vec3 start = new Vec3(3.5, -2.6, 2.4).Held();
            int on = surfaces.Under(start, TestData.Rules().StepHeight);
            ShipPose dry = Dry(layout);
            surfaces.Honour(dry);
            WalkSearch walked = graph.Search(start, on, dry);
            Assert.That(graph.Search(start, on, dry, false, true).Costs(), Is.EqualTo(walked.Costs()), "dry, a wade walks");
            ShipPose shut = Dry(layout);
            ShutEvery(layout, shut);
            surfaces.Honour(shut);
            WalkSearch walled = graph.Search(start, on, shut);
            Assert.That(walled.Costs(), Is.Not.EqualTo(walked.Costs()), "her shut doors cut the walk short");
            Assert.That(graph.Search(start, on, shut, false, true).Costs(), Is.EqualTo(walled.Costs()), "and the wade");

            ShipPose settled = Pose(layout, Rows(new[] { 0.0, 1.04, -2.0, 0.0 }));
            surfaces.Honour(settled);
            int here = graph.ZoneAt(start, on);
            WalkSearch dryWay = graph.Search(start, on, settled);
            WalkSearch wade = graph.Search(start, on, settled, false, true);
            WalkSearch swim = graph.Search(start, on, settled, true);
            int pastTheWater = 0;
            int floodedSwum = 0;
            for (int zone = 0; zone < wade.Costs().Length; zone++)
            {
                if (wade.Costs()[zone] < Inf && dryWay.Costs()[zone] == Inf)
                {
                    pastTheWater += 1;
                }

                if (zone != here && graph.Flooded(zone, settled))
                {
                    Assert.That(wade.Costs()[zone], Is.EqualTo(Inf), "never into flooded zone " + zone);
                    floodedSwum += swim.Costs()[zone] < Inf ? 1 : 0;
                }
            }

            Assert.That(pastTheWater, Is.GreaterThan(0), "it wades on where the walk stops");
            Assert.That(floodedSwum, Is.GreaterThan(0), "where a swim goes on into a flooded zone");
        }

        [Test]
        public void AShutDoorGivenWayLetsTheWalkThroughAgain()
        {
            // The shut doors a graph keeps from pose to pose are worked out again once one gives
            // way (ShipPose.Opened): the walk goes through it as through an open one, though
            // every door is still shut as far in the pose.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            Vec3 start = new Vec3(3.5, -2.6, 2.4).Held();
            int on = surfaces.Under(start, TestData.Rules().StepHeight);
            ShipPose dry = Dry(layout);
            surfaces.Honour(dry);
            WalkSearch walked = graph.Search(start, on, dry);
            ShipPose shut = Dry(layout);
            ShipPose given = Dry(layout);
            ShutEvery(layout, shut);
            ShutEvery(layout, given, true);
            surfaces.Honour(shut);
            Assert.That(
                graph.Search(start, on, shut).Costs(), Is.Not.EqualTo(walked.Costs()), "her shut doors cut it short");
            surfaces.Honour(given);
            Assert.That(
                graph.Search(start, on, given).Costs(), Is.EqualTo(walked.Costs()), "given way, they let it by");
            surfaces.Honour(shut);
            Assert.That(graph.Search(start, on, shut).Costs(), Is.Not.EqualTo(walked.Costs()), "and shut again, not");
        }

        [Test]
        public void EachWayOfSearchingKeepsItsOwnClosedPortals()
        {
            // What a search may not go through is worked out once a pose for each way it may go
            // — walking, wading, swimming: one way searched first changes no answer of another's,
            // nor does a pose searched before.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario sinking = TestData.Scenario("steamer_open_sea").Copy();
            sinking.ExplicitHit = TestData.ExplicitHit(1, -2.0, 19.0, 1.0, 0.05, 1.5);
            MatchSim sim = Sims.Sim(1, sinking, layout);
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph shared = Graph(layout, surfaces);
            Vec3 start = new Vec3(-0.7, -2.6, -2.0).Held();
            int surface = surfaces.Under(start, 0.1);
            (bool Swim, bool Wade)[] ways = { (false, false), (false, true), (true, false), (true, true) };
            (bool Swim, bool Wade)[] other = { ways[3], ways[1], ways[0], ways[2] };
            bool differ = false;
            for (int tick = 0; tick < sim.Schedule.EndTick(); tick += Ticks.Rate * 20)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                double[] walked = Array.Empty<double>();
                foreach ((bool Swim, bool Wade)[] order in new[] { ways, other })
                {
                    foreach ((bool swim, bool wade) in order)
                    {
                        WalkSearch fresh = Graph(layout, surfaces).Search(start, surface, pose, swim, wade);
                        WalkSearch found = shared.Search(start, surface, pose, swim, wade);
                        Assert.That(
                            found.Costs(), Is.EqualTo(fresh.Costs()), "at " + tick + ", swim " + swim + " wade " + wade);
                        for (int zone = 0; zone < shared.ZoneCount(); zone++)
                        {
                            Assert.That(found.WayTo(zone), Is.EqualTo(fresh.WayTo(zone)), "way to " + zone);
                        }

                        if (!swim && !wade)
                        {
                            walked = found.Costs();
                        }
                        else if (!Same(found.Costs(), walked))
                        {
                            differ = true;
                        }
                    }
                }
            }

            Assert.That(differ, Is.True, "the ways part somewhere as she floods");
        }

        private static bool Same(double[] one, double[] other)
        {
            if (one.Length != other.Length)
            {
                return false;
            }

            for (int index = 0; index < one.Length; index++)
            {
                if (one[index] != other[index])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Test data, no ship's: a cabin on the upper deck (0 m) whose fore side, open, gives onto
        /// the top of a box stood flush with that deck in a hole cut in it; under the hole a stair
        /// runs from the lower deck (−2.5 m) up to the upper deck forward of the hole, under the
        /// box's middle — the box's footing.
        /// </summary>
        private static ShipLayout BoxOverAStairLayout()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.MinSeats = 1;
            layout.MaxSeats = 1;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("upper aft", new Rect2(-10.0, -4.0, 10.0, 8.0), 0.0),
                Platform("upper fore", new Rect2(6.0, -4.0, 4.0, 8.0), 0.0),
                Platform("lower", new Rect2(-10.0, -4.0, 20.0, 8.0), -2.5),
            };
            layout.Ramps = new List<ShipRamp> { Ramp(new Rect2(0.0, -1.0, 6.0, 2.0), ShipRamp.RampAxis.X, -2.5, 0.0) };
            ShipBlocker box = new ShipBlocker();
            box.Area = new Rect2(0.0, -2.0, 2.0, 4.0);
            box.Bottom = -1.0;
            box.Top = 0.0;
            layout.Blockers = new List<ShipBlocker> { box };
            ShipRoom cabin = new ShipRoom();
            cabin.Name = "cabin";
            cabin.Area = new Rect2(-4.0, -2.0, 4.0, 4.0);
            layout.Rooms = new List<ShipRoom> { cabin };
            return layout;
        }

        [Test]
        public void ADoorwayOntoABoxTopStandingOnAStairReadsTheStairsEnd()
        {
            // A door's depth is found before any stair's ends are (WalkDoors.FindDepths): the box
            // top through the cabin's fore doorway, whose footing is the stair, is no zone then,
            // never a stair end not yet found (#579). Once they are, a body on it is at the stair's
            // end nearer its height, the upper deck forward, and the doorway leads there.
            ShipLayout layout = BoxOverAStairLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            Vec3 top = new Vec3(0.8, 0.0, 0.0).Held();
            double step = TestData.Rules().StepHeight;
            int on = surfaces.Under(top, step);
            Assert.That(
                on, Is.EqualTo(layout.Platforms.Count + layout.Ramps.Count), "past the doorway, the box's top");
            Assert.That(surfaces.Footing(on), Is.EqualTo(surfaces.RampSurface(0)), "which stands on the stair");
            WalkGraph graph = Graph(layout, surfaces);
            int fore = graph.DeckOf(TestData.PlatformNamed(layout, "upper fore"));
            Assert.That(graph.ZoneAt(top, on), Is.EqualTo(fore), "on the box, at the stair's head");
            int cabin = Room(layout, "cabin");
            ShipPose dry = Pose(layout, TestData.Calm());
            Vec3 inside = new Vec3(-2.0, 0.0, 0.0);
            List<WalkGraph.Portal> route = graph.Route(inside, surfaces.Under(inside, step), fore, dry);
            Assert.That(ZonesOn(route), Is.EqualTo(new List<int> { fore }), "out through its doorway, over the box");
            if (route.Count != 0)
            {
                Assert.That(route[0].FromZone, Is.EqualTo(cabin), "from the cabin");
            }
        }

        private static Vec3 OnStair(Surfaces surfaces, int stair, double x, double z)
        {
            Vec3 at = new Vec3(x, 0.0, z).Held();
            return at.WithY(surfaces.HeightAt(stair, at)).Held();
        }

        /// <summary>
        /// A body on a stair within a step of the floor at its foot is on that floor (#562): the
        /// stair's sides are a step up off it there, so its route to that floor's zone sets out from
        /// where it stands, never on along the stair past its foot, and its route back up takes the
        /// stair. Further up, down the stair first; within a step of its head, still through the head,
        /// where its sides drop away.
        /// </summary>
        [Test]
        public void ABodyOnAStairsFootRoutesFromTheFloorThere()
        {
            ShipLayout layout = TwoWayLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            ShipPose calm = Pose(layout, TestData.Calm());
            int ground = graph.DeckOf(TestData.PlatformNamed(layout, "ground"));
            int bowPerch = graph.DeckOf(TestData.PlatformNamed(layout, "bow perch"));
            int stair = surfaces.RampSurface(0);
            double step = TestData.Rules().StepHeight;
            Vec3 onItsFoot = OnStair(surfaces, stair, 12.0, 4.8);
            Assert.That(onItsFoot.Y, Is.InRange(0.0, step), "within a step of the ground");
            Assert.That(graph.ZoneAt(onItsFoot, stair), Is.EqualTo(ground), "in the ground's zone");
            List<WalkGraph.Portal> route = graph.Route(onItsFoot, stair, ground, calm);
            Assert.That(ZonesOn(route), Is.Empty, "already there");
            route = graph.Route(onItsFoot, stair, bowPerch, calm);
            Assert.That(ZonesOn(route), Is.EqualTo(new List<int> { bowPerch }), "up the stair");
            if (route.Count != 0)
            {
                Assert.That(route[0].Ramp, Is.EqualTo(0), "up the stair, by it");
            }

            Vec3 upIt = OnStair(surfaces, stair, 12.0, 3.0);
            Assert.That(upIt.Y, Is.GreaterThan(step), "more than a step up it");
            route = graph.Route(upIt, stair, ground, calm);
            Assert.That(ZonesOn(route), Is.EqualTo(new List<int> { ground }), "down it first");
            if (route.Count != 0)
            {
                Assert.That(route[0].Ramp, Is.EqualTo(0), "down it first, by it");
            }

            Vec3 atItsHead = OnStair(surfaces, stair, 12.0, 2.2);
            Assert.That(atItsHead.Y, Is.GreaterThan(1.0 - step), "within a step of the bow perch");
            route = graph.Route(atItsHead, stair, bowPerch, calm);
            Assert.That(ZonesOn(route), Is.EqualTo(new List<int> { bowPerch }), "through the head");
            if (route.Count != 0)
            {
                Assert.That(route[0].Ramp, Is.EqualTo(0), "through the head, by the stair");
            }
        }

        /// <summary>
        /// A bot's last leg down a stair is behind it within a step of the stair's foot, where it is
        /// on that floor (BotStair.Through, #562): it goes straight for what it is taking. Its last
        /// leg up one is not, within a step of its head: the stair's sides drop away there, and it
        /// goes on through the head.
        /// </summary>
        [Test]
        public void ABotsLastLegDownAStairIsThroughWithinAStepOfItsFoot()
        {
            ShipLayout layout = TwoWayLayout();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            BotStair stair = new BotStair(graph, TestData.Rules(), TestData.Bot());
            int ground = graph.DeckOf(TestData.PlatformNamed(layout, "ground"));
            int bowPerch = graph.DeckOf(TestData.PlatformNamed(layout, "bow perch"));
            List<WalkGraph.Portal> down = new List<WalkGraph.Portal>();
            List<WalkGraph.Portal> up = new List<WalkGraph.Portal>();
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                if (portal.Ramp == 0 && portal.ToZone == ground)
                {
                    down.Add(portal);
                }
                else if (portal.Ramp == 0 && portal.ToZone == bowPerch)
                {
                    up.Add(portal);
                }
            }

            Assert.That(new[] { down.Count, up.Count }, Is.EqualTo(new[] { 1, 1 }), "one leg down the stair and one up it");
            int on = surfaces.RampSurface(0);
            Vec3 onItsFoot = OnStair(surfaces, on, 12.0, 4.8);
            Vec3 upIt = OnStair(surfaces, on, 12.0, 3.0);
            Vec3 atItsHead = OnStair(surfaces, on, 12.0, 2.2);
            Assert.That(stair.Through(down, onItsFoot), Is.True, "down, within a step of its foot");
            Assert.That(stair.Through(down, upIt), Is.False, "down, more than a step up it");
            Assert.That(stair.Through(up, atItsHead), Is.False, "up, within a step of its head");
            List<WalkGraph.Portal> onBeyond = new List<WalkGraph.Portal> { down[0], up[0] };
            Assert.That(stair.Through(onBeyond, onItsFoot), Is.False, "with a leg on beyond its foot");
        }

        [Test]
        public void ASlidingDoorForgetsOnlyWhatItCanChange()
        {
            // A door sliding forgets only the shut answers of the portals its leaf may stand
            // across (WalkDoorLeaves, #636): over doors shutting at their own paces, one giving
            // way and then not, every portal answers as Surfaces.Blocked does asked afresh.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            List<string> doors = new List<string>();
            foreach (ShipOpening door in layout.Structure!.Openings)
            {
                if (door.ShutsAtHit)
                {
                    doors.Add(door.Name);
                }
            }

            Assert.That(doors.Count, Is.GreaterThan(1), "her watertight doors");
            double step = TestData.Rules().StepHeight;
            BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            WalkDoorLeaves leaves = (WalkDoorLeaves)typeof(WalkGraph).GetField("_doorLeaves", hidden)!.GetValue(graph)!;
            MethodInfo shutOf = typeof(WalkGraph).GetMethod("Shut", hidden)!;
            List<Vec3> lines = leaves.Lines;
            List<WalkGraph.Portal> portals = graph.Portals();
            int flips = 0;
            List<string> wrong = new List<string>();
            bool[] was = new bool[portals.Count];
            for (int tick = 0; tick < 14; tick++)
            {
                ShipPose pose = Dry(layout);
                for (int index = 0; index < doors.Count; index++)
                {
                    double shut = SimMath.Clamp((tick - (index * 2)) / 5.0, 0.0, 1.0);
                    pose.DoorsShut[doors[index]] = tick < 12 ? shut : shut * 0.4;
                }

                if (tick >= 7 && tick < 10)
                {
                    pose.Opened[doors[0]] = 2;
                }

                surfaces.Honour(pose);
                for (int index = 0; index < portals.Count; index++)
                {
                    bool fresh = portals[index].Ramp == WalkGraph.None
                        && surfaces.Blocked(lines[index * 2], lines[(index * 2) + 1], step * 2.0, step);
                    bool kept = (bool)shutOf.Invoke(graph, new object[] { index, pose })!;
                    if (kept != fresh)
                    {
                        wrong.Add("tick " + tick + " portal " + index);
                    }

                    if (tick > 0 && kept != was[index])
                    {
                        flips += 1;
                    }

                    was[index] = kept;
                }
            }

            Assert.That(wrong, Is.Empty, "every portal as Surfaces.Blocked has it");
            Assert.That(flips, Is.GreaterThan(0), "doors shut across portals and open again");
        }
    }
}

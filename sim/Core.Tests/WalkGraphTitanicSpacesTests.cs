using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_walk_graph_titanic_spaces.gd: the Titanic's old
    /// voids and empty spaces made places (#148): from every space fitted into them the bots'
    /// walk graph finds a way up to her forward well deck; a body crawls up out of No. 3 hold's
    /// double bottom and the turbine room's through a manhole, walks up the firemen's passage's
    /// stair into No. 2 hold and along the working passage on E deck aft through a bulkhead's
    /// door; once a space's floor is under, no route goes down into it. The test of her boiler
    /// rooms' aisles reads her machinery off ShipSpace, which is the Godot game's art side
    /// (scenes/art) and no part of the sim: it is not here.
    /// </summary>
    [Category("Stairs")]
    public class WalkGraphTitanicSpacesTests
    {
        private const double TankTop = -18.1875;
        private const double PassageTop = -15.75;
        private const double Orlop = -13.4375;
        private const double FDeck = -8.5625;
        private const double EDeck = -5.9375;
        private const double DDeck = -3.1875;
        private const double Keel = -19.8125;
        private const double EngineTankTop = -17.9375;

        private static (string Name, Vec3 At) S(string name, double x, double y, double z)
        {
            return (name, new Vec3(x, y, z).Held());
        }

        /// <summary>Each space by name, and a point on its floor clear of its stairs, holes and machinery.</summary>
        private static readonly (string Name, Vec3 At)[] Spaces =
        {
            S("boiler room 6", 66.5, TankTop, 7.0),
            S("firemen's passage, by its door", 69.5, TankTop, 0.0),
            S("mail room", 75.0, -12.9375, 3.0),
            S("bulk store", -83.5, Orlop, -7.5),
            S("electric engine room", -80.0, TankTop, 1.0),
            S("turbine engine room", -50.0, TankTop, 1.0),
            S("reciprocating engine room", -30.0, EngineTankTop, 0.0),
            S("shaft tunnel, O to N", -97.5, TankTop, 0.0),
        };

        /// <summary>Her estimated spaces, as the Small Titanic keeps them.</summary>
        private static readonly (string Name, Vec3 At)[] EstimatedSpaces =
        {
            S("boiler room 6", 55.5, TankTop, 4.0),
            S("coal bunker 6", 69.3, TankTop, 0.0),
            S("firemen's passage", 80.0, TankTop, 3.34),
            S("No. 3 hold, port", 78.9, TankTop, -4.5),
            S("No. 3 hold, starboard", 78.0, TankTop, 5.0),
            S("No. 2 hold, port", 95.0, TankTop, -2.5),
            S("No. 3 hold", 79.0, PassageTop, 0.0),
            S("No. 2 hold", 94.0, PassageTop, -2.5),
            S("No. 1 hold", 102.5, TankTop, 1.5),
            S("No. 1 hold, forward", 113.0, TankTop, 0.0),
            S("No. 1 hold, orlop", 109.5, Orlop, 0.0),
            S("No. 1 hold, orlop, forward", 113.0, Orlop, 0.0),
            S("firemen's quarters", 105.0, DDeck, -5.0),
            S("forepeak tank", 117.5, TankTop, 0.0),
            S("forepeak stores", 119.0, Orlop, 0.0),
            S("boiler room 6 double bottom", 60.0, Keel, 0.0),
            S("No. 3 hold double bottom", 78.9, Keel, 0.0),
            S("No. 2 hold double bottom", 90.0, Keel, 0.0),
            S("No. 1 hold double bottom", 105.9, Keel, -0.5),
            S("No. 1 hold double bottom, forward", 113.0, Keel, 0.0),
            S("boiler room 1", -21.4, TankTop, 0.0),
            S("coal bunker 1", -17.5, TankTop, 5.0),
            S("engine room", -47.0, EngineTankTop, 0.0),
            S("turbine engine room", -50.0, TankTop, 0.0),
            S("electric engine room", -84.3, TankTop, 2.5),
            S("after hold, forward", -90.0, TankTop, 0.0),
            S("after hold, forward, orlop", -96.0, Orlop, -2.0),
            S("after hold, aft", -102.3, TankTop, 2.2),
            S("after hold, aft, orlop", -102.4, Orlop, -2.7),
            S("boiler room 1 double bottom", -24.0, Keel, 0.0),
            S("engine room double bottom", -40.0, Keel, 0.0),
            S("turbine room double bottom", -57.0, Keel, 0.0),
            S("electric room double bottom", -76.0, Keel, 0.0),
            S("after hold, forward, double bottom", -90.0, Keel, 0.0),
            S("after hold, aft, double bottom", -104.0, Keel, -1.0),
            S("after hold, aft, after end", -114.0, TankTop, 0.0),
            S("after hold, aft, orlop, after end", -114.0, Orlop, 0.0),
            S("after peak tank", -120.5, TankTop, 0.0),
            S("coal bunker 2", 0.5, TankTop, 0.0),
            S("coal bunker 3", 18.5, TankTop, 0.0),
            S("coal bunker 4", 35.5, TankTop, 0.0),
            S("coal bunker 5", 53.3, TankTop, 0.0),
            S("boiler room 2 double bottom", -8.0, Keel, 0.0),
            S("boiler room 3 double bottom", 8.0, Keel, 0.0),
            S("boiler room 4 double bottom", 26.0, Keel, 0.0),
            S("boiler room 5 double bottom", 44.0, Keel, 0.0),
        };

        /// <summary>
        /// The working passages E and F decks had before their plates laid them, kept by her
        /// smaller sister.
        /// </summary>
        private static readonly (string Name, Vec3 At)[] SmallSpaces =
        {
            S("F deck working corridor, boiler room 6", 58.0, FDeck, -4.0),
            S("F deck working corridor, boiler room 1", -18.0, FDeck, -6.0),
            S("E deck working passage, engine room", -30.0, EDeck, -6.0),
            S("E deck working passage, turbine room", -55.0, EDeck, -6.0),
            S("E deck working passage, electric room", -80.0, EDeck, -6.0),
            S("E deck working passage, after hold, forward", -95.0, EDeck, -6.0),
            S("E deck working passage, after hold, aft", -106.0, EDeck, -5.0),
        };

        private static Vec3 At((string Name, Vec3 At)[] spaces, string name)
        {
            foreach ((string space, Vec3 at) in spaces)
            {
                if (space == name)
                {
                    return at;
                }
            }

            throw new ArgumentException(name);
        }

        private static WalkGraph Graph(ShipLayout layout, Surfaces surfaces)
        {
            return new WalkGraph(layout, surfaces, TestData.Rules());
        }

        /// <summary>
        /// The small Titanic, as the reference lays her out: the game's fleet no longer carries
        /// her, but her spaces still walk the walk graph.
        /// </summary>
        private static ShipLayout Small()
        {
            return TestData.FromReference(() => TestData.Layout("small_titanic"));
        }

        [Test]
        public void EveryNewSpaceHasAWayUpToTheForwardWellDeck()
        {
            HasAWayUp(TestData.Fleet().Layout("titanic")!, Spaces);
        }

        [Test]
        public void TheSmallTitanicsEstimatedSpacesHaveAWayUpToTheForwardWellDeck()
        {
            HasAWayUp(Small(), EstimatedSpaces);
        }

        [Test]
        public void TheSmallTitanicsWorkingPassagesHaveAWayUpToTheForwardWellDeck()
        {
            HasAWayUp(Small(), SmallSpaces);
        }

        private static void HasAWayUp(ShipLayout layout, (string Name, Vec3 At)[] spaces)
        {
            // Level and dry inside her, as the physics has her before the hit.
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int deck = graph.DeckOf(TestData.PlatformNamed(layout, "forward well deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            foreach ((string space, Vec3 start) in spaces)
            {
                int on = surfaces.Under(start, step);
                Assert.That(GraphWalks.Room(layout, space), Is.Not.EqualTo(WalkGraph.None), space + " is one of her rooms");
                Assert.That(
                    graph.ZoneAt(start, on), Is.EqualTo(GraphWalks.Room(layout, space)), "it starts in the " + space);
                List<WalkGraph.Portal> route = graph.Route(start, on, deck, dry);
                Assert.That(route, Is.Not.Empty, "a way up out of the " + space);
                if (route.Count != 0)
                {
                    Assert.That(
                        route[route.Count - 1].ToZone, Is.EqualTo(deck), "from the " + space + " to the forward well");
                }
            }
        }

        /// <summary>A sim of two on a layout held dry, seat 0 at a point and seat 1 out of the way.</summary>
        private static MatchSim Walker(ShipLayout layout, Vec3 at)
        {
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, at);
            Sims.Place(sim, 1, new Vec3(60.0, 0.0, 9.0));
            HeldPose.Hold(sim, GraphWalks.Dry(layout));
            return sim;
        }

        [Test]
        public void ABodyCrawlsOutOfNo3HoldsDoubleBottomAndNoneGoesIntoItFlooded()
        {
            // Out from under No. 3 hold's tank top on hands and knees and up through a manhole into
            // the hold's port part.
            ShipLayout layout = Small();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int doubleBottom = GraphWalks.Room(layout, "No. 3 hold double bottom");
            int hold = GraphWalks.Room(layout, "No. 3 hold, port");
            ShipPose dry = GraphWalks.Dry(layout);
            MatchSim sim = Walker(layout, At(EstimatedSpaces, "No. 3 hold double bottom"));
            List<int> passed = GraphWalks.Walk(sim, graph, hold, 30.0, out bool crawled);
            Assert.That(passed[0], Is.EqualTo(doubleBottom));
            Assert.That(crawled, Is.True, "it crawled under the tank top");
            Assert.That(passed[passed.Count - 1], Is.EqualTo(hold), "crawled out of it into the hold");

            double step = TestData.Rules().StepHeight;
            Vec3 start = At(EstimatedSpaces, "No. 3 hold, port");
            int on = surfaces.Under(start, step);
            Assert.That(graph.Route(start, on, doubleBottom, dry), Is.Not.Empty, "down into it, dry");
            ShipPose flooded = HeldPose.Flooded(
                layout, -layout.Freeboard, new Dictionary<string, double[]> { { "db_hold_3", new[] { -18.5 } } });
            Assert.That(graph.Flooded(doubleBottom, flooded), Is.True, "its floor under");
            Assert.That(graph.Route(start, on, doubleBottom, flooded), Is.Empty, "never flooded");
        }

        [Test]
        public void ABodyWalksUpTheFiremensPassagesStairIntoNo2Hold()
        {
            ShipLayout layout = Small();
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            int hold = GraphWalks.Room(layout, "No. 2 hold");
            MatchSim sim = Walker(layout, At(EstimatedSpaces, "firemen's passage"));
            List<int> passed = GraphWalks.Walk(sim, graph, hold, 40.0, out bool _);
            Assert.That(passed[0], Is.EqualTo(GraphWalks.Room(layout, "firemen's passage")));
            Assert.That(passed[passed.Count - 1], Is.EqualTo(hold), "up out of the passage");
        }

        [Test]
        public void ABodyCrawlsOutOfTheTurbineRoomsDoubleBottom()
        {
            ShipLayout layout = Small();
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            int room = GraphWalks.Room(layout, "turbine engine room");
            MatchSim sim = Walker(layout, At(EstimatedSpaces, "turbine room double bottom"));
            List<int> passed = GraphWalks.Walk(sim, graph, room, 40.0, out bool crawled);
            Assert.That(passed[0], Is.EqualTo(GraphWalks.Room(layout, "turbine room double bottom")));
            Assert.That(crawled, Is.True, "it crawled under the tank top");
            Assert.That(passed[passed.Count - 1], Is.EqualTo(room), "crawled out of it into the turbine room");
        }

        [Test]
        public void ABodyWalksAftAlongTheWorkingPassageThroughABulkheadsDoor()
        {
            // From over the electric room through bulkhead N's E deck door (wtd_e_n) to over the
            // forward after hold.
            ShipLayout layout = Small();
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            int goal = GraphWalks.Room(layout, "E deck working passage, after hold, forward");
            MatchSim sim = Walker(layout, At(SmallSpaces, "E deck working passage, electric room"));
            List<int> passed = GraphWalks.Walk(sim, graph, goal, 30.0, out bool _);
            Assert.That(passed[0], Is.EqualTo(GraphWalks.Room(layout, "E deck working passage, electric room")));
            Assert.That(passed[passed.Count - 1], Is.EqualTo(goal), "through the bulkhead's door");
        }

        /// <summary>
        /// A body standing still in the depth of a door through a bulkhead — floor in no room,
        /// between the rooms either side, each stopping at its own wall: bulkhead D's and C's on
        /// F deck (wtd_f_d, wtd_f_c) — stands in the room nearer it, and walks on through the
        /// door into the other, either way. It once stood on F deck's open floor, whose only
        /// way out lay at the squash court's gallery: from bulkhead D's door it turned back for
        /// there at every step aft.
        /// </summary>
        [Test]
        public void ABodyStandingInABulkheadDoorsDepthWalksOnThroughIt()
        {
            ShipLayout layout = Small();
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            (string Door, string Aft, string Fore)[] doors =
            {
                ("wtd_f_d", "F deck working corridor, boiler room 6", "third-class berths"),
                ("wtd_f_c", "F deck landing corridor", "squash court gallery"),
            };
            foreach ((string door, string aftName, string foreName) in doors)
            {
                int aft = GraphWalks.Room(layout, aftName);
                int fore = GraphWalks.Room(layout, foreName);
                double fromX = layout.Rooms[aft].Area.End.X;
                double depth = layout.Rooms[fore].Area.Position.X - fromX;
                Assert.That(depth, Is.GreaterThan(0.1), door + "'s depth is in neither room");

                // A quarter of the way through from each side, bound for the room across.
                (int Nearer, int Across, double At)[] ends = { (aft, fore, 0.25), (fore, aft, 0.75) };
                foreach ((int nearer, int across, double at) in ends)
                {
                    Vec3 start = new Vec3(fromX + (depth * at), FDeck, Opening(layout, door).Centre.Z).Held();
                    MatchSim sim = Walker(layout, start);
                    List<int> passed = GraphWalks.Walk(sim, graph, across, 10.0, out bool _);
                    Assert.That(passed[0], Is.EqualTo(nearer), "in " + door + "'s depth at x " + start.X);
                    Assert.That(
                        passed[passed.Count - 1], Is.EqualTo(across), "on through " + door + " from x " + start.X);
                }
            }
        }

        /// <summary>Her opening of a name.</summary>
        private static ShipOpening Opening(ShipLayout layout, string openingName)
        {
            foreach (ShipOpening opening in layout.Structure!.Openings)
            {
                if (opening.Name == openingName)
                {
                    return opening;
                }
            }

            throw new ArgumentException(openingName);
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_doorway_ways.gd: every way the walk graph keeps
    /// through a doorway beside a stair, on the Titanic and her two sisters, is one a body walks
    /// in the sim, the portal's own way, her level and dry (#561, #575): set down in the zone the
    /// portal leads out of, short of its line on one of a fan of lines across it, and walked
    /// straight along its way, a body comes to stand in the zone it leads into, past the line,
    /// never pressed into a wall on the way. A way the graph keeps that no body walks steers a
    /// bot into it for good. Only the doorways a stair stands by: there a body is on a stair,
    /// held by its railings, or in the zone of a stair's end (WalkDoors, WayThrough), and there
    /// the graph and the sim parted.
    /// </summary>
    [Category("Stairs")]
    public class DoorwayWaysTests
    {
        /// <summary>
        /// How many lines either side of a portal's middle a body is tried along, spread evenly out
        /// to Spare past either side of its width; and how far back from its line on each a body is
        /// set down, in metres.
        /// </summary>
        private const int Lines = 8;
        private const double Spare = 0.2;
        private static readonly double[] Backs = { 0.5, 0.8, 1.2 };

        /// <summary>How long a body walks along a portal's way on each try, in ticks: two seconds.</summary>
        private const int WalkTicks = 60;

        /// <summary>How far past a doorway's line a body stands to have gone through it, in metres.</summary>
        private const double Past = 0.001;

        /// <summary>
        /// How much less than a body's radius round its feet a blocker it is pressed into reaches: a
        /// body pushed further into a wall than this, on its feet, is squeezed through a gap narrower
        /// than a body, which is no way (#561).
        /// </summary>
        private const double Pressed = 0.02;

        /// <summary>
        /// How near a stair's area, grown by this, a doorway portal's line stands to be tried, in
        /// metres; and how far out of the stair's heights its floor may stand.
        /// </summary>
        private const double Near = 1.2;
        private const double Storey = 0.5;

        /// <summary>Where the other body stands out of the way: on her poop deck, aft.</summary>
        private static readonly Vec3 Astern = new Vec3(-137.9, 3.3125, 0.0).Held();

        /// <summary>How many ticks one sim is walked before a fresh one is made.</summary>
        private const int Fresh = 20000;

        private readonly BrawlRules _rules = TestData.Rules();

        [Test]
        public void EveryWayThroughADoorwayByAStairIsWalked()
        {
            (string Name, ShipLayout Layout)[] ships =
            {
                ("titanic", TestData.Layout("titanic")),
                ("titanic_britannic", TestData.FixtureLayout("titanic_britannic")),
                ("titanic_olympic_1913", TestData.FixtureLayout("titanic_olympic_1913")),
            };
            foreach ((string name, ShipLayout layout) in ships)
            {
                WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), _rules);
                MatchSim sim = Sim(layout);
                int tried = 0;
                List<string> dead = new List<string>();
                foreach (WalkGraph.Portal portal in graph.Portals())
                {
                    if (portal.Ramp != WalkGraph.None || !ByAStair(layout, portal))
                    {
                        continue;
                    }

                    if (sim.IsOver() || sim.State.Tick > Fresh)
                    {
                        sim = Sim(layout);
                    }

                    tried += 1;
                    if (!Walked(sim, graph, portal))
                    {
                        dead.Add(portal.FromZone + " -> " + portal.ToZone + " at " + portal.Entry);
                    }
                }

                Assert.That(tried, Is.GreaterThan(0), name + " has doorways by a stair");
                Assert.That(dead.Count, Is.EqualTo(0), name + "'s ways no body walks: " + string.Join(", ", dead));
            }
        }

        /// <summary>A sim of a layout with two bodies, her held level and dry.</summary>
        private static MatchSim Sim(ShipLayout layout)
        {
            MatchSim sim = Sims.Sim(2, null, layout);
            HeldPose.Hold(sim, GraphWalks.Dry(layout));
            return sim;
        }

        /// <summary>
        /// Whether a portal's line stands within Near of a stair of a layout, its floor
        /// within Storey of the stair's heights.
        /// </summary>
        private static bool ByAStair(ShipLayout layout, WalkGraph.Portal portal)
        {
            Vec2 at = new Vec2(portal.Entry.X, portal.Entry.Z);
            foreach (ShipRamp ramp in layout.Ramps)
            {
                double low = Math.Min(ramp.StartHeight, ramp.EndHeight) - Storey;
                double high = Math.Max(ramp.StartHeight, ramp.EndHeight) + Storey;
                if (portal.Entry.Y >= low && portal.Entry.Y <= high && ramp.Area.Grow(Near).HasPoint(at))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a body in a sim's seat 0 walks through a portal of a graph its
        /// own way on any try: set down in its from zone on one of the lines across it (Lines), the
        /// middle first and on out either way, Backs back from its line, and walked WalkTicks ticks
        /// straight along it, it stands in its to zone Past its line, never Pressed into a blocker on
        /// its feet before.
        /// </summary>
        private bool Walked(MatchSim sim, WalkGraph graph, WalkGraph.Portal portal)
        {
            Vec2 way = portal.Along.Normalized().Held();
            Vec3 aside = new Vec3(-way.Y, 0.0, way.X);
            double half = portal.HalfWidth + Spare;
            Vec2 line = new Vec2(portal.Entry.X, portal.Entry.Z);
            for (int index = 0; index < (Lines * 2) + 1; index++)
            {
                double off = half * Math.Ceiling(index * 0.5) * (index % 2 == 0 ? 1.0 : -1.0) / Lines;
                foreach (double back in Backs)
                {
                    Vec3 start = (portal.Entry + (aside * off).Held()).Held();
                    start = (start - (new Vec3(way.X, 0.0, way.Y) * back).Held()).Held();
                    int surface = sim.Surfaces.Under(start, _rules.StepHeight);
                    if (surface == Surfaces.None)
                    {
                        continue;
                    }

                    start = start.WithY(sim.Surfaces.HeightAt(surface, start)).Held();
                    Sims.Place(sim, 0, start);
                    Sims.Place(sim, 1, Astern);
                    if (graph.ZoneAt(start, sim.State.Seats[0].Surface) != portal.FromZone)
                    {
                        continue;
                    }

                    if (WalksThrough(sim, graph, portal, way, line))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the body in a sim's seat 0, walked WalkTicks ticks along a way, comes to
        /// stand in a portal's to zone Past a line, never Pressed before.
        /// </summary>
        private bool WalksThrough(MatchSim sim, WalkGraph graph, WalkGraph.Portal portal, Vec2 way, Vec2 line)
        {
            InputFrame frame = Sims.Frame(0, way);
            for (int tick = 0; tick < WalkTicks; tick++)
            {
                Sims.Step(sim, frame);
                PlayerState seat = sim.State.Seats[0];
                if (seat.Surface == Surfaces.None)
                {
                    continue;
                }

                List<Surfaces.Contact> pressed = sim.Surfaces.ObstacleContacts(
                    seat.Pos, _rules.BodyRadius - Pressed, _rules.BodyHeight, _rules.StepHeight, Surfaces.None, _rules.CrawlHeight);
                if (seat.Body == PlayerState.PlayerBody.Grounded && pressed.Count != 0)
                {
                    return false;
                }

                double past = (new Vec2(seat.Pos.X, seat.Pos.Z) - line).Held().Dot(way);
                if (graph.ZoneAt(seat.Pos, seat.Surface) == portal.ToZone && past >= Past)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

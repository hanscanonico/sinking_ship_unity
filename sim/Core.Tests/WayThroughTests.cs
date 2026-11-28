using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_way_through.gd: the walk graph's portals are only
    /// where a body could get through (WayThrough, #501). A flight stacked under another in one
    /// well is no way, nor one a solid stands in — as one stood in her ladder down to E deck aft
    /// of C to port, which a body now walks both ways (#537, #541) — and a doorway onto a stair's
    /// foot gives onto the stair, never the deck under it. On the Titanic a doorway over a
    /// stair's head, across the railing along its side, lets no body through: the sim holds a
    /// body on the stair by it (#561). A join beside a flight's side lets none through either
    /// way: it keeps its portal, so that no room is sealed off. Every doorway of hers that
    /// opened onto a flight's side or high end, or onto a solid's face, is laid so a body goes
    /// through it, or walled (#514). Her other ships lose no portal.
    /// </summary>
    [Category("Brains")]
    public class WayThroughTests
    {
        private const double BDeck = 2.75;

        /// <summary>D deck aft of O, at O's top, and either side of P, at P's (#503).</summary>
        private const double DAftO = -2.6875;
        private const double DAftP = -2.1875;
        private const double EDeck = -5.9375;
        private const double FDeck = -8.5625;
        private const double GDeck = -11.0;
        private const double OrlopAft = -13.4375;
        private const double OrlopForward = -12.9375;
        private const double TankTop = -18.1875;
        private const double DoubleBottom = -19.8125;

        /// <summary>
        /// The stacked well's decks (StackedWell), and its flights: one up from the hold to the
        /// tween deck, one on up from it to the top deck, in one footprint; and another way down.
        /// </summary>
        private const double Tween = 2.5;
        private const double Top = 5.0;
        private const int Under = 0;
        private const int OverIt = 1;
        private const int AnotherWay = 2;

        private static Vec3 P(double x, double y, double z)
        {
            return new Vec3(x, y, z).Held();
        }

        /// <summary>
        /// The join between the orlop's cargo hold forward of B and its starboard after piece, along
        /// the well of the hold ladder up from No. 2 hold's tank top; a point in each clear of it.
        /// </summary>
        private static readonly Vec3 BesideTheStair = P(94.09, OrlopForward, 3.0);
        private static readonly Vec3 InThePassage = P(94.0, OrlopForward, 5.0);
        private static readonly Vec3 InTheOtherPassage = P(92.5, OrlopForward, -2.0);

        /// <summary>Doorways that opened onto a flight's side or high end (#514).</summary>
        private static readonly Vec3[] OffTheFlights =
        {
            P(-72.625, EDeck, -2.875),
            P(-108.625, DAftO, -2.75),
            P(-108.625, DAftO, 3.0625),
            P(95.6875, EDeck, 7.8713),
            P(89.4375, EDeck, 4.6875),
            P(89.4375, EDeck, 7.3125),
            P(84.125, EDeck, 4.6875),
            P(74.125, FDeck, -4.375),
            P(78.4375, FDeck, -9.79),
            P(72.1875, GDeck, -6.25),
            P(-88.5, FDeck, -4.6875),
            P(-114.375, FDeck, 2.875),
            P(-65.0, EDeck, -10.875),
            P(100.8125, EDeck, 3.375),
            P(92.25, FDeck, 6.625),
            P(-94.0275, OrlopAft, -2.75),
            P(110.0, DoubleBottom, 0.0),
        };

        /// <summary>
        /// Rooms' edges a solid stands flush against, once read as doorways onto it through a hair's
        /// gap (#514).
        /// </summary>
        private static readonly Vec3[] AgainstSolids =
        {
            P(-27.7109, EDeck, -3.156),
            P(13.81, FDeck, -6.0),
            P(-48.6328, -18.1875, -5.44),
            P(69.3477, TankTop, -2.3125),
        };

        /// <summary>
        /// The third-class women's lavatory on D deck either side of P's line, two rooms, and its
        /// W.C.s standing over that line (#514): their join inside the W.C.s, reached only from
        /// inside them; and its stretch outside them, to port.
        /// </summary>
        private static readonly Vec3 InsideTheWcs = P(-118.9688, DAftP, 8.48);
        private static readonly Vec3 BesideTheWcs = P(-118.9688, DAftP, 5.8);

        /// <summary>
        /// The after second-class entrance's doorway to port on B deck, over the head of its stair
        /// down to C deck and across the railing along the stair's side; and its doorway to
        /// starboard.
        /// </summary>
        private static readonly Vec3 OntoTheRailedHole = P(-90.375, BDeck, -2.875);
        private static readonly Vec3 TheWayToStarboard = P(-90.375, BDeck, 3.0);

        /// <summary>The T.R.S. on D deck forward of B: its doorway aft, into the passage.</summary>
        private static readonly Vec3 OutOfTheTrs = P(98.875, -1.25, -2.5);

        /// <summary>E deck aft of bulkhead C, to port (#514).</summary>
        private static readonly Vec3[] AftOfC =
        {
            P(72.1875, EDeck, -5.75), P(81.25, EDeck, -7.75), P(82.25, EDeck, -7.15625),
        };

        /// <summary>
        /// Points on the middles of the ladders down from D deck to E deck aft of C, to port and to
        /// starboard: in the port one's run stood a solid up to D deck (#537, #541).
        /// </summary>
        private static readonly Vec2 PortLadder = new Vec2(80.0, -4.9).Held();
        private static readonly Vec2 StarboardLadder = new Vec2(80.0, 6.375).Held();

        /// <summary>
        /// In the passage by the cross passage's ladder down to F deck, the four-berth room and the
        /// men's lavatory.
        /// </summary>
        private static readonly Vec3 ByTheLadder = P(73.5, EDeck, -4.4);
        private static readonly Vec3 InTheFourBerthRoom = P(81.25, EDeck, -9.6);
        private static readonly Vec3 InTheLavatory = P(83.5, EDeck, -8.8);

        /// <summary>
        /// Doorways a stair runs under or through, each with a point on its line, one in the zone
        /// its way out of a room — or in from an open deck — would begin in, and one in the zone it
        /// would lead into (#551).
        /// </summary>
        private static readonly Vec3[][] StairsThroughDoorways =
        {
            new[] { P(78.4375, FDeck, -4.94), P(79.0, FDeck, -3.7), P(76.5, FDeck, -5.0) },
            new[] { P(99.3125, OrlopForward, 0.4375), P(98.5, OrlopForward, 0.1875), P(100.5, OrlopForward, 0.0) },
            new[] { P(-65.48, EDeck, 3.125), P(-65.48, EDeck, 2.6), P(-65.48, EDeck, 3.6) },
            new[] { P(78.25, EDeck, -4.906), P(78.6, EDeck, -4.9), P(77.6, EDeck, -4.9) },
            new[] { P(-44.4375, FDeck, -9.546), P(-45.0, FDeck, -9.5), P(-44.0, FDeck, -9.5) },
        };

        /// <summary>In F deck's passage aft of C to starboard, along the railing of the stair's well (#551).</summary>
        private static readonly Vec3 AlongTheWell = P(79.0, FDeck, -3.7);

        /// <summary>
        /// The middle of the orlop's cargo hold's doorway into the firemen's spiral trunk, between
        /// the railed wells of the ladders up from the tank top (#551).
        /// </summary>
        private static readonly Vec3 BetweenTheLadderWells = P(99.3125, OrlopForward, 0.1875);

        private ShipLayout _layout = null!;
        private Surfaces _surfaces = null!;
        private WalkGraph _graph = null!;

        /// <summary>Her held dry and level.</summary>
        private ShipPose _dry = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            _surfaces = TestData.Surfaces(_layout);
            _graph = new WalkGraph(_layout, _surfaces, TestData.Rules());
            _dry = HeldPose.Flooded(_layout, -_layout.Freeboard, new Dictionary<string, double[]>());
        }

        private int Zone(Vec3 at)
        {
            return _graph.ZoneAt(at, _surfaces.Under(at, TestData.Rules().StepHeight));
        }

        private int DoorwaysAt(Vec3 at)
        {
            int found = 0;
            foreach (WalkGraph.Portal portal in _graph.Portals())
            {
                if (portal.Ramp == WalkGraph.None && portal.Entry.DistanceTo(at) < 0.6)
                {
                    found += 1;
                }
            }

            return found;
        }

        /// <summary>A platform of a name over an area at a height.</summary>
        private static ShipPlatform Platform(string named, Rect2 area, double height)
        {
            ShipPlatform platform = new ShipPlatform();
            platform.Name = named;
            platform.Area = area;
            platform.Height = height;
            return platform;
        }

        /// <summary>A wall over an area, from the deck at 0 up 2.5 m.</summary>
        private static ShipBlocker Wall(Rect2 area)
        {
            ShipBlocker wall = new ShipBlocker();
            wall.Area = area;
            wall.Top = 2.5;
            return wall;
        }

        /// <summary>A flight along x over an area from one height to another.</summary>
        private static ShipRamp Flight(Rect2 area, double start, double end)
        {
            ShipRamp ramp = new ShipRamp();
            ramp.Area = area;
            ramp.Axis = ShipRamp.RampAxis.X;
            ramp.StartHeight = start;
            ramp.EndHeight = end;
            return ramp;
        }

        private static ShipRoom RoomOver(string named, Rect2 area)
        {
            ShipRoom room = new ShipRoom();
            room.Name = named;
            room.Area = area;
            return room;
        }

        /// <summary>Whether a graph has a way along a ramp.</summary>
        private static bool Along(WalkGraph graph, int ramp)
        {
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                if (portal.Ramp == ramp)
                {
                    return true;
                }
            }

            return false;
        }

        private static ShipPose Level(ShipLayout layout)
        {
            return new SinkSchedule(
                TestData.Calm(), layout.Freeboard, SeedStreams.Derive(1, "sink"), null, null, null, TestData.Root).PoseAt(0);
        }

        /// <summary>
        /// A hold, a tween deck over it and a landing over that — test data. Two flights stand in
        /// one well of the tween deck, x -2…4: one up from the hold rising forward to the tween deck
        /// (Under), one on up from the tween deck rising aft to the landing (OverIt), its wedge over
        /// the first's, as the Titanic's engineers' stair box once stacked E deck's ladder down to F
        /// over F deck's stair on down to G (#514). Aft of the well, x -10…-4, another flight up from
        /// the hold rises aft to the tween deck (AnotherWay).
        /// </summary>
        private static ShipLayout StackedWell()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 6.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("hold", new Rect2(-12.0, -4.0, 24.0, 8.0), 0.0),
                Platform("tween deck aft", new Rect2(-12.0, -4.0, 2.0, 8.0), Tween),
                Platform("tween deck forward", new Rect2(4.0, -4.0, 8.0, 8.0), Tween),
                Platform("tween deck to port", new Rect2(-10.0, -4.0, 14.0, 3.0), Tween),
                Platform("tween deck to starboard", new Rect2(-10.0, 1.0, 14.0, 3.0), Tween),
                Platform("tween deck between", new Rect2(-4.0, -1.0, 2.0, 2.0), Tween),
                Platform("landing", new Rect2(-4.0, -1.0, 2.0, 2.0), Top),
            };
            layout.Ramps = new List<ShipRamp>
            {
                Flight(new Rect2(-2.0, -1.0, 6.0, 2.0), 0.0, Tween),
                Flight(new Rect2(-2.0, -1.0, 6.0, 2.0), Top, Tween),
                Flight(new Rect2(-10.0, -1.0, 6.0, 2.0), Tween, 0.0),
            };
            return layout;
        }

        [Test]
        public void AFlightStackedUnderAnotherInOneWellIsNoWay()
        {
            ShipLayout layout = StackedWell();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            Assert.That(WayThrough.Flight(surfaces, rules, layout, Under), Is.False, "the flight under is no way");
            Assert.That(WayThrough.Flight(surfaces, rules, layout, OverIt), Is.True, "the flight over it is");
            Assert.That(WayThrough.Flight(surfaces, rules, layout, AnotherWay), Is.True, "nor is the other one");
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            Assert.That(Along(graph, Under), Is.False, "no portal runs along the flight under the other");
            Assert.That(Along(graph, OverIt), Is.True, "the flight over it is still a way");
            Vec3 start = new Vec3(8.0, Tween, 0.0);
            int on = surfaces.Under(start, rules.StepHeight);
            Vec3 hold = new Vec3(0.0, 0.0, -3.0);
            int goal = graph.ZoneAt(hold, surfaces.Under(hold, rules.StepHeight));
            List<WalkGraph.Portal> legs = graph.Route(start, on, goal, Level(layout));
            Assert.That(legs, Is.Not.Empty, "the hold is reached another way");
            foreach (WalkGraph.Portal leg in legs)
            {
                Assert.That(leg.Ramp, Is.Not.EqualTo(Under), "and never down the flight under the other");
            }
        }

        /// <summary>The doorway of hers whose middle stands at a point, or null.</summary>
        private ShipRoom.Door? DoorAt(Vec3 at)
        {
            BrawlRules rules = TestData.Rules();
            foreach (ShipRoom room in _layout.Rooms)
            {
                foreach (ShipRoom.Door door in room.Doors(_surfaces, rules.CrawlHeight, rules.StepHeight))
                {
                    if (door.Middle().DistanceTo(new Vec2(at.X, at.Z)) < 0.1)
                    {
                        return door;
                    }
                }
            }

            return null;
        }

        private static Vec2[] BothWays(ShipRoom.Door door)
        {
            return new[] { door.Outward, -door.Outward };
        }

        [Test]
        public void ADoorwayNoBodyGetsThroughHasNoPortalAndAWayRound()
        {
            BrawlRules rules = TestData.Rules();
            ShipRoom.Door? door = DoorAt(BesideTheStair);
            Assert.That(door, Is.Not.Null, "the join beside the stair's side");
            foreach (Vec2 way in BothWays(door!))
            {
                double off = WayThrough.Doorway(_surfaces, rules, door!, BesideTheStair.Y, way);
                Assert.That(double.IsNaN(off), Is.True, "no body gets through it");
            }

            double[] offs = WayThrough.Crossings(_surfaces, rules, door!, BesideTheStair.Y);
            Assert.That(double.IsNaN(offs[0]) && double.IsNaN(offs[1]), Is.True, "no way either way");
            Assert.That(DoorwaysAt(BesideTheStair), Is.EqualTo(0), "no portal through it");
            int from = _surfaces.Under(InThePassage, rules.StepHeight);
            int other = Zone(InTheOtherPassage);
            Assert.That(_graph.Route(InThePassage, from, other, _dry), Is.Not.Empty, "a way round");
        }

        [Test]
        public void DoorwaysOnceOntoAFlightLetABodyThroughBothWays()
        {
            BrawlRules rules = TestData.Rules();
            foreach (Vec3 at in OffTheFlights)
            {
                ShipRoom.Door? door = DoorAt(at);
                Assert.That(door, Is.Not.Null, "a doorway at " + at);
                foreach (Vec2 way in BothWays(door!))
                {
                    double off = WayThrough.Doorway(_surfaces, rules, door!, at.Y, way);
                    Assert.That(double.IsNaN(off), Is.False, "a body goes through the doorway at " + at + ", " + way);
                }
            }
        }

        [Test]
        public void ARoomsEdgeASolidStandsFlushAgainstIsWalled()
        {
            foreach (Vec3 at in AgainstSolids)
            {
                Assert.That(DoorAt(at), Is.Null, "no doorway onto the solid at " + at);
            }
        }

        /// <summary>
        /// The join of the third-class women's lavatory's two rooms on P's line runs on inside the
        /// W.C.s standing over the line, where no body but one inside them gets: walled there, its
        /// stretch to port of them lets a body through both ways (#514).
        /// </summary>
        [Test]
        public void TheWomensLavatorysJoinInsideItsWcsIsWalled()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(DoorAt(InsideTheWcs), Is.Null, "no doorway inside the W.C.s");
            ShipRoom.Door? door = DoorAt(BesideTheWcs);
            Assert.That(door, Is.Not.Null, "the join beside the W.C.s");
            foreach (Vec2 way in BothWays(door!))
            {
                double off = WayThrough.Doorway(_surfaces, rules, door!, DAftP, way);
                Assert.That(double.IsNaN(off), Is.False, "a body goes through the join beside the W.C.s, " + way);
            }

            Assert.That(DoorwaysAt(BesideTheWcs), Is.EqualTo(2), "a portal through it either way");
        }

        [Test]
        public void EDecksDoorwaysAftOfCLetABodyThroughBothWays()
        {
            BrawlRules rules = TestData.Rules();
            foreach (Vec3 at in AftOfC)
            {
                ShipRoom.Door? door = DoorAt(at);
                Assert.That(door, Is.Not.Null, "a doorway at " + at);
                foreach (Vec2 way in BothWays(door!))
                {
                    double off = WayThrough.Doorway(_surfaces, rules, door!, EDeck, way);
                    Assert.That(double.IsNaN(off), Is.False, "a body goes through the doorway at " + at + ", " + way);
                }

                Assert.That(DoorwaysAt(at), Is.EqualTo(2), "a portal through it either way");
            }
        }

        /// <summary>
        /// Whether the body in a sim's seat 0, steered along the graph's way to a goal,
        /// stands in it off any stair within so many seconds.
        /// </summary>
        private bool Walks(MatchSim sim, int goal, double seconds)
        {
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                PlayerState walker = sim.State.Seats[0];
                if (_graph.ZoneAt(walker.Pos, walker.Surface) == goal && !sim.Surfaces.IsRamp(walker.Surface))
                {
                    return true;
                }

                Vec3[] toward = _graph.Steer(walker.Pos, walker.Surface, goal, _dry);
                Vec2 move = Vec2.Zero;
                if (toward.Length != 0)
                {
                    move = new Vec2(toward[0].X - walker.Pos.X, toward[0].Z - walker.Pos.Z).Normalized();
                }

                Sims.Step(sim, Sims.Frames(Sims.Frame(0, move)));
            }

            return false;
        }

        [Test]
        public void ABodyAtRestWalksIntoEDecksRoomsAftOfCAndBackOut()
        {
            // Along the ladderway's lane, past E deck's ladder down to F and D deck's ladder down.
            MatchSim sim = Sims.Sim(2, null, _layout);
            Sims.Place(sim, 1, Vec3.Zero);
            HeldPose.Hold(sim, _dry);
            (Vec3 From, Vec3 To)[] walks =
            {
                (ByTheLadder, InTheFourBerthRoom), (ByTheLadder, InTheLavatory), (InTheFourBerthRoom, ByTheLadder),
            };
            foreach ((Vec3 from, Vec3 to) in walks)
            {
                Sims.Place(sim, 0, from);
                Assert.That(Walks(sim, Zone(to), 15.0), Is.True, "from " + from + " to " + to);
            }
        }

        /// <summary>
        /// The after second-class entrance's doorway to port on B deck opens over the head of its
        /// stair down to C deck, across the railing along the stair's side, which fences the deck
        /// past the doorway off the hole; the entrance's floor beside the stair's head is narrower
        /// than a body between the doorway's jamb and the stair. A body walking out stands on the
        /// stair's head, and the sim holds a body there by the railings along a stair's sides by its
        /// head (#552): no body walks out through the doorway, nor in, and the graph has no portal
        /// through it (#561). Its doorway to starboard lets a body through both ways, and her deck past
        /// the doorway to port is reached round by another.
        /// </summary>
        [Test]
        public void ADoorwayOverARailedStairsHeadLetsNoBodyThrough()
        {
            BrawlRules rules = TestData.Rules();
            ShipRoom.Door? door = DoorAt(OntoTheRailedHole);
            Assert.That(door, Is.Not.Null, "the entrance's doorway to port");
            double unrailed = WayThrough.Doorway(_surfaces, rules, door!, BDeck, door!.Outward, false);
            Assert.That(double.IsNaN(unrailed), Is.False, "but for the railing a body on the stair's head walks out");
            foreach (Vec2 way in BothWays(door))
            {
                double off = WayThrough.Doorway(_surfaces, rules, door, BDeck, way);
                Assert.That(double.IsNaN(off), Is.True, "the railing holds a body back the way " + way + ", at " + off);
            }

            Assert.That(DoorwaysAt(OntoTheRailedHole), Is.EqualTo(0), "no portal through the doorway to port");
            Assert.That(DoorwaysAt(TheWayToStarboard), Is.EqualTo(2), "its doorway to starboard, both ways");
            Vec3 inTheEntrance = (TheWayToStarboard + new Vec3(-1.0, 0.0, -1.0)).Held();
            Vec3 onHerDeck = (OntoTheRailedHole + new Vec3(0.0, 0.0, -0.8).Held()).Held();
            int entrance = Zone(inTheEntrance);
            int deck = Zone(onHerDeck);
            Assert.That(entrance, Is.Not.EqualTo(deck), "the doorway joins the entrance and her deck");
            (Vec3 From, int To)[] walks = { (inTheEntrance, deck), (onHerDeck, entrance) };
            foreach ((Vec3 from, int to) in walks)
            {
                int on = _surfaces.Under(from, rules.StepHeight);
                Assert.That(_graph.Route(from, on, to, _dry), Is.Not.Empty, "a way round from " + from);
            }
        }

        /// <summary>
        /// A portal's room end is the piece a body walking in through the doorway first stands in.
        /// Into the T.R.S. through its doorway aft, where a body goes out, a body's straight walk in
        /// runs along the solid under the stair's head, where no body stands: the solid pushes it
        /// aside onto the floor by the doorway, and that floor is the way's end. The doorway keeps a
        /// portal either way (#561).
        /// </summary>
        [Test]
        public void AWayInPushedAsideByAStairsSolidEndsBesideIt()
        {
            Assert.That(DoorwaysAt(OutOfTheTrs), Is.EqualTo(2), "a portal through the T.R.S.'s doorway either way");
        }

        /// <summary>
        /// A way through a doorway begins where a body stands in the zone it leads out of. Where a
        /// stair runs under or through a doorway, a body walking through it there stands on the stair
        /// — down in its well under the floor, or on its foot — and a body on a stair is in the zone
        /// of the end it is nearer in height, never the room whose floor the stair cuts: the graph has
        /// no portal there, and a body on that floor goes round by another (#551).
        /// </summary>
        [Test]
        public void NoDoorwaysWayThroughBeginsOnAStairOutOfAnotherZone()
        {
            foreach (Vec3[] row in StairsThroughDoorways)
            {
                int from = Zone(row[1]);
                int to = Zone(row[2]);
                Assert.That(from, Is.Not.EqualTo(to), "the doorway at " + row[0] + " joins two zones");
                foreach (WalkGraph.Portal portal in _graph.Portals())
                {
                    bool through = portal.FromZone == from && portal.ToZone == to;
                    if (portal.Ramp == WalkGraph.None && through)
                    {
                        Assert.That(
                            portal.Entry.DistanceTo(row[0]),
                            Is.GreaterThan(0.3),
                            "no way from " + row[1] + " to " + row[2] + " through the doorway at " + row[0]);
                    }
                }
            }
        }

        /// <summary>
        /// The orlop's cargo hold opens into the firemen's spiral trunk across the wells of its two
        /// ladders up from the tank top, whose heads are in the trunk; between their railings the
        /// hold's floor is half a metre wide, narrower than a body. A body on a ladder, under the
        /// hold's floor in its well, first stands clear past the doorway's line: it never stood on
        /// the hold's side, and no body walks out of the hold through the doorway (#551).
        /// </summary>
        [Test]
        public void NoBodyWalksOutOfTheOrlopHoldBetweenItsLadderWells()
        {
            BrawlRules rules = TestData.Rules();
            ShipRoom.Door? door = DoorAt(BetweenTheLadderWells);
            Assert.That(door, Is.Not.Null, "the hold's doorway into the trunk");
            Assert.That(door!.Outward, Is.EqualTo(new Vec2(1.0, 0.0)), "out of the hold, aft");
            double off = WayThrough.Doorway(_surfaces, rules, door, OrlopForward, door.Outward);
            Assert.That(double.IsNaN(off), Is.True, "no body walks out through it, at " + off);
        }

        [Test]
        public void ABodyAlongAStairsWellOnFDeckAftOfCWalksRoundItToPort()
        {
            // From the passage to starboard of the well of the stair down to the orlop, its railing
            // along the passage's side, into the passage west of it: along the passage aft of C to
            // port, never across the well.
            MatchSim sim = Sims.Sim(2, null, _layout);
            Sims.Place(sim, 1, Vec3.Zero);
            HeldPose.Hold(sim, _dry);
            Sims.Place(sim, 0, AlongTheWell);
            Vec3 to = StairsThroughDoorways[0][2];
            Assert.That(Walks(sim, Zone(to), 10.0), Is.True, "into the passage west of the well");
        }

        [Test]
        public void HerOtherShipsLoseNoPortal()
        {
            BrawlRules rules = TestData.Rules();
            foreach (string ship in new[] { "steamer", "trawler", "tug", "barque", "ferry", "freighter" })
            {
                ShipLayout layout = TestData.Layout(ship);
                Surfaces surfaces = TestData.Surfaces(layout);
                for (int index = 0; index < layout.Ramps.Count; index++)
                {
                    Assert.That(
                        WayThrough.Flight(surfaces, rules, layout, index), Is.True, ship + "'s ramp " + index + " is walked");
                }

                foreach (ShipRoom room in layout.Rooms)
                {
                    foreach (ShipRoom.Door door in room.Doors(surfaces, rules.CrawlHeight, rules.StepHeight))
                    {
                        // Only a doorway the graph puts a portal through: onto a floor (WalkGraph's lead).
                        Vec2 beyond = (door.Middle() + (door.Outward * rules.BodyRadius * 2.0)).Held();
                        Vec3 outside = new Vec3(beyond.X, room.FloorHeight, beyond.Y).Held();
                        int onto = surfaces.Under(outside, rules.StepHeight);
                        if (door.Width() < rules.BodyRadius * 2.0 || onto == Surfaces.None)
                        {
                            continue;
                        }

                        if (surfaces.IsRamp(onto))
                        {
                            continue;
                        }

                        foreach (Vec2 way in BothWays(door))
                        {
                            double off = WayThrough.Doorway(surfaces, rules, door, room.FloorHeight, way);
                            Assert.That(
                                double.IsNaN(off), Is.False, ship + "'s " + room.Name + " has a doorway a body goes through");
                        }
                    }
                }
            }
        }

        [Test]
        public void AFlightUnderADeckTooLowToCrawlUnderIsNoWay()
        {
            // A deck at 0, x -6…6, a landing a metre up forward of x 4, and a flight up to it over
            // x 0…4 — test data — under a roof: 0.6 m over the flight's head is too low for anybody,
            // 2 m over it is not.
            BrawlRules rules = TestData.Rules();
            foreach (double roof in new[] { 1.6, 3.0 })
            {
                ShipLayout layout = new ShipLayout();
                layout.Freeboard = 6.0;
                layout.Platforms = new List<ShipPlatform>
                {
                    Platform("deck", new Rect2(-6.0, -4.0, 10.0, 8.0), 0.0),
                    Platform("landing", new Rect2(4.0, -4.0, 2.0, 8.0), 1.0),
                    Platform("roof", new Rect2(0.0, -4.0, 4.0, 8.0), roof),
                };
                layout.Ramps = new List<ShipRamp> { Flight(new Rect2(0.0, -1.0, 4.0, 2.0), 0.0, 1.0) };
                Surfaces surfaces = TestData.Surfaces(layout);
                bool walked = roof > 2.0;
                Assert.That(WayThrough.Flight(surfaces, rules, layout, 0), Is.EqualTo(walked), "under " + roof + " m");
                WalkGraph graph = new WalkGraph(layout, surfaces, rules);
                Assert.That(Along(graph, 0), Is.EqualTo(walked), "a way along it under " + roof + " m");
            }
        }

        [Test]
        public void AFlightASolidStandsInIsNoWay()
        {
            // A deck at 0, x -6…4, a landing a metre up forward of x 4, and a flight up to it over
            // x 0…4 — test data — with, and without, a block standing across the flight's run over
            // x 1.5…2.5, from the deck up to the landing's height: more than a step over the flight
            // there, so that a body walking up the flight walks into its face, and one walking down it
            // into its other, or off its top onto the flight past it. So stood the solid in the
            // Titanic's ladder down from D deck to E deck aft of C to port, x 82.25…83.0 (#537, #541).
            BrawlRules rules = TestData.Rules();
            foreach (bool solid in new[] { false, true })
            {
                ShipLayout layout = new ShipLayout();
                layout.Freeboard = 6.0;
                layout.Platforms = new List<ShipPlatform>
                {
                    Platform("deck", new Rect2(-6.0, -4.0, 10.0, 8.0), 0.0),
                    Platform("landing", new Rect2(4.0, -4.0, 2.0, 8.0), 1.0),
                };
                layout.Ramps = new List<ShipRamp> { Flight(new Rect2(0.0, -1.0, 4.0, 2.0), 0.0, 1.0) };
                if (solid)
                {
                    ShipBlocker block = Wall(new Rect2(1.5, -1.2, 1.0, 2.4));
                    block.Top = 1.0;
                    layout.Blockers = new List<ShipBlocker> { block };
                }

                Surfaces surfaces = TestData.Surfaces(layout);
                Vec3 held = WayThrough.SolidIn(surfaces, rules, layout, 0);
                Assert.That(held == Vec3.Inf, Is.EqualTo(!solid), "a solid in it: " + solid);
                if (solid)
                {
                    Assert.That(held.X, Is.InRange(1.5 - rules.BodyRadius, 2.5), "where the block stands");
                }

                Assert.That(WayThrough.Flight(surfaces, rules, layout, 0), Is.EqualTo(!solid), "walked: " + solid);
                WalkGraph graph = new WalkGraph(layout, surfaces, rules);
                Assert.That(Along(graph, 0), Is.EqualTo(!solid), "a way along it: " + solid);
            }
        }

        /// <summary>The ramp of hers whose area holds a point over E deck, or None.</summary>
        private int Ladder(Vec2 point)
        {
            for (int index = 0; index < _layout.Ramps.Count; index++)
            {
                ShipRamp ramp = _layout.Ramps[index];
                if (ramp.Area.HasPoint(point) && SimMath.IsEqualApprox(ramp.Base(), EDeck))
                {
                    return index;
                }
            }

            return WalkGraph.None;
        }

        /// <summary>
        /// Her ladders down from D deck to E deck aft of C, to port and to starboard, have no solid
        /// standing in their runs, so the graph has a way along each. In the port one's stood a block
        /// from x 82.25 to 83.0 up to D deck, the recess of E deck's ladderway passage under its high
        /// end, made a store (#537, #541).
        /// </summary>
        [Test]
        public void HerLaddersDownToEDeckAftOfCAreWays()
        {
            BrawlRules rules = TestData.Rules();
            foreach (Vec2 at in new[] { PortLadder, StarboardLadder })
            {
                int ladder = Ladder(at);
                Assert.That(ladder, Is.Not.EqualTo(WalkGraph.None), "the ladder at " + at);
                Vec3 held = WayThrough.SolidIn(_surfaces, rules, _layout, ladder);
                Assert.That(held == Vec3.Inf, Is.True, "no solid in the run of the ladder at " + at);
                Assert.That(WayThrough.Flight(_surfaces, rules, _layout, ladder), Is.True, "walked at " + at);
                Assert.That(Along(_graph, ladder), Is.True, "a way along the ladder at " + at);
            }
        }

        /// <summary>
        /// Whether the body in a sim's seat 0, walking along x one way at rest from where it
        /// stands, stands off any stair on a deck's height past an x within so many seconds.
        /// </summary>
        private static bool WalksAlong(MatchSim sim, double toward, double past, double deck, double seconds)
        {
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                PlayerState walker = sim.State.Seats[0];
                bool beyond = toward > 0.0 ? walker.Pos.X > past : walker.Pos.X < past;
                if (beyond && Math.Abs(walker.Pos.Y - deck) < 0.05 && !sim.Surfaces.IsRamp(walker.Surface))
                {
                    return true;
                }

                Sims.Step(sim, Sims.Frames(Sims.Frame(0, new Vec2(toward, 0.0))));
            }

            return false;
        }

        /// <summary>
        /// A body at rest walks up her ladder from E deck to D deck aft of C to port along its
        /// middle, from the cross passage aft of its foot onto the third-class open space past its
        /// head; and from rest on that open space down it into the cross passage (#541).
        /// </summary>
        [Test]
        public void ABodyWalksUpAndDownHerPortLadderToDDeckAftOfC()
        {
            int index = Ladder(PortLadder);
            Assert.That(index, Is.Not.EqualTo(WalkGraph.None), "the ladder to port");
            ShipRamp ladder = _layout.Ramps[index];
            double middle = ladder.Area.GetCenter().Y;
            double deckD = Math.Max(ladder.StartHeight, ladder.EndHeight);
            MatchSim sim = Sims.Sim(2, null, _layout);
            Sims.Place(sim, 1, Vec3.Zero);
            HeldPose.Hold(sim, _dry);
            Sims.Place(sim, 0, new Vec3(ladder.Area.Position.X - 0.75, EDeck, middle));
            double head = ladder.Area.End.X + 0.5;
            Assert.That(WalksAlong(sim, 1.0, head, deckD, 15.0), Is.True, "up onto D deck");
            Sims.Place(sim, 0, new Vec3(ladder.Area.End.X + 0.75, deckD, middle));
            double foot = ladder.Area.Position.X - 0.5;
            Assert.That(WalksAlong(sim, -1.0, foot, EDeck, 15.0), Is.True, "down into the cross passage");
        }

        [Test]
        public void ADoorwayOntoAStairsFootGivesOntoTheStair()
        {
            // A cabin, x -4…0 and z -2…2, walled but for its forward side, on a deck that runs on
            // forward under a steep flight rising forward from the doorway, as wide as the doorway,
            // 2 m up over x 0…2.4 to a landing — test data. A body walking out through the doorway
            // walks up the flight: a body's width out its feet are on it, 0.67 m over the deck under
            // it, inside the flight's solid, where no body stands. The doorway gives onto no zone, and
            // the cabin's way out is up the flight — as from the Titanic's E deck passage aft of C to
            // starboard, at the foot of the ladder down from D deck there (#537).
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 6.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("deck", new Rect2(-6.0, -4.0, 8.4, 8.0), 0.0),
                Platform("landing", new Rect2(2.4, -4.0, 2.0, 8.0), 2.0),
            };
            layout.Blockers = new List<ShipBlocker>
            {
                Wall(new Rect2(-4.1, -2.1, 4.2, 0.2)),
                Wall(new Rect2(-4.1, 1.9, 4.2, 0.2)),
                Wall(new Rect2(-4.1, -2.1, 0.2, 4.2)),
            };
            layout.Ramps = new List<ShipRamp> { Flight(new Rect2(0.0, -2.0, 2.4, 4.0), 0.0, 2.0) };
            layout.Rooms = new List<ShipRoom> { RoomOver("cabin", new Rect2(-4.0, -2.0, 4.0, 4.0)) };
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                bool outOf = portal.FromZone == 0 || portal.ToZone == 0;
                Assert.That(
                    outOf && portal.Ramp == WalkGraph.None,
                    Is.False,
                    "no doorway out of the cabin onto the deck under the flight, at " + portal.Entry);
            }

            Vec3 start = new Vec3(3.4, 2.0, 0.0).Held();
            List<WalkGraph.Portal> legs = graph.Route(start, surfaces.Under(start, rules.StepHeight), 0, Level(layout));
            Assert.That(legs.Count, Is.EqualTo(1), "the cabin is reached down the flight");
            if (legs.Count != 0)
            {
                Assert.That(legs[0].Ramp, Is.EqualTo(0), "along it");
            }
        }

        [Test]
        public void AWideDoorwayWhoseMiddleGivesOntoAStairGivesOntoTheDeckBesideIt()
        {
            // A cabin, x -4…0 and z -4…0, walled but for its forward side, 4 m wide, on a deck — test
            // data. A flight rises forward from 0.4 m off the doorway's middle, a metre wide, to a
            // landing: a body's width out through the doorway's middle is on the flight, either side
            // of it on the deck. A way out onto the deck stands, as wide as it is, either side of the
            // flight, never across it: a body walking out over the flight's foot is on the flight.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 6.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("deck", new Rect2(-6.0, -6.0, 10.4, 12.0), 0.0),
                Platform("landing", new Rect2(4.4, -3.0, 2.0, 2.0), 1.0),
            };
            layout.Blockers = new List<ShipBlocker>
            {
                Wall(new Rect2(-4.1, -4.1, 4.2, 0.2)),
                Wall(new Rect2(-4.1, -0.1, 4.2, 0.2)),
                Wall(new Rect2(-4.1, -4.1, 0.2, 4.2)),
            };
            layout.Ramps = new List<ShipRamp> { Flight(new Rect2(0.4, -2.5, 4.0, 1.0), 0.0, 1.0) };
            layout.Rooms = new List<ShipRoom> { RoomOver("cabin", new Rect2(-4.0, -4.0, 4.0, 4.0)) };
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            int deck = graph.DeckOf(0);
            HashSet<(int From, int To)> ways = new HashSet<(int From, int To)>();
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                if (portal.Ramp == WalkGraph.None)
                {
                    ways.Add((portal.FromZone, portal.ToZone));
                }
            }

            Assert.That(ways.Contains((0, deck)), Is.True, "out of the cabin onto the deck");
            Assert.That(ways.Contains((deck, 0)), Is.True, "and back in");
            HashSet<int> sides = new HashSet<int>();
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                if (portal.Ramp == WalkGraph.None && portal.FromZone == 0)
                {
                    double near = portal.Entry.Z + portal.HalfWidth;
                    double far = portal.Entry.Z - portal.HalfWidth;
                    Assert.That(
                        near < -2.4 || far > -1.6,
                        Is.True,
                        "the way out at z " + portal.Entry.Z + ", " + (portal.HalfWidth * 2.0) + " wide, keeps off the flight");
                    sides.Add(Math.Sign(portal.Entry.Z + 2.0));
                }
            }

            Assert.That(sides.Count, Is.EqualTo(2), "a way out either side of the flight");
            Vec3 start = new Vec3(-3.0, 0.0, 4.0);
            List<WalkGraph.Portal> legs = graph.Route(start, surfaces.Under(start, rules.StepHeight), 0, Level(layout));
            Assert.That(legs, Is.Not.Empty, "so the cabin is not sealed");
        }

        [Test]
        public void AFlightsFootShortOfItsRoomsEdgeEndsInTheRoom()
        {
            // A hall, x -4…4, walled all round on a floor at 0 that runs on 0.4 m past its forward
            // wall, and a deck 2 m up aft of it — test data. A flight down from the deck into the hall
            // ends 0.44 m short of the hall's forward edge: a body's width on past its foot is past the
            // hall's wall, on that floor but in no room. The flight is the only way in.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 6.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("deck", new Rect2(-10.0, -4.0, 6.0, 8.0), 2.0),
                Platform("floor", new Rect2(-4.0, -4.0, 8.4, 8.0), 0.0),
            };
            layout.Blockers = new List<ShipBlocker>
            {
                Wall(new Rect2(-4.1, -4.1, 8.2, 0.2)),
                Wall(new Rect2(-4.1, 3.9, 8.2, 0.2)),
                Wall(new Rect2(3.9, -4.1, 0.2, 8.2)),
                Wall(new Rect2(-4.1, -4.1, 0.2, 3.1)),
                Wall(new Rect2(-4.1, 1.0, 0.2, 3.1)),
            };
            layout.Ramps = new List<ShipRamp> { Flight(new Rect2(-4.0, -1.0, 7.56, 2.0), 2.0, 0.0) };
            layout.Rooms = new List<ShipRoom> { RoomOver("hall", new Rect2(-4.0, -4.0, 8.0, 8.0)) };
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            WalkGraph.Portal? foot = graph.WayOff(surfaces.RampSurface(0), 0);
            Assert.That(foot, Is.Not.Null, "the flight's foot is in the hall");
            Vec3 start = new Vec3(-7.0, 2.0, 0.0);
            List<WalkGraph.Portal> legs = graph.Route(start, surfaces.Under(start, rules.StepHeight), 0, Level(layout));
            Assert.That(legs, Is.Not.Empty, "so the hall is reached down it");
        }
    }
}

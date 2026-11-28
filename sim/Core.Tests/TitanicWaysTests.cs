using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>A quarter-metre step over the floor toward an aim, as the Godot tests take it with 32-bit vectors.</summary>
    internal static class FloorSteps
    {
        /// <summary>Godot's Vector3.limit_length.</summary>
        public static Vec3 LimitLength(Vec3 vector, double length)
        {
            double had = vector.Length();
            if (had > 0.0 && length < had)
            {
                vector = (vector * (1.0 / had)).Held() * length;
            }

            return vector.Held();
        }

        /// <summary>A quarter metre from a point toward an aim, over the floor.</summary>
        public static Vec3 Toward(Vec3 at, Vec3 aim)
        {
            Vec2 flat = new Vec2(aim.X - at.X, aim.Z - at.Z).Held();
            return (at + LimitLength(new Vec3(flat.X, 0.0, flat.Y), 0.25)).Held();
        }

        public static double Flat(Vec3 at, Vec3 to)
        {
            return new Vec2(at.X - to.X, at.Z - to.Z).Held().Length();
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_flush_tops.gd: a wall's top flush with the deck
    /// over it (#558). Where the deck leaves it bare, beside a passage a metre lower, a body
    /// walking the deck steps onto it, as on the steamer, whose below-decks wall 13 stands flush
    /// with her main deck beside her side passage. That body is on the deck: its floor
    /// (Surfaces.Footing), its headroom (BrawlRules.HeightAt) and its zone (WalkGraph.ZoneAt)
    /// are the deck's, never those of the floor the wall stands on below. Before, a bot there
    /// reckoned itself below decks and turned back. And a box stands on the floor under it
    /// whatever a float32 makes of that floor's height.
    /// </summary>
    [Category("Bots")]
    public class FlushTopsTests
    {
        private const double Deck = 0.0;
        private const double Lower = -2.6;
        private const double Passage = -1.0;

        /// <summary>The awning over the deck, lower than a body is tall.</summary>
        private const double Awning = 1.5;

        /// <summary>On the wall's bare top, by the passage; and on the deck beside it.</summary>
        private static readonly Vec3 OnTheWall = new Vec3(0.0, Deck, 2.0);
        private static readonly Vec3 OnTheDeck = new Vec3(-0.5, Deck, 2.0);

        /// <summary>A floor at a height no float32 holds, which one rounds down (2.29999995), and a box on it.</summary>
        private const double Raised = 2.3;

        private static ShipPlatform Platform(string name, Rect2 area, double height)
        {
            ShipPlatform platform = new ShipPlatform();
            platform.Name = name;
            platform.Area = area;
            platform.Height = height;
            return platform;
        }

        /// <summary>
        /// Test data, no ship's. A deck at 0 m under an awning, whole forward of z 1 and aft of it
        /// only to port of the wall (x −0.1); aft, to starboard of the wall, a passage a metre lower;
        /// a lower deck under them all; and the wall, from the lower deck up to the deck, x −0.1 to
        /// 0.1 and z −3 to 3, its middle under the deck.
        /// </summary>
        private static ShipLayout Layout()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.MinSeats = 1;
            layout.MaxSeats = 1;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("deck fore", new Rect2(-4.0, -3.0, 8.0, 4.0), Deck),
                Platform("deck aft", new Rect2(-4.0, 1.0, 3.9, 2.0), Deck),
                Platform("passage", new Rect2(0.1, 1.0, 3.9, 2.0), Passage),
                Platform("lower", new Rect2(-4.0, -3.0, 8.0, 6.0), Lower),
                Platform("awning", new Rect2(-4.0, -3.0, 8.0, 6.0), Awning),
            };
            ShipBlocker wall = new ShipBlocker();
            wall.Area = new Rect2(-0.1, -3.0, 0.2, 6.0);
            wall.Bottom = Lower;
            wall.Top = Deck;
            layout.Blockers = new List<ShipBlocker> { wall };
            return layout;
        }

        [Test]
        public void AWallsBareTopFlushWithADeckIsWalkedAsThatDeck()
        {
            ShipLayout layout = Layout();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            int top = surfaces.Under(OnTheWall, rules.StepHeight);
            Assert.That(top, Is.EqualTo(layout.Platforms.Count), "on the wall's top");
            int fore = TestData.PlatformNamed(layout, "deck fore");
            Assert.That(surfaces.Footing(top), Is.EqualTo(fore), "the deck over its middle, not the one it stands on");
            Assert.That(
                rules.HeightAt(surfaces, OnTheWall),
                Is.EqualTo(rules.HeightAt(surfaces, OnTheDeck)),
                "a body crawls under the awning there as on the deck beside it");
            Assert.That(rules.HeightAt(surfaces, OnTheDeck), Is.EqualTo(rules.CrawlHeight), "which is low");
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            int deck = graph.DeckOf(fore);
            Assert.That(graph.DeckOf(TestData.PlatformNamed(layout, "deck aft")), Is.EqualTo(deck), "one deck");
            Assert.That(graph.ZoneAt(OnTheWall, top), Is.EqualTo(deck), "in the deck's zone");
            Assert.That(deck, Is.Not.EqualTo(graph.DeckOf(TestData.PlatformNamed(layout, "lower"))), "not below");
        }

        [Test]
        public void ABoxStandsOnAFloorAFloat32RoundsUnder()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("floor", new Rect2(-4.0, -4.0, 8.0, 8.0), 0.0),
                Platform("raised", new Rect2(-2.0, -2.0, 4.0, 4.0), Raised),
            };
            ShipBlocker box = new ShipBlocker();
            box.Area = new Rect2(-0.5, -0.5, 1.0, 1.0);
            box.Bottom = Raised;
            box.Top = Raised + 0.6;
            layout.Blockers = new List<ShipBlocker> { box };
            Surfaces surfaces = TestData.Surfaces(layout);
            Assert.That(new Vec3(0.0, Raised, 0.0).Held().Y, Is.LessThan(Raised), "the float32 rounds it under");
            Assert.That(
                surfaces.Footing(layout.Platforms.Count),
                Is.EqualTo(TestData.PlatformNamed(layout, "raised")),
                "on the raised floor, not the one under it");
        }

        /// <summary>
        /// A step's riser stands half under the edge of the floor it climbs to, its top flush with
        /// that floor: past the edge a body on it is over the floor below, which it stands on, not
        /// on the one above. Read as the floor above, it stood in no room of that floor's, in its
        /// open deck: the Titanic's doorways onto such risers below her main deck opened onto floor
        /// no room holds (test_titanic_open_decks).
        /// </summary>
        [Test]
        public void AStepsRiserTopPastTheFloorItClimbsToIsTheFloorBelow()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.Platforms = new List<ShipPlatform>
            {
                Platform("upper", new Rect2(-4.0, -3.0, 4.0, 6.0), 0.5),
                Platform("lower", new Rect2(0.0, -3.0, 4.0, 6.0), 0.0),
            };
            ShipBlocker riser = new ShipBlocker();
            riser.Area = new Rect2(-0.1, -3.0, 0.2, 6.0);
            riser.Bottom = 0.0;
            riser.Top = 0.5;
            layout.Blockers = new List<ShipBlocker> { riser };
            Surfaces surfaces = TestData.Surfaces(layout);
            Vec3 pastTheEdge = new Vec3(0.05, 0.5, 0.0).Held();
            int top = surfaces.Under(pastTheEdge, TestData.Rules().StepHeight);
            Assert.That(top, Is.EqualTo(layout.Platforms.Count), "on the riser's top");
            Assert.That(surfaces.Footing(top), Is.EqualTo(TestData.PlatformNamed(layout, "lower")), "below");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_titanic_stall_lanes.gd: lanes on the Titanic a bot
    /// stalled in (#501, #505). A body walks past the foot of A deck's after ladders on B deck's
    /// open after end, which ran on aft from the plate's ladders to fill her deck from A deck's
    /// step to her after rail. On G deck it walks from the passage aft of K between the brine
    /// tank room and the paint store out onto the passage along the casing, whose mouth the
    /// engine oil tank's nudge closed. On D deck it walks along the third-class passage aft of P
    /// either side of its trunk, which left the cabins aft of it no way in that a body takes. And
    /// a bot finds its way round to a target past C deck's doorway into the second-class entrance
    /// aft, whose clear width leaves a body's middle a lane no square's middle of the way
    /// round's search falls in.
    /// </summary>
    [Category("Brains")]
    public class TitanicStallLanesTests
    {
        private const double BDeck = 2.75;

        /// <summary>D deck aft of P, at P's top (#503).</summary>
        private const double DAft = -2.1875;
        private const double GDeck = -11.0;

        /// <summary>B deck's open after end, starboard and port of her middle, walked along her after rail.</summary>
        private static readonly Vec3[] PastTheLadderFeet =
        {
            new Vec3(-90.0, BDeck, 5.3).Held(), new Vec3(-90.1, BDeck, 5.3).Held(), new Vec3(-90.0, BDeck, -5.3).Held(),
        };

        /// <summary>How far along her after rail the walk gets: past the ladder's foot, z ±6.06 … ±7.06.</summary>
        private const double BeyondTheFoot = 7.4;

        /// <summary>G deck: the passage aft of K, and the passage along the casing past its mouth.</summary>
        private static readonly Vec3 InThePassage = new Vec3(-43.0, GDeck, -12.4).Held();
        private const double AlongTheCasing = -9.5;

        /// <summary>
        /// D deck aft of P: the passage's lanes starboard and port of the trunk, from its after
        /// side, and how far forward past its forward side, x -122.47, the walk gets.
        /// </summary>
        private static readonly Vec3[] AbaftTheTrunk =
        {
            new Vec3(-126.75, DAft, -0.99).Held(), new Vec3(-126.75, DAft, 0.99).Held(),
        };

        private const double ForwardOfTheTrunk = -122.3;

        /// <summary>C deck: by the doorway into the second-class entrance aft, and a target beyond it.</summary>
        private static readonly Vec3 ByTheDoorway = new Vec3(-90.4, 0.0, -7.93).Held();
        private static readonly Vec3 PastTheDoorway = new Vec3(-89.0, 0.0, -7.375).Held();

        /// <summary>A body this thin touches only what a body walks into (test_bot_floor_way).</summary>
        private const double Feet = 0.05;

        private ShipLayout _layout = null!;
        private readonly BrawlRules _rules = TestData.Rules();

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
        }

        /// <summary>
        /// Where a body placed at a point on her, held dry and level, stands after walking along
        /// a move for so many seconds.
        /// </summary>
        private Vec3 Walked(Vec3 from, Vec2 move, double seconds)
        {
            MatchSim sim = Sims.Sim(2, null, _layout);
            Sims.Place(sim, 0, from);
            Sims.Place(sim, 1, Vec3.Zero);
            HeldPose.Hold(sim, GraphWalks.Dry(_layout));
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, move)));
            }

            return sim.State.Seats[0].Pos;
        }

        [Test]
        public void ABodyWalksPastTheFootOfADecksAfterLadders()
        {
            foreach (Vec3 from in PastTheLadderFeet)
            {
                double way = Math.Sign(from.Z);
                Vec3 at = Walked(from, new Vec2(0.0, way), 1.5);
                Assert.That(at.Z * way, Is.GreaterThan(BeyondTheFoot), "from " + from + " along her after rail");
                Assert.That(at.Y, Is.EqualTo(BDeck).Within(0.01), "on B deck");
            }
        }

        [Test]
        public void ABodyWalksOutOfThePassageAftOfKOntoTheCasings()
        {
            Vec3 at = Walked(InThePassage, new Vec2(0.0, 1.0), 1.5);
            Assert.That(at.Z, Is.GreaterThan(AlongTheCasing), "through the passage's mouth");
        }

        [Test]
        public void ABodyWalksPastTheTrunkInDDecksPassageAftOfP()
        {
            foreach (Vec3 from in AbaftTheTrunk)
            {
                Vec3 at = Walked(from, new Vec2(1.0, 0.0), 1.5);
                Assert.That(at.X, Is.GreaterThan(ForwardOfTheTrunk), "from " + from + " along its lane");
            }
        }

        [Test]
        public void ABotFindsItsWayRoundPastADoorwayABodyJustFits()
        {
            WalkGraph graph = new WalkGraph(_layout, TestData.Surfaces(_layout), _rules);
            Surfaces surfaces = graph.Surfaces();
            BotFloorWay way = new BotFloorWay(graph, _rules, 1);
            Vec3 at = ByTheDoorway;
            for (int look = 0; look < 80; look++)
            {
                Vec3 aim = way.Toward(at, surfaces.Under(at, _rules.StepHeight), null, PastTheDoorway);
                at = FloorSteps.Toward(at, aim);
                int surface = surfaces.Under(at, _rules.StepHeight);
                Assert.That(surface, Is.Not.EqualTo(Surfaces.None), "on a floor at " + at);
                Vec3 feet = new Vec3(at.X, surfaces.HeightAt(surface, at), at.Z).Held();
                List<Surfaces.Contact> held = surfaces.ObstacleContacts(
                    feet, Feet, _rules.BodyHeight, _rules.StepHeight, Surfaces.None, _rules.CrawlHeight);
                Assert.That(held, Is.Empty, "never into a wall at " + at);
                if (FloorSteps.Flat(at, PastTheDoorway) < 0.5)
                {
                    break;
                }
            }

            Assert.That(FloorSteps.Flat(at, PastTheDoorway), Is.LessThan(0.5), "at it");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_titanic_ways_down.gd: ways down through the
    /// Titanic a body walks (#501). Her after second-class stairway's flights alternate the way
    /// they rise, so a body off one flight's foot walks round the well onto the next one's head,
    /// from D deck down to G deck, and the bots' route goes that way. No manhole down into her
    /// double bottom stands in a passage through her coal or in a door's mouth, so every passage
    /// opens both ways onto the rooms at its ends.
    /// </summary>
    [Category("Brains")]
    public class TitanicWaysDownTests
    {
        /// <summary>D deck aft of bulkhead N, stepped up to her sheer there.</summary>
        private const double DDeckAft = -2.9375;
        private const double EDeck = -5.9375;
        private const double FDeck = -8.5625;
        private const double GDeck = -11.0;
        private const double DoubleBottom = -19.8125;

        /// <summary>
        /// A point in each lane of the after second-class stairway's well: D deck's flight down to E
        /// comes down to port, E deck's down to F to starboard, F deck's down to G to port.
        /// </summary>
        private static readonly Vec2 DFlight = new Vec2(-92.5, -1.8).Held();
        private static readonly Vec2 EFlight = new Vec2(-91.5, 2.1).Held();
        private static readonly Vec2 FFlight = new Vec2(-91.0, -1.8).Held();

        /// <summary>
        /// On D deck in the after second-class entrance, aft of the stairway's well, and on G deck
        /// in its entrance.
        /// </summary>
        private static readonly Vec3 OnDDeck = new Vec3(-94.0, DDeckAft, 0.15625);
        private static readonly Vec3 OnGDeck = new Vec3(-89.0, GDeck, -1.0);

        /// <summary>How far off a flight's end a body stands on the deck there.</summary>
        private const double OffTheEnd = 0.45;

        private ShipLayout _layout = null!;
        private Surfaces _surfaces = null!;
        private WalkGraph _graph = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            _surfaces = TestData.Surfaces(_layout);
            _graph = new WalkGraph(_layout, _surfaces, TestData.Rules());
        }

        private int Flight(Vec2 point, double @base)
        {
            for (int index = 0; index < _layout.Ramps.Count; index++)
            {
                ShipRamp ramp = _layout.Ramps[index];
                if (ramp.Area.HasPoint(point) && SimMath.IsEqualApprox(ramp.Base(), @base))
                {
                    return index;
                }
            }

            return WalkGraph.None;
        }

        private int[] Flights()
        {
            return new[] { Flight(DFlight, EDeck), Flight(EFlight, FDeck), Flight(FFlight, GDeck) };
        }

        /// <summary>Where a body stands on the deck off a ramp's high end, or its low end.</summary>
        private static Vec3 Off(ShipRamp ramp, bool high)
        {
            int end = (ramp.EndHeight > ramp.StartHeight) == high ? 1 : 0;
            Vec3 point = ramp.EndPoint(end).Held();
            Vec3 away = ((point - ramp.EndPoint(1 - end).Held()).Held() * new Vec3(1.0, 0.0, 1.0)).Held();
            return (point + (away.Normalized().Held() * OffTheEnd).Held()).Held();
        }

        private int Zone(Vec3 at)
        {
            return _graph.ZoneAt(at, _surfaces.Under(at, TestData.Rules().StepHeight));
        }

        /// <summary>The portal along a ramp from its high end, or null.</summary>
        private WalkGraph.Portal? Down(int ramp)
        {
            foreach (WalkGraph.Portal portal in _graph.Portals())
            {
                if (portal.Ramp == ramp && portal.Entry.Y > portal.Exit.Y)
                {
                    return portal;
                }
            }

            return null;
        }

        /// <summary>
        /// Walks toward a leg from a point by the floor as a bot follows it, a quarter
        /// metre a look: whether it comes within half a metre of the leg's entry.
        /// </summary>
        private bool WalksTo(WalkGraph.Portal leg, Vec3 from)
        {
            BotFloorWay way = new BotFloorWay(_graph, TestData.Rules(), 1);
            double step = TestData.Rules().StepHeight;
            Vec3 at = from;
            for (int look = 0; look < 160; look++)
            {
                int surface = _surfaces.Under(at, step);
                Vec3 aim = way.Toward(at, surface, leg, _graph.Toward(leg, at, surface));
                at = FloorSteps.Toward(at, aim);
                at = at.WithY(_surfaces.HeightAt(_surfaces.Under(at, step), at)).Held();
                if (FloorSteps.Flat(at, leg.Entry) < 0.5)
                {
                    return true;
                }
            }

            return false;
        }

        [Test]
        public void HerAfterSecondClassFlightsAlternateTheWayTheyRise()
        {
            int[] flights = Flights();
            foreach (int flight in flights)
            {
                Assert.That(flight, Is.Not.EqualTo(WalkGraph.None), "a flight in each lane of the well");
            }

            for (int index = 0; index < 2; index++)
            {
                ShipRamp upper = _layout.Ramps[flights[index]];
                ShipRamp lower = _layout.Ramps[flights[index + 1]];
                Assert.That(upper.Axis, Is.EqualTo(ShipRamp.RampAxis.X), "along her");
                bool risesForward = upper.EndHeight > upper.StartHeight;
                bool nextRisesForward = lower.EndHeight > lower.StartHeight;
                Assert.That(
                    risesForward, Is.Not.EqualTo(nextRisesForward), "flight " + index + " against flight " + (index + 1));
            }
        }

        [Test]
        public void ABodyOffEachFlightsFootWalksRoundOntoTheNextOnesHead()
        {
            int[] flights = Flights();
            for (int index = 0; index < 2; index++)
            {
                WalkGraph.Portal? leg = Down(flights[index + 1]);
                Assert.That(leg, Is.Not.Null, "a way down flight " + (index + 1));
                Vec3 foot = Off(_layout.Ramps[flights[index]], false);
                Assert.That(WalksTo(leg!, foot), Is.True, "off flight " + index + "'s foot onto the next");
            }
        }

        [Test]
        public void HerBotsRouteFromDDeckToGDeckDownTheStairway()
        {
            ShipPose dry = GraphWalks.Dry(_layout);
            int on = _surfaces.Under(OnDDeck, TestData.Rules().StepHeight);
            List<WalkGraph.Portal> legs = _graph.Route(OnDDeck, on, Zone(OnGDeck), dry);
            List<int> down = new List<int>();
            foreach (WalkGraph.Portal leg in legs)
            {
                if (leg.Ramp != WalkGraph.None)
                {
                    down.Add(leg.Ramp);
                }
            }

            Assert.That(down, Is.EqualTo(new List<int>(Flights())), "down its three flights and no other");
        }

        [Test]
        public void NoManholeStandsInAPassageThroughHerCoal()
        {
            List<Rect2> passages = new List<Rect2>();
            foreach (ShipRoom room in _layout.Rooms)
            {
                if (room.Name.StartsWith("passage, tank top", StringComparison.Ordinal))
                {
                    passages.Add(room.Area);
                }
            }

            Assert.That(passages.Count, Is.GreaterThan(0), "her passages through her coal");
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (SimMath.IsEqualApprox(ramp.Base(), DoubleBottom))
                {
                    foreach (Rect2 passage in passages)
                    {
                        Assert.That(ramp.Area.Intersects(passage), Is.False, "a manhole at " + TestData.Text(ramp.Area));
                    }
                }
            }
        }

        [Test]
        public void EveryPassageThroughHerCoalOpensBothWaysAtItsEnds()
        {
            BrawlRules rules = TestData.Rules();
            int doors = 0;
            foreach (ShipRoom room in _layout.Rooms)
            {
                if (!room.Name.StartsWith("passage, tank top", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (ShipRoom.Door door in room.Doors(_surfaces, rules.CrawlHeight, rules.StepHeight))
                {
                    doors += 1;
                    foreach (Vec2 way in new[] { door.Outward, -door.Outward })
                    {
                        Assert.That(
                            double.IsNaN(WayThrough.Doorway(_surfaces, rules, door, room.FloorHeight, way)),
                            Is.False,
                            room.Name + "'s end at " + door.Middle() + ", " + way);
                    }
                }
            }

            Assert.That(doors, Is.GreaterThan(0), "their ends");
        }
    }
}

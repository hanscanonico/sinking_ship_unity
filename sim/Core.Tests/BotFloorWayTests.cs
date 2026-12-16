using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_floor_way.gd: a bot's way over the floor to
    /// its next portal (BotFloorWay, #491), on the Titanic's G deck aft of O: the passage there
    /// holds the foot of the stair down from F deck and, beside it, the head of the stair on
    /// down to her after hold, and its door aft lies behind both. And on her forecastle, round
    /// her deck gear (#497): to its target there, and to the step up onto her head.
    /// </summary>
    [Category("Bots")]
    public class BotFloorWayTests
    {
        private const double GDeck = -11.0;

        /// <summary>In the passage, just off the foot of the stair down from F deck.</summary>
        private static readonly Vec3 StairFoot = new Vec3(-110.6, GDeck, 0.3).Held();

        /// <summary>In the passage to the two-berth room, past its door aft.</summary>
        private static readonly Vec3 PastTheDoor = new Vec3(-117.5, GDeck, 1.2).Held();

        /// <summary>In the passage, aft of both stairs, a body's width in front of that door.</summary>
        private static readonly Vec3 BeforeTheDoor = new Vec3(-115.0, GDeck, 1.2).Held();

        private const double Forecastle = 4.3125;

        /// <summary>
        /// On her forecastle, a body's width in from the head of the ladder up from her forward well
        /// to port, and by the head of the starboard ladder.
        /// </summary>
        private static readonly Vec3 PortLadderHead = new Vec3(92.4, Forecastle, -4.86).Held();
        private static readonly Vec3 StarboardLadderHead = new Vec3(95.0, Forecastle, 6.0).Held();

        /// <summary>The fore side of her foremast, standing on her centreline forward of the windlass.</summary>
        private const double ForemastForeSide = 95.875;

        /// <summary>
        /// On her forecastle abaft No. 1 hatch's port corner, beside the steam winch; inside the
        /// hatch's coaming; and on her head, up the step forward.
        /// </summary>
        private static readonly Vec3 ByNo1Hatch = new Vec3(103.2, Forecastle, -1.8).Held();
        private static readonly Vec3 InNo1Hatch = new Vec3(105.5, Forecastle, 0.0).Held();
        private static readonly Vec3 OnHerHead = new Vec3(113.0, 4.9375, 5.0).Held();

        /// <summary>
        /// D deck's third-class open space forward of B: just off the foot of the ladder down from the
        /// third-class ladderway on C deck, which rises aft from x 96.375 to 92.6875 over z -7.0 to
        /// -4.625; and past the open space's 8 m join aft, x 91.875, behind the ladder.
        /// </summary>
        private const double DDeck = -1.25;
        private static readonly Vec3 LadderFoot = new Vec3(97.2, DDeck, -5.9).Held();
        private static readonly Vec3 BehindTheLadder = new Vec3(90.5, DDeck, -6.75).Held();

        /// <summary>
        /// B deck's second-class entrance aft, by the head of the stair down to C deck: its railing
        /// along the stair's starboard side runs at z -1.625 from the head aft. Beside it, short of a
        /// body's width aft of the head, a body stands at each of these, and a walk straight at the
        /// head from there runs across that railing; the last is where a bot setting out for G deck's
        /// two-berth third-class room in #491's sample (row 2) stands once the wall beside it has
        /// pushed it clear. Off the stair's foot, on C deck.
        /// </summary>
        private const double BDeck = 2.75;
        private static readonly Vec3[] BesideTheStairHead =
        {
            new Vec3(-90.3, BDeck, -0.6).Held(),
            new Vec3(-90.2, BDeck, -0.2).Held(),
            new Vec3(-90.0, BDeck, 0.3).Held(),
            new Vec3(-90.3, BDeck, 0.2).Held(),
        };

        private static readonly Vec3 OffTheStairFoot = new Vec3(-86.6, 0.0, -2.1).Held();

        /// <summary>
        /// How far round its feet a walk's step is looked at for what stands on her deck: a way round
        /// is walked straight as far as a body Lean of its radius round gets, and between the points
        /// a straight walk is looked at, a step may graze what that body would slide along.
        /// </summary>
        private const double Feet = 0.05;

        private ShipLayout _layout = null!;
        private WalkGraph _graph = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
            _graph = new WalkGraph(_layout, TestData.Surfaces(_layout), TestData.Rules());
        }

        /// <summary>Godot's Vector3.limit_length.</summary>
        private static Vec3 LimitLength(Vec3 vector, double length)
        {
            double had = vector.Length();
            if (had > 0.0 && length < had)
            {
                vector = (vector * (1.0 / had)).Held() * length;
            }

            return vector.Held();
        }

        /// <summary>Godot's Vector3.move_toward.</summary>
        private static Vec3 MoveToward(Vec3 from, Vec3 to, double delta)
        {
            Vec3 way = (to - from).Held();
            double length = way.Length();
            return length <= delta || length < SimMath.Epsilon ? to : (from + (way * (delta / length))).Held();
        }

        /// <summary>A quarter metre from a point toward an aim, over the floor.</summary>
        private static Vec3 Stepped(Vec3 at, Vec3 aim)
        {
            Vec2 flat = new Vec2(aim.X - at.X, aim.Z - at.Z).Held();
            return (at + LimitLength(new Vec3(flat.X, 0.0, flat.Y), 0.25)).Held();
        }

        private static double Flat(Vec3 at, Vec3 to)
        {
            return new Vec2(at.X - to.X, at.Z - to.Z).Held().Length();
        }

        /// <summary>The portal from the zone at a point into the zone at another, or null.</summary>
        private WalkGraph.Portal? Portal(Vec3 from, Vec3 into)
        {
            Surfaces surfaces = _graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            int outOf = _graph.ZoneAt(from, surfaces.Under(from, step));
            int to = _graph.ZoneAt(into, surfaces.Under(into, step));
            foreach (WalkGraph.Portal portal in _graph.Portals())
            {
                if (portal.FromZone == outOf && portal.ToZone == to)
                {
                    return portal;
                }
            }

            return null;
        }

        /// <summary>
        /// Walks a leg from a point by a way the way a bot follows it, at most so many looks, a
        /// quarter metre toward each aim: every point it walks through, each with the surface
        /// under it.
        /// </summary>
        private List<(Vec3 Point, int Surface)> Walk(BotFloorWay way, WalkGraph.Portal leg, Vec3 from, int looks)
        {
            Surfaces surfaces = _graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            Vec3 at = from;
            List<(Vec3 Point, int Surface)> stood = new List<(Vec3 Point, int Surface)>();
            for (int look = 0; look < looks; look++)
            {
                int surface = surfaces.Under(at, step);
                Vec3 to = _graph.Toward(leg, at, surface);
                Vec3 aim = way.Toward(at, surface, leg, to);
                at = Stepped(at, aim);
                stood.Add((at, surfaces.Under(at, step)));
                if (Flat(at, leg.Entry) < 0.5)
                {
                    break;
                }
            }

            return stood;
        }

        /// <summary>
        /// From the foot of the stair it came down, the door aft's point is behind that stair, and a
        /// walk straight at it runs onto the stair on down; its way round leads along the passage's
        /// far side of the stair it came down and up to the door, every step on her G deck's floor.
        /// </summary>
        [Test]
        public void ABotGoesRoundTheStairsInThePassageToItsDoor()
        {
            WalkGraph.Portal? leg = Portal(StairFoot, PastTheDoor);
            Assert.That(leg, Is.Not.Null, "a door from the passage aft");
            Surfaces surfaces = _graph.Surfaces();
            BotFloorWay way = new BotFloorWay(_graph, TestData.Rules(), 1);
            List<(Vec3 Point, int Surface)> stood = Walk(way, leg!, StairFoot, 120);
            Vec3 last = stood[stood.Count - 1].Point;
            Assert.That(Flat(last, leg!.Entry), Is.LessThan(0.5), "at the door");
            double furthestRound = double.PositiveInfinity;
            foreach ((Vec3 point, int surface) in stood)
            {
                Assert.That(surface, Is.Not.EqualTo(Surfaces.None), "on a floor at " + point);
                Assert.That(surfaces.IsRamp(surface), Is.False, "on no stair at " + point);
                furthestRound = Math.Min(furthestRound, point.Z);
            }

            Assert.That(furthestRound, Is.LessThan(-0.625), "round the far side of the stair from F deck");
        }

        /// <summary>
        /// Off the foot of the ladder it came down, a bot's route goes on through a join 8 m wide
        /// behind that ladder, whose point (WalkGraph.Toward) stays a body's width ahead along the
        /// bot's own line: a walk straight at it holds for that body's width, and the ladder's foot
        /// lies just past it. It goes round the ladder by the floor, every step on her D deck's floor,
        /// to the join. On main it looked only as far as the point, walked on up the ladder it had no
        /// way along, turned back off its foot, and paced there for good (#501 rows 20 and 21).
        /// </summary>
        [Test]
        public void ABotGoesRoundTheLadderItCameDownToAWideJoinBehindIt()
        {
            WalkGraph.Portal? leg = Portal(LadderFoot, BehindTheLadder);
            Assert.That(leg, Is.Not.Null, "the join aft");
            Assert.That(leg!.HalfWidth, Is.GreaterThan(2.0), "a wide one");
            Surfaces surfaces = _graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            BotFloorWay way = new BotFloorWay(_graph, TestData.Rules(), 1);
            Vec3 at = LadderFoot;
            bool through = false;
            for (int look = 0; look < 160; look++)
            {
                int surface = surfaces.Under(at, step);
                Vec3 aim = way.Toward(at, surface, leg, _graph.Toward(leg, at, surface));
                at = Stepped(at, aim);
                int under = surfaces.Under(at, step);
                Assert.That(under, Is.Not.EqualTo(Surfaces.None), "on a floor at " + at);
                Assert.That(surfaces.IsRamp(under), Is.False, "on no stair at " + at);
                if (under == Surfaces.None || surfaces.IsRamp(under))
                {
                    break;
                }

                through = new Vec2(at.X - leg.Entry.X, at.Z - leg.Entry.Z).Held().Dot(leg.Along) > 0.0;
                if (through)
                {
                    break;
                }
            }

            Assert.That(through, Is.True, "through the join, at " + at);
        }

        /// <summary>Where a walk straight at the route's point holds, it is the point the bot walks to.</summary>
        [Test]
        public void ABotWalksStraightWhereItCan()
        {
            WalkGraph.Portal? leg = Portal(BeforeTheDoor, PastTheDoor);
            Assert.That(leg, Is.Not.Null, "the same door");
            int surface = _graph.Surfaces().Under(BeforeTheDoor, TestData.Rules().StepHeight);
            Vec3 to = _graph.Toward(leg!, BeforeTheDoor, surface);
            BotFloorWay way = new BotFloorWay(_graph, TestData.Rules(), 1);
            Assert.That(way.Toward(BeforeTheDoor, surface, leg, to), Is.EqualTo(to), "straight at it");
            Assert.That(way.Holds(leg, BeforeTheDoor), Is.False, "with no way round");
        }

        /// <summary>
        /// Walks a way at a point in the zone another stands in, the way a bot walks at its target
        /// there, at most so many looks, a quarter metre toward each aim: every point it walks
        /// through.
        /// </summary>
        private List<Vec3> WalkAt(BotFloorWay way, Vec3 from, Vec3 to, int looks)
        {
            Surfaces surfaces = _graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            Vec3 at = from;
            List<Vec3> stood = new List<Vec3>();
            for (int look = 0; look < looks; look++)
            {
                Vec3 aim = way.Toward(at, surfaces.Under(at, step), null, to);
                at = Stepped(at, aim);
                stood.Add(at);
                if (Flat(at, to) < 0.5)
                {
                    break;
                }
            }

            return stood;
        }

        /// <summary>
        /// On her forecastle, from the head of the ladder up out of her forward well to port, a seat by
        /// the starboard ladder's head stands behind the steam windlass, whose gear case and cylinders
        /// leave no way through and whose after end the forecastle's rail runs close by: the way round
        /// to it goes forward of the windlass and round her foremast's fore side, never a step into
        /// what stands on her deck (#497).
        /// </summary>
        [Test]
        public void ABotGoesRoundTheWindlassToItsTargetOnHerForecastle()
        {
            Surfaces surfaces = _graph.Surfaces();
            BrawlRules rules = TestData.Rules();
            BotFloorWay way = new BotFloorWay(_graph, rules, 1);
            List<Vec3> stood = WalkAt(way, PortLadderHead, StarboardLadderHead, 120);
            Vec3 last = stood[stood.Count - 1];
            Assert.That(Flat(last, StarboardLadderHead), Is.LessThan(0.5), "at it");
            double furthestFore = double.NegativeInfinity;
            foreach (Vec3 point in stood)
            {
                int surface = surfaces.Under(point, rules.StepHeight);
                Assert.That(surface, Is.Not.EqualTo(Surfaces.None), "on a floor at " + point);
                Vec3 feet = new Vec3(point.X, surfaces.HeightAt(surface, point), point.Z).Held();
                List<Surfaces.Contact> held = surfaces.ObstacleContacts(
                    feet, Feet, rules.BodyHeight, rules.StepHeight, Surfaces.None, rules.CrawlHeight);
                Assert.That(held, Is.Empty, "never in her gear at " + point);
                furthestFore = Math.Max(furthestFore, point.X);
            }

            Assert.That(furthestFore, Is.GreaterThan(ForemastForeSide), "round her foremast's fore side");
        }

        /// <summary>
        /// A way round to inside No. 1 hatch's coaming, where no body stands: no square round it
        /// stands, so no search could end there, and none is made — it would settle every square
        /// of her forecastle it could reach to find nothing, as a bot hunting a target against her
        /// rail did on the ferry's bridge, a tick of 20 ms. One that gives the way to the square it
        /// came nearest (shortBy) still looks.
        /// </summary>
        [Test]
        public void NoWayIsSearchedForToWhereNoBodyStands()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = _graph.Surfaces();
            BotFloorWay way = new BotFloorWay(_graph, rules, 1);
            List<int> keep = new List<int> { surfaces.Under(ByNo1Hatch, rules.StepHeight) };
            foreach (bool fine in new[] { false, true })
            {
                Assert.That(way.Find(ByNo1Hatch, InNo1Hatch, keep, fine), Is.Empty, "no way in, fine " + fine);
                Assert.That(way.Settled(), Is.Zero, "no square settled, fine " + fine);
            }

            way.Find(ByNo1Hatch, InNo1Hatch, keep, false, 1.0);
            Assert.That(way.Settled(), Is.GreaterThan(100), "a way to the nearest square looked for");
        }

        /// <summary>
        /// A look from where no body could stand — inside No. 1 hatch's coaming, where a bot's
        /// reckoning, carried on by a walk the coaming stopped, can put it — finds no way round and
        /// walks at the route's point; the next, from where it stands, still finds the way round the
        /// hatch to the step up onto her head. On main the first look's search came to nothing, and a
        /// failed search ended every one along the leg (#497).
        /// </summary>
        [Test]
        public void ALookFromWhereNoBodyStandsLeavesTheLegItsWaysRound()
        {
            WalkGraph.Portal? leg = Portal(ByNo1Hatch, OnHerHead);
            Assert.That(leg, Is.Not.Null, "the step up onto her head");
            double step = TestData.Rules().StepHeight;
            Surfaces surfaces = _graph.Surfaces();
            BotFloorWay way = new BotFloorWay(_graph, TestData.Rules(), 1);
            int inside = surfaces.Under(InNo1Hatch, step);
            Vec3 to = _graph.Toward(leg!, InNo1Hatch, inside);
            Assert.That(way.Toward(InNo1Hatch, inside, leg, to), Is.EqualTo(to), "walks at the route's point");
            int by = surfaces.Under(ByNo1Hatch, step);
            to = _graph.Toward(leg!, ByNo1Hatch, by);
            Assert.That(way.Toward(ByNo1Hatch, by, leg, to), Is.Not.EqualTo(to), "round the hatch");
            Assert.That(way.Holds(leg, ByNo1Hatch), Is.True, "on its way round");
        }

        /// <summary>
        /// Beside the head of B deck's stair aft, a walk straight at the head runs across the railing
        /// along the stair's side: the bot walks at a point of a way round by the floor instead, and
        /// not across a railing. A walk is looked along a step of 0.4 m at a time: before #555 one
        /// step stood on the floor short of the railing, the next on the stair past it, where none of
        /// the floor's railings held a body, and the walk held; the bot walked into the railing and on
        /// into the pocket between its end and the wall's, 0.68 m apart (#550).
        /// </summary>
        [Test]
        public void ABotBesideAStairsHeadNeverWalksAcrossItsRailing()
        {
            Surfaces surfaces = _graph.Surfaces();
            BrawlRules rules = TestData.Rules();
            foreach (Vec3 from in BesideTheStairHead)
            {
                WalkGraph.Portal? leg = Portal(from, OffTheStairFoot);
                Assert.That(leg, Is.Not.Null, "the stair down from " + from);
                BotFloorWay way = new BotFloorWay(_graph, rules, 1);
                int on = surfaces.Under(from, rules.StepHeight);
                Vec3 aim = way.Toward(from, on, leg, leg!.Entry);
                int under = surfaces.Under(aim, rules.StepHeight);
                bool across = surfaces.Railed(from, aim, on, rules) || surfaces.Railed(from, aim, under, rules);
                Assert.That(across, Is.False, "from " + from + ": across a railing to " + aim);
                Assert.That(way.Holds(leg, from), Is.True, "from " + from + ": on a way round");
            }
        }

        /// <summary>
        /// On the steamer's main deck aft, starboard, a bot's route goes on up the bridge's starboard
        /// stair, whose foot lies forward. Along her starboard side forward of the saloon a body is
        /// held between that stair's side and the railings of the stair heads down to the side
        /// passage: its way round is back through the saloon, whose starboard door's lane no 0.25 m
        /// square's middle falls in. From aft, further than Narrow off the stair's foot, no way round
        /// is found all the way, and the bot walks on forward — straight, or along as much of a way
        /// as its search found; nearing the foot it looks again, and walks back aft round by the
        /// saloon. On main the far look's search ended every one along the leg: the bot walked on
        /// into the strip and down the head of the stair to the side passage (#567).
        /// </summary>
        [Test]
        public void ABotLooksAgainForAWayRoundOnceNearItsLegsEnd()
        {
            ShipLayout layout = TestData.Layout("steamer");
            WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), TestData.Rules());
            Surfaces surfaces = graph.Surfaces();
            double step = TestData.Rules().StepHeight;
            Vec3 aft = new Vec3(-0.93, 0.0, 3.77).Held();
            Vec3 forward = new Vec3(3.2, 0.0, 4.1).Held();
            WalkGraph.Portal? leg = null;
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                int fromZone = graph.ZoneAt(aft, surfaces.Under(aft, step));
                if (portal.FromZone == fromZone && portal.Ramp == 3)
                {
                    leg = portal;
                }
            }

            Assert.That(leg, Is.Not.Null, "the bridge's starboard stair");
            Assert.That(Flat(aft, leg!.Entry), Is.GreaterThan(BotFloorWay.Narrow));
            BotFloorWay way = new BotFloorWay(graph, TestData.Rules(), 1);
            int on = surfaces.Under(aft, step);
            Vec3 to = graph.Toward(leg, aft, on);
            Assert.That(way.Toward(aft, on, leg, to).X, Is.GreaterThan(aft.X), "walks on forward from aft");

            // Walked on at its aim, half a metre a look, it turns back aft before the stair's foot.
            Vec3 at = aft;
            Vec3 aim = to;
            for (int look = 0; look < 40; look++)
            {
                on = surfaces.Under(at, step);
                to = graph.Toward(leg, at, on);
                aim = way.Toward(at, on, leg, to);
                if (aim.X < at.X || at.X >= forward.X)
                {
                    break;
                }

                at = MoveToward(at, new Vec3(aim.X, at.Y, aim.Z), 0.5);
            }

            Assert.That(aim.X, Is.LessThan(at.X), "back aft, round by the saloon: at " + at + " for " + aim);
            Assert.That(way.Holds(leg, at), Is.True, "on its way round");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_walk_pieces.gd: a room's floor in the pieces a
    /// body walks between (WalkPieces, #501). On the Titanic, the passage at the foot of E deck's
    /// after stairs is cut by three flights side by side: a route through it from one side to the
    /// other walked a bot into them for good, so each side is a zone of its own, each one a route
    /// reaches. A piece no route from her main deck reaches is put back into its room as it was:
    /// the steamer's aft stores, between the railed wells of her stairs down to the lower aft
    /// stores. The Titanic and her sisters leave none (#531). The fourth test there compares the
    /// native extension's reading with the GDScript's, and there is no extension here.
    /// </summary>
    [Category("Bots")]
    public class WalkPiecesTests
    {
        private const double EDeck = -5.9375;

        /// <summary>
        /// E deck's after passage: off the foot of the stair up to D deck forward of B, and off the
        /// head of the stair down to F deck, beside the stair down from D deck aft of B.
        /// </summary>
        private static readonly Vec3 OffTheStairUp = new Vec3(103.0, EDeck, -2.55).Held();
        private static readonly Vec3 OffTheStairDown = new Vec3(101.9375, EDeck, 3.0).Held();

        /// <summary>The steamer's aft stores: between her wells, and by the foot of a stair down into them.</summary>
        private const double SteamerStores = -3.1;
        private static readonly Vec3 BetweenTheWells = new Vec3(-17.5, SteamerStores, 0.0).Held();
        private static readonly Vec3 ByTheStairFoot = new Vec3(-15.2, SteamerStores, -2.0).Held();

        private readonly BrawlRules _rules = TestData.Rules();

        /// <summary>The graph's zone at a point on its ship.</summary>
        private int Zone(WalkGraph graph, Vec3 at)
        {
            return graph.ZoneAt(at, graph.Surfaces().Under(at, _rules.StepHeight));
        }

        /// <summary>The room of a layout whose floor a point stands on.</summary>
        private int Room(ShipLayout layout, Vec3 at)
        {
            for (int room = 0; room < layout.Rooms.Count; room++)
            {
                ShipRoom data = layout.Rooms[room];
                if (data.Area.HasPoint(new Vec2(at.X, at.Z))
                    && Math.Abs(data.FloorHeight - at.Y) <= _rules.StepHeight)
                {
                    return room;
                }
            }

            return WalkGraph.None;
        }

        /// <summary>Whether a route from a graph's main deck reaches a zone, her held dry and level.</summary>
        private bool Reached(WalkGraph graph, ShipLayout layout, int zone)
        {
            ShipPose level = HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>());
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                if (SimMath.IsZeroApprox(layout.Platforms[index].Height))
                {
                    Vec2 middle = layout.Platforms[index].Area.GetCenter();
                    Vec3 start = new Vec3(middle.X, 0.0, middle.Y);
                    int surface = graph.Surfaces().Under(start, _rules.StepHeight);
                    return graph.Route(start, surface, zone, level).Count != 0;
                }
            }

            return false;
        }

        [Test]
        public void APassageThreeFlightsCutIsTwoZonesARouteReaches()
        {
            ShipLayout layout = TestData.Layout("titanic");
            WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), _rules);
            int up = Zone(graph, OffTheStairUp);
            int down = Zone(graph, OffTheStairDown);
            Assert.That(up, Is.Not.EqualTo(down), "a zone either side of the flights");
            int room = Room(layout, OffTheStairUp);
            Assert.That(layout.Rooms[room].Name, Is.EqualTo("passage, E deck aft"));
            Assert.That(graph.RoomOf(up), Is.EqualTo(room), "both of the passage");
            Assert.That(graph.RoomOf(down), Is.EqualTo(room));
            Assert.That(Reached(graph, layout, up), Is.True, "a route to the one");
            Assert.That(Reached(graph, layout, down), Is.True, "and to the other");
        }

        /// <summary>Read on its own, the room splits; in the graph, the piece no route reaches is its room's.</summary>
        private void AssertHeldWhole(ShipLayout layout, Vec3 one, Vec3 other)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            int room = Room(layout, one);
            Assert.That(Room(layout, other), Is.EqualTo(room), "one room");
            WalkPieces pieces = new WalkPieces(layout, surfaces, _rules);
            Assert.That(
                pieces.Zone(room, new Vec2(one.X, one.Z)),
                Is.Not.EqualTo(pieces.Zone(room, new Vec2(other.X, other.Z))),
                "read in pieces");
            WalkGraph graph = new WalkGraph(layout, surfaces, _rules);
            Assert.That(Zone(graph, one), Is.EqualTo(Zone(graph, other)), layout.Rooms[room].Name + " held whole");
            Assert.That(Reached(graph, layout, Zone(graph, one)), Is.True, "a route to it");
        }

        /// <summary>
        /// Every piece of a room on the Titanic and on her sisters is one a route from her main deck
        /// reaches: her layout leaves no pocket to put back into its room (#531).
        /// </summary>
        [Test]
        public void NoPieceOfTheTitanicOrHerSistersIsPutBack()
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
                int pieces = 0;
                for (int zone = 0; zone < graph.ZoneCount(); zone++)
                {
                    int room = graph.RoomOf(zone);
                    if (room == WalkGraph.None || zone == room)
                    {
                        continue;
                    }

                    pieces += 1;
                    Assert.That(
                        Reached(graph, layout, zone),
                        Is.True,
                        name + ": a piece of " + layout.Rooms[room].Name + " at " + TestData.Text(layout.Rooms[room].Area));
                }

                Assert.That(pieces, Is.GreaterThan(0), name + " read in pieces");
            }
        }

        /// <summary>
        /// On the reference's steamer, whose aft stores two railed hatches side by side cut in
        /// pieces; the reworked one has a single hatch there (the Rust game's ADR 0117).
        /// </summary>
        [Test]
        [Reference]
        public void ARoomCutBetweenRailedWellsIsHeldWhole()
        {
            AssertHeldWhole(TestData.Layout("steamer"), BetweenTheWells, ByTheStairFoot);
        }
    }
}

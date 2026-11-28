using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_titanic_open_decks.gd: below the Titanic's main
    /// deck every floor a body walks is a room's (#549). Floor no room holds is an open deck to
    /// the walk graph, one zone for all of it at its height, and her decks under her main deck
    /// are rooms from wall to wall: what the plates' wells left beside their flights, before a
    /// flight's head, past its foot or past a door was such a floor, a zone of strips thinner
    /// than a body that the graph routed bots into, through doorways as narrow as 6 cm, and that
    /// a bot standing on one read itself in, with no way out. So below her main deck no way of
    /// the graph's leads onto floor no room holds, and no stair's end or doorway opens onto any:
    /// on her and on her sisters. And on any deck no doorway opens onto nothing (#565): past it
    /// there is a floor, or under it a deck or a stair of hers to drop onto — a well's, a hold's
    /// — never the void past her floors' ends, as bulkhead A stood open onto forward of the
    /// firemen's quarters on G deck and of No. 1 hold on the orlops. Nor does one open over a
    /// drop of more than a step onto a deck with nothing across it (#570): past it there is a
    /// floor or a stair a body walks down, or a railing or a wall stands across it — as none
    /// stood across the orlop's landing at the head of the CO2 evaporator room's ladder, its
    /// forward side 4.5 m over the reciprocating engine room's floor.
    /// </summary>
    [Category("Brains")]
    public class TitanicOpenDecksTests
    {
        private static readonly string[] Ships = { "titanic", "titanic_britannic", "titanic_olympic_1913" };

        /// <summary>How far past a stair's end or a doorway's gap the floor stepped onto is read.</summary>
        private const double Past = 0.02;

        /// <summary>The points read across each, as shares of its width.</summary>
        private static readonly double[] Across = { 0.1, 0.3, 0.5, 0.7, 0.9 };

        /// <summary>The flat deck's lower deck (test data): under the gap in her railing to starboard.</summary>
        private const double Lower = -2.5;

        private readonly BrawlRules _rules = TestData.Rules();

        /// <summary>Each ship's layout and walk graph, built once for both rules.</summary>
        private readonly Dictionary<string, ShipLayout> _layouts = new Dictionary<string, ShipLayout>();
        private readonly Dictionary<string, WalkGraph> _graphs = new Dictionary<string, WalkGraph>();

        [OneTimeSetUp]
        public void BeforeAll()
        {
            foreach (string name in Ships)
            {
                ShipLayout layout = name == "titanic" ? TestData.Layout(name) : TestData.FixtureLayout(name);
                _layouts[name] = layout;
                _graphs[name] = new WalkGraph(layout, TestData.Surfaces(layout), _rules);
            }
        }

        [OneTimeTearDown]
        public void AfterAll()
        {
            _layouts.Clear();
            _graphs.Clear();
        }

        [Test]
        public void BelowHerMainDeckEveryWayIsRoomToRoom()
        {
            foreach (string name in Ships)
            {
                Assert.That(WaysOntoOpenDecks(_layouts[name], _graphs[name]), Is.Empty, name);
            }
        }

        [Test]
        public void BelowHerMainDeckNoStairOrDoorwayOpensOntoFloorNoRoomHolds()
        {
            foreach (string name in Ships)
            {
                Assert.That(OpenedOntoOpenDecks(_layouts[name], _graphs[name]), Is.Empty, name);
            }
        }

        [Test]
        public void OnAnyDeckNoDoorwayOpensOntoNothing()
        {
            foreach (string name in Ships)
            {
                Assert.That(OpenedOntoNothing(_layouts[name], _graphs[name].Surfaces()), Is.Empty, name);
            }
        }

        [Test]
        public void OnAnyDeckNoDoorwayOpensOverAnUnrailedDrop()
        {
            foreach (string name in Ships)
            {
                Assert.That(OpenedOverDrops(_layouts[name], _graphs[name].Surfaces()), Is.Empty, name);
            }
        }

        private static ShipRoom Room(string name, Rect2 area, double floorHeight)
        {
            ShipRoom room = new ShipRoom();
            room.Name = name;
            room.Area = area;
            room.FloorHeight = floorHeight;
            return room;
        }

        /// <summary>
        /// A room on the flat deck to its starboard edge, the railing there taken away, and a deck
        /// 2.5 m under it there (test data): its doorway along that edge opens over a drop. Railed
        /// across, it does not; nor with a flight down from under it instead, which a body walks.
        /// </summary>
        [Test]
        public void ADoorwayOverAnUnrailedDropIsFound()
        {
            ShipLayout Built(bool railed, bool flight)
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                ShipPlatform deck = layout.Platforms[0];
                layout.Rooms = new List<ShipRoom> { Room("cabin", new Rect2(0.0, deck.Area.End.Y - 3.0, 3.0, 3.0), deck.Height) };
                ShipRailing railing = new ShipRailing();
                railing.From = new Vec2(0.0, deck.Area.End.Y);
                railing.To = new Vec2(3.0, deck.Area.End.Y);
                List<ShipRailing> railings = new List<ShipRailing>();
                if (railed)
                {
                    railings.Add(railing);
                }

                layout.Railings = railings;
                ShipPlatform lower = new ShipPlatform();
                lower.Area = new Rect2(0.0, deck.Area.End.Y + (flight ? 2.0 : 0.0), 3.0, 2.0);
                lower.Height = Lower;
                layout.Platforms = new List<ShipPlatform> { deck, lower };
                if (flight)
                {
                    ShipRamp ramp = new ShipRamp();
                    ramp.Area = new Rect2(0.0, deck.Area.End.Y, 3.0, 2.0);
                    ramp.Axis = ShipRamp.RampAxis.Z;
                    ramp.StartHeight = -1.0;
                    ramp.EndHeight = Lower;
                    layout.Ramps = new List<ShipRamp> { ramp };
                }

                return layout;
            }

            ShipLayout open = Built(false, false);
            List<string> found = OpenedOverDrops(open, TestData.Surfaces(open));
            Assert.That(found.Count, Is.EqualTo(1), "the doorway along her edge: " + string.Join(", ", found));
            if (found.Count == 1)
            {
                Assert.That(found[0], Does.Contain("cabin's doorway"));
            }

            foreach ((bool railed, bool flight) in new[] { (true, false), (false, true) })
            {
                ShipLayout layout = Built(railed, flight);
                Assert.That(OpenedOverDrops(layout, TestData.Surfaces(layout)), Is.Empty, railed + ", " + flight);
            }
        }

        /// <summary>
        /// A room on the flat deck to its starboard edge, the railing there taken away (test data):
        /// its doorway along that edge opens onto nothing. With a deck under it there, onto that.
        /// </summary>
        [Test]
        public void ADoorwayOntoNothingIsFound()
        {
            ShipLayout Built(bool under)
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                layout.Railings = new List<ShipRailing>();
                ShipPlatform deck = layout.Platforms[0];
                layout.Rooms = new List<ShipRoom> { Room("cabin", new Rect2(0.0, deck.Area.End.Y - 3.0, 3.0, 3.0), deck.Height) };
                if (under)
                {
                    ShipPlatform lower = new ShipPlatform();
                    lower.Area = new Rect2(0.0, deck.Area.End.Y, 3.0, 2.0);
                    lower.Height = Lower;
                    layout.Platforms = new List<ShipPlatform> { deck, lower };
                }

                return layout;
            }

            ShipLayout open = Built(false);
            List<string> found = OpenedOntoNothing(open, TestData.Surfaces(open));
            Assert.That(found.Count, Is.EqualTo(1), "the doorway along her edge: " + string.Join(", ", found));
            if (found.Count == 1)
            {
                Assert.That(found[0], Does.Contain("cabin's doorway"));
            }

            ShipLayout over = Built(true);
            Assert.That(OpenedOntoNothing(over, TestData.Surfaces(over)), Is.Empty, "a deck under");
        }

        /// <summary>
        /// The flat deck and a deck 2.5 m under it to starboard from z 7, a flight down to it through
        /// the gap in her railing, its foot at z 7, and a room on the lower deck from roomFrom on,
        /// test data. From the foot, the deck is the room's. From a quarter past it, the strip
        /// before it is no room's: the flight's foot and the room's doorway open onto it, though the
        /// graph's ways step over it, the flight's into the room a body's width on. From a metre
        /// past it, both of the graph's ways lead onto it too.
        /// </summary>
        [Test]
        public void TheRulesBite()
        {
            ShipLayout Built(double roomFrom)
            {
                ShipLayout layout = TestData.Layout("flat_deck");
                ShipPlatform lower = new ShipPlatform();
                lower.Area = new Rect2(2.0, 7.0, 2.0, 3.0);
                lower.Height = Lower;
                layout.Platforms = new List<ShipPlatform> { layout.Platforms[0], lower };
                ShipRamp ramp = new ShipRamp();
                ramp.Area = new Rect2(2.0, 4.0, 2.0, 3.0);
                ramp.Axis = ShipRamp.RampAxis.Z;
                ramp.StartHeight = 0.0;
                ramp.EndHeight = Lower;
                layout.Ramps = new List<ShipRamp> { ramp };
                layout.Rooms = new List<ShipRoom> { Room("store", new Rect2(2.0, roomFrom, 2.0, 10.0 - roomFrom), Lower) };
                return layout;
            }

            Dictionary<double, (List<string> Ways, List<string> Opened)> found =
                new Dictionary<double, (List<string> Ways, List<string> Opened)>();
            foreach (double roomFrom in new[] { 7.0, 7.25, 8.0 })
            {
                ShipLayout layout = Built(roomFrom);
                WalkGraph graph = new WalkGraph(layout, TestData.Surfaces(layout), _rules);
                found[roomFrom] = (WaysOntoOpenDecks(layout, graph), OpenedOntoOpenDecks(layout, graph));
            }

            Assert.That(found[7.0].Ways, Is.Empty, "the room from the foot");
            Assert.That(found[7.0].Opened, Is.Empty, "the room from the foot");
            Assert.That(found[7.25].Ways, Is.Empty, "the graph's ways a quarter short");
            foreach (double roomFrom in new[] { 7.25, 8.0 })
            {
                List<string> opened = found[roomFrom].Opened;
                Assert.That(
                    opened.Count, Is.EqualTo(2), roomFrom + ": the foot and the doorway: " + string.Join(", ", opened));
                if (opened.Count == 2)
                {
                    Assert.That(opened[0], Does.Contain("ramp 0's foot"));
                    Assert.That(opened[1], Does.Contain("store's doorway"));
                }
            }

            List<string> ways = found[8.0].Ways;
            Assert.That(ways.Count, Is.EqualTo(2), "the flight and the doorway a metre short: " + string.Join(", ", ways));
            if (ways.Count == 2)
            {
                Assert.That(ways[0], Does.Contain("ramp 0 onto the open deck"));
                Assert.That(ways[1], Does.Contain("a doorway onto the open deck"));
            }
        }

        private static string Fixed(double value, int places)
        {
            return value.ToString("F" + places, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Every way of a graph's onto an open deck under a layout's main deck: each
        /// portal into a zone no room is, whose platforms stand below her main deck.
        /// </summary>
        private static List<string> WaysOntoOpenDecks(ShipLayout layout, WalkGraph graph)
        {
            Dictionary<int, double> heightOf = new Dictionary<int, double>();
            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                heightOf[graph.DeckOf(platform)] = layout.Platforms[platform].Height;
            }

            List<string> found = new List<string>();
            foreach (WalkGraph.Portal portal in graph.Portals())
            {
                int zone = portal.ToZone;
                double height = heightOf.TryGetValue(zone, out double had) ? had : 0.0;
                if (graph.RoomOf(zone) != WalkGraph.None || height >= 0.0)
                {
                    continue;
                }

                string way = portal.Ramp == WalkGraph.None ? "a doorway" : "ramp " + portal.Ramp;
                found.Add(
                    way + " onto the open deck at " + Fixed(heightOf[zone], 4) + ", at " + portal.Exit + ", "
                    + Fixed(portal.HalfWidth * 2.0, 3) + " m wide");
            }

            return found;
        }

        /// <summary>
        /// Every stair's end and every room's doorway below a layout's main deck that opens
        /// onto floor no room holds: where, a hair past it across its width, a body stands clear of
        /// every blocker on a floor the graph puts in no room.
        /// </summary>
        private List<string> OpenedOntoOpenDecks(ShipLayout layout, WalkGraph graph)
        {
            Surfaces surfaces = graph.Surfaces();
            List<string> found = new List<string>();
            for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
            {
                ShipRamp data = layout.Ramps[ramp];
                for (int end = 0; end < 2; end++)
                {
                    double height = end == 0 ? data.StartHeight : data.EndHeight;
                    if (height >= 0.0)
                    {
                        continue;
                    }

                    Vec2[] edge = data.EndEdge(end);
                    Vec2[] other = data.EndEdge(1 - end);
                    Vec2 way = ((edge[0] + edge[1]).Held() - (other[0] + other[1]).Held()).Held().Normalized().Held();
                    Vec3 at = OpenDeckPast(surfaces, graph, edge[0], edge[1], way, height);
                    if (at != Vec3.Inf)
                    {
                        bool low = height < (end == 0 ? data.EndHeight : data.StartHeight);
                        found.Add(
                            "ramp " + ramp + "'s " + (low ? "foot" : "head") + " opens onto floor no room holds at " + at);
                    }
                }
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                if (room.FloorHeight >= 0.0)
                {
                    continue;
                }

                foreach (ShipRoom.Door door in room.Doors(surfaces, _rules.CrawlHeight, _rules.StepHeight))
                {
                    Vec3 at = OpenDeckPast(surfaces, graph, door.From, door.To, door.Outward, room.FloorHeight);
                    if (at != Vec3.Inf)
                    {
                        found.Add(
                            "the " + room.Name + "'s doorway at " + door.Middle() + " opens onto floor no room holds at "
                            + at);
                    }
                }
            }

            return found;
        }

        /// <summary>A hair past a gap's point at a share of its width, the way out, as the Godot game's 32-bit vector has it.</summary>
        private static Vec2 PastGap(Vec2 from, Vec2 to, double share, Vec2 way, double far)
        {
            return (from.Held().Lerp(to.Held(), share).Held() + (way.Held() * far).Held()).Held();
        }

        /// <summary>
        /// Every room's doorway on a layout, on any deck, that opens onto nothing: a hair past
        /// its gap, across its width, there is no floor within a step of the room's, and none of
        /// the layout's decks or stairs stands under it to drop onto.
        /// </summary>
        private List<string> OpenedOntoNothing(ShipLayout layout, Surfaces surfaces)
        {
            List<string> found = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                foreach (ShipRoom.Door door in room.Doors(surfaces, _rules.CrawlHeight, _rules.StepHeight))
                {
                    foreach (double share in Across)
                    {
                        Vec2 point = PastGap(door.From, door.To, share, door.Outward, Past);
                        Vec3 probe = new Vec3(point.X, room.FloorHeight, point.Y).Held();
                        if (surfaces.Under(probe, _rules.StepHeight) != Surfaces.None)
                        {
                            continue;
                        }

                        if (StandsUnder(layout, point, room.FloorHeight))
                        {
                            continue;
                        }

                        found.Add(
                            "the " + room.Name + "'s doorway at " + door.Middle() + ", "
                            + Fixed(door.From.DistanceTo(door.To), 2) + " m wide, opens onto nothing at " + probe);
                        break;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Every room's doorway on a layout, on any deck, that opens over a drop of more than a
        /// step onto a deck with nothing across it: a hair past its gap, at some share of its width,
        /// no floor within a step of the room's, the highest of the layout's floors under it there
        /// a deck's (DeckUnder), and a body snug in the gap there, on the room's floor, touching no
        /// railing or blocker.
        /// </summary>
        private List<string> OpenedOverDrops(ShipLayout layout, Surfaces surfaces)
        {
            double snug = _rules.BodyRadius * BotFloorWay.Snug;
            double step = _rules.StepHeight;
            List<string> found = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                foreach (ShipRoom.Door door in room.Doors(surfaces, _rules.CrawlHeight, step))
                {
                    foreach (double share in Across)
                    {
                        Vec2 gap = door.From.Held().Lerp(door.To.Held(), share).Held();
                        Vec2 point = (gap + (door.Outward.Held() * Past).Held()).Held();
                        Vec3 probe = new Vec3(point.X, room.FloorHeight, point.Y).Held();
                        if (surfaces.Under(probe, step) != Surfaces.None)
                        {
                            continue;
                        }

                        double deck = DeckUnder(layout, point, room.FloorHeight);
                        if (double.IsNaN(deck) || room.FloorHeight - deck <= step)
                        {
                            continue;
                        }

                        Vec2 inside = (gap - (door.Outward.Held() * Past).Held()).Held();
                        Vec3 feet = new Vec3(inside.X, room.FloorHeight, inside.Y).Held();
                        int on = surfaces.Under(feet, step);
                        List<Surfaces.Contact> blocked = surfaces.ObstacleContacts(
                            feet, snug, _rules.BodyHeight, step, Surfaces.None, _rules.CrawlHeight);
                        List<Surfaces.Contact> railed = surfaces.RailContacts(feet, snug, on, step, _rules.RailingHeight);
                        if (!(blocked.Count == 0 && railed.Count == 0))
                        {
                            continue;
                        }

                        found.Add(
                            "the " + room.Name + "'s doorway at " + door.Middle() + ", "
                            + Fixed(door.From.DistanceTo(door.To), 2) + " m wide, opens over a "
                            + Fixed(room.FloorHeight - deck, 2) + " m drop at " + probe);
                        break;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// The height of the highest of a layout's decks under a point at or below
        /// a height: NaN where nothing stands under it there, or where a stair of hers stands
        /// over every deck there — a well's flight beside a doorway, a hold's under it — which a body
        /// walks down.
        /// </summary>
        private static double DeckUnder(ShipLayout layout, Vec2 point, double height)
        {
            double deck = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= height && platform.Area.HasPoint(point))
                {
                    deck = Math.Max(deck, platform.Height);
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (ramp.Contains(point.X, point.Y))
                {
                    double at = ramp.HeightAt(point.X, point.Y);
                    if (at <= height && at >= deck)
                    {
                        return double.NaN;
                    }
                }
            }

            return deck > double.NegativeInfinity ? deck : double.NaN;
        }

        /// <summary>Whether a deck or a stair of a layout stands under a point at or below a height.</summary>
        private static bool StandsUnder(ShipLayout layout, Vec2 point, double height)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= height && platform.Area.HasPoint(point))
                {
                    return true;
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (ramp.Base() <= height && ramp.Contains(point.X, point.Y))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The first point a hair past the line from…to at a height, the way out,
        /// where a body stands — snug, clear of every blocker and railing, as a bot's
        /// walks are read (BotFloorWay.Snug) — on a floor of the graph's in no room; Vec3.Inf
        /// where there is none: no floor, a stair, no room for a body, or a room's floor.
        /// </summary>
        private Vec3 OpenDeckPast(Surfaces surfaces, WalkGraph graph, Vec2 from, Vec2 to, Vec2 way, double height)
        {
            double snug = _rules.BodyRadius * BotFloorWay.Snug;
            foreach (double share in Across)
            {
                Vec2 point = PastGap(from, to, share, way, Past);
                Vec3 probe = new Vec3(point.X, height, point.Y).Held();
                int surface = surfaces.Under(probe, _rules.StepHeight);
                if (surface == Surfaces.None || surfaces.IsRamp(surface))
                {
                    continue;
                }

                Vec3 feet = new Vec3(point.X, surfaces.HeightAt(surface, probe), point.Y).Held();
                if (graph.RoomOf(graph.ZoneAt(feet, surface)) != WalkGraph.None)
                {
                    continue;
                }

                List<Surfaces.Contact> blocked = surfaces.ObstacleContacts(
                    feet, snug, _rules.BodyHeight, _rules.StepHeight, Surfaces.None, _rules.CrawlHeight);
                List<Surfaces.Contact> railed = surfaces.RailContacts(
                    feet, snug, surface, _rules.StepHeight, _rules.RailingHeight);
                if (blocked.Count == 0 && railed.Count == 0)
                {
                    return feet;
                }
            }

            return Vec3.Inf;
        }
    }
}

using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>What the walk graph's space tests share: a room by its name, and a body walked by the graph alone.</summary>
    internal static class GraphWalks
    {
        public static int Room(ShipLayout layout, string roomName)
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

        public static ShipPose Dry(ShipLayout layout)
        {
            return HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>());
        }

        /// <summary>
        /// Seat 0 of a sim walks a graph's steer points toward a goal for up to so many
        /// seconds, or until it stands in that zone off any ramp; returns the zones it passed
        /// through, in order, and whether it crawled on the way.
        /// </summary>
        public static List<int> Walk(MatchSim sim, WalkGraph graph, int goal, double seconds, out bool crawled)
        {
            ShipPose calm = sim.Pose();
            BrawlRules rules = TestData.Rules();
            List<int> passed = new List<int>();
            crawled = false;
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                PlayerState walker = sim.State.Seats[0];
                int zone = graph.ZoneAt(walker.Pos, walker.Surface);
                if (zone != WalkGraph.None && (passed.Count == 0 || passed[passed.Count - 1] != zone))
                {
                    passed.Add(zone);
                }

                crawled = crawled || rules.HeightAt(sim.Surfaces, walker.Pos) < rules.BodyHeight;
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
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_walk_graph_spaces.gd: the steamer's old voids made
    /// places (#148): from every space fitted into them the bots' walk graph finds a way up to
    /// her main deck, and a body crawls up out of her double bottom through a manhole and walks
    /// on up on deck; once a space's floor is under, no route goes down into it; her deck area,
    /// by which the bots read how much of her is under, is her decks'; and a body walks down
    /// every stair into them, ducking under the deck its hatch is cut in, and back up every one
    /// onto the deck at its head.
    /// </summary>
    [Category("Bots")]
    public class WalkGraphSpacesTests
    {
        /// <summary>Each space by name, and a point on its floor clear of its stairs and hatches.</summary>
        private static readonly (string Name, Vec3 At)[] Spaces =
        {
            ("port double bottom", new Vec3(3.0, -5.3125, -1.5)),
            ("starboard double bottom", new Vec3(3.0, -5.3125, 1.5)),
            ("lower hold", new Vec3(9.0, -5.3125, 0.0)),
            ("shaft tunnel", new Vec3(-8.0, -5.3125, -1.5)),
            ("stores", new Vec3(-8.0, -5.3125, 1.5)),
            ("port side passage", new Vec3(5.4, -1.0, -4.35).Held()),
            ("starboard side passage", new Vec3(5.4, -1.0, 4.35).Held()),
            ("steering gear", new Vec3(-19.0, -1.0, 0.0)),
            ("aft stores", new Vec3(-13.5, -3.1, -2.0).Held()),
            ("lower aft stores", new Vec3(-13.5, -5.2, 0.0).Held()),
            ("bosun's store", new Vec3(19.3, -1.5, 0.0).Held()),
            ("chain locker", new Vec3(15.5, -4.5, 0.0)),
        };

        private static WalkGraph Graph(ShipLayout layout, Surfaces surfaces)
        {
            return new WalkGraph(layout, surfaces, TestData.Rules());
        }

        [Test]
        public void EveryOldVoidHasAWayUpToTheMainDeck()
        {
            // Level and dry inside her, as the physics has her before the hit.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int mainDeck = graph.DeckOf(TestData.PlatformNamed(layout, "main deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            foreach ((string space, Vec3 start) in Spaces)
            {
                int on = surfaces.Under(start, step);
                Assert.That(GraphWalks.Room(layout, space), Is.Not.EqualTo(WalkGraph.None), space + " is one of her rooms");
                Assert.That(
                    graph.ZoneAt(start, on), Is.EqualTo(GraphWalks.Room(layout, space)), "it starts in the " + space);
                List<WalkGraph.Portal> route = graph.Route(start, on, mainDeck, dry);
                Assert.That(route, Is.Not.Empty, "a way up out of the " + space);
                if (route.Count != 0)
                {
                    Assert.That(
                        route[route.Count - 1].ToZone, Is.EqualTo(mainDeck), "from the " + space + " to the main deck");
                }
            }
        }

        [Test]
        public void ABodyCrawlsOutOfTheDoubleBottomAndNoneGoesIntoItFlooded()
        {
            // Out from under her tank top on hands and knees, up through a manhole, and on up
            // through her stokehold to her main deck.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int doubleBottom = GraphWalks.Room(layout, "port double bottom");
            int mainDeck = graph.DeckOf(TestData.PlatformNamed(layout, "main deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            Vec3 start = Spaces[0].At;
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 3.0));
            HeldPose.Hold(sim, dry);
            List<int> passed = GraphWalks.Walk(sim, graph, mainDeck, 40.0, out bool crawled);
            Assert.That(passed[0], Is.EqualTo(doubleBottom));
            Assert.That(crawled, Is.True, "it crawled under her tank top");
            Assert.That(passed[passed.Count - 1], Is.EqualTo(mainDeck), "crawled out of it and walked up on deck");

            Vec3 stokehold = new Vec3(-1.5, -4.4, 0.0).Held();
            int on = surfaces.Under(stokehold, step);
            Assert.That(graph.Route(stokehold, on, doubleBottom, dry), Is.Not.Empty, "down into it, dry");
            ShipPose flooded = HeldPose.Flooded(
                layout, -layout.Freeboard, new Dictionary<string, double[]> { { "engine_bilge_p", new[] { -4.9 } } });
            Assert.That(graph.Flooded(doubleBottom, flooded), Is.True, "its floor under");
            Assert.That(graph.Route(stokehold, on, doubleBottom, flooded), Is.Empty, "never flooded");
        }

        [Test]
        public void HerDeckAreaIsHerDecksNotTheFloorsFittedInHerVoids()
        {
            // How much of her is under (BotFooting.FloodedShare) reads as it did before: a floor
            // fitted in her old voids, under her waterline, is no part of her deck area.
            ShipLayout layout = TestData.Layout("steamer");
            WalkGraph graph = Graph(layout, TestData.Surfaces(layout));
            int fitted = 0;
            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                ShipPlatform deck = layout.Platforms[platform];
                if (deck.Fitted)
                {
                    fitted += 1;
                    Assert.That(graph.PlatformArea(platform), Is.EqualTo(0.0), deck.Name + ": no deck area");
                }
                else
                {
                    Assert.That(graph.PlatformArea(platform), Is.EqualTo(deck.Area.GetArea()), deck.Name);
                }
            }

            Assert.That(fitted, Is.GreaterThan(0), "she has floors fitted in her old voids");
        }

        /// <summary>
        /// Seat 0 of the calm, dry steamer, set down on the deck 0.6 m short of a point and walked
        /// straight on through to another and so far past it, for up to four seconds: whether it
        /// came to stand there off the stair at that point's height, and whether it crawled.
        /// </summary>
        private static bool WalkStair(ShipLayout layout, Vec3 from, Vec3 to, double beyond, out bool crawled)
        {
            BrawlRules rules = TestData.Rules();
            Vec2 heading = new Vec2(to.X - from.X, to.Z - from.Z).Held().Normalized().Held();
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, (from - (new Vec3(heading.X, 0.0, heading.Y) * 0.6).Held()).Held());
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 3.0));
            HeldPose.Hold(sim, GraphWalks.Dry(layout));
            PlayerState walker = sim.State.Seats[0];
            crawled = false;
            for (int tick = 0; tick < Ticks.FromSeconds(4.0); tick++)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, heading)));
                crawled = crawled || rules.HeightAt(sim.Surfaces, walker.Pos) < rules.BodyHeight;
                bool off = walker.Surface != Surfaces.None && !sim.Surfaces.IsRamp(walker.Surface);
                double past = new Vec2(walker.Pos.X - to.X, walker.Pos.Z - to.Z).Held().Dot(heading);
                if (off && SimMath.IsEqualApprox(walker.Pos.Y, to.Y) && past >= beyond)
                {
                    return true;
                }
            }

            return false;
        }

        [Test]
        public void ABodyWalksDownEveryStairIntoHerOldVoidsAndBackUp()
        {
            // Past a hatch's far edge the deck it is cut in is too low to stand under: going
            // down, a body ducks under that edge as its stair goes on down under it, crawling on
            // into a crawl space; coming up, it steps off a ladder's 45° pitch onto the deck at
            // its head, or onto a bulkhead's top flush with that deck.
            ShipLayout layout = TestData.Layout("steamer");
            double step = TestData.Rules().StepHeight;
            int stairs = 0;
            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                ShipRamp ramp = layout.Ramps[index];
                if (!ramp.Fitted)
                {
                    continue;
                }

                stairs += 1;
                Vec3 head = ramp.EndPoint(ramp.StartHeight > ramp.EndHeight ? 0 : 1);
                Vec3 foot = ramp.EndPoint(ramp.StartHeight > ramp.EndHeight ? 1 : 0);
                bool crawlSpace = false;
                foreach (ShipRoom room in layout.Rooms)
                {
                    crawlSpace = crawlSpace || (room.CrawlSpace && room.Holds(foot, step));
                }

                // Into a crawl space, on in under the deck past its hatch.
                bool down = WalkStair(layout, head, foot, crawlSpace ? 0.3 : 0.0, out bool crawled);
                Assert.That(down, Is.True, "down stair " + index + " from " + head.Y + " to " + foot.Y);
                Assert.That(crawled, Is.EqualTo(crawlSpace), "stair " + index + ": crawled only into a crawl space");
                Assert.That(WalkStair(layout, foot, head, 0.0, out bool _), Is.True, "up stair " + index + " onto " + head.Y);
            }

            Assert.That(stairs, Is.EqualTo(21), "every stair into her old voids, as the Rust game's ADR 0117 reworked her");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_walk_graph_trawler_spaces.gd: the trawler's old
    /// voids made places (#148): from every space fitted into them the bots' walk graph finds a
    /// way up to her working deck, and a body crawls up out of her fish hold's double bottom
    /// through a manhole and walks on up on deck; once a space's floor is under, no route goes
    /// down into it.
    /// </summary>
    [Category("Bots")]
    public class WalkGraphTrawlerSpacesTests
    {
        /// <summary>Each space by name, and a point on its floor clear of its stairs and hatches.</summary>
        private static readonly (string Name, Vec3 At)[] Spaces =
        {
            ("engine room double bottom", new Vec3(-9.0, -3.5, 0.0)),
            ("fish hold double bottom", new Vec3(2.0, -3.5, 0.0)),
            ("steering gear", new Vec3(-12.0, -2.2, -1.0).Held()),
            ("fore stores", new Vec3(8.5, -2.2, 1.0).Held()),
            ("port side passage", new Vec3(1.0, -1.875, -2.8).Held()),
            ("starboard side passage", new Vec3(1.0, -1.875, 2.8).Held()),
        };

        private static Vec3 Space(string name)
        {
            foreach ((string space, Vec3 at) in Spaces)
            {
                if (space == name)
                {
                    return at;
                }
            }

            throw new ArgumentException(name);
        }

        private static ShipLayout Trawler()
        {
            return TestData.Fleet().Layout("trawler")!;
        }

        private static WalkGraph Graph(ShipLayout layout, Surfaces surfaces)
        {
            return new WalkGraph(layout, surfaces, TestData.Rules());
        }

        [Test]
        public void EveryOldVoidHasAWayUpToTheWorkingDeck()
        {
            // Level and dry inside her, as the physics has her before the hit.
            ShipLayout layout = Trawler();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int deck = graph.DeckOf(TestData.PlatformNamed(layout, "working deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            foreach ((string space, Vec3 start) in Spaces)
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
                        route[route.Count - 1].ToZone, Is.EqualTo(deck), "from the " + space + " to the working deck");
                }
            }
        }

        [Test]
        public void ABodyCrawlsOutOfTheDoubleBottomAndNoneGoesIntoItFlooded()
        {
            // Out from under the fish hold's floor on hands and knees, up through a manhole, and
            // on up through her engine room and galley to her working deck.
            ShipLayout layout = Trawler();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            double step = TestData.Rules().StepHeight;
            int doubleBottom = GraphWalks.Room(layout, "fish hold double bottom");
            int deck = graph.DeckOf(TestData.PlatformNamed(layout, "working deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            Vec3 start = Space("fish hold double bottom");
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, start);
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 2.0));
            HeldPose.Hold(sim, dry);
            List<int> passed = GraphWalks.Walk(sim, graph, deck, 60.0, out bool crawled);
            Assert.That(passed[0], Is.EqualTo(doubleBottom));
            Assert.That(crawled, Is.True, "it crawled under the fish hold's floor");
            Assert.That(passed[passed.Count - 1], Is.EqualTo(deck), "crawled out of it and walked up on deck");

            Vec3 hold = new Vec3(2.0, -2.2, -1.5).Held();
            int on = surfaces.Under(hold, step);
            Assert.That(graph.Route(hold, on, doubleBottom, dry), Is.Not.Empty, "down into it, dry");
            ShipPose flooded = HeldPose.Flooded(
                layout, -layout.Freeboard, new Dictionary<string, double[]> { { "hold_bilge", new[] { -3.0 } } });
            Assert.That(graph.Flooded(doubleBottom, flooded), Is.True, "its floor under");
            Assert.That(graph.Route(hold, on, doubleBottom, flooded), Is.Empty, "never flooded");
        }

        [Test]
        public void ABodyCrawlsOutOfTheEngineRoomDoubleBottomFromItsForwardEnd()
        {
            // From its forward end, where the engine room's manhole comes down, past that stair's
            // side clear of the double bottom's wall and up it or the steering gear's, on up to
            // her working deck.
            ShipLayout layout = Trawler();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int doubleBottom = GraphWalks.Room(layout, "engine room double bottom");
            int deck = graph.DeckOf(TestData.PlatformNamed(layout, "working deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, new Vec3(-3.6, -3.5, 0.6));
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 2.0));
            HeldPose.Hold(sim, dry);
            List<int> passed = GraphWalks.Walk(sim, graph, deck, 90.0, out bool _);
            Assert.That(passed[0], Is.EqualTo(doubleBottom));
            Assert.That(passed[passed.Count - 1], Is.EqualTo(deck), "crawled out of it and walked up on deck");
        }

        [Test]
        public void ABodyWalksUpOutOfEitherSidePassage()
        {
            // From between the feet of its two stairs.
            ShipLayout layout = Trawler();
            Surfaces surfaces = TestData.Surfaces(layout);
            WalkGraph graph = Graph(layout, surfaces);
            int deck = graph.DeckOf(TestData.PlatformNamed(layout, "working deck"));
            ShipPose dry = GraphWalks.Dry(layout);
            foreach (string space in new[] { "port side passage", "starboard side passage" })
            {
                MatchSim sim = Sims.Sim(2, null, layout);
                Sims.Place(sim, 0, Space(space));
                Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 2.0));
                HeldPose.Hold(sim, dry);
                List<int> passed = GraphWalks.Walk(sim, graph, deck, 30.0, out bool _);
                Assert.That(passed[0], Is.EqualTo(GraphWalks.Room(layout, space)));
                Assert.That(passed[passed.Count - 1], Is.EqualTo(deck), "up out of the " + space);
            }
        }
    }
}

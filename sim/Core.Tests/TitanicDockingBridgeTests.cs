using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_docking_bridge.gd. The Titanic's
    /// docking bridge (#381), as Plate IV draws it right aft: a deck over her poop, across her
    /// out to its sides and widened forward about her centre line, on stanchions, railed
    /// round, its wheel stand on her centre line; a body climbs either of its ladders up from
    /// the poop — the plate's to starboard, its mirror to port (est.) —, no steeper than it
    /// walks, and a normal bot goes up by either, from aft of its foot as from forward; an
    /// easy bot too, most times, holding each ladder's middle (BotStair, #447).
    /// </summary>
    public class TitanicDockingBridgeTests
    {
        private const double Poop = 3.3125;

        /// <summary>Its deck over the poop's (est., Plate III's elevation).</summary>
        private const double Bridge = Poop + 2.625;
        private const string BridgeName = "docking bridge";

        private ShipLayout _layout = null!;
        private BotFloors? _floors;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
        }

        /// <summary>
        /// The floors a bot of one of these sims finds its way on, built once for her and handed
        /// to each (as test_titanic_stair_heads has its own): they answer only for the pose they
        /// are handed. The Godot tests leave each bot to build its own, the same graph twenty-three
        /// times over; sharing it shares what that costs, never a decision (BotInputSource).
        /// </summary>
        private BotFloors Floors(MatchSim sim)
        {
            _floors ??= BotInputSource.FloorsOf(sim.Config);
            return _floors;
        }

        /// <summary>Her docking bridge's platforms, by index.</summary>
        private List<int> BridgePlatforms()
        {
            List<int> found = new List<int>();
            for (int index = 0; index < _layout.Platforms.Count; index++)
            {
                if (_layout.Platforms[index].Name == BridgeName)
                {
                    found.Add(index);
                }
            }

            return found;
        }

        /// <summary>Whether a point in the ship plane stands over a platform of a name.</summary>
        private bool Over(Vec2 point, string named)
        {
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (platform.Name == named && platform.Area.Grow(0.001).HasPoint(point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The ramps up from the poop to her docking bridge.</summary>
        private List<ShipRamp> Ladders()
        {
            List<ShipRamp> found = new List<ShipRamp>();
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (SimMath.IsEqualApprox(ramp.StartHeight, Poop) && SimMath.IsEqualApprox(ramp.EndHeight, Bridge))
                {
                    found.Add(ramp);
                }
            }

            return found;
        }

        [Test]
        public void HerDockingBridgeStandsOverThePoopOnStanchions()
        {
            List<int> bridge = BridgePlatforms();
            Assert.That(bridge.Count, Is.EqualTo(2), "across her, and widened forward");
            foreach (int index in bridge)
            {
                ShipPlatform deck = _layout.Platforms[index];
                Assert.That(deck.Height, Is.EqualTo(Bridge).Within(0.0001), "its deck's height");
                Rect2 area = deck.Area;
                foreach (Vec2 corner in new[] { area.Position, area.End, new Vec2(area.Position.X, area.End.Y) })
                {
                    Assert.That(Over(corner, "poop deck"), Is.True, TestData.Text(corner) + " over the poop");
                }
            }

            int stanchions = 0;
            foreach (ShipBlocker blocker in _layout.Blockers)
            {
                if (blocker.Name != "stanchion")
                {
                    continue;
                }

                stanchions += 1;
                Assert.That(blocker.Bottom, Is.EqualTo(Poop).Within(0.0001), "from the poop");
                Assert.That(blocker.Top, Is.EqualTo(Bridge).Within(0.0001), "up to its deck");
                bool inside = false;
                foreach (int index in bridge)
                {
                    Rect2 area = _layout.Platforms[index].Area;
                    inside = inside || area.Grow(-blocker.Radius + 0.001).HasPoint(blocker.Centre);
                }

                Assert.That(inside, Is.True, "the stanchion at " + TestData.Text(blocker.Centre) + " under its deck");
            }

            Assert.That(stanchions, Is.GreaterThan(3), "at its corners at least");
        }

        [Test]
        public void ItsWheelStandStandsOnItsDeckOnHerCentreLine()
        {
            List<ShipBlocker> stands = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in _layout.Blockers)
            {
                if (blocker.Name == "wheel stand")
                {
                    stands.Add(blocker);
                }
            }

            Assert.That(stands.Count, Is.EqualTo(1));
            if (stands.Count == 0)
            {
                return;
            }

            ShipBlocker stand = stands[0];
            Assert.That(stand.Bottom, Is.EqualTo(Bridge).Within(0.0001), "on the bridge's deck");
            Assert.That(stand.Area.GetCenter().Y, Is.EqualTo(0.0).Within(0.0001), "on her centre line");
            BrawlRules rules = TestData.Rules();
            foreach (Vec2 corner in new[] { stand.Area.Position, stand.Area.End })
            {
                Assert.That(Over(corner, BridgeName), Is.True, TestData.Text(corner) + " on the bridge");
            }

            // A body passes it fore and aft.
            foreach (int index in BridgePlatforms())
            {
                Rect2 area = _layout.Platforms[index].Area;
                if (area.Intersects(stand.Area))
                {
                    double room = SimMath.Max(
                        stand.Area.Position.X - area.Position.X, area.End.X - stand.Area.End.X);
                    Assert.That(room, Is.GreaterThan(2.0 * rules.BodyRadius), "a body's way past it");
                }
            }
        }

        [Test]
        public void ItsLaddersClimbFromThePoopToItsDeckNoSteeperThanABodyWalks()
        {
            List<ShipRamp> ladders = Ladders();
            Assert.That(ladders.Count, Is.EqualTo(2), "its ladders up from the poop, to starboard and to port");
            if (ladders.Count != 2)
            {
                return;
            }

            BrawlRules rules = TestData.Rules();
            foreach (ShipRamp ladder in ladders)
            {
                string side = "the ladder at " + TestData.Text(ladder.Area.GetCenter());
                double run = ladder.Area.Size.X;
                double slope = (Bridge - Poop) / run;
                Assert.That(slope, Is.LessThanOrEqualTo(rules.StepHeight / rules.BodyRadius), side + ": a body climbs it");
                Vec2 foot = new Vec2(ladder.Area.Position.X, ladder.Area.GetCenter().Y);
                Vec2 head = new Vec2(ladder.Area.End.X, ladder.Area.GetCenter().Y);
                Assert.That(
                    Over((foot - new Vec2(0.01, 0.0).Held()).Held(), "poop deck"), Is.True, side + ": its foot on the poop");
                Assert.That(
                    Over((head + new Vec2(0.01, 0.0).Held()).Held(), BridgeName), Is.True, side + ": its head at the bridge");
            }

            ShipRamp starboard = ladders[0].Area.GetCenter().Y > 0.0 ? ladders[0] : ladders[1];
            ShipRamp port = starboard == ladders[0] ? ladders[1] : ladders[0];
            Assert.That(starboard.Area.GetCenter().Y, Is.GreaterThan(0.0), "the plate's to starboard of her centre line");
            Rect2 mirrored = new Rect2(new Vec2(port.Area.Position.X, -port.Area.End.Y), port.Area.Size);
            Assert.That(
                mirrored.Position.IsEqualApprox(starboard.Area.Position) && mirrored.Size.IsEqualApprox(starboard.Area.Size),
                Is.True,
                "the port one its mirror across her");
            Assert.That(_layout.Problems(_layout.MinSeats), Is.Empty, "she lints clean");
        }

        /// <summary>
        /// A normal bot on the poop climbs onto the docking bridge by either ladder, from aft of
        /// its foot — behind the capstan the plate draws on each ladder's line, which the bot
        /// turns round (BotFooting.ClearHeading, #445) — as from forward; the world held dry, and
        /// a seat standing on the bridge to go for.
        /// </summary>
        [Test]
        [Category("Walks")]
        public void ANormalBotClimbsEitherLadderFromAftOrFromForward()
        {
            Surfaces surfaces = TestData.Surfaces(_layout);
            BrawlRules rules = TestData.Rules();
            WalkGraph graph = new WalkGraph(_layout, surfaces, rules);
            int goal = graph.DeckOf(BridgePlatforms()[0]);
            Vec2 middle = _layout.Platforms[BridgePlatforms()[0]].Area.GetCenter();
            HashSet<double> climbed = new HashSet<double>();

            // Aft of each ladder's foot on its line, and forward on the poop to either side.
            Vec3[] starts =
            {
                new Vec3(-134.0, Poop, 4.125),
                new Vec3(-134.0, Poop, -4.25),
                new Vec3(-118.0, Poop, 3.0),
                new Vec3(-118.0, Poop, -3.0),
            };
            foreach (Vec3 start in starts)
            {
                MatchSim sim = Sims.Sim(2, null, _layout);
                Sims.Place(sim, 0, start);
                Sims.Place(sim, 1, new Vec3(middle.X, Bridge, middle.Y));
                HeldPose.Hold(sim, GraphWalks.Dry(_layout));
                MatchRunner runner = new MatchRunner(
                    sim, new List<InputSource> { new BotInputSource(0, TestData.GoesAtAnyone(TestData.Bot()), sim.Config, Floors(sim)), new InputSource() });
                int ladder = -1;
                bool up = false;
                PlayerState bot = sim.State.Seats[0];
                for (int tick = 0; tick < Ticks.FromSeconds(30.0); tick++)
                {
                    runner.Step();
                    bot = sim.State.Seats[0];
                    if (surfaces.IsRamp(bot.Surface))
                    {
                        ladder = bot.Surface - surfaces.PlatformCount();
                    }
                    else if (graph.ZoneAt(bot.Pos, bot.Surface) == goal)
                    {
                        up = true;
                        break;
                    }
                }

                Assert.That(up, Is.True, "from " + start + ": up on the bridge, not at " + bot.Pos);
                Assert.That(bot.Pos.Y, Is.EqualTo(Bridge).Within(0.05), "from " + start + ": on its deck");
                if (ladder >= 0)
                {
                    climbed.Add(System.Math.Sign(_layout.Ramps[ladder].Area.GetCenter().Y));
                }
            }

            Assert.That(climbed.Count, Is.EqualTo(2), "up the ladder to starboard and the one to port");
        }

        /// <summary>
        /// An easy bot on the poop goes up a ladder to the docking bridge from most places aft of
        /// either ladder's foot and from forward: it holds the 1 m ladder's middle, rather than
        /// stepping off its open side near its head, round and round (#447). The world held dry.
        /// </summary>
        [Test]
        [Category("Walks")]
        public void AnEasyBotClimbsALadderFromMostStarts()
        {
            Surfaces surfaces = TestData.Surfaces(_layout);
            BrawlRules rules = TestData.Rules();
            WalkGraph graph = new WalkGraph(_layout, surfaces, rules);
            int goal = graph.DeckOf(BridgePlatforms()[0]);
            Vec2 middle = _layout.Platforms[BridgePlatforms()[0]].Area.GetCenter();
            List<Vec3> starts = new List<Vec3> { new Vec3(-118.0, Poop, 0.0) };
            foreach (double x in new[] { -132.4, -134.0, -136.0 })
            {
                foreach (double z in new[] { 3.0, 4.125, 5.2 })
                {
                    starts.Add(new Vec3(x, Poop, z).Held());
                    starts.Add(new Vec3(x, Poop, -z).Held());
                }
            }

            int up = 0;
            List<string> stuck = new List<string>();
            foreach (Vec3 start in starts)
            {
                MatchSim sim = Sims.Sim(2, null, _layout);
                Sims.Place(sim, 0, start);
                Sims.Place(sim, 1, new Vec3(middle.X, Bridge, middle.Y));
                HeldPose.Hold(sim, GraphWalks.Dry(_layout));
                MatchRunner runner = new MatchRunner(
                    sim, new List<InputSource> { new BotInputSource(0, TestData.GoesAtAnyone(TestData.Bot("easy")), sim.Config, Floors(sim)), new InputSource() });
                bool there = false;
                for (int tick = 0; tick < Ticks.FromSeconds(30.0); tick++)
                {
                    runner.Step();
                    PlayerState bot = sim.State.Seats[0];
                    if (!surfaces.IsRamp(bot.Surface) && graph.ZoneAt(bot.Pos, bot.Surface) == goal)
                    {
                        there = true;
                        break;
                    }
                }

                if (there)
                {
                    up += 1;
                }
                else
                {
                    stuck.Add(start.ToString());
                }
            }

            Assert.That(
                up,
                Is.GreaterThanOrEqualTo((int)System.Math.Ceiling(starts.Count * 0.75)),
                "up from most starts; not from " + string.Join(", ", stuck));
        }

        [Test]
        [Category("Long")]
        public void ABodyFallingPastTheBridgeEdgeByALadderHeadIsHeldOffIt()
        {
            BrawlRules rules = TestData.Rules();
            ShipRamp starboard = Ladders()[0].Area.GetCenter().Y > 0.0 ? Ladders()[0] : Ladders()[1];
            double head = starboard.Area.End.X;
            MatchSim sim = Sims.Sim(1, null, _layout);
            HeldPose.Hold(sim, HeldPose.Flooded(_layout, -_layout.Freeboard, new Dictionary<string, double[]>()));
            double side = starboard.Area.End.Y + 0.25;
            Vec3 start = new Vec3(head - 0.6, Bridge - (rules.StepHeight * 0.5), side).Held();
            Sims.Fly(sim, 0, start, new Vec3(2.0, 0.0, 0.0));
            double x = start.X;
            for (int tick = 0; tick < 30; tick++)
            {
                Sims.Step(sim);
                PlayerState falling = sim.State.Seats[0];
                Assert.That(falling.Pos.X, Is.GreaterThanOrEqualTo(x), "tick " + tick + ": on forward, never back out");
                Assert.That(
                    falling.Pos.X,
                    Is.LessThanOrEqualTo(head - rules.BodyRadius + 1e-4),
                    "tick " + tick + ": off the edge");
                x = falling.Pos.X;
            }

            PlayerState body = sim.State.Seats[0];
            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
            Assert.That(body.Pos.Y, Is.EqualTo(Poop).Within(0.0001), "on the poop, not up on the bridge's deck");
        }
    }
}

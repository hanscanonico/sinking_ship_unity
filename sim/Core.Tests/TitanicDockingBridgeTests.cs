using System.Collections.Generic;
using NUnit.Framework;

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
    /// Left out until their units are ported:
    /// test_a_normal_bot_climbs_either_ladder_from_aft_or_from_forward and
    /// test_an_easy_bot_climbs_a_ladder_from_most_starts (MatchSim, MatchRunner, WalkGraph,
    /// BotInputSource) and
    /// test_a_body_falling_past_the_bridge_edge_by_a_ladder_head_is_held_off_it (MatchSim).
    /// </summary>
    public class TitanicDockingBridgeTests
    {
        private const double Poop = 3.3125;

        /// <summary>Its deck over the poop's (est., Plate III's elevation).</summary>
        private const double Bridge = Poop + 2.625;
        private const string BridgeName = "docking bridge";

        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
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
    }
}

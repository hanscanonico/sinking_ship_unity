using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_stair_railings.gd, test for test. A railing
    /// holds back a body on a stair beside it, not only one on its own deck (#552). Near a
    /// stair's head its side is a step or less under the floor beside it, so nothing but that
    /// floor's railing stands across a body's way off the stair there; further down, the
    /// floor's edge is too high to step onto and holds it. On main a railing held only a body
    /// standing on its own platform, so a body near a stair's head walked out through the
    /// railing along its side onto the floor beside it: on the Titanic's F deck aft of C, a bot
    /// running onto ramp 70's head across its line went off its starboard side, through the
    /// railing there, onto the floor beside the stair's well.
    /// </summary>
    public class StairRailingsTests
    {
        private const double FDeck = -8.5625;

        /// <summary>
        /// The steamer's after hatch: a stair 1.1 m wide down from the main deck, its head at
        /// x -12.85, between railings along both sides of its well; the main deck stands a step
        /// over it down to x -12.42.
        /// </summary>
        private const double HatchHead = -12.85;
        private const double HatchSide = 0.55;
        private const double HatchFoot = -9.65;

        /// <summary>
        /// Ramp 70's head on the Titanic's F deck aft of C, and the railing along its starboard
        /// side there, which belongs to the floor beside its well.
        /// </summary>
        private static readonly Vec3 Ramp70Head = new Vec3(78.0, FDeck, -5.0);
        private const double Ramp70Starboard = -4.5;
        private const double Ramp70RailEnd = 79.1875;

        private static readonly Lazy<ShipLayout> Titanic = new Lazy<ShipLayout>(() => TestData.Layout("titanic"));

        [Test]
        public void ABodyWalkingOffAStairsSideByItsHeadIsHeldByTheFloorsRailing()
        {
            BrawlRules rules = TestData.Rules();

            // Two within a step of the deck's height, and one just past it, where the deck's
            // edge held the body already.
            foreach (double along in new[] { 0.05, 0.25, 0.45 })
            {
                foreach (double side in new[] { 1.0, -1.0 })
                {
                    MatchSim sim = Sims.Sim(1, null, TestData.Layout("steamer"));
                    Vec3 at = OnStair(sim, new Vec3(HatchHead + along, 0.0, 0.0));
                    int stair = sim.State.Seats[0].Surface;
                    Assert.That(sim.Surfaces.IsRamp(stair), Is.True, at + ": set down on the stair");
                    Sims.Step(sim, Sims.Frame(0, new Vec2(0.0, side)), 2 * Ticks.Rate);
                    PlayerState player = sim.State.Seats[0];
                    string named = along + " m down it, walking " + (side > 0 ? "starboard" : "port");
                    Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), named);
                    Assert.That(player.Surface, Is.EqualTo(stair), named + ": still on the stair");
                    Assert.That(
                        player.Pos.Z * side,
                        Is.EqualTo(HatchSide - rules.BodyRadius).Within(0.0001),
                        named + ": held");
                    Assert.That(player.Vel.Z, Is.EqualTo(0.0).Within(0.0001), named + ": no speed into it");
                }
            }
        }

        [Test]
        public void ABodyWalksOffARailedStairAtItsHeadAndFoot()
        {
            // Up the hatch from halfway down and off its head onto the main deck, then from the
            // deck just forward of it down and off its foot onto the deck below: on its middle,
            // and hugging its side.
            BrawlRules rules = TestData.Rules();
            foreach (double aside in new[] { 0.0, HatchSide - rules.BodyRadius - 0.02 })
            {
                MatchSim sim = Sims.Sim(1, null, TestData.Layout("steamer"));
                OnStair(sim, new Vec3((HatchHead + HatchFoot) * 0.5, 0.0, aside));
                PlayerState player = sim.State.Seats[0];
                double turned = Walk(sim, Vec2.Left);
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), aside + " aside: up");
                Assert.That(player.Pos.X, Is.LessThan(HatchHead - rules.BodyRadius), aside + " aside: off its head");
                Assert.That(player.Pos.Y, Is.EqualTo(0.0).Within(0.0001), aside + " aside: on the main deck");
                Assert.That(turned, Is.EqualTo(0.0).Within(0.0001), aside + " aside: never turned on it");
                Sims.Place(sim, 0, new Vec3(HatchHead - 0.3, 0.0, aside));
                turned = Walk(sim, Vec2.Right);
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), aside + " aside: down");
                Assert.That(
                    player.Pos.X, Is.GreaterThan(HatchFoot + rules.BodyRadius), aside + " aside: off its foot");
                Assert.That(player.Pos.Y, Is.LessThan(-2.5), aside + " aside: on the deck below");
                Assert.That(turned, Is.EqualTo(0.0).Within(0.0001), aside + " aside: never turned on it");
            }
        }

        /// <summary>
        /// Walks seat 0 of a sim a way for a second; how far aside it went while on a stair.
        /// </summary>
        private static double Walk(MatchSim sim, Vec2 way)
        {
            PlayerState player = sim.State.Seats[0];
            double aside = player.Pos.Z;
            double turned = 0.0;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                Sims.Step(sim, Sims.Frame(0, way));
                if (sim.Surfaces.IsRamp(player.Surface))
                {
                    turned = SimMath.Max(turned, SimMath.Abs(SimMath.RoundToSingle(player.Pos.Z - aside)));
                }
            }

            return turned;
        }

        [Test]
        [Category("Long")]
        public void ABodyRunningAcrossRamp70sHeadStaysOutOfTheFloorBesideItsWell()
        {
            // From F deck forward of the head and to port of the stair's line, a run diagonally
            // across the head: it meets the railing along the stair's starboard side, and goes
            // on down the stair beside it.
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1, null, Titanic.Value);
            Vec3 start = (Ramp70Head + new Vec3(-0.6, 0.0, -0.6).Held()).Held();
            Sims.Place(sim, 0, start);
            int stair = sim.Surfaces.Under((Ramp70Head + new Vec3(0.3, 0.0, 0.0).Held()).Held(), rules.StepHeight);
            Assert.That(sim.Surfaces.IsRamp(stair), Is.True, "ramp 70's head");
            int beside = sim.Surfaces.Under(new Vec3(78.6, FDeck, -4.0).Held(), rules.StepHeight);
            PlayerState player = sim.State.Seats[0];
            int alongIt = 0;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                Sims.Step(sim, Sims.Frame(0, new Vec2(1.0, 1.0).Normalized().Held()));
                string at = "tick " + tick + " at " + player.Pos;
                Assert.That(player.Surface, Is.Not.EqualTo(beside), at + ": never on the floor beside the well");
                if (player.Pos.X > Ramp70Head.X + rules.BodyRadius && player.Pos.X < Ramp70RailEnd)
                {
                    double held = Ramp70Starboard - rules.BodyRadius + 0.0001;
                    Assert.That(player.Pos.Z, Is.LessThan(held), at + ": on the stair's side of the railing");
                    alongIt += 1;
                }
            }

            Assert.That(alongIt, Is.GreaterThan(0), "it went down the stair along the railing");
            Assert.That(player.Pos.Y, Is.LessThan(FDeck - rules.StepHeight), "below F deck");
        }

        [Test]
        public void ABodySteppingPastAStairsSideRailingFromBesideItsHeadIsHeld()
        {
            // The Titanic's B deck, at the after second-class entrance's port doorway (#592),
            // drawn small (Doorway): from the floor beside the stair's head, walking out at the
            // doorway at full speed and at half, the railing along the stair's side holds the
            // body on the stair's side of it, whatever floor it stepped from. On main the body
            // stood on that floor before its move, which the railing is not of, so it met
            // nothing, and the move that took it from there past the railing's line in one tick
            // left it on the deck past it, where the railing — the deck's — pushed it on out:
            // from the second start, at full speed.
            BrawlRules rules = TestData.Rules();
            foreach (Vec3 start in new[] { new Vec3(-0.0938, 0.0, 0.6125), new Vec3(-0.2, 0.0, 1.0) })
            {
                foreach (double pace in new[] { 1.0, 0.5 })
                {
                    MatchConfig config = new MatchConfig(TestData.Root, 1, 1, rules, Doorway(), TestData.Calm());
                    MatchSim sim = MatchSim.Create(config);
                    Sims.Place(sim, 0, start);
                    PlayerState player = sim.State.Seats[0];
                    for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
                    {
                        Sims.Step(sim, Sims.Frame(0, Vec2.Up * pace));
                        string at = "from " + start + " at " + pace + ", tick " + tick + " at " + player.Pos;
                        Assert.That(player.Surface, Is.Not.EqualTo(0), at + ": never on the deck past the railing");
                        Assert.That(player.Pos.Z, Is.GreaterThan(0.0), at + ": on the stair's side of its line");
                    }

                    Assert.That(
                        player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "from " + start + ": on its feet");
                }
            }
        }

        /// <summary>
        /// B deck's port doorway by ramp 16's head, drawn small with the railing's line along
        /// z 0: platform 0 the deck south of the railing, platform 1 the floor west of the
        /// stair's head at x 0, the stair down along x through its well to platform 2 at its
        /// foot, the railing along the stair's south side from its head out to the doorway's
        /// east jamb, and the two jambs, the doorway between them a body's width and more, the
        /// floor's strip beside the stair's head within it narrower than a body.
        /// </summary>
        private static ShipLayout Doorway()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            Rect2[] areas =
            {
                new Rect2(0.0, -3.0, 3.3, 3.0), new Rect2(-2.0, -3.0, 2.0, 6.0), new Rect2(3.3, -3.0, 2.0, 6.0),
            };
            for (int index = 0; index < areas.Length; index++)
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Area = areas[index];
                platform.Height = index == 2 ? -2.75 : 0.0;
                platforms.Add(platform);
            }

            layout.Platforms = platforms;
            ShipRamp ramp = new ShipRamp();
            ramp.Area = new Rect2(0.0, 0.0, 3.3, 1.0625);
            ramp.Axis = ShipRamp.RampAxis.X;
            ramp.StartHeight = 0.0;
            ramp.EndHeight = -2.75;
            layout.Ramps = new List<ShipRamp> { ramp };
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (Rect2 area in new[] { new Rect2(-2.0, -0.2875, 1.6375, 0.2), new Rect2(0.7375, -0.2875, 2.5625, 0.2) })
            {
                ShipBlocker jamb = new ShipBlocker();
                jamb.Shape = ShipBlocker.BlockerShape.Box;
                jamb.Area = area;
                jamb.Top = 2.75;
                blockers.Add(jamb);
            }

            layout.Blockers = blockers;
            ShipRailing railing = new ShipRailing();
            railing.Platform = 0;
            railing.From = new Vec2(0.0, 0.0);
            railing.To = new Vec2(0.7375, 0.0).Held();
            layout.Railings = new List<ShipRailing> { railing };
            layout.Spawns = new List<Vec3> { new Vec3(-1.0, 0.0, 2.0) };
            return layout;
        }

        /// <summary>
        /// Sets seat 0 of a sim down on the steamer's after hatch at a point's x/z, its feet on
        /// the stair.
        /// </summary>
        private static Vec3 OnStair(MatchSim sim, Vec3 at)
        {
            at = at.Held();
            Vec3 head = new Vec3(HatchHead + 0.05, 0.0, 0.0).Held();
            int stair = sim.Surfaces.Under(head, TestData.Rules().StepHeight);
            Vec3 feet = new Vec3(at.X, sim.Surfaces.HeightAt(stair, at), at.Z).Held();
            Sims.Place(sim, 0, feet);
            return feet;
        }
    }
}

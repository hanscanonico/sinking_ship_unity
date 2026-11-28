using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_squeezes.gd, test for test. A body goes only
    /// where it fits (#591). Blockers and railings each hold it in turn in every pass of a
    /// tick's contacts, from where the last left it, so in a gap narrower than a body between
    /// two of them each pushed it back into the other, and the one met last had the say: the
    /// body walked on through the gap pressed into the other. A body its contacts leave pressed
    /// into less room than its width by more than it gives (body_give) goes back to where its
    /// step began and stops there (Movement.Unsqueeze): it stands at the gap's mouth, never in
    /// it, and never pressed into either. A gap no narrower than its give allows it still
    /// squeezes through, as down the narrowest flights on her plates, 0.75 m wide.
    /// </summary>
    public class SqueezesTests
    {
        /// <summary>
        /// C deck's strip drawn small: east of x 0 the deck a body walks in from; west of it
        /// the strip's floor, its railing along z Strip from x -4 to 0 beside a stair's well,
        /// and a partition along its other side, z -0.06 to 0, its end Jut east of the
        /// railing's.
        /// </summary>
        private const double Strip = 0.72;
        private const double Jut = 0.03;

        /// <summary>
        /// E deck's pocket drawn small: a stair up along -z from its foot at z 0, x -1 to 0,
        /// over the deck, and a wall Pocket east of its side.
        /// </summary>
        private const double Pocket = 0.595;
        private const double Rise = 2.75;

        /// <summary>
        /// Ramp 53's well drawn small: a stair down along x from its head at x 0 to its foot at
        /// x 3, Flight wide between the walls along its sides.
        /// </summary>
        private const double Flight = 0.75;

        /// <summary>
        /// How far into a wall a body held against it may read, in metres: what its position
        /// rounds to, and no more.
        /// </summary>
        private const double Pressed = 0.001;

        [Test]
        public void ABodyNeverSqueezesBetweenARailingAndAWall()
        {
            BrawlRules rules = TestData.Rules();
            foreach (double z in new[] { 0.32, 0.36, 0.4 })
            {
                MatchSim sim = Sim(StripLayout());
                Sims.Place(sim, 0, new Vec3(1.2, 0.0, z));
                PlayerState player = sim.State.Seats[0];
                for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
                {
                    Sims.Step(sim, Sims.Frame(0, Vec2.Left));
                    string at = "from z " + z + ", tick " + tick + " at " + player.Pos;
                    AssertClear(sim, rules, at);
                    Assert.That(player.Pos.X, Is.GreaterThanOrEqualTo(0.0), at + ": never in the strip");
                }

                Assert.That(
                    player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "from z " + z + ": on its feet");
                Assert.That(player.Surface, Is.EqualTo(0), "from z " + z + ": on the deck at the strip's mouth");
            }
        }

        [Test]
        public void ABodyNeverSqueezesBetweenAStairsSideAndAWall()
        {
            BrawlRules rules = TestData.Rules();
            foreach (double x in new[] { 0.11, 0.2, 0.3 })
            {
                MatchSim sim = Sim(PocketLayout());
                Sims.Place(sim, 0, new Vec3(x, 0.0, 0.25));
                PlayerState player = sim.State.Seats[0];
                double deepest = 0.0;
                for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
                {
                    Sims.Step(sim, Sims.Frame(0, Vec2.Up));
                    AssertClear(sim, rules, "from x " + x + ", tick " + tick + " at " + player.Pos);
                    deepest = SimMath.Min(deepest, player.Pos.Z);
                }

                Assert.That(
                    player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "from x " + x + ": on its feet");
                Assert.That(player.Surface, Is.EqualTo(0), "from x " + x + ": on the deck");

                // The stair's solid side stands a step over the deck where its height does.
                double mouth = -rules.StepHeight / Rise * 3.25;
                Assert.That(deepest, Is.GreaterThan(mouth), "from x " + x + ": never past the pocket's mouth");
            }
        }

        [Test]
        public void ABodySqueezesDownAFlightAsNarrowAsHerNarrowest()
        {
            // Ramp 53 on her E deck drawn small (FlightLayout): 0.75 m between the walls of its
            // well, a body 0.8 m wide, pressed into both, walks down it from the deck at its
            // head to the deck at its foot, and back up — as on main, and as her crew did.
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.BodyGive, Is.GreaterThan((rules.BodyRadius * 2.0) - Flight), "a body gives that much");
            MatchSim sim = Sim(FlightLayout());
            Sims.Place(sim, 0, new Vec3(-1.0, 0.0, 0.0));
            PlayerState player = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), Ticks.Rate * 3 / 2);
            Assert.That(player.Surface, Is.EqualTo(1), "down at its foot: " + player.Pos);
            Assert.That(player.Pos.X, Is.GreaterThan(3.0 + rules.BodyRadius), "off its foot");
            Sims.Step(sim, Sims.Frame(0, Vec2.Left), 2 * Ticks.Rate);
            Assert.That(player.Surface, Is.EqualTo(0), "back up at its head: " + player.Pos);
            Assert.That(player.Pos.X, Is.LessThan(-rules.BodyRadius), "off its head");
        }

        /// <summary>
        /// Asserts that seat 0 of a sim is pressed into no blocker and no railing by more than
        /// Pressed, at naming where.
        /// </summary>
        private static void AssertClear(MatchSim sim, BrawlRules rules, string at)
        {
            PlayerState player = sim.State.Seats[0];
            List<Surfaces.Contact> held = sim.Surfaces.ObstacleContacts(
                player.Pos, rules.BodyRadius, rules.BodyHeight, rules.StepHeight, Surfaces.None, rules.CrawlHeight);
            held.AddRange(
                sim.Surfaces.RailContacts(
                    player.Pos, rules.BodyRadius, player.Surface, rules.StepHeight, rules.RailingHeight));
            double deepest = 0.0;
            foreach (Surfaces.Contact contact in held)
            {
                deepest = SimMath.Max(deepest, contact.Depth);
            }

            Assert.That(
                deepest, Is.LessThanOrEqualTo(Pressed), at + ": pressed " + SimText.Fixed(deepest, 3) + " m in");
        }

        /// <summary>A sim of a layout with one seat, calm.</summary>
        private static MatchSim Sim(ShipLayout layout)
        {
            return MatchSim.Create(new MatchConfig(TestData.Root, 1, 1, TestData.Rules(), layout, TestData.Calm()));
        }

        /// <summary>
        /// C deck's strip drawn small (Strip): platform 0 the deck east of x 0, platform 1 the
        /// strip's floor west of it, out to the railing.
        /// </summary>
        private static ShipLayout StripLayout()
        {
            ShipLayout layout = Layout(
                new[] { new Rect2(0.0, -3.0, 4.0, 6.0), new Rect2(-4.0, -3.0, 4.0, 3.0 + Strip) },
                new[] { 0.0, 0.0 },
                new[] { new Rect2(-4.0, -0.06, 4.0 + Jut, 0.06) });
            ShipRailing railing = new ShipRailing();
            railing.Platform = 1;
            railing.From = new Vec2(-4.0, Strip).Held();
            railing.To = new Vec2(0.0, Strip).Held();
            layout.Railings = new List<ShipRailing> { railing };
            return layout;
        }

        /// <summary>
        /// E deck's pocket drawn small (Pocket): platform 0 the deck, the stair over it from
        /// its foot at z 0 up to platform 1 at its head, and the wall.
        /// </summary>
        private static ShipLayout PocketLayout()
        {
            ShipLayout layout = Layout(
                new[] { new Rect2(-2.0, -4.0, 5.0, 7.0), new Rect2(-1.0, -5.0, 1.0, 1.75) },
                new[] { 0.0, Rise },
                new[] { new Rect2(Pocket, -4.0, 0.06, 4.5) });
            ShipRamp ramp = new ShipRamp();
            ramp.Area = new Rect2(-1.0, -3.25, 1.0, 3.25);
            ramp.Axis = ShipRamp.RampAxis.Z;
            ramp.StartHeight = Rise;
            ramp.EndHeight = 0.0;
            layout.Ramps = new List<ShipRamp> { ramp };
            return layout;
        }

        /// <summary>
        /// Ramp 53's well drawn small (Flight): platform 0 the deck at its head, west of x 0;
        /// platform 1 the deck at its foot, a storey down, east of x 3; and the well's walls,
        /// from the lower deck up past the upper.
        /// </summary>
        private static ShipLayout FlightLayout()
        {
            ShipLayout layout = Layout(
                new[] { new Rect2(-5.0, -2.0, 5.0, 4.0), new Rect2(3.0, -2.0, 7.0, 4.0) },
                new[] { 0.0, -Rise },
                new Rect2[0]);
            ShipRamp ramp = new ShipRamp();
            ramp.Area = new Rect2(0.0, -Flight * 0.5, 3.0, Flight);
            ramp.Axis = ShipRamp.RampAxis.X;
            ramp.StartHeight = 0.0;
            ramp.EndHeight = -Rise;
            layout.Ramps = new List<ShipRamp> { ramp };
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (double z in new[] { (-Flight * 0.5) - 0.06, Flight * 0.5 })
            {
                ShipBlocker wall = new ShipBlocker();
                wall.Shape = ShipBlocker.BlockerShape.Box;
                wall.Area = new Rect2(0.0, z, 3.0, 0.06);
                wall.Bottom = -Rise;
                wall.Top = Rise;
                blockers.Add(wall);
            }

            layout.Blockers = blockers;
            return layout;
        }

        /// <summary>
        /// A layout of the platforms over some areas at some heights, and box blockers over
        /// some walls from the first platform's height up a storey.
        /// </summary>
        private static ShipLayout Layout(Rect2[] areas, double[] heights, Rect2[] walls)
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            for (int index = 0; index < areas.Length; index++)
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Area = areas[index];
                platform.Height = heights[index];
                platforms.Add(platform);
            }

            layout.Platforms = platforms;
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (Rect2 area in walls)
            {
                ShipBlocker wall = new ShipBlocker();
                wall.Shape = ShipBlocker.BlockerShape.Box;
                wall.Area = area;
                wall.Bottom = heights[0];
                wall.Top = heights[0] + Rise;
                blockers.Add(wall);
            }

            layout.Blockers = blockers;
            layout.Spawns = new List<Vec3> { new Vec3(2.0, 0.0, 2.0) };
            return layout;
        }
    }
}

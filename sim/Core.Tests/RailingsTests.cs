using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_railings.gd, test for test. The steamer's
    /// blockers carry no names of their own in the sim's data, so the starboard poop ramp's
    /// side rails are taken off by where they stand (ARailHoldsABodyThatStepsOffBesideIt).
    /// </summary>
    public class RailingsTests
    {
        [Test]
        public void ARailingGuardsOnlyItsOwnPlatform()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            int mainDeck = surfaces.Under(new Vec3(-13.0, 0.0, 4.9).Held(), TestData.Rules().StepHeight);
            int poopDeck = TestData.PlatformNamed(layout, "poop deck");

            // From the poop deck's open forward corner, out over the main deck's starboard
            // railing, which stands 1.2 m below.
            Vec3 from = new Vec3(-14.1, 1.2, 4.0).Held();
            Vec3 to = new Vec3(-13.0, 1.2, 5.1).Held();
            Assert.That(
                surfaces.Railed(from, to, mainDeck, TestData.Rules()), Is.True, "the main deck's railing is on that line");
            Assert.That(
                surfaces.Railed(from, to, poopDeck, TestData.Rules()), Is.False, "but it guards nobody on the poop deck");
        }

        private const int Shove = InputFrame.Shove;

        /// <summary>Clear of the railing's gap on either side.</summary>
        private const double RailedX = -8.0;

        private static ShipLayout Deck()
        {
            return TestData.Layout("flat_deck");
        }

        private static double StarboardEdge()
        {
            return Deck().Platforms[0].Area.End.Y;
        }

        /// <summary>Where a body's centre stands when it is pressed against the starboard rail.</summary>
        private static double PinnedZ()
        {
            return StarboardEdge() - TestData.Rules().BodyRadius;
        }

        /// <summary>
        /// Seat 0 at shoverZ facing starboard throws one quick shove at seat 1 at targetZ, both
        /// at x; steps so many ticks and returns the events.
        /// </summary>
        private static List<SimEvent> ShoveToStarboard(
            MatchSim sim, double x, double shoverZ, double targetZ, int ticks = 3 * Ticks.Rate)
        {
            Sims.Place(sim, 0, new Vec3(x, 0.0, shoverZ), 90.0);
            Sims.Place(sim, 1, new Vec3(x, 0.0, targetZ), -90.0);
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                events.AddRange(
                    Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, buttons, 90.0), Sims.Frame(1))));
                if (sim.IsOver())
                {
                    break;
                }
            }

            return events;
        }

        /// <summary>
        /// Seat 1, standing toRail metres short of touching the starboard rail, takes a quick
        /// shove toward it.
        /// </summary>
        private static List<SimEvent> ShoveFrom(MatchSim sim, double toRail)
        {
            BrawlRules rules = TestData.Rules();
            double targetZ = PinnedZ() - toRail;
            double shoverZ = targetZ - (rules.BodyRadius * 2.0) - 0.3;
            return ShoveToStarboard(sim, RailedX, shoverZ, targetZ);
        }

        private static List<SimEvent> Vaults(List<SimEvent> events)
        {
            return Sims.Of(events, SimEvent.EventKind.Vaulted);
        }

        /// <summary>Whether a player went into the sea: swimming, or out of the match.</summary>
        private static bool Overboard(PlayerState player)
        {
            return player.Body == PlayerState.PlayerBody.Swimming || player.IsOut();
        }

        [Test]
        public void WalkingIntoARailingIsStopped()
        {
            BrawlRules rules = TestData.Rules();
            Rect2 area = Deck().Platforms[0].Area;
            Vec2[] directions = { Vec2.Down, Vec2.Up };
            double[] rails = { area.End.Y - rules.BodyRadius, area.Position.Y + rules.BodyRadius };
            for (int index = 0; index < directions.Length; index++)
            {
                Vec2 direction = directions[index];
                MatchSim sim = Sims.Sim(1);
                Sims.Place(sim, 0, new Vec3(RailedX, 0.0, 0.0));
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, direction), 2 * Ticks.Rate);
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), direction + ": still on deck");
                Assert.That(player.Surface, Is.EqualTo(0));
                Assert.That(player.Pos.Z, Is.EqualTo(rails[index]).Within(0.0001), direction + ": at the rail");
                Assert.That(player.Vel.Z, Is.EqualTo(0.0).Within(0.0001), direction + ": no speed into it");
                Assert.That(Vaults(events), Is.Empty, "walking pace never tips you over");
            }
        }

        [Test]
        public void QuickShoveFromMidDeckIsHeldByTheRail()
        {
            BrawlRules rules = TestData.Rules();

            // Between the centreline and the rail: far enough that the slide has slowed below
            // vault_speed when it reaches the rail, near enough that it would carry the body
            // over an open edge.
            double targetZ = 1.5;
            double shoverZ = targetZ - (rules.BodyRadius * 2.0) - 0.3;
            MatchSim railed = Sims.Sim(2);
            List<SimEvent> events = ShoveToStarboard(railed, RailedX, shoverZ, targetZ);
            PlayerState target = railed.State.Seats[1];
            Assert.That(Vaults(events), Is.Empty, "no vault");
            Assert.That(target.IsOut(), Is.False);
            Assert.That(target.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(target.Pos.Z, Is.EqualTo(PinnedZ()).Within(0.0001), "it reached the rail, which held it");

            MatchSim open = Sims.Sim(2);
            Vec2 gap = Sims.RailGap(StarboardEdge());
            ShoveToStarboard(open, gap.X, shoverZ, targetZ);
            Assert.That(Overboard(open.State.Seats[1]), Is.True, "the same shove through the gap goes over");
        }

        [Test]
        public void QuickShoveWhenPinnedVaults()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            double targetZ = PinnedZ();
            Sims.Place(sim, 0, new Vec3(RailedX, 0.0, targetZ - (rules.BodyRadius * 2.0) - 0.3), 90.0);
            Sims.Place(sim, 1, new Vec3(RailedX, 0.0, targetZ), -90.0);
            List<SimEvent> events = new List<SimEvent>();
            int vaultedAt = -1;

            // Long enough to swim until the cold takes it: nothing to climb out onto.
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                List<SimEvent> stepped = Sims.Step(
                    sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, buttons, 90.0), Sims.Frame(1)));
                events.AddRange(stepped);
                if (vaultedAt == -1 && Vaults(stepped).Count != 0)
                {
                    vaultedAt = tick;

                    // On the vault's tick the body tips over with a small lift.
                    PlayerState target = sim.State.Seats[1];
                    Assert.That(target.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne));
                    Assert.That(target.Surface, Is.EqualTo(Surfaces.None));
                    Assert.That(target.Vel.Y, Is.EqualTo(rules.VaultLift).Within(0.0001));
                    Assert.That(target.Vel.Z, Is.GreaterThanOrEqualTo(rules.VaultSpeed), "going over at vault speed");
                }

                if (sim.IsOver())
                {
                    break;
                }
            }

            List<SimEvent> vaults = Vaults(events);
            Assert.That(vaults.Count, Is.EqualTo(1), "one vault");
            Assert.That(vaults[0].Seat, Is.EqualTo(1));
            List<SimEvent> outs = Sims.Of(events, SimEvent.EventKind.SeatOut);
            Assert.That(outs.Count, Is.EqualTo(1), "over the rail and into the sea");
            Assert.That(new[] { outs[0].Seat, outs[0].Credit }, Is.EqualTo(new[] { 1, 0 }), "credited to the shover");
            Assert.That(outs[0].Tick, Is.GreaterThan(vaults[0].Tick));
        }

        [Test]
        public void DownhillShoveVaultsFromFarther()
        {
            BrawlRules rules = TestData.Rules();
            double toRail = 1.2;
            MatchSim level = Sims.Sim(2);
            Assert.That(Vaults(ShoveFrom(level, toRail)), Is.Empty, "level: held from " + toRail + " m");
            Assert.That(level.State.Seats[1].IsOut(), Is.False);

            // Starboard down, still short of the grip angle: shoved starboard is shoved downhill.
            MatchSim downhill = Sims.Sim(2, Sims.Tilted(0.0, rules.GripAngleDeg - 4.0));
            List<SimEvent> events = ShoveFrom(downhill, toRail);
            Assert.That(Vaults(events).Count, Is.EqualTo(1), "downhill: over from " + toRail + " m");
            Assert.That(Overboard(downhill.State.Seats[1]), Is.True);

            // Uphill, the same shove does not even reach the rail at speed.
            MatchSim uphill = Sims.Sim(2, Sims.Tilted(0.0, -(rules.GripAngleDeg - 4.0)));
            Assert.That(Vaults(ShoveFrom(uphill, toRail)), Is.Empty, "uphill: held");
        }

        [Test]
        public void GapLetsABodyThrough()
        {
            Vec2 gap = Sims.RailGap(StarboardEdge());

            // Just aft of the gap the railing runs again: a centre there is over the span,
            // though its circle hangs into the gap.
            double besideX = GapStart(gap) - (TestData.Rules().BodyRadius * 0.5);
            MatchSim sim = Sims.Sim(3);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(besideX, 0.0, 0.0));
            Sims.Place(sim, 2, new Vec3(-12.0, 0.0, 0.0));
            List<SimEvent> events = Sims.Step(
                sim, Sims.Frames(Sims.Frame(0, Vec2.Down), Sims.Frame(1, Vec2.Down)), 3 * Ticks.Rate);
            PlayerState walker = sim.State.Seats[0];
            Assert.That(Overboard(walker), Is.True, "walked out through the gap and into the sea");
            Assert.That(walker.Pos.Z, Is.GreaterThan(StarboardEdge()), "past the edge");
            PlayerState beside = sim.State.Seats[1];
            Assert.That(
                beside.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "beside the gap: still on deck");
            Assert.That(beside.Pos.Z, Is.EqualTo(PinnedZ()).Within(0.0001), "beside the gap: held by the rail");
            Assert.That(beside.Pos.X, Is.EqualTo(besideX).Within(0.0001));
            Assert.That(Vaults(events), Is.Empty, "no railing to tip over");
        }

        /// <summary>The gap's aft side: where the span aft of a gap ends.</summary>
        private static double GapStart(Vec2 gap)
        {
            double start = double.NegativeInfinity;
            foreach (ShipRailing railing in Deck().Railings)
            {
                double forwardEnd = SimMath.Max(railing.From.X, railing.To.X);
                if (SimMath.IsEqualApprox(railing.From.Y, gap.Y) && forwardEnd < gap.X)
                {
                    start = SimMath.Max(start, forwardEnd);
                }
            }

            return start;
        }

        [Test]
        public void TouchingSpansHoldABodyOnce()
        {
            // One platform with two spans meeting end to end along its starboard edge.
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            ShipPlatform platform = new ShipPlatform();
            platform.Area = new Rect2(-5.0, -4.0, 10.0, 8.0);
            layout.Platforms = new List<ShipPlatform> { platform };
            List<ShipRailing> railings = new List<ShipRailing>();
            Vec2[][] spans =
            {
                new[] { new Vec2(-5.0, 4.0), new Vec2(0.0, 4.0) }, new[] { new Vec2(5.0, 4.0), new Vec2(0.0, 4.0) },
            };
            foreach (Vec2[] ends in spans)
            {
                ShipRailing railing = new ShipRailing();
                railing.From = ends[0];
                railing.To = ends[1];
                railings.Add(railing);
            }

            layout.Railings = railings;
            layout.Spawns = new List<Vec3> { Vec3.Zero };
            MatchSim sim = MatchSim.Create(
                new MatchConfig(TestData.Root, 1, 1, TestData.Rules(), layout, TestData.Calm()));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 2.0));
            Sims.Step(sim, Sims.Frame(0, Vec2.Down), 2 * Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Pos.Z, Is.EqualTo(4.0 - TestData.Rules().BodyRadius).Within(0.0001), "at the rail");
            Assert.That(player.Vel.Z, Is.EqualTo(0.0).Within(0.0001));
        }

        [Test]
        public void ARailHoldsABodyThatStepsOffBesideIt()
        {
            // The steamer's starboard poop ramp runs beside the main deck's railing. A body
            // walking off the ramp's outboard side is in the air, its feet below the rail's
            // top, when it reaches the rail from the deck's side: the rail holds it, and it
            // comes down on the main deck rather than going over into the sea. The ramp's own
            // side rails (#587), which hold the body on its treads, are taken off it here:
            // the six thin blockers along its two sides, z 3 and z 4.5, from x -14 forward.
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                bool thin = blocker.Area.Size.Y == SimMath.RoundToSingle(0.1);
                bool beside = blocker.Area.Position.Y == 3.0 || blocker.Area.Position.Y == 4.5;
                bool along = blocker.Area.Position.X >= -14.0 && blocker.Area.End.X <= -11.8;
                if (!(thin && beside && along))
                {
                    blockers.Add(blocker);
                }
            }

            Assert.That(blockers.Count, Is.EqualTo(layout.Blockers.Count - 6), "its side rails taken off");
            layout.Blockers = blockers;
            Surfaces surfaces = TestData.Surfaces(layout);
            int ramp = surfaces.Under(new Vec3(-13.0, 0.8, 4.0).Held(), rules.StepHeight);
            Assert.That(surfaces.IsRamp(ramp), Is.True, "it starts on the ramp");
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, -2.0));
            Sims.Place(sim, 0, new Vec3(-13.0, surfaces.HeightAt(ramp, new Vec3(-13.0, 0.0, 4.0)), 4.0));
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Down), 2 * Ticks.Rate);
            PlayerState walker = sim.State.Seats[0];
            List<SimEvent> fell = Sims.Of(events, SimEvent.EventKind.Fell);
            Assert.That(fell.Count, Is.EqualTo(1), "it stepped off the ramp's side");
            Assert.That(Vaults(events), Is.Empty, "walking pace never tips you over");
            Assert.That(walker.IsOut(), Is.False, "held, still aboard");
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(TestData.NameOf(layout, walker.Surface), Is.EqualTo("main deck"));
            Assert.That(walker.Pos.Z, Is.EqualTo(5.0 - rules.BodyRadius).Within(0.0001), "against the rail");
        }

        [Test]
        public void ARailNeverPullsBackAVaulter()
        {
            // In the air past the rail at vault speed, nothing holds it: over and into the sea.
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 0.0));
            PlayerState flier = sim.State.Seats[0];
            Sims.Place(sim, 0, new Vec3(RailedX, 0.5, PinnedZ()));
            flier.Body = PlayerState.PlayerBody.Airborne;
            flier.Surface = Surfaces.None;
            flier.FallFrom = 0.5;
            flier.Vel = new Vec3(0.0, 0.0, rules.VaultSpeed).Held();
            List<SimEvent> events = Sims.Step(sim, 2 * Ticks.Rate);
            Assert.That(Overboard(flier), Is.True, "over the rail and into the sea");
            Assert.That(Vaults(events), Is.Empty, "already in the air: no second vault");
        }
    }
}

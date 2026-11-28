using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_buoys.gd: bots and lifebuoys (#273): a bot
    /// goes for a ring it can reach once enough of her is under water, a hard one charges a
    /// seat for the ring in its hands and takes it as it falls, and a swimmer holding one plans
    /// for its slower cold — all through its delayed view (D10), as it sees everything else.
    /// </summary>
    [Category("Bots")]
    public class BotBuoysTests
    {
        private const long Seed = 1701;

        /// <summary>The flat deck's port railing span aft of its gap, and where along it a ring hangs.</summary>
        private const int Span = 0;
        private static readonly Vec3 Station = new Vec3(-6.0, 0.0, -4.0);

        private static BotProfile Tier(string tier)
        {
            BotProfile profile = TestData.Bot(tier).Copy();
            profile.MistakeRate = 0.0;
            return profile;
        }

        /// <summary>
        /// The flat deck down by the head with the sea over its middle — every deck it has, under
        /// — and its aft end, where the rings are, still dry.
        /// </summary>
        private static SinkScenario GoingUnder()
        {
            double trim = 5.0;
            return TestData.ScenarioOf(new[] { new[] { 0.0, 3.0 + (2.0 * Math.Sin(SimMath.DegToRad(trim))), trim, 0.0 } });
        }

        /// <summary>A match of so many seats on the flat deck carrying some props, under a sinking.</summary>
        private static MatchSim Sim(int seats, List<ShipProp> props, SinkScenario sinking)
        {
            return MatchSim.Create(TestData.Config(seats, sinking, Seed, TestData.Crated(props)));
        }

        /// <summary>A bot plays seat 0 of a sim; every other seat stands where it is.</summary>
        private static MatchRunner Runner(MatchSim sim, BotInputSource bot)
        {
            List<InputSource> sources = new List<InputSource> { bot };
            for (int seat = 1; seat < sim.Config.Seats; seat++)
            {
                sources.Add(new InputSource());
            }

            return new MatchRunner(sim, sources);
        }

        /// <summary>Steps a runner up to so many seconds, until done says so; whether it did.</summary>
        private static bool Until(MatchRunner runner, double seconds, Func<bool> done)
        {
            for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
            {
                runner.Step();
                if (done())
                {
                    return true;
                }
            }

            return false;
        }

        private static Vec2 Move(InputFrame? frame)
        {
            Vec2i move = frame!.Value.Move;
            return new Vec2(move.X, move.Y);
        }

        [Test]
        public void ABotTakesARingOffItsSpanAsHerDecksGoUnder()
        {
            (SinkScenario Sinking, bool Takes, string Told)[] cases =
            {
                (GoingUnder(), true, "her decks going under"),
                (TestData.Calm(), false, "dry"),
            };
            foreach ((SinkScenario sinking, bool takes, string told) in cases)
            {
                MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(Station, Span) }, sinking);
                Sims.Place(sim, 0, new Vec3(-11.0, 0.0, 1.0), 0.0);
                Sims.Place(sim, 1, new Vec3(-13.0, 0.0, 3.0));
                PropState ring = sim.State.Props[0];
                MatchRunner runner = Runner(sim, new BotInputSource(0, Tier("normal"), sim.Config));
                bool took = Until(runner, 8.0, () => ring.Holder == 0);
                Assert.That(took, Is.EqualTo(takes), told);
            }
        }

        [Test]
        public void AHardBotChargesARingFromItsHolderAndTakesIt()
        {
            foreach (string tier in new[] { "hard", "easy" })
            {
                MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(new Vec3(-9.0, 0.0, 0.0)) }, GoingUnder());
                Sims.Place(sim, 0, new Vec3(-12.0, 0.0, 0.0), 0.0);
                Sims.Place(sim, 1, new Vec3(-9.0, 0.0, 0.0), 180.0);
                Sims.Hand(sim, 1, 0);
                PropState ring = sim.State.Props[0];
                MatchRunner runner = Runner(sim, new BotInputSource(0, Tier(tier), sim.Config));
                List<SimEvent> loosened = new List<SimEvent>();
                bool took = Until(
                    runner,
                    8.0,
                    () =>
                    {
                        foreach (SimEvent simEvent in sim.State.Events)
                        {
                            if (simEvent.Kind == SimEvent.EventKind.KnockedLoose && simEvent.Credit == 0)
                            {
                                loosened.Add(simEvent);
                            }
                        }

                        return ring.Holder == 0;
                    });
                if (tier == "hard")
                {
                    Assert.That(loosened, Is.Not.Empty, "hard: its charge knocks the ring loose");
                    Assert.That(took, Is.True, "and it takes the ring");
                }
                else
                {
                    Assert.That(loosened, Is.Empty, "easy: it never charges for a ring");
                    Assert.That(ring.Holder, Is.EqualTo(1));
                }
            }
        }

        [Test]
        public void ASwimmerWithARingSwimsForAWayOutOnlyItCanReach()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Crated(
                new List<ShipProp> { TestData.Lifebuoy(Vec3.Zero) }, Sims.LowDeck(rules.ClimbReach * 0.5));
            double off = 4.0 + (rules.ColdMeter * rules.SwimSpeed * 1.6);
            foreach (bool holding in new[] { false, true })
            {
                MatchSim sim = MatchSim.Create(TestData.Config(2, TestData.Calm(), Seed, layout));
                Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, off), 0.0);
                if (holding)
                {
                    Sims.Hand(sim, 0, 0);
                }

                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                Vec2 move = Move(source.NextFrame(sim.State.Tick));
                if (holding)
                {
                    Assert.That(move.Y, Is.LessThan(0.0), "with a ring: for the deck, " + off + " m off");
                }
                else
                {
                    Assert.That(move, Is.EqualTo(Vec2.Zero), "without: nowhere it could reach");
                }
            }
        }

        /// <summary>
        /// A bot sees a ring where its view, reaction_ticks old, has it: one taken off its span
        /// since is still there to it.
        /// </summary>
        [Test]
        public void ABotSeesARingOnlyAsOldAsItsView()
        {
            BotProfile profile = Tier("normal");
            MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(Station, Span) }, GoingUnder());
            Sims.Place(sim, 0, new Vec3(-11.0, 0.0, 1.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-6.0, 0.0, -3.4), -90.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Zero, InputFrame.Grab)));
            Assert.That(sim.State.Props[0].Holder, Is.EqualTo(1), "taken");
            for (int tick = 0; tick < profile.ReactionTicks - 1; tick++)
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                Sims.Step(sim, 1);
            }

            source.Observe(sim.Snapshot(), sim.Pose());
            Vec2 move = Move(source.NextFrame(sim.State.Tick)).Normalized();
            Vec2 toward = new Vec2(Station.X + 11.0, Station.Z - 1.0).Normalized();
            Assert.That(move.Dot(toward), Is.GreaterThan(0.7), "it still walks for the ring it saw");
        }

        /// <summary>
        /// A ring cannot run into a bot in this slice (#273): a bot that dodges cargo walks on
        /// through a sliding ring's path.
        /// </summary>
        [Test]
        public void ABotDoesNotDodgeASlidingRing()
        {
            List<Vec2> walks = new List<Vec2>();
            foreach (Vec3 ringVel in new[] { Vec3.Zero, new Vec3(-4.0, 0.0, 0.0) })
            {
                MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(new Vec3(3.0, 0.0, 0.0)) }, TestData.Calm());
                Sims.Place(sim, 0, new Vec3(0.0, 0.0, -0.3), 180.0);
                Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
                sim.State.Props[0].Vel = ringVel;
                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                walks.Add(Move(source.NextFrame(sim.State.Tick)));
            }

            Assert.That(walks[1], Is.EqualTo(walks[0]), "a ring sliding at it changes nothing");
        }

        /// <summary>
        /// A hard bot charges a holder for the ring only once it would go for one: on a dry ship
        /// it leaves a holder its ring.
        /// </summary>
        [Test]
        public void AHardBotDoesNotChargeForARingOnADryShip()
        {
            MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(new Vec3(-9.0, 0.0, 0.0)) }, TestData.Calm());
            Sims.Place(sim, 0, new Vec3(-12.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-9.0, 0.0, 0.0), 180.0);
            Sims.Hand(sim, 1, 0);
            MatchRunner runner = Runner(sim, new BotInputSource(0, Tier("hard"), sim.Config));
            List<SimEvent> loosened = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.FromSeconds(6.0); tick++)
            {
                runner.Step();
                foreach (SimEvent simEvent in sim.State.Events)
                {
                    if (simEvent.Kind == SimEvent.EventKind.KnockedLoose)
                    {
                        loosened.Add(simEvent);
                    }
                }
            }

            Assert.That(loosened, Is.Empty, "no charge for a ring it does not want yet");
        }

        /// <summary>
        /// Going for a ring with a seat in its shove's reach, a bot presses Grab alone: a shove
        /// pressed with it would start its windup and leave the press to nothing.
        /// </summary>
        [Test]
        public void ABotReachingARingPressesGrabAndNotShove()
        {
            MatchSim sim = Sim(2, new List<ShipProp> { TestData.Lifebuoy(new Vec3(1.0, 0.0, 0.0)) }, GoingUnder());
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-6.7, 0.0, 0.5));
            sim.State.Props[0].Pos = new Vec3(-7.0, 0.0, 0.0);
            BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
            Assert.That(frame.IsHeld(InputFrame.Grab), Is.True, "it presses Grab");
            Assert.That(frame.IsHeld(InputFrame.Shove), Is.False, "and not Shove with it");
        }

        /// <summary>
        /// A bot never goes down toward the water for a ring: one a deck or more below where it
        /// stands, nearer the sea, it leaves where it hangs.
        /// </summary>
        [Test]
        public void ABotDoesNotGoDownADeckForARing()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario byTheHead = TestData.ScenarioOf(
                new[] { new[] { 0.0, 2.5, 4.0, 0.0 }, new[] { 10.0, 2.5, 8.0, 0.0 } });
            MatchSim sim = MatchSim.Create(TestData.Config(2, byTheHead, Seed, layout));
            BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
            Sims.Place(sim, 0, new Vec3(-2.0, 2.5, 2.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            source.Observe(sim.Snapshot(), sim.Pose());
            source.NextFrame(sim.State.Tick);
            BotProps props = (BotProps)typeof(BotBrain)
                .GetField("_props", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(source.Brain)!;
            Assert.That(props.Buoy, Is.EqualTo(-1), "the main deck's rings are below the boat deck");
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_steady.gd: Steady (#307, #316): every shove a
    /// seat that took it takes, quick or charged, from any side and without bracing, sends it
    /// at its kind's share of the knockback — three quarters as shipped (BonusRulesTests holds
    /// the data to it) — before a brace takes its own share off. Nothing else that knocks a
    /// body about is touched: a crate, a falling funnel and a body bowling it over send it as
    /// they send anyone.
    /// </summary>
    public class SteadyTests
    {
        /// <summary>
        /// A match of so many seats on a layout — the flat deck when none is given — played
        /// with Steady, seat 0 with one when steady says so.
        /// </summary>
        private static MatchSim Sim(bool steady, int seats = 2, ShipLayout? layout = null)
        {
            return Sims.KindSim(TestData.Steady(), steady, seats, layout ?? TestData.Layout("flat_deck"));
        }

        /// <summary>
        /// Seat 1 at the origin facing the bow, and seat 0 — Steady when steady says so —
        /// within its reach in front of it, facing a way: toward it, or away.
        /// </summary>
        private static MatchSim Duel(bool steady, double facingDeg = 180.0)
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sim(steady);
            Sims.Place(sim, 1, Vec3.Zero, 0.0);
            Sims.Place(sim, 0, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), facingDeg);
            return sim;
        }

        /// <summary>
        /// How fast seat 1's shove sends seat 0 in a sim — a tap, or held to a full charge
        /// when charged says so — seat 0 sending an answer every tick; as the hit-stop
        /// holds it back.
        /// </summary>
        private static double Sent(MatchSim sim, bool charged, InputFrame answer)
        {
            BrawlRules rules = TestData.Rules();
            int held = charged ? Ticks.FromSeconds(rules.ChargeFull) : 1;
            int then = Ticks.FromSeconds(rules.ShoveWindup);
            Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Zero, InputFrame.Shove), answer), held);
            Sims.Step(sim, Sims.Frames(Sims.Frame(1), answer), then);
            Assert.That(sim.State.Seats[0].LastHitBy, Is.EqualTo(1), "the shove landed");
            return Sims.Sent(sim.State.Seats[0]).Length();
        }

        /// <summary>
        /// A quick shove and a full charge each send a Steady seat at its kind's share of what they
        /// send a seat without it — facing the shover or turned away — and stagger it all the same.
        /// </summary>
        [Test]
        public void ASteadySeatTakesItsShareOfAQuickShoveAndAChargedOne()
        {
            BrawlRules rules = TestData.Rules();
            double kindShare = TestData.Steady().KnockbackShare;
            Assert.That(kindShare, Is.LessThan(1.0), "Steady takes less than a whole shove");
            foreach (bool charged in new[] { false, true })
            {
                double whole = charged ? rules.ChargedKnockback : rules.Knockback;
                foreach (double facing in new[] { 180.0, 0.0 })
                {
                    foreach (bool steady in new[] { false, true })
                    {
                        MatchSim sim = Duel(steady, facing);
                        string what = "charged " + charged + ", facing " + facing + ", Steady " + steady;
                        double share = steady ? kindShare : 1.0;
                        double sent = Sent(sim, charged, Sims.Frame(0));
                        Assert.That(sent, Is.EqualTo(whole * share).Within(0.0001), what);
                        Assert.That(sim.State.Seats[0].IsStaggered(), Is.True, what + ": staggered");
                    }
                }
            }
        }

        /// <summary>
        /// A front brace takes its own share off what Steady leaves of a quick shove: a braced
        /// Steady seat is sent at the knockback times both shares, and keeps its feet.
        /// </summary>
        [Test]
        public void ABraceTakesItsShareOffWhatSteadyLeaves()
        {
            BrawlRules rules = TestData.Rules();
            double braced = 1.0 - rules.BraceReduction;
            foreach (bool steady in new[] { false, true })
            {
                MatchSim sim = Duel(steady);
                double sent = Sent(sim, false, Sims.Frame(0, Vec2.Zero, InputFrame.Brace));
                double share = steady ? TestData.Steady().KnockbackShare : 1.0;
                Assert.That(sent, Is.EqualTo(rules.Knockback * share * braced).Within(0.0001), "Steady " + steady);
                PlayerState target = sim.State.Seats[0];
                Assert.That(target.IsStaggered(), Is.False, "Steady " + steady + ": the brace keeps its feet");
                Assert.That(target.Bracing, Is.True, "Steady " + steady + ": and stays planted");
            }
        }

        /// <summary>A crate running into a Steady seat knocks it on exactly as it knocks a seat without it.</summary>
        [Test]
        public void ACrateKnocksASteadySeatOnAsItKnocksAnyone()
        {
            List<Vec2> sent = new List<Vec2>();
            foreach (bool steady in new[] { false, true })
            {
                List<ShipProp> crates = new List<ShipProp> { TestData.Crate(new Vec3(0.0, 0.0, -1.0)) };
                MatchSim sim = Sim(steady, 1, TestData.Crated(crates));
                Sims.Place(sim, 0, new Vec3(0.0, 0.0, 0.5));
                sim.State.Props[0].Vel = new Vec3(0.0, 0.0, 4.0);
                bool hit = false;
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    foreach (SimEvent simEvent in Sims.Step(sim))
                    {
                        hit = hit || simEvent.Kind == SimEvent.EventKind.PropHit;
                    }

                    if (hit)
                    {
                        break;
                    }
                }

                Assert.That(hit, Is.True, "Steady " + steady + ": the crate runs into it");
                Assert.That(sim.State.Seats[0].IsStaggered(), Is.True, "Steady " + steady + ": staggered");
                sent.Add(Sims.Sent(sim.State.Seats[0]));
            }

            Assert.That(sent[0].Length(), Is.GreaterThan(0.0), "knocked on");
            Assert.That(sent[1], Is.EqualTo(sent[0]), "Steady or not, the same");
        }

        /// <summary>
        /// A funnel coming down across a Steady seat knocks it out of its strip at the whole
        /// struck_knockback, as it knocks anyone.
        /// </summary>
        [Test]
        public void AFallingFunnelKnocksASteadySeatDownAsItKnocksAnyone()
        {
            BrawlRules rules = TestData.Rules();
            foreach (bool steady in new[] { false, true })
            {
                MatchSim sim = Sim(steady, 1);
                Sims.Place(sim, 0, new Vec3(2.0, 0.0, 0.3));
                ShipFitting funnel = new ShipFitting();
                funnel.Kind = ShipFitting.FittingKind.Funnel;
                funnel.Name = "funnel";
                funnel.Height = 5.0;
                funnel.Radius = 0.5;
                int lands = sim.State.Tick + 1;
                ShipPose pose = TestData.CopyOf(sim.Pose());
                pose.Falls = new List<FunnelFall> { new FunnelFall(funnel, new Vec2(1.0, 0.0), -60, -30, lands) };
                HeldPose.Hold(sim, pose);
                bool struck = false;
                foreach (SimEvent simEvent in Sims.Step(sim, 2))
                {
                    struck = struck || (simEvent.Kind == SimEvent.EventKind.KnockedDown && simEvent.Seat == 0);
                }

                Assert.That(struck, Is.True, "Steady " + steady + ": knocked down");
                Vec2 sent = Sims.Sent(sim.State.Seats[0]);
                Vec2 whole = new Vec2(0.0, rules.StruckKnockback);
                Assert.That(sent.DistanceTo(whole), Is.EqualTo(0.0).Within(0.0001), "Steady " + steady + ": the whole");
            }
        }

        /// <summary>
        /// A staggered body running into a Steady seat bowls it over as it bowls anyone, and it
        /// goes on exactly as fast.
        /// </summary>
        [Test]
        public void ABodyBowlingIntoASteadySeatSendsItOnAsItSendsAnyone()
        {
            BrawlRules rules = TestData.Rules();
            List<Vec2> sent = new List<Vec2>();
            foreach (bool steady in new[] { false, true })
            {
                MatchSim sim = Sim(steady);
                Sims.Place(sim, 0, new Vec3(-5.0 + (rules.BodyRadius * 2.0) + 0.05, 0.0, 0.0));
                Sims.Place(sim, 1, new Vec3(-5.0, 0.0, 0.0));
                sim.State.Seats[1].Vel = new Vec3(6.0, 0.0, 0.0);
                sim.State.Seats[1].StaggerTicks = Ticks.FromSeconds(rules.Stagger);
                bool bowled = false;
                foreach (SimEvent simEvent in Sims.Step(sim))
                {
                    bowled = bowled || (simEvent.Kind == SimEvent.EventKind.Bowled && simEvent.Seat == 0);
                }

                Assert.That(bowled, Is.True, "Steady " + steady + ": bowled over");
                sent.Add(Sims.Sent(sim.State.Seats[0]));
            }

            Assert.That(sent[0].X, Is.GreaterThan(0.0), "sent on");
            Assert.That(sent[1], Is.EqualTo(sent[0]), "Steady or not, the same");
        }
    }
}

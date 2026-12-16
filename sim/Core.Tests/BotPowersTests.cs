using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Bots using the passive powers of the Rust game's ADR 0109 (its ADR 0111; its
    /// tests/bot_powers.rs): a kick from Brace held, a pull from the water, a tackle at a sprint.
    /// </summary>
    [Category("Bots")]
    public class BotPowersTests
    {
        private static BotProfile Fighter()
        {
            BotProfile profile = TestData.GoesAtAnyone(TestData.Bot("normal"));
            profile.MistakeRate = 0.0;
            profile.SparMarginM = 0.0;
            return profile;
        }

        /// <summary>A match of two on a layout played with a kind alone, seat 0 — the bot — holding so many.</summary>
        private static MatchSim Holding(BonusKind kind, int copies, ShipLayout layout)
        {
            BonusRules rules = TestData.BonusRulesOf(600.0, 45.0, 0.0, new List<BonusKind> { kind });
            MatchSim sim = Sims.BonusSim(rules, 2, layout);
            List<int> held = new List<int>();
            for (int copy = 0; copy < copies; copy++)
            {
                held.Add(0);
            }

            sim.State.Seats[0].Bonuses = held;
            return sim;
        }

        /// <summary>A bot playing seat 0 of a match, every other seat sending nothing.</summary>
        private sealed class BotMatch
        {
            public readonly MatchSim Sim;
            private readonly BotInputSource _bot;

            public BotMatch(MatchSim sim, BotProfile profile)
            {
                Sim = sim;
                _bot = new BotInputSource(0, profile, sim.Config);
                _bot.Observe(sim.Snapshot(), sim.Pose());
            }

            /// <summary>One tick: the bot's frame, the match stepped, the bot shown it; its events.</summary>
            public List<SimEvent> Step()
            {
                if (Sim.IsOver())
                {
                    return new List<SimEvent>();
                }

                InputFrame?[] frames = new InputFrame?[Sim.Config.Seats];
                frames[0] = _bot.NextFrame(Sim.State.Tick);
                List<SimEvent> events = Sim.Step(frames);
                _bot.Observe(Sim.Snapshot(), Sim.Pose());
                return events;
            }

            public void Run(int ticks)
            {
                for (int tick = 0; tick < ticks; tick++)
                {
                    Step();
                }
            }
        }

        /// <summary>Brace held from the press till it lands makes the shove a kick.</summary>
        [Test]
        public void ABotHoldingBraceKickKicks()
        {
            foreach (int copies in new[] { 1, 0 })
            {
                MatchSim sim = Holding(TestData.BonusKindNamed("brace_kick"), copies, TestData.Layout("flat_deck"));
                Sims.Place(sim, 0, Vec3.Zero, 0.0);
                Sims.Place(sim, 1, new Vec3(1.2, 0.0, 0.0), 180.0);
                BotMatch duel = new BotMatch(sim, Fighter());
                int kicks = 0;
                int landed = 0;
                for (int tick = 0; tick < Ticks.Rate * 4; tick++)
                {
                    List<SimEvent> events = duel.Step();
                    kicks += Sims.Of(events, SimEvent.EventKind.Kicked).Count;
                    landed += Sims.Of(events, SimEvent.EventKind.ShoveLanded).Count;
                    if (landed > 0)
                    {
                        break;
                    }
                }

                Assert.That(landed, Is.GreaterThan(0), copies + ": it shoves");
                Assert.That(kicks > 0, Is.EqualTo(copies > 0), copies + ": a kick with one");
            }
        }

        [Test]
        public void ASwimmingBotHoldingUndertowPullsASeatIn()
        {
            BrawlRules rules = TestData.Rules();
            foreach (int copies in new[] { 1, 0 })
            {
                MatchSim sim = Holding(TestData.BonusKindNamed("undertow"), copies, Sims.LowDeck(0.8));
                Vec2 gap = Sims.RailGap(4.0);
                Sims.Swim(sim, 0, new Vec3(gap.X, 0.0, 4.0 + rules.BodyRadius + 0.3), 90.0);
                Sims.Place(sim, 1, new Vec3(gap.X, 0.0, 4.0 - rules.BodyRadius - 0.05), -90.0);
                BotMatch duel = new BotMatch(sim, Fighter());
                int pulled = 0;
                int shoves = 0;
                for (int tick = 0; tick < Ticks.Rate * 2; tick++)
                {
                    List<SimEvent> events = duel.Step();
                    pulled += Sims.Of(events, SimEvent.EventKind.PulledIn).Count;
                    if (duel.Sim.State.Seats[0].Action != PlayerState.PlayerAction.Idle)
                    {
                        shoves += 1;
                    }

                    if (pulled > 0)
                    {
                        duel.Run(Ticks.Rate / 2);
                        break;
                    }
                }

                if (copies > 0)
                {
                    Assert.That(pulled, Is.EqualTo(1), "pulled in");
                    Assert.That(duel.Sim.State.Seats[1].Body, Is.Not.EqualTo(PlayerState.PlayerBody.Grounded));
                }
                else
                {
                    Assert.That(shoves, Is.EqualTo(0), "nothing thrown from the water");
                }
            }
        }

        /// <summary>Two Sprints put its hunt past the tackle's pace.</summary>
        [Test]
        public void ASprintingTacklerRunsThroughItsMark()
        {
            List<BonusKind> kinds = new List<BonusKind>
            {
                TestData.BonusKindNamed("sprint"), TestData.BonusKindNamed("slide_tackle"),
            };
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0, 45.0, 0.0, kinds), 2, TestData.Layout("flat_deck"));
            sim.State.Seats[0].Bonuses = new List<int> { 0, 0, 1 };
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 0.0), 180.0);
            BotMatch duel = new BotMatch(sim, Fighter());
            int tackled = 0;
            int shoves = 0;
            for (int tick = 0; tick < Ticks.Rate * 4; tick++)
            {
                List<SimEvent> events = duel.Step();
                tackled += Sims.Of(events, SimEvent.EventKind.Tackled).Count;
                if (duel.Sim.State.Seats[0].Action != PlayerState.PlayerAction.Idle)
                {
                    shoves += 1;
                }

                if (tackled > 0)
                {
                    break;
                }
            }

            Assert.That(tackled, Is.EqualTo(1), "tackled");
            Assert.That(shoves, Is.EqualTo(0), "no shove");
        }
    }
}

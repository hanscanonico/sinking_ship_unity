using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_swim.gd: where a bot in the sea swims
    /// (BotSwim): out of a flooded room by the walk graph's way to dry ground when no way out
    /// stands in sight.
    /// </summary>
    [Category("Bots")]
    public class BotSwimTests
    {
        private const long Seed = 1701;

        /// <summary>
        /// Settled by the head, the lower deck under the sea and the main deck still dry: a
        /// bot shoved down the aft stair into the flooded corridor swims back to the stair it
        /// came down and up it, before the cold takes it. No climb out stands within a swim of
        /// where it is, so the way out is the walk graph's: along the corridor and up the stair.
        /// </summary>
        [Test]
        public void ASwimmerInAFloodedCorridorSwimsOutUpTheStair()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            SinkScenario settled = TestData.ScenarioOf(new[] { new[] { 0.0, 2.4, 5.0, -1.7 } });
            MatchSim sim = MatchSim.Create(TestData.Config(2, settled, Seed, layout));
            Sims.Place(sim, 1, new Vec3(-17.0, 1.2, 0.0));
            Sims.Swim(sim, 0, new Vec3(-9.0, 0.0, -0.17), 0.0);
            PlayerState swimmer = sim.State.Seats[0];
            double reach = swimmer.Cold * rules.SwimSpeed;
            Assert.That(
                sim.Surfaces.NearestClimb(swimmer.Pos, sim.Pose(), rules, reach, rules.ClimbReach),
                Is.Null,
                "no way out in sight");
            BotInputSource bot = new BotInputSource(0, TestData.Bot(), sim.Config);
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { bot, new InputSource() });
            bool dry = false;
            for (int tick = 0; tick < Ticks.FromSeconds(rules.ColdMeter + 1.0); tick++)
            {
                runner.Step();
                if (swimmer.Body == PlayerState.PlayerBody.Grounded && swimmer.Pos.Y >= 0.0)
                {
                    dry = true;
                    break;
                }
            }

            Assert.That(swimmer.IsOut(), Is.False, "the cold did not take it");
            Assert.That(dry, Is.True, "it stood on the main deck: at " + swimmer.Pos);
        }

        /// <summary>
        /// The sea 2.4 m over her main deck, the deckhouse's rooms flooded over their door
        /// lintels, each holding the air between them and its ceiling (SH29): a bot afloat in the
        /// saloon's pocket, with nothing to climb onto there, waits — its cold coming at the
        /// pocket's rate — until its meter is down to what the swim out to the boat deck costs,
        /// then ducks out under the door's lintel and climbs onto dry footing before the cold
        /// takes it (§5b.3, Q22).
        /// </summary>
        [Test]
        public void BotWaitsInAPocketThenSwimsOn()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            MatchSim sim = MatchSim.Create(TestData.Config(2, null, Seed, layout));
            Dictionary<string, double[]> rooms = new Dictionary<string, double[]>();
            foreach (string room in new[] { "deckhouse_hall", "saloon", "deckhouse_cabins" })
            {
                rooms[room] = new[] { 2.25, 0.15 };
            }

            // The engine room, open to the main deck by the inner stair, full to the sea's level:
            // held dry, its cell now reaching down to the stokehold's floor (#74) leaves its
            // galleries a dry room under the sea, and the nearest dry ground a swim down a
            // drowned stair rather than out to the boat deck. So with the lower deck's cells open
            // to it through the bulkheads' open watertight doors, the aft cabins' and the hold's:
            // held dry, the cabin corridor is a dry room a door past the stair's foot.
            foreach (string room in new[] { "engine_room", "aft_cabins", "hold" })
            {
                rooms[room] = new[] { 2.4 };
            }

            HeldPose.Hold(sim, HeldPose.Flooded(layout, 2.4, rooms));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            Sims.Swim(sim, 0, new Vec3(1.5, 0.0, 1.5));
            PlayerState swimmer = sim.State.Seats[0];

            // Afloat under the ceiling, its head in the air.
            swimmer.Pos = swimmer.Pos.WithY(0.79).Held();
            int saloon = layout.Structure!.CellNamed("saloon");
            BotInputSource bot = new BotInputSource(0, TestData.Bot(), sim.Config);
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { bot, new InputSource() });
            int waited = 0;
            double leftWith = -1.0;
            for (int tick = 0; tick < Ticks.FromSeconds(rules.ColdMeter / rules.PocketColdRate); tick++)
            {
                runner.Step();
                Vec3 head = swimmer.Pos + (Vec3.Up * rules.HeadHeight());
                bool inSaloon = sim.Pose().InPocket(head) && sim.Pose().CellAt(head) == saloon;
                if (inSaloon && leftWith < 0.0)
                {
                    waited += 1;
                }
                else if (leftWith < 0.0)
                {
                    leftWith = swimmer.Cold;
                }

                if (swimmer.Body == PlayerState.PlayerBody.Grounded || swimmer.IsOut())
                {
                    break;
                }
            }

            double waitedS = waited * Ticks.SecondsPerTick;
            Assert.That(
                waitedS, Is.GreaterThan(rules.ColdMeter), "it waited in the pocket past a whole meter: " + waitedS + " s");
            Assert.That(leftWith, Is.InRange(0.0, rules.ColdMeter * 0.75), "and left with its meter down");
            Assert.That(swimmer.IsOut(), Is.False, "the cold did not take it");
            Assert.That(
                swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "it climbed out: at " + swimmer.Pos);
            Assert.That(swimmer.Pos.Y, Is.GreaterThanOrEqualTo(2.4), "onto dry footing over the sea");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_search.gd: down to the last seats with none
    /// of them in sight, a bot goes looking (#737): a seat hiding below decks is found, not left
    /// to win by standing still.
    /// </summary>
    [Category("Bots")]
    public class BotSearchTests
    {
        /// <summary>
        /// The steamer level, the two last seats: the normal bot on her boat deck and a seat idle
        /// in the forward starboard cabin below, out of its sight and hearing. The bot comes
        /// for it within a minute and a half.
        /// </summary>
        [Test]
        public void TheLastBotFindsASeatHidingBelowDecks()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario level = TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 } });
            MatchSim sim = Sims.Sim(2, level, layout);
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            Sims.Place(sim, 1, new Vec3(-5.2, -2.6, 1.5));
            BotInputSource source = new BotInputSource(0, TestData.Bot(), sim.Config);
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { source, new InputSource() });
            int foundAt = -1;
            for (int tick = 0; tick < 90 * Ticks.Rate; tick++)
            {
                runner.Step();
                if (source.Brain.Target == 1)
                {
                    foundAt = tick;
                    break;
                }
            }

            Assert.That(foundAt, Is.Not.EqualTo(-1), "it found the hider: the bot ended at " + sim.State.Seats[0].Pos);
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_replans.gd: a bot counts every fresh search
    /// of the walk graph it takes because it strayed off the route it had: on its way, none.
    /// </summary>
    [Category("Bots")]
    public class BotReplansTests
    {
        [Test]
        public void ABotPutOffItsRouteSearchesAFreshOne()
        {
            // Abaft the deckhouse, its target on the bridge: on its way, its route stands; set
            // down where the route does not go, it searches the walk graph afresh — and counts it.
            ShipLayout layout = TestData.Layout("steamer");
            int bridge = TestData.PlatformNamed(layout, "bridge");
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, new Vec3(-10.5, 0.0, 2.5));
            Sims.Place(sim, 1, new Vec3(-2.5, layout.Platforms[bridge].Height, 0.0));
            BotProfile steady = TestData.Bot().Copy();
            steady.MistakeRate = 0.0;
            BotInputSource bot = new BotInputSource(0, steady, sim.Config);
            BotBrain brain = bot.Brain;
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { bot, new InputSource() });
            runner.Run(Ticks.FromSeconds(1.0));
            int onRoute = brain.Replans();
            runner.Run(Ticks.FromSeconds(1.0));
            Assert.That(brain.Replans(), Is.EqualTo(onRoute), "on its way: no fresh search");
            Sims.Place(sim, 0, new Vec3(-17.0, 1.2, 0.0));
            runner.Run(Ticks.FromSeconds(1.0));
            Assert.That(brain.Replans(), Is.GreaterThan(onRoute), "put off its route: a fresh search");
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_trapped.gd: a bot below deck whose every dry
    /// way out has gone under: it wades out through the shallowest water rather than stand
    /// pinned until the sea takes it.
    /// </summary>
    [Category("Bots")]
    public class BotTrappedTests
    {
        /// <summary>
        /// Settled a metre, trimmed two degrees bow up: the engine room's floor is a hand under
        /// the sea, its doorways and stair foot with it, while the forward hold's middle and
        /// the stair out of it stand dry. A bot in the narrow strip of the engine room by the
        /// hold's bulkhead — the room's every way out wet, so nothing it may walk to stands
        /// higher than where it is — wades through the doorway into the hold and climbs on out
        /// of it to the main deck (seed 21's seat 7, pinned at the bulkhead until it drowned).
        /// </summary>
        [Test]
        public void ABotTrappedBelowDeckWadesOut()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario settled = TestData.ScenarioOf(new[] { new[] { 0.0, 1.04, -2.0, 0.0 } });
            MatchSim sim = Sims.Sim(2, settled, layout);
            Sims.Place(sim, 0, new Vec3(3.5, -2.6, 2.4));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));
            WalkGraph graph = new WalkGraph(layout, sim.Surfaces, TestData.Rules());
            int start = graph.ZoneAt(sim.State.Seats[0].Pos, sim.State.Seats[0].Surface);
            ShipPose pose = sim.Pose();
            WalkSearch found = graph.Search(sim.State.Seats[0].Pos, sim.State.Seats[0].Surface, pose);
            Assert.That(graph.HighestIn(found, pose), Is.EqualTo(start), "no dry way leads anywhere higher");
            BotInputSource source = new BotInputSource(0, TestData.Bot(), sim.Config);
            MatchRunner runner = new MatchRunner(sim, new List<InputSource> { source, new InputSource() });
            PlayerState bot = sim.State.Seats[0];
            double highest = double.NegativeInfinity;
            for (int tick = 0; tick < 15 * Ticks.Rate; tick++)
            {
                runner.Step();
                if (bot.IsOut())
                {
                    break;
                }

                highest = System.Math.Max(highest, bot.Pos.Y);
                if (highest >= 0.0 && !sim.Surfaces.IsRamp(bot.Surface))
                {
                    break;
                }
            }

            Assert.That(bot.IsOut(), Is.False, "it was not taken by the sea");
            Assert.That(highest, Is.GreaterThanOrEqualTo(0.0), "it got up to the main deck: at " + bot.Pos);
        }
    }
}

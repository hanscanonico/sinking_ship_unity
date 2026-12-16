using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_bonuses.gd: bots and bonuses (#307, #315),
    /// each bot behind its delayed view (D10): a bot goes below decks for a bonus worth more to
    /// it than its own, down toward the water by design, while its tier's range and margin hold
    /// — the water as it stands now, never as the timeline has it next — and takes it with a
    /// Grab press; it drops one gone, or once the water comes within its margin; in the sea it
    /// counts the spare meter its Double life gives it, unspent, as more time; and on a listing
    /// deck its footing reads its own grip angle, Sure footing's when it has one.
    /// </summary>
    [Category("Brains")]
    public class BotBonusesTests
    {
        /// <summary>
        /// Where on the steamer's main deck a bot sets out from: a walk of 13 m from her cabin
        /// corridor's bonus spot, down the stair aft of her deckhouse, every step of it 0.8 m or
        /// more above the sea while she floats as built.
        /// </summary>
        private static readonly Vec3 MainDeck = new Vec3(-12.0, 0.0, 3.5);

        /// <summary>Where the other two seats stand meanwhile, on her main deck well forward of the bot.</summary>
        private static readonly Vec3 Aside = new Vec3(4.0, 0.0, 4.2);

        /// <summary>Where on the flat deck a bot stands a metre in from her starboard edge.</summary>
        private static readonly Vec3 EdgeBy = new Vec3(0.0, 0.0, 3.0);

        /// <summary>
        /// The Titanic's bonus spot in a six-berth third-class room on her G deck, aft, 11 m under
        /// the middle of her steering gear room on the poop: where a bot there sets out from.
        /// </summary>
        private static readonly Vec3 GDeckCabin = new Vec3(-120.5531, -11.0, -0.7937);
        private static readonly Vec3 SteeringGear = new Vec3(-124.9063, 0.0, -0.0625);

        /// <summary>
        /// The Titanic's bonus spot in a two-berth third-class room on her G deck, aft of O, through
        /// the passage that holds the foot of the stair down from F deck and, beside it, the head of
        /// the stair on down to her after hold (#491).
        /// </summary>
        private static readonly Vec3 GDeckTwoBerth = new Vec3(-116.8438, -11.0, 0.0);

        /// <summary>
        /// Where in the Titanic's second-class dining saloon on D deck a bot sets out from for the
        /// CO2 evaporator room, two decks down, whose area runs past her cells at her shell.
        /// </summary>
        private static readonly Vec3 DiningSaloon = new Vec3(-70.54295, -3.1875, -8.19375);

        /// <summary>
        /// The Titanic's firemen's passage on her tank top, forward of boiler room 6: its bonus spot,
        /// and a point just aft of the head of the manhole ladder down to No. 3 hold's double bottom,
        /// which opens in the middle of its floor from x 71.76 to 73.76, railed along its sides.
        /// </summary>
        private static readonly Vec3 FiremensPassage = new Vec3(85.6727, -18.1875, 0.2188);
        private static readonly Vec3 AftOfTheManhole = new Vec3(71.2, -18.1875, -0.05);

        private static BotProfile Tier(string tier)
        {
            BotProfile profile = TestData.Bot(tier).Copy();
            profile.MistakeRate = 0.0;
            return profile;
        }

        /// <summary>
        /// A match of three on the steamer, played with Double life and none of the plan's coming,
        /// sunk as a sinking has her — floating as built when none is given — seats 1 and 2
        /// standing Aside: three in, the bot is not down to its last rivals, whom it hunts hard
        /// (hunt_at_seats).
        /// </summary>
        private static MatchSim Steamer(SinkScenario? sinking = null)
        {
            BonusRules rules = TestData.BonusRulesOf(600.0);
            SinkScenario calm = sinking ?? TestData.Calm();
            MatchSim sim = Sims.BonusSim(rules, 3, TestData.Layout("steamer"), calm);
            Sims.Place(sim, 1, Aside);
            Sims.Place(sim, 2, Aside + new Vec3(2.0, 0.0, 0.0));
            return sim;
        }

        /// <summary>
        /// BelowDecks' hold drawn out to 75 m long, from far aft of the flat deck to her fore end,
        /// its bonus spot at its fore end: room enough to stand any tier's range off it. A bot in it
        /// has nowhere to go but the hold, its floor 1 m over the sea while she floats as built.
        /// </summary>
        private static ShipLayout LongHold()
        {
            ShipLayout layout = TestData.BelowDecks();
            layout.Rooms[0].Area = new Rect2(-60.0, -3.0, 75.0, 6.0);
            layout.Platforms[layout.Platforms.Count - 1].Area = layout.Rooms[0].Area;
            layout.BonusSpots[0].Point = new Vec3(14.0, TestData.HoldFloor, 0.0);
            return layout;
        }

        /// <summary>
        /// A match of three on a layout — LongHold when none is given — played with some rules —
        /// Double life alone when none are given, none of the plan's coming — the sea so many
        /// metres up her, a bonus of the rules' first kind at the hold's spot and the other seats
        /// out of sight and earshot on the deck over it.
        /// </summary>
        private static MatchSim InTheHold(double sink = 0.0, BonusRules? rules = null, ShipLayout? layout = null)
        {
            BonusRules playing = rules ?? TestData.BonusRulesOf(600.0);
            SinkScenario sea = TestData.ScenarioOf(new[] { new[] { 0.0, sink, 0.0, 0.0 } });
            MatchSim sim = Sims.BonusSim(playing, 3, layout ?? LongHold(), sea);
            Sims.BringAboard(sim, 0);
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 0.0));
            Sims.Place(sim, 2, new Vec3(-12.0, 0.0, 2.0));
            return sim;
        }

        /// <summary>
        /// Bonus rules of Double life, kind 0, and Plain, kind 1 (TestData.PlainKind) — a kind
        /// no tier values — none of the plan's coming.
        /// </summary>
        private static BonusRules TwoKinds()
        {
            List<BonusKind> kinds = new List<BonusKind> { TestData.DoubleLife(), TestData.PlainKind() };
            return TestData.BonusRulesOf(600.0, 45.0, 0.0, kinds);
        }

        /// <summary>A ship's shipped sinking with no hit: as she floats before any, and so for good.</summary>
        private static SinkScenario Unstruck(string scenario = "steamer_open_sea")
        {
            SinkScenario sinking = TestData.Scenario(scenario).Copy();
            sinking.Hit = null;
            sinking.ExplicitHit = null;
            return sinking;
        }

        private static bool Going(BotInputSource source)
        {
            return source.Brain.Does == BotBrain.Intent.TakeBonus;
        }

        /// <summary>
        /// Whether a profile's bot, seat 0 of a sim placed at a point, goes for a
        /// bonus at its first think.
        /// </summary>
        private static bool Goes(MatchSim sim, BotProfile profile, Vec3 at)
        {
            Sims.Place(sim, 0, at);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            source.NextFrame(sim.State.Tick);
            return Going(source);
        }

        /// <summary>The index of a sim's bonus spot in the room of a name.</summary>
        private static int SpotIn(MatchSim sim, string room)
        {
            ShipLayout layout = sim.Config.Ship;
            for (int index = 0; index < layout.BonusSpots.Count; index++)
            {
                if (layout.Rooms[layout.BonusSpots[index].Room].Name == room)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>The index of a sim's bonus spot at a point.</summary>
        private static int SpotAt(MatchSim sim, Vec3 point)
        {
            List<ShipBonusSpot> spots = sim.Config.Ship.BonusSpots;
            for (int index = 0; index < spots.Count; index++)
            {
                Vec3 at = spots[index].Point;
                if (SimMath.IsEqualApprox(at.X, point.X)
                    && SimMath.IsEqualApprox(at.Y, point.Y)
                    && SimMath.IsEqualApprox(at.Z, point.Z))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>A bot plays seat 0 of a sim; every other seat stands where it is.</summary>
        private static MatchRunner Runner(MatchSim sim, InputSource bot)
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

        /// <summary>
        /// A bot on the steamer's main deck goes down the stair to her cabin corridor for the
        /// Double life lying there — a room it cannot see into: the feed has told every player
        /// — and takes it with a Grab press, used up at once.
        /// </summary>
        [Test]
        public void ABotGoesBelowDecksForABonusAndTakesIt()
        {
            MatchSim sim = Steamer();
            Sims.BringAboard(sim, SpotIn(sim, "cabin corridor"));
            Sims.Place(sim, 0, MainDeck, 0.0);
            PlayerState bot = sim.State.Seats[0];
            MatchRunner runner = Runner(sim, new BotInputSource(0, Tier("normal"), sim.Config));
            bool took = Until(runner, 20.0, () => bot.Bonuses.Count > 0);
            Assert.That(took, Is.True, "it went down and took it: at " + bot.Pos);
            Assert.That(bot.Bonuses, Is.EqualTo(new List<int> { 0 }), "its bonus is Double life");
            Assert.That(sim.State.Bonuses, Is.Empty, "gone from aboard");
        }

        /// <summary>
        /// A bot sets out for a bonus while the floor it lies on and every step of its way there
        /// stand its margin above the water as the water stands then — the sea coming up her a
        /// second later, which nothing it sees tells it — and gives the bonus up once the water
        /// comes within that margin, its room still dry and the bonus still aboard.
        /// </summary>
        [Test]
        public void ABotGivesABonusUpOnceTheWaterComesWithinItsMargin()
        {
            BotProfile profile = Tier("normal");
            MatchSim sim = Steamer();
            int spot = SpotIn(sim, "cabin corridor");
            double floor = sim.Pose().AboveWater(sim.Config.Ship.BonusSpots[spot].Point);

            // From 1 s to 1.5 s the sea comes up her to put the corridor's floor, the lowest of the
            // way, a little within the bot's margin; then it stays.
            double rise = floor - (profile.BonusMarginM - 0.05);
            double[][] rows =
            {
                new[] { 0.0, 0.0, 0.0, 0.0 },
                new[] { 1.0, 0.0, 0.0, 0.0 },
                new[] { 1.5, rise, 0.0, 0.0 },
                new[] { 600.0, rise, 0.0, 0.0 },
            };
            sim = Steamer(TestData.ScenarioOf(rows));
            Sims.BringAboard(sim, spot);
            Sims.Place(sim, 0, MainDeck, 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            MatchRunner runner = Runner(sim, source);
            Assert.That(Until(runner, 1.0, () => Going(source)), Is.True, "it set out, the water clear of its margin");
            bool took = Until(runner, 15.0, () => sim.State.Seats[0].Bonuses.Count > 0);
            Assert.That(took, Is.False, "it gave the bonus up once the water came within its margin");
            Assert.That(Going(source), Is.False, "and goes for it no more");
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "the bonus still aboard, its room dry");
        }

        /// <summary>
        /// The lowest point of its way counts as the bonus's floor does: from her engine room on
        /// her lower deck, a bot leaves the Double life in her port side passage — 1.6 m higher,
        /// well clear of the sea — where once the sea is up her far enough to put the lower deck
        /// within its margin; with the lower deck clear of it, it goes.
        /// </summary>
        [Test]
        public void ABotHeedsTheLowestPointOfItsWayToABonus()
        {
            BotProfile profile = Tier("normal");
            profile.BonusRangeM = 40.0;
            Vec3 lowerDeck = new Vec3(-2.0, -2.6, -3.2);
            MatchSim probe = Steamer();
            double clear = probe.Pose().AboveWater(lowerDeck);
            (double Sea, bool Goes)[] cases = { (clear - profile.BonusMarginM + 0.05, false), (0.0, true) };
            foreach ((double sea, bool goes) in cases)
            {
                MatchSim sim = Steamer(TestData.ScenarioOf(new[] { new[] { 0.0, sea, 0.0, 0.0 } }));
                int spot = SpotIn(sim, "port side passage");
                Sims.BringAboard(sim, spot);
                Sims.Place(sim, 0, lowerDeck, 0.0);
                double passage = sim.Pose().AboveWater(sim.Config.Ship.BonusSpots[spot].Point);
                Assert.That(passage, Is.GreaterThan(profile.BonusMarginM + 1.0), "the passage's floor stands well clear");
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                source.NextFrame(sim.State.Tick);
                Assert.That(Going(source), Is.EqualTo(goes), "the sea " + sea + " m up her");
            }
        }

        /// <summary>
        /// The floor of every room on its way counts too, by its lowest corner, as the bot's climb
        /// reads a floor: listed 4° to port, her engine room — on the way from her deckhouse hall
        /// down to her cabin corridor — has its port side within the bot's margin of the water while
        /// its doorways and the corridor stand clear of it, and the bot stays; upright, it goes.
        /// </summary>
        [Test]
        public void ABotHeedsTheFloorOfEveryRoomOnItsWay()
        {
            BotProfile profile = Tier("normal");
            profile.BonusMarginM = 0.75;
            Vec3 hall = new Vec3(-2.5, 0.0, 2.2);
            (double Heel, bool Goes)[] cases = { (-4.0, false), (0.0, true) };
            foreach ((double heel, bool goes) in cases)
            {
                MatchSim sim = Steamer(TestData.ScenarioOf(new[] { new[] { 0.0, -0.1, 0.0, heel } }));
                int spot = SpotIn(sim, "cabin corridor");
                Sims.BringAboard(sim, spot);
                Sims.Place(sim, 0, hall, 0.0);
                double corridor = sim.Pose().AboveWater(sim.Config.Ship.BonusSpots[spot].Point);
                Assert.That(corridor, Is.GreaterThan(profile.BonusMarginM), "the corridor stands clear");
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                source.NextFrame(sim.State.Tick);
                Assert.That(Going(source), Is.EqualTo(goes), "listed " + heel + "°");
            }
        }

        /// <summary>
        /// A dry room below the sea counts by the water in her, not by the sea outside her (#340):
        /// before any hit, her stokehold's floor stands a metre below the sea, every cell of her
        /// dry, and from her engine room each tier sets out for the Double life lying there — a
        /// margin over no water at all — and the bot goes down, takes it, and does not turn back
        /// on the way for the sea outside.
        /// </summary>
        [Test]
        public void ABotGoesForABonusInADryRoomBelowTheSea()
        {
            Vec3 engineRoom = new Vec3(-1.675, -2.6, 0.0);
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                MatchSim dry = Steamer(Unstruck());
                int spot = SpotIn(dry, "stokehold");
                Sims.BringAboard(dry, spot);
                Vec3 at = dry.Config.Ship.BonusSpots[spot].Point;
                Assert.That(dry.Pose().AboveWater(at), Is.LessThan(0.0), "the stokehold's floor is below the sea");
                Assert.That(dry.Pose().AboveWaterHeld(at), Is.EqualTo(double.PositiveInfinity), "and no water is in her");
                Assert.That(Goes(dry, Tier(tier), engineRoom), Is.True, tier + " sets out");
            }

            MatchSim sim = Steamer(Unstruck());
            Sims.BringAboard(sim, SpotIn(sim, "stokehold"));
            Sims.Place(sim, 0, engineRoom, 0.0);
            PlayerState bot = sim.State.Seats[0];
            MatchRunner runner = Runner(sim, new BotInputSource(0, Tier("normal"), sim.Config));
            bool took = Until(runner, 20.0, () => bot.Bonuses.Count > 0);
            Assert.That(took, Is.True, "it went down and took it: at " + bot.Pos);
        }

        /// <summary>A match of three on the Titanic before any hit, played with Double life, none of the plan's coming.</summary>
        private static MatchSim TitanicDry()
        {
            return Sims.BonusSim(
                TestData.BonusRulesOf(600.0), 3, TestData.Layout("titanic"), Unstruck("titanic_open_sea"));
        }

        /// <summary>
        /// A bot's range grows with her hull (BotProfile.BonusRange): held dry before any hit, a
        /// normal bot in the Titanic's steering gear room sets out for the Double life in a six-berth
        /// third-class room on her G deck below it — 11 m down, below the sea, a walk of some 55 m:
        /// past the steamer's 25 m, well within her 270 m hull's — and goes down and takes it, the
        /// other seats standing where they spawned.
        /// </summary>
        [Test]
        public void ABotOnTheTitanicGoesForABonusFarBelowDecks()
        {
            MatchSim sim = TitanicDry();
            int spot = SpotAt(sim, GDeckCabin);
            Assert.That(spot, Is.Not.EqualTo(-1), "a spot there");
            Sims.BringAboard(sim, spot);
            Assert.That(sim.Pose().AboveWater(GDeckCabin), Is.LessThan(0.0), "her G deck is below the sea");
            Assert.That(
                sim.Pose().AboveWaterHeld(GDeckCabin), Is.EqualTo(double.PositiveInfinity), "and no water is in her");
            BotProfile profile = Tier("normal");
            Sims.Place(sim, 0, SteeringGear, 0.0);
            PlayerState bot = sim.State.Seats[0];
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            MatchRunner runner = Runner(sim, source);
            Assert.That(Until(runner, 1.0, () => Going(source)), Is.True, "it sets out");
            bool took = Until(runner, 40.0, () => bot.Bonuses.Count > 0);
            Assert.That(took, Is.True, "it went down and took it: at " + bot.Pos);
        }

        /// <summary>
        /// Down on the Titanic's G deck by the stair from F deck, a bot going for the Double life in a
        /// two-berth room aft of O is in a passage whose door aft lies behind that stair, and between
        /// the stair's foot and the door's line stands the head of the stair on down to her after hold.
        /// A walk straight at the door runs onto that stair; it goes round by the floor, along the
        /// passage's side of the stair it came down, and takes it (#491). On main it paced at the
        /// stair's foot, on and off the stair down, for the rest of the match.
        /// </summary>
        [Test]
        public void ABotOnTheTitanicGoesRoundTheStairsInAPassageForABonus()
        {
            MatchSim sim = TitanicDry();
            int spot = SpotAt(sim, GDeckTwoBerth);
            Assert.That(spot, Is.Not.EqualTo(-1), "a spot there");
            Sims.BringAboard(sim, spot);
            Assert.That(
                sim.Pose().AboveWaterHeld(GDeckTwoBerth), Is.EqualTo(double.PositiveInfinity), "no water is in her");
            Sims.Place(sim, 0, SteeringGear, 0.0);
            PlayerState bot = sim.State.Seats[0];
            BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
            MatchRunner runner = Runner(sim, source);
            Assert.That(Until(runner, 1.0, () => Going(source)), Is.True, "it sets out");
            bool took = Until(runner, 40.0, () => bot.Bonuses.Count > 0);
            Assert.That(took, Is.True, "it went round the stairs and took it: at " + bot.Pos);
        }

        /// <summary>
        /// In the Titanic's firemen's passage, aft of the head of the manhole ladder down to No. 3
        /// hold's double bottom that opens in the middle of its floor, a bot goes for the Double life
        /// lying forward of it: the bonus is in the zone it stands in, and it walks round the manhole's
        /// railed side by the floor (BotFloorWay), never down the ladder, and takes it (#537). On main
        /// it walked straight at it, down the ladder, back up by the route, and down again, for good.
        /// </summary>
        [Test]
        public void ABotWalksRoundAManholeInItsFloorToABonus()
        {
            MatchSim sim = TitanicDry();
            int spot = SpotAt(sim, FiremensPassage);
            Assert.That(spot, Is.Not.EqualTo(-1), "a spot there");
            Sims.BringAboard(sim, spot);
            Sims.Place(sim, 0, AftOfTheManhole, 0.0);
            PlayerState bot = sim.State.Seats[0];
            BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
            MatchRunner runner = Runner(sim, source);
            Assert.That(Until(runner, 1.0, () => Going(source)), Is.True, "it sets out");
            double lowest = double.PositiveInfinity;
            for (int tick = 0; tick < Ticks.FromSeconds(20.0); tick++)
            {
                runner.Step();
                lowest = Math.Min(lowest, bot.Pos.Y);
                if (bot.Bonuses.Count > 0)
                {
                    break;
                }
            }

            Assert.That(bot.Bonuses, Is.Not.Empty, "it took it: at " + bot.Pos);
            Assert.That(lowest, Is.EqualTo(FiremensPassage.Y).Within(0.05), "never down the manhole");
        }

        /// <summary>
        /// Seat 0's stick, walking it the way a walk points — its look along it — until it
        /// stands so far along that way; from then on its bot's.
        /// </summary>
        private sealed class Walked : InputSource
        {
            public BotInputSource Bot = null!;
            public PlayerState Body = null!;
            public Vec2 Walk;
            public double Past;
            public bool Handed;

            public override InputFrame? NextFrame(int tick)
            {
                Handed = Handed || new Vec2(Body.Pos.X, Body.Pos.Z).Dot(Walk) >= Past;
                if (Handed)
                {
                    return Bot.NextFrame(tick);
                }

                Vec2i stick = InputFrame.Quantize(Walk);
                return new InputFrame(0, tick, stick, 0, InputFrame.QuantizeYaw(Walk.Angle()));
            }

            public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
            {
                Bot.Observe(snapshot, pose);
            }
        }

        /// <summary>
        /// A bot walking along the hold at a walk, 1.2 to 1.5 m to one side of the bonus lying in its
        /// middle, turns in for it from just short of abreast of it and takes it at once. On main it
        /// walked at it at a walk from where its view, a lag behind, carried it on: it went round and
        /// round the bonus half a metre off, its look a lag behind the turn, and never took it (#537).
        /// </summary>
        [Test]
        public void ABotWalkingPastABonusTurnsInAndTakesIt()
        {
            ShipLayout layout = LongHold();
            Vec3 spotAt = new Vec3(-20.0, TestData.HoldFloor, 0.0);
            layout.BonusSpots[0].Point = spotAt;
            foreach (Vec2 passing in new[] { new Vec2(1.2, -1.0), new Vec2(1.2, 0.0), new Vec2(1.5, -0.5) })
            {
                MatchSim sim = InTheHold(0.0, null, layout);
                Sims.Place(sim, 0, spotAt + new Vec3(-10.0, 0.0, passing.X), 0.0);
                Walked walked = new Walked();
                walked.Bot = new BotInputSource(0, Tier("normal"), sim.Config);
                walked.Body = sim.State.Seats[0];
                walked.Walk = new Vec2(1.0, 0.0);
                walked.Past = spotAt.X + passing.Y;
                List<InputSource> sources = new List<InputSource> { walked, new InputSource(), new InputSource() };
                MatchRunner runner = new MatchRunner(sim, sources);
                Assert.That(Until(runner, 3.0, () => walked.Handed), Is.True, "walked there");
                bool took = Until(runner, 1.0, () => walked.Body.Bonuses.Count > 0);
                string where = passing.X + " m off, from " + passing.Y + " m";
                Assert.That(took, Is.True, where + ": took it, at " + walked.Body.Pos);
            }
        }

        /// <summary>
        /// A room's area runs out to the middle of its walls, and at the Titanic's shell that lay
        /// past her cells, where the sea outside her reads: her CO2 evaporator room on the orlop has a
        /// corner there, within a body's radius of her shell (her sections cut finer where she
        /// tapers, #318, hold it inside her now). Held dry, with no hit, the room stands clear of
        /// any water in her where a body can stand in it, and a normal bot in her second-class
        /// dining saloon sets out for the Double life lying there (#491). On main the corner read
        /// the sea, 3.4 m over the floor, and no bot went for any bonus whose way passed a room
        /// like it.
        /// </summary>
        [Test]
        public void ABotReadsARoomAtHerShellByWhereABodyStands()
        {
            MatchSim sim = TitanicDry();
            int spot = SpotIn(sim, "CO2 evaporator room");
            Assert.That(spot, Is.Not.EqualTo(-1), "a spot there");
            ShipLayout layout = sim.Config.Ship;
            int room = layout.BonusSpots[spot].Room;
            Rect2 area = layout.Rooms[room].Area;
            Vec3 corner = new Vec3(area.Position.X, layout.Rooms[room].FloorHeight, area.Position.Y);
            double shell = layout.Structure!.HalfBreadth(corner.X, corner.Y, -1);
            Assert.That(
                Math.Abs(corner.Z), Is.GreaterThan(shell - sim.Config.Rules.BodyRadius), "a corner of its area at her shell");
            Sims.BringAboard(sim, spot);
            BotProfile profile = Tier("normal");
            BotBonuses bonuses = new BotBonuses(0, profile, sim.Config.Rules, layout, sim.Config.BonusRules);
            Vec3 at = layout.BonusSpots[spot].Point;
            Assert.That(
                bonuses.FloorHeld(room, at, sim.Pose()),
                Is.EqualTo(double.PositiveInfinity),
                "where a body stands in it, dry");
            Assert.That(Goes(sim, profile, DiningSaloon), Is.True, "a bot in the dining saloon sets out");
        }

        /// <summary>
        /// A room below the sea with water in it still counts by that water: struck, her stokehold
        /// takes the sea in from the first seconds, and with its water over its floor no tier sets
        /// out for the Double life lying there: each still keeps out of rising water.
        /// </summary>
        [Test]
        public void ABotKeepsOutOfARoomBelowTheSeaWithWaterInIt()
        {
            Vec3 engineRoom = new Vec3(-1.675, -2.6, 0.0);
            SinkScenario sinking = TestData.Scenario("steamer_open_sea").Copy();
            sinking.ExplicitHit = TestData.ExplicitHit(1, -2.0, 19.0, 1.0, 0.05, 1.5);
            MatchSim sim = Steamer(sinking);
            Runner(sim, new BotInputSource(0, Tier("normal"), sim.Config)).Run(Ticks.FromSeconds(8.0));
            int spot = SpotIn(sim, "stokehold");
            Sims.BringAboard(sim, spot);
            double held = sim.Pose().AboveWaterHeld(sim.Config.Ship.BonusSpots[spot].Point);
            Assert.That(held, Is.LessThan(0.0), "the stokehold has water over its floor");
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                Assert.That(Goes(sim, Tier(tier), engineRoom), Is.False, tier + " stays out");
            }
        }

        /// <summary>
        /// A bot sees a bonus only as old as its view, reaction_ticks: one taken since is still
        /// aboard to it, and it goes on for it; once its view shows it gone, it lets it go.
        /// </summary>
        [Test]
        public void ABotSeesABonusOnlyAsOldAsItsView()
        {
            BotProfile profile = Tier("normal");
            MatchSim sim = InTheHold(-1.0);
            Sims.Place(sim, 0, new Vec3(9.0, TestData.HoldFloor, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(13.1, TestData.HoldFloor, 0.0), 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Zero, InputFrame.Grab)));
            Assert.That(sim.State.Seats[1].Bonuses, Is.EqualTo(new List<int> { 0 }), "seat 1 took it");
            for (int tick = 0; tick < profile.ReactionTicks - 1; tick++)
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                Sims.Step(sim, 1);
            }

            source.Observe(sim.Snapshot(), sim.Pose());
            Vec2 move = Move(source.NextFrame(sim.State.Tick));
            Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.TakeBonus), "still aboard to it");
            Assert.That(move.X, Is.GreaterThan(0.0), "it walks on for the bonus it saw");
            for (int tick = 0; tick < profile.ThinkPeriod; tick++)
            {
                Sims.Step(sim, 1);
                source.Observe(sim.Snapshot(), sim.Pose());
                source.NextFrame(sim.State.Tick);
            }

            Assert.That(source.Brain.Does, Is.Not.EqualTo(BotBrain.Intent.TakeBonus), "gone, once its view shows it");
        }

        /// <summary>
        /// A Grab press that reaches no bonus lets go of what the hands hold (GrabReach), so a bot
        /// with a lifebuoy in its hands presses for a bonus only once its view, as well as where it
        /// reckons it stands now, has the bonus in reach; with its hands empty, on its reckoning
        /// alone. Here its view shows it 1.35 m from the bonus, out of reach, walking at it fast
        /// enough to be in reach by now.
        /// </summary>
        [Test]
        public void ABotHoldingARingPressesForABonusOnlyOnceItsViewHasItInReach()
        {
            ShipProp ring = TestData.Lifebuoy(new Vec3(0.0, TestData.HoldFloor, 0.0));
            foreach (bool holding in new[] { false, true })
            {
                MatchSim sim = InTheHold(-1.0, null, TestData.Crated(new List<ShipProp> { ring }, LongHold()));
                Sims.Place(sim, 0, new Vec3(12.65, TestData.HoldFloor, 0.0), 0.0);
                sim.State.Seats[0].Vel = new Vec3(2.0, 0.0, 0.0);
                if (holding)
                {
                    Sims.Hand(sim, 0, 0);
                }

                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
                Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.TakeBonus));
                Assert.That(frame.IsHeld(InputFrame.Grab), Is.EqualTo(!holding), "a ring in its hands: " + holding);
            }
        }

        /// <summary>
        /// A bot drops its intent once the bonus it went for is gone, even with nothing else to
        /// score — a tier of the test's own that neither wanders, hunts nor lines up: it seeks high
        /// ground instead.
        /// </summary>
        [Test]
        public void ABotDropsABonusGoneThoughNothingElseScores()
        {
            BotProfile profile = Tier("normal");
            profile.WanderWeight = 0.0;
            profile.HuntWeight = 0.0;
            profile.LineupWeight = 0.0;
            MatchSim sim = InTheHold(-1.0);
            Sims.Place(sim, 0, new Vec3(9.0, TestData.HoldFloor, 0.0), 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            MatchRunner runner = Runner(sim, source);
            runner.Step();
            Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.TakeBonus), "it goes for the bonus");
            sim.State.Bonuses.Clear();
            runner.Run(profile.ReactionTicks + profile.ThinkPeriod + 1);
            Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.SeekHigh), "gone, it is dropped");
        }

        /// <summary>
        /// A bot going for a bonus keeps going for it through the thinks its view shows it in the
        /// air — a short drop on its way, off a stair's side or a deck's edge — and walks on: the
        /// bonus is still there (#596).
        /// </summary>
        [Test]
        public void ABotKeepsItsBonusThroughAThinkThatSeesItInTheAir()
        {
            BotProfile profile = Tier("normal");
            MatchSim sim = InTheHold(-1.0);
            Sims.Place(sim, 0, new Vec3(9.0, TestData.HoldFloor, 0.0), 0.0);
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            for (int tick = 0; tick < profile.ReactionTicks + (2 * profile.ThinkPeriod); tick++)
            {
                Dictionary<string, object> seen = sim.Snapshot();
                if (tick > 0)
                {
                    // From its first think on, its view shows it in the air.
                    Dictionary<string, object> me = Snapshots.Seats(seen)[0];
                    me["state"] = (int)PlayerState.PlayerBody.Airborne;
                    me["surface"] = Surfaces.None;
                }

                source.Observe(seen, sim.Pose());
                InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
                Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.TakeBonus), "at tick " + tick);
                Assert.That(frame.Move.X, Is.GreaterThan(0), "it walks on for the bonus at tick " + tick);
                Sims.Step(sim, frame);
            }
        }

        /// <summary>
        /// Each tier goes for a bonus only while the floor it lies on stands the tier's own margin
        /// over the water: a little more, it goes; a little less, it does not.
        /// </summary>
        [Test]
        public void EachTierGoesOnlyWhileItsMarginHolds()
        {
            Vec3 near = new Vec3(11.0, TestData.HoldFloor, 0.0);
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                (double Over, bool Goes)[] cases = { (0.05, true), (-0.05, false) };
                foreach ((double over, bool goes) in cases)
                {
                    double floor = profile.BonusMarginM + over;
                    MatchSim sim = InTheHold(TestData.Layout("flat_deck").Freeboard + TestData.HoldFloor - floor);
                    double above = sim.Pose().AboveWater(sim.Config.Ship.BonusSpots[0].Point);
                    Assert.That(above, Is.EqualTo(floor).Within(1e-3), tier + ": the hold's floor " + floor + " m up");
                    Assert.That(Goes(sim, profile, near), Is.EqualTo(goes), tier + ", its floor " + floor + " m up");
                }
            }
        }

        /// <summary>
        /// Each tier goes for a bonus only within its own range: a walk of nine tenths of it, it
        /// goes; half a metre past it, it does not. The hold lifted a metre clear of every margin.
        /// </summary>
        [Test]
        public void EachTierGoesOnlyWithinItsRange()
        {
            foreach (string tier in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(tier);
                double rangeM = profile.BonusRangeM;
                (double Off, bool Goes)[] cases = { (rangeM * 0.9, true), (rangeM + 0.5, false) };
                foreach ((double off, bool goes) in cases)
                {
                    Vec3 at = new Vec3(14.0 - off, TestData.HoldFloor, 0.0);
                    Assert.That(Goes(InTheHold(-1.0), profile, at), Is.EqualTo(goes), tier + ", " + off + " m off");
                }
            }
        }

        private static List<KeyValuePair<BonusKind, double>> Worth(BonusRules rules, double first, double second)
        {
            return new List<KeyValuePair<BonusKind, double>>
            {
                new KeyValuePair<BonusKind, double>(rules.Kinds[0], first),
                new KeyValuePair<BonusKind, double>(rules.Kinds[1], second),
            };
        }

        /// <summary>
        /// A bot's bonuses add up, any number of them, so it goes for one of any kind worth
        /// something to it — beside those it has, one more of a kind it has one of, or three. Its
        /// tier here values Plain at half what it values Double life; the shipped tier, leaving
        /// Plain out, never goes for one.
        /// </summary>
        [Test]
        public void ABotGoesForOneMoreOfAKindItHas()
        {
            BonusRules rules = TwoKinds();
            BotProfile profile = Tier("normal");
            profile.BonusWorth = Worth(rules, 1.0, 0.5);
            Vec3 near = new Vec3(11.0, TestData.HoldFloor, 0.0);

            // Its own bonuses, the kind aboard — 0 Double life, 1 Plain — and whether it goes.
            (int[] Own, int Aboard, bool Goes)[] cases =
            {
                (new int[0], 1, true),
                (new[] { 1 }, 0, true),
                (new[] { 0 }, 1, true),
                (new[] { 0 }, 0, true),
                (new[] { 0, 0 }, 0, true),
                (new[] { 0, 0 }, 1, true),
                (new[] { 0, 0, 0 }, 0, true),
            };
            foreach ((int[] own, int aboard, bool goes) in cases)
            {
                MatchSim sim = InTheHold(-1.0, rules);
                sim.State.Bonuses[0].Kind = aboard;
                sim.State.Seats[0].Bonuses = new List<int>(own);
                Assert.That(
                    Goes(sim, profile, near),
                    Is.EqualTo(goes),
                    "its own [" + string.Join(", ", own) + "], aboard " + aboard);
            }

            MatchSim plain = InTheHold(-1.0, rules);
            plain.State.Bonuses[0].Kind = 1;
            Assert.That(Goes(plain, Tier("normal"), near), Is.False, "a kind its tier leaves out, never");
        }

        /// <summary>
        /// A bot weighs a bonus's worth against the walk to it: of a Plain at its feet and a
        /// Double life it values more, it goes for the Double life a short walk off, and for the
        /// Plain once the Double life lies near the end of its range.
        /// </summary>
        [Test]
        public void ABotWeighsABonusAgainstTheWalkToIt()
        {
            BonusRules rules = TwoKinds();
            BotProfile profile = Tier("normal");
            profile.BonusWorth = Worth(rules, 1.0, 0.6);
            profile.BonusRangeM = 25.0;

            // How far fore of the bot the Double life lies, and which way it walks: fore, or aft for
            // the Plain a metre aft of it.
            (double Off, int Way)[] cases = { (5.0, 1), (24.0, -1) };
            foreach ((double off, int way) in cases)
            {
                ShipLayout layout = LongHold();
                Vec3 botAt = new Vec3(14.0 - off, TestData.HoldFloor, 0.0);
                ShipBonusSpot aft = new ShipBonusSpot();
                aft.Point = botAt - new Vec3(1.0, 0.0, 0.0);
                aft.Room = 0;
                layout.BonusSpots.Add(aft);
                MatchSim sim = InTheHold(-1.0, rules, layout);
                Sims.BringAboard(sim, 1, 1);
                Sims.Place(sim, 0, botAt);
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                Vec2 move = Move(source.NextFrame(sim.State.Tick));
                Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.TakeBonus), off + " m");
                Assert.That(Math.Sign(move.X), Is.EqualTo(way), "the Double life " + off + " m off");
            }
        }

        /// <summary>Each Double life a bot has adds a whole meter of cold its swim counts on.</summary>
        [Test]
        public void EachSpareMeterCounts()
        {
            BonusRules rules = TestData.BonusRulesOf(600.0);
            ShipLayout layout = TestData.BelowDecks();
            BotBonuses bonuses = new BotBonuses(0, Tier("normal"), TestData.Rules(), layout, rules);
            double meter = TestData.Rules().ColdMeter;
            foreach (int[] held in new[] { new int[0], new[] { 0 }, new[] { 0, 0 } })
            {
                Dictionary<string, object> me = new Dictionary<string, object> { { "bonuses", new List<int>(held) } };
                Assert.That(bonuses.Spare(me), Is.EqualTo(meter * held.Length), "[" + string.Join(", ", held) + "]");
            }
        }

        /// <summary>
        /// A swimmer with Double life swims for a way out it could not reach on its one meter: its
        /// spare is a whole meter more of cold (MatchVerdict.ColdLeft), which its swim counts on;
        /// without one, nothing it could reach in time.
        /// </summary>
        [Test]
        public void ASwimmerWithASpareMeterSwimsForAWayOutOnlyItCanReach()
        {
            BrawlRules rules = TestData.Rules();
            double off = 4.0 + (rules.ColdMeter * rules.SwimSpeed * 1.6);
            ShipLayout layout = Sims.LowDeck(rules.ClimbReach * 0.5);
            foreach (bool spare in new[] { false, true })
            {
                MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 2, layout);
                Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, off), 0.0);
                if (spare)
                {
                    sim.State.Seats[0].Bonuses = new List<int> { 0 };
                }

                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                Vec2 move = Move(source.NextFrame(sim.State.Tick));
                if (spare)
                {
                    Assert.That(move.Y, Is.LessThan(0.0), "with a spare meter: for the deck, " + off + " m off");
                }
                else
                {
                    Assert.That(move, Is.EqualTo(Vec2.Zero), "without: nowhere it could reach");
                }
            }
        }

        /// <summary>
        /// A swimmer with Strong arms swims for a way out only its own reach gets to (#316): a deck
        /// edge a hair under that reach out of the sea — past the brawl rules' — which its swim reads
        /// off its seat's rules; without them, nothing it could climb onto.
        /// </summary>
        [Test]
        public void ASwimmerWithStrongArmsSwimsForAWayOutOnlyItCanReach()
        {
            ShipLayout layout = Sims.LowDeck(TestData.StrongArms().ClimbReach - 0.05);
            Assert.That(layout.Freeboard, Is.GreaterThan(TestData.Rules().ClimbReach), "past the brawl rules' reach");
            foreach (bool strong in new[] { false, true })
            {
                MatchSim sim = Sims.KindSim(TestData.StrongArms(), strong, 2, layout);
                Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0), 0.0);
                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                Vec2 move = Move(source.NextFrame(sim.State.Tick));
                if (strong)
                {
                    Assert.That(move.Y, Is.LessThan(0.0), "with Strong arms: for the deck");
                }
                else
                {
                    Assert.That(move, Is.EqualTo(Vec2.Zero), "without: nowhere it could climb onto");
                }
            }
        }

        /// <summary>
        /// A match of one on the flat deck with its railings taken away (TestData.OpenDeck),
        /// lifted clear of the sea and held at so many degrees of list, starboard down, played with
        /// Sure footing: the bot standing at EdgeBy, with one when sure says so.
        /// </summary>
        private static MatchSim ListingAlone(double heelDeg, bool sure)
        {
            ShipLayout open = TestData.OpenDeck();
            SinkScenario sinking = Sims.Tilted(0.0, heelDeg);
            MatchSim sim = Sims.KindSim(TestData.SureFooting(), sure, 1, open, sinking);
            Sims.Place(sim, 0, EdgeBy);
            return sim;
        }

        /// <summary>
        /// A bot with Sure footing stays on a deck it can stand on (#317): its footing reads its own
        /// grip angle (BotFooting.Slides, by its seat's rules), so on a deck listing past the brawl
        /// rules' grip angle and under its kind's — 20° as shipped — a metre from her open low edge,
        /// it holds its ground, stepping only out of its edge margin, where a bot without it, the
        /// deck pulling it toward the edge, flees up the slope (Recover) — and, idle there, the
        /// deck sliding it back, catches itself before its margin (#341).
        /// </summary>
        [Test]
        public void ASureFootedBotHoldsItsGroundOnADeckItCanStandOn()
        {
            double heel = TestData.SureFooting().GripAngleDeg - 2.0;
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            double margin = Tier("normal").EdgeMarginM;
            foreach (bool sure in new[] { false, true })
            {
                MatchSim sim = ListingAlone(heel, sure);
                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                MatchRunner runner = Runner(sim, source);
                bool recovered = false;

                // How far up the slope it got, and how far down it came once out of its margin.
                double highest = double.PositiveInfinity;
                double slidTo = double.NegativeInfinity;
                for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
                {
                    runner.Step();
                    recovered = recovered || source.Brain.Does == BotBrain.Intent.Recover;
                    double z = sim.State.Seats[0].Pos.Z;
                    highest = Math.Min(highest, z);
                    if (highest < edge - margin)
                    {
                        slidTo = Math.Max(slidTo, z);
                    }
                }

                PlayerState bot = sim.State.Seats[0];
                string what = "Sure footing " + sure;
                Assert.That(bot.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), what + ": on her deck");
                Assert.That(recovered, Is.EqualTo(!sure), what + ": fled up the slope");
                if (sure)
                {
                    Assert.That(bot.Vel, Is.EqualTo(Vec3.Zero), what + ": standing");
                    Assert.That(edge - bot.Pos.Z, Is.LessThan(margin + 0.5), what + ": a stride out of its margin");
                }
                else
                {
                    Assert.That(highest, Is.LessThan(EdgeBy.Z - 1.0), what + ": well up the slope");
                    Assert.That(slidTo, Is.LessThan(edge - margin), what + ": never back in its margin once out");
                }
            }
        }

        /// <summary>
        /// A bot with Sure footing stays aboard a deck it can walk but not grip (#341): listing
        /// past its own grip angle and under its stand limit, the deck pulls it whenever it stands
        /// idle — at 40° faster than its view's lag lets it catch from its edge margin's rim — so it
        /// keeps walking up out of reach of the slide rather than stand where the deck takes it
        /// back over the edge. A metre from her open low edge, alone, for four seconds.
        /// </summary>
        [Test]
        public void ASureFootedBotStaysAboardADeckItCanWalkButNotGrip()
        {
            BonusKind sureFooting = TestData.SureFooting();
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            double heel = sureFooting.GripAngleDeg + 4.0;
            while (heel < sureFooting.StandLimitDeg)
            {
                MatchSim sim = ListingAlone(heel, true);
                BotInputSource source = new BotInputSource(0, Tier("normal"), sim.Config);
                MatchRunner runner = Runner(sim, source);
                for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
                {
                    runner.Step();
                }

                PlayerState bot = sim.State.Seats[0];
                string what = "at " + heel + "°";
                Assert.That(bot.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), what + ": on her deck");
                Assert.That(bot.Pos.Z, Is.LessThan(edge), what + ": inside her low edge");
                heel += 2.0;
            }
        }

        /// <summary>
        /// A swimming bot swims for a bonus afloat within its tier's swim range before it makes for
        /// her (Rust ADR 0105), and presses Grab once a press would take it; past that range, it
        /// makes for her.
        /// </summary>
        [Test]
        public void ASwimmingBotSwimsForABonusAfloatAndTakesIt()
        {
            BotProfile profile = Tier("normal");
            Assert.That(profile.BonusSwimM, Is.GreaterThan(3.0), "the normal tier swims some way for one");
            ShipLayout layout = Sims.LowDeck(TestData.Rules().ClimbReach * 0.5);
            void AfloatAt(MatchSim sim, Vec3 at)
            {
                double sea = sim.Pose().WaterHeight(at);
                sim.State.Bonuses.Add(BonusState.Loose(0, sim.State.NextBonusId(), 0, at.WithY(sea), true));
            }

            BotInputSource Shown(MatchSim sim)
            {
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                return source;
            }

            foreach ((double off, bool goes) in new[] { (3.0, true), (profile.BonusSwimM + 2.0, false) })
            {
                MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 2, layout);
                Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
                AfloatAt(sim, new Vec3(0.0, 0.0, 6.0 + off));
                Vec2 move = Move(Shown(sim).NextFrame(sim.State.Tick));
                if (goes)
                {
                    Assert.That(move.Y, Is.GreaterThan(0.0), off + " m off her side: for the bonus, " + move);
                }
                else
                {
                    Assert.That(move.Y, Is.LessThan(0.0), off + " m off: for her deck, " + move);
                }
            }

            MatchSim near = Sims.BonusSim(TestData.BonusRulesOf(600.0), 2, layout);
            Sims.Place(near, 1, new Vec3(10.0, 0.0, 0.0));
            Sims.Swim(near, 0, new Vec3(0.0, 0.0, 6.0));
            AfloatAt(near, new Vec3(0.9, 0.0, 6.0));
            InputFrame? frame = Shown(near).NextFrame(near.State.Tick);
            Assert.That(frame!.Value.Buttons & InputFrame.Grab, Is.Not.EqualTo(0), "in reach: a press");
        }

        /// <summary>Bonus rules of Double life, kind 0, and Finder, kind 1, none of the plan's coming.</summary>
        private static BonusRules WithFinder()
        {
            List<BonusKind> kinds = new List<BonusKind> { TestData.DoubleLife(), TestData.BonusKindNamed("finder") };
            return TestData.BonusRulesOf(600.0, 45.0, 0.0, kinds);
        }

        /// <summary>A Finder widens a bot's range by its tier's finder share (Rust ADR 0111).</summary>
        [Test]
        public void ABotHoldingAFinderGoesFartherForABonus()
        {
            foreach (string name in BotProfile.Tiers(TestData.Root))
            {
                BotProfile profile = Tier(name);
                double off = profile.BonusRangeM + 0.5;
                Assert.That(profile.Finding(1) * profile.BonusRangeM, Is.GreaterThan(off + 1.0), name);
                foreach (int finders in new[] { 0, 1 })
                {
                    MatchSim sim = InTheHold(-1.0, WithFinder());
                    sim.State.Seats[0].Bonuses = finders == 1 ? new List<int> { 1 } : new List<int>();
                    Vec3 at = new Vec3(14.0 - off, TestData.HoldFloor, 0.0);
                    Assert.That(Goes(sim, profile, at), Is.EqualTo(finders == 1), name + ", " + off + " m off, " + finders + " Finder");
                }
            }
        }

        /// <summary>A swimmer holding a Finder swims farther for one afloat; a Double life held besides, so its cold lasts the swim.</summary>
        [Test]
        public void ASwimmerHoldingAFinderSwimsFartherForABonusAfloat()
        {
            BotProfile profile = Tier("normal");
            double off = profile.BonusSwimM + 2.0;
            Assert.That(profile.Finding(1) * profile.BonusSwimM, Is.GreaterThan(off + 0.5));
            foreach (int finders in new[] { 0, 1 })
            {
                MatchSim sim = Sims.BonusSim(WithFinder(), 2, Sims.LowDeck(TestData.Rules().ClimbReach * 0.5));
                Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 6.0));
                List<int> held = new List<int> { 0 };
                if (finders == 1)
                {
                    held.Add(1);
                }

                sim.State.Seats[0].Bonuses = held;
                Vec3 at = new Vec3(0.0, 0.0, 6.0 + off);
                double sea = sim.Pose().WaterHeight(at);
                sim.State.Bonuses.Add(BonusState.Loose(0, sim.State.NextBonusId(), 0, at.WithY(sea), true));
                BotInputSource source = new BotInputSource(0, profile, sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                Vec2 move = Move(source.NextFrame(sim.State.Tick));
                Assert.That(move.Y > 0.0, Is.EqualTo(finders == 1), finders + " Finder, " + off + " m off: " + move);
            }
        }

        /// <summary>
        /// Double life alone, a bonus knocked loose settling a second and the seat it was knocked
        /// from and its shover waiting three (Rust ADR 0113).
        /// </summary>
        private static BonusRules Settling()
        {
            BonusRules made = TestData.BonusRulesOf(600.0);
            made.LooseSettle = 1.0;
            made.LoserWaits = 3.0;
            made.KnockerWaits = 3.0;
            return made;
        }

        /// <summary>A bot playing seat 0 of a match, the other seats sending nothing.</summary>
        private sealed class Duel
        {
            public readonly MatchSim Sim;
            public readonly BotInputSource Bot;

            public Duel(MatchSim sim, BotProfile profile)
            {
                Sim = sim;
                Bot = new BotInputSource(0, profile, sim.Config);
                Bot.Observe(sim.Snapshot(), sim.Pose());
            }

            /// <summary>One tick: the bot's frame, the match stepped, the bot shown it; its frame.</summary>
            public InputFrame? Step()
            {
                InputFrame? frame = Bot.NextFrame(Sim.State.Tick);
                InputFrame?[] frames = new InputFrame?[Sim.Config.Seats];
                frames[0] = frame;
                Sim.Step(frames);
                Bot.Observe(Sim.Snapshot(), Sim.Pose());
                return frame;
            }
        }

        /// <summary>
        /// In the hold, a Double life knocked loose this tick from one seat by another, lying 2 m
        /// before the bot, seat 0.
        /// </summary>
        private static Duel KnockedBeforeIt(int loser, int knocker)
        {
            MatchSim sim = InTheHold(0.0, Settling());
            sim.State.Bonuses.Clear();
            Vec3 at = new Vec3(4.0, TestData.HoldFloor, 0.0);
            BonusState bonus = BonusState.Loose(0, sim.State.NextBonusId(), 0, at, false);
            bonus.Loosed = sim.State.Tick;
            bonus.Loser = loser;
            bonus.Knocker = knocker;
            sim.State.Bonuses.Add(bonus);
            Sims.Place(sim, 0, at - new Vec3(2.0, 0.0, 0.0));
            return new Duel(sim, Tier("normal"));
        }

        /// <summary>
        /// Steps a bot's match until so many seconds have passed or the bot holds a bonus: the
        /// tick it took one, or -1; and whether it pressed Grab before a tick.
        /// </summary>
        private static (int Took, bool Early) TookBy(Duel duel, double seconds, int open)
        {
            bool early = false;
            int end = duel.Sim.State.Tick + Ticks.FromSeconds(seconds);
            while (duel.Sim.State.Tick < end)
            {
                int tick = duel.Sim.State.Tick;
                InputFrame? frame = duel.Step();
                early = early || (frame != null && (frame.Value.Buttons & InputFrame.Grab) != 0 && tick < open);
                if (duel.Sim.State.Seats[0].Bonuses.Count > 0)
                {
                    return (tick, early);
                }
            }

            return (-1, early);
        }

        /// <summary>
        /// A bot goes for a bonus knocked loose by others while it settles, presses no Grab till it
        /// has, and takes it once it has (Rust ADR 0113).
        /// </summary>
        [Test]
        public void ABotClosesInOnABonusKnockedLooseAndTakesItOnceSettled()
        {
            Duel duel = KnockedBeforeIt(1, 2);
            int open = duel.Sim.State.Bonuses[0].Loosed + Ticks.FromSeconds(1.0);
            duel.Bot.NextFrame(duel.Sim.State.Tick);
            Assert.That(Going(duel.Bot), Is.True, "it goes for it at once");
            (int took, bool early) = TookBy(duel, 3.0, open);
            Assert.That(early, Is.False, "no Grab pressed while it settles");
            Assert.That(took, Is.GreaterThanOrEqualTo(open), "taken as it settles");
            Assert.That(took, Is.LessThan(open + Ticks.FromSeconds(0.5)), "taken as it settles");
        }

        /// <summary>
        /// A bot a bonus was knocked from, or whose shove knocked it loose, lets it lie while its
        /// own wait is far longer than its walk to it, and takes it once that wait is over (Rust ADR
        /// 0113).
        /// </summary>
        [Test]
        public void ABotLetsABonusItLostOrKnockedLooseLieOutItsWait()
        {
            foreach ((int loser, int knocker) in new[] { (0, 1), (1, 0) })
            {
                Duel duel = KnockedBeforeIt(loser, knocker);
                int open = duel.Sim.State.Bonuses[0].Loosed + Ticks.FromSeconds(3.0);
                duel.Bot.NextFrame(duel.Sim.State.Tick);
                string which = loser + ", " + knocker + ": ";
                Assert.That(Going(duel.Bot), Is.False, which + "it lets it lie");
                (int took, bool early) = TookBy(duel, 6.0, open);
                Assert.That(early, Is.False, which + "no Grab pressed while it waits");
                Assert.That(took, Is.GreaterThanOrEqualTo(open), which + "taken once its wait is over");
            }
        }

        /// <summary>
        /// A bot that gets no nearer a bonus for bonus_give_up_s — held back, shoved off it, or with
        /// no way round to it — lets it be for bonus_forsake_s, then goes for it again (Rust ADR
        /// 0113).
        /// </summary>
        [Test]
        public void ABotHeldOffABonusLetsItBeAWhile()
        {
            BotProfile profile = Tier("normal");
            Assert.That(profile.BonusGiveUpS, Is.GreaterThan(0.0));
            Assert.That(profile.BonusForsakeS, Is.GreaterThan(0.0));
            Duel duel = KnockedBeforeIt(1, 2);
            Vec3 start = duel.Sim.State.Seats[0].Pos - new Vec3(2.0, 0.0, 0.0);
            void Held(double seconds)
            {
                for (int tick = 0; tick < Ticks.FromSeconds(seconds); tick++)
                {
                    Sims.Place(duel.Sim, 0, start);
                    duel.Step();
                }
            }

            Held(1.0);
            Assert.That(Going(duel.Bot), Is.True, "it goes for it");
            Held(profile.BonusGiveUpS + 1.0);
            Assert.That(Going(duel.Bot), Is.False, "held off it, it lets it be");
            Assert.That(TookBy(duel, profile.BonusForsakeS - 2.0, 0).Took, Is.EqualTo(-1), "for a while");
            Assert.That(TookBy(duel, 5.0, 0).Took, Is.Not.EqualTo(-1), "then it takes it");
        }
    }
}

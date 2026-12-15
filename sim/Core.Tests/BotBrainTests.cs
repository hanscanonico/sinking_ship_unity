using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_brain.gd: a bot is a player (D10) — it
    /// only sends input frames, plays the same on the same seed, finds its way, keeps off
    /// the edges, braces, charges, rides a lurch and swims out.
    /// </summary>
    [Category("Brains")]
    public class BotBrainTests
    {
        private const long Seed = 1701;

        private static BotProfile Profile()
        {
            return TestData.Bot();
        }

        /// <summary>The normal profile without its lapses: for what a bot does when it does not slip.</summary>
        private static BotProfile Steady()
        {
            BotProfile profile = Profile().Copy();
            profile.MistakeRate = 0.0;
            return profile;
        }

        /// <summary>A bots-only match on a config; the runner is the one loop (D13).</summary>
        private static MatchRunner Bots(MatchConfig config)
        {
            return new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, Profile()));
        }

        private static List<SimEvent.EventKind> Kinds(List<SimEvent> events)
        {
            List<SimEvent.EventKind> kinds = new List<SimEvent.EventKind>();
            foreach (SimEvent simEvent in events)
            {
                kinds.Add(simEvent.Kind);
            }

            return kinds;
        }

        [Test]
        public void BotOnlyEmitsInputFrames()
        {
            MatchConfig config = TestData.Config(3, null, Seed);
            MatchRunner runner = Bots(config);
            runner.Run(60);
            BotInputSource source = new BotInputSource(1, Profile(), config);
            source.Observe(runner.Snapshot, runner.Sim.Pose());
            Dictionary<string, object> seen = Snapshots.Deep(runner.Snapshot);
            Dictionary<string, object> before = runner.Sim.Snapshot();
            InputFrame frame = source.NextFrame(runner.Tick())!.Value;
            Assert.That(frame.Seat, Is.EqualTo(1));
            Assert.That(frame.Tick, Is.EqualTo(runner.Tick()));
            Assert.That(frame.Move.LengthSquared() <= InputFrame.AxisMax * InputFrame.AxisMax, Is.True);
            Assert.That(frame.Buttons & ~(InputFrame.Shove | InputFrame.Brace), Is.EqualTo(0), "shove and brace only");
            Assert.That(Snapshots.Differs(runner.Snapshot, seen), Is.EqualTo(""), "the bot leaves what it saw alone");
            Assert.That(Snapshots.Differs(runner.Sim.Snapshot(), before), Is.EqualTo(""), "and the match too");
        }

        [Test]
        public void BotIsDeterministicPerSeed()
        {
            MatchConfig config = TestData.Config(4, TestData.FixtureScenario("flat"), Seed);
            MatchRunner first = Bots(config);
            MatchRunner second = Bots(config);
            first.Run(40 * Ticks.Rate);
            second.Run(40 * Ticks.Rate);
            Assert.That(second.Digest.Hex(), Is.EqualTo(first.Digest.Hex()));
            for (int tick = first.InputLog.FirstTick; tick < first.InputLog.LastTick() + 1; tick++)
            {
                for (int seat = 0; seat < config.Seats; seat++)
                {
                    InputFrame a = first.InputLog.Frame(tick, seat)!.Value;
                    InputFrame b = second.InputLog.Frame(tick, seat)!.Value;
                    if (a.Move != b.Move || a.LookYaw != b.LookYaw || a.Buttons != b.Buttons)
                    {
                        Assert.Fail("seat " + seat + " differs at tick " + tick);
                        return;
                    }
                }
            }

            // Each bot rolls only its own stream: another seed moves the headings.
            MatchRunner reseeded = Bots(TestData.Config(4, TestData.FixtureScenario("flat"), Seed + 1));
            reseeded.Run(40 * Ticks.Rate);
            Assert.That(reseeded.Digest.Hex(), Is.Not.EqualTo(first.Digest.Hex()));
        }

        /// <summary>What a seat's brain answers to one view of a sim as it stands.</summary>
        private static Vec2 FirstMove(MatchSim sim, int seat)
        {
            BotInputSource source = new BotInputSource(seat, Profile(), sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            return source.NextFrame(sim.State.Tick)!.Value.Move.ToVec2();
        }

        [Test]
        public void BotGetsUphillOfItsTargetPastTheGripAngle()
        {
            double grip = TestData.Rules().GripAngleDeg;

            // Starboard down, so uphill is toward port (-z). The same bot, the same target
            // and the same heading roll each time; only the heel and the bot's side change.
            List<Vec2> moves = new List<Vec2>();
            foreach (Vec2 heeled in new[] { new Vec2(grip - 4.0, 1.0), new Vec2(grip + 4.0, 1.0), new Vec2(grip + 4.0, -1.0) })
            {
                MatchSim sim = Sims.Sim(2, Sims.Tilted(0.0, heeled.X));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, heeled.Y));
                Sims.Place(sim, 1, new Vec3(-6.0, 0.0, 0.0));
                moves.Add(FirstMove(sim, 0));
            }

            Vec2 held = moves[0];
            Vec2 steep = moves[1];
            Vec2 alreadyUphill = moves[2];
            double aimError = SimMath.DegToRad(Profile().AimErrorDeg + 1.0);
            Assert.That(Math.Abs(held.AngleTo(new Vec2(2.0, -1.0))), Is.LessThan(aimError), "gripping: straight at it");
            Assert.That(steep.Angle(), Is.LessThan(held.Angle() - SimMath.DegToRad(15.0)), "steep: round its uphill side");
            Assert.That(Math.Abs(alreadyUphill.AngleTo(new Vec2(2.0, 1.0))), Is.LessThan(aimError), "uphill: straight");
        }

        [Test]
        public void BotKeepsOffARailingGapUnlessLinedUp()
        {
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            Vec2 gap = Sims.RailGap(edge);

            // Inside edge_margin of the starboard edge, and alone, so nothing to walk at.
            double near = edge - (Profile().EdgeMarginM * 0.8);
            MatchSim railed = Sims.Sim(1);
            Sims.Place(railed, 0, new Vec3(-8.0, 0.0, near));
            Assert.That(FirstMove(railed, 0), Is.EqualTo(Vec2.Zero), "a railing between it and the sea: safe");

            MatchSim open = Sims.Sim(1);
            Sims.Place(open, 0, new Vec3(gap.X, 0.0, near));
            Assert.That(FirstMove(open, 0).Y, Is.LessThan(0.0), "level with the gap: backs off from it");

            // Its target stands between it and the gap: the shove is lined up, so it goes in.
            MatchSim linedUp = Sims.Sim(2);
            Sims.Place(linedUp, 0, new Vec3(gap.X, 0.0, near));
            double reach = TestData.Rules().BodyRadius * 2.0;
            Sims.Place(linedUp, 1, new Vec3(gap.X, 0.0, near + reach));
            Assert.That(FirstMove(linedUp, 0).Y, Is.GreaterThan(0.0), "lined up: walks at the target, toward the gap");
        }

        [Test]
        public void BotFindsItsWayUpToItsTarget()
        {
            // On the steamer, abaft the deckhouse, its only target standing still on the
            // bridge: round the deckhouse, up to the boat deck, up to the bridge.
            ShipLayout layout = TestData.Layout("steamer");
            int bridge = TestData.PlatformNamed(layout, "bridge");
            MatchConfig config = TestData.Config(2, null, Seed, layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-10.5, 0.0, 2.5));
            Sims.Place(sim, 1, new Vec3(-2.5, layout.Platforms[bridge].Height, 0.0));
            List<InputSource> sources = new List<InputSource> { new BotInputSource(0, Profile(), config), new InputSource() };
            MatchRunner runner = new MatchRunner(sim, sources);
            bool reached = false;
            for (int tick = 0; tick < 30 * Ticks.Rate; tick++)
            {
                runner.Step();
                if (sim.State.Seats[0].Surface == bridge)
                {
                    reached = true;
                    break;
                }
            }

            Assert.That(reached, Is.True, "the bot climbed to the bridge");
        }

        /// <summary>
        /// The last tick, of 300 seconds of a runner's sinking, any spot edge_margin inside the
        /// deck was still dry.
        /// </summary>
        private static int LastDry(MatchRunner runner, MatchConfig config)
        {
            Rect2 area = config.Ship.Platforms[0].Area.Grow(-Profile().EdgeMarginM);
            int lastDry = -1;
            for (int tick = 0; tick < 300 * Ticks.Rate; tick++)
            {
                ShipPose pose = runner.Sim.Schedule.PoseAt(tick);
                foreach (Vec2 corner in new[] { area.Position, area.End, new Vec2(area.Position.X, area.End.Y) })
                {
                    if (!runner.Sim.Surfaces.Wet(new Vec3(corner.X, 0.0, corner.Y), pose))
                    {
                        lastDry = tick;
                    }
                }
            }

            return lastDry;
        }

        [Test]
        public void LoneBotStaysDryWhileItCan()
        {
            MatchConfig config = TestData.Config(1, TestData.FixtureScenario("flat"), Seed);
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, Steady()));
            Sims.Place(runner.Sim, 0, Vec3.Zero);
            List<SimEvent> events = runner.Run(300 * Ticks.Rate);
            PlayerState bot = runner.Sim.State.Seats[0];
            Assert.That(bot.IsOut(), Is.True, "the sea takes everyone in the end");

            // The last moment any spot edge_margin inside the deck was still dry — over the
            // whole sinking, not just while the bot was in.
            int lastDry = LastDry(runner, config);
            Assert.That(bot.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(Kinds(events), Has.No.Member(SimEvent.EventKind.Fell), "the sea came up over the deck under it");
            Assert.That(bot.OutTick, Is.GreaterThan(lastDry - Ticks.Rate), "it held out until the deck ran out");
        }

        [Test]
        public void ALoneBotStaysOutOfTheSeaFromEverySpawn()
        {
            // Alone on the steamer as it starts to sink, the shipped normal bot — lapses and
            // all — from each spawn: nobody to go at, so it makes for the high ground, round
            // the boat deck's stairs and past the gaps in the railings. Within the first minute
            // no floor it can reach floods but the hold's, which it climbs out of in time.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario sinking = TestData.FixtureScenario("steamer");
            foreach (Vec3 spawn in layout.Spawns)
            {
                MatchRunner runner = Bots(TestData.Config(1, sinking, Seed, layout));
                Sims.Place(runner.Sim, 0, spawn);
                int entered = -1;
                foreach (SimEvent simEvent in runner.Run(60 * Ticks.Rate))
                {
                    if (simEvent.Kind == SimEvent.EventKind.EnteredWater && entered == -1)
                    {
                        entered = simEvent.Tick;
                    }
                }

                Assert.That(entered, Is.EqualTo(-1), "from " + spawn + ": in the sea at tick " + entered);
            }
        }

        [Test]
        public void ANormalBotsLapseNeverWalksItIntoTheSea()
        {
            // The normal bot lapsing half the time — a second's random walk every other second
            // or so — on the flat deck as it sinks: its lapses keep off the water and the
            // deck's open ends, so it holds out as long as a steady one, until the deck runs out.
            BotProfile profile = Profile().Copy();
            profile.MistakeRate = 0.5;
            MatchConfig config = TestData.Config(1, TestData.FixtureScenario("flat"), Seed);
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, profile));
            Sims.Place(runner.Sim, 0, Vec3.Zero);
            List<SimEvent> events = runner.Run(300 * Ticks.Rate);
            PlayerState bot = runner.Sim.State.Seats[0];
            int lastDry = LastDry(runner, config);
            Assert.That(Kinds(events), Has.No.Member(SimEvent.EventKind.Fell), "no lapse walked it off the deck");
            Assert.That(bot.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(bot.OutTick, Is.GreaterThan(lastDry - Ticks.Rate), "it held out until the deck ran out");
        }

        [Test]
        public void TwoBotsInThePocketByTheBoatRampFindTheWayOut()
        {
            // The bow going down, the sea a few metres forward: two bots in the pocket between
            // the deckhouse's forward wall, the side of the starboard stair up to the boat deck
            // and the hatch. The way up to the poop lies straight across the stair's side; the
            // way out is round — through the deckhouse, or the long way about the hatch.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario sinking = TestData.ScenarioOf(
                new[] { new[] { 0.0, 2.6, 7.0, -3.0 }, new[] { 30.0, 3.35, 10.0, -5.0 } });
            MatchSim sim = MatchSim.Create(TestData.Config(2, sinking, Seed, layout));
            Vec3 pocket = new Vec3(3.4, 0.0, 1.5);
            Sims.Place(sim, 0, pocket, 180.0);
            Sims.Place(sim, 1, new Vec3(3.5, 0.0, 0.6));
            MatchConfig config = sim.Config;
            List<InputSource> sources = new List<InputSource>
            {
                new BotInputSource(0, Steady(), config), new BotInputSource(1, Steady(), config),
            };
            MatchRunner runner = new MatchRunner(sim, sources);
            List<SimEvent.EventKind> kinds = new List<SimEvent.EventKind>();
            bool gotOut = false;
            while (!gotOut && runner.Tick() < 15 * Ticks.Rate)
            {
                kinds.AddRange(Kinds(runner.Step()));
                gotOut = true;
                for (int seat = 0; seat < 2; seat++)
                {
                    gotOut = gotOut && Flat(sim.State.Seats[seat].Pos, pocket) > 4.0;
                }
            }

            Assert.That(gotOut, Is.True, "both got out of the pocket");

            // Up on the poop deck they may fight it out; on the way there, nobody went in.
            Assert.That(kinds, Has.No.Member(SimEvent.EventKind.EnteredWater), "and neither went into the sea");
        }

        private static double Flat(Vec3 a, Vec3 b)
        {
            return new Vec2(a.X - b.X, a.Z - b.Z).Length();
        }

        /// <summary>
        /// Every look a seat's brain sends over so many ticks, shown the same
        /// view of a sim each time, with a profile's knobs.
        /// </summary>
        private static List<int> Looks(MatchSim sim, int seat, BotProfile profile, int ticks)
        {
            BotInputSource source = new BotInputSource(seat, profile, sim.Config);
            List<int> looks = new List<int>();
            for (int tick = 0; tick < ticks; tick++)
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                looks.Add(source.NextFrame(tick)!.Value.LookYaw);
            }

            return looks;
        }

        [Test]
        public void BotLooksTowardItsTarget()
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(-4.0, 0.0, 1.0), 0.0);
            Sims.Place(sim, 1, new Vec3(-7.0, 0.0, -2.0));
            List<int> looks = Looks(sim, 0, Profile(), Ticks.Rate);
            double toward = new Vec2(-3.0, -3.0).Angle();
            double off = SimMath.AngleDifference(InputFrame.YawAngle(looks[looks.Count - 1]), toward);
            Assert.That(Math.Abs(off), Is.LessThan(SimMath.DegToRad(Profile().AimErrorDeg + 0.1)), "it looks at its target");
            Assert.That(looks[0], Is.Not.EqualTo(looks[looks.Count - 1]), "having turned to do it");
        }

        [Test]
        public void BotTurnRateIsCappedByItsProfile()
        {
            // Its target is right behind it: half a turn to make.
            foreach (double turnRateDeg in new[] { Profile().TurnRateDeg, 90.0 })
            {
                BotProfile profile = Profile().Copy();
                profile.TurnRateDeg = turnRateDeg;
                MatchSim sim = Sims.Sim(2);
                Sims.Place(sim, 0, Vec3.Zero, 0.0);
                Sims.Place(sim, 1, new Vec3(-3.0, 0.0, 0.0));
                List<int> looks = Looks(sim, 0, profile, 3 * Ticks.Rate);
                double most = turnRateDeg / 360.0 * InputFrame.YawSteps / Ticks.Rate;
                int fastest = 0;
                int previous = sim.State.Seats[0].LastLook;
                foreach (int look in looks)
                {
                    int turn = SimMath.PosMod(look - previous, InputFrame.YawSteps);
                    fastest = Math.Max(fastest, Math.Min(turn, InputFrame.YawSteps - turn));
                    previous = look;
                }

                Assert.That((double)fastest, Is.EqualTo(most).Within(0.5), turnRateDeg + "°/s: never faster");
                double behind = SimMath.AngleDifference(InputFrame.YawAngle(looks[looks.Count - 1]), Math.PI);
                Assert.That(
                    Math.Abs(behind), Is.LessThan(SimMath.DegToRad(profile.AimErrorDeg + 0.1)), "and it gets there");
            }
        }

        /// <summary>
        /// The normal profile with its reads forced: brace_read and charge_read. It spars no
        /// more, as once the ship founders: a charge is a charge.
        /// </summary>
        private static BotProfile Reading(double brace, double charge)
        {
            BotProfile profile = Steady().Copy();
            profile.BraceRead = brace;
            profile.ChargeRead = charge;
            profile.SparMarginM = 0.0;
            return profile;
        }

        [Test]
        public void BotBracesAgainstAFacingWindup()
        {
            BrawlRules rules = TestData.Rules();

            // Seat 0 winds up a shove that would land on the bot, seat 1, which faces away —
            // its own shove could not land, so a brace is its answer.
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 0.0);
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, InputFrame.Shove)));
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Windup));
            Dictionary<string, object> winding = sim.Snapshot();

            // The same windup turned away from the bot, and the same one thrown and spent.
            Dictionary<string, object> turned = Snapshots.Deep(winding);
            Snapshots.Seats(turned)[0]["facing"] = Math.PI;
            Dictionary<string, object> spent = Snapshots.Deep(winding);
            Snapshots.Seats(spent)[0]["action"] = (int)PlayerState.PlayerAction.Recovery;
            string[] cases = { "reads it", "no read", "turned away", "spent" };
            Dictionary<string, object>[] seen = { winding, winding, turned, spent };
            Dictionary<string, InputFrame> answers = new Dictionary<string, InputFrame>();
            for (int index = 0; index < cases.Length; index++)
            {
                BotInputSource source = new BotInputSource(
                    1, Reading(cases[index] == "no read" ? 0.0 : 1.0, 0.0), sim.Config);
                source.Observe(seen[index], sim.Pose());
                answers[cases[index]] = source.NextFrame(sim.State.Tick)!.Value;
            }

            // Read again and again, it stands still and turns, at its turn rate, to look at
            // the shover: the brace covers where it looks.
            BotInputSource reader = new BotInputSource(1, Reading(1.0, 0.0), sim.Config);
            List<int> looks = new List<int>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                reader.Observe(winding, sim.Pose());
                InputFrame frame = reader.NextFrame(sim.State.Tick + tick)!.Value;
                Assert.That(frame.Buttons, Is.EqualTo(InputFrame.Brace), "braced");
                Assert.That(frame.Move, Is.EqualTo(Vec2i.Zero), "still");
                looks.Add(frame.LookYaw);
            }

            Assert.That(answers["reads it"].Buttons, Is.EqualTo(InputFrame.Brace), "it braces");
            Assert.That(looks[0], Is.Not.EqualTo(looks[looks.Count - 1]), "turning");
            Assert.That(looks[looks.Count - 1], Is.EqualTo(InputFrame.QuantizeYaw(Math.PI)), "to look at the shover");
            Assert.That(answers["no read"].Buttons, Is.EqualTo(0), "without the read, no brace");
            Assert.That(answers["turned away"].Buttons, Is.EqualTo(0), "a windup that would miss, no brace");
            Assert.That(answers["spent"].Buttons, Is.EqualTo(0), "a shove already thrown, no brace");
        }

        [Test]
        public void ABotClimbingOutDoesNotBrace()
        {
            BrawlRules rules = TestData.Rules();

            // Seat 0 winds up a shove that would land on the bot, seat 1, in the forward hold.
            // With the hold's floor well above the sea the bot braces; with it within the
            // climb margin it keeps climbing — rooted, it would drown there.
            Vec3 botAt = new Vec3(9.0, -2.6, -2.0);
            Vec3 shoverAt = botAt - new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0);
            string[] cases = { "dry", "climbing" };
            double[] floorAboveSea = { 1.8, Profile().ClimbMarginM * 0.5 };
            bool[] braced = new bool[2];
            for (int index = 0; index < 2; index++)
            {
                ShipLayout layout = TestData.Layout("steamer");
                double sink = layout.Freeboard + botAt.Y - floorAboveSea[index];
                SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, sink, 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(2, sinking, layout);
                Sims.Place(sim, 0, shoverAt, 0.0);
                Sims.Place(sim, 1, botAt, 0.0);
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, InputFrame.Shove)));
                Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Windup), cases[index]);
                BotInputSource source = new BotInputSource(1, Reading(1.0, 0.0), sim.Config);
                source.Observe(sim.Snapshot(), sim.Pose());
                braced[index] = source.NextFrame(sim.State.Tick)!.Value.IsHeld(InputFrame.Brace);
            }

            Assert.That(braced[0], Is.True, "it braces on a dry floor");
            Assert.That(braced[1], Is.False, "climbing out, it does not stop to brace");
        }

        [Test]
        public void BotChargesABracingTarget()
        {
            BrawlRules rules = TestData.Rules();

            // The bot, seat 0, faces seat 1 in reach; seat 1 braces facing it.
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 180.0);
            InputFrame brace = Sims.Frame(1, Vec2.Zero, InputFrame.Brace, 180.0);
            Sims.Step(sim, Sims.Frames(brace));
            Assert.That(sim.State.Seats[1].Bracing, Is.True);
            BotInputSource source = new BotInputSource(0, Reading(0.0, 1.0), sim.Config);
            int held = 0;
            PlayerState target = sim.State.Seats[1];
            while (!target.IsStaggered() && held <= 2 * Ticks.Rate)
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
                if (frame.IsHeld(InputFrame.Shove))
                {
                    held += 1;
                }

                sim.Step(new InputFrame?[] { frame, brace });
            }

            Assert.That(held, Is.EqualTo(Ticks.FromSeconds(rules.ChargeFull)), "held for a full charge");
            Assert.That(target.IsStaggered(), Is.True, "the charge broke the brace");
            Assert.That(Sims.Sent(target).Length(), Is.EqualTo(rules.ChargedKnockback).Within(0.0001));
        }

        [Test]
        public void LoneBotClimbsOutBeforeItsFloorFloods()
        {
            // Alone on the steamer as it sinks, from the forward hold — the first room to flood
            // — and from a cabin aft: the bot is out of the lower deck before the sea reaches
            // the room it started in.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario sinking = TestData.FixtureScenario("steamer");
            foreach (Vec3 start in new[] { new Vec3(8.0, -2.6, -2.0), new Vec3(-7.0, -2.6, 2.8) })
            {
                int room = layout.RoomAt(start, 0.01);
                Assert.That(room, Is.Not.EqualTo(-1), start + " is in a room");
                MatchConfig config = TestData.Config(1, sinking, Seed, layout);
                MatchRunner runner = Bots(config);
                Sims.Place(runner.Sim, 0, start);

                // The first tick any corner of that room's floor is under.
                Rect2 area = layout.Rooms[room].Area;
                Vec2[] corners =
                {
                    area.Position,
                    area.End,
                    new Vec2(area.Position.X, area.End.Y),
                    new Vec2(area.End.X, area.Position.Y),
                };
                int floods = -1;
                for (int tick = 0; tick < 150 * Ticks.Rate; tick++)
                {
                    ShipPose pose = runner.Sim.Schedule.PoseAt(tick);
                    foreach (Vec2 corner in corners)
                    {
                        if (floods == -1 && runner.Sim.Surfaces.Wet(new Vec3(corner.X, -2.6, corner.Y), pose))
                        {
                            floods = tick;
                        }
                    }
                }

                string name = layout.Rooms[room].Name;
                Assert.That(floods, Is.GreaterThan(0), name + " floods");
                runner.Run(floods);
                PlayerState bot = runner.Sim.State.Seats[0];
                Assert.That(bot.IsOut(), Is.False, name + ": still in when its floor floods");
                Assert.That(bot.Pos.Y, Is.GreaterThanOrEqualTo(0.0), name + ": up out of the lower deck by then");
            }
        }

        [Test]
        public void BotLeavesTheBridgeOnTheCollapseWarning()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(), new List<SinkEvent> { TestData.Collapse(5.0, "bridge") });
            MatchRunner runner = Bots(TestData.Config(1, scenario, Seed, layout));
            Sims.Place(runner.Sim, 0, new Vec3(-2.5, 4.7, 0.0));
            int bridge = TestData.PlatformNamed(layout, "bridge");
            PlayerState bot = runner.Sim.State.Seats[0];
            runner.Run(Ticks.FromSeconds(2.0));
            Assert.That(bot.Surface, Is.EqualTo(bridge), "it holds the high ground until the warning");
            runner.Run(Ticks.FromSeconds(3.0));
            Assert.That(bot.Surface, Is.Not.EqualTo(bridge), "off the bridge before it goes");
            Assert.That(bot.Pos.Y < 4.0, Is.True, "down off the bridge's ramp too");
            runner.Run(Ticks.FromSeconds(5.0));
            Assert.That(bot.IsOut(), Is.False);
        }

        [Test]
        public void BotAvoidsTheLowRailOnALurchWarning()
        {
            // Port goes down: a bot by the port rail walks to starboard while the lurch is
            // telegraphed, and braces through the swing — never jumps.
            SinkScenario scenario = TestData.WithEvents(
                Sims.Tilted(2.0, 0.0), new List<SinkEvent> { TestData.Lurch(2.0, -20.0) });
            MatchConfig config = TestData.Config(1, scenario, Seed);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, -2.5));
            BotInputSource source = new BotInputSource(0, Profile(), config);
            double startZ = sim.State.Seats[0].Pos.Z;
            int braced = 0;
            bool jumped = false;
            while (sim.State.Tick < Ticks.FromSeconds(5.0))
            {
                source.Observe(sim.Snapshot(), sim.Pose());
                InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
                sim.Step(new InputFrame?[] { frame });
                if (sim.Pose().Lurch != 0.0 && frame.IsHeld(InputFrame.Brace))
                {
                    braced += 1;
                }

                jumped = jumped || frame.IsHeld(InputFrame.Jump);
                if (sim.State.Tick == Ticks.FromSeconds(2.0))
                {
                    Assert.That(sim.State.Seats[0].Pos.Z, Is.GreaterThan(startZ + 0.5), "away from the port rail");
                }
            }

            Assert.That(braced, Is.GreaterThan(Ticks.Rate), "braced through the swing");
            Assert.That(jumped, Is.False, "and never jumped");
            Assert.That(sim.State.Seats[0].IsOut(), Is.False);
        }

        /// <summary>A seat that presses one way from a tick on, and stands still before it.</summary>
        private sealed class Pressing : InputSource
        {
            private readonly int _seat;
            private readonly int _fromTick;
            private readonly Vec2 _move;

            public Pressing(int pressingSeat, int pressingFrom, Vec2 toward)
            {
                _seat = pressingSeat;
                _fromTick = pressingFrom;
                _move = toward;
            }

            public override InputFrame? NextFrame(int tick)
            {
                Vec2 pressed = tick >= _fromTick ? _move : Vec2.Zero;
                return new InputFrame(_seat, tick, InputFrame.Quantize(pressed));
            }
        }

        [Test]
        public void SwimmingBotHeadsForAClimbableEdge()
        {
            // Three metres out from the flat deck's side, the deck 0.4 m out of the sea.
            MatchConfig config = TestData.Config(2, null, Seed, Sims.LowDeck(0.4));
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 7.0));
            Assert.That(FirstMove(sim, 0).Y, Is.LessThan(0.0), "it swims for the side");
            List<InputSource> sources = new List<InputSource> { new BotInputSource(0, Profile(), config), new InputSource() };
            List<SimEvent> events = new MatchRunner(sim, sources).Run(Ticks.FromSeconds(config.Rules.ColdMeter));
            PlayerState bot = sim.State.Seats[0];
            Assert.That(bot.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "and climbs out before the cold takes it");
            Assert.That(bot.Surface, Is.EqualTo(0));
            Assert.That(Kinds(events), Has.Member(SimEvent.EventKind.ClimbedOut));
        }

        [Test]
        public void SwimmingBotClimbsABoardingLadder()
        {
            // Over the steamer's side at the start, the main deck 3.4 m up: only the ladder
            // reaches it.
            ShipLayout layout = TestData.Layout("steamer");
            MatchConfig config = TestData.Config(2, TestData.Scenario("steamer_open_sea"), Seed, layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 1, new Vec3(-17.0, 1.2, 0.0));
            Sims.Swim(sim, 0, new Vec3(5.0, 0.0, 8.0));
            List<InputSource> sources = new List<InputSource> { new BotInputSource(0, Profile(), config), new InputSource() };
            List<SimEvent> events = new MatchRunner(sim, sources).Run(Ticks.FromSeconds(config.Rules.ColdMeter + 3.0));
            PlayerState bot = sim.State.Seats[0];
            Assert.That(bot.IsOut(), Is.False, "the cold did not take it");
            Assert.That(bot.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            List<SimEvent> climbed = Sims.Of(events, SimEvent.EventKind.ClimbedOut);
            Assert.That(climbed.Count, Is.EqualTo(1), "it climbed out once");
            if (climbed.Count != 0)
            {
                Assert.That(TestData.NameOf(layout, climbed[0].Surface), Is.EqualTo("main deck"), "up the ladder");
            }
        }

        [Test]
        public void DeckBotShovesAClimberBack()
        {
            // Seat 0 swims beside the flat deck, 0.4 m out of the sea, and after a second
            // presses in to climb out; the bot stands on the deck within its guard range. It
            // spars no more, as once the ship founders: a sparring bot lets a climber up.
            MatchConfig config = TestData.Config(2, null, Seed, Sims.LowDeck(0.4));
            MatchSim sim = MatchSim.Create(config);
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 4.6));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 2.4), 90.0);
            BotProfile profile = Profile().Copy();
            profile.SparMarginM = 0.0;
            List<InputSource> sources = new List<InputSource>
            {
                new Pressing(0, Ticks.Rate, new Vec2(0.0, -1.0)), new BotInputSource(1, profile, config),
            };
            MatchRunner runner = new MatchRunner(sim, sources);
            List<SimEvent> knocked = new List<SimEvent>();
            bool climbed = false;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in runner.Step())
                {
                    if (simEvent.Kind == SimEvent.EventKind.KnockedBackIn)
                    {
                        knocked.Add(simEvent);
                    }

                    climbed = climbed || (simEvent.Kind == SimEvent.EventKind.ClimbedOut && knocked.Count == 0);
                }

                if (knocked.Count != 0)
                {
                    break;
                }
            }

            Assert.That(climbed, Is.False, "the climber never got up");
            Assert.That(knocked.Count, Is.EqualTo(1), "the bot shoved it back in");
            Assert.That(knocked[0].Seat, Is.EqualTo(0));
            Assert.That(knocked[0].Credit, Is.EqualTo(1));
        }

        /// <summary>Seat 0 a bot of a profile, every other seat one of others or standing still.</summary>
        private static (BotInputSource Source, MatchRunner Runner) WithBot(
            MatchSim sim, BotProfile profile, List<InputSource>? others = null)
        {
            BotInputSource source = new BotInputSource(0, profile, sim.Config);
            List<InputSource> sources = new List<InputSource> { source };
            for (int seat = 1; seat < sim.Config.Seats; seat++)
            {
                sources.Add(others != null && seat - 1 < others.Count ? others[seat - 1] : new InputSource());
            }

            return (source, new MatchRunner(sim, sources));
        }

        [Test]
        public void LurchFarFromTheLowSideKeepsPlaceAndTarget()
        {
            // Port goes down; the bot, five metres from the port side, is after a seat far aft.
            // It carries on after it through the warning — no walk for the high side — and
            // braces where it stands through the swing.
            SinkScenario scenario = TestData.WithEvents(
                Sims.Tilted(2.0, 0.0), new List<SinkEvent> { TestData.Lurch(2.0, -20.0) });
            MatchSim sim = MatchSim.Create(TestData.Config(2, scenario, Seed));
            Sims.Place(sim, 0, new Vec3(4.0, 0.0, 1.0), 180.0);
            Sims.Place(sim, 1, new Vec3(-12.0, 0.0, 1.0));
            (BotInputSource source, MatchRunner runner) = WithBot(sim, Steady());
            PlayerState bot = sim.State.Seats[0];
            int warnedAt = Ticks.FromSeconds(1.0);
            int swingAt = Ticks.FromSeconds(2.0);
            runner.Run(warnedAt);
            double warnedX = bot.Pos.X;
            int braced = 0;
            while (sim.State.Tick < Ticks.FromSeconds(5.0))
            {
                runner.Step();
                Assert.That(source.Brain.Target, Is.EqualTo(1), "its target, kept at " + sim.State.Tick);
                Assert.That(bot.Pos.Z, Is.EqualTo(1.0).Within(0.5), "not off to the high side at " + sim.State.Tick);
                if (sim.State.Tick == swingAt)
                {
                    Assert.That(bot.Pos.X, Is.LessThan(warnedX - 1.0), "it went on after its target in the warning");
                }

                if (sim.Pose().Lurch != 0.0 && bot.Bracing)
                {
                    braced += 1;
                }
            }

            Assert.That(braced, Is.GreaterThan(Ticks.Rate), "braced where it stood through the swing");
            Assert.That(bot.IsOut(), Is.False);
        }

        [Test]
        public void BracingBotLetsGoToStepBackFromTheEdge()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Railings = new List<ShipRailing>();

            // Seat 1 winds up at the bot, seat 0, from beside it; the bot stands half a metre
            // from an open edge. Rooted in a brace it would stay there: it steps back instead.
            MatchSim sim = MatchSim.Create(TestData.Config(2, null, Seed, layout));
            Sims.Place(sim, 0, new Vec3(0.0, 0.0, 3.5), 180.0);
            Sims.Place(sim, 1, new Vec3(-((rules.BodyRadius * 2.0) + 0.3), 0.0, 3.5), 0.0);
            Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Zero, InputFrame.Shove)));
            BotInputSource source = new BotInputSource(0, Reading(1.0, 0.0), sim.Config);
            source.Observe(sim.Snapshot(), sim.Pose());
            InputFrame frame = source.NextFrame(sim.State.Tick)!.Value;
            Assert.That(source.Brain.Does, Is.EqualTo(BotBrain.Intent.Brace), "it read the windup");
            Assert.That(frame.IsHeld(InputFrame.Brace), Is.False, "but braces not at the edge");
            Assert.That(frame.MoveVector().Y, Is.LessThan(0.0), "it steps back from it");
        }

        /// <summary>A seat that braces every tick, looking astern (toward -x).</summary>
        private sealed class Bracing : InputSource
        {
            private readonly int _seat;

            public Bracing(int bracingSeat)
            {
                _seat = bracingSeat;
            }

            public override InputFrame? NextFrame(int tick)
            {
                return new InputFrame(_seat, tick, Vec2i.Zero, InputFrame.Brace, InputFrame.YawSteps / 2);
            }
        }

        [Test]
        public void BotNeverPressesAShoveIntoItsOwnRecovery()
        {
            // A braced seat in reach takes a tap without flying off, so the bot could shove it
            // again at once — but its view of itself is reaction_ticks old. Tapping, or charging,
            // no press it makes comes while it is still busy with its last: each one is heeded.
            // A full charge breaks the brace and sends the seat flying, over a railing it may be,
            // which ends the bout: a charging bot is held to a second press, a tapping one to more.
            BrawlRules rules = TestData.Rules();
            foreach (double chargeRead in new[] { 0.0, 1.0 })
            {
                MatchSim sim = Sims.Sim(2);
                Sims.Place(sim, 0, Vec3.Zero, 0.0);
                Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 180.0);
                List<InputSource> others = new List<InputSource> { new Bracing(1) };
                MatchRunner runner = WithBot(sim, Reading(0.0, chargeRead), others).Runner;
                PlayerState bot = sim.State.Seats[0];
                int presses = 0;
                int unheeded = 0;
                bool charged = false;
                for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
                {
                    bool busy = bot.Action != PlayerState.PlayerAction.Idle || bot.IsStaggered();
                    int before = bot.LastButtons;
                    runner.Step();
                    if ((bot.LastButtons & InputFrame.Shove) != 0 && (before & InputFrame.Shove) == 0)
                    {
                        presses += 1;
                        unheeded += busy ? 1 : 0;
                    }

                    charged = charged || bot.Action == PlayerState.PlayerAction.Charge;
                }

                int least = chargeRead > 0.0 ? 2 : 3;
                Assert.That(presses, Is.GreaterThanOrEqualTo(least), "charge read " + chargeRead + ": it kept shoving");
                Assert.That(unheeded, Is.EqualTo(0), "charge read " + chargeRead + ": and every press was heeded");
                Assert.That(charged, Is.EqualTo(chargeRead > 0.0), "charge read " + chargeRead + ": charging on the read");
            }
        }

        [Test]
        public void SwimmerSwimsRoundToAWayOutItCannotReachStraight()
        {
            // The sea 1.5 m under the main deck, the forward hold flooded: under the deck's
            // overhang beside the hold, the hold's side stands across every straight swim to a
            // way out. Round the overhang's edge, the starboard boarding ladder is one.
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard - 1.5, 0.0, 0.0 } });
            MatchConfig config = TestData.Config(2, sinking, Seed, layout);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 1, new Vec3(-17.0, 1.2, 0.0));
            Sims.Swim(sim, 0, new Vec3(6.0, 0.0, 4.4));
            PlayerState swimmer = sim.State.Seats[0];
            double reach = swimmer.Cold * rules.SwimSpeed;
            Assert.That(
                sim.Surfaces.NearestClimb(swimmer.Pos, sim.Pose(), rules, reach, rules.ClimbReach),
                Is.Null,
                "no way straight out");
            MatchRunner runner = WithBot(sim, Profile()).Runner;
            List<SimEvent> events = runner.Run(Ticks.FromSeconds(rules.ColdMeter + 2.0));
            List<SimEvent> climbed = Sims.Of(events, SimEvent.EventKind.ClimbedOut);
            Assert.That(swimmer.IsOut(), Is.False, "the cold did not take it");
            Assert.That(climbed.Count, Is.EqualTo(1), "it climbed out");
        }

        [Test]
        public void BotIsNotPinnedInTheBayBetweenTheBoatDeckRamps()
        {
            // In the bay forward of the deckhouse, between the hatch and the starboard ramp up
            // to the boat deck, its target up on the boat deck: it finds the ramp's foot.
            ShipLayout layout = TestData.Layout("steamer");
            MatchSim sim = Sims.Sim(2, null, layout);
            Sims.Place(sim, 0, new Vec3(5.0, 0.0, 1.5), 180.0);
            Sims.Place(sim, 1, new Vec3(1.0, 2.5, 2.5));
            int boatDeck = TestData.PlatformNamed(layout, "boat deck");
            MatchRunner runner = WithBot(sim, Steady()).Runner;
            bool reached = false;
            for (int tick = 0; tick < 10 * Ticks.Rate; tick++)
            {
                runner.Step();
                if (sim.State.Seats[0].Surface == boatDeck)
                {
                    reached = true;
                    break;
                }
            }

            Assert.That(reached, Is.True, "up on the boat deck");
        }

        [Test]
        public void BotLeavingTheBridgeDoesNotDitherAtTheRampFoot()
        {
            // Off the bridge on its collapse warning, down its ramp to the boat deck: from the
            // ramp's foot the bot keeps going one way, never back and forth. Her level and lifted
            // clear of the sea, so nothing of her is under water: at rest on her waterline the
            // stokehold's floor (#74) stands in the sea, and the bot, seeing a share of her
            // flooded, would walk a narrower margin than this test is about.
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.WithEvents(
                Sims.Tilted(0.0, 0.0), new List<SinkEvent> { TestData.Collapse(5.0, "bridge") });
            MatchSim sim = MatchSim.Create(TestData.Config(2, scenario, Seed, layout));
            Sims.Place(sim, 0, new Vec3(-2.5, 4.7, 0.0));
            Sims.Place(sim, 1, new Vec3(-17.5, 1.2, -2.5));

            // Going at the seat on her main deck, wherever it stands (TestData.GoesAtAnyone): the
            // way there from the ramp's foot is what this is about.
            MatchRunner runner = WithBot(sim, TestData.GoesAtAnyone(Steady())).Runner;
            PlayerState bot = sim.State.Seats[0];
            int boatDeck = TestData.PlatformNamed(layout, "boat deck");
            while (bot.Surface != boatDeck && sim.State.Tick < Ticks.FromSeconds(6.0))
            {
                runner.Step();
            }

            Assert.That(bot.Surface, Is.EqualTo(boatDeck), "down on the boat deck");
            int reversals = 0;
            Vec2 last = Vec2.Zero;
            Vec3 from = bot.Pos;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                runner.Step();
                InputFrame frame = runner.InputLog.Frame(sim.State.Tick - 1, 0)!.Value;
                Vec2 move = frame.MoveVector();
                if (move != Vec2.Zero && last != Vec2.Zero && move.Dot(last) < 0.0)
                {
                    reversals += 1;
                }

                if (move != Vec2.Zero)
                {
                    last = move;
                }
            }

            Assert.That(reversals, Is.LessThanOrEqualTo(1), "no dithering");
            Assert.That(bot.Pos.DistanceTo(from), Is.GreaterThan(2.0), "it got clear of the ramp's foot");
        }
    }
}

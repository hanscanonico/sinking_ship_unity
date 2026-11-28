using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_determinism.gd: same seed + same input log
    /// ⇒ same digest (D4), and FromSnapshot(Snapshot()) continues exactly (D5).
    ///
    /// The golden match is seed 1701 with eight seats, every one a bot — what
    /// `make match SEED=1701` prints. Its transcript is recorded once for every platform and
    /// runtime (R6, Goldens): sim/Core.Tests/Golden/golden_1701_8.txt, written by
    /// tools/goldens.py; the editor's Mono is held to the same file (MonoMatchTests).
    /// The transcript and the digest are this build's own, never Godot's: a long match
    /// drifts apart from Godot's (docs/porting.md).
    /// </summary>
    [Category("Matches")]
    public class DeterminismTests
    {
        private const long GoldenSeed = 1701;
        private const int GoldenSeats = 8;

        /// <summary>`make match`'s STOP (MatchArgs): no match is capped, the tool stops one still on.</summary>
        private const int MaxTicks = 900 * Ticks.Rate;

        /// <summary>
        /// The golden match's opening — past the hit, into the flooding — where the checks
        /// that play it again stop: twice in process, its replay, its continuation. The golden
        /// transcript alone takes it to its end.
        /// </summary>
        private const int CheckedTicks = 100 * Ticks.Rate;
        private const int ResumeEvery = 7;

        /// <summary>The golden match's opening, played once for every test that only reads it.</summary>
        private static readonly Lazy<(MatchRunner Runner, string Transcript)> Opened =
            new Lazy<(MatchRunner Runner, string Transcript)>(() => Play());

        /// <summary>
        /// The golden match played to its end, once for the suite: from SH26 it lasts minutes
        /// (the sinking is the physics').
        /// </summary>
        private static readonly Lazy<(MatchRunner Runner, string Transcript)> Golden =
            new Lazy<(MatchRunner Runner, string Transcript)>(() => Play(MaxTicks));

        private static MatchConfig DefaultConfig()
        {
            return MatchConfig.FromRules(TestData.MatchRules(), GoldenSeed, GoldenSeats);
        }

        /// <summary>
        /// The golden match, every seat a bot as `make match` seats them, stopped at so many
        /// ticks, and its transcript.
        /// </summary>
        private static (MatchRunner Runner, string Transcript) Play(int maxTicks = CheckedTicks)
        {
            MatchConfig config = DefaultConfig();
            MatchRunner runner = TestData.BotsOnly(config);
            MatchTranscript told = new MatchTranscript();
            told.Hit(runner.Sim.Schedule);
            told.Goal(runner.Sim.Config);
            told.Bonuses(runner.Sim.Config);
            while (!runner.IsOver() && runner.Tick() < maxTicks)
            {
                told.Add(runner.Step());
            }

            told.Finish(runner);
            return (runner, told.Text());
        }

        [Test]
        public void SameSeedTwiceInProcess()
        {
            (MatchRunner Runner, string Transcript) first = Opened.Value;
            (MatchRunner Runner, string Transcript) second = Play();
            MatchRunner runner = first.Runner;
            Assert.That(runner.Tick(), Is.EqualTo(CheckedTicks), "played to the check's stop");
            Assert.That(runner.Digest.Hex(), Is.Not.EqualTo(""));
            Assert.That(second.Runner.Digest.Hex(), Is.EqualTo(runner.Digest.Hex()));
            Assert.That(second.Transcript, Is.EqualTo(first.Transcript));
            Assert.That(Snapshots.Differs(second.Runner.Snapshot, runner.Snapshot), Is.EqualTo(""));
        }

        [Test]
        public void ReplayFromLogMatchesDigest()
        {
            MatchRunner played = Opened.Value.Runner;
            MatchConfig config = played.Sim.Config;
            Assert.That(played.InputLog.Matches(config), Is.True);
            MatchRunner replay = new MatchRunner(MatchSim.Create(config), played.InputLog.ReplaySources());
            while (!replay.IsOver() && replay.Tick() <= played.InputLog.LastTick())
            {
                replay.Step();
            }

            Assert.That(replay.Tick(), Is.EqualTo(played.Tick()));
            Assert.That(replay.Digest.Hex(), Is.EqualTo(played.Digest.Hex()));
            Assert.That(Snapshots.Differs(replay.Snapshot, played.Snapshot), Is.EqualTo(""));

            MatchConfig changed = DefaultConfig();
            changed.Rules = changed.Rules.Copy();
            changed.Rules.Knockback += 1.0;
            Assert.That(played.InputLog.Matches(changed), Is.False, "a log refuses changed numbers");
        }

        [Test]
        [Category("Slow")]
        public void SnapshotContinuationIsExact()
        {
            MatchRunner played = Opened.Value.Runner;
            InputLog inputLog = played.InputLog;
            MatchConfig config = played.Sim.Config;

            // Re-run the match from its log, keeping every snapshot.
            MatchRunner replay = new MatchRunner(MatchSim.Create(config), inputLog.ReplaySources());
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>> { replay.Snapshot };
            while (!replay.IsOver() && replay.Tick() < played.Tick())
            {
                replay.Step();
                snapshots.Add(replay.Snapshot);
            }

            // From every ResumeEvery-th snapshot, and from the first snapshot with each
            // shove, stagger and fall in flight — a fall can be shorter than the stride,
            // and where it lands differs by platform — a sim rebuilt from it must step to
            // the same next second.
            Func<int, InputFrame?[]> goldenFrames = tick => Row(inputLog, tick, config.Seats);
            Dictionary<string, bool> covered = new Dictionary<string, bool>
            {
                { "shove", false }, { "stagger", false }, { "airborne", false },
            };
            for (int start = 0; start < snapshots.Count - 1; start++)
            {
                if (!NoteCoverage(snapshots[start], covered) && start % ResumeEvery != 0)
                {
                    continue;
                }

                if (!Continues(snapshots, start, config, goldenFrames))
                {
                    return;
                }
            }

            // On some platforms the golden match has no fall in flight at any tick, so two
            // walks stand in for one: off the flat deck through its railing's gap into the
            // sea, and off the steamer's poop deck down onto its main deck.
            MatchSim intoTheSea = Sims.Sim(2);
            Sims.Place(intoTheSea, 1, new Vec3(-10.0, 0.0, 0.0));
            Vec2 gap = Sims.RailGap(TestData.Layout("flat_deck").Platforms[0].Area.End.Y);
            Sims.Place(intoTheSea, 0, new Vec3(gap.X, 0.0, 3.0));
            MatchSim ontoADeck = Sims.Sim(2, null, TestData.Layout("steamer"));
            Sims.Place(ontoADeck, 1, new Vec3(5.0, 0.0, 4.2));
            Sims.Place(ontoADeck, 0, new Vec3(-14.6, 1.2, 1.2));
            (MatchSim Fall, Vec2 Way)[] walks = { (intoTheSea, Vec2.Down), (ontoADeck, Vec2.Right) };
            foreach ((MatchSim fall, Vec2 way) in walks)
            {
                InputFrame?[] walk = { Sims.Frame(0, way, 0, 0.0), Sims.Frame(1, Vec2.Zero, 0, 0.0) };
                List<Dictionary<string, object>> walked = new List<Dictionary<string, object>> { fall.Snapshot() };
                for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
                {
                    if (fall.IsOver())
                    {
                        break;
                    }

                    fall.Step(walk);
                    walked.Add(fall.Snapshot());
                }

                Func<int, InputFrame?[]> walkFrames = tick => walk;
                for (int start = 0; start < walked.Count - 1; start++)
                {
                    if ((int)Snapshots.Seats(walked[start])[0]["state"] != (int)PlayerState.PlayerBody.Airborne)
                    {
                        continue;
                    }

                    covered["airborne"] = true;
                    if (!Continues(walked, start, fall.Config, walkFrames))
                    {
                        return;
                    }
                }
            }

            foreach (KeyValuePair<string, bool> field in covered)
            {
                Assert.That(field.Value, Is.True, "the match resumes from a " + field.Key + " in flight");
            }
        }

        /// <summary>
        /// The golden match may hold no brace or charge on a platform, so a
        /// scripted duel carries them: seat 1 braces, seat 0 charges and breaks the brace,
        /// and both spend and wait for stamina, while seat 2, low to start with, braces
        /// until it is exhausted — a sim rebuilt from any of it must continue.
        /// </summary>
        [Test]
        public void ContinuationThroughBraceChargeAndStamina()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(3);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3((rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0), 180.0);
            Sims.Place(sim, 2, new Vec3(-5.0, 0.0, 0.0));
            sim.State.Seats[2].Stamina = rules.BraceDrain;
            int pressAt = Ticks.FromSeconds(rules.ChargeThreshold);
            int releaseAt = pressAt + Ticks.FromSeconds(rules.ChargeFull);
            Func<int, InputFrame?[]> duel = tick =>
            {
                int shove = tick >= pressAt && tick < releaseAt ? InputFrame.Shove : 0;
                int brace = tick < 2 * Ticks.Rate ? InputFrame.Brace : 0;
                return new InputFrame?[]
                {
                    Sims.Frame(0, Vec2.Zero, shove, 0.0),
                    Sims.Frame(1, Vec2.Zero, brace, 180.0),
                    Sims.Frame(2, Vec2.Zero, InputFrame.Brace, 0.0),
                };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                sim.Step(duel(tick));
                played.Add(sim.Snapshot());
            }

            Dictionary<string, bool> covered = new Dictionary<string, bool>
            {
                { "brace", false },
                { "charge", false },
                { "charged shove", false },
                { "regen wait", false },
                { "exhaustion", false },
            };
            for (int start = 0; start < played.Count - 1; start++)
            {
                bool seen = false;
                foreach (Dictionary<string, object> entry in Snapshots.Seats(played[start]))
                {
                    Dictionary<string, bool> inFlight = new Dictionary<string, bool>
                    {
                        { "brace", (bool)entry["bracing"] },
                        { "charge", (int)entry["action"] == (int)PlayerState.PlayerAction.Charge },
                        {
                            "charged shove",
                            (int)entry["action"] == (int)PlayerState.PlayerAction.Active && (int)entry["charge"] > 0
                        },
                        { "regen wait", (int)entry["stamina_wait"] > 0 },
                        { "exhaustion", (bool)entry["exhausted"] },
                    };
                    seen = Note(inFlight, covered) || seen;
                }

                if (seen && !Continues(played, start, sim.Config, duel))
                {
                    return;
                }
            }

            foreach (KeyValuePair<string, bool> field in covered)
            {
                Assert.That(field.Value, Is.True, "the duel resumes from a " + field.Key + " in flight");
            }
        }

        /// <summary>
        /// The golden match may climb nowhere on a platform, so a scripted scene carries
        /// the sea: beside a deck 0.4 m out of it, seat 0 swims, climbs, is shoved back
        /// in by seat 1 — both frozen in the hit-stop — and climbs out again to dry off,
        /// while seat 2 drops in from 2 m, dunks and floats up, the ship lurches, and a
        /// roof over the deck collapses under seat 3 — a sim rebuilt from any of it must
        /// continue.
        /// </summary>
        [Test]
        public void ContinuationThroughSwimmingAndClimbing()
        {
            ShipLayout layout = Sims.LowDeck(0.4);
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "roof";
            roof.Area = new Rect2(6.0, -2.0, 3.0, 4.0);
            roof.Height = 1.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>(layout.Platforms);
            platforms.Add(roof);
            layout.Platforms = platforms;
            SinkScenario scenario = TestData.WithEvents(
                TestData.Calm(),
                new List<SinkEvent> { TestData.Lurch(1.0, 5.0), TestData.Collapse(2.0, "roof", 0.5) });
            MatchSim sim = MatchSim.Create(TestData.Config(4, scenario, 1, layout));
            Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 4.6));
            Sims.Place(sim, 1, new Vec3(0.0, 0.0, 3.4), 90.0);
            Sims.Place(sim, 2, new Vec3(-6.0, 2.0, 5.5));
            Sims.Place(sim, 3, new Vec3(7.5, 1.0, 0.0));
            Func<int, InputFrame?[]> scene = tick =>
            {
                int shove = tick == 4 ? InputFrame.Shove : 0;
                return new InputFrame?[]
                {
                    Sims.Frame(0, new Vec2(0.0, -1.0), 0, -90.0),
                    Sims.Frame(1, Vec2.Zero, shove, 90.0),
                    Sims.Frame(2, Vec2.Zero, 0, 0.0),
                    Sims.Frame(3, Vec2.Zero, 0, 0.0),
                };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                sim.Step(scene(tick));
                played.Add(sim.Snapshot());
            }

            Dictionary<string, bool> covered = new Dictionary<string, bool>
            {
                { "swim", false },
                { "climb", false },
                { "dunk", false },
                { "knock back", false },
                { "drying off", false },
                { "hit-stop", false },
                { "lurch", false },
                { "fall from a collapse", false },
            };
            BrawlRules rules = sim.Config.Rules;
            for (int start = 0; start < played.Count - 1; start++)
            {
                bool seen = false;
                ShipPose pose = sim.Schedule.PoseAt(start);
                foreach (Dictionary<string, object> entry in Snapshots.Seats(played[start]))
                {
                    Vec3 vel = (Vec3)entry["vel"];
                    bool swimming = (int)entry["state"] == (int)PlayerState.PlayerBody.Swimming;
                    Dictionary<string, bool> inFlight = new Dictionary<string, bool>
                    {
                        { "swim", swimming },
                        { "climb", (int)entry["climb"] > 0 },
                        { "dunk", swimming && vel.Y != 0.0 },
                        { "knock back", swimming && (int)entry["stagger"] > 0 },
                        {
                            "drying off",
                            (int)entry["state"] == (int)PlayerState.PlayerBody.Grounded
                                && (double)entry["cold"] < rules.ColdMeter
                        },
                        { "hit-stop", (int)entry["hitstop"] > 0 },
                        { "lurch", pose.Lurch != 0.0 },
                        {
                            "fall from a collapse",
                            pose.Collapsed.Count != 0 && (int)entry["state"] == (int)PlayerState.PlayerBody.Airborne
                        },
                    };
                    seen = Note(inFlight, covered) || seen;
                }

                if (seen && !Continues(played, start, sim.Config, scene))
                {
                    return;
                }
            }

            foreach (KeyValuePair<string, bool> field in covered)
            {
                Assert.That(field.Value, Is.True, "the scene resumes from a " + field.Key + " in flight");
            }
        }

        /// <summary>
        /// The golden match may take no bonus, or spend no Double life, on a
        /// platform, so a scripted scene carries them (#310, #311): bonuses come to two holds under
        /// the flat deck on a jittered plan, seat 0 beside the first hold's spot takes each that
        /// comes there, the sea floods both 3 s in and takes any lying in the second, and seat 1,
        /// swimming on the last of its cold with a Double life, spends it — a sim rebuilt from any
        /// of it must continue.
        /// </summary>
        [Test]
        public void ContinuationWithBonusesInPlay()
        {
            MatchConfig config = TestData.Config(2, Sims.Flooding(3.0), GoldenSeed, TestData.BelowDecks(2));
            config.BonusRules = TestData.BonusRulesOf(0.5, 1.0, 0.4, 2);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, TestData.HoldSpot(0) - new Vec3(0.9, 0.0, 0.0), 0.0);
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, 6.0));
            sim.State.Seats[1].Bonuses = new List<int> { 0 };
            sim.State.Seats[1].Cold = 1.0;
            Func<int, InputFrame?[]> scene = tick =>
            {
                int grab = tick % 20 == 0 ? InputFrame.Grab : 0;
                return new InputFrame?[] { Sims.Frame(0, Vec2.Zero, grab, 0.0), Sims.Frame(1, Vec2.Zero, 0, 90.0) };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                sim.Step(scene(tick));
                played.Add(sim.Snapshot());
            }

            Dictionary<string, bool> covered = new Dictionary<string, bool>
            {
                { "aboard", false },
                { "taken", false },
                { "lost ahead", false },
                { "spare unspent", false },
                { "spare spent", false },
            };
            for (int start = 0; start < played.Count - 1; start++)
            {
                List<Dictionary<string, object>> seats = Snapshots.Seats(played[start]);
                Dictionary<string, bool> inFlight = new Dictionary<string, bool>
                {
                    { "aboard", ((List<Dictionary<string, object>>)played[start]["bonuses"]).Count != 0 },
                    { "taken", ((List<int>)seats[0]["bonuses"]).Count > 0 },
                    { "lost ahead", LostWithin(played, start) },
                    { "spare unspent", ((List<int>)seats[1]["bonuses"]).Count > 0 },
                    { "spare spent", ((List<int>)seats[1]["bonuses"]).Count == 0 && !(bool)seats[1]["out"] },
                };
                bool seen = Note(inFlight, covered);
                if (seen && !Continues(played, start, config, scene))
                {
                    return;
                }
            }

            foreach (KeyValuePair<string, bool> field in covered)
            {
                Assert.That(field.Value, Is.True, "the scene resumes from a bonus " + field.Key);
            }
        }

        /// <summary>
        /// What a seat's bonus gives it is worked out from the snapshot, never kept beside it
        /// (SeatRules, #316): on a deck out of the sea a hair under Strong arms' reach, seat 0 with
        /// High jump jumps twice, seat 2 shoves seat 1, which has Steady, and seat 3, swimming with
        /// Strong arms, climbs out onto the deck — a sim rebuilt from any tick of it continues
        /// exactly.
        /// </summary>
        [Test]
        public void ContinuationWithEachKindsEdgeInPlay()
        {
            ShipLayout deck = Sims.LowDeck(TestData.StrongArms().ClimbReach - 0.05);
            MatchConfig config = TestData.Config(4, null, GoldenSeed, deck);
            List<BonusKind> kinds = new List<BonusKind> { TestData.HighJump(), TestData.Steady(), TestData.StrongArms() };
            config.BonusRules = TestData.BonusRulesOf(600.0, 45.0, 0.0, 2, kinds);
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(2.0, 0.0, 0.0), 180.0);
            Sims.Place(sim, 2, new Vec3(0.9, 0.0, 0.0), 0.0);
            Sims.Swim(sim, 3, new Vec3(8.0, 0.0, 4.6));
            int[] kindOf = { 0, 1, -1, 2 };
            foreach (int seat in new[] { 0, 1, 3 })
            {
                sim.State.Seats[seat].Bonuses = new List<int> { kindOf[seat] };
            }

            Func<int, InputFrame?[]> scene = tick =>
            {
                int again = tick % Ticks.Rate;
                return new InputFrame?[]
                {
                    Sims.Frame(0, Vec2.Zero, again == 0 ? InputFrame.Jump : 0, 0.0),
                    Sims.Frame(1, Vec2.Zero, 0, 180.0),
                    Sims.Frame(2, Vec2.Zero, again == 1 ? InputFrame.Shove : 0, 0.0),
                    Sims.Frame(3, new Vec2(0.0, -1.0), 0, -90.0),
                };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            double highest = 0.0;
            int shoved = 0;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in sim.Step(scene(tick)))
                {
                    if (simEvent.Kind == SimEvent.EventKind.ShoveLanded && simEvent.Target == 1)
                    {
                        shoved += 1;
                    }
                }

                played.Add(sim.Snapshot());
                highest = Math.Max(highest, sim.State.Seats[0].Pos.Y);
            }

            Assert.That(highest, Is.GreaterThan(config.Rules.RailingHeight), "seat 0 jumped over a railing's top");
            Assert.That(shoved, Is.GreaterThan(0), "seat 1 was shoved");
            Assert.That(sim.State.Seats[3].Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "seat 3 climbed out");
            for (int start = 0; start < played.Count - 1; start++)
            {
                if (!Continues(played, start, config, scene))
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Sure footing's slopes are worked out from the snapshot too (SeatRules, #317), and need a
        /// tilted deck to show, so a scene of their own carries them: the flat deck lifted clear of
        /// the sea lists, over two seconds, from just under the kind's grip angle to a little under
        /// its stand limit — 20° to 40° as shipped — while seat 0, with Sure footing, and seat 1,
        /// without, stand idle, then walk up the slope: seat 0 holding where seat 1 slides at first,
        /// and walking on past the brawl rules' stand limit where seat 1 slides back. A sim rebuilt
        /// from any tick of it continues exactly.
        /// </summary>
        [Test]
        public void ContinuationWithSureFootingInPlay()
        {
            BonusKind sureFooting = TestData.SureFooting();
            double from = sureFooting.GripAngleDeg - 2.0;
            double to = sureFooting.StandLimitDeg - 5.0;
            SinkScenario listing = TestData.ScenarioOf(
                new[] { new[] { 0.0, -10.0, 0.0, from }, new[] { 2.0, -10.0, 0.0, to } });
            MatchConfig config = TestData.Config(2, listing, GoldenSeed);
            config.BonusRules = TestData.BonusRulesOf(600.0, 45.0, 0.0, 2, new List<BonusKind> { sureFooting });
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 2.0));
            Sims.Place(sim, 1, new Vec3(8.0, 0.0, 2.0));
            sim.State.Seats[0].Bonuses = new List<int> { 0 };
            Func<int, InputFrame?[]> scene = tick =>
            {
                Vec2 up = tick >= 4 ? new Vec2(0.0, -0.3) : Vec2.Zero;
                return new InputFrame?[] { Sims.Frame(0, up, 0, -90.0), Sims.Frame(1, up, 0, -90.0) };
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            bool held = false;
            bool walkedOn = false;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                sim.Step(scene(tick));
                played.Add(sim.Snapshot());
                PlayerState sure = sim.State.Seats[0];
                PlayerState plain = sim.State.Seats[1];
                held = held || (sure.Vel == Vec3.Zero && plain.Vel.Z > 0.0);
                walkedOn = walkedOn
                    || (sim.Pose().SlopeDeg() > config.Rules.StandLimitDeg && sure.Vel.Z < 0.0 && plain.Vel.Z > 0.0);
            }

            Assert.That(held, Is.True, "seat 0 held where seat 1 slid");
            Assert.That(walkedOn, Is.True, "seat 0 walked up a slope seat 1 slid down");
            for (int start = 0; start < played.Count - 1; start++)
            {
                if (!Continues(played, start, config, scene))
                {
                    return;
                }
            }
        }

        [Test]
        [Category("Golden")]
        public void GoldenForEveryPlatform()
        {
            string golden = "golden_" + GoldenSeed + "_" + GoldenSeats;
            if (Goldens.Check(golden, Golden.Value.Transcript, "golden"))
            {
                Assert.That(Golden.Value.Runner.IsOver(), Is.True, "the golden match ends");
            }
        }

        /// <summary>
        /// A client resets one sim to snapshot after snapshot (MatchSim.Restore). Restored to
        /// a snapshot after running well past it — the bridge down, railings broken that the
        /// snapshot has whole — a sim goes on exactly as the match went on from there: the
        /// steamer, eight bots, the bridge going early and two railings broken by hand.
        /// </summary>
        [Test]
        public void RestoreOnAUsedSimContinuesExactly()
        {
            SinkScenario sinking = TestData.FixtureScenario("steamer");
            SinkEvent bridge = TestData.Collapse(0.0, "bridge", 1.0);
            TestData.WithEvents(sinking, new List<SinkEvent> { bridge });
            MatchConfig config = TestData.Config(8, sinking, GoldenSeed, TestData.Layout("steamer"));
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, TestData.Bot()));
            Dictionary<int, Dictionary<string, object>> truth = new Dictionary<int, Dictionary<string, object>>
            {
                { runner.Tick(), runner.Snapshot },
            };
            int brokenAt = 4 * Ticks.Rate;
            while (runner.Tick() < 14 * Ticks.Rate && !runner.IsOver())
            {
                if (runner.Tick() == brokenAt)
                {
                    runner.Sim.State.RailingHp[0] = 0.0;
                    runner.Sim.State.RailingHp[7] = 0.0;
                }

                runner.Step();
                truth[runner.Tick()] = runner.Snapshot;
            }

            int end = runner.Tick();
            MatchSim used = MatchSim.Create(config);
            int collapseAt = used.Schedule.Fired(end)[0].At;
            string differ = "";
            foreach (int at in new[] { Ticks.Rate, 5 * Ticks.Rate, 8 * Ticks.Rate })
            {
                // Broken in the used sim alone: restore must mend it.
                used.State.RailingHp[3] = 0.0;
                while (used.State.Tick < at + (5 * Ticks.Rate))
                {
                    used.Step(Row(runner.InputLog, used.State.Tick, config.Seats));
                }

                Assert.That(used.Pose().Collapsed.Contains("bridge"), Is.True, "the used sim lost the bridge");
                Assert.That(used.State.BrokenRailings().Contains(3), Is.True, "and railing 3");
                List<int> broken = MatchState.BrokenIn((double[])truth[at]["railing_hp"]);
                Assert.That(broken.Contains(0), Is.EqualTo(at > brokenAt), "tick " + at + ": as the match had railing 0");
                used.Restore(truth[at]);
                for (int tick = at; tick < Math.Min(at + (2 * Ticks.Rate), end); tick++)
                {
                    used.Step(Row(runner.InputLog, tick, config.Seats));
                    if (differ.Length == 0 && !Snapshots.Same(used.Snapshot(), truth[tick + 1]))
                    {
                        differ = "restored to " + at + ", it left the match at " + (tick + 1) + ": "
                            + Snapshots.Differs(used.Snapshot(), truth[tick + 1]);
                    }
                }
            }

            Assert.That(collapseAt, Is.GreaterThan(Ticks.Rate), "the first restore is to a ship with its bridge");
            Assert.That(differ, Is.EqualTo(""), "every continuation is the match's");
        }

        /// <summary>
        /// Whether a bonus is lost to the sea (#311) within the second after a start of
        /// some snapshots: the stretch a continuation from it plays through (Continues).
        /// </summary>
        private static bool LostWithin(List<Dictionary<string, object>> snapshots, int start)
        {
            for (int at = start + 1; at <= Math.Min(start + Ticks.Rate, snapshots.Count - 1); at++)
            {
                foreach (Dictionary<string, object> simEvent in Snapshots.Events(snapshots[at]))
                {
                    if ((int)simEvent["kind"] == (int)SimEvent.EventKind.BonusLost)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Rebuilds a sim from some snapshots at a start and steps it up to a
        /// second on, fed framesAt for each tick; false, failing the test, when
        /// it leaves the recorded snapshots.
        /// </summary>
        public static bool Continues(
            List<Dictionary<string, object>> snapshots, int start, MatchConfig config, Func<int, InputFrame?[]> framesAt)
        {
            MatchSim resumed = MatchSim.FromSnapshot(snapshots[start], config);
            Assert.That(
                Snapshots.Differs(resumed.Snapshot(), Snapshots.WithoutEvents(snapshots[start])),
                Is.EqualTo(""),
                "tick " + start);
            for (int offset = 1; offset <= Math.Min(Ticks.Rate, snapshots.Count - 1 - start); offset++)
            {
                int tick = start + offset - 1;
                resumed.Step(framesAt(tick));
                string differs = Snapshots.Differs(resumed.Snapshot(), snapshots[start + offset]);
                if (differs.Length != 0)
                {
                    Assert.Fail("continuation from tick " + start + " diverged at tick " + tick + ": " + differs);
                    return false;
                }
            }

            return true;
        }

        /// <summary>Marks what is in flight; true when any of it is.</summary>
        private static bool Note(Dictionary<string, bool> inFlight, Dictionary<string, bool> covered)
        {
            bool seen = false;
            foreach (KeyValuePair<string, bool> field in inFlight)
            {
                if (field.Value)
                {
                    covered[field.Key] = true;
                    seen = true;
                }
            }

            return seen;
        }

        /// <summary>Marks what the snapshot has in flight; true when that is something not seen before.</summary>
        private static bool NoteCoverage(Dictionary<string, object> snapshot, Dictionary<string, bool> covered)
        {
            List<string> seen = new List<string>();
            foreach (Dictionary<string, object> entry in Snapshots.Seats(snapshot))
            {
                if ((int)entry["action"] != (int)PlayerState.PlayerAction.Idle)
                {
                    seen.Add("shove");
                }

                if ((int)entry["stagger"] > 0)
                {
                    seen.Add("stagger");
                }

                if ((int)entry["state"] == (int)PlayerState.PlayerBody.Airborne)
                {
                    seen.Add("airborne");
                }
            }

            bool fresh = false;
            foreach (string field in seen)
            {
                fresh = fresh || !covered[field];
                covered[field] = true;
            }

            return fresh;
        }

        private static InputFrame?[] Row(InputLog log, int tick, int seats)
        {
            InputFrame?[] row = new InputFrame?[seats];
            for (int seat = 0; seat < seats; seat++)
            {
                row[seat] = log.Frame(tick, seat);
            }

            return row;
        }
    }
}

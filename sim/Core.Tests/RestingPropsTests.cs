using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_resting_props.gd, test for test. Crates at
    /// rest are passed over (Hazards): stepping one would leave it as it is, so a match plays
    /// the same whether they are or not — a laid deck's tables and chairs walked into, shoved,
    /// lifted as the water comes, carried downhill as she heels and set down as it falls,
    /// among laden crates sliding past their grip — and one continued from a snapshot of it,
    /// or reset to one as a predicting client resets, plays on the same (D5). The Godot game's
    /// one switch, Hazards.never_rest, is each match's own here (MatchSim.NeverRest), and a
    /// snapshot held "to the byte" there is held field for field (Snapshots.Same).
    /// </summary>
    public class RestingPropsTests
    {
        private const int Shove = InputFrame.Shove;

        /// <summary>How long a match runs: calm, then flooding, heeling and draining.</summary>
        private const double Seconds = 26.0;

        /// <summary>
        /// The steamer's watertight door in her engine room's after bulkhead: the x of its wall,
        /// and the floor of its doorway.
        /// </summary>
        private const double DoorX = -3.0;
        private const double DoorFloor = -2.6;

        /// <summary>
        /// Where seat 0 stands on the weak hull's fore piece once she has parted, between two
        /// crates: clear of anything else by a metre and more, along z.
        /// </summary>
        private static readonly Vec3 Between = new Vec3(-1.75, 0.0, 0.25);

        /// <summary>
        /// Two laid tables, a chair at each quarter, and two crates on the flat deck, a bridge
        /// 2.5 m over its fore end: she is not gone while it stands out of the water.
        /// </summary>
        private static ShipLayout Layout()
        {
            List<ShipProp> props = new List<ShipProp>();
            foreach (double x in new[] { -6.0, 0.0 })
            {
                props.Add(Sims.Table(new Vec3(x, 0.0, 0.0)));
                double off = 0.82;
                props.Add(Sims.Chair(new Vec3(x + off, 0.0, 0.0), 180.0));
                props.Add(Sims.Chair(new Vec3(x - off, 0.0, 0.0), 0.0));
                props.Add(Sims.Chair(new Vec3(x, 0.0, off), -90.0));
                props.Add(Sims.Chair(new Vec3(x, 0.0, -off), 90.0));
            }

            props.Add(TestData.Crate(new Vec3(6.0, 0.0, -2.0)));
            props.Add(TestData.Crate(new Vec3(6.0, 0.0, 2.0)));
            ShipLayout layout = TestData.Crated(props);
            ShipPlatform bridge = new ShipPlatform();
            bridge.Name = "bridge";
            bridge.Area = new Rect2(11.0, -4.0, 4.0, 8.0);
            bridge.Height = 2.5;
            layout.Platforms.Add(bridge);
            return layout;
        }

        /// <summary>
        /// Calm for eight seconds; sunk until the deck is 0.65 m under by fourteen, every piece
        /// afloat; heeled a little to starboard by twenty, carrying them downhill — short of
        /// the sea sweeping any off at her side (crate_adrift_depth); and risen until 0.2 m of
        /// water is left, every piece set down again.
        /// </summary>
        private static SinkScenario Sinking()
        {
            double edge = TestData.Layout("flat_deck").Freeboard;
            return TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, 0.0, 0.0, 0.0 },
                    new[] { 8.0, 0.0, 0.0, 0.0 },
                    new[] { 14.0, edge + 0.65, 0.0, 0.0 },
                    new[] { 20.0, edge + 0.65, 0.0, 4.0 },
                    new[] { Seconds, edge + 0.2, 0.0, 0.0 },
                });
        }

        /// <summary>
        /// What each seat sends at a tick: seat 0 walks to and fro through the aft table's
        /// chairs and shoves now and then; seat 1 walks into the fore table and back; seat 2
        /// stands by the crates and shoves them; seats 3 and 4 wait on the bridge, so the match
        /// goes on as the water takes the others.
        /// </summary>
        private static InputFrame?[] Frames(int tick)
        {
            int shove = tick % 45 < 2 ? Shove : 0;
            double toAndFro = (tick / 60) % 2 == 0 ? 1.0 : -1.0;
            return new InputFrame?[]
            {
                Sims.Frame(0, new Vec2(0.8 * toAndFro, 0.25 * toAndFro).Held(), shove, 0.0),
                Sims.Frame(1, new Vec2(-toAndFro, 0.0), 0, 180.0),
                Sims.Frame(2, new Vec2(0.0, 0.0), tick % 70 < 2 ? Shove : 0, 0.0),
                Sims.Frame(3),
                Sims.Frame(4),
            };
        }

        private static MatchSim Started()
        {
            MatchSim sim = Sims.Sim(5, Sinking(), Layout());
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.3));
            Sims.Place(sim, 1, new Vec3(3.0, 0.0, 0.0), 180.0);
            Sims.Place(sim, 2, new Vec3(4.6, 0.0, -2.0));
            Sims.Place(sim, 3, new Vec3(12.0, 2.5, -2.0));
            Sims.Place(sim, 4, new Vec3(14.0, 2.5, 2.0));
            return sim;
        }

        /// <summary>
        /// Every snapshot of the match, from its start, with crates at rest passed over or —
        /// stepping — every crate stepped every tick.
        /// </summary>
        private static List<Dictionary<string, object>> Played(bool stepping)
        {
            MatchSim sim = Started();
            sim.NeverRest = stepping;
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>> { sim.Snapshot() };
            int ticks = Ticks.FromSeconds(Seconds);
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Step(Frames(tick));
                snapshots.Add(sim.Snapshot());
            }

            return snapshots;
        }

        private static List<Dictionary<string, object>> Props(Dictionary<string, object> snapshot)
        {
            return (List<Dictionary<string, object>>)snapshot["props"];
        }

        [Test]
        public void PassingOverCratesAtRestChangesNothing()
        {
            List<Dictionary<string, object>> passedOver = Played(false);
            List<Dictionary<string, object>> stepped = Played(true);
            Assert.That(passedOver.Count, Is.EqualTo(stepped.Count));
            for (int tick = 0; tick < passedOver.Count; tick++)
            {
                if (!Snapshots.Same(passedOver[tick], stepped[tick]))
                {
                    Assert.Fail("the two diverged at tick " + tick);
                    return;
                }
            }

            int moved = 0;
            List<ShipProp> starts = Layout().Props;
            foreach (Dictionary<string, object> entry in Props(passedOver[passedOver.Count - 1]))
            {
                Vec3 start = starts[(int)entry["prop"]].Pos;
                moved += BoxBarge.Held(new Vec2(((Vec3)entry["pos"]).Held().DistanceTo(start), 0.0)).X > 0.5 ? 1 : 0;
                Assert.That(
                    (int)entry["state"], Is.EqualTo((int)PropState.PropBody.Grounded), "every piece set down again");
            }

            HashSet<int> lifted = new HashSet<int>();
            foreach (Dictionary<string, object> snapshot in passedOver)
            {
                foreach (Dictionary<string, object> entry in Props(snapshot))
                {
                    if ((int)entry["state"] == (int)PropState.PropBody.Floating)
                    {
                        lifted.Add((int)entry["prop"]);
                    }
                }
            }

            Assert.That(moved, Is.GreaterThan(5), "the furniture was pushed and carried about");
            Assert.That(lifted.Count, Is.EqualTo(starts.Count), "and the water lifted every piece");
        }

        /// <summary>
        /// The steamer struck by the fast hit, a chair at rest in the doorway of her engine
        /// room's after bulkhead, in its leaf's path: every snapshot from a second before the
        /// hit to a second after the door is shut, crates at rest passed over or — stepping —
        /// every crate stepped every tick.
        /// </summary>
        private static List<Dictionary<string, object>> DoorShutOnAChair(bool stepping)
        {
            SinkScenario scenario = TestData.Scenario("steamer_open_sea").Copy();
            scenario.ExplicitHit = TestData.Hit("fast");
            ShipLayout layout = TestData.Layout("steamer");
            layout.Props.Add(Sims.Chair(new Vec3(DoorX + 0.1, DoorFloor, 0.0)));
            MatchSim sim = Sims.Sim(1, scenario, layout);
            sim.NeverRest = stepping;
            Sims.Place(sim, 0, new Vec3(-17.0, 1.2, 0.0));
            sim.State.Tick = sim.Schedule.HitTick() - Ticks.Rate;
            sim.State.Phase = MatchState.MatchPhase.Live;
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>>();
            while (sim.State.Tick < sim.Schedule.PhysicsTick(20.0) + Ticks.Rate)
            {
                Sims.Step(sim);
                snapshots.Add(sim.Snapshot());
            }

            return snapshots;
        }

        [Test]
        public void ADoorShuttingOnFurnitureAtRestPushesItAsWhenEveryCrateSteps()
        {
            List<Dictionary<string, object>> passedOver = DoorShutOnAChair(false);
            List<Dictionary<string, object>> stepped = DoorShutOnAChair(true);
            Assert.That(passedOver.Count, Is.EqualTo(stepped.Count));
            for (int tick = 0; tick < passedOver.Count; tick++)
            {
                if (!Snapshots.Same(passedOver[tick], stepped[tick]))
                {
                    Assert.Fail("the two diverged " + tick + " ticks in");
                    return;
                }
            }

            Vec3 start = new Vec3(DoorX + 0.1, DoorFloor, 0.0).Held();
            List<Dictionary<string, object>> props = Props(passedOver[passedOver.Count - 1]);
            Dictionary<string, object> chair = props[props.Count - 1];
            Assert.That(((Vec3)chair["pos"]).DistanceTo(start), Is.GreaterThan(0.1), "the leaf pushed the chair");
        }

        [Test]
        public void AMatchAmongFurnitureContinuesFromAnySnapshot()
        {
            List<Dictionary<string, object>> played = Played(false);
            MatchConfig config = Started().Config;
            foreach (int start in new[] { Ticks.FromSeconds(5.0), Ticks.FromSeconds(14.0), Ticks.FromSeconds(21.0) })
            {
                MatchSim resumed = MatchSim.FromSnapshot(played[start], config);
                for (int tick = start; tick < start + Ticks.Rate; tick++)
                {
                    resumed.Step(Frames(tick));
                    if (!Snapshots.Same(resumed.Snapshot(), played[tick + 1]))
                    {
                        Assert.Fail("continued from tick " + start + ", it diverged at tick " + tick);
                        return;
                    }
                }
            }

            Assert.Pass("every continuation matched");
        }

        [Test]
        public void AMatchResetToAnEarlierSnapshotPlaysItAgainTheSame()
        {
            List<Dictionary<string, object>> played = Played(false);
            MatchSim sim = Started();
            int ticks = Ticks.FromSeconds(15.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Step(Frames(tick));
            }

            // A predicting client resets its own sim to the host's older snapshot and runs on.
            int start = Ticks.FromSeconds(12.0);
            sim.Restore(played[start]);
            for (int tick = start; tick < start + (2 * Ticks.Rate); tick++)
            {
                sim.Step(Frames(tick));
                if (!Snapshots.Same(sim.Snapshot(), played[tick + 1]))
                {
                    Assert.Fail("reset to tick " + start + ", it diverged at tick " + tick);
                    return;
                }
            }

            Assert.Pass("the reset match matched");
        }

        [Test]
        public void AMatchResetToItsOwnSnapshotKeepsItsCratesAsTheyStand()
        {
            List<Dictionary<string, object>> played = Played(false);
            MatchSim sim = Started();
            int start = Ticks.FromSeconds(3.0);
            Dictionary<string, object> then = null!;
            int ticks = Ticks.FromSeconds(6.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                if (tick == start)
                {
                    then = sim.Snapshot();
                }

                sim.Step(Frames(tick));
            }

            List<PropState> crates = new List<PropState>(sim.State.Props);
            sim.Restore(then);
            int kept = 0;
            for (int index = 0; index < crates.Count; index++)
            {
                if (ReferenceEquals(sim.State.Props[index], crates[index]))
                {
                    kept += 1;
                }

                Assert.That(ReferenceEquals(sim.State.Props[index].ToDict(), Props(then)[index]), Is.True);
            }

            Assert.That(kept, Is.GreaterThan(0), "a crate still as it stood is kept");
            Assert.That(kept, Is.LessThan(crates.Count), "one moved since is made again");
            for (int tick = start; tick < start + (2 * Ticks.Rate); tick++)
            {
                sim.Step(Frames(tick));
                if (!Snapshots.Same(sim.Snapshot(), played[tick + 1]))
                {
                    Assert.Fail("reset to tick " + start + ", it diverged at tick " + tick);
                    return;
                }
            }

            Assert.Pass("the reset match matched");
        }

        /// <summary>
        /// Reset again and again, out of order, a used match stands its crates on her decks as
        /// one made fresh from the same snapshot does — those it kept where they stood, those
        /// it made again stood anew (MatchSim.Restore) — holds that snapshot to the byte and
        /// plays on from it as the fresh one does.
        /// </summary>
        [Test]
        public void AMatchResetOutOfOrderStandsAndPlaysAsOneMadeFresh()
        {
            List<Dictionary<string, object>> played = Played(false);
            MatchConfig config = Started().Config;
            MatchSim sim = Started();
            int ticks = Ticks.FromSeconds(15.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                sim.Step(Frames(tick));
            }

            int kept = 0;
            int made = 0;
            foreach (double seconds in new[] { 14.0, 5.0, 21.0, 12.0, 12.5 })
            {
                int start = Ticks.FromSeconds(seconds);
                List<PropState> crates = new List<PropState>(sim.State.Props);
                sim.Restore(played[start]);
                for (int index = 0; index < crates.Count; index++)
                {
                    bool same = ReferenceEquals(sim.State.Props[index], crates[index]);
                    kept += same ? 1 : 0;
                    made += same ? 0 : 1;
                }

                MatchSim fresh = MatchSim.FromSnapshot(played[start], config);
                Assert.That(Snapshots.Same(sim.Snapshot(), played[start]), Is.True, "at " + start);
                PropStands stands = Stands(sim);
                PropStands freshStands = Stands(fresh);
                Assert.That(stands.Feet, Is.EqualTo(freshStands.Feet), "reset to " + start + ", the crates' feet");
                Assert.That(stands.Gone, Is.EqualTo(freshStands.Gone), "and which stand, at " + start);
                for (int tick = start; tick < start + Ticks.Rate; tick++)
                {
                    sim.Step(Frames(tick));
                    fresh.Step(Frames(tick));
                    if (!Snapshots.Same(sim.Snapshot(), fresh.Snapshot()))
                    {
                        Assert.Fail("reset to tick " + start + ", it left the fresh one at " + tick);
                        return;
                    }
                }
            }

            Assert.That(kept, Is.GreaterThan(0), "crates as they stood were kept");
            Assert.That(made, Is.GreaterThan(0), "and crates moved since made again");
        }

        private static PropStands Stands(MatchSim sim)
        {
            return sim.Pieces.Faces(0).Surfaces((int)Faces.Up.Deck).Stands;
        }

        /// <summary>
        /// The weak hull's match a second after she parts, seat 0 on her fore piece's deck
        /// between two crates at rest gripping it — crate 3 a hair past its reach — and crate 2
        /// sent sliding into it: every snapshot from then on for a second, crates at rest passed
        /// over or — stepping — every crate stepped every tick.
        /// </summary>
        private static List<Dictionary<string, object>> PushedIntoACrateOnAPiece(bool stepping)
        {
            MatchConfig config = MatchConfig.FromRules(
                TestData.MatchRules(), TestData.PinnedSeed("breaks_in_two"), 2, "steamer_weak", TestData.Fleet());
            config.CountdownTicks = 0;

            // (Her layout and its props are this config's own, loaded anew, where the Godot test copies them.)
            BrawlRules rules = config.Rules;
            double reach = config.Ship.Props[3].Radius + rules.BodyRadius;
            int[] props = { 2, 3 };
            double[] spots = { Between.Z - reach - 0.02, Between.Z + reach + 0.005 };
            foreach (int prop in props)
            {
                config.Ship.Props[prop].GripAngleDeg = 30.0;
            }

            int tick = 0;
            foreach (SinkTimeline.Event told in config.Schedule().Timeline()!.Events)
            {
                if (told.Kind == SinkTimeline.EventKind.Parted)
                {
                    tick = config.Schedule().PhysicsTick(told.Seconds) + Ticks.Rate;
                    break;
                }
            }

            MatchSim sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, tick), config);
            sim.NeverRest = stepping;
            int fore = sim.Pose().Standing[1];
            Surfaces deck = sim.Pieces.Faces(fore).Surfaces((int)Faces.Up.Deck);
            PlayerState player = sim.State.Seats[0];
            player.Piece = fore;
            player.Pos = Between;
            player.Vel = Vec3.Zero;
            player.Body = PlayerState.PlayerBody.Grounded;
            player.Surface = deck.Under(player.Pos, rules.StepHeight);
            for (int index = 0; index < props.Length; index++)
            {
                PropState crate = sim.State.Props[props[index]];
                crate.Pos = new Vec3(Between.X, 0.0, spots[index]).Held();
                crate.Vel = Vec3.Zero;
                crate.Body = PropState.PropBody.Grounded;
                crate.Surface = deck.Under(crate.Pos, rules.StepHeight);
            }

            Dictionary<int, InputFrame> idle = Sims.Frames(Sims.Frame(0), Sims.Frame(1));

            // Two ticks for the two to come to rest where they stand.
            Sims.Step(sim, idle, 2);
            sim.State.Props[2].Vel = new Vec3(0.0, 0.0, 6.0);
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>>();
            for (int step = 0; step < Ticks.Rate; step++)
            {
                Sims.Step(sim, idle);
                snapshots.Add(sim.Snapshot());
            }

            return snapshots;
        }

        [Test]
        public void ABodyPushedIntoACrateAtRestOnAPieceOfHerMeetsItThatTick()
        {
            List<Dictionary<string, object>> passedOver = PushedIntoACrateOnAPiece(false);
            List<Dictionary<string, object>> stepped = PushedIntoACrateOnAPiece(true);
            Assert.That(passedOver.Count, Is.EqualTo(stepped.Count));
            for (int tick = 0; tick < passedOver.Count; tick++)
            {
                if (!Snapshots.Same(passedOver[tick], stepped[tick]))
                {
                    Assert.Fail("the two diverged " + tick + " ticks in");
                    return;
                }
            }

            Dictionary<string, object> first = passedOver[0];
            Assert.That(
                (int)Snapshots.Seats(first)[0]["last_hit_crate"],
                Is.EqualTo(3),
                "the body pushed into crate 3 met it that tick");
            Vec3 pushed = (Vec3)Props(first)[3]["pos"];
            Assert.That(pushed.Z, Is.GreaterThan(Between.Z + 0.86), "and pushed it on");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_view.gd: what a bot perceives (D10, Q16):
    /// the snapshot reaction_ticks old, the bodies its eyes see through no wall, those within
    /// earshot through anything, where it last perceived the rest for a while, and the pose
    /// now — never the schedule's future.
    /// </summary>
    [Category("Bots")]
    public class BotViewTests
    {
        private const long Seed = 1701;

        /// <summary>A seed whose iceberg strikes the steamer early: 13.3 s in.</summary>
        private const long EarlyHitSeed = 37;

        /// <summary>Eyes and hearing are a person's: the first-person camera's eye, six metres.</summary>
        private const double Eye = 1.6;
        private const double Hearing = 6.0;

        private static BotProfile Profile()
        {
            return TestData.Bot();
        }

        /// <summary>
        /// A deck 30 × 12 m with a wall 2.5 m tall along x = 0, from side to side but for a
        /// doorway 1.1 m wide across z = 4.45.
        /// </summary>
        private static ShipLayout Walled()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-15.0, -6.0, 30.0, 12.0);
            layout.Platforms = new List<ShipPlatform> { deck };
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (Rect2 area in new[] { new Rect2(-0.1, -6.0, 0.2, 9.9), new Rect2(-0.1, 5.0, 0.2, 1.0) })
            {
                ShipBlocker wall = new ShipBlocker();
                wall.Area = area;
                wall.Top = 2.5;
                blockers.Add(wall);
            }

            layout.Blockers = blockers;
            layout.Spawns = new List<Vec3> { Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Zero };
            return layout;
        }

        private static MatchSim Sim(int seats)
        {
            return MatchSim.Create(TestData.Config(seats, null, Seed, Walled()));
        }

        /// <summary>Seat 0's view of a sim, shown its snapshot once.</summary>
        private static BotView ViewOf(MatchSim sim)
        {
            BotView view = new BotView(0, Profile(), BotInputSource.FloorsOf(sim.Config));
            view.Push(sim.Snapshot(), sim.Pose());
            return view;
        }

        private static List<int> SeatsIn(BotView view)
        {
            List<int> seats = new List<int>();
            foreach (Dictionary<string, object> entry in Snapshots.Seats(view.Snapshot()))
            {
                seats.Add((int)entry["seat"]);
            }

            return seats;
        }

        private static bool SameFrame(InputFrame a, InputFrame b)
        {
            return a.Move == b.Move && a.LookYaw == b.LookYaw && a.Buttons == b.Buttons;
        }

        [Test]
        public void ViewLagsByReactionTicks()
        {
            int delay = Profile().ReactionTicks;
            MatchSim sim = Sim(2);
            BotView view = ViewOf(sim);
            int first = (int)sim.Snapshot()["tick"];
            for (int tick = 0; tick < 3 * delay; tick++)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Right)));
                view.Push(sim.Snapshot(), sim.Pose());
                int latest = (int)sim.Snapshot()["tick"];
                Assert.That((int)view.Snapshot()["tick"], Is.EqualTo(Math.Max(first, latest - delay)), "at " + latest);
            }

            Vec3 seenAt = (Vec3)Snapshots.Seats(view.Snapshot())[0]["pos"];
            Assert.That(seenAt.X, Is.LessThan(sim.State.Seats[0].Pos.X), "it sees itself where it was, not is");
        }

        [Test]
        public void ViewHasNoFutureSchedule()
        {
            // Two steamer matches on one seed, one with a lurch telegraphed at 25 s: until the
            // telegraph, bots that cannot read the schedule's future play them alike.
            SinkScenario calm = TestData.FixtureScenario("steamer");
            SinkScenario lurching = calm.Copy();
            List<SinkEvent> events = new List<SinkEvent>(calm.Events);
            events.Add(TestData.Lurch(25.0, -20.0));
            lurching.Events = events;
            List<InputLog> logs = new List<InputLog>();
            foreach (SinkScenario scenario in new[] { calm, lurching })
            {
                MatchConfig config = TestData.Config(6, scenario, Seed, TestData.Layout("steamer"));
                MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, Profile()));
                runner.Run(Ticks.FromSeconds(23.0));
                logs.Add(runner.InputLog);
                BotInputSource source = new BotInputSource(0, Profile(), config);
                source.Observe(runner.Snapshot, runner.Sim.Pose());
                Assert.That(source.View.Pose().LurchWarning, Is.EqualTo(0.0), "the warning is not up yet");
            }

            for (int tick = logs[0].FirstTick; tick < logs[0].LastTick() + 1; tick++)
            {
                for (int seat = 0; seat < 6; seat++)
                {
                    if (!SameFrame(logs[0].Frame(tick, seat)!.Value, logs[1].Frame(tick, seat)!.Value))
                    {
                        Assert.Fail("seat " + seat + " acted on the future at tick " + tick);
                        return;
                    }
                }
            }

            // And the view holds nothing that could tell it: no schedule, only a pose.
            foreach (FieldInfo field in ViewFields())
            {
                Assert.That(field.FieldType, Is.Not.EqualTo(typeof(SinkSchedule)), field.Name);
            }
        }

        /// <summary>Every field a view holds.</summary>
        private static FieldInfo[] ViewFields()
        {
            return typeof(BotView).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }

        [Test]
        public void ViewShowsNoHitBeforeItHappens()
        {
            // Two steamer matches on one seed, one struck by the iceberg and one not: until it
            // strikes, bots play them alike — none acts on a hit to come — and a bot sees the
            // strike only once its delayed snapshot reaches the tick it happened on.
            // Struck by the seed's first draw, given: it strikes early.
            SinkScenario struck = TestData.Scenario("steamer_open_sea").Copy();
            struck.ExplicitHit = IcebergHit.Draw(struck.Hit!, SeedStreams.Derive(EarlyHitSeed, "sink"));
            SinkScenario unstruck = struck.Copy();
            unstruck.Hit = null;
            unstruck.ExplicitHit = null;
            int delay = Profile().ReactionTicks;
            int struckAt = -1;
            List<InputLog> logs = new List<InputLog>();
            foreach (SinkScenario scenario in new[] { struck, unstruck })
            {
                MatchConfig config = TestData.Config(6, scenario, EarlyHitSeed, TestData.Layout("steamer"));
                List<InputSource> bots = BotInputSource.Fill(config, Profile());
                MatchRunner runner = new MatchRunner(MatchSim.Create(config), bots);
                if (ReferenceEquals(scenario, unstruck))
                {
                    runner.Run(struckAt);
                    logs.Add(runner.InputLog);
                    continue;
                }

                struckAt = runner.Sim.Schedule.HitTick();
                Assert.That(struckAt, Is.InRange(0, 15 * Ticks.Rate), "the seed's iceberg strikes early");
                BotView view = ((BotInputSource)bots[0]).View;
                int seenAt = -1;
                while (seenAt == -1 && runner.Tick() <= struckAt + delay + 1)
                {
                    runner.Step();
                    foreach (Dictionary<string, object> simEvent in Snapshots.Events(view.Snapshot()))
                    {
                        if ((int)simEvent["kind"] == (int)SimEvent.EventKind.Holed)
                        {
                            seenAt = runner.Tick();
                        }
                    }
                }

                // The snapshot after the hit's tick carries it; the view is delay ticks behind.
                Assert.That(seenAt, Is.EqualTo(struckAt + 1 + delay), "seen as it happened, reaction_ticks late");
                logs.Add(runner.InputLog);
            }

            for (int tick = logs[0].FirstTick; tick < struckAt; tick++)
            {
                for (int seat = 0; seat < 6; seat++)
                {
                    if (!SameFrame(logs[0].Frame(tick, seat)!.Value, logs[1].Frame(tick, seat)!.Value))
                    {
                        Assert.Fail("seat " + seat + " acted on the hit to come at tick " + tick);
                        return;
                    }
                }
            }

            // And the view holds nothing that could tell where or when: no hit, no damage.
            foreach (FieldInfo field in ViewFields())
            {
                Assert.That(
                    field.FieldType == typeof(IcebergHit) || field.FieldType == typeof(HitDamage), Is.False, field.Name);
            }
        }

        [Test]
        public void ViewHidesBodiesBehindWalls()
        {
            MatchSim sim = Sim(4);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, -3.0));

            // Behind the wall, out of earshot; on its own side; through the doorway.
            Sims.Place(sim, 1, new Vec3(8.0, 0.0, -3.0));
            Sims.Place(sim, 2, new Vec3(-8.0, 0.0, 5.0));
            Sims.Place(sim, 3, new Vec3(8.0, 0.0, 4.45));
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 4.45));
            Assert.That(SeatsIn(ViewOf(sim)), Is.EqualTo(new List<int> { 0, 2, 3 }), "the doorway, and its own side");
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, -3.0));
            Assert.That(SeatsIn(ViewOf(sim)), Is.EqualTo(new List<int> { 0, 2 }), "the wall hides seat 1, and seat 3 now");

            // The same three with no wall: every one.
            MatchSim open = MatchSim.Create(TestData.Config(4, null, Seed));
            for (int seat = 0; seat < 4; seat++)
            {
                open.State.Seats[seat].Pos = sim.State.Seats[seat].Pos;
                open.State.Seats[seat].Surface = 0;
            }

            Assert.That(SeatsIn(ViewOf(open)), Is.EqualTo(new List<int> { 0, 1, 2, 3 }));
        }

        [Test]
        public void ViewHearsBodiesWithinSixMetresThroughWalls()
        {
            Assert.That(Profile().HearingM, Is.EqualTo(Hearing));
            Assert.That(Profile().EyeHeightM, Is.EqualTo(Eye));
            MatchSim sim = Sim(3);
            Sims.Place(sim, 0, new Vec3(-1.0, 0.0, -3.0));
            Sims.Place(sim, 1, new Vec3(Hearing - 1.5, 0.0, -3.0));
            Sims.Place(sim, 2, new Vec3(Hearing + 0.5, 0.0, -3.0));
            Surfaces surfaces = TestData.Surfaces(sim.Config.Ship);
            foreach (int seat in new[] { 1, 2 })
            {
                Vec3 eye = Vec3.Up * Eye;
                Vec3 them = sim.State.Seats[seat].Pos + eye;
                Assert.That(surfaces.LineOfSight(sim.State.Seats[0].Pos + eye, them, sim.Pose()), Is.False, "walled");
            }

            Assert.That(SeatsIn(ViewOf(sim)), Is.EqualTo(new List<int> { 0, 1 }), "it hears seat 1, not seat 2");
        }

        [Test]
        public void ViewRemembersLastSeenForThreeSeconds()
        {
            MatchSim sim = Sim(2);
            Sims.Place(sim, 0, new Vec3(-8.0, 0.0, -3.0));
            Vec3 seenAt = new Vec3(-8.0, 0.0, 5.0) + new Vec3(-Hearing, 0.0, 0.0);
            Sims.Place(sim, 1, seenAt);
            Vec3 hiddenAt = new Vec3(8.0, 0.0, -3.0);
            BotView view = new BotView(0, Profile(), BotInputSource.FloorsOf(sim.Config));
            int moved = (int)sim.Snapshot()["tick"] + Ticks.Rate;
            int memory = Ticks.FromSeconds(Profile().MemorySeconds);
            int lastFresh = -1;
            int lastHeld = -1;
            for (int tick = 0; tick < 5 * Ticks.Rate; tick++)
            {
                if (sim.State.Tick == moved)
                {
                    sim.State.Seats[1].Pos = hiddenAt;
                }

                view.Push(sim.Snapshot(), sim.Pose());
                Dictionary<string, object> seen = view.Snapshot();
                foreach (Dictionary<string, object> entry in Snapshots.Seats(seen))
                {
                    if ((int)entry["seat"] != 1)
                    {
                        continue;
                    }

                    Assert.That((Vec3)entry["pos"], Is.EqualTo(seenAt), "only ever where it was seen, at " + seen["tick"]);
                    lastHeld = (int)seen["tick"];
                    if (!entry.ContainsKey(BotView.Remembered))
                    {
                        lastFresh = (int)seen["tick"];
                    }
                }

                Sims.Step(sim, 1);
            }

            Assert.That(lastFresh, Is.GreaterThan(0), "it saw seat 1");
            Assert.That(lastFresh, Is.LessThanOrEqualTo(moved), "and stopped seeing it once it went behind the wall");
            Assert.That(lastHeld - lastFresh, Is.EqualTo(memory), "it remembered for three seconds, and no longer");
        }

        [Test]
        public void ViewInTheDarkSeesNoFartherThanItsDarkSight()
        {
            // The whole deck one cell nothing lights (SH31): a bot sees a body no farther than its
            // dark sight — past it and past its hearing, not at all — and lit, as far as its eyes go.
            BotProfile profile = Profile().Copy();
            profile.HearingM = 1.0;
            profile.DarkSightM = 4.0;
            MatchSim sim = MatchSim.Create(TestData.Config(3, null, Seed));
            Sims.Place(sim, 0, new Vec3(-10.0, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(-7.0, 0.0, 0.0));
            Sims.Place(sim, 2, new Vec3(-4.0, 0.0, 0.0));
            FloodCell hold = new FloodCell();
            hold.Low = new Vec3(-15.0, -1.0, -6.0);
            hold.High = new Vec3(15.0, 3.0, 6.0);
            ShipStructure structure = new ShipStructure();
            structure.Cells = new List<FloodCell> { hold };
            Dictionary<ShipPower.Power, List<int>> seen = new Dictionary<ShipPower.Power, List<int>>();
            foreach (ShipPower.Power lit in new[] { ShipPower.Power.Dark, ShipPower.Power.Emergency })
            {
                ShipPose pose = TestData.CopyOf(sim.Pose());
                pose.Cells = new CellMap(structure);
                pose.Levels = new[] { -100.0 };
                pose.Lit = new[] { (byte)lit };
                BotView view = new BotView(0, profile, BotInputSource.FloorsOf(sim.Config));
                view.Push(sim.Snapshot(), pose);
                seen[lit] = SeatsIn(view);
            }

            Assert.That(seen[ShipPower.Power.Dark], Is.EqualTo(new List<int> { 0, 1 }), "in the dark, 3 m and not 6 m");
            Assert.That(seen[ShipPower.Power.Emergency], Is.EqualTo(new List<int> { 0, 1, 2 }), "in a dim light, both");
        }

        /// <summary>
        /// A seat that is out, or is in no snapshot, is told so without its view perceiving
        /// anyone (Rust #97); its brain then asks nothing more of the view, and plays nothing.
        /// </summary>
        [Test]
        public void ASeatThatIsOutIsKnownWithoutPerceiving()
        {
            MatchSim sim = Sim(2);
            Assert.That(ViewOf(sim).Out(), Is.False, "seat 0 plays");
            Dictionary<string, object> outSnapshot = Snapshots.Deep(sim.Snapshot());
            Snapshots.Seats(outSnapshot)[0]["out"] = true;
            BotView outView = new BotView(0, Profile(), BotInputSource.FloorsOf(sim.Config));
            outView.Push(outSnapshot, sim.Pose());
            Assert.That(outView.Out(), Is.True, "seat 0 is out");
            Dictionary<string, object> gone = Snapshots.Deep(sim.Snapshot());
            Snapshots.Seats(gone).RemoveAt(0);
            BotView goneView = new BotView(0, Profile(), BotInputSource.FloorsOf(sim.Config));
            goneView.Push(gone, sim.Pose());
            Assert.That(goneView.Out(), Is.True, "seat 0 is in no snapshot");

            BotInputSource source = new BotInputSource(0, Profile(), sim.Config);
            source.Observe(outSnapshot, sim.Pose());
            InputFrame? frame = source.NextFrame(1);
            Assert.That(frame, Is.Not.Null);
            Assert.That(SameFrame(frame!.Value, new InputFrame(0, 1, Vec2i.Zero)), Is.True, "it plays nothing");
        }

        /// <summary>
        /// The cached entry by seat is the one a scan of the perceived snapshot finds, push
        /// after push — never the previous snapshot's.
        /// </summary>
        [Test]
        public void EntryIsThePerceivedSnapshots()
        {
            int delay = Profile().ReactionTicks;
            MatchSim sim = Sim(2);
            BotView view = ViewOf(sim);
            Vec3 lastSeen = Vec3.Inf;
            int moved = 0;
            for (int tick = 0; tick < 3 * delay; tick++)
            {
                Sims.Step(sim, Sims.Frames(Sims.Frame(1, Vec2.Right)));
                view.Push(sim.Snapshot(), sim.Pose());
                Dictionary<string, object> seen = view.Snapshot();
                foreach (int wanted in new[] { 0, 1, 2 })
                {
                    Dictionary<string, object>? scanned = null;
                    foreach (Dictionary<string, object> entry in Snapshots.Seats(seen))
                    {
                        if ((int)entry["seat"] == wanted)
                        {
                            scanned = entry;
                            break;
                        }
                    }

                    Dictionary<string, object>? cached = view.Entry(wanted);
                    if (scanned == null)
                    {
                        Assert.That(cached, Is.Null, "seat " + wanted + " is in no snapshot");
                    }
                    else
                    {
                        Assert.That(ReferenceEquals(cached, scanned), Is.True, "seat " + wanted + " at " + seen["tick"]);
                    }
                }

                Vec3 at = (Vec3)view.Entry(1)!["pos"];
                if (at != lastSeen)
                {
                    moved += 1;
                }

                lastSeen = at;
            }

            Assert.That(moved, Is.GreaterThan(delay), "the entry served follows each new delayed snapshot");
        }

        /// <summary>
        /// The piece and frame the bot stood on are its entry's in the delayed snapshot of the
        /// latest push, not of the push before.
        /// </summary>
        [Test]
        public void FootingFollowsEachPush()
        {
            int delay = Profile().ReactionTicks;
            BotView view = new BotView(0, Profile(), BotInputSource.FloorsOf(Sim(1).Config));
            int[] ups = { (int)Faces.Up.Deck, (int)Faces.Up.Keel, (int)Faces.Up.Port };
            for (int tick = 0; tick < delay + 6; tick++)
            {
                int piece = tick % 2;
                Dictionary<string, object> pushed = new Dictionary<string, object>
                {
                    { "tick", tick },
                    {
                        "seats",
                        new List<Dictionary<string, object>>
                        {
                            new Dictionary<string, object> { { "seat", 0 }, { "piece", piece } },
                        }
                    },
                    { "up", new List<int> { ups[tick % 3], ups[(tick + 1) % 3] } },
                };
                view.Push(pushed, null!);
                int held = Math.Max(0, tick - delay);
                int expected = BotFloors.Footing(held % 2, ups[(held + (held % 2)) % 3]);
                Assert.That(view.Up(), Is.EqualTo(expected), "after the push of " + tick);
            }
        }
    }
}

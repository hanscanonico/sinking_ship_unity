using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_floors.gd: bots on a ship that turns over
    /// (§5b.3, D10, SH32): their walk graph is rebuilt from the floors of the frame the match
    /// stands in, and they read the snapshot and the pose in it.
    /// </summary>
    [Category("Bots")]
    public class BotFloorsTests
    {
        private static MatchConfig Steamer(SinkScenario sinking, long seed)
        {
            return TestData.Config(4, sinking, seed, TestData.Layout("steamer"));
        }

        [Test]
        public void TheWalkGraphIsRebuiltFromTheFloorsOfTheMoment()
        {
            MatchConfig config = Steamer(Sims.Tilted(0.0, 90.0), 1);
            BotFloors floors = BotInputSource.FloorsOf(config);
            WalkGraph deck = floors.Graph((int)Faces.Up.Deck);
            WalkGraph walls = floors.Graph((int)Faces.Up.Port);
            Assert.That(ReferenceEquals(walls, deck), Is.False, "her side's floors are another graph");
            Assert.That(
                ReferenceEquals(floors.Graph((int)Faces.Up.Port), walls), Is.True, "built once a frame, not each asking");
            Assert.That(walls.ZoneCount(), Is.GreaterThan(0), "her port-facing faces make zones");

            // A body on the starboard hull wall of her lower deck is in one of them.
            Vec3 feet = (Faces.ToFrame((int)Faces.Up.Port) * new Vec3(-8.0, -1.0, 4.7).Held()).Held();
            int surface = walls.Surfaces().Under(feet, config.Rules.StepHeight);
            Assert.That(surface, Is.Not.EqualTo(Surfaces.None), "the wall is a floor");
            Assert.That(walls.ZoneAt(feet, surface), Is.Not.EqualTo(WalkGraph.None), "in a zone");
        }

        [Test]
        public void BotsPlayOnHerSide()
        {
            // She lies on her starboard side from the first tick: the bots fall onto her faces
            // turned up and go on reading and pressing in that frame.
            MatchConfig config = Steamer(Sims.Tilted(0.0, 90.0), 3);
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), BotInputSource.Fill(config, TestData.Bot()));
            bool moved = false;
            for (int tick = 0; tick < 6 * Ticks.Rate; tick++)
            {
                runner.Step();
                for (int seat = 0; seat < config.Seats; seat++)
                {
                    moved = moved || runner.Sim.State.Seats[seat].LastMove != Vec2i.Zero;
                }
            }

            Assert.That(
                runner.Sim.State.Up[0], Is.EqualTo((int)Faces.Up.Port), "the match stands on her port-facing faces");
            Assert.That(moved, Is.True, "the bots press on");
            int standing = 0;
            foreach (PlayerState player in runner.Sim.State.Seats)
            {
                if (player.Body == PlayerState.PlayerBody.Grounded)
                {
                    standing += 1;
                }
            }

            Assert.That(standing, Is.GreaterThan(0), "on their feet on her faces");
        }

        [Test]
        public void ABotReadsCratesStillAboardOffHerDecks()
        {
            // A match jumped to a moment she lies on her side has its crates where they were
            // stowed until its first tick breaks them loose (MatchJump, Hazards): the faces she
            // turns up have no crates, and the bot reading that snapshot thinks on.
            MatchConfig config = Steamer(Sims.Tilted(0.0, 90.0), 5);
            int tick = config.CountdownTicks + Ticks.Rate;
            Dictionary<string, object> snapshot = MatchJump.Snapshot(config, tick);
            Assert.That(
                ((List<int>)snapshot["up"])[0], Is.Not.EqualTo((int)Faces.Up.Deck), "she lies on a face but her decks");
            int aboard = 0;
            foreach (PropState crate in PropState.FromSnapshot(snapshot))
            {
                if (!crate.IsLost())
                {
                    aboard += 1;
                }
            }

            Assert.That(aboard, Is.GreaterThan(0), "her crates still aboard");
            BotInputSource bot = new BotInputSource(0, TestData.Bot(), config);
            bot.Observe(snapshot, config.Schedule().PoseAt(tick));
            InputFrame? frame = bot.NextFrame(tick);
            Assert.That(frame, Is.Not.Null, "it decides");
            Assert.That(frame!.Value.Seat, Is.EqualTo(0));
        }

        [Test]
        public void ABotsFrameHasTheWatertightDoorsItsPoseShows()
        {
            // Upside down, each of the steamer's watertight doors stands in the bots' frame as the
            // pose they read has it (D10), as in the match's own: shut, a walk through its doorway
            // is blocked; given way, or not yet shut, it is open — every surface keeping its
            // number.
            MatchConfig config = Steamer(Sims.Tilted(0.0, 180.0), 1);
            BotFloors floors = BotInputSource.FloorsOf(config);
            MatchSim sim = MatchSim.Create(config);
            Basis turn = Faces.ToFrame((int)Faces.Up.Keel);
            double step = config.Rules.StepHeight;
            int doors = 0;
            foreach (ShipOpening door in config.Ship.Structure!.Openings)
            {
                if (!door.ShutsAtHit)
                {
                    continue;
                }

                doors += 1;
                int facing = door.Facing();
                Vec3 across = new Vec3(facing == 0 ? 0.5 : 0.0, facing == 1 ? 0.5 : 0.0, facing == 2 ? 0.5 : 0.0);
                Vec3 head = new Vec3(0.0, door.Size.Y * 0.5, 0.0).Held();
                Vec3 from = (turn * (door.Centre + head - across).Held()).Held();
                Vec3 to = (turn * (door.Centre + head + across).Held()).Held();
                double tall = door.Size.Y * 0.5;
                HashSet<int> counts = new HashSet<int>();

                // [doors_shut, opened, blocked].
                (double Shut, int Opened, bool Blocked)[] rows = { (0.0, 0, false), (1.0, 0, true), (1.0, 2, false) };
                foreach ((double shut, int opened, bool blocked) in rows)
                {
                    string told = door.Name + " shut " + shut + ", opened " + opened;
                    ShipPose pose = TestData.CopyOf(sim.Pose());
                    pose.DoorsShut[door.Name] = shut;
                    pose.Opened[door.Name] = opened;
                    ShipPose framed = floors.Framed(pose, (int)Faces.Up.Keel);
                    Surfaces bots = floors.Graph((int)Faces.Up.Keel, framed).Surfaces();
                    Assert.That(bots.Blocked(from, to, tall, step), Is.EqualTo(blocked), "the bots' frame: " + told);
                    Surfaces matchFrame = sim.Faces.Surfaces((int)Faces.Up.Keel, framed);
                    Assert.That(matchFrame.Blocked(from, to, tall, step), Is.EqualTo(blocked), "the match's: " + told);
                    counts.Add(bots.Count());
                }

                Assert.That(counts.Count, Is.EqualTo(1), door.Name + ": no surface's number moves with its leaf");
            }

            Assert.That(doors, Is.GreaterThan(0), "she has watertight doors");
        }

        /// <summary>A snapshot of a match on the steamer at rest, its railing 0 broken.</summary>
        private static Dictionary<string, object> SeenWithARailingBroken(MatchConfig floorsConfig)
        {
            Dictionary<string, object> seen = MatchSim.Create(floorsConfig).Snapshot();
            double[] hp = (double[])((double[])seen["railing_hp"]).Clone();
            hp[0] = 0.0;
            seen["railing_hp"] = hp;
            return seen;
        }

        private static List<Dictionary<string, object>> PropsOf(Dictionary<string, object> seen)
        {
            return (List<Dictionary<string, object>>)seen["props"];
        }

        [Test]
        public void BotsWorkOutASnapshotsBrokenRailingsAndCratesOnce()
        {
            // Every bot reading the same delayed snapshot — or a perceived copy of it, sharing
            // its arrays (BotView) — stands the floors on the same railings and crates, worked
            // out once (#88).
            MatchConfig config = Steamer(TestData.Calm(), 1);
            BotFloors floors = BotInputSource.FloorsOf(config);
            Dictionary<string, object> seen = SeenWithARailingBroken(config);
            ShipPose pose = MatchSim.Create(config).Pose();
            floors.Honour((int)Faces.Up.Deck, pose, seen);
            BotFloors.Facts facts = floors.FactsOf(seen);
            Assert.That(floors.FactsWorkedOut(), Is.EqualTo(1), "worked out once");
            Assert.That(facts.Broken, Is.EqualTo(new List<int> { 0 }), "its broken railing");
            List<PropState> crates = facts.Props;
            Assert.That(crates.Count, Is.EqualTo(PropsOf(seen).Count), "its crates");
            Assert.That(crates.Count, Is.GreaterThan(0), "the steamer carries crates");
            List<Dictionary<string, object>> dicts = new List<Dictionary<string, object>>();
            foreach (PropState crate in crates)
            {
                dicts.Add(crate.ToDict());
            }

            floors.Honour((int)Faces.Up.Deck, pose, seen);
            floors.Honour((int)Faces.Up.Deck, pose, new Dictionary<string, object>(seen));
            Assert.That(floors.FactsWorkedOut(), Is.EqualTo(1), "not again for the same snapshot");

            // Shared by every bot, so nothing the floors are stood on changes them.
            Assert.That(facts.Broken, Is.EqualTo(new List<int> { 0 }), "its broken railings as they were");
            for (int index = 0; index < crates.Count; index++)
            {
                Assert.That(
                    Snapshots.Differs(crates[index].ToDict(), dicts[index]), Is.EqualTo(""), "crate " + index + " as it was");
            }

            BotFloors.Facts again = floors.FactsOf(new Dictionary<string, object>(seen));
            Assert.That(ReferenceEquals(again.Broken, facts.Broken), Is.True, "the same broken railings");
            Assert.That(ReferenceEquals(again.Props, facts.Props), Is.True, "the same crates");
        }

        [Test]
        public void AnotherSnapshotIsWorkedOutAfresh()
        {
            MatchConfig config = Steamer(TestData.Calm(), 1);
            BotFloors floors = BotInputSource.FloorsOf(config);
            Dictionary<string, object> seen = SeenWithARailingBroken(config);
            BotFloors.Facts facts = floors.FactsOf(seen);
            Dictionary<string, object> later = new Dictionary<string, object>(seen);
            later["tick"] = (int)seen["tick"] + 1;
            List<Dictionary<string, object>> copied = new List<Dictionary<string, object>>();
            foreach (Dictionary<string, object> entry in PropsOf(seen))
            {
                copied.Add(new Dictionary<string, object>(entry));
            }

            later["props"] = copied;
            later["railing_hp"] = ((double[])seen["railing_hp"]).Clone();
            Assert.That(ReferenceEquals(floors.FactsOf(later).Props, facts.Props), Is.False, "another tick");
            Assert.That(floors.FactsWorkedOut(), Is.EqualTo(2));

            // The same tick, but another snapshot's arrays: a match restored, or a test's.
            Dictionary<string, object> other = MatchSim.Create(config).Snapshot();
            Assert.That(other["tick"], Is.EqualTo(seen["tick"]), "the same tick");
            BotFloors.Facts fresh = floors.FactsOf(other);
            Assert.That(floors.FactsWorkedOut(), Is.EqualTo(3), "its own arrays, worked out afresh");
            Assert.That(fresh.Broken, Is.Empty, "none of its railings broken");
            Dictionary<string, object> railsOnly = new Dictionary<string, object>(seen);
            railsOnly["railing_hp"] = other["railing_hp"];
            Assert.That(floors.FactsOf(railsOnly).Broken, Is.Empty, "its own railings");
            Assert.That(floors.FactsWorkedOut(), Is.EqualTo(4));
        }

        [Test]
        public void AHardEasyLobbyWorksOutEachSnapshotOnce()
        {
            // Four hard and four easy bots, alternating, share one BotFloors (tools/arena.gd's
            // hard-easy lobby): each tick, in seat order, they read snapshots 4 and 12 ticks old,
            // and every snapshot any of them reads is worked out once, however long apart its
            // readings fall.
            List<string> tiers = new List<string>();
            for (int seat = 0; seat < 8; seat++)
            {
                tiers.Add(seat % 2 == 0 ? "hard" : "easy");
            }

            AssertEachSnapshotWorkedOutOnce(tiers);
        }

        [Test]
        public void ALobbyOfEveryTierWorksOutEachSnapshotOnce()
        {
            // Two hard, two normal and two easy bots, read in turn: 4, 7 and 12 ticks old.
            AssertEachSnapshotWorkedOutOnce(new List<string> { "hard", "normal", "easy", "hard", "normal", "easy" });
        }

        /// <summary>
        /// Bots of some tiers (Data/bots) on one BotFloors read, every tick, the snapshot
        /// their reaction delay back: each distinct snapshot is worked out once, and every bot
        /// reading it is handed the same facts.
        /// </summary>
        private static void AssertEachSnapshotWorkedOutOnce(List<string> tiers)
        {
            MatchConfig config = Steamer(TestData.Calm(), 1);
            BotFloors floors = BotInputSource.FloorsOf(config);
            List<int> delays = new List<int>();
            int longest = 0;
            for (int seat = 0; seat < tiers.Count; seat++)
            {
                BotProfile profile = TestData.Bot(tiers[seat]);
                BotView unused = new BotView(seat, profile, floors);
                Assert.That(unused, Is.Not.Null);
                delays.Add(profile.ReactionTicks);
                longest = Math.Max(longest, profile.ReactionTicks);
            }

            MatchSim sim = MatchSim.Create(config);
            List<Dictionary<string, object>> snapshots = new List<Dictionary<string, object>>();
            for (int tick = 0; tick < 40; tick++)
            {
                snapshots.Add(sim.Snapshot());
                Sims.Step(sim, 1);
            }

            HashSet<int> read = new HashSet<int>();
            for (int now = longest; now < snapshots.Count; now++)
            {
                Dictionary<int, List<PropState>> handed = new Dictionary<int, List<PropState>>();
                for (int seat = 0; seat < tiers.Count; seat++)
                {
                    int at = now - delays[seat];
                    BotFloors.Facts facts = floors.FactsOf(snapshots[at]);
                    read.Add(at);
                    if (handed.ContainsKey(at))
                    {
                        Assert.That(ReferenceEquals(facts.Props, handed[at]), Is.True, "shared");
                    }

                    handed[at] = facts.Props;
                }
            }

            Assert.That(
                floors.FactsWorkedOut(), Is.EqualTo(read.Count), "once for each snapshot read, not each reading");
        }

        /// <summary>
        /// The sim's own (#312): asked to fill no seat, every seat from the first asked taken
        /// already, bots make no floors, nor her decks' Surfaces they would stand on.
        /// </summary>
        [Test]
        public void BotsFillingNoSeatMakeNoFloors()
        {
            MatchConfig config = Steamer(TestData.Calm(), 1);
            Assert.That(BotInputSource.Fill(config, TestData.Bot(), config.Seats), Is.Empty);
            Assert.That(config.Shapes().Has(ShapeStock.Key("deck", 0)), Is.False, "her decks' Surfaces never built");
        }
    }
}

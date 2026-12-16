using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bonus_sea.gd, test for test. The sea decides
    /// (#307, #311). A bonus aboard is lost when water stands at its spot, when she turns past
    /// the floor it lies on, or when the piece of her it lies in is gone: gone from the
    /// snapshot, the sim saying so and the transcript telling it. A planned bonus comes only
    /// to an open spot — none lying there, and no water standing anywhere on its room's floor
    /// as the water stands now, never as the timeline has it next (D10) — so nothing brings a
    /// lost one back: its spot opens again only for a later planned bonus, and only while its
    /// room is dry. BelowDecks' holds flood as Sims.Flooding sinks her.
    /// </summary>
    public class BonusSeaTests
    {
        /// <summary>
        /// When BelowDecks' hold floods (Sims.Flooding): its floor level with the sea on this
        /// tick, under it from the next.
        /// </summary>
        private const double Floods = 2.0;

        /// <summary>
        /// Trimmed this far by the stern, BelowDecks' first hold has the sea over its after end
        /// and short of its spot (Trimmed).
        /// </summary>
        private const double ByTheStern = -5.0;

        /// <summary>
        /// The weak hull's room (test_breaking) whose bonus spot Broken keeps: just fore of the
        /// cut she parts at on her pinned seed, in a room astride it.
        /// </summary>
        private const string Astride = "middle port cabin";

        /// <summary>
        /// The weak hull's match (Broken), made once — it bakes her sinking — and the first
        /// tick it stands in two pieces of her.
        /// </summary>
        private static MatchConfig? _weak;
        private static int _parted = -1;

        /// <summary>
        /// Her sinking with every piece of her gone — wholly under the sea and going down — on
        /// Gone, as a physical sinking's timeline tells it: an authored one never has her go
        /// (SinkSchedule.PieceGoneTick).
        /// </summary>
        private sealed class GoneAt : SinkSchedule
        {
            public int Gone = -1;

            public GoneAt(
                SinkScenario scenario,
                double freeboard,
                SimRng? sinkStream,
                ShipStructure? structure,
                SeaPhysics? sea,
                MustSink.Choice? chosen,
                string? dataRoot)
                : base(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot)
            {
            }

            public override int PieceGoneTick(int piece)
            {
                return Gone;
            }
        }

        /// <summary>The ticks events of a kind came on among some.</summary>
        private static List<int> TicksOf(List<SimEvent> events, SimEvent.EventKind kind)
        {
            List<int> ticks = new List<int>();
            foreach (SimEvent simEvent in Sims.Of(events, kind))
            {
                ticks.Add(simEvent.Tick);
            }

            return ticks;
        }

        private static List<Dictionary<string, object>> Aboard(MatchSim sim)
        {
            return (List<Dictionary<string, object>>)sim.Snapshot()["bonuses"];
        }

        /// <summary>
        /// `make match` tells events of a sim's match with a line for the Double life lost at
        /// BelowDecks' first hold's spot on a tick.
        /// </summary>
        private static void AssertToldLost(MatchSim sim, List<SimEvent> events, int tick)
        {
            MatchTranscript told = new MatchTranscript();
            told.Bonuses(sim.Config);
            told.Add(events);
            string line = MatchTranscript.Clock(tick) + " Double life lost · spot 0";
            Assert.That(told.Text().Split('\n'), Has.Member(line), "the transcript tells it");
        }

        /// <summary>
        /// BelowDecks' hold flooding as Sims.Flooding has it, Floods seconds in, and dry again
        /// by 6.5 s: the sea falling back off its floor from 6 s.
        /// </summary>
        private static SinkScenario Ebbing()
        {
            double floors = TestData.Layout("flat_deck").Freeboard + TestData.HoldFloor;
            return TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, 0.0, 0.0, 0.0 },
                    new[] { Floods, floors, 0.0, 0.0 },
                    new[] { Floods + 1.0, floors + 1.0, 0.0, 0.0 },
                    new[] { 6.0, floors + 1.0, 0.0, 0.0 },
                    new[] { 6.5, floors - 0.5, 0.0, 0.0 },
                    new[] { 600.0, floors - 0.5, 0.0, 0.0 },
                });
        }

        /// <summary>
        /// Calm, trimmed ByTheStern: BelowDecks' first hold has the sea over its after end and
        /// short of its spot, the second hold none.
        /// </summary>
        private static SinkScenario Trimmed()
        {
            return TestData.ScenarioOf(
                new[] { new[] { 0.0, 0.0, ByTheStern, 0.0 }, new[] { 600.0, 0.0, ByTheStern, 0.0 } });
        }

        /// <summary>
        /// The weak hull's match on her pinned breaks_in_two seed, which parts her in two
        /// (test_breaking), played with rules and two bonus spots alone: Astride's, then one of
        /// the test's own on her main deck on the cut she parts at, clear of the sea as she
        /// parts. Her sinking is baked once for the suite.
        /// </summary>
        private static MatchConfig Broken(BonusRules rules)
        {
            if (_weak == null)
            {
                _weak = MatchConfig.FromRules(
                    TestData.MatchRules(), TestData.PinnedSeed("breaks_in_two"), 2, "steamer_weak", TestData.Fleet());
                _weak.CountdownTicks = 0;

                // The reference's one hit, which her pinned seed parts her on (the game's draws wounds, the Rust game's ADR 0146).
                _weak.Scenario = TestData.ReferenceScenario("steamer_open_sea");
                SinkSchedule schedule = _weak.Schedule();
                _parted = Parting(schedule);

                // (Her layout is this config's own, loaded anew, where the Godot test copies the one it shares.)
                ShipLayout layout = _weak.Ship;
                List<ShipBonusSpot> kept = new List<ShipBonusSpot>();
                foreach (ShipBonusSpot spot in layout.BonusSpots)
                {
                    if (layout.Rooms[spot.Room].Name == Astride)
                    {
                        kept.Add(spot);
                    }
                }

                ShipBonusSpot onTheCut = new ShipBonusSpot();
                int fore = schedule.PoseAt(_parted).Standing[1];
                onTheCut.Point = new Vec3(schedule.SpanOf(fore).X, 0.0, 0.0).Held();
                onTheCut.Room = kept[0].Room;
                kept.Add(onTheCut);
                layout.BonusSpots = kept;
            }

            _weak.BonusRules = rules;
            return _weak;
        }

        /// <summary>The first tick a schedule's match stands in more than one piece of her.</summary>
        private static int Parting(SinkSchedule schedule)
        {
            foreach (SinkTimeline.Event told in schedule.Timeline()!.Events)
            {
                if (told.Kind == SinkTimeline.EventKind.Parted)
                {
                    int tick = schedule.PhysicsTick(told.Seconds) - Ticks.Rate;
                    while (schedule.PoseAt(tick).Standing.Length < 2)
                    {
                        tick += 1;
                    }

                    return tick;
                }
            }

            return -1;
        }

        /// <summary>
        /// The spots bonuses came to, in order, over the first 1.5 s of a match on BelowDecks'
        /// two holds sunk as a sinking has her, seed by seed: the plan's first coming 1 s in.
        /// </summary>
        private static List<int> Landed(SinkScenario sinking)
        {
            SortedSet<int> landed = new SortedSet<int>();
            for (int seed = 1; seed < 13; seed++)
            {
                MatchConfig config = TestData.Config(1, sinking, seed, TestData.BelowDecks(2));
                config.BonusRules = TestData.BonusRulesOf();
                MatchSim sim = MatchSim.Create(config);
                foreach (SimEvent simEvent in Sims.Step(sim, Ticks.FromSeconds(1.5)))
                {
                    if (simEvent.Kind == SimEvent.EventKind.BonusCame)
                    {
                        landed.Add(simEvent.Spot);
                    }
                }
            }

            return new List<int>(landed);
        }

        /// <summary>
        /// Water standing at its spot takes a bonus aboard on the tick it reaches it, not
        /// before: lost — gone from the snapshot — and the sim says which, and where.
        /// </summary>
        [Test]
        public void ABonusIsLostOnceWaterStandsAtItsSpot()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 1, null, Sims.Flooding(Floods));
            Sims.BringAboard(sim, 0);
            int floods = Ticks.FromSeconds(Floods);
            List<SimEvent> events = Sims.Step(sim, floods + 1);
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "aboard while the sea stands short of its spot");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusLost), Is.Empty);
            events = Sims.Step(sim);
            Assert.That(sim.State.Bonuses, Is.Empty, "lost once it stands there");
            Assert.That(Aboard(sim), Is.Empty, "gone from the snapshot");
            List<SimEvent> lost = Sims.Of(events, SimEvent.EventKind.BonusLost);
            Assert.That(lost.Count, Is.EqualTo(1), "and the sim says so");
            if (lost.Count == 1)
            {
                Assert.That(lost[0].Tick, Is.EqualTo(floods + 1));
                Assert.That(lost[0].Bonus, Is.EqualTo(0));
                Assert.That(lost[0].Spot, Is.EqualTo(0));
            }

            AssertToldLost(sim, events, floods + 1);
        }

        /// <summary>
        /// What a press takes is what the snapshot before it showed (D13): a bonus aboard as a
        /// tick leaves it is there for the next tick's presses, the sea taking it only once
        /// they are done — a press on the tick the water reaches its spot takes it.
        /// </summary>
        [Test]
        public void APressOnTheTickTheSeaReachesABonusTakesIt()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 1, null, Sims.Flooding(Floods));
            Sims.BringAboard(sim, 0);
            Sims.Place(sim, 0, Sims.ByHoldSpot(), 0.0);
            Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(Floods) + 1);
            Assert.That(Aboard(sim).Count, Is.EqualTo(1), "aboard as the last dry tick leaves it");
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Grab));
            Assert.That(sim.State.Seats[0].Bonuses, Is.EqualTo(new[] { 0 }), "the press takes it");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusLost), Is.Empty, "before the sea can");
        }

        /// <summary>
        /// Her decks stop being floors once she turns past brace_holds_to (Faces): a bonus
        /// aboard is lost on the tick the match turns onto her side, and none comes while it
        /// stands there — the hold dry all the while, lifted clear of the sea.
        /// </summary>
        [Test]
        public void ABonusIsLostAsSheTurnsPastItsFloor()
        {
            SinkScenario rolling = TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, -10.0, 0.0, 0.0 },
                    new[] { 3.0, -10.0, 0.0, 80.0 },
                    new[] { 600.0, -10.0, 0.0, 80.0 },
                });
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0, 2.0, 0.0), 1, null, rolling);
            List<SimEvent> events = new List<SimEvent>();
            int turned = -1;
            int ticks = Ticks.FromSeconds(5.0);
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim));
                if (turned == -1 && sim.State.Up[0] != (int)Faces.Up.Deck)
                {
                    turned = tick;
                }
            }

            Assert.That(turned, Is.Not.EqualTo(-1), "she turned onto her side");
            Vec3 spot = TestData.HoldSpot(0);
            foreach (int tick in new[] { turned, Ticks.FromSeconds(5.0) })
            {
                Assert.That(sim.Surfaces.Wet(spot, sim.Schedule.PoseAt(tick)), Is.False, "dry at " + tick);
            }

            Assert.That(
                TicksOf(events, SimEvent.EventKind.BonusCame), Is.EqualTo(new[] { Ticks.Rate }), "one at 1 s, none at 3 s");
            Assert.That(
                TicksOf(events, SimEvent.EventKind.BonusLost), Is.EqualTo(new[] { turned }), "lost as she turned past it");
            AssertToldLost(sim, events, turned);
        }

        /// <summary>
        /// A bonus aboard goes with the piece of her it lies in: lost on the tick that piece is
        /// gone, its hold dry all the same, and none comes to it after.
        /// </summary>
        [Test]
        public void ABonusIsLostWithThePieceOfHerItLiesIn()
        {
            MatchConfig config = TestData.Config(1, Sims.CalmUntil(600.0), 1, TestData.BelowDecks());
            config.BonusRules = TestData.BonusRulesOf(1.0, 2.0, 0.0);
            GoneAt going = (GoneAt)config.ScheduleAs(
                (scenario, freeboard, stream, structure, sea, chosen, dataRoot) =>
                    new GoneAt(scenario, freeboard, stream, structure, sea, chosen, dataRoot))!;
            int gone = Ticks.FromSeconds(2.0);
            going.Gone = gone;
            MatchSim sim = MatchSim.Create(config);
            Assert.That(sim.Surfaces.Wet(TestData.HoldSpot(0), sim.Schedule.PoseAt(gone)), Is.False, "dry");
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(4.0));
            Assert.That(
                TicksOf(events, SimEvent.EventKind.BonusCame), Is.EqualTo(new[] { Ticks.Rate }), "one at 1 s, none at 3 s");
            Assert.That(TicksOf(events, SimEvent.EventKind.BonusLost), Is.EqualTo(new[] { gone }), "lost as she went");
            AssertToldLost(sim, events, gone);
        }

        /// <summary>
        /// Her floor torn away between two pieces of her takes a bonus lying on it: on the weak
        /// hull, a Double life at the spot on her main deck on the cut she parts at — clear of
        /// the sea under either piece's pose — is lost on the first tick she stands in two
        /// pieces.
        /// </summary>
        [Test]
        public void ABonusIsLostWhereShePartsUnderIt()
        {
            MatchConfig config = Broken(TestData.BonusRulesOf(600.0));
            MatchSim sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, _parted - 1), config);
            Sims.BringAboard(sim, 1);
            Vec3 spot = config.Ship.BonusSpots[1].Point;
            ShipPose parted = sim.Schedule.PoseAt(_parted);
            Assert.That(
                sim.Pieces.PieceAt(parted.Standing, spot.X), Is.EqualTo(-1), "between her pieces as she parts");
            foreach (int piece in parted.Standing)
            {
                Assert.That(sim.Surfaces.Wet(spot, parted.OfPiece(piece)), Is.False, "dry in piece " + piece);
            }

            List<SimEvent> events = Sims.Step(sim, 2);
            Assert.That(TicksOf(events, SimEvent.EventKind.BonusLost), Is.EqualTo(new[] { _parted }), "lost as she parts");
        }

        /// <summary>
        /// Once she has parted, a spot on a piece of her opens by the part of its room on that
        /// piece, in that piece's water — the rest went with another piece of her. On the weak
        /// hull, her middle port cabin, astride the cut, has its floor read wet whole under its
        /// fore piece's pose, yet dry on that piece, with no water at its spot: a Double life
        /// planned then comes to it — the spot on the cut, between her pieces, never open.
        /// </summary>
        [Test]
        public void ARoomAstrideHerPartingOpensByItsPartOnTheSpotSPiece()
        {
            MatchConfig config = Broken(TestData.BonusRulesOf(600.0));
            MatchSim sim = new MatchSim(config);
            ShipBonusSpot at = config.Ship.BonusSpots[0];
            ShipRoom room = config.Ship.Rooms[at.Room];
            int astride = -1;
            for (int tick = _parted; tick < _parted + (10 * Ticks.Rate); tick++)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                int piece = sim.Pieces.PieceAt(pose.Standing, at.Point.X);
                ShipPose posed = pose.OfPiece(piece);
                Rect2 part = sim.Pieces.OnPiece(room.Area, piece);
                if (sim.Surfaces.FloorWet(room.Area, room.FloorHeight, posed)
                    && !sim.Surfaces.FloorWet(part, room.FloorHeight, posed)
                    && !sim.Surfaces.Wet(at.Point, posed))
                {
                    astride = tick;
                    break;
                }
            }

            Assert.That(astride, Is.Not.EqualTo(-1), "a tick its floor reads wet whole, dry on its piece");
            if (astride == -1)
            {
                return;
            }

            double first = Ticks.ToSeconds(astride) * config.Scenario.Clock;
            config = Broken(TestData.BonusRulesOf(first));
            sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, astride), config);
            List<SimEvent> came = Sims.Of(Sims.Step(sim), SimEvent.EventKind.BonusCame);
            Assert.That(came.Count, Is.EqualTo(1), "it came");
            if (came.Count == 1)
            {
                Assert.That(came[0].Tick, Is.EqualTo(astride), "to the cabin's spot");
                Assert.That(came[0].Spot, Is.EqualTo(0), "to the cabin's spot");
            }
        }

        /// <summary>
        /// A spot is open only while no water stands anywhere on its room's floor: the sea over
        /// the first hold's after end, every bonus planned comes to the second hold's spot,
        /// whatever its pick — on an even keel the picks land on both. A bonus lying at the
        /// first hold's spot stays, the water short of it.
        /// </summary>
        [Test]
        public void ASpotOpensOnlyWhileItsRoomSFloorIsDry()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(600.0), 1, null, Trimmed());
            ShipPose pose = sim.Pose();
            Vec3 aft = new Vec3(TestData.HoldAft, TestData.HoldFloor, -3.0);
            Assert.That(sim.Surfaces.Wet(aft, pose), Is.True, "the sea over the first hold's after end");
            Assert.That(sim.Surfaces.Wet(TestData.HoldSpot(0), pose), Is.False, "short of its spot");
            Vec3 secondAft = aft + new Vec3(TestData.HoldLength + 1.0, 0.0, 0.0);
            Assert.That(sim.Surfaces.Wet(secondAft, pose), Is.False, "and of the second hold");
            Assert.That(Landed(Sims.CalmUntil(600.0)), Is.EqualTo(new[] { 0, 1 }), "on an even keel: both");
            Assert.That(Landed(Trimmed()), Is.EqualTo(new[] { 1 }), "by the stern: the second alone");
            Sims.BringAboard(sim, 0);
            List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
            Assert.That(sim.State.Bonuses.Count, Is.EqualTo(1), "one lying at the first hold's spot stays");
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusLost), Is.Empty);
        }

        /// <summary>
        /// The open check reads the water as it stands now, never as the timeline has it next
        /// (D10): the sea level with the hold's floor on the planned tick and over it on the
        /// next, its spot opens all the same — and the bonus that came is lost a tick later.
        /// </summary>
        [Test]
        public void ARoomTheSeaFloodsOnTheNextTickStillOpens()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(Floods), 1, null, Sims.Flooding(Floods));
            int floods = Ticks.FromSeconds(Floods);
            Vec3 spot = TestData.HoldSpot(0);
            Assert.That(sim.Surfaces.Wet(spot, sim.Schedule.PoseAt(floods)), Is.False, "dry on its tick");
            Assert.That(sim.Surfaces.Wet(spot, sim.Schedule.PoseAt(floods + 1)), Is.True, "flooded on the next");
            List<SimEvent> events = Sims.Step(sim, floods + 2);
            Assert.That(TicksOf(events, SimEvent.EventKind.BonusCame), Is.EqualTo(new[] { floods }), "it came on its tick");
            Assert.That(
                TicksOf(events, SimEvent.EventKind.BonusLost), Is.EqualTo(new[] { floods + 1 }), "and was lost on the next");
        }

        /// <summary>
        /// With no room's floor dry, no spot is open: every bonus planned while the sea stands
        /// in the one hold never comes.
        /// </summary>
        [Test]
        public void NoBonusComesWhileEveryRoomIsFlooded()
        {
            BonusRules rules = TestData.BonusRulesOf(Floods + 1.0, 2.0, 0.0);
            MatchSim sim = Sims.BonusSim(rules, 1, null, Sims.Flooding(Floods));
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(10.0));
            Assert.That(Sims.Of(events, SimEvent.EventKind.BonusCame), Is.Empty, "none of the four planned");
            Assert.That(sim.State.Bonuses, Is.Empty);
        }

        /// <summary>
        /// A lost bonus is gone for good: its spot opens again only for a later planned bonus,
        /// and only while its room is dry — none planned while the sea stands there comes, none
        /// comes as it falls back, and the next planned after comes to it.
        /// </summary>
        [Test]
        public void ALostBonusSSpotOpensAgainOnlyForALaterPlannedOneWhileDry()
        {
            MatchSim sim = Sims.BonusSim(TestData.BonusRulesOf(1.0, 3.0, 0.0), 1, null, Ebbing());
            Vec3 spot = TestData.HoldSpot(0);
            int dryAt = Ticks.FromSeconds(6.4);
            Assert.That(sim.Surfaces.Wet(spot, sim.Schedule.PoseAt(dryAt)), Is.False, "dry again by 6.4 s");
            List<SimEvent> events = Sims.Step(sim, Ticks.FromSeconds(8.0));
            int[] came = { Ticks.FromSeconds(1.0), Ticks.FromSeconds(7.0) };
            Assert.That(TicksOf(events, SimEvent.EventKind.BonusCame), Is.EqualTo(came), "at 1 s and 7 s, never at 4 s");
            int floods = Ticks.FromSeconds(Floods);
            Assert.That(
                TicksOf(events, SimEvent.EventKind.BonusLost), Is.EqualTo(new[] { floods + 1 }), "the first lost to it");
            List<SimEvent> all = Sims.Of(events, SimEvent.EventKind.BonusCame);
            Assert.That(all[all.Count - 1].Spot, Is.EqualTo(0), "the second at its spot");
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_match_end.gd: every match ends (§5b.1).
    /// There is no cap on a match: it ends by the brawl or, once she is gone, by the cold,
    /// and every match's hit sinks her. So every match ending comes to three things, and
    /// none of them plays a match that lasts hours (§5b.4): every match hit founders within
    /// the bake's cap — bakes alone, MustSinkTests'; a match on an explicit fast hit ends by
    /// the brawl or the cold; a body inside her as she goes is out with her; and a match
    /// follows her past any attitude (SH32), standing on whichever of her faces turn up.
    /// The Godot test's first match is the bots'; until they are ported (#12) its seats are
    /// scripted (ScriptedSeat).
    /// </summary>
    [Category("Long")]
    public class MatchEndTests
    {
        private const int Seats = 8;

        /// <summary>
        /// Once she is gone and everyone swims, the cold meter (4 s) settles it: well within
        /// this many seconds.
        /// </summary>
        private const double SettledWithin = 30.0;

        /// <summary>
        /// The default match on a seed, struck by an explicit hit of the fixtures — the fast
        /// one unless told; "steep" is a wide gash forward: by the head she stands past 45° a
        /// minute and more before she is gone.
        /// </summary>
        private static MatchConfig FastConfig(long seed, string hit = "fast")
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), seed, Seats);
            SinkScenario given = config.Scenario.Copy();
            given.ExplicitHit = TestData.Hit(hit);
            config.Scenario = given;
            return config;
        }

        [Test]
        public void MatchAlwaysEnds()
        {
            MatchConfig config = FastConfig(1);
            MatchRunner runner = new MatchRunner(MatchSim.Create(config), ScriptedSeat.Fill(config));
            SinkSchedule schedule = runner.Sim.Schedule;
            int gone = schedule.GoneTick();
            Assert.That(schedule.Timeline()!.GoneAt, Is.InRange(0.0, 300.0), "the fast hit: gone in 5 min of physics");
            Assert.That(
                gone - schedule.HitTick(),
                Is.InRange(0, Ticks.FromSeconds(SinkPacing.LoadDefault(TestData.Root).Length * 1.5)),
                "played within half again her paced length");
            SimEvent? ended = null;
            int bound = gone + Ticks.FromSeconds(SettledWithin);
            while (!runner.IsOver() && runner.Tick() <= bound)
            {
                foreach (SimEvent simEvent in runner.Step())
                {
                    if (simEvent.Kind == SimEvent.EventKind.MatchEnded)
                    {
                        ended = simEvent;
                    }
                }
            }

            Assert.That(ended, Is.Not.Null, "the match on the fast hit ends");
            if (ended != null)
            {
                Assert.That(ended.Tick, Is.LessThanOrEqualTo(bound), "by the brawl, or by the cold once she is gone");
            }
        }

        [Test]
        public void ABodyInsideHerAsSheGoesIsOutWithHer()
        {
            MatchConfig config = FastConfig(2);
            config.Seats = 3;
            MatchSim sim = MatchSim.Create(config);
            int gone = sim.Schedule.GoneTick();
            ShipLayout layout = config.Ship;

            // The tick before she goes: one in the saloon, two swimming clear of her on the sea.
            sim.State.Tick = gone - 1;
            sim.State.Phase = MatchState.MatchPhase.Live;
            Sims.Place(sim, 0, new Vec3(1.5, 0.0, 0.0));
            Sims.Swim(sim, 1, new Vec3(0.0, 0.0, 12.0));
            Sims.Swim(sim, 2, new Vec3(0.0, 0.0, -12.0));
            Assert.That(sim.Pose().CellAt(sim.State.Seats[0].Pos), Is.Not.EqualTo(CellMap.None), "seat 0 is inside her");
            List<SimEvent> events = Sims.Step(sim, 2);
            List<int> outs = new List<int>();
            List<PlayerState.Cause> causes = new List<PlayerState.Cause>();
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == SimEvent.EventKind.SeatOut)
                {
                    outs.Add(simEvent.Seat);
                    causes.Add(simEvent.Cause);
                }
            }

            Assert.That(outs, Is.EqualTo(new List<int> { 0 }), "the one inside goes with her, the swimmers swim on");
            Assert.That(sim.State.Seats[0].OutTick, Is.EqualTo(gone), "on the tick she goes");

            // However dry it stands — a sealed hold can keep its air all the way down — it is
            // not the cold that puts it out, and nothing may say so.
            Assert.That(
                causes, Is.EqualTo(new List<PlayerState.Cause> { PlayerState.Cause.WithHer }), "out with her, not by the cold");
            Assert.That(sim.State.Seats[0].OutCause, Is.EqualTo(PlayerState.Cause.WithHer));
            MatchTranscript told = new MatchTranscript();
            told.Add(events);
            Assert.That(told.Text(), Does.Contain(" seat 0 out · with her · place "), "and told so");
            Assert.That(sim.Pose().CellAt(new Vec3(1.5, 0.0, 0.0)), Is.EqualTo(layout.Structure!.CellNamed("saloon")));
        }

        [Test]
        public void TheMatchFollowsHerOntoAnotherFace()
        {
            // SH27's interim rule is gone (SH32): past 45° nobody goes out — the match stands on
            // whichever of her faces turn up, and her bodies fall onto them.
            MatchConfig config = FastConfig(3, "steep");
            config.Seats = 3;
            MatchSim sim = MatchSim.Create(config);
            BrawlRules rules = config.Rules;
            int turned = -1;
            for (int tick = sim.Schedule.HitTick(); tick < sim.Schedule.GoneTick(); tick++)
            {
                int up = Faces.UpAfter(sim.Schedule.PoseAt(tick), (int)Faces.Up.Deck, rules.BraceHoldsTo);
                if (up != (int)Faces.Up.Deck)
                {
                    turned = tick;
                    break;
                }
            }

            Assert.That(turned, Is.GreaterThan(0), "the steep hit stands her past the band before she is gone");
            sim.State.Tick = turned - 1;
            sim.State.Phase = MatchState.MatchPhase.Live;
            for (int seat = 0; seat < 3; seat++)
            {
                Sims.Place(sim, seat, new Vec3(-2.0 + (seat * 2.0), 2.5, 0.0));
            }

            List<SimEvent> events = Sims.Step(sim, 2);
            Assert.That(sim.State.Up[0], Is.Not.EqualTo((int)Faces.Up.Deck), "the match stands on another face of her");
            foreach (SimEvent simEvent in events)
            {
                Assert.That(simEvent.Kind, Is.Not.EqualTo(SimEvent.EventKind.SeatOut), "nobody goes out as she turns");
            }

            for (int seat = 0; seat < 3; seat++)
            {
                PlayerState body = sim.State.Seats[seat];
                Assert.That(body.Body, Is.Not.EqualTo(PlayerState.PlayerBody.Grounded), "off the deck it stood on, falling");

                // Upright about its middle in the new frame: half a body's height off, at most.
                Vec3 stood = new Vec3(-2.0 + (seat * 2.0), 2.5, 0.0);
                Assert.That(body.Pos.DistanceTo(stood), Is.LessThan(config.Rules.BodyHeight), "where it stood");
            }
        }

        [Test]
        public void ALoneSeatMatchRunsUntilItGoesOut()
        {
            MatchConfig config = FastConfig(4);
            config.Seats = 1;
            MatchSim sim = MatchSim.Create(config);
            int bound = sim.Schedule.GoneTick() + Ticks.FromSeconds(SettledWithin);
            List<SimEvent> ended = new List<SimEvent>();
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(sim.IsOver(), Is.False, "one seat left is not a match won");
            while (!sim.IsOver() && sim.State.Tick <= bound)
            {
                events.AddRange(Sims.Step(sim));
            }

            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == SimEvent.EventKind.MatchEnded)
                {
                    ended.Add(simEvent);
                }
            }

            Assert.That(sim.IsOver(), Is.True, "the lone seat goes out, at the latest by the cold");
            Assert.That(sim.State.Phase, Is.EqualTo(MatchState.MatchPhase.Ended));
            Assert.That(ended.Count, Is.EqualTo(1), "the match ends once");
            if (ended.Count == 1)
            {
                Assert.That(ended[0].Tick, Is.EqualTo(sim.State.Seats[0].OutTick), "on the tick it goes out");
                Assert.That(ended[0].Seat, Is.EqualTo(-1), "with nobody left to win");
            }

            Assert.That(sim.State.Winner(), Is.EqualTo(-1));
        }
    }
}

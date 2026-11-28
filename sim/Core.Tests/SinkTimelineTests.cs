using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sink_timeline.gd, test for test. The baked
    /// timeline (§5b.4, SH28): a pure function of (ship, scenario, seed); its compaction
    /// within keep_level, keep_turn_deg and keep_air of the bake; its events at their own
    /// seconds, each warned before it happens; its bytes read back exactly; and its digest
    /// moved by any byte. Bakes alone, no match played.
    /// MatchConfig is not ported, so where the Godot tests take a match's sinking from its
    /// config (test_timeline_is_pure_in_ship_scenario_and_seed, test_bytes_round_trip_exactly)
    /// the must-sink rule is run here as the config runs it: MustSink.Choose on the steamer in
    /// her open sea, and MustSink.Choosing worked a few steps a slice for the config's
    /// bake_some.
    /// </summary>
    [Category("Long")]
    public class SinkTimelineTests
    {
        private const long Seed = 1701;

        /// <summary>How far apart, in physics seconds, the compaction is read between the bake's states.</summary>
        private const double Between = 0.5;

        private ShipStructure _structure = null!;
        private SinkScenario _scenario = null!;
        private SeaPhysics _sea = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("steamer");
            _scenario = TestData.Scenario("steamer_open_sea");
            _sea = TestData.Sea();
        }

        [Test]
        public void TimelineIsPureInShipScenarioAndSeed()
        {
            SinkTimeline straight = Chosen(Seed, _scenario);

            // Another stream rolled first, and the bake run a few steps a slice: the same bytes.
            SeedStreams.Derive(Seed, "match").Randi();
            MustSink.Choosing sliced = new MustSink.Choosing(
                TestData.Structure("steamer"), _scenario, SeedStreams.Derive(Seed, "sink"), TestData.Sea());
            int slices = 0;
            while (!sliced.Work(7))
            {
                slices += 1;
            }

            Assert.That(slices, Is.GreaterThan(10), "baked across many slices");
            SinkTimeline slicedTimeline = sliced.Choice()!.Timeline!;
            Assert.That(slicedTimeline.Digest(), Is.EqualTo(straight.Digest()), "the same seed, the same");
            Assert.That(slicedTimeline.ToBytes(), Is.EqualTo(straight.ToBytes()), "byte for byte");
            Assert.That(Chosen(Seed + 1, _scenario).Digest(), Is.Not.EqualTo(straight.Digest()), "another seed");
            SinkScenario given = TestData.Scenario("steamer_open_sea");
            given.ExplicitHit = TestData.Hit("fast");
            Assert.That(Chosen(Seed, given).Digest(), Is.Not.EqualTo(straight.Digest()), "another scenario");
        }

        [Test]
        public void CompactionStaysWithinTolerance()
        {
            SinkBake bake = Bake(TestData.Hit("steep"));
            SinkTimeline timeline = bake.Timeline();
            SinkTimeline every = bake.Uncompacted();
            Assert.That(timeline.Count(), Is.LessThan(every.Count()), "states dropped");
            Assert.That(every.Count(), Is.EqualTo(bake.Times().Count), "the uncompacted keeps them all");
            double turn = _sea.KeepTurnDeg + 1e-3;
            double level = _sea.KeepLevel + 1e-6;
            double air = _sea.KeepAir + (1.0 / SinkTimeline.PerMetre);
            double worstLevel = 0.0;
            double worstTurn = 0.0;
            double worstAir = 0.0;
            int pockets = 0;
            List<double> times = bake.Times();
            List<double> seas = bake.Seas();
            List<double> heads = bake.Heads();
            List<double> bakedPockets = bake.Pockets();
            int cells = bake.Cells();
            for (int state = 0; state < times.Count; state++)
            {
                // At the microsecond the timeline holds it at: a pocket comes or goes on a kept
                // state's very second.
                double at = Math.Round(times[state] * SinkTimeline.PerSecond, MidpointRounding.AwayFromZero)
                    / SinkTimeline.PerSecond;
                Reading read = new Reading(timeline, at);
                worstLevel = Math.Max(worstLevel, Math.Abs(read.Sea - seas[state]));
                for (int cell = 0; cell < cells; cell++)
                {
                    double off = read.Heads[cell] - heads[(state * cells) + cell];

                    // Up her, and in the world, where her height in the sea carries it too.
                    worstLevel = Math.Max(worstLevel, Math.Max(Math.Abs(off), Math.Abs(off - read.Sea + seas[state])));
                    double truth = bakedPockets[(state * cells) + cell];
                    double pocket = read.Pockets[cell];
                    Assert.That(pocket > 0.0, Is.EqualTo(truth > 0.0), "a pocket where the bake has one");
                    worstAir = Math.Max(worstAir, Math.Abs(pocket - truth));
                    pockets += truth > 0.0 ? 1 : 0;
                }

                worstTurn = Math.Max(worstTurn, DegreesApart(read.Quaternion, Truth(bake, state)));
            }

            Assert.That(worstLevel, Is.LessThanOrEqualTo(level), "every state's water within keep_level");
            Assert.That(worstTurn, Is.LessThanOrEqualTo(turn), "every state's attitude within keep_turn_deg");
            Assert.That(pockets, Is.GreaterThan(0), "air trapped on the way");
            Assert.That(worstAir, Is.LessThanOrEqualTo(air), "every pocket's pressure within keep_air");

            // Between the states too, against the uncompacted read the same way: no step.
            double seconds = 0.0;
            double betweenLevel = 0.0;
            double betweenTurn = 0.0;
            while (seconds < timeline.Length())
            {
                Reading one = new Reading(timeline, seconds);
                Reading other = new Reading(every, seconds);
                betweenLevel = Math.Max(betweenLevel, Math.Abs(one.Sea - other.Sea));
                for (int cell = 0; cell < timeline.Cells; cell++)
                {
                    betweenLevel = Math.Max(betweenLevel, Math.Abs(one.Heads[cell] - other.Heads[cell]));
                }

                betweenTurn = Math.Max(betweenTurn, DegreesApart(one.Quaternion, other.Quaternion));
                seconds += Between;
            }

            Assert.That(betweenLevel, Is.LessThanOrEqualTo(level + (1.0 / SinkTimeline.PerMetre)), "water, read between");
            Assert.That(betweenTurn, Is.LessThanOrEqualTo(turn), "attitude, read between");
        }

        [Test]
        public void EventsKeepTheirExactTimes()
        {
            SinkBake bake = Bake(TestData.Hit("steep"));
            bake.Run(SinkBake.EveryStep);
            List<double> baked = new List<double>();
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                baked.Add(happened.Seconds);
            }

            SinkTimeline timeline = SinkTimeline.FromBytes(bake.Timeline().ToBytes())!;
            Assert.That(timeline.Events.Count, Is.EqualTo(baked.Count), "every event kept");
            HashSet<SinkTimeline.EventKind> kinds = new HashSet<SinkTimeline.EventKind>();
            for (int index = 0; index < baked.Count; index++)
            {
                SinkTimeline.Event happened = timeline.Events[index];
                kinds.Add(happened.Kind);
                Assert.That(happened.Seconds, Is.EqualTo(baked[index]).Within(0.5 / SinkTimeline.PerSecond));

                // A lurch's warning comes before it; a short falls inside its step, never landed
                // on (#112).
                if (happened.Kind == SinkTimeline.EventKind.Lurching || happened.Kind == SinkTimeline.EventKind.Shorted)
                {
                    continue;
                }

                int frame = timeline.FrameAt(happened.Seconds);
                Assert.That(timeline.Times[frame], Is.EqualTo(happened.Seconds), "a kept state at its very second");
            }

            foreach (SinkTimeline.EventKind kind in new[]
            {
                SinkTimeline.EventKind.Full, SinkTimeline.EventKind.Spilling, SinkTimeline.EventKind.Lurched,
            })
            {
                Assert.That(kinds.Contains(kind), Is.True, kind + " among them");
            }
        }

        [Test]
        public void TheStepLandsOnEachCeilingItReaches()
        {
            // With the failures stage off: a wall's panel giving way just under a ceiling pours in
            // faster than LAND_TRIES guesses close on (SH31).
            SeaPhysics level = TestData.Sea();
            level.Attitude = false;
            level.Failures = false;
            SinkBake bake = Bake(TestData.Hit("fast"), level);
            bake.Run(SinkBake.EveryStep);

            // Level, each cell's ceiling stays put: how far its water is from full is read off
            // it — a full cell's head is the push it passes on.
            int cells = bake.Cells();
            int full = 0;
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind != SinkTimeline.EventKind.Full)
                {
                    continue;
                }

                int cell = _structure.CellNamed(happened.Name);
                int state = bake.Times().IndexOf(happened.Seconds);
                double room = bake.Room(cell, bake.Waters()[(state * cells) + cell]);
                double before = bake.Room(cell, bake.Waters()[((state - 1) * cells) + cell]);
                Assert.That(before, Is.GreaterThan(SinkBake.Reached), happened.Name + ": under it a step before");
                Assert.That(room, Is.EqualTo(0.0).Within(1e-2), happened.Name + ": landed on its ceiling");
                full += 1;
            }

            Assert.That(full, Is.GreaterThan(2), "cells filled to their ceilings");
        }

        [Test]
        public void EveryWarningComesBeforeItsEvent()
        {
            int lurches = 0;
            int falls = 0;
            List<SinkTimeline> timelines = new List<SinkTimeline> { Bake(TestData.Hit("steep")).Timeline() };
            for (int seedValue = 1; seedValue < 13; seedValue++)
            {
                timelines.Add(TestData.MatchHit(seedValue).Timeline!);
            }

            foreach (SinkTimeline timeline in timelines)
            {
                foreach (SinkTimeline.Event happened in timeline.Events)
                {
                    Assert.That(happened.Warned, Is.LessThanOrEqualTo(happened.Seconds), "warned no later than it happens");
                    if (happened.Kind == SinkTimeline.EventKind.FunnelFalling)
                    {
                        // A funnel's fall, at its creak (SH31): never less than fall_warning ahead.
                        falls += 1;
                        Assert.That(
                            happened.Warned, Is.LessThanOrEqualTo(Math.Max(happened.Seconds - _sea.FallWarning, 0.0)));
                        bool creaked = false;
                        foreach (SinkTimeline.Event warning in timeline.Events)
                        {
                            if (warning.Kind == SinkTimeline.EventKind.FunnelStraining)
                            {
                                creaked = creaked || warning.Seconds == happened.Warned;
                            }
                        }

                        Assert.That(creaked, Is.True, "its creak at its warning's second");
                        continue;
                    }

                    if (happened.Kind != SinkTimeline.EventKind.Lurched)
                    {
                        Assert.That(happened.Warned, Is.EqualTo(happened.Seconds), "nothing else is warned of");
                        continue;
                    }

                    lurches += 1;
                    if (happened.Warned > 0.0)
                    {
                        // In the whole microseconds the timeline keeps its seconds in: a warning
                        // placed exactly lurch_warning ahead is ahead by it, whatever the floats'
                        // last bit says of its second less one.
                        long ahead = Micros(_sea.LurchWarning);
                        Assert.That(
                            Micros(happened.Warned), Is.LessThanOrEqualTo(Micros(happened.Seconds) - ahead), "a second ahead");
                    }

                    bool told = false;
                    foreach (SinkTimeline.Event warning in timeline.Events)
                    {
                        if (warning.Kind == SinkTimeline.EventKind.Lurching && warning.Seconds == happened.Warned)
                        {
                            told = told || warning.HeelDeg == happened.HeelDeg;
                        }
                    }

                    Assert.That(told, Is.True, "a lurch coming at its warning's second");
                }
            }

            Assert.That(lurches, Is.GreaterThan(0), "lurches among them");
            Assert.That(falls, Is.GreaterThan(0), "and funnels' falls");
        }

        [Test]
        public void BytesRoundTripExactly()
        {
            SinkTimeline timeline = Chosen(Seed, _scenario);
            foreach (SinkTimeline made in new[] { timeline, Bake(TestData.Hit("steep")).Timeline() })
            {
                byte[] bytes = made.ToBytes();
                SinkTimeline? back = SinkTimeline.FromBytes(bytes);
                Assert.That(back, Is.Not.Null);
                Assert.That(back!.ToBytes(), Is.EqualTo(bytes), "the same bytes again");
                Assert.That(back.Digest(), Is.EqualTo(made.Digest()));
                Assert.That(back.Times, Is.EqualTo(made.Times));
                Assert.That(back.Seas, Is.EqualTo(made.Seas));
                Assert.That(back.Rotations, Is.EqualTo(made.Rotations));
                Assert.That(back.Heads, Is.EqualTo(made.Heads));
                Assert.That(back.Origin, Is.EqualTo(made.Origin));
                Assert.That(back.Passages, Is.EqualTo(made.Passages), "the openings it keeps flows for");
                Assert.That(back.Flows, Is.EqualTo(made.Flows), "the water through each");
                Assert.That(back.Sunk, Is.EqualTo(made.Sunk), "her flooding, as the clock paces it");
                Assert.That(back.End, Is.EqualTo(made.End));
                Assert.That(
                    new[] { back.GoneAt, back.Rest, back.Steps, back.Length() },
                    Is.EqualTo(new[] { made.GoneAt, made.Rest, made.Steps, made.Length() }));
                Assert.That(back.Events.Count, Is.EqualTo(made.Events.Count));
                for (int index = 0; index < back.Events.Count; index++)
                {
                    SinkTimeline.Event one = back.Events[index];
                    SinkTimeline.Event other = made.Events[index];
                    Assert.That(one.Kind, Is.EqualTo(other.Kind));
                    Assert.That(one.Name, Is.EqualTo(other.Name));
                    Assert.That(
                        new[] { one.Seconds, one.HeelDeg, one.Lasts, one.Warned },
                        Is.EqualTo(new[] { other.Seconds, other.HeelDeg, other.Lasts, other.Warned }));
                }
            }

            // A page at a time, as a client takes them: out of order, or not as claimed, refused.
            List<byte[]> sections = timeline.Sections();
            Assert.That(sections.Count, Is.GreaterThan(2), "more than one page");
            SinkTimeline coming = SinkTimeline.Opened(sections[0])!;
            Assert.That(coming.Count(), Is.EqualTo(0));
            Assert.That(coming.Total(), Is.EqualTo(timeline.Count()));
            Assert.That(coming.AddPage(sections[2]), Is.False, "the second page before the first");
            for (int page = 1; page < sections.Count; page++)
            {
                Assert.That(coming.AddPage(sections[page]), Is.True, "page " + page);
            }

            Assert.That(coming.Sunk, Is.EqualTo(timeline.Sunk), "paced from the header alone, before any page");
            Assert.That(coming.IsWhole(), Is.True);
            Assert.That(coming.Digest(), Is.EqualTo(timeline.Digest()));
        }

        [Test]
        public void HashChangesWithAnyByte()
        {
            byte[] bytes = Bake(TestData.Hit("fast")).Timeline().ToBytes();
            string digest = SinkTimeline.DigestOfBytes(bytes);
            int same = 0;
            for (int index = 0; index < bytes.Length; index++)
            {
                byte[] changed = (byte[])bytes.Clone();
                changed[index] ^= (byte)(0x01 << (index % 8));
                if (SinkTimeline.DigestOfBytes(changed) == digest)
                {
                    same += 1;
                }
            }

            Assert.That(same, Is.EqualTo(0), "every one of " + bytes.Length + " bytes moves the digest");
            SinkTimeline opened = SinkTimeline.FromBytes(bytes)!;
            byte[] tampered = (byte[])bytes.Clone();
            tampered[tampered.Length - 3] ^= 0x10;
            Assert.That(SinkTimeline.FromBytes(tampered), Is.Null, "a page not as its header claims is refused");
            Assert.That(opened.Digest(), Is.EqualTo(digest));
        }

        [Test]
        public void HerFloodingIsRecordedAsSheTakesIt()
        {
            // The second she first holds each fortieth of the most water she holds by the time she
            // goes — her cells fill on as she goes down, past what sank her: rising, each the first
            // state that holds that much, the last no later than her going.
            SinkBake bake = Bake(TestData.Hit("fast"));
            SinkTimeline timeline = bake.Timeline();
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "the fast hit sinks her");
            Assert.That(timeline.Sunk.Length, Is.EqualTo(SinkTimeline.SunkSteps));
            int cells = bake.Cells();
            List<double> waters = bake.Waters();
            List<double> times = bake.Times();
            List<double> held = new List<double>();
            double most = 0.0;
            for (int state = 0; state < times.Count; state++)
            {
                if (times[state] > bake.GoneAt())
                {
                    break;
                }

                double water = 0.0;
                for (int cell = 0; cell < cells; cell++)
                {
                    water += waters[(state * cells) + cell];
                }

                most = Math.Max(most, water);
                held.Add(most);
            }

            double before = 0.0;
            for (int step = 0; step < SinkTimeline.SunkSteps; step++)
            {
                double at = timeline.Sunk[step];
                Assert.That(at, Is.GreaterThanOrEqualTo(before), "step " + step + " rises");
                before = at;
                int state = -1;
                for (int index = 0; index < times.Count; index++)
                {
                    if (Math.Abs(times[index] - at) < 1e-6)
                    {
                        state = index;
                        break;
                    }
                }

                Assert.That(state, Is.Not.EqualTo(-1), "step " + step + " stands on a state of the bake");
                double share = (step + 1.0) / SinkTimeline.SunkSteps;
                Assert.That(held[state], Is.GreaterThanOrEqualTo((most * share) - 1e-6), "step " + step + " holds its share");
                if (state > 0)
                {
                    Assert.That(held[state - 1], Is.LessThan((most * share) - 1e-6), "and the state before does not");
                }
            }

            Assert.That(
                timeline.Sunk[SinkTimeline.SunkSteps - 1], Is.LessThanOrEqualTo(timeline.GoneAt), "full as she goes");
        }

        [Test]
        public void ItsFlowsKeepTheWaterEachOpeningPassed()
        {
            // Per opening the stepper sweeps, by name, how fast water passed it on average over
            // each kept stretch: over the stretches together, what the bake found passing it in
            // every step, to the hundredth of a m³ a second each stretch is kept to.
            SinkBake bake = Bake(TestData.Hit("fast"));
            SinkTimeline timeline = bake.Timeline();
            SinkStepper stepper = new SinkStepper(
                _structure, HitMapper.MapExplicit(TestData.Hit("fast"), _structure, _scenario.Hit!), _sea);
            Assert.That(timeline.Passages, Is.EqualTo(stepper.OpeningNames()), "the stepper's openings, in order");
            int countOf = timeline.Passages.Count;
            Assert.That(timeline.Flows.Count, Is.EqualTo(timeline.Count() * countOf));
            int states = bake.Times().Count;
            int poured = 0;
            for (int passage = 0; passage < countOf; passage++)
            {
                double truth = 0.0;
                for (int state = 0; state < states; state++)
                {
                    truth += bake.Passed[(state * countOf) + passage];
                }

                double kept = 0.0;
                for (int frame = 1; frame < timeline.Count(); frame++)
                {
                    double span = timeline.Times[frame] - timeline.Times[frame - 1];
                    double flow = timeline.Flow(frame - 1, frame, passage);
                    Assert.That(flow, Is.GreaterThanOrEqualTo(0.0), "either way, a rate");
                    kept += flow * span;
                }

                double slack = (0.5 / SinkTimeline.PerFlow * timeline.Length()) + 1e-6;
                Assert.That(kept, Is.EqualTo(truth).Within(slack), timeline.Passages[passage] + ": its water");
                poured += truth > 1.0 ? 1 : 0;
            }

            Assert.That(poured, Is.GreaterThan(1), "water through more than one opening");
            Assert.That(timeline.Flow(0, 0, 0), Is.EqualTo(0.0), "none before the first state");
        }

        /// <summary>The bake of an explicit hit, under a sea — the shipped physics unless told.</summary>
        private SinkBake Bake(IcebergHit hit, SeaPhysics? sea = null)
        {
            SeaPhysics physics = sea ?? _sea;
            HitDamage damage = HitMapper.MapExplicit(hit, _structure, _scenario.Hit!);
            return new SinkBake(new SinkStepper(_structure, damage, physics), physics, _scenario.BakeCap);
        }

        /// <summary>
        /// The sinking of the steamer's match on a seed in a scenario, as the match's config
        /// has the must-sink rule choose it.
        /// </summary>
        private static SinkTimeline Chosen(long seedValue, SinkScenario scenario)
        {
            return MustSink.Choose(
                TestData.Structure("steamer"), scenario, SeedStreams.Derive(seedValue, "sink"), TestData.Sea()).Timeline!;
        }

        /// <summary>The angle in degrees between two unit quaternions, w x y z.</summary>
        private static double DegreesApart(double[] one, double[] other)
        {
            double dot = 0.0;
            for (int part = 0; part < 4; part++)
            {
                dot += one[part] * other[part];
            }

            return 2.0 * Math.Acos(Math.Min(Math.Abs(dot), 1.0)) * 180.0 / Math.PI;
        }

        private static double[] Truth(SinkBake bake, int state)
        {
            return SinkTimeline.QuaternionOf(bake.Rotations().GetRange(state * 9, 9).ToArray());
        }

        private static long Micros(double seconds)
        {
            return (long)Math.Round(seconds * SinkTimeline.PerSecond, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// A timeline read at a second of physics, as SinkSchedule reads it between two kept
        /// states: the sea, every cell's head, her rotation, and every cell's pocket.
        /// </summary>
        private sealed class Reading
        {
            public readonly double Sea;
            public readonly double[] Heads;
            public readonly double[] Quaternion;
            public readonly double[] Pockets;

            public Reading(SinkTimeline timeline, double seconds)
            {
                int frame = timeline.FrameAt(seconds);
                int next = Math.Min(frame + 1, timeline.Count() - 1);
                double span = timeline.Times[next] - timeline.Times[frame];
                double weight = span > 0.0 ? Math.Min(Math.Max((seconds - timeline.Times[frame]) / span, 0.0), 1.0) : 0.0;
                Heads = new double[timeline.Cells];
                Pockets = new double[timeline.Cells];
                for (int cell = 0; cell < timeline.Cells; cell++)
                {
                    double a = timeline.Heads[(frame * timeline.Cells) + cell];
                    Heads[cell] = a + ((timeline.Heads[(next * timeline.Cells) + cell] - a) * weight);
                    Pockets[cell] = timeline.Pocket(frame, next, weight, cell);
                }

                Sea = timeline.Seas[frame] + ((timeline.Seas[next] - timeline.Seas[frame]) * weight);
                Quaternion = timeline.Blended(frame, next, weight);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_timeline_stream.gd. The sinking reaches a
    /// client as data, never as a computation (D11, §5b.4): the server bakes the match's
    /// timeline, BEGIN carries its digest, and the server streams it — header first, each page
    /// ahead of the tick that reads it — to a client that checks every byte against that
    /// digest, plays it as the server has it, refuses one that does not check out, and never
    /// bakes. Over loopbacks, as RoomClients a menu would drive.
    ///
    /// The spoiling server end is handed the section it spoils, where Godot keeps it in a
    /// static of the class.
    /// </summary>
    [Category("Matches")]
    public class TimelineStreamTests
    {
        /// <summary>Beats enough for a timeline's first sections to cross a loopback.</summary>
        private const int Arriving = 4;

        /// <summary>How far the stream is walked, in ticks at a time, from the hit to the end.</summary>
        private const int Stride = 30;

        /// <summary>A server end that spoils one section of every timeline it sends: a byte of it flipped on the way.</summary>
        private sealed class Spoiling : LoopbackTransport
        {
            private readonly long _section;

            public Spoiling(int peerId, NetClock clock, NetConditions conditions, SimRng stream, long section)
                : base(peerId, clock, conditions, stream)
            {
                _section = section;
            }

            public override void Send(int toPeer, byte[] bytes)
            {
                int opening = 1 + WireCodec.HashBytes;
                byte[] spoilt = bytes;
                if (bytes.Length > opening + 5 && bytes[opening] == (int)WireCodec.Kind.Timeline)
                {
                    long section = bytes[opening + 1] | ((long)bytes[opening + 2] << 8)
                        | ((long)bytes[opening + 3] << 16) | ((long)bytes[opening + 4] << 24);
                    if (section == _section)
                    {
                        spoilt = (byte[])bytes.Clone();
                        spoilt[spoilt.Length - 7] ^= 0x20;
                    }
                }

                base.Send(toPeer, spoilt);
            }
        }

        private static RoomFixtures.EndMaker SpoilingAt(long section)
        {
            return (peer, clock, conditions, stream) => new Spoiling(peer, clock, conditions, stream, section);
        }

        /// <summary>
        /// A fixture's one-player room's match, started: the config its client began, or null
        /// when it never did within Arriving beats.
        /// </summary>
        private static MatchConfig? Begun(RoomFixtures fixture, RoomClient player)
        {
            List<MatchConfig> begun = new List<MatchConfig>();
            player.Began += (config, seat) => begun.Add(config);
            player.StartMatch();
            for (int beat = 0; beat < Arriving; beat++)
            {
                fixture.Beat();
            }

            return begun.Count > 0 ? begun[0] : null;
        }

        [Test]
        public void ClientPlaysTheHostsTimeline()
        {
            // Every page due at once — its lead longer than any sinking — so the whole of it is
            // here to play, however many pages it runs to.
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.TimelineLead = 1e6));
            RoomClient player = fixture.RoomOf(1)[0];
            MatchConfig? config = Begun(fixture, player);
            Assert.That(config, Is.Not.Null, "the match began");
            MatchConfig served = fixture.Room(player).Host!.Runner.Sim.Config;
            Assert.That(config!.Scenario.Clock, Is.EqualTo(fixture.MatchRules.Sinking!.Clock), "paced, as the server says");
            Assert.That(config.DataHash(), Is.EqualTo(served.DataHash()), "the server's match, to its data");
            SinkSchedule host = fixture.Room(player).Host!.Runner.Sim.Schedule;
            MustSink.Choice choice = config.Sinking()!;
            Assert.That(choice.Received, Is.True, "the client's sinking came from the server");
            Assert.That(config.BakeSteps(), Is.EqualTo(0), "and no step of it was baked here");
            SinkTimeline timeline = choice.Timeline!;
            Assert.That(timeline.IsWhole(), Is.True, "every page came");
            Assert.That(timeline.Digest(), Is.EqualTo(host.Timeline()!.Digest()), "the server's timeline, to the byte");
            SinkSchedule schedule = config.Schedule();
            Assert.That(schedule.HitTick(), Is.EqualTo(host.HitTick()), "struck when the server strikes her");
            Assert.That(schedule.Hit()!.StartX, Is.EqualTo(host.Hit()!.StartX), "where it strikes her");
            Assert.That(schedule.Damage()!.Area(), Is.EqualTo(host.Damage()!.Area()), "and as hard");
            Assert.That(
                new[] { schedule.GoneTick(), schedule.EndTick() }, Is.EqualTo(new[] { host.GoneTick(), host.EndTick() }));
            int tick = 0;
            while (tick <= host.EndTick())
            {
                ShipPose mine = schedule.PoseAt(tick);
                ShipPose theirs = host.PoseAt(tick);
                Assert.That(mine.Transform, Is.EqualTo(theirs.Transform), "tick " + tick + ": her pose");
                Assert.That(mine.Levels, Is.EqualTo(theirs.Levels), "tick " + tick + ": her water");
                Assert.That(schedule.EventsAt(tick).Count, Is.EqualTo(host.EventsAt(tick).Count));
                tick += Math.Max((host.EndTick() - host.HitTick()) / 97, 1);
            }

            // And plays it: the client's prediction runs on the timeline it was sent.
            RemoteMatch played = player.Play(new InputSource());
            for (int beat = 0; beat < Ticks.Rate; beat++)
            {
                played.Step();
                fixture.Beat();
            }

            Assert.That(played.Client.Sim.Schedule, Is.SameAs(schedule), "the prediction reads it");
            Assert.That((int)played.Client.View()["tick"], Is.GreaterThanOrEqualTo(Ticks.Rate), "and the match plays on");
        }

        [Test]
        public void TimelineStreamsAheadOfTheTick()
        {
            // Nothing sent past what is due: each page only as the match comes within the lead.
            ServerRules rules = RoomFixtures.RulesWith(changed => changed.TimelineBytesPerBeat = 1);
            RoomFixtures fixture = new RoomFixtures(rules);
            RoomClient player = fixture.RoomOf(1)[0];
            MatchConfig? config = Begun(fixture, player);
            Assert.That(config, Is.Not.Null, "the match began on its first page");
            Room room = fixture.Room(player);
            SinkSchedule host = room.Host!.Runner.Sim.Schedule;
            int lead = Ticks.FromSeconds(rules.TimelineLead);
            SinkTimeline timeline = config!.Sinking()!.Timeline!;
            Assert.That(room.Stream!.Size(), Is.GreaterThan(2), "a timeline of more than one page");
            Assert.That(room.Stream.IsDone(), Is.False, "the later pages held back");

            // Its first minutes before the countdown ends, and a page ahead of every tick played.
            while (room.Host.Tick() <= config.CountdownTicks + Ticks.Rate)
            {
                int held = host.PhysicsTick(timeline.Times[timeline.Count() - 1]);
                Assert.That(
                    timeline.IsWhole() || held >= room.Host.Tick() + lead,
                    Is.True,
                    "tick " + room.Host.Tick() + ": the states up to " + held + " held");
                fixture.Beat();
            }

            double seconds = Ticks.ToSeconds(config.CountdownTicks + lead - host.HitTick());
            Assert.That(
                timeline.IsWhole() || timeline.Times[timeline.Count() - 1] >= seconds,
                Is.True,
                SimText.Fixed(seconds, 0) + " s of her sinking held before the countdown ends");

            // On to her end, the stream alone: every page out the lead before the tick needing it.
            TimelineStream stream = new TimelineStream(host, rules);
            Dictionary<int, int> sent = new Dictionary<int, int>();
            int tick = 0;
            while (!stream.IsDone())
            {
                foreach (int section in stream.Due(tick))
                {
                    sent[section] = tick;
                }

                tick += Stride;
            }

            for (int section = 0; section < stream.Size(); section++)
            {
                Assert.That(sent[section], Is.LessThanOrEqualTo(Math.Max(stream.NeededBy(section) - lead, 0) + Stride));
            }
        }

        [Test]
        public void MismatchedTimelineIsRefused()
        {
            foreach (long spoilt in new long[] { 0, 1 })
            {
                RoomFixtures spoiling = new RoomFixtures(null, null, SpoilingAt(spoilt));
                RoomClient refused = spoiling.RoomOf(1)[0];
                MatchConfig? never = Begun(spoiling, refused);
                Assert.That(never, Is.Null, "section " + spoilt + " spoilt: the match never begins");
                Assert.That(refused.State, Is.EqualTo(RoomClient.ClientState.Closed), "the client hangs up");
                Assert.That(refused.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Timeline), "refusing the timeline");
            }

            RoomFixtures fixture = new RoomFixtures(null, null, SpoilingAt(-1));
            RoomClient player = fixture.RoomOf(1)[0];
            Assert.That(Begun(fixture, player), Is.Not.Null, "untouched, the same timeline is played");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Server;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/online/test_server_loop.gd, and more. How `make serve`
    /// is wired (SH12, R9): its room codes come from the system's CSPRNG with or without
    /// --seed — never from a seeded source — its match seeds too unless --seed asks for runs
    /// that repeat; every line of its log is flushed as it is written, a container's stdout
    /// being a pipe; what it is told is refused when it is not a server's; and it serves a
    /// match over real sockets to its end and quits once --matches have finished.
    /// </summary>
    [TestFixture]
    public class ServerLoopTests
    {
        /// <summary>A log that counts its flushes, and the lines written before each.</summary>
        private sealed class FlushedLog : StringWriter
        {
            public readonly List<string> Flushed = new List<string>();

            public override void Flush()
            {
                base.Flush();
                Flushed.Add(ToString());
            }
        }

        [Test]
        public void RoomCodesNeverComeFromASeededSource()
        {
            foreach (long seed in new long[] { -1, 0, 1701 })
            {
                Assert.That(ServerLoop.DrawsFor(seed)[1], Is.InstanceOf<SecureDraws>(), "codes from the CSPRNG with seed " + seed);
            }
        }

        [Test]
        public void SeedsRepeatOnlyWhenAsked()
        {
            Draws[] unseeded = ServerLoop.DrawsFor(-1);
            Assert.That(unseeded[0], Is.InstanceOf<SecureDraws>(), "no --seed: seeds from the CSPRNG too");
            Draws[] seeded = ServerLoop.DrawsFor(1701);
            Draws[] again = ServerLoop.DrawsFor(1701);
            Assert.That(seeded[0], Is.InstanceOf<SeededDraws>());
            Assert.That(seeded[0], Is.Not.SameAs(seeded[1]), "a seeded source never draws the codes");
            Assert.That(seeded[0].U32(), Is.EqualTo(again[0].U32()), "a --seed run's seeds repeat");
        }

        [Test]
        public void WhatIsNoServersIsRefused()
        {
            ServerArgs parsed = ServerArgs.Parse(new[] { "--port=99999", "--matches=-1", "--seed=minus", "--ship=steamer" });
            Assert.That(parsed.Problems, Has.Count.EqualTo(4));
            StringWriter errors = new StringWriter();
            Assert.That(ServerLoop.Start(parsed, new StringWriter(), errors), Is.Null);
            Assert.That(errors.ToString(), Does.Contain("unknown argument: --ship=steamer"));
            ServerArgs good = ServerArgs.Parse(new[] { "--data=" + TestData.Root, "--port=47000", "--bind=0.0.0.0", "--matches=2", "--seed=7" });
            Assert.That(good.Problems, Is.Empty);
            Assert.That(good.Port, Is.EqualTo(47000));
            Assert.That(good.BindAddress, Is.EqualTo("0.0.0.0"));
            Assert.That(good.Matches, Is.EqualTo(2));
            Assert.That(good.Choices.SeedNumber(), Is.EqualTo(7));
        }

        [Test]
        public void ThePortTakenIsRefused()
        {
            ServerLoop? first = ServerLoop.Start(ServerArgs.Parse(new[] { "--data=" + TestData.Root }), new StringWriter(), new StringWriter(), Ephemeral);
            Assert.That(first, Is.Not.Null);
            try
            {
                ServerArgs same = ServerArgs.Parse(new[] { "--data=" + TestData.Root, "--port=" + first!.Port });
                StringWriter errors = new StringWriter();
                Assert.That(ServerLoop.Start(same, new StringWriter(), errors), Is.Null);
                Assert.That(errors.ToString(), Does.StartWith("server: cannot listen on 127.0.0.1:" + first.Port));
            }
            finally
            {
                first!.Stop();
            }
        }

        [Test]
        public void TheLogIsFlushedLineByLine()
        {
            FlushedLog log = new FlushedLog();
            ServerLoop? loop = ServerLoop.Start(ServerArgs.Parse(new[] { "--data=" + TestData.Root, "--seed=3" }), log, new StringWriter(), Ephemeral);
            Assert.That(loop, Is.Not.Null);
            loop!.Stop();
            Assert.That(log.Flushed, Has.Count.EqualTo(2), "each line flushed as it was written");
            Assert.That(log.Flushed[0], Does.Contain("warning: --seed makes every match's seed predictable"));
            Assert.That(log.Flushed[1], Does.Contain("listening on ws://127.0.0.1:" + loop.Port + " · protocol " + WireCodec.ProtocolVersion + " · data "));
        }

        /// <summary>
        /// A server told to serve one match, a player and a watcher over real sockets: a room
        /// made, the match begun for both, played by the bots to its end on the flat deck sunk
        /// at once, and the server quits, every connection closed.
        /// </summary>
        [Test]
        public void ItServesAMatchToItsEndAndQuits()
        {
            SinkScenario sunk = TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 1.0, 10.0, 0.0, 0.0 } });
            MatchRules flat = RoomFixtures.FlatRules(sunk);
            NetRules net = RoomFixtures.Net();
            ServerRules rules = RoomFixtures.RulesWith(r =>
            {
                r.Port = 0;
                r.FinishedLinger = 0.5;
            });
            StringWriter log = new StringWriter();
            ServerLoop? loop = ServerLoop.Start(rules, net, flat, ServerArgs.Parse(new[] { "--matches=1" }), log, new StringWriter(), () => "--:--:--");
            Assert.That(loop, Is.Not.Null);
            WebSocketTransport hostEnd = new WebSocketTransport();
            WebSocketTransport watcherEnd = new WebSocketTransport();
            hostEnd.Dial("ws://127.0.0.1:" + loop!.Port);
            watcherEnd.Dial("ws://127.0.0.1:" + loop.Port);
            RoomClient host = new RoomClient(hostEnd, flat, net, "Host");
            RoomClient watcher = new RoomClient(watcherEnd, flat, net, "Watcher");
            List<int> began = new List<int>();
            host.Began += (_, seat) => began.Add(seat);
            watcher.Began += (_, seat) => began.Add(seat);
            List<int> hostClosed = new List<int>();
            host.Closed += reason => hostClosed.Add(reason);
            try
            {
                Beats(loop, () => host.State == RoomClient.ClientState.Lobby && watcher.State == RoomClient.ClientState.Lobby, "both welcomed", hostEnd, watcherEnd, host, watcher);
                host.CreateRoom();
                Beats(loop, () => host.State == RoomClient.ClientState.Room, "the room made", hostEnd, watcherEnd, host, watcher);
                watcher.JoinRoom(host.Roster!.Code);
                watcher.Watch(true);
                Beats(loop, () => loop.Rooms.RoomOf(host.Roster!.Code)!.Members.Count == 2, "the watcher in", hostEnd, watcherEnd, host, watcher);
                host.StartMatch();
                Beats(loop, () => began.Count == 2, "the match begun for both", hostEnd, watcherEnd, host, watcher);
                Assert.That(began, Does.Contain(0), "the host plays the first seat");
                Assert.That(began, Does.Contain(-1), "the watcher no seat");
                Beats(loop, () => loop.Served, "the match finished and the server served", hostEnd, watcherEnd, host, watcher, 120.0);
                Assert.That(log.ToString(), Does.Contain("served 1 match(es): quitting"));
                Assert.That(log.ToString(), Does.Contain("tick ms mean"), "its transcript logged with its tick time");
                Beats(null, () => host.State == RoomClient.ClientState.Closed && watcher.State == RoomClient.ClientState.Closed, "both told the server went", hostEnd, watcherEnd, host, watcher);
            }
            finally
            {
                loop.Stop();
                hostEnd.Shut();
                watcherEnd.Shut();
            }
        }

        private static ServerRules Ephemeral(ServerRules rules)
        {
            ServerRules copy = rules.Copy();
            copy.Port = 0;
            return copy;
        }

        /// <summary>
        /// Beats of a thirtieth of a second, as fast as they run, every client polled before and
        /// after each, until a test holds; failing past so many seconds of the machine's.
        /// </summary>
        private static void Beats(ServerLoop? loop, Func<bool> test, string what, WebSocketTransport hostEnd, WebSocketTransport watcherEnd, RoomClient host, RoomClient watcher, double patience = 10.0)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!test())
            {
                if (watch.Elapsed.TotalSeconds > patience)
                {
                    Assert.Fail("never: " + what);
                }

                hostEnd.Poll();
                watcherEnd.Poll();
                host.Poll();
                watcher.Poll();
                loop?.Frame(Ticks.SecondsPerTick);
                Thread.Sleep(1);
                hostEnd.Poll();
                watcherEnd.Poll();
                host.Poll();
                watcher.Poll();
            }
        }
    }
}

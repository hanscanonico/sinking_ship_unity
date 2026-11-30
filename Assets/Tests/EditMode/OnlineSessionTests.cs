using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Net;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A person playing on a server (OnlineSession, the Godot game's OnlinePlay without its
    /// scenes), against a RoomServer in this process over loopbacks that do not lie: a room
    /// made and joined, a refusal outside a room ending the session with its sentence, the
    /// host's start handing each player their match once, leaving said by nobody, and a lost
    /// connection offering the room back while another player holds it.
    /// </summary>
    public sealed class OnlineSessionTests
    {
        private const string Server = "ws://127.0.0.1:47923";

        private readonly NetClock _clock = new NetClock();
        private readonly List<OnlineSession> _sessions = new List<OnlineSession>();
        private readonly Dictionary<OnlineSession, LoopbackTransport> _ends = new Dictionary<OnlineSession, LoopbackTransport>();
        private MatchRules _matchRules = null!;
        private NetRules _net = null!;
        private ServerRules _serverRules = null!;
        private LoopbackTransport _serverEnd = null!;
        private RoomServer _rooms = null!;
        private long _ms;
        private int _nextPeer = 2;

        [SetUp]
        public void Serve()
        {
            string root = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data");
            _matchRules = MatchRules.Load(root);
            _net = NetRules.LoadDefault(root);
            _serverRules = ServerRules.LoadDefault(root);
            _serverEnd = new LoopbackTransport(1, _clock, new NetConditions(), SeedStreams.Derive(1701, 0));
            _rooms = new RoomServer(
                _serverEnd, _serverRules, _net, _matchRules, new SeededDraws(new SimRng { Seed = 1701 }), new SeededDraws(new SimRng { Seed = 1702 }));
        }

        private OnlineSession Session(OnlineLink link)
        {
            Assert.That(link.Problems, Is.Empty);
            LoopbackTransport end = new LoopbackTransport(_nextPeer, _clock, new NetConditions(), SeedStreams.Derive(1701, _nextPeer));
            _nextPeer += 1;
            LoopbackTransport.Link(_serverEnd, end);
            RoomClient room = new RoomClient(end, _matchRules, _net, link.PlayerName);
            OnlineSession session = new OnlineSession(link, _matchRules, _net, _serverRules, () => _ms, room);
            _sessions.Add(session);
            _ends[session] = end;
            return session;
        }

        private OnlineSession Creator(string name)
        {
            return Session(OnlineLink.FromMenu(Server, true, "", name, _serverRules));
        }

        private OnlineSession Joiner(string name, string code)
        {
            return Session(OnlineLink.FromMenu(Server, false, code, name, _serverRules));
        }

        private void Beat(int count = 1)
        {
            for (int beat = 0; beat < count; beat++)
            {
                _clock.Advance(Ticks.SecondsPerTick);
                _ms += 33;
                foreach (OnlineSession session in _sessions)
                {
                    session.Poll();
                }

                _rooms.Step();
                foreach (OnlineSession session in _sessions)
                {
                    session.Poll();
                }
            }
        }

        [Test]
        public void ACreatorIsInARoomAnotherJoinsByItsCode()
        {
            OnlineSession host = Creator("Ada");
            int changes = 0;
            host.Changed += () => changes += 1;
            Beat(3);
            Assert.That(host.Roster, Is.Not.Null, "the room made");
            Assert.That(host.Code, Has.Length.EqualTo(RoomCodec.CodeLength));
            Assert.That(host.Roster!.YouHost(), Is.True);
            Assert.That(changes, Is.GreaterThan(0), "the menu told");
            OnlineSession guest = Joiner("Bea", host.Code.ToLowerInvariant());
            Beat(3);
            Assert.That(guest.Roster, Is.Not.Null);
            Assert.That(guest.Code, Is.EqualTo(host.Code));
            Assert.That(host.Roster!.Players, Has.Count.EqualTo(2), "the host sees the guest aboard");
            Assert.That(guest.Roster!.YouHost(), Is.False);
            Assert.That(guest.Ended || host.Ended, Is.False);
        }

        [Test]
        public void ARefusalOutsideARoomEndsTheSessionWithItsSentence()
        {
            OnlineSession lost = Joiner("Bea", "ZZZZ");
            Beat(3);
            Assert.That(lost.Ended, Is.True);
            Assert.That(lost.EndNote, Is.EqualTo(OnlineSession.Refusal((int)RoomCodec.Refusal.NoRoom)));
            Assert.That(lost.Rejoin, Is.Empty);
            Assert.That(lost.WasInRoom, Is.False);
        }

        [Test]
        public void TheHostsStartHandsEachPlayerTheirMatchOnce()
        {
            OnlineSession host = Creator("Ada");
            Beat(3);
            OnlineSession guest = Joiner("Bea", host.Code);
            Beat(3);
            host.StartMatch();
            for (int beat = 0; beat < 300 && !(host.MatchWaiting && guest.MatchWaiting); beat++)
            {
                Beat();
            }

            OnlineSession.Begun? hosts = host.TakeBegun();
            OnlineSession.Begun? guests = guest.TakeBegun();
            Assert.That(hosts, Is.Not.Null, "the host's match begun");
            Assert.That(guests, Is.Not.Null, "and the guest's");
            Assert.That(host.TakeBegun(), Is.Null, "handed over once");
            Assert.That(hosts!.Seat, Is.EqualTo(0));
            Assert.That(guests!.Seat, Is.EqualTo(1));
            Assert.That(hosts.Local, Is.Not.Null, "a seat played from the keys");
            Assert.That(hosts.Names[0], Is.EqualTo("You"));
            Assert.That(hosts.Names[1], Is.EqualTo("Bea"), "the room's players by name");
            Assert.That(guests.Names[0], Is.EqualTo("Ada"));
            Assert.That(hosts.Names[2], Is.EqualTo("Bot 2"), "the seats nobody holds as their bots");
            Assert.That(hosts.Config.MatchSeed, Is.EqualTo(guests.Config.MatchSeed), "one match");
        }

        [Test]
        public void LeavingEndsTheSessionSayingNothing()
        {
            OnlineSession host = Creator("Ada");
            Beat(3);
            host.Leave();
            Assert.That(host.Ended, Is.True);
            Assert.That(host.EndNote, Is.Empty);
            Assert.That(host.WasInRoom, Is.True);
            Beat(3);
            Assert.That(_rooms.RoomCount(), Is.Zero, "the server let its room go");
        }

        [Test]
        public void ALostConnectionOffersTheRoomBackWhileAnotherHoldsIt()
        {
            OnlineSession host = Creator("Ada");
            Beat(3);
            OnlineSession guest = Joiner("Bea", host.Code);
            Beat(3);
            LoopbackTransport.Unlink(_serverEnd, _ends[guest]);
            Beat(2);
            Assert.That(guest.Ended, Is.True);
            Assert.That(guest.EndNote, Is.EqualTo(OnlineSession.Lost));
            Assert.That(guest.Rejoin, Is.EqualTo(host.Code), "the host still holds the room");
        }
    }
}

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
    /// The online tools of the Godot game's: the local seat's corrections drawn away
    /// (CorrectionSmoother), and a bot on a server with nobody at the keys (OnlineAutoplay),
    /// against a RoomServer in this process over loopbacks that do not lie.
    /// </summary>
    public sealed class OnlineToolsTests
    {
        private const string Server = "ws://127.0.0.1:47923";

        private readonly NetClock _clock = new NetClock();
        private readonly List<OnlineAutoplay> _players = new List<OnlineAutoplay>();
        private readonly List<string> _said = new List<string>();
        private readonly List<string> _complaints = new List<string>();
        private string _root = "";
        private MatchRules _matchRules = null!;
        private NetRules _net = null!;
        private ServerRules _serverRules = null!;
        private LoopbackTransport _serverEnd = null!;
        private RoomServer _rooms = null!;
        private int _nextPeer = 2;

        [SetUp]
        public void Serve()
        {
            _root = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data");
            _matchRules = MatchRules.Load(_root);
            _net = NetRules.LoadDefault(_root);
            _serverRules = ServerRules.LoadDefault(_root);
            _serverEnd = new LoopbackTransport(1, _clock, new NetConditions(), SeedStreams.Derive(1701, 0));
            _rooms = new RoomServer(
                _serverEnd, _serverRules, _net, _matchRules, new SeededDraws(new SimRng { Seed = 1701 }), new SeededDraws(new SimRng { Seed = 1702 }));
        }

        private OnlineAutoplay Player(string[] args)
        {
            List<string> line = new List<string> { "game.exe", "--connect=" + Server, "--autoplay" };
            line.AddRange(args);
            MatchArguments parsed = MatchArguments.Parse(line);
            LoopbackTransport end = new LoopbackTransport(_nextPeer, _clock, new NetConditions(), SeedStreams.Derive(1701, _nextPeer));
            _nextPeer += 1;
            LoopbackTransport.Link(_serverEnd, end);
            OnlineLink link = OnlineAutoplay.LinkOf(parsed, _serverRules);
            RoomClient room = new RoomClient(end, _matchRules, _net, link.PlayerName);
            OnlineAutoplay player = new OnlineAutoplay(link, parsed.StartAt, _matchRules, _net, _root, _said.Add, _complaints.Add, room);
            _players.Add(player);
            return player;
        }

        private void Beat(int count = 1)
        {
            for (int beat = 0; beat < count; beat++)
            {
                _clock.Advance(Ticks.SecondsPerTick);
                foreach (OnlineAutoplay player in _players)
                {
                    player.Poll();
                }

                _rooms.Step();
                foreach (OnlineAutoplay player in _players)
                {
                    player.Beat();
                }
            }
        }

        private string Code()
        {
            foreach (string line in _said)
            {
                int at = line.IndexOf("in room ", System.StringComparison.Ordinal);
                if (at >= 0)
                {
                    return line.Substring(at + 8, RoomCodec.CodeLength);
                }
            }

            return "";
        }

        [Test]
        public void ACorrectionIsDrawnAwayWithinItsTime()
        {
            CorrectionSmoother smoother = new CorrectionSmoother(0.1);
            smoother.Absorb(new Vec3(0.3, 0.0, 0.4));
            Assert.That(smoother.Offset, Is.EqualTo(new Vec3(-0.3, 0.0, -0.4)), "drawn where it was");
            smoother.Advance(0.05);
            Assert.That(smoother.Offset.Length(), Is.EqualTo(0.25).Within(1e-9), "half the way in half the time");
            smoother.Advance(0.06);
            Assert.That(smoother.Offset, Is.EqualTo(Vec3.Zero), "on the prediction once its time is up, never past it");
            CorrectionSmoother none = new CorrectionSmoother(0.0);
            none.Absorb(new Vec3(1.0, 0.0, 0.0));
            Assert.That(none.Offset, Is.EqualTo(Vec3.Zero), "no correction time: nothing drawn away");
        }

        [Test]
        public void ASecondCorrectionClosesTheWholeOffsetInTime()
        {
            CorrectionSmoother smoother = new CorrectionSmoother(0.1);
            smoother.Absorb(new Vec3(1.0, 0.0, 0.0));
            smoother.Advance(0.05);
            smoother.Absorb(new Vec3(1.0, 0.0, 0.0));
            Assert.That(smoother.Offset.X, Is.EqualTo(-1.5).Within(1e-9));
            smoother.Advance(0.1);
            Assert.That(smoother.Offset, Is.EqualTo(Vec3.Zero));
        }

        [Test]
        public void TheArgumentsNameAnAutoplay()
        {
            MatchArguments parsed = MatchArguments.Parse(new[] { "game.exe", "--autoplay", "--start-at=3" });
            Assert.That(parsed.Autoplay, Is.True);
            Assert.That(parsed.StartAt, Is.EqualTo(3));
            Assert.That(MatchArguments.Parse(new[] { "game.exe" }).StartAt, Is.EqualTo(1));
        }

        [Test]
        public void ACreatorStartsOnceItsPlayersAreInAndItsBotPlays()
        {
            OnlineAutoplay host = Player(new[] { "--create", "--name=Ada", "--start-at=2" });
            Beat(10);
            Assert.That(_said, Has.Some.Contains("Ada in room "), string.Join("\n", _said) + string.Join("\n", _complaints));
            Assert.That(_said, Has.None.Contains("match begins"), "one player in, of the two it waits for");
            OnlineAutoplay joiner = Player(new[] { "--room=" + Code(), "--name=Bea" });
            Beat(90);
            Assert.That(_complaints, Is.Empty);
            Assert.That(_said, Has.Some.Contains("Ada match begins"));
            Assert.That(_said, Has.Some.Contains("Bea match begins"));
            Assert.That(host.Done || joiner.Done, Is.False, "both play on");
        }

        [Test]
        public void AnAutoplayWithNoRoomToGoToQuits()
        {
            OnlineAutoplay player = Player(new[] { "--name=Ada" });
            Assert.That(player.Done, Is.True);
            Assert.That(player.Status, Is.EqualTo(1));
            Assert.That(_complaints, Has.Some.Contains("online: Name a room to join"));
        }

        [Test]
        public void ARefusedCodeQuitsSayingWhy()
        {
            OnlineAutoplay player = Player(new[] { "--room=ABCD", "--name=Ada" });
            Beat(10);
            Assert.That(player.Done, Is.True);
            Assert.That(player.Status, Is.EqualTo(1));
            Assert.That(_complaints, Has.Some.Contains("refused: NoRoom"));
        }
    }
}

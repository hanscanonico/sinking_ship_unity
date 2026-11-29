using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_handshake.gd. The handshake (SH12): a client's
    /// first packet is a HELLO, opened with its protocol version and its match's hash
    /// (WireCodec.MatchHash). Another version or another hash is refused — the refusal names
    /// which — and the connection closed once the client has had refusal_linger to read why.
    /// The hash covers the match's data, its NetRules and WireCodec.SimBuild: two builds that
    /// would play a match differently are told apart only as far as those say so — a code
    /// change that plays differently and leaves SimBuild as it was goes unseen.
    /// </summary>
    public class HandshakeTests
    {
        [Test]
        public void VersionMismatchIsRefused()
        {
            RoomFixtures fixture = new RoomFixtures();
            LoopbackTransport end = fixture.RawEnd();
            byte[] hello = fixture.Codec.EncodeHello("Old");
            hello[0] = WireCodec.ProtocolVersion - 1;
            end.Send(RoomFixtures.ServerPeer, hello);
            fixture.Beat();
            Assert.That(fixture.Refusal(end), Is.EqualTo((long)RoomCodec.Refusal.Version), "refused, and told why");
            Assert.That(fixture.Logged("said hello"), Is.False, "never welcomed");
            fixture.Beat(ServerRules.Beats(fixture.Rules.RefusalLinger));
            Assert.That(end.Closed(), Is.EqualTo(new List<int> { RoomFixtures.ServerPeer }), "then let go");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(0));
        }

        [Test]
        public void DataHashMismatchIsRefused()
        {
            RoomFixtures fixture = new RoomFixtures();
            MatchRules changed = fixture.MatchRules.Copy();
            changed.Countdown += 1.0;
            RoomClient client = fixture.ConnectClient("Changed", changed);
            List<int> reasons = new List<int>();
            client.Closed += reason => reasons.Add(reason);
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Data }), "refused for its data");
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed));
            Assert.That(fixture.Logged("turned away: DATA"), Is.True);
            Assert.That(fixture.Logged("said hello"), Is.False, "never welcomed");
            fixture.Beat(ServerRules.Beats(fixture.Rules.RefusalLinger));
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(0), "and let go");
        }

        /// <summary>Two ends whose NetRules differ would not play a match alike: other data.</summary>
        [Test]
        public void NetRulesMismatchIsRefused()
        {
            RoomFixtures fixture = new RoomFixtures();
            NetRules changed = RoomFixtures.Net().Copy();
            changed.InputRedundancy += 1;
            RoomClient client = fixture.ConnectClient("Changed", null, changed);
            fixture.Beat();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed));
            Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Data), "refused for its net rules");
            Assert.That(fixture.Logged("turned away: DATA"), Is.True);
            Assert.That(fixture.Logged("said hello"), Is.False, "never welcomed");
        }

        /// <summary>
        /// The pace is the server's, told in BEGIN, so either clock may be the one played: a
        /// client whose fast_clock differs would build another match from a fast BEGIN, and is
        /// refused as other data at its HELLO rather than left to play out of step.
        /// </summary>
        [Test]
        public void FastClockMismatchIsRefused()
        {
            RoomFixtures fixture = new RoomFixtures();
            MatchRules changed = fixture.MatchRules.Copy();
            changed.FastClock += 1.0;
            RoomClient client = fixture.ConnectClient("Changed", changed);
            fixture.Beat();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed));
            Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Data), "refused for its fast clock");
            Assert.That(fixture.Logged("said hello"), Is.False, "never welcomed");
        }

        /// <summary>
        /// Bonuses are the server's to say, told in BEGIN beside the pace (#314), so a match with
        /// them may be the one played: a client whose bonus rules or bonus kinds differ would
        /// build another match from a BEGIN with bonuses, and is refused as other data at its
        /// HELLO — whether that server has them on or off, which no HELLO can know.
        /// </summary>
        [Test]
        public void BonusRulesMismatchIsRefused()
        {
            (string, Action<BonusRules>)[] changes =
            {
                ("its bonus rules", rules => rules.Interval += 1.0),
                ("a bonus kind", rules => rules.Kinds[0].Radius += 0.1),
            };
            foreach (bool bonuses in new[] { true, false })
            {
                foreach ((string what, Action<BonusRules> change) in changes)
                {
                    RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.Bonuses = bonuses));
                    MatchRules changed = fixture.MatchRules.Copy();
                    changed.BonusRules = TestData.BonusRulesCopy(changed.BonusRules!);
                    change(changed.BonusRules);
                    RoomClient client = fixture.ConnectClient("Changed", changed);
                    fixture.Beat();
                    string said = what + ", on a server with bonuses " + (bonuses ? "on" : "off");
                    Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed), said);
                    Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Data), said + ": refused");
                    Assert.That(fixture.Logged("said hello"), Is.False, said + ": never welcomed");
                }
            }
        }

        /// <summary>
        /// A packet of the server's own, read by a client of another version, is the server's
        /// refusal too: either end can tell.
        /// </summary>
        [Test]
        public void AClientReadsAnotherVersionAsARefusal()
        {
            LoopbackTransport serverEnd = new LoopbackTransport(
                RoomFixtures.ServerPeer, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 0));
            LoopbackTransport clientEnd = new LoopbackTransport(2, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(serverEnd, clientEnd);
            MatchRules rules = TestData.MatchRules();
            RoomClient client = new RoomClient(clientEnd, rules, RoomFixtures.Net(), "New");
            client.Poll();
            RoomCodec codec = new RoomCodec(RoomServer.DataHash(rules, RoomFixtures.Net()));
            byte[] welcome = codec.EncodeBare(WireCodec.Kind.Welcome);
            welcome[0] = WireCodec.ProtocolVersion + 1;
            serverEnd.Send(2, welcome);
            client.Poll();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed));
            Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Version));
        }

        [Test]
        public void AMatchingHelloIsWelcomed()
        {
            RoomFixtures fixture = new RoomFixtures();
            RoomClient client = fixture.ConnectClient("  Ada  ");
            bool welcomed = false;
            client.Welcomed += () => welcomed = true;
            fixture.Beat();
            Assert.That(welcomed, Is.True);
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Lobby));
            Assert.That(fixture.Logged("Ada (peer"), Is.True, "known by the name, trimmed");
        }
    }
}

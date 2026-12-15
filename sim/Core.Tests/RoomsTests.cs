using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_rooms.gd. Rooms (SH12): four-letter codes,
    /// unique, read in any case and drawn apart from the match seeds every player is shown;
    /// the host starts the match and bots take the seats nobody holds (D10); a player who goes
    /// mid-match leaves their seat to a bot and the match plays on; a full room refuses a
    /// join; a match sinks at the pace the server says, and has bonuses as it says, its
    /// players' too; and a finished match is let go, its room waiting for its host again. Over
    /// loopbacks, as RoomClients a menu would drive.
    /// </summary>
    [Category("Matches")]
    public class RoomsTests
    {
        /// <summary>Long enough for every bot to have walked or shoved, the countdown behind them.</summary>
        private const int ActingBeats = 8 * Ticks.Rate;

        /// <summary>Draws that cannot draw.</summary>
        private sealed class Failing : Draws
        {
            public override int Below(int count)
            {
                return -1;
            }

            public override long U32()
            {
                return -1;
            }
        }

        /// <summary>Draws whose first seed cannot be drawn, and every one after it can.</summary>
        private sealed class FailingOnce : Draws
        {
            private bool _failed;

            public override long U32()
            {
                if (_failed)
                {
                    return 1701;
                }

                _failed = true;
                return -1;
            }
        }

        /// <summary>A walk to starboard on every tick.</summary>
        internal sealed class Walking : InputSource
        {
            public override InputFrame? NextFrame(int tick)
            {
                return new InputFrame(0, tick, new Vec2i(0, InputFrame.AxisMax));
            }
        }

        private static List<Dictionary<string, object>> Seats(Dictionary<string, object> snapshot)
        {
            return (List<Dictionary<string, object>>)snapshot["seats"];
        }

        /// <summary>Whether a seat of a room's match pressed or moved on the tick just stepped.</summary>
        private static bool Acted(Room room, int seat)
        {
            List<int> last = (List<int>)Seats(room.Host!.Runner.Snapshot)[seat]["last_input"];
            return last[0] != 0 || last[1] != 0 || last[3] != 0;
        }

        /// <summary>The seats of a room's match that act at least once over so many beats.</summary>
        private static HashSet<int> Acting(RoomFixtures fixture, Room room, int beats)
        {
            HashSet<int> acting = new HashSet<int>();
            for (int beat = 0; beat < beats; beat++)
            {
                fixture.Beat();
                for (int seat = 0; seat < room.Host!.Runner.Sim.Config.Seats; seat++)
                {
                    if (Acted(room, seat))
                    {
                        acting.Add(seat);
                    }
                }
            }

            return acting;
        }

        private static List<MatchConfig> Begun(RoomClient player)
        {
            List<MatchConfig> begun = new List<MatchConfig>();
            player.Began += (config, seat) => begun.Add(config);
            return begun;
        }

        [Test]
        public void RoomCodesAreUniqueAndCaseInsensitive()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<string> codes = new List<string>();
            for (int index = 0; index < 10; index++)
            {
                RoomClient creator = fixture.ConnectClient("Creator " + index);
                fixture.Beat();
                creator.CreateRoom();
                fixture.Beat();
                string code = creator.Roster!.Code;
                Assert.That(RoomCodec.NormalizeCode(code), Is.EqualTo(code), code + " is four code letters");
                Assert.That(codes.Contains(code), Is.False, code + " is no other room's");
                codes.Add(code);
            }

            // Drawn again from the same point, the letters meet the first code, taken.
            fixture.Letters.Seed = RoomFixtures.LettersSeed;
            RoomClient again = fixture.ConnectClient("Again");
            fixture.Beat();
            again.CreateRoom();
            fixture.Beat();
            Assert.That(codes.Contains(again.Roster!.Code), Is.False, "a code drawn twice is drawn again");
            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(11));
            string first = codes[0];
            string capitalized = first.Substring(0, 1) + first.Substring(1).ToLowerInvariant();
            foreach (string typed in new[] { first.ToLowerInvariant(), " " + capitalized + " " })
            {
                RoomClient joiner = fixture.ConnectClient("Joiner");
                fixture.Beat();
                joiner.JoinRoom(typed);
                fixture.Beat();
                Assert.That(joiner.State, Is.EqualTo(RoomClient.ClientState.Room), typed + " finds the room");
                Assert.That(joiner.Roster!.Code, Is.EqualTo(first));
            }

            Assert.That(fixture.Server.RoomOf(first)!.Members.Count, Is.EqualTo(3));
        }

        /// <summary>
        /// A player is shown every match's seed (BEGIN): were codes drawn from the same
        /// generator, a few seeds seen would tell every code to come. Codes follow the letters
        /// the server is handed and nothing else; seeds, the seeds.
        /// </summary>
        [Test]
        public void RoomCodesFollowTheirOwnDrawsAlone()
        {
            (List<string> Codes, List<string> Seeds) told = CodesAndSeeds(RoomFixtures.Seed, RoomFixtures.LettersSeed);
            (List<string> Codes, List<string> Seeds) otherLetters = CodesAndSeeds(RoomFixtures.Seed, RoomFixtures.LettersSeed + 1);
            (List<string> Codes, List<string> Seeds) otherSeeds = CodesAndSeeds(RoomFixtures.Seed + 1, RoomFixtures.LettersSeed);
            Assert.That(otherLetters.Seeds, Is.EqualTo(told.Seeds), "the same seed stream, the same match seeds");
            Assert.That(otherLetters.Codes, Is.Not.EqualTo(told.Codes), "and other letters, other codes");
            Assert.That(otherSeeds.Codes, Is.EqualTo(told.Codes), "the same letters, the same codes");
            Assert.That(otherSeeds.Seeds, Is.Not.EqualTo(told.Seeds), "whatever the match seeds");
            foreach (string code in told.Codes)
            {
                Assert.That(RoomCodec.NormalizeCode(code), Is.EqualTo(code), code + " is four code letters");
            }
        }

        /// <summary>
        /// The codes of three rooms made and started one after another, and their matches'
        /// seeds, on a server drawing seeds from one seed and letters from another.
        /// </summary>
        private static (List<string> Codes, List<string> Seeds) CodesAndSeeds(long seedsSeed, long lettersSeed)
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.StartsPerSecond = 3), RoomFixtures.FlatRules());
            fixture.Seeds.Seed = seedsSeed;
            fixture.Letters.Seed = lettersSeed;
            List<string> codes = new List<string>();
            List<string> seeds = new List<string>();
            for (int index = 0; index < 3; index++)
            {
                RoomClient creator = fixture.RoomOf(1)[0];
                creator.StartMatch();
                fixture.Beat();
                codes.Add(creator.Roster!.Code);
                seeds.Add(fixture.Room(creator).Host!.Runner.Sim.Config.MatchSeed.ToString(CultureInfo.InvariantCulture));
            }

            return (codes, seeds);
        }

        /// <summary>
        /// Draws that always come up the same: the second room's code is never free, and the
        /// server gives it up rather than drawing forever.
        /// </summary>
        [Test]
        public void ACodeNeverFreeIsGivenUp()
        {
            RoomFixtures fixture = new RoomFixtures(null, null, null, new Draws());
            RoomClient first = fixture.ConnectClient("First");
            RoomClient second = fixture.ConnectClient("Second");
            List<int> busy = RoomFixtures.Refusals(second);
            fixture.Beat();
            first.CreateRoom();
            fixture.Beat();
            second.CreateRoom();
            fixture.Beat();
            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(1));
            Assert.That(busy, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }), "told to try later");
            Assert.That(second.State, Is.EqualTo(RoomClient.ClientState.Lobby));
            Assert.That(fixture.Logged("no free room code"), Is.True);
        }

        /// <summary>Draws that cannot draw — secure draws without their bytes — make no room at all.</summary>
        [Test]
        public void NoRoomWithoutACodeDrawn()
        {
            RoomFixtures fixture = new RoomFixtures(null, null, null, new Failing());
            RoomClient creator = fixture.ConnectClient("Creator");
            List<int> busy = RoomFixtures.Refusals(creator);
            fixture.Beat();
            creator.CreateRoom();
            fixture.Beat();
            Assert.That(fixture.Server.RoomCount(), Is.EqualTo(0));
            Assert.That(busy, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }));
            Assert.That(creator.State, Is.EqualTo(RoomClient.ClientState.Lobby));
        }

        /// <summary>Nor a match without a seed drawn: its START is refused, and the room waits on.</summary>
        [Test]
        public void NoMatchWithoutASeedDrawn()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules(), null, null, new Failing());
            RoomClient host = fixture.RoomOf(1)[0];
            List<int> busy = RoomFixtures.Refusals(host);
            host.StartMatch();
            fixture.Beat();
            Assert.That(busy, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }));
            Assert.That(fixture.Room(host).Phase, Is.EqualTo(Room.RoomPhase.Waiting));
            Assert.That(host.State, Is.EqualTo(RoomClient.ClientState.Room));
        }

        /// <summary>
        /// A START whose seed could not be drawn built nothing, so it costs the host none of its
        /// start_cooldown: the next START, once a seed comes, begins the match.
        /// </summary>
        [Test]
        public void ASeedNotDrawnCostsNoCooldown()
        {
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules => rules.StartCooldown = 5.0), RoomFixtures.FlatRules(), null, null, new FailingOnce());
            RoomClient host = fixture.RoomOf(1)[0];
            List<int> busy = RoomFixtures.Refusals(host);
            host.StartMatch();
            fixture.Beat();
            Assert.That(busy, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Busy }), "no seed the first time");
            host.StartMatch();
            fixture.Beat();
            Assert.That(busy.Count, Is.EqualTo(1), "the second START is not held to the cooldown");
            Assert.That(host.State, Is.EqualTo(RoomClient.ClientState.Playing));
        }

        [Test]
        public void EmptySeatsAreFilledByBots()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            List<int> seats = new List<int>();
            foreach (RoomClient player in players)
            {
                player.Began += (config, seat) => seats.Add(seat);
            }

            players[0].StartMatch();
            fixture.Beat();
            Assert.That(seats, Is.EqualTo(new List<int> { 0, 1 }), "the players take the first seats, in order");
            Room room = fixture.Room(players[0]);
            int count = room.Host!.Runner.Sim.Config.Seats;
            Assert.That(count, Is.EqualTo(fixture.MatchRules.Seats), "the match has all its seats");
            for (int seat = 0; seat < count; seat++)
            {
                Assert.That(room.IsBot(seat), Is.EqualTo(seat >= 2), "seat " + seat);
            }

            // The players send nothing but the idle frame that says they have loaded: only the bots move.
            fixture.Load(players.ToArray());
            HashSet<int> acting = Acting(fixture, room, ActingBeats);
            for (int seat = 0; seat < count; seat++)
            {
                Assert.That(acting.Contains(seat), Is.EqualTo(seat >= 2), "seat " + seat + " acts only if a bot holds it");
            }
        }

        [Test]
        public void DisconnectHandsTheSeatToABot()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            players[0].StartMatch();
            fixture.Beat();
            fixture.Load(players.ToArray());
            fixture.Beat(Ticks.Rate);
            Room room = fixture.Room(players[0]);
            int gonePeer = fixture.EndOf(players[1]).Peer;
            int sentBefore = room.Wire.SentPackets[gonePeer];
            fixture.Cut(players[1]);
            fixture.Beat();
            Assert.That(room.IsBot(1), Is.True, "the seat is a bot's");
            Assert.That(room.IsBot(0), Is.False);
            Assert.That(players[0].Roster!.Players[1].Bot, Is.True, "the others are told");
            Assert.That(fixture.Logged("left · seat 1 to a bot"), Is.True);
            HashSet<int> acting = Acting(fixture, room, ActingBeats);
            Assert.That(acting.Contains(1), Is.True, "the bot plays the seat");
            Assert.That(acting.Contains(0), Is.False, "the player still here sent nothing");
            Assert.That(room.Wire.SentPackets[gonePeer], Is.EqualTo(sentBefore), "nothing more is sent to it");
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Playing), "the match plays on");
        }

        [Test]
        public void FullRoomRefusesAJoin()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.PlayersPerRoom = 2));
            List<RoomClient> players = fixture.RoomOf(2);
            RoomClient late = fixture.ConnectClient("Late");
            List<int> reasons = RoomFixtures.Refusals(late);
            fixture.Beat();
            late.JoinRoom(players[0].Roster!.Code);
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.RoomFull }));
            Assert.That(late.State, Is.EqualTo(RoomClient.ClientState.Lobby), "still connected, in no room");
            Assert.That(fixture.Room(players[0]).Members.Count, Is.EqualTo(2));
            Assert.That(players[0].Roster!.Players.Count, Is.EqualTo(2));
        }

        [Test]
        public void ANameTakenInTheRoomGetsANumber()
        {
            RoomFixtures fixture = new RoomFixtures();
            RoomClient host = fixture.ConnectClient("Bea");
            RoomClient twin = fixture.ConnectClient("bea");
            RoomClient third = fixture.ConnectClient("Bea");
            fixture.Beat();
            host.CreateRoom();
            fixture.Beat();
            twin.JoinRoom(host.Roster!.Code);
            fixture.Beat();
            third.JoinRoom(host.Roster!.Code);
            fixture.Beat();
            List<string> names = new List<string>();
            foreach (RoomRoster.Player player in host.Roster!.Players)
            {
                names.Add(player.Name);
            }

            Assert.That(names, Is.EqualTo(new List<string> { "Bea", "bea 2", "Bea 3" }), "each name the room's own");
            Assert.That(third.Roster!.Players[third.Roster.You].Name, Is.EqualTo("Bea 3"), "and told to its player");
        }

        [Test]
        public void ANumberedNameFitsTheLongestName()
        {
            Room room = new Room("ABCD", new Transport(), 0);
            room.Add(1, "Sixteen letters!", 0);
            Assert.That(room.FreeName("Sixteen letters!", 16), Is.EqualTo("Sixteen letter 2"));
            Assert.That(room.FreeName("Cal", 16), Is.EqualTo("Cal"), "a free name stays itself");
        }

        /// <summary>
        /// A roster the server sent before it read the leave is the room's last word to a
        /// member gone: the client that left stays out, and a BEGIN on its way plays nothing for
        /// it.
        /// </summary>
        [Test]
        public void ARoomLeftStaysLeft()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            RoomClient late = fixture.ConnectClient("Late");
            fixture.Beat();
            late.JoinRoom(players[0].Roster!.Code);
            players[1].LeaveRoom();
            fixture.Beat(3);
            Assert.That(fixture.Room(players[0]).Members.Count, Is.EqualTo(2), "the server has the leaver out");
            Assert.That(players[1].State, Is.EqualTo(RoomClient.ClientState.Lobby), "the leaver stays in the lobby");
            Assert.That(players[1].Roster, Is.Null, "in no room");
        }

        [Test]
        public void AMatchBegunAfterLeavingIsNotPlayed()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(2);
            List<int> begun = new List<int>();
            players[1].Began += (config, seat) => begun.Add(seat);
            players[0].StartMatch();
            players[1].LeaveRoom();
            fixture.Beat(3);
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Playing), "the match began");
            Assert.That(players[1].State, Is.EqualTo(RoomClient.ClientState.Lobby), "a BEGIN on its way takes it nowhere");
            Assert.That(players[1].Roster, Is.Null, "nor a roster");
            Assert.That(begun, Is.Empty, "and it begins no match");
        }

        /// <summary>A roster of the room left that comes after a join elsewhere is not the room joined.</summary>
        [Test]
        public void AJoinTakesOnlyItsOwnRoom()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> first = fixture.RoomOf(2);
            List<RoomClient> second = fixture.RoomOf(1);
            RoomClient late = fixture.ConnectClient("Late");
            fixture.Beat();
            late.JoinRoom(first[0].Roster!.Code);
            first[1].LeaveRoom();
            first[1].JoinRoom(second[0].Roster!.Code.ToLowerInvariant());
            fixture.Beat(3);
            Assert.That(first[1].State, Is.EqualTo(RoomClient.ClientState.Room));
            Assert.That(first[1].Roster!.Code, Is.EqualTo(second[0].Roster!.Code), "in the room it joined");
            Assert.That(first[1].Roster!.Players.Count, Is.EqualTo(2));
        }

        /// <summary>A join the server refuses leaves the client where it was: still its room's member.</summary>
        [Test]
        public void AJoinRefusedKeepsTheRoom()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            List<RoomClient> first = fixture.RoomOf(2);
            List<RoomClient> second = fixture.RoomOf(1);
            List<int> reasons = RoomFixtures.Refusals(first[1]);
            first[1].JoinRoom(second[0].Roster!.Code);
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.InRoom }));
            first[0].StartMatch();
            fixture.Beat();
            Assert.That(first[1].State, Is.EqualTo(RoomClient.ClientState.Playing), "its room's match begins for it");
        }

        [Test]
        public void OnlyTheHostStarts()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            List<int> reasons = RoomFixtures.Refusals(players[1]);
            players[1].StartMatch();
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.NotHost }));
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Waiting));
            Assert.That(players[0].Roster!.Players[0].Host, Is.True, "the creator hosts");
        }

        [Test]
        public void AJoinedMatchCannotBeJoined()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(1);
            players[0].StartMatch();
            fixture.Beat();
            RoomClient late = fixture.ConnectClient("Late");
            List<int> reasons = RoomFixtures.Refusals(late);
            fixture.Beat();
            late.JoinRoom(players[0].Roster!.Code);
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.Playing }));
        }

        /// <summary>
        /// The match reaches the client as the scene would play it: its own seat moves on its
        /// frames, through the room's share of the wire.
        /// </summary>
        [Test]
        public void AClientPlaysItsSeatThroughTheRoom()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(1);
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Playing), "the match began");
            RemoteMatch played = players[0].Play(new Walking());
            Room room = fixture.Room(players[0]);
            Vec3 start = (Vec3)Seats(room.Host!.Runner.Snapshot)[0]["pos"];
            for (int beat = 0; beat < 2 * Ticks.Rate; beat++)
            {
                played.Step();
                fixture.Beat();
            }

            Dictionary<string, object> hostSeat = Seats(room.Host.Runner.Snapshot)[0];
            Assert.That(((List<int>)hostSeat["last_input"])[1], Is.EqualTo(InputFrame.AxisMax), "the host applies its frames");
            Assert.That(((Vec3)hostSeat["pos"]).Z - start.Z, Is.GreaterThan(1.0), "and moves the seat to starboard");
            Dictionary<string, object> seen = Seats(played.Client.View())[0];
            Assert.That(((Vec3)seen["pos"]).Z, Is.EqualTo(((Vec3)hostSeat["pos"]).Z).Within(0.5), "the client sees it there");
        }

        /// <summary>
        /// The sim's own (#312): a client plays no bot, the server playing its bots (D11), so its
        /// match counts every seat as played, and nothing is built ahead for bots it never runs
        /// (ShapeWarmer). The one match all the same: its data hash is the server's.
        /// </summary>
        [Test]
        public void AClientsMatchCountsEverySeatPlayed()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.Fast = true), RoomFixtures.FlatRules());
            RoomClient player = fixture.RoomOf(1)[0];
            List<MatchConfig> begun = Begun(player);
            player.StartMatch();
            fixture.Beat();
            Assert.That(begun.Count, Is.EqualTo(1), "the match began");
            Assert.That(begun[0].Humans, Is.EqualTo(begun[0].Seats), "no bot played here");
            Assert.That(begun[0].DataHash(), Is.EqualTo(fixture.Room(player).Host!.Runner.Sim.Config.DataHash()), "one match");
        }

        /// <summary>
        /// The server says the pace — paced as shipped, as a player's local match, or fast — and
        /// its player builds the match from what BEGIN said: both ends play the one match, its
        /// data hash the same, so the server's snapshots are the client's to read.
        /// </summary>
        [Test]
        public void ARoomSinksAtTheServersPace()
        {
            Assert.That(ServerRules.LoadDefault(TestData.Root).Fast, Is.False, "a server as shipped plays her paced clock");
            foreach (bool fast in new[] { true, false })
            {
                RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.Fast = fast), RoomFixtures.FlatRules());
                RoomClient player = fixture.RoomOf(1)[0];
                List<MatchConfig> begun = Begun(player);
                player.StartMatch();
                fixture.Beat();
                Assert.That(begun.Count, Is.EqualTo(1), "fast " + fast + ": the match began");
                MatchConfig served = fixture.Room(player).Host!.Runner.Sim.Config;
                double clock = fast ? fixture.MatchRules.FastClock : fixture.MatchRules.Sinking!.Clock;
                Assert.That(served.Scenario.Clock, Is.EqualTo(clock), "fast " + fast + ": the server's pace");
                Assert.That(begun[0].Scenario.Clock, Is.EqualTo(clock), "fast " + fast + ": the client's, as told");
                Assert.That(begun[0].DataHash(), Is.EqualTo(served.DataHash()), "fast " + fast + ": one match");
                Assert.That(fixture.Logged((fast ? "fast" : "paced") + " sinking"), Is.True);
                RemoteMatch played = player.Play(new InputSource());
                for (int beat = 0; beat < Ticks.Rate; beat++)
                {
                    played.Step();
                    fixture.Beat();
                }

                Assert.That((int)played.Client.View()["tick"], Is.GreaterThanOrEqualTo(Ticks.Rate), "fast " + fast + ": and played");
            }
        }

        /// <summary>
        /// The server says whether its rooms have bonuses (#314) — they do as shipped, as a
        /// player's local match does, or none at all — and BEGIN carries it beside the pace: its
        /// player builds the match from what BEGIN said, never from its own default, so both
        /// ends play the one match, its data hash the same.
        /// </summary>
        [Test]
        public void ARoomHasBonusesAsTheServerSays()
        {
            Assert.That(ServerRules.LoadDefault(TestData.Root).Bonuses, Is.True, "a server as shipped has bonuses");
            Assert.That(RoomFixtures.FlatRules().BonusRules, Is.Not.Null, "and its match data bonus rules");
            foreach (bool bonuses in new[] { true, false })
            {
                RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.Bonuses = bonuses), RoomFixtures.FlatRules());
                RoomClient player = fixture.RoomOf(1)[0];
                List<MatchConfig> begun = Begun(player);
                player.StartMatch();
                fixture.Beat();
                string what = "bonuses " + (bonuses ? "on" : "off");
                Assert.That(begun.Count, Is.EqualTo(1), what + ": the match began");
                MatchConfig served = fixture.Room(player).Host!.Runner.Sim.Config;
                BonusRules? rules = bonuses ? fixture.MatchRules.BonusRules : null;
                Assert.That(served.BonusRules, Is.SameAs(rules), what + ": the server's match");
                Assert.That(begun[0].BonusRules, Is.SameAs(rules), what + ": the client's, as told");
                Assert.That(begun[0].DataHash(), Is.EqualTo(served.DataHash()), what + ": one match");
                Assert.That(fixture.Logged("· " + what + " ·"), Is.True, what + ": logged");
            }
        }

        [Test]
        public void TheLastPlayerLeavingClosesTheRoom()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            string code = players[0].Roster!.Code;
            players[0].StartMatch();
            fixture.Beat();
            players[0].LeaveRoom();
            fixture.Beat();
            Assert.That(fixture.Room(players[1]).IsBot(0), Is.True, "the leaver's seat goes to a bot");
            Assert.That(players[1].Roster!.Players[1].Host, Is.True, "the host's part passes on");
            fixture.Cut(players[1]);
            fixture.Beat();
            Assert.That(fixture.Server.RoomOf(code), Is.Null, "nobody is left to play for");
            Assert.That(fixture.Logged("room " + code + " closed: everyone left"), Is.True);
        }

        [Test]
        public void AnIdleRoomIsClosed()
        {
            RoomFixtures fixture = new RoomFixtures(RoomFixtures.RulesWith(rules => rules.IdleRoomTimeout = 1.0));
            List<RoomClient> players = fixture.RoomOf(1);
            string code = players[0].Roster!.Code;
            List<int> reasons = RoomFixtures.Refusals(players[0]);
            fixture.Beat(Ticks.Rate);
            Assert.That(fixture.Server.RoomOf(code), Is.Null);
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.RoomClosed }));
            Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Lobby), "back in no room, still connected");
            Assert.That(players[0].Roster, Is.Null);
        }

        /// <summary>
        /// A match on the flat deck sunk deep at once: every deck under and everyone swimming,
        /// the sea settles it whatever the seed.
        /// </summary>
        [Test]
        public void AFinishedMatchIsLetGo()
        {
            SinkScenario sunk = TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 1.0, 10.0, 0.0, 0.0 } });
            RoomFixtures fixture = new RoomFixtures(
                RoomFixtures.RulesWith(rules => rules.FinishedLinger = 0.5), RoomFixtures.FlatRules(sunk));
            List<string> finished = new List<string>();
            fixture.Server.MatchFinished += code => finished.Add(code);
            List<RoomClient> players = fixture.RoomOf(1);
            string code = players[0].Roster!.Code;
            players[0].StartMatch();
            fixture.Beat();
            fixture.Load(players[0]);
            Room room = fixture.Room(players[0]);
            int beats = 0;
            while (room.Phase == Room.RoomPhase.Playing && beats < 120 * Ticks.Rate)
            {
                fixture.Beat();
                beats += 1;
            }

            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Finished), "the match ended");
            Assert.That(fixture.Logged("room " + code + " | "), Is.True, "its transcript is logged");
            Assert.That(fixture.Logged("tick ms mean"), Is.True, "with its tick time");
            fixture.Beat(Ticks.Rate);
            Assert.That(finished, Is.EqualTo(new List<string> { code }), "and it is let go");
            Assert.That(room.Phase, Is.EqualTo(Room.RoomPhase.Waiting), "the room waits for its host again");
            Assert.That(room.Host, Is.Null);
            Assert.That(players[0].Roster!.Playing, Is.False, "the player is told");
            Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Room));
        }

        /// <summary>
        /// A member who watches takes no seat (GLOSSARY: Watch): the players take the first seats
        /// in the order they joined, the bots fill in behind them, and the watcher is told the
        /// match with no seat of its own.
        /// </summary>
        [Test]
        public void AWatcherTakesNoSeat()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(3);
            players[1].Watch(true);
            fixture.Beat();
            Assert.That(players[0].Roster!.Players[1].Watching, Is.True, "the room is told who watches");
            Assert.That(players[0].Roster!.Players[0].Watching, Is.False);
            List<int> seats = new List<int>();
            foreach (RoomClient player in players)
            {
                player.Began += (config, seat) => seats.Add(seat);
            }

            players[0].StartMatch();
            fixture.Beat();
            Assert.That(seats, Is.EqualTo(new List<int> { 0, -1, 1 }), "the watcher has none, the next player seat 1");
            Room room = fixture.Room(players[0]);
            for (int seat = 0; seat < room.Host!.Runner.Sim.Config.Seats; seat++)
            {
                Assert.That(room.IsBot(seat), Is.EqualTo(seat >= 2), "seat " + seat);
            }

            Assert.That(players[1].State, Is.EqualTo(RoomClient.ClientState.Playing), "the watcher has the match");
            Assert.That(fixture.Logged("· Player 1 watching"), Is.True, "the log says who watches");
        }

        /// <summary>
        /// A watcher who goes mid-match had no seat to hand a bot: it leaves the roster at once,
        /// and each of the others still finds itself in it.
        /// </summary>
        [Test]
        public void AWatcherWhoGoesLeavesTheRoster()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(3);
            players[1].Watch(true);
            fixture.Beat();
            players[0].StartMatch();
            fixture.Beat(Ticks.Rate);
            fixture.Cut(players[1]);
            fixture.Beat(3);
            foreach (int index in new[] { 0, 2 })
            {
                RoomRoster roster = players[index].Roster!;
                Assert.That(roster.Players.Count, Is.EqualTo(2), "player " + index + " is told the watcher went");
                foreach (RoomRoster.Player player in roster.Players)
                {
                    Assert.That(player.Watching, Is.False, "player " + index + " sees nobody watching");
                }

                Assert.That(roster.Players[roster.You].Name, Is.EqualTo("Player " + index), "player " + index);
            }
        }

        /// <summary>
        /// A match needs a player: with everyone in the room watching, START is refused, and
        /// once the match is on nobody changes whether they watch.
        /// </summary>
        [Test]
        public void OnlyWatchersCannotStart()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            List<int> reasons = RoomFixtures.Refusals(players[0]);
            foreach (RoomClient player in players)
            {
                player.Watch(true);
            }

            fixture.Beat();
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.NoPlayers }));
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Waiting));
            players[1].Watch(false);
            fixture.Beat();
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Playing), "a player is enough");
            players[0].Watch(false);
            fixture.Beat();
            Assert.That(
                reasons, Is.EqualTo(new List<int> { (int)RoomCodec.Refusal.NoPlayers, (int)RoomCodec.Refusal.Playing }));
        }

        /// <summary>
        /// A watcher's client follows the match the player plays, and nothing it sends — frames
        /// claiming the player's seat or the one it would have had — reaches a seat.
        /// </summary>
        [Test]
        public void AWatcherSeesTheMatchAndPlaysNoSeat()
        {
            RoomFixtures fixture = new RoomFixtures(null, RoomFixtures.FlatRules());
            List<RoomClient> players = fixture.RoomOf(2);
            players[1].Watch(true);
            fixture.Beat();
            players[0].StartMatch();
            fixture.Beat();
            RemoteMatch played = players[0].Play(new Walking());
            RemoteMatch watched = players[1].Play(null);
            Assert.That(watched.Client.Seat, Is.EqualTo(-1), "the watcher's client has no seat");
            Room room = fixture.Room(players[0]);
            WireCodec wire = fixture.Codec.Wire;
            Vec3 start = (Vec3)Seats(room.Host!.Runner.Snapshot)[0]["pos"];
            for (int beat = 0; beat < 2 * Ticks.Rate; beat++)
            {
                int tick = room.Host.Tick();
                InputFrame[] claiming =
                {
                    new InputFrame(0, tick, new Vec2i(InputFrame.AxisMax, 0)),
                    new InputFrame(1, tick, new Vec2i(InputFrame.AxisMax, 0)),
                };
                foreach (InputFrame frame in claiming)
                {
                    fixture.EndOf(players[1]).Send(RoomFixtures.ServerPeer, wire.EncodeInputs(new List<InputFrame> { frame }));
                }

                played.Step();
                watched.Step();
                fixture.Beat();
            }

            Dictionary<string, object> hostSeat = Seats(room.Host.Runner.Snapshot)[0];
            Assert.That(((List<int>)hostSeat["last_input"])[0], Is.EqualTo(0), "the watcher's frames moved nothing");
            Assert.That(((List<int>)hostSeat["last_input"])[1], Is.EqualTo(InputFrame.AxisMax), "the player's did");
            Assert.That(((Vec3)hostSeat["pos"]).Z - start.Z, Is.GreaterThan(1.0));
            Dictionary<string, object> seen = Seats(watched.Client.View())[0];
            Assert.That(((Vec3)seen["pos"]).Z, Is.EqualTo(((Vec3)hostSeat["pos"]).Z).Within(0.5), "the watcher sees it there");
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(2), "nobody was cut off");
        }
    }
}

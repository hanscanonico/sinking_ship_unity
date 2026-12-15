using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// A room's match as its host chooses it, or a quick game's (the Rust port's protocol 14,
    /// its ADR 0118 second amendment): its tests, ported, and the wire's layouts pinned.
    /// </summary>
    [Category("Matches")]
    public class RoomChoicesTests
    {
        private static MatchChoices Picked(string ship, string scenario, int seats)
        {
            return new MatchChoices { Ship = ship, Scenario = scenario, Seats = seats };
        }

        private static RoomChoices Shown(RoomClient client)
        {
            return client.Roster!.Choices;
        }

        private static MatchConfig Served(RoomFixtures fixture, RoomClient client)
        {
            return fixture.Room(client).Host!.Runner.Sim.Config;
        }

        private static List<MatchConfig> Begun(RoomClient client)
        {
            List<MatchConfig> begun = new List<MatchConfig>();
            client.Began += (config, seat) => begun.Add(config);
            return begun;
        }

        /// <summary>The match each member begins is the server's, to its hash, and is drawn in the time of day chosen.</summary>
        [Test]
        public void AHostsChoicesAreShownToTheRoomAndPlayed()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            RoomChoices standard = Shown(players[1]);
            Assert.That(standard.Ship, Is.EqualTo("steamer"), "the match rules' ship until chosen");
            Assert.That(new object[] { standard.Seats, standard.BotTier, standard.Time }, Is.EqualTo(new object[] { 8, "normal", "afternoon" }));
            List<List<MatchConfig>> begun = players.ConvertAll(Begun);
            MatchChoices choices = Picked("", "tug_coast", 3);
            choices.Fast = true;
            choices.Bonuses = false;
            choices.BotTier = "easy";
            players[0].Choose(choices, "dusk");
            fixture.Beat();
            RoomChoices expected = new RoomChoices
            {
                Ship = "tug",
                Scenario = "tug_coast",
                BotTier = "easy",
                Seats = 3,
                Fast = true,
                Bonuses = false,
                Time = "dusk",
            };
            foreach (RoomClient player in players)
            {
                Assert.That(Shown(player).Same(expected), Is.True, "every member is shown: " + Shown(player));
            }

            Assert.That(fixture.Logged("ship tug · tug_coast · 3 seats · fast · bonuses off · easy bots · dusk"), Is.True);
            players[0].StartMatch();
            fixture.Beat();
            MatchConfig server = Served(fixture, players[0]);
            Assert.That(Fleet.NameOf(server.Ship), Is.EqualTo("tug"));
            Assert.That(server.Seats, Is.EqualTo(3));
            Assert.That(server.BotTier, Is.EqualTo("easy"), "its bots the tier chosen");
            Assert.That(server.BonusRules, Is.Null, "no bonuses");
            Assert.That(server.Scenario.Clock, Is.EqualTo(fixture.MatchRules.FastClock));
            for (int index = 0; index < players.Count; index++)
            {
                Assert.That(begun[index].Count, Is.EqualTo(1), "the match began");
                MatchConfig config = begun[index][0];
                Assert.That(WireCodec.MatchHash(config, RoomFixtures.Net()), Is.EqualTo(WireCodec.MatchHash(server, RoomFixtures.Net())), "one match");
                Assert.That(new object[] { Fleet.NameOf(config.Ship), config.Seats }, Is.EqualTo(new object[] { "tug", 3 }), "the client's of the choices BEGIN carried");
                Assert.That(players[index].Played.Same(expected), Is.True, "and drawn at dusk");
            }

            Assert.That(fixture.Logged("match begins · tug · tug_coast · seed"), Is.True);
        }

        /// <summary>Forged choices are refused (CHOICES), the room left as it was; one not the host is NOT_HOST.</summary>
        [Test]
        public void ForgedChoicesAreRefused()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            RoomChoices standard = Shown(players[0]);
            MatchChoices noTier = Picked("tug", "", 2);
            noTier.BotTier = "nightmare";
            MatchChoices tierPath = Picked("tug", "", 2);
            tierPath.BotTier = "../bots/easy";
            (MatchChoices Choices, string Time, string Said)[] forged =
            {
                (Picked("nope", "", 0), "afternoon", "no such ship"),
                (Picked("../ships/tug", "", 0), "afternoon", "a path for a ship"),
                (Picked("flat_deck", "", 0), "afternoon", "a ship file of no fleet's"),
                (Picked("tug", "barque_coast", 0), "afternoon", "another ship's scenario"),
                (Picked("tug", "tug_coast.json", 0), "afternoon", "a scenario's file"),
                (Picked("", "../sinking/tug_coast", 0), "afternoon", "a path for a scenario"),
                (Picked("tug", "tug_nowhere", 0), "afternoon", "no such scenario"),
                (Picked("tug", "", 7), "afternoon", "seats past hers"),
                (Picked("tug", "", 1), "afternoon", "fewer seats than players"),
                (noTier, "afternoon", "no such bot tier"),
                (tierPath, "afternoon", "a path for a bot tier"),
                (Picked("tug", "", 2), "noon", "no such time of day"),
            };
            List<int> refusals = RoomFixtures.Refusals(players[0]);
            foreach ((MatchChoices choices, string time, string said) in forged)
            {
                refusals.Clear();
                players[0].Choose(choices, time);
                fixture.Beat();
                Assert.That(refusals, Is.EqualTo(new[] { (int)RoomCodec.Refusal.Choices }), said + ": refused");
                Assert.That(fixture.Room(players[0]).Choices.Same(standard), Is.True, said + ": kept");
                Assert.That(players[0].State, Is.EqualTo(RoomClient.ClientState.Room));
            }

            refusals.Clear();
            LoopbackTransport hostEnd = fixture.EndOf(players[0]);
            RoomChoices crowd = RoomChoices.Of(Picked("steamer", "", 8), "afternoon");
            crowd.Crowd = true;
            hostEnd.Send(RoomFixtures.ServerPeer, fixture.Codec.EncodeChoices(crowd));
            fixture.Beat();
            Assert.That(refusals, Is.EqualTo(new[] { (int)RoomCodec.Refusal.Choices }), "a crowd: refused");

            List<int> guest = RoomFixtures.Refusals(players[1]);
            players[1].Choose(Picked("tug", "", 2), "afternoon");
            fixture.Beat();
            Assert.That(guest, Is.EqualTo(new[] { (int)RoomCodec.Refusal.NotHost }));
            Assert.That(fixture.Room(players[0]).Choices.Same(standard), Is.True);
            Assert.That(fixture.Server.ConnectionCount(), Is.EqualTo(2), "nobody cut off");
        }

        /// <summary>A JOIN past the seats, or a watcher's WATCH to play, is ROOM_FULL; one who watches frees one.</summary>
        [Test]
        public void ARoomHoldsNoMorePlayersThanItsSeats()
        {
            RoomFixtures fixture = new RoomFixtures();
            List<RoomClient> players = fixture.RoomOf(2);
            players[0].Choose(Picked("tug", "", 2), "afternoon");
            fixture.Beat();
            string code = players[0].Roster!.Code;
            RoomClient third = fixture.ConnectClient("Third");
            fixture.Beat();
            List<int> refused = RoomFixtures.Refusals(third);
            third.JoinRoom(code);
            fixture.Beat();
            Assert.That(refused, Is.EqualTo(new[] { (int)RoomCodec.Refusal.RoomFull }));

            players[1].Watch(true);
            fixture.Beat();
            third.JoinRoom(code);
            fixture.Beat();
            Assert.That(fixture.Room(players[0]).Members.Count, Is.EqualTo(3), "a seat freed");
            List<int> watcher = RoomFixtures.Refusals(players[1]);
            players[1].Watch(false);
            fixture.Beat();
            Assert.That(watcher, Is.EqualTo(new[] { (int)RoomCodec.Refusal.RoomFull }));
            Assert.That(fixture.Room(players[0]).Players(), Is.EqualTo(2), "still two to play");
            players[0].StartMatch();
            fixture.Beat();
            Assert.That(fixture.Room(players[0]).Phase, Is.EqualTo(Room.RoomPhase.Playing));
        }

        /// <summary>quick_ships in turn, each shown before it starts; its host may choose none of it.</summary>
        [Test]
        public void QuickGamesPlayTheServersShipsInTurn()
        {
            ServerRules rules = RoomFixtures.RulesWith(changed =>
            {
                changed.PlayersPerRoom = 1;
                changed.StartsPerSecond = 3;
                changed.QuickShips = new List<string> { "flat_deck", "tug" };
            });
            RoomFixtures fixture = new RoomFixtures(rules, RoomFixtures.FlatRules());
            foreach (string ship in new[] { "flat_deck", "tug", "flat_deck" })
            {
                RoomClient player = fixture.ConnectClient(ship);
                fixture.Beat();
                List<MatchConfig> begun = Begun(player);
                player.QuickGame();
                fixture.Beat();
                RoomRoster roster = player.Roster!;
                Assert.That(roster.Quick, Is.True);
                Assert.That(roster.Choices.Ship, Is.EqualTo(ship), "the next ship in turn");
                Assert.That(begun.Count, Is.EqualTo(1), ship + ": full, it starts at once");
                MatchConfig server = Served(fixture, player);
                Assert.That(Fleet.NameOf(begun[0].Ship), Is.EqualTo(ship));
                Assert.That(
                    WireCodec.MatchHash(begun[0], RoomFixtures.Net()), Is.EqualTo(WireCodec.MatchHash(server, RoomFixtures.Net())), ship + ": one match");
                Assert.That(server.Seats, Is.EqualTo(roster.Choices.Seats));
                List<int> refused = RoomFixtures.Refusals(player);
                player.Choose(Picked("tug", "", 2), "afternoon");
                fixture.Beat();
                Assert.That(refused, Is.EqualTo(new[] { (int)RoomCodec.Refusal.Playing }), "a quick game's choices are the server's");
            }

            ServerRules waiting = RoomFixtures.RulesWith(changed => changed.QuickShips = new List<string> { "tug" });
            RoomFixtures second = new RoomFixtures(waiting, RoomFixtures.FlatRules());
            RoomClient alone = second.ConnectClient("Waiting");
            second.Beat();
            alone.QuickGame();
            second.Beat();
            List<int> refusals = RoomFixtures.Refusals(alone);
            alone.Choose(Picked("flat_deck", "", 2), "afternoon");
            second.Beat();
            Assert.That(refusals, Is.EqualTo(new[] { (int)RoomCodec.Refusal.Choices }), "nor while it waits");
            Assert.That(Shown(alone).Ship, Is.EqualTo("tug"));
        }

        /// <summary>Past max_heavy_rooms a heavy ship's START is BUSY, until one ends; other ships go.</summary>
        [Test]
        public void HeavyRoomsPastTheirMostAreBusy()
        {
            ServerRules rules = RoomFixtures.RulesWith(changed =>
            {
                changed.HeavyShips = new List<string> { "tug" };
                changed.MaxHeavyRooms = 1;
            });
            RoomFixtures fixture = new RoomFixtures(rules);
            RoomClient first = fixture.RoomOf(1)[0];
            RoomClient second = fixture.RoomOf(1)[0];
            RoomClient third = fixture.RoomOf(1)[0];
            first.Choose(Picked("tug", "", 2), "afternoon");
            second.Choose(Picked("tug", "", 2), "afternoon");
            third.Choose(Picked("steamer", "", 2), "afternoon");
            fixture.Beat();
            first.StartMatch();
            fixture.Beat();
            Assert.That(fixture.Room(first).Phase, Is.EqualTo(Room.RoomPhase.Playing));

            List<int> busy = RoomFixtures.Refusals(second);
            second.StartMatch();
            fixture.Beat();
            Assert.That(busy, Is.EqualTo(new[] { (int)RoomCodec.Refusal.Busy }));
            Assert.That(fixture.Logged("1 heavy rooms on already"), Is.True);

            List<int> light = RoomFixtures.Refusals(third);
            third.StartMatch();
            fixture.Beat();
            Assert.That(light, Is.Empty, "a steamer is not heavy");

            first.LeaveRoom();

            // A second on, so starts_per_second is no reason.
            fixture.Beat(30);
            busy.Clear();
            second.StartMatch();
            fixture.Beat();
            Assert.That(busy, Is.Empty);
            Assert.That(fixture.Room(second).Phase, Is.EqualTo(Room.RoomPhase.Playing));
        }

        /// <summary>Each quick ship must take a room's players (RoomServer.Problems), and be of the fleet.</summary>
        [Test]
        public void TheShippedQuickShipsArePlayed()
        {
            ServerRules shipped = RoomFixtures.RulesWith(_ => { });
            Assert.That(shipped.QuickShips, Is.Not.Empty);
            MatchRules rules = TestData.MatchRules();
            Assert.That(RoomServer.Problems(shipped, RoomFixtures.Net(), rules), Is.Empty);
            ServerRules none = RoomFixtures.RulesWith(changed => changed.QuickShips = new List<string> { "nope" });
            Assert.That(RoomServer.Problems(none, RoomFixtures.Net(), rules).Exists(problem => problem.Contains("quick_ships")), Is.True);
            ServerRules small = RoomFixtures.RulesWith(changed => changed.QuickShips = new List<string> { "tug" });
            List<string> problems = RoomServer.Problems(small, RoomFixtures.Net(), rules);
            Assert.That(problems.Exists(problem => problem.Contains("seats")), Is.True, "the tug's six seats hold no room of eight: " + string.Join("; ", problems));
            ServerRules heavyQuick = RoomFixtures.RulesWith(changed => changed.HeavyShips = new List<string> { "steamer" });
            Assert.That(heavyQuick.Problems(), Has.Some.Contains("no quick_ships may be heavy_ships"));
            ServerRules noon = RoomFixtures.RulesWith(changed => changed.TimeOfDay = "noon");
            Assert.That(noon.Problems(), Has.Some.Contains("time_of_day"));
        }

        /// <summary>A BEGIN whose hash is not the match this client makes of its choices: it hangs up with DATA.</summary>
        [Test]
        public void ABeginOfAnotherMatchHashIsHungUpOn()
        {
            MatchRules rules = TestData.MatchRules();
            RoomCodec codec = new RoomCodec(RoomServer.DataHash(rules, RoomFixtures.Net()));
            LoopbackTransport serverEnd = new LoopbackTransport(
                RoomFixtures.ServerPeer, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 0));
            LoopbackTransport clientEnd = new LoopbackTransport(2, new NetClock(), new NetConditions(), SeedStreams.Derive(1, 1));
            LoopbackTransport.Link(serverEnd, clientEnd);
            RoomClient client = new RoomClient(clientEnd, rules, RoomFixtures.Net(), "Ada");
            List<MatchConfig> begun = Begun(client);
            client.Poll();
            RoomRoster roster = new RoomRoster { Code = "ABCD", You = 0 };
            roster.Players.Add(new RoomRoster.Player("Ada", true, false));
            serverEnd.Send(2, codec.EncodeBare(WireCodec.Kind.Welcome));
            serverEnd.Send(2, codec.EncodeRoster(roster));
            RoomChoices choices = new RoomChoices { Ship = "steamer", Seats = 2 };
            serverEnd.Send(2, codec.EncodeBegin(1701, 0, choices, "0123456789abcdef"));
            client.Poll();
            Assert.That(client.State, Is.EqualTo(RoomClient.ClientState.Closed), "the client hangs up");
            Assert.That(client.CloseReason, Is.EqualTo((int)RoomCodec.Refusal.Data));
            Assert.That(begun, Is.Empty, "and begins nothing");
        }

        /// <summary>
        /// CHOICES as the Rust port lays it, byte for byte: the header, then the ship, scenario,
        /// bot tier and time of day as text behind its length, the seats in a byte, the flags in
        /// another; and a roster and a BEGIN carry the same choices through.
        /// </summary>
        [Test]
        public void ChoicesTravelAsTheRustPortLaysThem()
        {
            string dataHash = RoomServer.DataHash(TestData.MatchRules(), RoomFixtures.Net());
            RoomCodec codec = new RoomCodec(dataHash);
            RoomChoices choices = new RoomChoices
            {
                Ship = "tug",
                Scenario = "tug_coast",
                BotTier = "easy",
                Seats = 3,
                Fast = true,
                Bonuses = false,
                Time = "dusk",
            };
            byte[] bytes = codec.EncodeChoices(choices);
            List<byte> expected = new List<byte> { (byte)WireCodec.ProtocolVersion };
            expected.AddRange(Hex(dataHash.Substring(0, 2 * WireCodec.HashBytes)));
            expected.Add(16);
            foreach (string text in new[] { "tug", "tug_coast", "easy", "dusk" })
            {
                expected.Add((byte)text.Length);
                expected.AddRange(Encoding.ASCII.GetBytes(text));
            }

            expected.Add(3);
            expected.Add(RoomCodec.FastFlag);
            Assert.That(bytes, Is.EqualTo(expected.ToArray()));
            Assert.That(WireCodec.ProtocolVersion, Is.GreaterThanOrEqualTo(14), "the Rust port's protocol 14 and on");
            Assert.That((int)WireCodec.Kind.Choices, Is.EqualTo(16));
            Assert.That((int)RoomCodec.Refusal.Choices, Is.EqualTo(18));
            Assert.That(codec.Decode(bytes)!.Choices!.Same(choices), Is.True);

            RoomRoster roster = new RoomRoster { Code = "ABCD", You = 0, Choices = choices };
            roster.Players.Add(new RoomRoster.Player("Ada", true, false));
            Assert.That(codec.Decode(codec.EncodeRoster(roster))!.Roster!.Choices.Same(choices), Is.True, "a roster's");

            byte[] begin = codec.EncodeBegin(1701, 2, choices, "00112233445566778899");
            int header = 1 + WireCodec.HashBytes + 1;
            int laid = bytes.Length - header;
            Assert.That(
                begin.Length, Is.EqualTo(header + 4 + 1 + laid + WireCodec.HashBytes + RoomCodec.DigestBytes), "seed, seat, choices, hash, digest");
            Assert.That(
                new ArraySegment<byte>(begin, header + 4 + 1, laid).ToArray(),
                Is.EqualTo(new ArraySegment<byte>(bytes, header, laid).ToArray()),
                "a BEGIN's choices are laid as CHOICES'");
            RoomCodec.Message read = codec.Decode(begin)!;
            Assert.That(read.Hash, Is.EqualTo("0011223344556677"), "the hash's first bytes");
            Assert.That(read.Text, Is.Empty, "no digest");
        }

        /// <summary>
        /// HELLO's hash covers the data's files the Rust port's way — each path, a zero, its
        /// length and its bytes, in path order —, never the words or the server's own rules, and
        /// never a checkout's line endings.
        /// </summary>
        [Test]
        public void TheFilesHashCoversTheDataButItsWordsAndTheServersRules()
        {
            string root = Path.Combine(Path.GetTempPath(), "files_hash_" + Guid.NewGuid().ToString("N"));
            try
            {
                string one = Folder(root, "one", "{\n}\n", "x", "{}");
                string expected = Sha(Entry("b/c.json", "{}") + Entry("ships/a.json", "{\n}\n"));
                Assert.That(RoomServer.FilesHash(one), Is.EqualTo(expected), "laid as the Rust port lays it");
                Assert.That(RoomServer.FilesHash(Folder(root, "words", "{\n}\n", "y", "{}")), Is.EqualTo(expected), "the words left out");
                Assert.That(RoomServer.FilesHash(Folder(root, "crlf", "{\r\n}\r\n", "x", "{}")), Is.EqualTo(expected), "the line endings");
                string server = Folder(root, "server", "{\n}\n", "x", "{}");
                File.WriteAllText(Path.Combine(server, "net", "server.json"), "{\"port\": 1}");
                Assert.That(RoomServer.FilesHash(server), Is.EqualTo(expected), "the server's own rules left out");
                Assert.That(RoomServer.FilesHash(Folder(root, "other", "{ }\n", "x", "{}")), Is.Not.EqualTo(expected), "a file changed");
                Assert.That(RoomServer.FilesHash(Folder(root, "more", "{\n}\n", "x", "{ }")), Is.Not.EqualTo(expected));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static string Folder(string root, string name, string ship, string words, string other)
        {
            string folder = Path.Combine(root, name);
            Directory.CreateDirectory(Path.Combine(folder, "ships"));
            Directory.CreateDirectory(Path.Combine(folder, "b"));
            Directory.CreateDirectory(Path.Combine(folder, "locale"));
            Directory.CreateDirectory(Path.Combine(folder, "net"));
            File.WriteAllText(Path.Combine(folder, "ships", "a.json"), ship);
            File.WriteAllText(Path.Combine(folder, "b", "c.json"), other);
            File.WriteAllText(Path.Combine(folder, "locale", "fr.po"), words);
            File.WriteAllText(Path.Combine(folder, "net", "server.json"), "{}");
            return folder;
        }

        /// <summary>One file as the hash takes it: its path, a zero, its length in eight bytes little-endian, its text.</summary>
        private static string Entry(string path, string text)
        {
            StringBuilder entry = new StringBuilder(path).Append('\0');
            long length = text.Length;
            for (int shift = 0; shift < 64; shift += 8)
            {
                entry.Append((char)((length >> shift) & 0xFF));
            }

            return entry.Append(text).ToString();
        }

        private static string Sha(string latin)
        {
            byte[] bytes = new byte[latin.Length];
            for (int index = 0; index < latin.Length; index++)
            {
                bytes[index] = (byte)latin[index];
            }

            using (SHA256 hashing = SHA256.Create())
            {
                return WireCodec.HexEncode(hashing.ComputeHash(bytes));
            }
        }

        private static byte[] Hex(string hex)
        {
            return WireCodec.HexDecode(hex);
        }
    }
}

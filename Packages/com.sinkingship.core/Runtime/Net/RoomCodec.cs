using System;
using System.Text;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// The room protocol (SH12), in packets opened as every other (WireCodec): a client says
    /// HELLO with its display name, then CREATEs a room, JOINs one by its code, STARTs the
    /// match as the room's host and CHOOSEs it — ship, scenario, bots, seats, pace, bonuses and
    /// time of day (RoomChoices) —, says whether it WATCHes rather than plays, asks for a QUICK
    /// game — put in a room with every other player asking, its match starting on its own —
    /// or LEAVEs; the server answers WELCOME, or REFUSED with a reason, sends the room's
    /// ROSTER, its choices with it, whenever it changes and, as a match begins, BEGIN with its
    /// seed, the client's seat — none for a watcher —, the room's choices, the first bytes of
    /// the match's hash (WireCodec.MatchHash), which the client holds the match it makes of
    /// them to, and the digest of the sinking's timeline the server baked, which each client
    /// bakes again and holds to it. Every layout is the Rust port's protocol 14. No TIMELINE
    /// goes (its ADR 0118, amended): its kind's number stays reserved, and a packet of it is
    /// read as no message. PING and PONG time the
    /// round trip. Every packet is read as hostile, the server's too: Decode() answers null for
    /// anything that is not exactly one message of this protocol and match, text travels as
    /// printable ASCII only, and every seat or place a message names is one it has.
    /// </summary>
    public sealed class RoomCodec
    {
        public const int CodeLength = 4;

        /// <summary>A room code's letters: I and O left out, so none reads as 1 or 0.</summary>
        public const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int FirstPrintable = 0x20;
        public const int LastPrintable = 0x7E;

        /// <summary>A player not in the roster, in a ROSTER's byte for whose it is.</summary>
        public const int Nobody = 0xFF;
        public const int HostFlag = 1;
        public const int BotFlag = 2;
        public const int WatchFlag = 4;

        /// <summary>No seat, in a BEGIN's byte for the client's: it watches.</summary>
        public const int NoSeat = 0xFF;

        /// <summary>A timeline's digest's bytes (SHA-256): all zero in a BEGIN for a match with none.</summary>
        public const int DigestBytes = 32;

        /// <summary>The flags of a RoomChoices' byte: her fast clock, bonuses, a crowd.</summary>
        public const int FastFlag = 1;
        public const int BonusesFlag = 2;
        public const int CrowdFlag = 4;

        /// <summary>
        /// Why the server refused a client something. Version to Timeline end the connection
        /// (EndsConnection); the rest leave the client where it was, but for one that comes
        /// before WELCOME: ServerFull, a server holding all the connections it may. Timeline is
        /// the client's own: its bake of her sinking was not the one BEGIN's digest names, or
        /// failed, so the client hangs up rather than play another sinking. Busy: the server
        /// makes no more rooms or matches just now; CREATE or START again later. NoPlayers:
        /// everyone in the room watches, and a match needs a player. Choices: no match this
        /// server plays (RoomOffer.Check), a quick game's, or more players than seats.
        /// </summary>
        public enum Refusal
        {
            Version,
            Data,
            Malformed,
            Name,
            Timeout,
            Attempts,
            Flood,
            NotReading,
            Timeline,
            ServerFull,
            NoRoom,
            RoomFull,
            Playing,
            NotHost,
            InRoom,
            RoomClosed,
            Busy,
            NoPlayers,
            Choices,
        }

        /// <summary>How many refusals there are.</summary>
        public const int RefusalCount = 19;

        /// <summary>Each refusal by the name the Godot game logs it by (Refusal.keys()).</summary>
        public static readonly string[] RefusalNames =
        {
            "VERSION", "DATA", "MALFORMED", "NAME", "TIMEOUT", "ATTEMPTS", "FLOOD", "NOT_READING", "TIMELINE",
            "SERVER_FULL", "NO_ROOM", "ROOM_FULL", "PLAYING", "NOT_HOST", "IN_ROOM", "ROOM_CLOSED", "BUSY",
            "NO_PLAYERS", "CHOICES",
        };

        /// <summary>One message, decoded: its kind and what that kind carries.</summary>
        public sealed class Message
        {
            public readonly WireCodec.Kind Kind;

            /// <summary>HELLO's display name; JOIN's code as typed; BEGIN's timeline digest, hex, "" for none.</summary>
            public string Text = "";

            /// <summary>BEGIN's match hash, hex: the first WireCodec.HashBytes of its WireCodec.MatchHash.</summary>
            public string Hash = "";

            /// <summary>REFUSED's reason, BEGIN's seed, PING's and PONG's stamp, and WATCH's word: 1 to watch, 0 to play.</summary>
            public long Value;

            /// <summary>BEGIN's seat count (its choices'), and the seat it gives the client: -1 for none, a watcher's.</summary>
            public int Seats;
            public int Seat = -1;

            /// <summary>BEGIN's and CHOICES' choices.</summary>
            public RoomChoices? Choices;
            public RoomRoster? Roster;

            public Message(WireCodec.Kind messageKind)
            {
                Kind = messageKind;
            }
        }

        public readonly WireCodec Wire;

        /// <summary>
        /// The room protocol of the server whose RoomServer.DataHash() is the hash given — the
        /// same for every match of its data, whatever the seed.
        /// </summary>
        public RoomCodec(string dataHash)
        {
            Wire = new WireCodec(dataHash);
        }

        /// <summary>Whether a refusal for a reason ends the connection: the server closes it, and the client lets it go.</summary>
        public static bool EndsConnection(long reason)
        {
            return reason < (int)Refusal.ServerFull;
        }

        /// <summary>
        /// A typed text as a room code — upper case, so a code is the same however it is typed
        /// — or "" when it cannot be one.
        /// </summary>
        public static string NormalizeCode(string typed)
        {
            string code = ServerRules.StripEdges(typed).ToUpperInvariant();
            if (code.Length != CodeLength)
            {
                return "";
            }

            foreach (char letter in code)
            {
                if (CodeLetters.IndexOf(letter) < 0)
                {
                    return "";
                }
            }

            return code;
        }

        /// <summary>A packet of a kind that carries nothing more: WELCOME, CREATE, LEAVE, START or QUICK.</summary>
        public byte[] EncodeBare(WireCodec.Kind kind)
        {
            return Wire.Header(kind).Data();
        }

        public byte[] EncodeHello(string displayName)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Hello);
            PutText(output, displayName);
            return output.Data();
        }

        public byte[] EncodeJoin(string code)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Join);
            PutText(output, code);
            return output.Data();
        }

        /// <summary>WATCH: the sender only watches the room's matches when on, else plays.</summary>
        public byte[] EncodeWatch(bool on)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Watch);
            output.PutU8(on ? 1 : 0);
            return output.Data();
        }

        public byte[] EncodeRefused(Refusal reason)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Refused);
            output.PutU8((int)reason);
            return output.Data();
        }

        /// <summary>PING or PONG, as the kind says, carrying a stamp.</summary>
        public byte[] EncodeStamp(WireCodec.Kind kind, long stamp)
        {
            WireCodec.Writer output = Wire.Header(kind);
            output.PutU32(stamp & 0xFFFFFFFF);
            return output.Data();
        }

        /// <summary>CHOICES: the match a host asks its room to play.</summary>
        public byte[] EncodeChoices(RoomChoices choices)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Choices);
            PutChoices(output, choices);
            return output.Data();
        }

        /// <summary>
        /// BEGIN: the seat the client's, -1 for a watcher's none; the room's choices; the
        /// match's hash, hex (WireCodec.MatchHash), its first WireCodec.HashBytes sent; and the
        /// digest of the sinking's timeline, hex (SinkTimeline.Digest), "" for a match with none.
        /// </summary>
        public byte[] EncodeBegin(long matchSeed, int seat, RoomChoices choices, string matchHash, string timelineDigest = "")
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Begin);
            output.PutU32(matchSeed & 0xFFFFFFFF);
            output.PutU8(seat >= 0 ? seat : NoSeat);
            PutChoices(output, choices);
            PutHex(output, matchHash, WireCodec.HashBytes);
            PutHex(output, timelineDigest, DigestBytes);
            return output.Data();
        }

        public byte[] EncodeRoster(RoomRoster roster)
        {
            WireCodec.Writer output = Wire.Header(WireCodec.Kind.Roster);
            PutText(output, roster.Code);
            output.PutU8(roster.Playing ? 1 : 0);
            output.PutU8(roster.Quick ? 1 : 0);
            output.PutU32(roster.StartsIn > 0 ? roster.StartsIn : 0);
            output.PutU8(roster.You >= 0 ? roster.You : Nobody);
            output.PutU8(roster.Players.Count);
            foreach (RoomRoster.Player player in roster.Players)
            {
                PutText(output, player.Name);
                output.PutU8((player.Host ? HostFlag : 0) | (player.Bot ? BotFlag : 0) | (player.Watching ? WatchFlag : 0));
            }

            PutChoices(output, roster.Choices);
            return output.Data();
        }

        /// <summary>
        /// The message bytes hold; null when they are not exactly one message of this protocol
        /// and match. INPUT and SNAPSHOT come back by kind alone: WireCodec reads what they
        /// carry.
        /// </summary>
        public Message? Decode(byte[] bytes)
        {
            int read = Wire.KindOf(bytes);
            if (read < 0)
            {
                return null;
            }

            WireCodec.Kind kind = (WireCodec.Kind)read;
            Message message = new Message(kind);
            WireCodec.Reader reader = Wire.Open(bytes, kind)!;
            switch (kind)
            {
                case WireCodec.Kind.Input:
                case WireCodec.Kind.Snapshot:
                    return message;
                case WireCodec.Kind.Hello:
                case WireCodec.Kind.Join:
                    message.Text = Text(reader);
                    break;
                case WireCodec.Kind.Refused:
                    message.Value = reader.Byte();
                    if (message.Value >= RefusalCount)
                    {
                        return null;
                    }

                    break;
                case WireCodec.Kind.Ping:
                case WireCodec.Kind.Pong:
                    message.Value = reader.U32();
                    break;
                case WireCodec.Kind.Watch:
                    message.Value = reader.Byte();
                    if (message.Value > 1)
                    {
                        return null;
                    }

                    break;
                case WireCodec.Kind.Begin:
                    {
                        message.Value = reader.U32();
                        int seat = reader.Byte();
                        message.Seat = seat == NoSeat ? -1 : seat;
                        RoomChoices choices = ReadChoices(reader);
                        message.Seats = choices.Seats;
                        message.Hash = WireCodec.HexEncode(reader.Bytes(WireCodec.HashBytes));
                        byte[] digest = reader.Bytes(DigestBytes);
                        int zeros = 0;
                        foreach (byte value in digest)
                        {
                            zeros += value == 0 ? 1 : 0;
                        }

                        if (zeros < DigestBytes)
                        {
                            message.Text = WireCodec.HexEncode(digest);
                        }

                        if (message.Seat >= message.Seats || message.Seats < 1 || choices.Crowd)
                        {
                            return null;
                        }

                        message.Choices = choices;
                        break;
                    }

                case WireCodec.Kind.Choices:
                    message.Choices = ReadChoices(reader);
                    break;

                case WireCodec.Kind.Timeline:
                    return null;
                case WireCodec.Kind.Roster:
                    message.Roster = ReadRoster(reader);
                    break;
            }

            return reader.Finished() ? message : null;
        }

        /// <summary>
        /// A text as UTF-8 behind its length: anything but printable ASCII goes as typed, for
        /// the other end to refuse rather than for this one to mangle.
        /// </summary>
        private static void PutText(WireCodec.Writer output, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            int length = SimMath.Min(bytes.Length, 0xFF);
            output.PutU8(length);
            byte[] kept = new byte[length];
            Array.Copy(bytes, kept, length);
            output.PutData(kept);
        }

        /// <summary>Hex as so many bytes, cut or padded with zeros to fit.</summary>
        private static void PutHex(WireCodec.Writer output, string hex, int count)
        {
            byte[] decoded = WireCodec.HexDecode(hex);
            byte[] bytes = new byte[count];
            Array.Copy(decoded, bytes, SimMath.Min(decoded.Length, count));
            output.PutData(bytes);
        }

        /// <summary>A RoomChoices: its four names, its seats in a byte, its flags in another.</summary>
        private static void PutChoices(WireCodec.Writer output, RoomChoices choices)
        {
            PutText(output, choices.Ship);
            PutText(output, choices.Scenario);
            PutText(output, choices.BotTier);
            PutText(output, choices.Time);
            output.PutU8(SimMath.Clamp(choices.Seats, 0, 0xFF));
            output.PutU8((choices.Fast ? FastFlag : 0) | (choices.Bonuses ? BonusesFlag : 0) | (choices.Crowd ? CrowdFlag : 0));
        }

        /// <summary>A RoomChoices, its names RoomChoices.NameLength at most and no flag unknown; anything else breaks the packet.</summary>
        private static RoomChoices ReadChoices(WireCodec.Reader reader)
        {
            RoomChoices choices = new RoomChoices
            {
                Ship = Text(reader),
                Scenario = Text(reader),
                BotTier = Text(reader),
                Time = Text(reader),
                Seats = reader.Byte(),
            };
            int flags = reader.Byte();
            int longest = SimMath.Max(
                SimMath.Max(choices.Ship.Length, choices.Scenario.Length), SimMath.Max(choices.BotTier.Length, choices.Time.Length));
            if (longest > RoomChoices.NameLength || (flags & ~(FastFlag | BonusesFlag | CrowdFlag)) != 0)
            {
                reader.Ok = false;
            }

            choices.Fast = (flags & FastFlag) != 0;
            choices.Bonuses = (flags & BonusesFlag) != 0;
            choices.Crowd = (flags & CrowdFlag) != 0;
            return choices;
        }

        /// <summary>A length-prefixed run of printable ASCII; anything else breaks the packet.</summary>
        private static string Text(WireCodec.Reader reader)
        {
            byte[] ascii = reader.Bytes(reader.Byte());
            foreach (byte code in ascii)
            {
                if (code < FirstPrintable || code > LastPrintable)
                {
                    reader.Ok = false;
                    return "";
                }
            }

            return Encoding.ASCII.GetString(ascii);
        }

        /// <summary>
        /// A roster, its code one a room may have, its You one of its players or nobody, and its
        /// choices no crowd; anything else breaks the packet.
        /// </summary>
        private static RoomRoster ReadRoster(WireCodec.Reader reader)
        {
            RoomRoster roster = new RoomRoster();
            roster.Code = Text(reader);
            roster.Playing = reader.Byte() != 0;
            int quick = reader.Byte();
            roster.Quick = quick == 1;
            roster.StartsIn = reader.U32();
            if (quick > 1 || (roster.StartsIn > 0 && !roster.Quick))
            {
                reader.Ok = false;
            }

            int you = reader.Byte();
            roster.You = you == Nobody ? -1 : you;
            int count = reader.Byte();
            for (int index = 0; index < count; index++)
            {
                string playerName = Text(reader);
                int flags = reader.Byte();
                roster.Players.Add(new RoomRoster.Player(
                    playerName, (flags & HostFlag) != 0, (flags & BotFlag) != 0, (flags & WatchFlag) != 0));
            }

            roster.Choices = ReadChoices(reader);
            if (NormalizeCode(roster.Code) != roster.Code || roster.You >= roster.Players.Count || roster.Choices.Crowd)
            {
                reader.Ok = false;
            }

            return roster;
        }
    }
}

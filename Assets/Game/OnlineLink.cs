using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core.Net;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where a person playing online goes, and as whom (SH12), the Godot game's OnlineLink: a
    /// server's address, a room to create, a code to join or a quick game, and a display name.
    /// It comes from the flags --connect=ws://HOST:PORT, --create or --room=CODE, and --name
    /// (MatchArguments), or from what the player chose on the Online screen (FromMenu). All of
    /// it is hostile input: a code must be code letters, a name one the server takes, and a
    /// server a ws:// or wss:// address with a plain host, a port and a path. Whatever is wrong
    /// is a problem to show the player, never a connection made.
    ///
    /// Not ported: a browser page's address (from_page, invite), there being no web build.
    /// </summary>
    public sealed class OnlineLink
    {
        /// <summary>The longest server address read at all.</summary>
        public const int MaxUrl = 256;

        /// <summary>A host's characters besides letters and digits: names and IPv4 addresses only.</summary>
        public const string HostPunctuation = ".-";

        /// <summary>A DNS name's longest, and its labels'.</summary>
        public const int MaxHost = 253;
        public const int MaxLabel = 63;

        /// <summary>A path's characters besides letters and digits.</summary>
        public const string PathPunctuation = "/._~-";

        /// <summary>Whether this launch asks to play online at all.</summary>
        public bool Wanted;

        public string ServerUrl = "";
        public bool Create;

        /// <summary>Whether to play a quick game with whoever else is asking for one: no room named.</summary>
        public bool Quick;

        /// <summary>The room to join, upper case; "" when creating one or playing a quick game.</summary>
        public string Room = "";
        public string PlayerName = "";

        /// <summary>
        /// Whether a name was given at all, taken or not: a launch that gives none plays under
        /// the name remembered, and one whose name is refused (#377) says so rather than
        /// playing under the remembered one.
        /// </summary>
        public bool NameGiven;

        /// <summary>What is wrong with the link, for the player, in the language in use: empty when it can be played.</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>The link the flags make: wanted once --connect names a server.</summary>
        public static OnlineLink FromArgs(MatchArguments args, ServerRules rules)
        {
            OnlineLink link = new OnlineLink { Wanted = args.Connect.Length != 0 };
            if (link.Wanted)
            {
                link.Check(args.Connect, args.CreateRoom, args.Room, args.Name, rules);
            }

            return link;
        }

        /// <summary>
        /// The link the Online screen makes of what the player chose: creating a room, or
        /// joining a code's — or a quick game, the code ignored — on a server under a name.
        /// </summary>
        public static OnlineLink FromMenu(string server, bool creating, string code, string displayName, ServerRules rules, bool quick = false)
        {
            OnlineLink link = new OnlineLink { Wanted = true, Quick = quick && !creating };
            string joining = creating || link.Quick ? "" : code;
            link.Check(server, creating, joining, displayName, rules);
            return link;
        }

        /// <summary>The server played on unless a launch names one: the rules' default_server_url when it is a server's address, else this machine's own.</summary>
        public static string FirstServer(ServerRules rules)
        {
            return IsServerUrl(rules.DefaultServerUrl) ? rules.DefaultServerUrl : OwnServer(rules);
        }

        /// <summary>
        /// The server the Online screen offers first: this machine's own (`make serve`). The
        /// data's default_server_url is the Godot game's deployment, which speaks another wire,
        /// so it is not offered until this game has a deployment of its own.
        /// </summary>
        public static string OwnServer(ServerRules rules)
        {
            return "ws://127.0.0.1:" + rules.Port.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>What a display name may be, as the player is told it: ServerRules.CleanName's rule.</summary>
        public static string NameRule(ServerRules rules)
        {
            List<string> marks = new List<string>();
            foreach (char mark in ServerRules.NamePunctuation.Trim())
            {
                marks.Add(mark.ToString());
            }

            return Language.F("1 to %d letters A-Z without accents, digits, spaces or %s", rules.NameLength, string.Join(" ", marks));
        }

        /// <summary>
        /// Whether a URL is a server this reaches: ws:// or wss:// in lower case, a host IsHost
        /// takes, an optional port and an optional plain path — nothing else, at most MaxUrl
        /// characters.
        /// </summary>
        public static bool IsServerUrl(string url)
        {
            if (url.Length > MaxUrl)
            {
                return false;
            }

            string rest;
            if (url.StartsWith("ws://", System.StringComparison.Ordinal))
            {
                rest = url.Substring(5);
            }
            else if (url.StartsWith("wss://", System.StringComparison.Ordinal))
            {
                rest = url.Substring(6);
            }
            else
            {
                return false;
            }

            int slash = rest.IndexOf('/');
            string authority = slash < 0 ? rest : rest.Substring(0, slash);
            string path = slash < 0 ? "" : rest.Substring(slash);
            string[] parts = authority.Split(':');
            if (parts.Length > 2 || !IsHost(parts[0]) || !IsPath(path))
            {
                return false;
            }

            if (parts.Length == 2)
            {
                string port = parts[1];
                if (port.Length > 5 || !IsInt(port))
                {
                    return false;
                }

                int number = int.Parse(port, CultureInfo.InvariantCulture);
                if (number < 1 || number > 0xFFFF)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Whether a host is a DNS name — labels of letters, digits and inner hyphens — or an
        /// IPv4 address of four decimal parts. A name whose last label is a number, decimal or
        /// 0x, is read as an address in some form: it must be the plain one.
        /// </summary>
        public static bool IsHost(string host)
        {
            if (host.Length == 0 || host.Length > MaxHost || !Only(host, HostPunctuation))
            {
                return false;
            }

            string[] labels = host.Split('.');
            foreach (string label in labels)
            {
                if (label.Length == 0 || label.Length > MaxLabel || label.StartsWith("-", System.StringComparison.Ordinal) || label.EndsWith("-", System.StringComparison.Ordinal))
                {
                    return false;
                }
            }

            string last = labels[labels.Length - 1].ToLowerInvariant();
            if (!IsInt(last) && !last.StartsWith("0x", System.StringComparison.Ordinal))
            {
                return true;
            }

            if (labels.Length != 4)
            {
                return false;
            }

            foreach (string part in labels)
            {
                if (!IsInt(part) || part.Length > 3 || (part.Length > 1 && part[0] == '0') || int.Parse(part, CultureInfo.InvariantCulture) > 255)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a path is empty or a plain one: PathPunctuation besides letters and digits, and no "." or ".." segment.</summary>
        public static bool IsPath(string path)
        {
            if (!Only(path, PathPunctuation))
            {
                return false;
            }

            foreach (string segment in path.Split('/'))
            {
                if (segment == "." || segment == "..")
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a text is a whole number written in decimal digits alone.</summary>
        private static bool IsInt(string text)
        {
            if (text.Length == 0)
            {
                return false;
            }

            foreach (char digit in text)
            {
                if (digit < '0' || digit > '9')
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a text holds ASCII letters and digits and the punctuation alone.</summary>
        private static bool Only(string text, string punctuation)
        {
            foreach (char letter in text)
            {
                bool alphanumeric = (letter >= '0' && letter <= '9') || (letter >= 'A' && letter <= 'Z') || (letter >= 'a' && letter <= 'z');
                if (!alphanumeric && punctuation.IndexOf(letter) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Takes up a link's parts, each checked, its problems noted.</summary>
        private void Check(string server, bool creating, string code, string displayName, ServerRules rules)
        {
            if (IsServerUrl(server))
            {
                ServerUrl = server;
            }
            else
            {
                Problems.Add(Language.T("The server must be a ws:// or wss:// address."));
            }

            Create = creating;
            if (creating && code.Length != 0)
            {
                Problems.Add(Language.T("Create a room or join one, not both."));
            }
            else if (!creating && !Quick)
            {
                Room = RoomCodec.NormalizeCode(code);
                if (code.Length == 0)
                {
                    Problems.Add(Language.T("Name a room to join, or create one."));
                }
                else if (Room.Length == 0)
                {
                    Problems.Add(Language.F("A room code is %d letters, as the room's host sees it.", RoomCodec.CodeLength));
                }
            }

            NameGiven = ServerRules.StripEdges(displayName).Length != 0;
            PlayerName = rules.CleanName(displayName);
            if (PlayerName.Length == 0)
            {
                Problems.Add(Language.F("A name is %s.", NameRule(rules)));
            }
        }
    }
}

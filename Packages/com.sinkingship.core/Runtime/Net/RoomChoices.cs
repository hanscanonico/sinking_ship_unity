using System;
using System.Collections.Generic;
using System.Globalization;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A room's match as its host chose it, or a quick game's (the Rust port's ADR 0118, its
    /// second amendment: protocol 14): the online part of MatchChoices — the seed is the
    /// server's, watching each member's own say, no hit — and the time of day it is drawn in,
    /// which only travels: each end draws it, and no hash knows it. The server holds a room's
    /// (Room.Choices), sends them in every ROSTER and BEGIN, and builds its match of them; each
    /// client builds the same match of BEGIN's and holds it to BEGIN's match hash. A host's
    /// CHOICES are hostile input, checked by the server's RoomOffer; every name here is looked
    /// up in a list, never made a path.
    /// </summary>
    public sealed class RoomChoices
    {
        /// <summary>The longest name a choice travels with.</summary>
        public const int NameLength = 32;

        /// <summary>The times of day a room may be drawn in, by the drawing's codes (Dusk.Codes; a test holds them alike).</summary>
        public static readonly string[] Times = { "afternoon", "dusk" };

        /// <summary>A ship of the fleet by name; "" for the scenario's, else the match rules' own.</summary>
        public string Ship = "";

        /// <summary>One of her scenarios by name; "" for her open sea.</summary>
        public string Scenario = "";

        /// <summary>A bot tier by name; "" for the match rules'.</summary>
        public string BotTier = "";

        /// <summary>The match's seats, bots on those nobody plays; 0 for as near the match rules' as she takes.</summary>
        public int Seats;

        /// <summary>Her sinking on the match data's fast_clock.</summary>
        public bool Fast;

        /// <summary>Whether bonuses come aboard.</summary>
        public bool Bonuses = true;

        /// <summary>
        /// The Rust port's crowd (its ADR 0006), whose flag the wire keeps: this game has none,
        /// so a host asking for one is refused and a ROSTER or BEGIN naming one breaks.
        /// </summary>
        public bool Crowd;

        /// <summary>The time of day it is drawn in, one of Times.</summary>
        public string Time = Times[0];

        /// <summary>Whether a name is one a choice may carry: short, and letters, digits, _ and - alone.</summary>
        public static bool IsName(string name)
        {
            if (name.Length == 0 || name.Length > NameLength)
            {
                return false;
            }

            foreach (char glyph in name)
            {
                bool plain = (glyph >= 'a' && glyph <= 'z') || (glyph >= 'A' && glyph <= 'Z') || (glyph >= '0' && glyph <= '9')
                    || glyph == '_' || glyph == '-';
                if (!plain)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A player's choices as a host asks for them, to be drawn at a time of day (a code of Times).</summary>
        public static RoomChoices Of(MatchChoices choices, string timeOfDay)
        {
            return new RoomChoices
            {
                Ship = choices.Ship,
                Scenario = choices.Scenario,
                BotTier = choices.BotTier,
                Seats = choices.Seats,
                Fast = choices.Fast,
                Bonuses = choices.Bonuses,
                Time = timeOfDay,
            };
        }

        /// <summary>A room's until its host chooses, and a quick game's but for its ship: the server's pace, bonuses and time of day.</summary>
        public static RoomChoices Standard(ServerRules serverRules)
        {
            return new RoomChoices
            {
                Fast = serverRules.Fast,
                Bonuses = serverRules.Bonuses,
                Time = serverRules.TimeOfDay,
            };
        }

        public RoomChoices Copy()
        {
            return (RoomChoices)MemberwiseClone();
        }

        /// <summary>Whether these are the same choices as others, choice for choice.</summary>
        public bool Same(RoomChoices other)
        {
            return Ship == other.Ship && Scenario == other.Scenario && BotTier == other.BotTier && Seats == other.Seats
                && Fast == other.Fast && Bonuses == other.Bonuses && Crowd == other.Crowd && Time == other.Time;
        }

        /// <summary>
        /// The MatchChoices they make with a seed, over choices whose ships and scenarios, read
        /// once, every match made over them shares: nobody watching, no hit.
        /// </summary>
        public MatchChoices Choices(MatchChoices over, long matchSeed)
        {
            MatchChoices made = over.WithSeed(matchSeed.ToString(CultureInfo.InvariantCulture));
            made.Ship = Ship;
            made.Scenario = Scenario;
            made.BotTier = BotTier;
            made.Seats = Seats;
            made.Fast = Fast;
            made.Bonuses = Bonuses;
            made.Watch = false;
            made.Hit = "";
            return made;
        }

        /// <summary>
        /// The match they make with a seed, as the offline menu makes it — the server's and each
        /// client's alike, a client holding its own to BEGIN's match hash —; null, and why, where
        /// they make none: a name no name, a time of day there is none of, or a match the data
        /// has no such of.
        /// </summary>
        public MatchConfig? Config(MatchRules matchRules, MatchChoices over, long matchSeed, out string why)
        {
            foreach (string name in new[] { Ship, Scenario, BotTier })
            {
                if (name.Length != 0 && !IsName(name))
                {
                    why = "no name: " + name;
                    return null;
                }
            }

            if (Array.IndexOf(Times, Time) < 0)
            {
                why = "no time of day called " + Time;
                return null;
            }

            if (Crowd)
            {
                why = "a crowd plays in no match of this game's";
                return null;
            }

            MatchChoices made = Choices(over, matchSeed);
            MatchConfig? config = made.Config(matchRules);
            if (config == null)
            {
                why = string.Join("; ", made.Problems(matchRules));
                return null;
            }

            why = "";
            return config;
        }

        /// <summary>For the server's log: "ship steamer · 8 seats · paced · bonuses on · normal bots · afternoon".</summary>
        public string Described()
        {
            return "ship " + Ship + (Scenario.Length != 0 ? " · " + Scenario : "")
                + " · " + Seats.ToString(CultureInfo.InvariantCulture) + " seats · " + (Fast ? "fast" : "paced")
                + " · bonuses " + (Bonuses ? "on" : "off") + " · " + BotTier + " bots · " + Time;
        }

        /// <summary>Every choice by name, in the order the wire carries them: for a test's message.</summary>
        public override string ToString()
        {
            List<string> told = new List<string>
            {
                "ship=" + Ship, "scenario=" + Scenario, "bot_tier=" + BotTier, "time=" + Time,
                "seats=" + Seats.ToString(CultureInfo.InvariantCulture), "fast=" + (Fast ? "1" : "0"),
                "bonuses=" + (Bonuses ? "1" : "0"), "crowd=" + (Crowd ? "1" : "0"),
            };
            return string.Join(" ", told);
        }
    }
}

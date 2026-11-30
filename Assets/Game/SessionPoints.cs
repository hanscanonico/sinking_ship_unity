using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Game
{
    /// <summary>
    /// What each place in a match is worth to the session's tally (SessionTally), from
    /// Data/match/session_points.json (the Godot game's SessionPoints). Only the results read
    /// it: no match, digest, transcript or replay does (D4, D5).
    /// </summary>
    public sealed class SessionPoints
    {
        public const string File = "match/session_points.json";

        /// <summary>Points by place, 1st first, for a match of as many seats as it has entries.</summary>
        public readonly int[] ByPlace;

        public SessionPoints(int[] byPlace)
        {
            ByPlace = byPlace;
        }

        /// <summary>The table in a data folder.</summary>
        public static SessionPoints Load(string dataRoot)
        {
            JsonValue read = Json.Parse(System.IO.File.ReadAllText(Path.Combine(dataRoot, File)));
            JsonValue? places = read.Field("by_place");
            List<int> byPlace = new List<int>();
            if (places != null)
            {
                foreach (JsonValue place in places.Items)
                {
                    byPlace.Add((int)place.Number);
                }
            }

            return new SessionPoints(byPlace.ToArray());
        }

        /// <summary>
        /// What a place of a match of so many seats is worth. A match of other than the table's
        /// seats spreads its places over the table, 1st always worth its first entry and last
        /// its last: 1st of 4 is worth 10, 2nd 5, 3rd 2 and 4th nothing on the default table. A
        /// seat never placed (0) is worth nothing.
        /// </summary>
        public int ForPlace(int place, int seats)
        {
            if (ByPlace.Length == 0 || place < 1 || place > seats)
            {
                return 0;
            }

            if (seats == 1)
            {
                return ByPlace[0];
            }

            int last = ByPlace.Length - 1;

            // Godot's roundi: halves away from zero.
            return ByPlace[(int)Math.Round((double)((place - 1) * last) / (seats - 1), MidpointRounding.AwayFromZero)];
        }

        /// <summary>What is wrong with the table, if anything.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (ByPlace.Length == 0)
            {
                found.Add("session: by_place needs at least one place");
            }

            for (int at = 0; at < ByPlace.Length; at++)
            {
                if (ByPlace[at] < 0)
                {
                    found.Add("session: by_place must not be negative");
                    break;
                }

                if (at > 0 && ByPlace[at] > ByPlace[at - 1])
                {
                    found.Add("session: a place must not be worth more than the one above it");
                    break;
                }
            }

            return found;
        }
    }
}

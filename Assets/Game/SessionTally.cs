using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Points by place summed over a session of matches against bots (the Godot game's
    /// SessionTally): one match and the rematches pressed after it with the same seats. Going
    /// back to the menu, or a match of another seat count, starts a new session. Fed from a
    /// live match's MatchStats as its results first show — never from a replay — and read by
    /// the results alone: it never enters the sim, its digest, transcripts or replays (D4, D5).
    /// </summary>
    public sealed class SessionTally
    {
        /// <summary>A name's standing in the session: 1 for the most points; names level on points share a rank (1, 1, 3).</summary>
        public sealed class Line
        {
            public readonly string Name;
            public readonly int Points;
            public readonly int Rank;

            public Line(string name, int points, int rank)
            {
                Name = name;
                Points = points;
                Rank = rank;
            }
        }

        /// <summary>The session's table's headings, and its title: which match of the session this is; in the language in use.</summary>
        public static readonly string[] Headings = { "Rank", "Seat", "Points" };

        public static string[] Headed()
        {
            return new[] { Language.T(Headings[0]), Language.T(Headings[1]), Language.T(Headings[2]) };
        }

        public static string Title(int matches)
        {
            return Language.F("Session · match %d", matches);
        }

        public readonly SessionPoints Points;

        /// <summary>The matches counted this session.</summary>
        public int Matches { get; private set; }

        private int _seats;

        /// <summary>Each name's points this session, and the names in the order first counted: a tie on points stands in that order.</summary>
        private readonly Dictionary<string, int> _totals = new Dictionary<string, int>();
        private readonly List<string> _names = new List<string>();

        public SessionTally(SessionPoints points)
        {
            Points = points;
        }

        /// <summary>A match of so many seats is starting: a rematch of the last one carries the session on, as long as its seats are the same; anything else starts a new one.</summary>
        public void Begin(int seats, bool rematch)
        {
            if (!rematch || seats != _seats)
            {
                Reset();
            }

            _seats = seats;
        }

        public void Reset()
        {
            Matches = 0;
            _seats = 0;
            _totals.Clear();
            _names.Clear();
        }

        /// <summary>Adds a match's places, once it has ended, to the names its seats go by. A match of another seat count than the session's starts a new session.</summary>
        public void Count(MatchStats stats, IReadOnlyList<string> names)
        {
            if (!stats.Ended)
            {
                return;
            }

            int seats = stats.Seats.Count;
            if (seats != _seats)
            {
                Reset();
                _seats = seats;
            }

            Matches++;
            foreach (MatchStats.SeatStats line in stats.Seats)
            {
                string name = names[line.Seat];
                if (!_totals.ContainsKey(name))
                {
                    _totals[name] = 0;
                    _names.Add(name);
                }

                _totals[name] += Points.ForPlace(line.Place, seats);
            }
        }

        /// <summary>Every name counted, most points first.</summary>
        public List<Line> Standings()
        {
            List<string> ordered = new List<string>(_names);
            ordered.Sort((a, b) => _totals[a] != _totals[b] ? _totals[b].CompareTo(_totals[a]) : _names.IndexOf(a).CompareTo(_names.IndexOf(b)));
            List<Line> lines = new List<Line>();
            for (int at = 0; at < ordered.Count; at++)
            {
                string name = ordered[at];
                int rank = at + 1;
                if (at > 0 && _totals[name] == lines[at - 1].Points)
                {
                    rank = lines[at - 1].Rank;
                }

                lines.Add(new Line(name, _totals[name], rank));
            }

            return lines;
        }
    }
}

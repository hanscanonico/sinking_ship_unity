using System.Collections.Generic;

namespace SinkingShip.Crowd
{
    /// <summary>A room's last window, as its thread saw it; or every room's, summed for a report.</summary>
    public sealed class RoomSeen
    {
        public int Connected;
        public int Playing;

        /// <summary>Host ticks a second over the window, one for each playing player.</summary>
        public List<double> Rates = new List<double>();

        /// <summary>The longest wall time between two newer snapshots, ms.</summary>
        public double StallMs;

        /// <summary>The most ticks a player's client re-simulated a beat, on the mean.</summary>
        public double ResimMean;

        /// <summary>The longest beat of the room's clients, ms: past 33 the crowd, not the server, is slow.</summary>
        public double StepMs;
        public int Ended;
        public SortedDictionary<string, int> Refused = new SortedDictionary<string, int>();
        public SortedDictionary<string, int> Closed = new SortedDictionary<string, int>();

        public RoomSeen Copy()
        {
            RoomSeen copy = (RoomSeen)MemberwiseClone();
            copy.Rates = new List<double>(Rates);
            copy.Refused = new SortedDictionary<string, int>(Refused);
            copy.Closed = new SortedDictionary<string, int>(Closed);
            return copy;
        }

        /// <summary>Another room's window added in.</summary>
        public void Add(RoomSeen other)
        {
            Connected += other.Connected;
            Playing += other.Playing;
            Rates.AddRange(other.Rates);
            StallMs = System.Math.Max(StallMs, other.StallMs);
            ResimMean = System.Math.Max(ResimMean, other.ResimMean);
            StepMs = System.Math.Max(StepMs, other.StepMs);
            Ended += other.Ended;
            Count(Refused, other.Refused);
            Count(Closed, other.Closed);
        }

        private static void Count(SortedDictionary<string, int> into, SortedDictionary<string, int> from)
        {
            foreach (KeyValuePair<string, int> each in from)
            {
                into.TryGetValue(each.Key, out int held);
                into[each.Key] = held + each.Value;
            }
        }
    }
}

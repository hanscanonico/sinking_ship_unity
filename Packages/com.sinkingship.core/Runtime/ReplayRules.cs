using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// How a replay is played back (Data/match/replay.json): the numbers the timeline and
    /// the viewer tune by. No match reads them, so a match's data hash leaves them out: a
    /// replay stays playable whatever they become.
    /// </summary>
    public sealed class ReplayRules
    {
        /// <summary>The replay rules, under the Data folder.</summary>
        public const string DefaultPath = "match/replay.json";

        /// <summary>
        /// Ticks between the snapshots a timeline keeps to seek from (ReplayTimeline). Fewer
        /// ticks seek faster and keep more: a snapshot every 60 ticks of an 8-seat match is
        /// about a kilobyte a second of match.
        /// </summary>
        public int KeyframeEvery = 60;

        /// <summary>
        /// How many saved replays are kept: the newest so many, the rest pruned as one is
        /// saved (ReplayRecorder).
        /// </summary>
        public int KeepNewest = 20;

        /// <summary>
        /// The speeds a replay is watched at, slowest first, as multiples of match time
        /// (ReplayClock); the viewer starts at 1×.
        /// </summary>
        public double[] Speeds = { 0.25, 0.5, 1.0, 2.0, 4.0, 8.0 };

        public static ReplayRules LoadDefault(string dataRoot)
        {
            string file = Path.Combine(dataRoot, DefaultPath);
            return RulesLoaders.ReadReplayRules(Json.Parse(File.ReadAllText(file)), DefaultPath);
        }
    }
}

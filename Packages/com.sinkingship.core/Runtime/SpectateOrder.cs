using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Whose eyes the view is in (D13, the single picker): the local seat's while it is
    /// dry; once it is out, the best-placed dry seat's by MatchStats, until Q / E or the
    /// d-pad cycles to another, which it keeps until that one is out too. Who is dry is
    /// the snapshot's to say (D5). A watcher's (no local seat, -1) has no eyes of its own:
    /// it starts in the best-placed dry seat's and keeps to whichever seat it is in — never
    /// jumping to another as the standings change — until that one is out, or Q / E moves it.
    /// </summary>
    public sealed class SpectateOrder
    {
        private readonly int _local;
        private readonly MatchStats _stats;

        /// <summary>The seat cycled to, or -1 to follow the best-placed.</summary>
        private int _picked = -1;

        /// <summary>Whose eyes were last chosen, held once nobody is dry.</summary>
        private int _following;

        public SpectateOrder(int localSeat, MatchStats stats)
        {
            _local = localSeat;
            _stats = stats;
            _following = localSeat;
        }

        /// <summary>The seat whose eyes to look through in a snapshot.</summary>
        public int Target(Dictionary<string, object> snapshot)
        {
            List<int> dry = Dry(snapshot);
            if (dry.Contains(_local))
            {
                _following = _local;
            }
            else if (dry.Contains(_picked))
            {
                _following = _picked;
            }
            else
            {
                _picked = -1;
                if (dry.Count != 0)
                {
                    _following = _stats.BestOf(dry);

                    // A watcher keeps to the seat it was put in, as if it had picked it.
                    if (_local < 0)
                    {
                        _picked = _following;
                    }
                }
            }

            return _following;
        }

        /// <summary>
        /// Moves to the next dry seat by seat id (step 1) or the previous (-1);
        /// nothing while the local seat is still dry.
        /// </summary>
        public void Cycle(Dictionary<string, object> snapshot, int step)
        {
            List<int> dry = Dry(snapshot);
            if (dry.Count == 0 || dry.Contains(_local))
            {
                return;
            }

            int at = dry.IndexOf(Target(snapshot));
            _picked = dry[SimMath.PosMod(at + step, dry.Count)];
        }

        /// <summary>
        /// The seat a step on from a seat round every one of so many seats,
        /// out or not: a replay's cycling (R5), where the snapshot keeps every seat where it
        /// ended and any pair of eyes may be looked through.
        /// </summary>
        public static int Every(int seat, int step, int count)
        {
            return SimMath.PosMod(seat + step, count);
        }

        private static List<int> Dry(Dictionary<string, object> snapshot)
        {
            List<int> dry = new List<int>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["seats"])
            {
                if (!(bool)entry["out"])
                {
                    dry.Add((int)entry["seat"]);
                }
            }

            return dry;
        }
    }
}

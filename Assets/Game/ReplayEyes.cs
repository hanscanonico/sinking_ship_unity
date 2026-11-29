using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Whose eyes a replay is seen through: the seat chosen — the recorded player's at first,
    /// then whichever Q / E cycles to, at any moment, as nobody plays — while that seat is in
    /// the match as the replay stands; once it is out, the best-placed seat still in, as a live
    /// match's view moves on. Sought back before it went out, the view is the chosen seat's
    /// again. The Godot game's ReplayEyes.
    /// </summary>
    public sealed class ReplayEyes
    {
        private int _chosen;
        private MatchStats _stats;

        public ReplayEyes(int chosen, MatchStats stats)
        {
            _chosen = chosen;
            _stats = stats;
        }

        /// <summary>The seat chosen, in or out.</summary>
        public int Chosen => _chosen;

        /// <summary>The stats it ranks the seats still in by: a seek's, which counts the match again.</summary>
        public MatchStats Stats
        {
            get => _stats;
            set => _stats = value;
        }

        /// <summary>The seat whose eyes to look through in a snapshot; -1 for none still in.</summary>
        public int Target(Dictionary<string, object> snapshot)
        {
            List<int> dry = Dry(snapshot);
            if (dry.Contains(_chosen))
            {
                return _chosen;
            }

            return dry.Count == 0 ? -1 : _stats.BestOf(dry);
        }

        /// <summary>Moves to the next seat still in by seat id (step 1) or the previous (-1), and chooses it.</summary>
        public void Cycle(Dictionary<string, object> snapshot, int step)
        {
            List<int> dry = Dry(snapshot);
            if (dry.Count == 0)
            {
                return;
            }

            int at = dry.IndexOf(Target(snapshot));
            _chosen = dry[SimMath.PosMod(at + step, dry.Count)];
        }

        private static List<int> Dry(Dictionary<string, object> snapshot)
        {
            List<int> dry = new List<int>();
            if (!snapshot.ContainsKey("seats"))
            {
                return dry;
            }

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

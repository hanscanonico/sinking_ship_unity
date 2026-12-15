using System.Collections.Generic;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The win as told, watched tick by tick over a whole match (the Rust game's soak checks of
    /// its ADR 0107, watched as its ADR 0140's watcher does): fed the runner after each step,
    /// it finds a match of several seats left with one seat in and not won, a result changed
    /// after the win — its winner, or any seat's place —, and a match over after its win with
    /// its winner still in before her sinking is. What it finds, one line each, in Findings.
    /// </summary>
    public sealed class WinWatch
    {
        public readonly List<string> Findings = new List<string>();

        /// <summary>The tick the match was won on, or -1 before it; and its winner and every seat's place then.</summary>
        public int WonAt = -1;
        private int _winner = -1;
        private int[] _places = new int[0];

        /// <summary>Whether play went on past the win: the match stepped once it was won.</summary>
        public bool PlayedOn;

        /// <summary>Looks at the match as its last step left it.</summary>
        public void Watch(MatchRunner runner)
        {
            MatchState state = runner.Sim.State;
            int tick = state.Tick - 1;
            if (state.Seats.Count > 1 && state.Remaining() == 1 && !state.Decided())
            {
                Findings.Add(tick + ": one seat left of " + state.Seats.Count + " and not won");
            }

            if (WonAt == -1)
            {
                if (state.Winner() != -1)
                {
                    WonAt = tick;
                    _winner = state.Winner();
                    _places = Places(state);
                }

                return;
            }

            PlayedOn |= tick > WonAt;
            if (state.Winner() != _winner)
            {
                Findings.Add(tick + ": won by seat " + _winner + " at " + WonAt + ", now " + state.Winner());
            }

            int[] places = Places(state);
            for (int seat = 0; seat < places.Length; seat++)
            {
                if (places[seat] != _places[seat])
                {
                    Findings.Add(tick + ": seat " + seat + " placed " + _places[seat] + " at the win, now " + places[seat]);
                }
            }

            if (runner.IsOver() && !state.Seats[_winner].IsOut() && state.Tick <= runner.Sim.Schedule.EndTick())
            {
                Findings.Add(tick + ": over with its winner in before her sinking is");
            }
        }

        private static int[] Places(MatchState state)
        {
            int[] places = new int[state.Seats.Count];
            for (int seat = 0; seat < places.Length; seat++)
            {
                places[seat] = state.Seats[seat].Place;
            }

            return places;
        }
    }
}

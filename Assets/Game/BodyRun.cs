using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What of her body one worker draws (ShipDrawing.Body): a run of her decks; her deckheads'
    /// beams and cornices and her stairs; a run of her blockers; her ladders and her hull —
    /// each in Body's order, so the runs of a large ship shared out between workers, each drawn
    /// into builders of its own and appended in turn, are the faces one builder draws, in the
    /// same order, to the bit (Bodywork). Most of a Titanic's load was her body drawn on one
    /// worker (#312).
    /// </summary>
    public sealed class BodyRun
    {
        /// <summary>Her decks drawn, from and short of, by their number in her layout.</summary>
        public int PlatformsFrom;
        public int PlatformsTo = int.MaxValue;

        /// <summary>Whether her deckheads' beams and cornices and her stairs are drawn.</summary>
        public bool Beams = true;

        /// <summary>Her blockers drawn, from and short of, by their number in her layout.</summary>
        public int BlockersFrom;
        public int BlockersTo = int.MaxValue;

        /// <summary>Whether her ladders and her hull are drawn.</summary>
        public bool Hull = true;

        /// <summary>All of her body, as one builder draws it.</summary>
        public static readonly BodyRun Whole = new BodyRun();

        /// <summary>How many of her decks, and of her blockers, a run of them holds at the most.</summary>
        public const int DecksARun = 480;
        public const int BlockersARun = 1500;

        /// <summary>
        /// Her body in runs, in Body's order: runs of so many decks at the most (DecksARun), her
        /// beams and stairs, runs of so many blockers (BlockersARun), her ladders and hull; a
        /// ship with no more blockers than one run holds is drawn whole, a worker's setting up of
        /// her shell and rooms dearer than what sharing her out would save.
        /// </summary>
        public static List<BodyRun> Of(ShipLayout layout, int decksARun = DecksARun, int blockersARun = BlockersARun)
        {
            List<BodyRun> runs = new List<BodyRun>();
            if (layout.Blockers.Count <= blockersARun)
            {
                runs.Add(Whole);
                return runs;
            }

            int decks = layout.Platforms.Count;
            int deckRuns = Math.Max(1, (decks + decksARun - 1) / decksARun);
            for (int run = 0; run < deckRuns; run++)
            {
                runs.Add(new BodyRun { PlatformsFrom = decks * run / deckRuns, PlatformsTo = decks * (run + 1) / deckRuns, Beams = false, BlockersTo = 0, Hull = false });
            }

            runs.Add(new BodyRun { PlatformsTo = 0, BlockersTo = 0, Hull = false });
            int blockers = layout.Blockers.Count;
            int blockerRuns = (blockers + blockersARun - 1) / blockersARun;
            for (int run = 0; run < blockerRuns; run++)
            {
                runs.Add(new BodyRun { PlatformsTo = 0, Beams = false, BlockersFrom = blockers * run / blockerRuns, BlockersTo = blockers * (run + 1) / blockerRuns, Hull = false });
            }

            runs.Add(new BodyRun { PlatformsTo = 0, Beams = false, BlockersTo = 0 });
            return runs;
        }
    }
}

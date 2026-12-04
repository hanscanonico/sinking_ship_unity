using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What of her body one worker draws at a time (ShipDrawing.Body): a run of her decks; the
    /// beams under a run of her rooms' deckheads, or their cornices; her stairs; a run of her
    /// blockers; her ladders, a stretch of her shell's lofts, or her stern and her deck plating
    /// — each in Body's order, so the runs of a large ship shared out between workers, each
    /// drawn into builders of its own and appended in turn, are the faces one builder draws, in
    /// the same order, to the bit (Bodywork). Most of a Titanic's load was her body drawn on one
    /// worker (#312), and then on a dozen in runs, one of them as dear as a few others together.
    /// </summary>
    public sealed class BodyRun
    {
        /// <summary>Her decks drawn, from and short of, by their number in her layout.</summary>
        public int PlatformsFrom;
        public int PlatformsTo = int.MaxValue;

        /// <summary>The rooms whose deckheads' beams are drawn, from and short of, by their number in her layout (DeckheadBeams).</summary>
        public int BeamsFrom;
        public int BeamsTo = int.MaxValue;

        /// <summary>The rooms whose cornices are drawn, from and short of (Cornices).</summary>
        public int CornicesFrom;
        public int CornicesTo = int.MaxValue;

        /// <summary>Whether her stairs are drawn.</summary>
        public bool Stairs = true;

        /// <summary>Her blockers drawn, from and short of, by their number in her layout.</summary>
        public int BlockersFrom;
        public int BlockersTo = int.MaxValue;

        /// <summary>Whether her ladders are drawn.</summary>
        public bool Ladders = true;

        /// <summary>The stretch of her shell's lofts drawn, from and short of, in LoftShares of her stations, aft to fore (HullDrawing.Into).</summary>
        public int LoftsFrom;
        public int LoftsTo = LoftShares;

        /// <summary>Whether the rest of her hull is drawn: her stern, her deck plating out to her shell, her stern's and her hull's gear and her head's knee.</summary>
        public bool Stern = true;

        /// <summary>About what drawing it costs, in the pieces of her faces it asks indoors or out (Of): the dearest runs are given out first (Bodywork).</summary>
        public double Weight;

        /// <summary>All of her body, as one builder draws it.</summary>
        public static readonly BodyRun Whole = new BodyRun();

        /// <summary>The shares her stations are cut in for her lofts' stretches.</summary>
        public const int LoftShares = 8;

        /// <summary>A ship with no more blockers than this is drawn whole, a worker's setting up dearer than what sharing her out would save.</summary>
        public const int Alone = 1500;

        /// <summary>
        /// How many runs of about the same weight a large ship's body is shared out in: dozens to
        /// a worker, so however a run's weight misjudges it, the last to finish is short — a
        /// Titanic's workers each busy within a tenth of the others (#312).
        /// </summary>
        public const int Shares = 512;

        /// <summary>
        /// What the parts of her body that are not one box each cost, in pieces of faces: the
        /// beams under a room's deckhead and its cornice, worked out and drawn, and her lofts and
        /// her stern's plating per metre of her length — roughly as a Titanic's were timed (#312).
        /// </summary>
        public const double BeamPieces = 60.0;
        public const double CornicePieces = 12.0;
        public const double LoftPieces = 300.0;
        public const double SternPieces = 40.0;

        /// <summary>What a blocker or a deck costs over the pieces of its faces: what is asked of it before it is drawn.</summary>
        public const double ItemPieces = 2.0;

        /// <summary>
        /// Her body in runs, in Body's order: runs of her decks, of her rooms' beams, of their
        /// cornices, her stairs, runs of her blockers, her lofts' stretches — her ladders with the
        /// first, her stern with the last —, each run as dear as a share of her whole (Shares) or
        /// one deck or blocker dearer; a ship with no more blockers than Alone drawn whole.
        /// </summary>
        public static List<BodyRun> Of(ShipLayout layout, int shares = Shares, int alone = Alone)
        {
            List<BodyRun> runs = new List<BodyRun>();
            if (layout.Blockers.Count <= alone)
            {
                runs.Add(Whole);
                return runs;
            }

            double[] decks = new double[layout.Platforms.Count];
            double total = 0.0;
            for (int index = 0; index < decks.Length; index++)
            {
                Rect2 area = layout.Platforms[index].Area;
                decks[index] = ItemPieces + Pieces(area.Size.X, ShipDrawing.DeckThickness, area.Size.Y);
                total += decks[index];
            }

            double[] blockers = new double[layout.Blockers.Count];
            for (int index = 0; index < blockers.Length; index++)
            {
                ShipBlocker blocker = layout.Blockers[index];
                blockers[index] = ItemPieces + (blocker.Shape == ShipBlocker.BlockerShape.Box
                    ? Pieces(blocker.Area.Size.X, blocker.Top - blocker.Bottom, blocker.Area.Size.Y)
                    : ItemPieces);
                total += blockers[index];
            }

            int rooms = layout.Rooms.Count;
            double length = Length(layout);
            double beams = rooms * BeamPieces;
            double cornices = rooms * CornicePieces;
            double lofts = length * LoftPieces;
            total += beams + cornices + lofts + (length * SternPieces);
            double most = total / Math.Max(1, shares);

            Cut(decks, most, (from, to, weight) =>
            {
                BodyRun run = None();
                run.PlatformsFrom = from;
                run.PlatformsTo = to;
                run.Weight = weight;
                runs.Add(run);
            });

            int beamRuns = Parts(beams, most, rooms);
            for (int part = 0; part < beamRuns; part++)
            {
                BodyRun run = None();
                run.BeamsFrom = rooms * part / beamRuns;
                run.BeamsTo = rooms * (part + 1) / beamRuns;
                run.Weight = beams / beamRuns;
                runs.Add(run);
            }

            int corniceRuns = Parts(cornices, most, rooms);
            for (int part = 0; part < corniceRuns; part++)
            {
                BodyRun run = None();
                run.CornicesFrom = rooms * part / corniceRuns;
                run.CornicesTo = rooms * (part + 1) / corniceRuns;
                run.Weight = cornices / corniceRuns;
                runs.Add(run);
            }

            BodyRun stairs = None();
            stairs.Stairs = true;
            stairs.Weight = layout.Ramps.Count * ItemPieces;
            runs.Add(stairs);

            Cut(blockers, most, (from, to, weight) =>
            {
                BodyRun run = None();
                run.BlockersFrom = from;
                run.BlockersTo = to;
                run.Weight = weight;
                runs.Add(run);
            });

            int loftRuns = Math.Min(LoftShares, Parts(lofts, most, LoftShares));
            for (int part = 0; part < loftRuns; part++)
            {
                BodyRun run = None();
                run.Ladders = part == 0;
                run.LoftsFrom = LoftShares * part / loftRuns;
                run.LoftsTo = LoftShares * (part + 1) / loftRuns;
                run.Stern = part == loftRuns - 1;
                run.Weight = (lofts / loftRuns) + (run.Stern ? length * SternPieces : 0.0);
                runs.Add(run);
            }

            return runs;
        }

        /// <summary>A run of nothing, to be given what it draws.</summary>
        private static BodyRun None()
        {
            return new BodyRun
            {
                PlatformsTo = 0,
                BeamsTo = 0,
                CornicesTo = 0,
                Stairs = false,
                BlockersTo = 0,
                Ladders = false,
                LoftsTo = 0,
                Stern = false,
            };
        }

        /// <summary>
        /// About how many pieces a box's faces are cut in where they are fitted to her shell
        /// (MeshBuilder.FitStep), each asked whether it looks into her: most of what drawing her costs.
        /// </summary>
        public static double Pieces(double x, double y, double z)
        {
            double across = Math.Max(1.0, Math.Ceiling(x / MeshBuilder.FitStep));
            double up = Math.Max(1.0, Math.Ceiling(y / MeshBuilder.FitStep));
            double along = Math.Max(1.0, Math.Ceiling(z / MeshBuilder.FitStep));
            return 2.0 * ((across * along) + (across * up) + (along * up));
        }

        /// <summary>Things in her layout's order cut into runs no dearer than most, but where one thing is dearer alone.</summary>
        private static void Cut(double[] weights, double most, Action<int, int, double> run)
        {
            int from = 0;
            double weight = 0.0;
            for (int index = 0; index < weights.Length; index++)
            {
                if (index > from && weight + weights[index] > most)
                {
                    run(from, index, weight);
                    from = index;
                    weight = 0.0;
                }

                weight += weights[index];
            }

            if (weights.Length > from)
            {
                run(from, weights.Length, weight);
            }
        }

        /// <summary>How many runs of about most each a weight is shared in, no more than things it is of.</summary>
        private static int Parts(double weight, double most, int things)
        {
            return Math.Max(1, Math.Min(Math.Max(1, things), (int)Math.Ceiling(weight / Math.Max(most, 1e-9))));
        }

        /// <summary>Her length, from the aftmost of her decks to the foremost, in metres.</summary>
        private static double Length(ShipLayout layout)
        {
            double aft = double.PositiveInfinity;
            double fore = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                aft = Math.Min(aft, platform.Area.Position.X);
                fore = Math.Max(fore, platform.Area.Position.X + platform.Area.Size.X);
            }

            return fore > aft ? fore - aft : 0.0;
        }
    }
}

using System;
using System.Collections.Generic;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core
{
    /// <summary>
    /// Builds her shapes into the match's ShapeStock ahead of any reader (the Godot game's
    /// ShapeWarmer, #563): each piece she breaks into — its cut layout, its decks' Surfaces,
    /// its solids — and each frame a piece of her turns onto as the timeline has her turn
    /// (SinkSchedule.PlacedAt, Faces.UpAfter), again for each way her watertight doors come
    /// to rest while it is turned, in the order she reaches them; and for a match with bots,
    /// the bots' own faces and walk graphs, theirs to claim (BotFloors). Without it the sim,
    /// the HUD and the bots each build them the tick she breaks, rolls or a door of a turned
    /// piece fails: seconds of tens of thousands of plates, in one frame. What it builds is
    /// what a reader would have built (ShapeStock), so nothing the match does depends on it
    /// having run (D4).
    /// <para>
    /// What making the match asks for next it builds first (#312): the bots' walk graph of
    /// her decks, which their floors are made with (BotInputSource.FloorsOf) — a liner's rooms
    /// read square by square, a second and more — and her data's hash, which her runner's log
    /// is made with (MatchConfig.KeepDataHash). Made with the match, they would be made while
    /// her drawing's workers hold the cores.
    /// </para>
    /// <para>
    /// The sim starts no threads and the stock takes no locks: this runs on whatever thread
    /// calls it, and must be done before anything else reads the match's stock — the game
    /// runs it where it makes the match, off the main thread, before the match is shown.
    /// </para>
    /// </summary>
    public static class ShapeWarmer
    {
        /// <summary>How many ticks apart the timeline is read for the frames her pieces turn onto: a frame held for less may be missed, and is then built by its first reader.</summary>
        public const int Stride = 15;

        /// <summary>Warms a match's stock; stop, asked between shapes, ends it early. Returns how many shapes it built.</summary>
        public static int Warm(MatchSim sim, Func<bool>? stop = null)
        {
            SinkSchedule schedule = sim.Schedule;
            if (schedule.Timeline() == null)
            {
                return 0;
            }

            MatchConfig config = sim.Config;
            BrawlRules rules = config.Rules;
            double keep = rules.BraceHoldsTo;
            ShapeStock stock = config.Shapes();
            Pieces pieces = new Pieces(config.Ship, schedule, sim.Faces, keep, true, config.Sea(), stock);

            // The bots' own (BotFloors): her decks' walk graph, which they stand on from the first
            // tick, then each piece's faces and walk graphs, theirs to claim.
            Pieces? bots = config.Humans < config.Seats ? new Pieces(config.Ship, schedule, sim.Faces, keep, true, config.Sea(), stock) : null;
            int built = 0;
            if (bots != null)
            {
                if (stop != null && stop())
                {
                    return built;
                }

                stock.Offer(BotInputSource.DecksWalk, BotInputSource.DecksGraph(config));
            }

            if (stop != null && stop())
            {
                return built;
            }

            config.KeepDataHash();
            for (int piece = 1; piece < schedule.PieceCount(); piece++)
            {
                if (stop != null && stop())
                {
                    return built;
                }

                pieces.Faces(piece);
                built++;
                if (bots != null)
                {
                    Faces faces = bots.Faces(piece);
                    WalkGraph graph = new WalkGraph(faces.Layout((int)Faces.Up.Deck), faces.Surfaces((int)Faces.Up.Deck), rules);
                    stock.Offer(ShapeStock.Key("walk", piece, (int)Faces.Up.Deck, new double[0]), new object[] { faces, graph });
                }
            }

            Dictionary<int, int> ups = new Dictionary<int, int> { [0] = (int)Faces.Up.Deck };
            HashSet<string> seen = new HashSet<string>();
            for (int tick = 0; tick < schedule.EndTick() + Stride; tick += Stride)
            {
                if (stop != null && stop())
                {
                    return built;
                }

                ShipPose? pose = schedule.PlacedAt(tick);
                if (pose == null)
                {
                    break;
                }

                foreach (int piece in pose.Standing)
                {
                    int from = piece;
                    while (!ups.ContainsKey(from))
                    {
                        from = schedule.ParentOf(from);
                    }

                    ShipPose own = pose.OfPiece(piece);
                    int up = Faces.UpAfter(own, ups[from], keep);
                    ups[piece] = up;
                    if (up == (int)Faces.Up.Deck)
                    {
                        continue;
                    }

                    // Each way her doors stand at rest while the piece is turned is a frame of
                    // its own: a door that fails or jams there has its frame built again (Faces).
                    double[] shut = pieces.Faces(piece).ShutOf(own);
                    if (!Faces.AtRest(shut) || !seen.Add(ShapeStock.Key("seen", piece, up, shut)))
                    {
                        continue;
                    }

                    pieces.Faces(piece).StockFrame(up, shut);
                    built++;
                    if (bots != null)
                    {
                        Faces.Frame made = bots.Faces(piece).FrameOf(up, shut);
                        WalkGraph graph = new WalkGraph(made.Layout, made.Surfaces, rules);
                        stock.Offer(ShapeStock.Key("walk", piece, up, shut), new object[] { made.Layout, made.Surfaces, graph });
                    }
                }
            }

            return built;
        }
    }
}

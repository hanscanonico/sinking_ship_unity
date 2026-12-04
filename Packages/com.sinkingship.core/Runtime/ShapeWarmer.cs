using System;
using System.Collections.Generic;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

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
    /// Whole (Warm), or in two parts (#312): what making the match and her first minutes of
    /// play ask for (Ahead), before she is shown, and the rest — her break's shapes and her
    /// later turns', most of it — once her load is done, while she is played (Rest). Each
    /// part reads her timeline from its start, a pose every Stride ticks, and builds what it
    /// first meets in a stretch of ticks of its own: between them, every shape a whole warm
    /// builds, and nothing else.
    /// </para>
    /// <para>
    /// The sim starts no threads and the stock takes no locks. Warm and Ahead run on whatever
    /// thread calls them, and must be done before anything else reads the match's stock: the
    /// game runs them where it makes the match, before the match is shown. The rest builds
    /// into a stock of its own (ShapeStock.Aside), reading only what nothing changes once she
    /// is made, so it may be built on another thread while she is played; her stock takes it
    /// in where nothing else reads it (Rest.TakeIn).
    /// </para>
    /// </summary>
    public static class ShapeWarmer
    {
        /// <summary>How many ticks apart the timeline is read for the frames her pieces turn onto: a frame held for less may be missed, and is then built by its first reader.</summary>
        public const int Stride = 15;

        /// <summary>
        /// How many ticks of play, from where a match stands, Ahead warms her shapes for: her
        /// first two minutes, long enough for the rest to be warmed after her load before
        /// anything of it is asked for.
        /// </summary>
        public const int AheadTicks = 3600;

        /// <summary>Warms a match's stock whole; stop, asked between shapes, ends it early. Returns how many shapes it built.</summary>
        public static int Warm(MatchSim sim, Func<bool>? stop = null)
        {
            SinkSchedule schedule = sim.Schedule;
            if (schedule.Timeline() == null)
            {
                return 0;
            }

            MatchConfig config = sim.Config;
            Kit kit = new Kit(
                config.Ship, schedule, sim.Faces, config.Rules, config.Sea(), config.Shapes(), config.Humans < config.Seats);
            if (kit.ForMaking(config, stop) && kit.Walk(0, int.MaxValue, stop))
            {
                kit.Unmet(stop);
            }

            return kit.Built;
        }

        /// <summary>
        /// Warms a match's stock for her making and her first minutes of play (#312): what
        /// making her bots and her runner asks for (Kit.ForMaking), then every shape the
        /// timeline has her ask for before ticks of play from where she stands — at once, a
        /// match jumped ahead. A replay's match (replayed), its seats its log's and its runner
        /// made, has neither her bots' shapes nor her data's hash. Returns the rest, its stock
        /// set aside now (Rest); null without a physical sinking, which has nothing to warm.
        /// </summary>
        public static Rest? Ahead(MatchSim sim, bool replayed = false, int ticks = AheadTicks)
        {
            SinkSchedule schedule = sim.Schedule;
            if (schedule.Timeline() == null)
            {
                return null;
            }

            MatchConfig config = sim.Config;
            bool bots = !replayed && config.Humans < config.Seats;
            Kit kit = new Kit(config.Ship, schedule, sim.Faces, config.Rules, config.Sea(), config.Shapes(), bots);
            if (!replayed)
            {
                kit.ForMaking(config, null);
            }

            int start = SimMath.Max(sim.State.Tick, 0);
            int until = ticks >= int.MaxValue - start ? int.MaxValue : start + ticks;
            kit.Walk(0, until, null);
            return new Rest(config, schedule, bots, until);
        }

        /// <summary>
        /// The shapes of a match Ahead left to warm: her break's and her turns' after her first
        /// minutes, and each piece of her the timeline was never read standing at. Warm builds
        /// them into a stock of their own, set aside as Ahead finished (ShapeStock.Aside), on
        /// any one thread while the match is played — reading only what nothing changes once
        /// she is made: her layout, her rules, her baked schedule's pure reads (PlacedAt) and
        /// the shapes her stock held when set aside, never her sim's own. TakeIn then keeps
        /// them in her stock, on the thread asking it, before her step of tick By.
        /// </summary>
        public sealed class Rest
        {
            private readonly ShipLayout _ship;
            private readonly SinkSchedule _schedule;
            private readonly BrawlRules _rules;
            private readonly SeaPhysics _sea;
            private readonly IndexRules _grid;
            private readonly bool _bots;
            private readonly int _from;
            private readonly ShapeStock _into;
            private readonly ShapeStock _aside;

            internal Rest(MatchConfig config, SinkSchedule schedule, bool bots, int from)
            {
                _ship = config.Ship;
                _schedule = schedule;
                _rules = config.Rules;
                _sea = config.Sea();
                _grid = config.Grid();
                _bots = bots;
                _from = from;
                _into = config.Shapes();
                _aside = _into.Aside();
                By = from >= int.MaxValue - Stride ? int.MaxValue : SimMath.Max(0, from - (2 * Stride));
            }

            /// <summary>
            /// The tick her stock must take the rest in before she steps: nothing of it is asked
            /// for sooner. Ahead built what the timeline has her ask for before its last tick; a
            /// shape first asked for between two of the poses read is met at the second, Stride
            /// ticks on at most; and her bots decide a beat ahead.
            /// </summary>
            public int By { get; }

            /// <summary>
            /// Warms the rest into its own stock, once; stop, asked between shapes, ends it
            /// early. Returns how many shapes it built.
            /// </summary>
            public int Warm(Func<bool>? stop = null)
            {
                Surfaces deck = new Surfaces(_ship, _grid, ShapeStock.DeckOf(_aside, _ship, _grid));
                Faces whole = new Faces(_ship, deck, _rules.BraceHoldsTo, _sea.CapsizedMovement, _aside);
                Kit kit = new Kit(_ship, _schedule, whole, _rules, _sea, _aside, _bots);
                if (kit.Walk(_from, int.MaxValue, stop))
                {
                    kit.Unmet(stop);
                }

                return kit.Built;
            }

            /// <summary>
            /// Keeps what Warm built in her stock (ShapeStock.TakeIn), once it is done: on the
            /// thread asking her stock, with nothing else reading it. Returns how many shapes it kept.
            /// </summary>
            public int TakeIn()
            {
                return _into.TakeIn(_aside);
            }
        }

        /// <summary>What a warmer builds with: her pieces over a stock, and the bots' own when it builds theirs.</summary>
        private sealed class Kit
        {
            private readonly SinkSchedule _schedule;
            private readonly BrawlRules _rules;
            private readonly ShapeStock _stock;
            private readonly Pieces _pieces;
            private readonly Pieces? _bots;

            /// <summary>The pieces of her it has met standing.</summary>
            private readonly HashSet<int> _stood = new HashSet<int>();

            /// <summary>How many shapes it built: a piece's, or a frame's.</summary>
            public int Built;

            public Kit(ShipLayout ship, SinkSchedule schedule, Faces whole, BrawlRules rules, SeaPhysics sea, ShapeStock stock, bool bots)
            {
                _schedule = schedule;
                _rules = rules;
                _stock = stock;
                _pieces = new Pieces(ship, schedule, whole, rules.BraceHoldsTo, true, sea, stock);

                // The bots' own (BotFloors): each piece's faces and walk graphs, theirs to claim.
                _bots = bots ? new Pieces(ship, schedule, whole, rules.BraceHoldsTo, true, sea, stock) : null;
            }

            /// <summary>
            /// What making the match asks for next (#312): with bots, the bots' walk graph of
            /// her decks, which they stand on from the first tick; and her data's hash. Into the
            /// match's own stock, which it reads (BotInputSource.DecksGraph). False when stop
            /// ended it.
            /// </summary>
            public bool ForMaking(MatchConfig config, Func<bool>? stop)
            {
                if (_bots != null)
                {
                    if (stop != null && stop())
                    {
                        return false;
                    }

                    _stock.Offer(BotInputSource.DecksWalk, BotInputSource.DecksGraph(config));
                }

                if (stop != null && stop())
                {
                    return false;
                }

                config.KeepDataHash();
                return true;
            }

            /// <summary>
            /// Reads her timeline from its start, a pose every Stride ticks, until tick to, and
            /// builds what it first meets from tick from on: each piece of her as it first
            /// stands, and each frame a piece of hers turns onto, again for each way her doors
            /// stand at rest while it is turned. False when stop ended it.
            /// </summary>
            public bool Walk(int from, int to, Func<bool>? stop)
            {
                double keep = _rules.BraceHoldsTo;
                Dictionary<int, int> ups = new Dictionary<int, int> { [0] = (int)Faces.Up.Deck };
                HashSet<string> seen = new HashSet<string>();
                int end = SimMath.Min(to, _schedule.EndTick() + Stride);
                for (int tick = 0; tick < end; tick += Stride)
                {
                    if (stop != null && stop())
                    {
                        return false;
                    }

                    ShipPose? pose = _schedule.PlacedAt(tick);
                    if (pose == null)
                    {
                        break;
                    }

                    foreach (int piece in pose.Standing)
                    {
                        if (piece != 0 && _stood.Add(piece) && tick >= from)
                        {
                            WarmPiece(piece);
                        }

                        int parent = piece;
                        while (!ups.ContainsKey(parent))
                        {
                            parent = _schedule.ParentOf(parent);
                        }

                        ShipPose own = pose.OfPiece(piece);
                        int up = Faces.UpAfter(own, ups[parent], keep);
                        ups[piece] = up;
                        if (up == (int)Faces.Up.Deck)
                        {
                            continue;
                        }

                        // Each way her doors stand at rest while the piece is turned is a frame of
                        // its own: a door that fails or jams there has its frame built again (Faces).
                        double[] shut = _pieces.Faces(piece).ShutOf(own);
                        if (!Faces.AtRest(shut) || !seen.Add(ShapeStock.Key("seen", piece, up, shut)))
                        {
                            continue;
                        }

                        if (tick >= from)
                        {
                            WarmFrame(piece, up, shut);
                        }
                    }
                }

                return true;
            }

            /// <summary>
            /// Builds each piece of hers the timeline was never read standing at — one that
            /// stands for less than Stride ticks —, as a whole warm builds every piece of her.
            /// </summary>
            public void Unmet(Func<bool>? stop)
            {
                for (int piece = 1; piece < _schedule.PieceCount(); piece++)
                {
                    if (stop != null && stop())
                    {
                        return;
                    }

                    if (_stood.Add(piece))
                    {
                        WarmPiece(piece);
                    }
                }
            }

            /// <summary>A piece's shapes (Pieces.Faces), and with bots their faces of it and its decks' walk graph.</summary>
            private void WarmPiece(int piece)
            {
                _pieces.Faces(piece);
                Built++;
                string key = ShapeStock.Key("walk", piece, (int)Faces.Up.Deck, new double[0]);
                if (_bots != null && !_stock.Has(key))
                {
                    Faces faces = _bots.Faces(piece);
                    WalkGraph graph = new WalkGraph(faces.Layout((int)Faces.Up.Deck), faces.Surfaces((int)Faces.Up.Deck), _rules);
                    _stock.Offer(key, new object[] { faces, graph });
                }
            }

            /// <summary>A frame of a piece's with each door so far shut (Faces.StockFrame), and with bots their own of it and its walk graph.</summary>
            private void WarmFrame(int piece, int up, double[] shut)
            {
                _pieces.Faces(piece).StockFrame(up, shut);
                Built++;
                string key = ShapeStock.Key("walk", piece, up, shut);
                if (_bots != null && !_stock.Has(key))
                {
                    Faces.Frame made = _bots.Faces(piece).FrameOf(up, shut);
                    WalkGraph graph = new WalkGraph(made.Layout, made.Surfaces, _rules);
                    _stock.Offer(key, new object[] { made.Layout, made.Surfaces, graph });
                }
            }
        }
    }
}

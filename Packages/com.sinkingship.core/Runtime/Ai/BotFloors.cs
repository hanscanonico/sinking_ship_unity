using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The ship as bots find their way about her at the attitude of the moment (§5b.3, D10,
    /// SH32): a walk graph of the floors of the frame the match stands in — her own layout's
    /// on her decks; on any other face, the faces turned up then (Faces) — built the first
    /// time a bot stands in that frame, and asked of the frame's own Surfaces. Her faces are
    /// square to her axes, so the floors of the moment change only as the frame does: the
    /// graph is rebuilt then, and when a watertight door's leaf moves in the pose a bot
    /// reads (D10) — not every tick, and not between. "Down" is the pose's, read in that
    /// frame (Faces.Framed). Once she has broken (SH33) each piece of her (Pieces) has its own
    /// graphs, of its own floors alone, so no way a bot finds crosses between two pieces: what
    /// a bot stands on is a footing — a piece and a frame (Footing). Shared by the bots of one
    /// match, as the walk graph is: each answers only for the pose it is handed.
    /// </summary>
    public sealed class BotFloors
    {
        /// <summary>
        /// The railings a snapshot has broken and its crates (FactsOf), and the arrays of the
        /// snapshot they were worked out from.
        /// </summary>
        public sealed class Facts
        {
            public List<int> Broken;
            public List<PropState> Props;
            private readonly double[] _railingHp;
            private readonly List<Dictionary<string, object>> _propsOf;

            /// <summary>
            /// A snapshot's, its crates each made from its entry — or, the very entry an
            /// earlier snapshot had, the crate the earlier made of it: a laid saloon at rest is
            /// made once. Its list of them is made as long as they are at once: a liner has
            /// hundreds, and a snapshot's are worked out every tick.
            /// </summary>
            public Facts(Dictionary<string, object> seen, Facts? earlier = null)
            {
                _railingHp = (double[])seen["railing_hp"];
                _propsOf = (List<Dictionary<string, object>>)seen["props"];
                Props = new List<PropState>(_propsOf.Count);
                Broken = MatchState.BrokenIn(_railingHp);
                List<Dictionary<string, object>> before =
                    earlier == null ? new List<Dictionary<string, object>>() : earlier._propsOf;
                for (int index = 0; index < _propsOf.Count; index++)
                {
                    Dictionary<string, object> entry = _propsOf[index];
                    if (index < before.Count && ReferenceEquals(before[index], entry))
                    {
                        Props.Add(earlier!.Props[index]);
                    }
                    else
                    {
                        Props.Add(PropState.FromDict(entry));
                    }
                }
            }

            /// <summary>Whether these are a snapshot's: worked out from its own railing and crate arrays.</summary>
            public bool Of(Dictionary<string, object> seen)
            {
                return ReferenceEquals(_railingHp, seen["railing_hp"]) && ReferenceEquals(_propsOf, seen["props"]);
            }
        }

        /// <summary>What a footing was last honoured with (Honour).</summary>
        private sealed class Honoured
        {
            public Surfaces Surfaces = null!;
            public ShipPose Pose = null!;
            public Facts Facts = null!;
        }

        private readonly WalkGraph _deck;
        private readonly MatchConfig _config;
        private readonly BrawlRules _rules;
        private readonly Faces _faces;
        private Pieces? _pieces;
        private readonly Dictionary<int, WalkGraph> _graphs = new Dictionary<int, WalkGraph>();

        /// <summary>The pieces whose faces were asked for: those a ShapeWarmer built ahead taken.</summary>
        private readonly HashSet<int> _claimed = new HashSet<int>();

        /// <summary>Per snapshot tick, what FactsOf worked out from it.</summary>
        private readonly Dictionary<int, Facts> _facts = new Dictionary<int, Facts>();

        /// <summary>
        /// How many snapshots' facts are kept: one for every tick from the newest a bot reading
        /// these floors reads to the oldest the slowest of them does (ReadsBack).
        /// </summary>
        private int _kept = 1;

        /// <summary>The facts last worked out, whose crates the next may share (Facts).</summary>
        private Facts? _newest;

        /// <summary>
        /// Per footing honoured on its decks, its Surfaces, the pose and the facts it was last
        /// honoured with: honoured again with the same, it is left as it stands — the bots of one
        /// reaction read one snapshot, and a laid saloon is stood once for them all.
        /// </summary>
        private readonly Dictionary<int, Honoured> _honoured = new Dictionary<int, Honoured>();
        private int _workedOut = 0;

        /// <summary>
        /// The snapshot and the pose seats were last carried into a piece's space under
        /// (SeenFrom), and per piece what that made: worked out once for every bot reading that
        /// snapshot on that piece, as its facts are.
        /// </summary>
        private Dictionary<string, object>? _seenOf;
        private ShipPose? _seenUnder;
        private readonly Dictionary<int, Dictionary<string, object>> _seenFrom =
            new Dictionary<int, Dictionary<string, object>>();

        /// <summary>The floors of a config's ship, her decks' walk graph deck.</summary>
        public BotFloors(WalkGraph deck, MatchConfig config)
        {
            _deck = deck;
            _config = config;
            _rules = config.Rules;
            _faces = new Faces(config.Ship, deck.Surfaces(), _rules.BraceHoldsTo, true, config.Shapes());
        }

        /// <summary>
        /// A bot reads these floors so many ticks back (BotProfile.ReactionTicks): enough
        /// snapshots' facts are kept that each is worked out once however its readings by bots
        /// of every delay interleave.
        /// </summary>
        public void ReadsBack(int ticks)
        {
            _kept = SimMath.Max(_kept, ticks + 1);
        }

        /// <summary>How many times a snapshot's broken railings and crates were worked out (FactsOf).</summary>
        public int FactsWorkedOut()
        {
            return _workedOut;
        }

        /// <summary>
        /// The footing of a body on a piece of her (Pieces) standing in the frame
        /// up (Faces.Up): the one number Graph, Honour and Framed read. On the whole
        /// ship it is the frame.
        /// </summary>
        public static int Footing(int piece, int up)
        {
            return (piece * Faces.UpCount) + up;
        }

        /// <summary>
        /// The walk graph of a footing (Footing), over its frame's Surfaces with
        /// the watertight doors' leaves where a pose has them (Faces.Surfaces) — the pose
        /// a bot reads, not the sinking's own; without one, as last built.
        /// </summary>
        public WalkGraph Graph(int at, ShipPose? pose = null)
        {
            if (at == (int)Faces.Up.Deck)
            {
                return _deck;
            }

            Faces faces = FacesOf(at);
            int up = at % Faces.UpCount;
            if (up != (int)Faces.Up.Deck && pose != null)
            {
                double[] shut = faces.ShutOf(pose);
                if (!faces.Holds(up, shut))
                {
                    // The frame and its graph as a ShapeWarmer built them ahead (ShapeStock).
                    object? kit = _config.Shapes().Claim(ShapeStock.Key("walk", at / Faces.UpCount, up, shut));
                    if (kit is object[] parts)
                    {
                        faces.Adopt(up, shut, (ShipLayout)parts[0], (Surfaces)parts[1]);
                        _graphs[at] = (WalkGraph)parts[2];
                    }
                }
            }

            Surfaces surfaces = faces.Surfaces(up, pose);
            if (!_graphs.TryGetValue(at, out WalkGraph? graph) || !ReferenceEquals(graph.Surfaces(), surfaces))
            {
                graph = new WalkGraph(faces.Layout(up), surfaces, _rules);
                _graphs[at] = graph;
            }

            return graph;
        }

        /// <summary>
        /// Stands a footing's Surfaces as a player sees them in a snapshot, under
        /// a pose read in its frame: on its piece's decks with the railings the snapshot
        /// has broken and its crates; the faces it turns up have neither (Faces), whatever a
        /// snapshot jumped onto one still holds (MatchJump).
        /// </summary>
        public void Honour(int at, ShipPose pose, Dictionary<string, object> seen)
        {
            Surfaces surfaces = Graph(at, pose).Surfaces();
            int piece = at / Faces.UpCount;
            if (at % Faces.UpCount != (int)Faces.Up.Deck)
            {
                surfaces.Honour(pose);
                return;
            }

            Facts facts = FactsOf(seen);
            if (_honoured.TryGetValue(at, out Honoured? with)
                && ReferenceEquals(with.Surfaces, surfaces)
                && ReferenceEquals(with.Pose, pose)
                && ReferenceEquals(with.Facts, facts))
            {
                return;
            }

            _honoured[at] = new Honoured { Surfaces = surfaces, Pose = pose, Facts = facts };
            if (piece == 0)
            {
                surfaces.Honour(pose, facts.Broken, facts.Props);
            }
            else
            {
                PiecesOf().Honour(piece, pose, facts.Broken, facts.Props);
            }
        }

        /// <summary>
        /// The railings a snapshot has broken and its crates, worked out once for every bot
        /// reading that snapshot: its tick names it, and its own railing and crate arrays, which
        /// every perceived copy of it shares (BotView), tell it from another snapshot of the same
        /// tick. The oldest tick kept gives way to a new one: bots read ticks forward, so it is
        /// the one none reads again. Read only, both ways: every bot is handed the same facts,
        /// and a snapshot's railing_hp and props must not be edited in place once read.
        /// </summary>
        public Facts FactsOf(Dictionary<string, object> seen)
        {
            int tick = (int)seen["tick"];
            _facts.TryGetValue(tick, out Facts? kept);
            if (kept != null && kept.Of(seen))
            {
                return kept;
            }

            if (kept == null && _facts.Count >= _kept)
            {
                int oldest = int.MaxValue;
                foreach (int known in _facts.Keys)
                {
                    oldest = SimMath.Min(oldest, known);
                }

                _facts.Remove(oldest);
            }

            _workedOut += 1;
            kept = new Facts(seen, _newest);
            _facts[tick] = kept;
            _newest = kept;
            return kept;
        }

        /// <summary>
        /// A snapshot with every seat's points in a piece's space under a pose (Pieces.SeenFrom),
        /// worked out once for every bot that reads that snapshot under that pose on that piece:
        /// the same snapshot, the same pose and the same piece carry every seat the same way.
        /// Read only, as the snapshot is.
        /// </summary>
        public Dictionary<string, object> SeenFrom(Dictionary<string, object> snapshot, int piece, ShipPose pose)
        {
            if (pose.Pieces.Count == 0)
            {
                return snapshot;
            }

            if (!ReferenceEquals(snapshot, _seenOf) || !ReferenceEquals(pose, _seenUnder))
            {
                _seenOf = snapshot;
                _seenUnder = pose;
                _seenFrom.Clear();
            }

            if (!_seenFrom.TryGetValue(piece, out Dictionary<string, object>? seen))
            {
                seen = Pieces.SeenFrom(snapshot, piece, pose);
                _seenFrom[piece] = seen;
            }

            return seen;
        }

        /// <summary>
        /// A pose — the whole ship's — as a footing reads it: its piece's, in
        /// its frame (Faces.Framed).
        /// </summary>
        public ShipPose Framed(ShipPose pose, int at)
        {
            int piece = at / Faces.UpCount;
            return FacesOf(at).Framed(pose.OfPiece(piece), at % Faces.UpCount);
        }

        /// <summary>
        /// Her decks' Surfaces, ship space's — or a piece's, its space's: what a
        /// bot's eyes ask whom they see.
        /// </summary>
        public Surfaces Surfaces(int piece = 0)
        {
            if (piece == 0)
            {
                return _deck.Surfaces();
            }

            return FacesOf(piece * Faces.UpCount).Surfaces((int)Faces.Up.Deck);
        }

        /// <summary>
        /// The share of a standing body's height a body with its feet at a point on a
        /// piece stands at, her decks its floors (BrawlRules.HeightAt): under 1 for a
        /// crawler, whose eyes are as much lower.
        /// </summary>
        public double HeightShare(Vec3 feet, int piece = 0)
        {
            return _rules.HeightAt(Surfaces(piece), feet) / _rules.BodyHeight;
        }

        /// <summary>The faces of the piece of a footing.</summary>
        private Faces FacesOf(int at)
        {
            int piece = at / Faces.UpCount;
            if (piece == 0)
            {
                return _faces;
            }

            if (!_claimed.Contains(piece))
            {
                _claimed.Add(piece);

                // Its faces and its decks' graph as a ShapeWarmer built them ahead (ShapeStock).
                object? kit = _config.Shapes().Claim(ShapeStock.Key("walk", piece, (int)Faces.Up.Deck, new double[0]));
                if (kit is object[] parts && PiecesOf().Adopt(piece, (Faces)parts[0]))
                {
                    _graphs[piece * Faces.UpCount] = (WalkGraph)parts[1];
                }
            }

            return PiecesOf().Faces(piece);
        }

        /// <summary>Her pieces (Pieces), made the first time a bot stands on one she broke into.</summary>
        private Pieces PiecesOf()
        {
            if (_pieces == null)
            {
                _pieces = new Pieces(
                    _config.Ship, _config.Schedule(), _faces, _rules.BraceHoldsTo, true, _config.Sea(), _config.Shapes());
            }

            return _pieces;
        }
    }
}

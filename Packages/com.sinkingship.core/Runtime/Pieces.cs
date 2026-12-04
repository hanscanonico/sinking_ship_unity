using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Her pieces as a match stands on them (§5b.3, "Pieces"; D6, SH33): one per piece of her
    /// the schedule has (SinkSchedule.PieceCount) — the whole ship first, her own layout and
    /// Surfaces; each piece she breaks into her layout cut to its stretch (Cut), its decks
    /// torn back tear metres from every cut (SeaPhysics), so a body at a torn end falls. A
    /// piece's space is her ship space, set in the world by the piece's own pose
    /// (ShipPose.OfPiece): a body lives in the space of the piece under it, and one that
    /// leaves its piece's stretch in the air or the sea and is over another piece's is carried
    /// across through the world (Carry). Each piece is asked as the whole ship is — its Faces,
    /// its Surfaces per frame, the one door to every spatial question on it (D13) — built the
    /// first time it is. A piece's layout numbers its railings and ladders its own way: Rail()
    /// turns one of its railings into hers.
    /// </summary>
    public sealed class Pieces
    {
        /// <summary>A stretch narrower than this, in metres, is none.</summary>
        public const double Sliver = 1e-6;

        /// <summary>A piece's layout cut from hers, and the railing of hers each of its railings is.</summary>
        private sealed class CutPiece
        {
            public readonly ShipLayout Layout;
            public readonly List<int> Rails;

            public CutPiece(ShipLayout layout, List<int> rails)
            {
                Layout = layout;
                Rails = rails;
            }
        }

        private readonly ShipLayout _layout;
        private readonly SinkSchedule _schedule;
        private readonly double _keepDeg;
        private readonly bool _turns;
        private readonly double _tear;

        /// <summary>
        /// Her own span along her; per piece built so far, its layout, Faces and the railings of
        /// hers each of its railings is.
        /// </summary>
        private readonly Vec2 _ends;
        private readonly Dictionary<int, ShipLayout> _layouts = new Dictionary<int, ShipLayout>();
        private readonly Dictionary<int, Faces> _faces = new Dictionary<int, Faces>();
        private readonly Dictionary<int, List<int>> _rails = new Dictionary<int, List<int>>();

        /// <summary>
        /// Per piece, the last pose honoured and the same with its failed railings numbered
        /// among the piece's (Renumbered).
        /// </summary>
        private readonly Dictionary<int, ShipPose?> _posedFrom = new Dictionary<int, ShipPose?>();
        private readonly Dictionary<int, ShipPose> _posed = new Dictionary<int, ShipPose>();

        /// <summary>
        /// Per piece, the railings of hers the match had broken when it last numbered them among
        /// its own, and those numbers (Gone).
        /// </summary>
        private readonly Dictionary<int, List<int>> _goneFrom = new Dictionary<int, List<int>>();
        private readonly Dictionary<int, List<int>> _gone = new Dictionary<int, List<int>>();

        /// <summary>
        /// Where each piece's layout, solids and frames are kept for every reader of the match
        /// (ShapeStock); none for pieces of their own.
        /// </summary>
        private readonly ShapeStock? _stock;

        /// <summary>
        /// The pieces of a layout a schedule has, the whole ship's faces given; each piece's
        /// faces keeping to keepDeg and turning as turns says (Faces), its decks torn back as
        /// the sea's constants say (the Godot game reads its data's), its shapes kept in a
        /// stock when given.
        /// </summary>
        public Pieces(
            ShipLayout layout,
            SinkSchedule schedule,
            Faces whole,
            double keepDeg,
            bool turns,
            SeaPhysics sea,
            ShapeStock? stock = null)
        {
            _layout = layout;
            _stock = stock;
            _schedule = schedule;
            _keepDeg = keepDeg;
            _turns = turns;
            _tear = sea.Tear;
            _layouts[0] = layout;
            _faces[0] = whole;
            _rails[0] = new List<int>();
            if (layout.Structure != null && schedule.PieceCount() > 1)
            {
                _ends = PieceStructure.SpanOf(layout.Structure);
            }
        }

        /// <summary>How many pieces of her there are, whole ship first.</summary>
        public int Count()
        {
            return _schedule.PieceCount();
        }

        /// <summary>A piece's layout: hers cut to its stretch.</summary>
        public ShipLayout Layout(int piece)
        {
            if (!_layouts.ContainsKey(piece))
            {
                CutPiece made = _stock != null
                    ? _stock.Take(ShapeStock.Key("cut", piece), () => CutOf(piece))
                    : CutOf(piece);
                _layouts[piece] = made.Layout;
                _rails[piece] = made.Rails;
                _posedFrom[piece] = null;
            }

            return _layouts[piece];
        }

        /// <summary>
        /// A piece's layout cut from hers, and the railing of hers each of its railings is.
        /// </summary>
        private CutPiece CutOf(int piece)
        {
            Vec2 span = _schedule.SpanOf(piece);
            List<int> rails = new List<int>();
            return new CutPiece(Cut(_layout, _schedule.StructureOf(piece), span, _ends, _tear, rails), rails);
        }

        /// <summary>
        /// A piece's layout as it is drawn: Layout's, but for each area wholly within its
        /// stretch kept as hers to the bit (Cut, exact), so its fittings away from its cuts
        /// are hers exactly and drawn with her meshes. Made anew each time; the match never
        /// reads it.
        /// </summary>
        public ShipLayout Drawn(int piece)
        {
            return Cut(_layout, _schedule.StructureOf(piece), _schedule.SpanOf(piece), _ends, _tear, new List<int>(), true);
        }

        /// <summary>A piece's faces (Faces), its decks' frame its layout's own Surfaces.</summary>
        public Faces Faces(int piece)
        {
            if (!_faces.ContainsKey(piece))
            {
                ShipLayout cutLayout = Layout(piece);
                IndexRules grid = _faces[0].Surfaces((int)Core.Faces.Up.Deck).Rules;
                Surfaces? like = null;
                if (_stock != null)
                {
                    like = _stock.Take(ShapeStock.Key("deck", piece), () => new Surfaces(cutLayout, grid));
                }

                Surfaces deck = new Surfaces(cutLayout, grid, like);
                _faces[piece] = new Faces(cutLayout, deck, _keepDeg, _turns, _stock, piece);
            }

            return _faces[piece];
        }

        /// <summary>
        /// Takes faces, built over Layout(piece), as a piece's, unless its own are built:
        /// whether it took them.
        /// </summary>
        public bool Adopt(int piece, Faces faces)
        {
            if (_faces.ContainsKey(piece))
            {
                return false;
            }

            Layout(piece);
            _faces[piece] = faces;
            return true;
        }

        /// <summary>The railing of hers that a railing of a piece's layout is.</summary>
        public int Rail(int piece, int railing)
        {
            Layout(piece);
            return _rails[piece].Count == 0 ? railing : _rails[piece][railing];
        }

        /// <summary>
        /// Stands a piece's decks' Surfaces as a pose — the whole ship's, or the piece's own —
        /// has it at its tick (Surfaces.Honour): the piece's pose, its railings failed and those
        /// of hers broken by the match among its own numbers, and of the crates of the props
        /// those over its stretch. The whole ship, piece 0, may be handed only the crates
        /// changed since it last stood them, stood (Surfaces.Honour).
        /// </summary>
        public void Honour(int piece, ShipPose pose, List<int> broken, List<PropState> props, bool stood = false)
        {
            Surfaces surfaces = Faces(piece).Surfaces((int)Core.Faces.Up.Deck);
            if (piece == 0)
            {
                surfaces.Honour(pose, broken, props, stood);
                return;
            }

            if (stood)
            {
                throw new InvalidOperationException("a piece stands all its crates");
            }

            ShipPose own = pose.OfPiece(piece);
            if (!ReferenceEquals(own, _posedFrom[piece]))
            {
                _posedFrom[piece] = own;
                _posed[piece] = Renumbered(piece, own);
            }

            List<PropState> aboard = new List<PropState>();

            // The pieces' stretches read once, not once a crate (PieceAt).
            List<Vec2> spans = Walked(own.Standing);
            foreach (PropState crate in props)
            {
                if (PieceIn(own.Standing, spans, crate.Pos.X) == piece)
                {
                    aboard.Add(crate);
                }
            }

            surfaces.Honour(_posed[piece], Gone(piece, broken), aboard);
        }

        /// <summary>
        /// Stands a crate alone on a piece's decks' Surfaces as Honour() stands it with the
        /// rest under a pose: there while it is over the piece's stretch — the whole ship takes
        /// every crate — and loose and solid. Told of one crate as it moves.
        /// </summary>
        public void Stand(int piece, ShipPose pose, PropState crate)
        {
            PropStands stands = Faces(piece).Surfaces((int)Core.Faces.Up.Deck).Stands;
            if (piece == 0 || PieceAt(pose.OfPiece(piece).Standing, crate.Pos.X) == piece)
            {
                stands.Stand(crate);
            }
            else
            {
                stands.Take(crate.Prop);
            }
        }

        /// <summary>
        /// The railings of a piece's layout that are among hers broken, by its own numbers:
        /// the list it last made while the same railings are broken, made again only when they
        /// change. Hers as they are for the whole ship.
        /// </summary>
        public List<int> Gone(int piece, List<int> broken)
        {
            if (piece == 0)
            {
                return broken;
            }

            if (_gone.ContainsKey(piece) && SameInts(broken, _goneFrom[piece]))
            {
                return _gone[piece];
            }

            // A copy, so a caller's list edited in place is not the one compared.
            _goneFrom[piece] = new List<int>(broken);
            _gone[piece] = Own(piece, broken);
            return _gone[piece];
        }

        /// <summary>
        /// The railings of a piece's layout that are among some of hers, by its own numbers:
        /// Rail() the other way.
        /// </summary>
        private List<int> Own(int piece, List<int> hers)
        {
            Layout(piece);
            List<int> rails = _rails[piece];
            List<int> own = new List<int>();
            if (hers.Count == 0)
            {
                return own;
            }

            // Hers marked once: a broken hull's failed railings run to hundreds, each piece's to
            // hundreds more, every tick.
            byte[] marked = new byte[_layout.Railings.Count];
            foreach (int railing in hers)
            {
                if (railing >= 0 && railing < marked.Length)
                {
                    marked[railing] = 1;
                }
            }

            for (int railing = 0; railing < rails.Count; railing++)
            {
                if (marked[rails[railing]] == 1)
                {
                    own.Add(railing);
                }
            }

            return own;
        }

        /// <summary>
        /// A pose, a piece's, with its failed railings numbered among the piece's own: what the
        /// piece's Surfaces honours, one for each pose it is handed.
        /// </summary>
        private ShipPose Renumbered(int piece, ShipPose pose)
        {
            ShipPose made = new ShipPose(pose.Sink, pose.TrimDeg, pose.HeelDeg, pose.Transform);
            made.Levels = pose.Levels;
            made.Pockets = pose.Pockets;
            made.Cells = pose.Cells;
            pose.ShareFronts(made);
            made.Lit = pose.Lit;
            made.DoorsShut = pose.DoorsShut;
            made.Opened = pose.Opened;
            made.Falls = pose.Falls;
            made.Felled = pose.Felled;
            made.Collapsed = pose.Collapsed;
            made.Collapsing = pose.Collapsing;
            made.Standing = pose.Standing;
            made.BrokenRailings = Own(piece, pose.BrokenRailings);
            return made;
        }

        /// <summary>
        /// Of the pieces she is in, aft to fore, the one whose stretch holds an x along her,
        /// past its torn ends; -1 where none does: between two of them.
        /// </summary>
        public int PieceAt(int[] standing, double x)
        {
            if (standing.Length == 1)
            {
                return standing[0];
            }

            foreach (int piece in standing)
            {
                Vec2 span = WalkedOf(piece);
                if (x >= span.X && x <= span.Y)
                {
                    return piece;
                }
            }

            return -1;
        }

        /// <summary>
        /// The stretches PieceAt() reads of the pieces standing, in their order: for asking it
        /// of many points under one pose (PieceIn).
        /// </summary>
        public List<Vec2> Walked(int[] standing)
        {
            List<Vec2> spans = new List<Vec2>();
            foreach (int piece in standing)
            {
                spans.Add(WalkedOf(piece));
            }

            return spans;
        }

        /// <summary>PieceAt() of an x among the pieces standing, their stretches spans (Walked).</summary>
        public static int PieceIn(int[] standing, List<Vec2> spans, double x)
        {
            if (standing.Length == 1)
            {
                return standing[0];
            }

            for (int at = 0; at < standing.Length; at++)
            {
                Vec2 span = spans[at];
                if (x >= span.X && x <= span.Y)
                {
                    return standing[at];
                }
            }

            return -1;
        }

        /// <summary>
        /// The part of an area (x/z) on a piece: cut to the stretch a body stands on (PieceAt),
        /// as the piece's layout cuts her rooms — all of it while she is whole.
        /// </summary>
        public Rect2 OnPiece(Rect2 area, int piece)
        {
            Vec2 span = WalkedOf(piece);
            return CutArea(area, span.X, span.Y, false);
        }

        /// <summary>
        /// The stretch of a piece a body stands on: its span less the tear at every end of it
        /// that is a cut.
        /// </summary>
        private Vec2 WalkedOf(int piece)
        {
            Vec2 span = _schedule.SpanOf(piece);
            double low = span.X + (span.X > _ends.X + Sliver ? _tear : double.NegativeInfinity);
            double high = span.Y - (span.Y < _ends.Y - Sliver ? _tear : double.NegativeInfinity);
            return new Vec2(low, high);
        }

        /// <summary>
        /// Carries a player, in a piece's space, into another's under a pose — the whole
        /// ship's: through the world, its points and velocities turned from one piece's pose to
        /// the other's, its fall measured on from the same height.
        /// </summary>
        public static void Carry(PlayerState player, int from, int to, ShipPose pose)
        {
            Transform3D leaving = pose.OfPiece(from).Transform;
            Transform3D arriving = pose.OfPiece(to).Transform.AffineInverse();
            Basis turn = arriving.Basis * leaving.Basis;
            double was = player.Pos.Y;
            player.Pos = arriving * (leaving * player.Pos);
            player.FallFrom += player.Pos.Y - was;
            player.Vel = turn * player.Vel;
            player.HeldVel = turn * player.HeldVel;
            player.ClimbTo = arriving * (leaving * player.ClimbTo);
            player.Piece = to;
        }

        /// <summary>
        /// A seat's entry's points and its speeds, by key: what SeenFrom carries into a piece's
        /// space, in this order. Never changed.
        /// </summary>
        private static readonly string[] SeatPoints = { "pos", "climb_to" };
        private static readonly string[] SeatSpeeds = { "vel", "held_vel" };

        /// <summary>
        /// A snapshot with every seat's points in a piece's space, under a pose — the whole
        /// ship's: a seat on another piece carried there through the world, as it stands now,
        /// on no surface of this one. Itself while she is whole.
        /// </summary>
        public static Dictionary<string, object> SeenFrom(Dictionary<string, object> snapshot, int piece, ShipPose pose)
        {
            if (pose.Pieces.Count == 0)
            {
                return snapshot;
            }

            Transform3D into = pose.OfPiece(piece).Transform.AffineInverse();
            List<Dictionary<string, object>> all = (List<Dictionary<string, object>>)snapshot["seats"];
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>(all.Count);
            foreach (Dictionary<string, object> entry in all)
            {
                if ((int)entry["piece"] == piece)
                {
                    seats.Add(entry);
                    continue;
                }

                Dictionary<string, object> made = new Dictionary<string, object>(entry);
                Transform3D from = pose.OfPiece((int)entry["piece"]).Transform;
                Basis turn = into.Basis * from.Basis;
                foreach (string key in SeatPoints)
                {
                    made[key] = into * (from * (Vec3)entry[key]);
                }

                foreach (string key in SeatSpeeds)
                {
                    made[key] = turn * (Vec3)entry[key];
                }

                made["surface"] = Surfaces.None;
                seats.Add(made);
            }

            Dictionary<string, object> seen = new Dictionary<string, object>(snapshot);
            seen["seats"] = seats;
            return seen;
        }

        /// <summary>
        /// A layout cut to a span along her, its structure the piece's (PieceStructure): every
        /// platform, ramp, wall and room cut at the span's ends and every deck torn back tear
        /// metres from an end that is a cut — not one of hers, ends — a stair cut keeping its
        /// slope; railings and ladders cut with their decks, each numbered among the piece's,
        /// rails filled with the railing of hers each is; a round blocker kept where its middle
        /// stands. Her crates and spawns all kept, numbered as hers. Exact keeps an area that
        /// lies wholly within the span as it was, where the Godot game, and so the match, works
        /// its numbers again (Drawn).
        /// </summary>
        public static ShipLayout Cut(
            ShipLayout layout, ShipStructure? structure, Vec2 span, Vec2 ends, double tear, List<int> rails, bool exact = false)
        {
            double low = span.X > ends.X + Sliver ? span.X + tear : double.NegativeInfinity;
            double high = span.Y < ends.Y - Sliver ? span.Y - tear : double.PositiveInfinity;
            ShipLayout made = new ShipLayout();
            made.Freeboard = layout.Freeboard;
            made.DeckThickness = layout.DeckThickness;
            made.MinSeats = layout.MinSeats;
            made.MaxSeats = layout.MaxSeats;
            made.Dressed = layout.Dressed;
            made.WhiteAbove = layout.WhiteAbove;
            made.Spawns = layout.Spawns;
            made.Props = layout.Props;
            made.Structure = structure;
            List<int> kept = new List<int>();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = CutArea(platform.Area, low, high, exact);
                kept.Add(area.Size.X > Sliver ? made.Platforms.Count : -1);
                if (area.Size.X > Sliver)
                {
                    ShipPlatform piece = platform.Copy();
                    piece.Area = area;
                    made.Platforms.Add(piece);
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                Rect2 area = CutArea(ramp.Area, low, high, exact);
                if (area.Size.X <= Sliver)
                {
                    continue;
                }

                ShipRamp piece = ramp.Copy();
                piece.Area = area;
                if (ramp.Axis == ShipRamp.RampAxis.X && !(exact && area.Equals(ramp.Area)))
                {
                    piece.StartHeight = ramp.HeightAt(area.Position.X, area.Position.Y);
                    piece.EndHeight = ramp.HeightAt(area.End.X, area.Position.Y);
                }

                made.Ramps.Add(piece);
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    if (blocker.Centre.X >= low && blocker.Centre.X <= high)
                    {
                        made.Blockers.Add(blocker);
                    }

                    continue;
                }

                Rect2 area = CutArea(blocker.Area, low, high, exact);
                if (area.Size.X > Sliver)
                {
                    ShipBlocker piece = blocker.Copy();
                    piece.Area = area;
                    made.Blockers.Add(piece);
                }
            }

            for (int index = 0; index < layout.Railings.Count; index++)
            {
                ShipRailing railing = layout.Railings[index];
                if (CutEdge(railing.Platform, railing.From, railing.To, kept, low, high, out int on, out Vec2 from, out Vec2 to))
                {
                    ShipRailing piece = railing.Copy();
                    piece.Platform = on;
                    piece.From = from;
                    piece.To = to;
                    made.Railings.Add(piece);
                    rails.Add(index);
                }
            }

            foreach (ShipLadder ladder in layout.Ladders)
            {
                if (CutEdge(ladder.Platform, ladder.From, ladder.To, kept, low, high, out int on, out Vec2 from, out Vec2 to))
                {
                    ShipLadder piece = ladder.Copy();
                    piece.Platform = on;
                    piece.From = from;
                    piece.To = to;
                    made.Ladders.Add(piece);
                }
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                Rect2 area = CutArea(room.Area, low, high, exact);
                if (area.Size.X > Sliver)
                {
                    ShipRoom piece = room.Copy();
                    piece.Area = area;
                    made.Rooms.Add(piece);
                }
            }

            return made;
        }

        /// <summary>
        /// An area (x/z) cut to run from a low to a high along her: its width none where
        /// nothing of it lies there; with exact, the very area where it lies all within them.
        /// </summary>
        private static Rect2 CutArea(Rect2 area, double low, double high, bool exact)
        {
            if (exact && area.Position.X >= low && area.End.X <= high)
            {
                return area;
            }

            double from = SimMath.Max(area.Position.X, low);
            double to = SimMath.Min(area.End.X, high);
            return new Rect2(from, area.Position.Y, SimMath.Max(to - from, 0.0), area.Size.Y);
        }

        /// <summary>
        /// A railing or a ladder — its platform, from and to — cut to run from a low to a high
        /// along her, on its platform as kept numbers the piece's; false where its platform or
        /// its whole run is gone. (The Godot game hands back the edge's copy, either's; here
        /// what to make it of.)
        /// </summary>
        private static bool CutEdge(
            int edgePlatform,
            Vec2 edgeFrom,
            Vec2 edgeTo,
            List<int> kept,
            double low,
            double high,
            out int platform,
            out Vec2 from,
            out Vec2 to)
        {
            platform = kept[edgePlatform];
            from = edgeFrom;
            to = edgeTo;
            if (platform == -1)
            {
                return false;
            }

            if (from.X == to.X)
            {
                if (from.X < low || from.X > high)
                {
                    return false;
                }
            }
            else
            {
                double start = SimMath.Clamp(SimMath.Min(from.X, to.X), low, high);
                double end = SimMath.Clamp(SimMath.Max(from.X, to.X), low, high);
                if (end - start <= Sliver)
                {
                    return false;
                }

                bool forward = to.X > from.X;

                // As Godot's Vector2 holds them: a cut's x is no 32-bit float (Vec2.Held).
                from = new Vec2(forward ? start : end, from.Y).Held();
                to = new Vec2(forward ? end : start, to.Y).Held();
            }

            return true;
        }

        /// <summary>Whether two lists hold the same numbers in the same order.</summary>
        private static bool SameInts(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}

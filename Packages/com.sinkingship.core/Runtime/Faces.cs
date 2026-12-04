using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Every face of the ship's boxes as a surface (§5b.3, D6, D8, SH32): the tops and
    /// undersides of her decks, both sides of every wall and blocker, and the outside of her
    /// hull. Every face in the data is square to one of her axes, so "up in the ship" is the
    /// axis nearest the world's up, and the match moves along it: in that axis's frame —
    /// its up the frame's y, its plane the frame's x/z — the faces turned up are floors, the
    /// faces turned down ceilings, the rest walls, and a doorway in a face now a floor is a
    /// hole. Each frame's ship is a layout of her solids as boxes, its floors slabs over
    /// them, asked through a Surfaces of its own — the same door, its searches run along
    /// that axis. Her own layout is the frame of her decks, unchanged. Stairs are floors
    /// only there, and railings, ladders and crates stand only there. The watertight doors
    /// she shuts at the hit stand in every other frame as they do on her decks (DoorLeaves):
    /// each leaf a box as far across its doorway as the pose has it, none once it has given
    /// way.
    ///
    /// The frame changes only once the floor it has tilts past brace_holds_to — the top of
    /// the band where nobody walks (BrawlRules) — and then to the axis nearest up: a ship
    /// lolling at 45° does not flip a match between two frames, and a brace holds where it
    /// is through the band.
    /// </summary>
    public sealed class Faces
    {
        /// <summary>
        /// Which of her directions points up: her deck (upright), her keel (upside down), her
        /// starboard or port side (on her beam ends), her bow or her stern (on end).
        /// </summary>
        public enum Up
        {
            Deck,
            Keel,
            Starboard,
            Port,
            Bow,
            Stern,
        }

        /// <summary>How many ways up there are.</summary>
        public const int UpCount = 6;

        /// <summary>
        /// Her hull's outside, as boxes cut from her sections (est.): bands this tall up her
        /// side from her keel to her deck edge, each a plate this thick inside her shell; the
        /// deck edge is the highest outline point within EdgeShare of her widest; bands
        /// within Same of each other in breadth are one plate.
        /// </summary>
        public const double Band = 0.25;
        public const double Plate = 0.1;
        public const double EdgeShare = 0.95;
        public const double Same = 0.05;

        /// <summary>A watertight door's leaf, shut across its doorway, as a box this thick.</summary>
        public const double LeafThickness = 0.05;

        /// <summary>A frame as it is built: its layout and the Surfaces built over it.</summary>
        public sealed class Frame
        {
            public readonly ShipLayout Layout;
            public readonly Surfaces Surfaces;

            public Frame(ShipLayout layout, Surfaces surfaces)
            {
                Layout = layout;
                Surfaces = surfaces;
            }
        }

        private readonly ShipLayout _layout;
        private readonly Surfaces _deck;

        /// <summary>
        /// The tilt a frame's floor keeps it to, in degrees (BrawlRules.brace_holds_to), and
        /// whether a match turns from her decks at all (SeaPhysics.capsized_movement).
        /// </summary>
        private readonly double _keepDeg;
        private readonly bool _turns;

        /// <summary>
        /// Her solids in ship space, as boxes: her decks as slabs, her blockers and her hull's
        /// plates.
        /// </summary>
        private readonly List<Aabb> _solids = new List<Aabb>();

        /// <summary>The watertight doors the ship shuts at the hit, in her structure's order.</summary>
        private readonly List<ShipOpening> _doors = new List<ShipOpening>();

        /// <summary>
        /// Per frame, built the first time it is asked for: its Surfaces and its layout, built
        /// again when a leaf has moved, and how far each door was shut in them; its cells.
        /// </summary>
        private readonly Dictionary<int, Surfaces> _surfaces = new Dictionary<int, Surfaces>();
        private readonly Dictionary<int, ShipLayout> _layouts = new Dictionary<int, ShipLayout>();
        private readonly Dictionary<int, double[]> _shut = new Dictionary<int, double[]>();
        private readonly Dictionary<int, CellMap> _cells = new Dictionary<int, CellMap>();

        /// <summary>
        /// The stock its solids and frames are kept in for every reader of the match, and the
        /// piece of her it is (ShapeStock); none for faces of their own.
        /// </summary>
        private readonly ShapeStock? _stock;
        private readonly int _piece;

        /// <summary>
        /// The faces of a layout, whose own frame the deck answers for, with the watertight
        /// doors the ship shuts at the hit. A frame keeps to keepDeg of tilt; without turns a
        /// match stands on her decks. Given a stock, its solids and frames are a piece's there,
        /// built by whoever asks first.
        /// </summary>
        public Faces(ShipLayout layout, Surfaces deck, double keepDeg, bool turns, ShapeStock? stock = null, int piece = 0)
        {
            _layout = layout;
            _deck = deck;
            _keepDeg = keepDeg;
            _turns = turns;
            _stock = stock;
            _piece = piece;
            if (stock != null)
            {
                Faces built = stock.Take(ShapeStock.Key("faces", piece), () => new Faces(layout, deck, keepDeg, turns));
                _solids = built._solids;
                _doors = built._doors;
                return;
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                _solids.Add(
                    Solid(
                        new Vec3(area.Position.X, platform.Height - layout.DeckThickness, area.Position.Y),
                        new Vec3(area.Size.X, layout.DeckThickness, area.Size.Y)));
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Rect2 area = blocker.Area;
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    area = new Rect2(blocker.Centre - (Vec2.One * blocker.Radius), Vec2.One * blocker.Radius * 2.0);
                }

                _solids.Add(
                    Solid(
                        new Vec3(area.Position.X, blocker.Bottom, area.Position.Y),
                        new Vec3(area.Size.X, blocker.Top - blocker.Bottom, area.Size.Y)));
            }

            if (layout.Structure == null)
            {
                return;
            }

            Hull(layout.Structure);
            foreach (ShipOpening door in layout.Structure.Openings)
            {
                if (door.ShutsAtHit)
                {
                    _doors.Add(door);
                }
            }
        }

        /// <summary>
        /// The frame a match on her stands in under a pose, having stood in another (UpAfter,
        /// as her keep and her stage say).
        /// </summary>
        public int UpAt(ShipPose pose, int current)
        {
            return _turns ? UpAfter(pose, current, _keepDeg) : current;
        }

        /// <summary>
        /// The frame a match stands in under a pose, having stood in another: that one while
        /// its floor is tilted no further than keepDeg from level, else the axis nearest the
        /// world's up — ties to the first of Up's order.
        /// </summary>
        public static int UpAfter(ShipPose pose, int current, double keepDeg)
        {
            Vec3 worldUp = (pose.Transform.Basis.Inverse() * Vec3.Up).Normalized();
            if (worldUp.Dot(Axis(current)) >= SimMath.Cos(SimMath.DegToRad(keepDeg)))
            {
                return current;
            }

            int nearest = (int)Up.Deck;
            for (int up = 0; up < UpCount; up++)
            {
                if (worldUp.Dot(Axis(up)) > worldUp.Dot(Axis(nearest)))
                {
                    nearest = up;
                }
            }

            return nearest;
        }

        /// <summary>Her axis that is a frame's up, in ship space.</summary>
        public static Vec3 Axis(int up)
        {
            return ToShip(up) * Vec3.Up;
        }

        /// <summary>
        /// The rotation from ship space to a frame's: square to her axes, so a point's numbers
        /// are only moved and turned in sign — nothing is rounded.
        /// </summary>
        public static Basis ToFrame(int up)
        {
            switch ((Up)up)
            {
                case Up.Keel:
                    return Columns(new Vec3(1, 0, 0), new Vec3(0, -1, 0), new Vec3(0, 0, -1));
                case Up.Starboard:
                    return Columns(new Vec3(1, 0, 0), new Vec3(0, 0, -1), new Vec3(0, 1, 0));
                case Up.Port:
                    return Columns(new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(0, -1, 0));
                case Up.Bow:
                    return Columns(new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(0, 0, 1));
                case Up.Stern:
                    return Columns(new Vec3(0, -1, 0), new Vec3(1, 0, 0), new Vec3(0, 0, 1));
            }

            return Basis.Identity;
        }

        public static Basis ToShip(int up)
        {
            return ToFrame(up).Transposed();
        }

        /// <summary>
        /// A pose as a frame reads it: the same ship and water, its points in that frame — its
        /// heights along that up, its gravity turned into it, its slope that of the frame's
        /// floors. Her funnels' falls stay her decks': their strips are laid on them
        /// (FallenFunnels), so no other frame meets one.
        /// </summary>
        public ShipPose Framed(ShipPose pose, int up)
        {
            if (up == (int)Up.Deck)
            {
                return pose;
            }

            ShipPose made = new ShipPose(
                pose.Sink, pose.TrimDeg, pose.HeelDeg, pose.Transform * new Transform3D(ToShip(up), Vec3.Zero));
            made.Levels = pose.Levels;
            made.Pockets = pose.Pockets;
            if (pose.Cells != null)
            {
                if (!_cells.ContainsKey(up))
                {
                    _cells[up] = pose.Cells.Framed(ToShip(up));
                }

                made.Cells = _cells[up];
            }

            pose.ShareFronts(made);
            made.FrontFrame = pose.FrontFrame * ToShip(up);
            made.Lit = pose.Lit;
            made.DoorsShut = pose.DoorsShut;
            made.Opened = pose.Opened;
            made.Collapsed = pose.Collapsed;
            made.Collapsing = pose.Collapsing;
            made.BrokenRailings = pose.BrokenRailings;
            made.LurchWarning = pose.LurchWarning;
            made.Lurch = pose.Lurch;
            return made;
        }

        /// <summary>
        /// The Surfaces of a frame: her own for her decks', else her solids' and the watertight
        /// doors' leaves as far across as a pose has them (DoorLeaves.ShutIn) — built again only
        /// once a leaf has moved; without a pose, as last built. A jammed door, or one before
        /// the hit, the pose has open.
        /// </summary>
        public Surfaces Surfaces(int up, ShipPose? pose = null)
        {
            if (up == (int)Up.Deck)
            {
                return _deck;
            }

            if (pose == null && _surfaces.ContainsKey(up))
            {
                return _surfaces[up];
            }

            double[] shut = ShutOf(pose);
            if (!_surfaces.ContainsKey(up) || !SameShares(_shut[up], shut))
            {
                _shut[up] = shut;

                // A frame is kept in the stock only with every door's leaf at rest, open or shut:
                // one sliding would keep a frame for every tick it slides.
                Frame made = _stock != null && AtRest(shut) ? Stocked(up, shut) : FrameBuilt(up, shut);
                _layouts[up] = made.Layout;
                _surfaces[up] = _stock != null ? new Surfaces(made.Layout, null, made.Surfaces) : made.Surfaces;
            }

            return _surfaces[up];
        }

        /// <summary>
        /// A frame with each door so far shut as the stock keeps it: taken from it, built there
        /// first if none is. A method of its own, so that only a frame taken makes the closure
        /// its building reads: Surfaces() is asked many times a tick of frames built already.
        /// </summary>
        private Frame Stocked(int up, double[] shut)
        {
            return _stock!.Take(ShapeStock.Key("frame", _piece, up, shut), () => FrameBuilt(up, shut));
        }

        /// <summary>
        /// Keeps a frame with each door so far shut in the stock, as Surfaces() builds it
        /// there: a ShapeWarmer's, ahead of any reader.
        /// </summary>
        public void StockFrame(int up, double[] shut)
        {
            if (_stock != null && AtRest(shut))
            {
                _stock.Take(ShapeStock.Key("frame", _piece, up, shut), () => FrameBuilt(up, shut));
            }
        }

        /// <summary>
        /// A frame with each door so far shut, as Surfaces() builds it: its layout and a
        /// Surfaces of its own over it — a reader's to keep (Adopt).
        /// </summary>
        public Frame FrameOf(int up, double[] shut)
        {
            if (_stock == null || !AtRest(shut))
            {
                return FrameBuilt(up, shut);
            }

            Frame made = _stock.Take(ShapeStock.Key("frame", _piece, up, shut), () => FrameBuilt(up, shut));
            return new Frame(made.Layout, new Surfaces(made.Layout, null, made.Surfaces));
        }

        /// <summary>
        /// Takes a layout and a Surfaces (FrameOf) as a frame with each door so far shut, as
        /// if Surfaces() had built them.
        /// </summary>
        public void Adopt(int up, double[] shut, ShipLayout layout, Surfaces surfaces)
        {
            _shut[up] = shut;
            _layouts[up] = layout;
            _surfaces[up] = surfaces;
        }

        /// <summary>Whether a frame is built with each door so far shut.</summary>
        public bool Holds(int up, double[] shut)
        {
            return _surfaces.ContainsKey(up) && SameShares(_shut[up], shut);
        }

        /// <summary>
        /// How far each watertight door is shut under a pose (DoorLeaves.ShutIn), as Surfaces()
        /// builds a frame's leaves: all open without a pose.
        /// </summary>
        public double[] ShutOf(ShipPose? pose)
        {
            double[] shut = new double[_doors.Count];
            for (int door = 0; door < _doors.Count; door++)
            {
                shut[door] = pose == null ? 0.0 : DoorLeaves.ShutIn(pose, _doors[door].Name);
            }

            return shut;
        }

        /// <summary>
        /// A frame with each door so far shut: its layout and the Surfaces built over it.
        /// </summary>
        private Frame FrameBuilt(int up, double[] shut)
        {
            ShipLayout layout = FramedLayout(up, shut);
            return new Frame(layout, new Surfaces(layout, _deck.Rules));
        }

        /// <summary>
        /// Whether every door, so far shut (ShutOf), stands at rest, open or shut: a frame kept
        /// in the stock.
        /// </summary>
        public static bool AtRest(double[] shut)
        {
            foreach (double share in shut)
            {
                if (share != 0.0 && share != 1.0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Her layout in a frame: her own for her decks', else that of the frame's Surfaces as
        /// last built (Surfaces).
        /// </summary>
        public ShipLayout Layout(int up)
        {
            if (up == (int)Up.Deck)
            {
                return _layout;
            }

            Surfaces(up);
            return _layouts[up];
        }

        /// <summary>
        /// Her layout in a frame, each door so far shut: each solid a box blocker in that frame
        /// and its top a slab of a floor over it, then each door's leaf (DoorLeaves.Leaf) a box
        /// blocker, there or not — numbered after every solid, so that no surface's number moves
        /// with a leaf — and nothing else.
        /// </summary>
        private ShipLayout FramedLayout(int up, double[] shut)
        {
            ShipLayout made = new ShipLayout();
            made.Freeboard = _layout.Freeboard;
            made.DeckThickness = _layout.DeckThickness;
            made.MinSeats = _layout.MinSeats;
            made.MaxSeats = _layout.MaxSeats;
            Basis turn = ToFrame(up);
            foreach (Aabb solid in _solids)
            {
                ShipBlocker blocker = Blocker(turn, solid);
                made.Blockers.Add(blocker);
                ShipPlatform top = new ShipPlatform();
                top.Area = blocker.Area;
                top.Height = blocker.Top;
                top.Slab = true;
                made.Platforms.Add(top);
            }

            for (int door = 0; door < _doors.Count; door++)
            {
                Aabb leaf = DoorLeaves.Leaf(_doors[door], shut[door], LeafThickness);
                made.Blockers.Add(Blocker(turn, Solid(leaf.Position, leaf.Size)));
            }

            return made;
        }

        /// <summary>A box, in ship space, as a box blocker in the frame a turn takes it to.</summary>
        private static ShipBlocker Blocker(Basis turn, Aabb box)
        {
            // A box's end is the 32-bit sum Godot's AABB has it as (Solid).
            Vec3 a = turn * box.Position;
            Vec3 b = turn * (box.Position + box.Size).Held();
            Vec3 low = a.Min(b);
            Vec3 high = a.Max(b);
            ShipBlocker blocker = new ShipBlocker();
            blocker.Shape = ShipBlocker.BlockerShape.Box;
            blocker.Area = new Rect2(low.X, low.Z, high.X - low.X, high.Z - low.Z);
            blocker.Bottom = low.Y;
            blocker.Top = high.Y;
            return blocker;
        }

        /// <summary>Moves a player's points from ship space into a frame's.</summary>
        public static void Into(PlayerState player, int up)
        {
            Turned(player, ToFrame(up));
        }

        /// <summary>Moves a player's points from a frame's into ship space.</summary>
        public static void OutOf(PlayerState player, int up)
        {
            Turned(player, ToShip(up));
        }

        /// <summary>
        /// A seat's entry's points and speeds, by key: what FramedSnapshot turns into a frame, in
        /// this order. Never changed.
        /// </summary>
        private static readonly string[] SeatVectors = { "pos", "vel", "held_vel", "climb_to" };

        /// <summary>
        /// A snapshot with its seats' points in a frame — the one a seat of it stands in
        /// (MatchState.UpOf): what a reader that asks that frame's Surfaces about them reads —
        /// a bot's view, the HUD's crosshair. Itself on her decks.
        /// </summary>
        public static Dictionary<string, object> FramedSnapshot(Dictionary<string, object> snapshot, int up)
        {
            if (up == (int)Up.Deck)
            {
                return snapshot;
            }

            Basis turn = ToFrame(up);
            List<Dictionary<string, object>> all = (List<Dictionary<string, object>>)snapshot["seats"];
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>(all.Count);
            foreach (Dictionary<string, object> entry in all)
            {
                Dictionary<string, object> made = new Dictionary<string, object>(entry);
                foreach (string key in SeatVectors)
                {
                    made[key] = turn * (Vec3)entry[key];
                }

                seats.Add(made);
            }

            Dictionary<string, object> framed = new Dictionary<string, object>(snapshot);
            framed["seats"] = seats;
            return framed;
        }

        private static void Turned(PlayerState player, Basis turn)
        {
            player.Pos = turn * player.Pos;
            player.Vel = turn * player.Vel;
            player.HeldVel = turn * player.HeldVel;
            player.ClimbTo = turn * player.ClimbTo;
        }

        /// <summary>
        /// Her hull's outside from a structure's sections: per section and side, a plate inside
        /// her shell for every band up her from her keel to her deck edge, the bands whose
        /// breadths stand within Same of the next's run together as one.
        /// </summary>
        private void Hull(ShipStructure structure)
        {
            foreach (HullSection section in structure.Sections)
            {
                double low = double.PositiveInfinity;
                foreach (Vec2 point in section.Outline)
                {
                    low = SimMath.Min(low, point.Y);
                }

                foreach (int side in new[] { -1, 1 })
                {
                    double edge = DeckEdge(section, side);
                    List<double> heights = new List<double> { low };
                    while (heights[heights.Count - 1] < edge)
                    {
                        heights.Add(SimMath.Min(heights[heights.Count - 1] + Band, edge));
                    }

                    double[] shells = section.ShellsAt(heights.ToArray(), side);
                    double from = low;
                    double inner = double.PositiveInfinity;
                    double outer = double.NegativeInfinity;
                    double y = low;
                    for (int band = 0; band < heights.Count - 1; band++)
                    {
                        double next = heights[band + 1];
                        double at = SimMath.Abs(shells[band]);
                        double to = SimMath.Abs(shells[band + 1]);
                        if (double.IsNaN(at) || double.IsNaN(to))
                        {
                            break;
                        }

                        double bandIn = SimMath.Min(at, to);
                        double bandOut = SimMath.Max(at, to);
                        if (outer > double.NegativeInfinity
                            && (SimMath.Abs(bandIn - inner) > Same || SimMath.Abs(bandOut - outer) > Same))
                        {
                            PlateOf(section, side, from, y, inner, outer);
                            from = y;
                            inner = bandIn;
                            outer = bandOut;
                        }
                        else
                        {
                            inner = SimMath.Min(inner, bandIn);
                            outer = SimMath.Max(outer, bandOut);
                        }

                        y = next;
                    }

                    if (outer > double.NegativeInfinity)
                    {
                        PlateOf(section, side, from, y, inner, outer);
                    }
                }
            }
        }

        /// <summary>
        /// A plate of a section's length on a side from a bottom to a top, Plate inside an
        /// inner breadth out to an outer.
        /// </summary>
        private void PlateOf(HullSection section, int side, double bottom, double top, double inner, double outer)
        {
            double near = (inner - Plate) * side;
            double far = outer * side;
            _solids.Add(
                Solid(
                    new Vec3(section.X - (section.Length * 0.5), bottom, SimMath.Min(near, far)),
                    new Vec3(section.Length, top - bottom, SimMath.Abs(far - near))));
        }

        /// <summary>
        /// How high a section's deck edge stands on a side: its outline's highest point within
        /// EdgeShare of its widest that side.
        /// </summary>
        private static double DeckEdge(HullSection section, int side)
        {
            double widest = 0.0;
            foreach (Vec2 point in section.Outline)
            {
                widest = SimMath.Max(widest, point.X * side);
            }

            double edge = double.NegativeInfinity;
            foreach (Vec2 point in section.Outline)
            {
                if (point.X * side >= widest * EdgeShare)
                {
                    edge = SimMath.Max(edge, point.Y);
                }
            }

            return edge;
        }

        /// <summary>
        /// A box of hers as Godot's AABB holds it, each number the 32-bit float nearest it: her
        /// solids are her own shape, and two that touch must touch in every frame (Vec3.Held).
        /// </summary>
        private static Aabb Solid(Vec3 position, Vec3 size)
        {
            return new Aabb(position.Held(), size.Held());
        }

        /// <summary>The basis whose columns are three vectors: Godot's Basis(x, y, z).</summary>
        private static Basis Columns(Vec3 x, Vec3 y, Vec3 z)
        {
            return new Basis(x, y, z).Transposed();
        }

        /// <summary>Whether two lists of shares are the same, number for number.</summary>
        private static bool SameShares(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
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

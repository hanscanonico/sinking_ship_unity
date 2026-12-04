using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her doors, from her layout alone. A doorway is what her data has as one — a gap a body
    /// walks through between two walls of one line, from the floor to the wall over it
    /// (Doorways); a gap with no wall over it is a passage, not a door —, and it is dressed
    /// as what it leads to: a watertight door's
    /// in a heavy riveted frame, its leaf StructureView's to slide; a steel weathertight
    /// door's where it opens on the weather or on her working spaces; a panelled wooden
    /// door's between rooms people live in. A frame is laid on both faces of the wall from
    /// short pieces to the doorway's own width and height; a leaf is its model scaled a
    /// little to them and stands open, back against the wall, where the layout leaves it
    /// wall to lie on and nothing in its way — over a window only where there is no wall
    /// clear of one, and that window's frame is then left off the face (PortFittings) —:
    /// her doors are doorways in the sim, open and never shut, but the watertight ones. Nothing here closes or widens a way: the frame
    /// stands on the wall round the gap, and the leaf where no body's centre can come.
    /// The sizes are the models' (tools/models/doors.py).
    /// </summary>
    public static class DoorFittings
    {
        public const string Sliding = "wt_leaf";

        /// <summary>The doorway the models were made for, which a leaf is scaled from.</summary>
        public const float Wide = 1.1f;
        public const float High = 2.1f;

        /// <summary>A steel leaf's hinge pin: how far proud of the wall and outside the jamb; a wooden leaf's: how far proud.</summary>
        public const float PinOut = 0.085f;
        public const float PinAside = 0.045f;
        public const float WoodPinOut = 0.012f;

        /// <summary>How long a piece of the steel frame's run is, how far its corner piece reaches along each leg, and how wide its band is.</summary>
        public const float Bar = 0.15f;
        public const float Corner = 0.26f;
        public const float Band = 0.06f;

        /// <summary>How far a leaf stands open, in degrees, and how far off the wall its far edge then comes at the most.</summary>
        public const float OpenDeg = 176f;
        public const double LeafOff = 0.2;

        /// <summary>A wall is a box no thicker than this, a doorway a gap in it between these widths and at least so high.</summary>
        public const double WallThick = 0.3;
        public const double Narrowest = 0.55;
        public const double Widest = 1.6;
        public const double Lowest = 1.7;

        /// <summary>The highest door: a doorway higher has a board over its door.</summary>
        public const double Tallest = 2.2;

        private const double Near = 0.011;

        public enum Kind
        {
            Watertight,
            Steel,
            Wood,
        }

        public sealed class Doorway
        {
            /// <summary>Whether its wall runs along the sim's x, the doorway flat across z; else along z.</summary>
            public bool AlongX;

            /// <summary>Its two jambs along the wall, the wall's two faces across it, its sill and its head.</summary>
            public double From;
            public double To;
            public double Low;
            public double High;
            public double Sill;
            public double Head;

            /// <summary>How far the wall runs unbroken before its first jamb and after its second.</summary>
            public double Before;
            public double After;
            public Kind Kind;

            public double Width => To - From;

            /// <summary>A point of ship space on the wall's line: so far along it, so far across, so high.</summary>
            public Vec3 Point(double along, double across, double height)
            {
                return AlongX ? new Vec3(along, height, across) : new Vec3(across, height, along);
            }
        }

        /// <summary>Every doorway of a layout, each with the kind of door it is dressed as.</summary>
        public static List<Doorway> Doorways(ShipLayout layout)
        {
            List<Doorway> found = new List<Doorway>();
            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            List<ShipBlocker> walls = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box
                    && Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) <= WallThick)
                {
                    walls.Add(blocker);
                }
            }

            // The walls by the line they stand on, so a wall's fellows are looked for among
            // those of its line alone: a large ship has thousands of walls.
            Lines lines = new Lines(walls);
            foreach (ShipBlocker first in walls)
            {
                if (first.Top - first.Bottom < Lowest)
                {
                    continue;
                }

                foreach (bool alongX in new[] { true, false })
                {
                    if (Thick(first, alongX) > WallThick)
                    {
                        continue;
                    }

                    ShipBlocker? second = null;
                    List<ShipBlocker> fellows = lines.Of(first, alongX);
                    foreach (ShipBlocker other in fellows)
                    {
                        // The next wall of the same line standing on the same floor.
                        if (other == first
                            || other.Top - other.Bottom < Lowest
                            || !SameLine(first, other, alongX)
                            || Math.Abs(other.Bottom - first.Bottom) > Near
                            || Start(other, alongX) < End(first, alongX) - Near)
                        {
                            continue;
                        }

                        if (second == null || Start(other, alongX) < Start(second, alongX))
                        {
                            second = other;
                        }
                    }

                    if (second == null)
                    {
                        continue;
                    }

                    double from = End(first, alongX);
                    double to = Start(second, alongX);
                    if (to - from < Narrowest || to - from > Widest)
                    {
                        continue;
                    }

                    Doorway doorway = new Doorway
                    {
                        AlongX = alongX,
                        From = from,
                        To = to,
                        Low = alongX ? first.Area.Position.Y : first.Area.Position.X,
                        High = alongX ? first.Area.End.Y : first.Area.End.X,
                        Sill = first.Bottom,
                        Before = from - Start(first, alongX),
                        After = End(second, alongX) - to,
                    };
                    double middle = (from + to) * 0.5;
                    double across = (doorway.Low + doorway.High) * 0.5;
                    Vec3 centre = doorway.Point(middle, across, doorway.Sill);
                    if (!Floored(layout, new Vec2(centre.X, centre.Z), doorway.Sill))
                    {
                        continue;
                    }

                    // Its head: the wall over the gap. A gap open to the deckhead is a passage.
                    double head = double.PositiveInfinity;
                    foreach (ShipBlocker over in fellows)
                    {
                        if (SameLine(first, over, alongX)
                            && over.Bottom >= doorway.Sill + Lowest
                            && Start(over, alongX) < to - Near
                            && End(over, alongX) > from + Near)
                        {
                            head = Math.Min(head, over.Bottom);
                        }
                    }

                    doorway.Head = head;
                    if (double.IsInfinity(head) || head - doorway.Sill < Lowest)
                    {
                        continue;
                    }

                    doorway.Kind = KindOf(layout, cells, doorway);
                    found.Add(doorway);
                }
            }

            return found;
        }

        /// <summary>
        /// Her doorways and their leaves laid out before any is set down (Lay): every doorway of
        /// her layout (Doorways), the face and the jamb each leaf lies open against where its
        /// doorway has one (Leaf), and where every leaf lies, in that order — what Dress sets down,
        /// a run of doorways at a time on workers side by side (ShipFittings), and what PortFittings
        /// and her rooms' fittings keep clear of (Fittings.Leaves), given them before they are dressed.
        /// </summary>
        public sealed class Laid
        {
            public readonly List<Doorway> Doorways;

            /// <summary>Each doorway's leaf: the face it lies against (0 its low face, 1 its high), and whether at its From jamb; -1 for no leaf.</summary>
            public readonly int[] Faces;
            public readonly bool[] AtFrom;

            /// <summary>Where each leaf lies open, a rectangle of her plan, and the height of its sill, in her doorways' order.</summary>
            public readonly List<Rect2> Leaves = new List<Rect2>();
            public readonly List<double> LeavesAt = new List<double>();

            public Laid(List<Doorway> doorways)
            {
                Doorways = doorways;
                Faces = new int[doorways.Count];
                AtFrom = new bool[doorways.Count];
            }
        }

        /// <summary>
        /// Her doorways laid out, each leaf on the first face and the first jamb with the wall to
        /// carry it (Leaf) and clear of every leaf laid before it, in her doorways' order: null where
        /// the kit has no frames, and nothing is dressed.
        /// </summary>
        public static Laid? Lay(Fittings fittings)
        {
            ShipLayout layout = fittings.Layout;
            ModelKit kit = fittings.Kit;
            if (!kit.Has("steel_frame_bar") || !kit.Has("wood_frame_bar"))
            {
                return null;
            }

            Laid laid = new Laid(Doorways(layout));
            Standing standing = new Standing(layout);
            for (int at = 0; at < laid.Doorways.Count; at++)
            {
                Doorway doorway = laid.Doorways[at];
                laid.Faces[at] = -1;
                if (doorway.Kind != Kind.Watertight)
                {
                    Leaf(fittings, laid, at, standing);
                }
            }

            return laid;
        }

        /// <summary>Every doorway's frame, and its leaf where it has the wall to lie open on; where every leaf lies kept (Fittings.Leaves).</summary>
        public static void Dress(Fittings fittings)
        {
            Laid? laid = Lay(fittings);
            if (laid == null)
            {
                return;
            }

            fittings.Leaves.AddRange(laid.Leaves);
            fittings.LeavesAt.AddRange(laid.LeavesAt);
            Dress(fittings, laid, 0, laid.Doorways.Count);
        }

        /// <summary>
        /// The doorways laid out (Lay) from the first given up to the end given set down, in turn:
        /// each one's frame, and its leaf where one was laid — set down as Dress sets them down, but
        /// not where they lie (Fittings.Leaves), which whoever laid them out keeps.
        /// </summary>
        public static void Dress(Fittings fittings, Laid laid, int first, int end)
        {
            for (int at = first; at < end; at++)
            {
                Doorway doorway = laid.Doorways[at];
                Vector3 along = Axes.Point(doorway.Point(1.0, 0.0, 0.0));
                Vector3 up = Vector3.up;
                float width = (float)doorway.Width;
                float door = (float)Math.Min(doorway.Head - doorway.Sill, doorway.Head - doorway.Sill > Tallest ? High : Tallest);
                float over = (float)(doorway.Head - doorway.Sill) - door;
                float thick = (float)(doorway.High - doorway.Low);
                for (int side = 0; side < 2; side++)
                {
                    double face = side == 0 ? doorway.Low : doorway.High;
                    Vector3 outward = Axes.Point(doorway.Point(0.0, side == 0 ? -1.0 : 1.0, 0.0));
                    Vector3 from = Axes.Point(doorway.Point(doorway.From, face, doorway.Sill));
                    Vector3 to = Axes.Point(doorway.Point(doorway.To, face, doorway.Sill));
                    bool inside = fittings.Inside(((from + to) * 0.5f) + (outward * 0.3f) + (up * 1f));
                    if (doorway.Kind == Kind.Wood)
                    {
                        Wooden(fittings, from, to, along, outward, up, width, door, inside);
                    }
                    else
                    {
                        Steel(fittings, from, to, along, outward, up, width, door, inside, doorway.Kind == Kind.Watertight);
                    }

                    if (side == 0 && doorway.Kind == Kind.Wood)
                    {
                        // The board that lines the doorway through the wall, and the one over the door.
                        Vector3 sized = new Vector3(1f, thick, door);
                        fittings.Add("wood_lining", Fittings.Stand(from, along, outward, up, sized), inside);
                        fittings.Add("wood_lining", Fittings.Stand(to, -along, outward, up, sized), inside);
                        fittings.Add(
                            "wood_lining",
                            Fittings.Stand(from + (up * door), -up, outward, along, new Vector3(1f, thick, width)),
                            inside);
                    }

                    if (side == 0 && over > 0.02f)
                    {
                        fittings.Add(
                            "wood_transom",
                            Fittings.Stand(from + (up * door), along, outward, up, new Vector3(width, thick / 0.07f, over)),
                            inside,
                            null,
                            doorway.Kind == Kind.Wood ? (Finish?)null : (doorway.Kind == Kind.Watertight ? Finish.Iron : Finish.White));
                    }
                }

                if (laid.Faces[at] >= 0)
                {
                    Leaf(fittings, doorway, door, laid.Faces[at], laid.AtFrom[at]);
                }
            }
        }

        /// <summary>
        /// Where a watertight door's sliding leaf is drawn as far shut as told: its leading
        /// edge so far across its doorway from the jamb it slides from, the rest of it back
        /// in the wall (DoorLeaves.Leaf's box is what of it shows), scaled to the doorway.
        /// </summary>
        public static void Slide(Transform leaf, ShipOpening door, double shut)
        {
            int axis = door.Facing();
            int along = axis == 0 ? 2 : 0;
            Vec3 lead = door.Centre;
            lead = lead.With(along, door.Centre[along] - (door.Size[along] * 0.5) + (door.Size[along] * shut));
            lead = lead.With(1, door.Centre.Y - (door.Size.Y * 0.5));
            Vector3 runs = Axes.Point(Vec3.Zero.With(along, 1.0));
            leaf.SetLocalPositionAndRotation(
                Axes.Point(lead), Quaternion.LookRotation(Vector3.Cross(Vector3.up, runs), Vector3.up));
            leaf.localScale = new Vector3((float)door.Size[along] / Wide, (float)door.Size.Y / High, 1f);
        }

        private static void Steel(
            Fittings fittings,
            Vector3 from,
            Vector3 to,
            Vector3 along,
            Vector3 outward,
            Vector3 up,
            float width,
            float door,
            bool inside,
            bool watertight)
        {
            Finish? painted = watertight || inside ? Finish.Iron : (Finish?)null;
            bool rounded = !watertight && width > (2f * Corner) + 0.05f && door > Corner + 0.3f;
            float run = rounded ? door - Corner : door;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(run / Bar));
            Vector3 jamb = new Vector3(1f, 1f, run / pieces / Bar);
            for (int piece = 0; piece < pieces; piece++)
            {
                Vector3 rise = up * (run * piece / pieces);
                fittings.Add("steel_frame_bar", Fittings.Stand(from + rise, along, outward, up, jamb), inside, null, painted);
                fittings.Add("steel_frame_bar", Fittings.Stand(to + rise, -along, outward, up, jamb), inside, null, painted);
            }

            Vector3 head = from + (up * door);
            float reach = rounded ? Corner : -Band;
            if (rounded)
            {
                fittings.Add("steel_frame_corner", Fittings.Stand(head, along, outward, up), inside, null, painted);
                fittings.Add("steel_frame_corner", Fittings.Stand(to + (up * door), -along, outward, up), inside, null, painted);
            }

            float span = width - (2f * reach);
            pieces = Mathf.Max(1, Mathf.RoundToInt(span / Bar));
            Vector3 lintel = new Vector3(1f, 1f, span / pieces / Bar);
            for (int piece = 0; piece < pieces; piece++)
            {
                Vector3 at = head + (along * (reach + (span * piece / pieces)));
                fittings.Add("steel_frame_bar", Fittings.Stand(at, -up, outward, along, lintel), inside, null, painted);
            }

            fittings.Add("steel_sill", Fittings.Stand(from, along, outward, up, new Vector3(width, 1f, 1f)), inside);
        }

        private static void Wooden(
            Fittings fittings,
            Vector3 from,
            Vector3 to,
            Vector3 along,
            Vector3 outward,
            Vector3 up,
            float width,
            float door,
            bool inside)
        {
            Vector3 tall = new Vector3(1f, 1f, door);
            Vector3 head = up * door;
            fittings.Add("wood_frame_bar", Fittings.Stand(from, along, outward, up, tall), inside);
            fittings.Add("wood_frame_bar", Fittings.Stand(to, -along, outward, up, tall), inside);
            fittings.Add("wood_frame_block", Fittings.Stand(from + head, along, outward, up), inside);
            fittings.Add("wood_frame_block", Fittings.Stand(to + head, -along, outward, up), inside);
            fittings.Add("wood_frame_bar", Fittings.Stand(from + head, -up, outward, along, new Vector3(1f, 1f, width)), inside);
            fittings.Add("wood_sill", Fittings.Stand(from, along, outward, up, new Vector3(width, 1f, 1f)), inside);
        }

        /// <summary>
        /// Where a doorway's leaf lies, open and back against the wall, laid out (Laid): on the
        /// first face and the first jamb that have the wall to carry it, a floor under it and
        /// nothing where it lies — no other wall, no stair, no window, no leaf laid before it. A
        /// steel door opens onto the weather where it has any; none of them, and the doorway has
        /// no leaf.
        /// </summary>
        private static void Leaf(Fittings fittings, Laid laid, int at, Standing standing)
        {
            Doorway doorway = laid.Doorways[at];
            ShipLayout layout = fittings.Layout;
            bool wood = doorway.Kind == Kind.Wood;
            double width = doorway.Width;
            double off = wood ? 0.1 : LeafOff;
            int[] sides = { 0, 1 };
            Vector3 probe = Axes.Point(doorway.Point((doorway.From + doorway.To) * 0.5, doorway.Low - 0.3, doorway.Sill + 1.0));
            if (!wood && fittings.Inside(probe))
            {
                sides = new[] { 1, 0 };
            }

            foreach (bool overWindows in new[] { false, true })
            {
            foreach (int side in sides)
            {
                double face = side == 0 ? doorway.Low : doorway.High;
                double away = side == 0 ? -1.0 : 1.0;
                foreach (bool atFrom in new[] { true, false })
                {
                    if ((atFrom ? doorway.Before : doorway.After) < width + 0.08)
                    {
                        continue;
                    }

                    double jamb = atFrom ? doorway.From : doorway.To;
                    double far = atFrom ? jamb - width - 0.1 : jamb + width + 0.1;
                    Vec3 a = doorway.Point(Math.Min(jamb, far), Math.Min(face + (away * 0.015), face + (away * off)), 0.0);
                    Vec3 b = doorway.Point(Math.Max(jamb, far), Math.Max(face + (away * 0.015), face + (away * off)), 0.0);
                    Rect2 lies = new Rect2(a.X, a.Z, b.X - a.X, b.Z - a.Z);
                    if (!Clear(layout, standing, lies, doorway.Sill, laid.Leaves, laid.LeavesAt, overWindows))
                    {
                        continue;
                    }

                    laid.Leaves.Add(lies);
                    laid.LeavesAt.Add(doorway.Sill);
                    laid.Faces[at] = side;
                    laid.AtFrom[at] = atFrom;
                    return;
                }
            }
            }
        }

        /// <summary>A doorway's leaf set down open where it was laid (Leaf): against the face given, at the jamb given.</summary>
        private static void Leaf(Fittings fittings, Doorway doorway, float door, int side, bool atFrom)
        {
            bool wood = doorway.Kind == Kind.Wood;
            double width = doorway.Width;
            double face = side == 0 ? doorway.Low : doorway.High;
            double away = side == 0 ? -1.0 : 1.0;
            double jamb = atFrom ? doorway.From : doorway.To;
            Vector3 along = Axes.Point(doorway.Point(atFrom ? 1.0 : -1.0, 0.0, 0.0));
            Vector3 outward = Axes.Point(doorway.Point(0.0, away, 0.0));
            Vector3 corner = Axes.Point(doorway.Point(jamb, face, doorway.Sill));
            Vector3 scale = new Vector3((float)width / Wide, 1f, door / High);
            Vector3 pin = wood
                ? corner + (outward * WoodPinOut)
                : corner - (along * (PinAside * scale.x)) + (outward * PinOut);
            float swung = OpenDeg * Mathf.Deg2Rad;
            Vector3 across = (along * Mathf.Cos(swung)) + (outward * Mathf.Sin(swung));
            Vector3 facing = (outward * Mathf.Cos(swung)) - (along * Mathf.Sin(swung));
            bool inside = fittings.Inside(corner + (outward * 0.3f) + (Vector3.up * 1f));
            fittings.Add(
                wood ? "wood_leaf" : "steel_leaf",
                Fittings.Stand(pin, across, facing, Vector3.up, scale),
                inside,
                null,
                wood || !inside ? (Finish?)null : Finish.Iron);
            if (!wood)
            {
                foreach (float height in new[] { 0.38f, 1.72f })
                {
                    fittings.Add(
                        "steel_hinge",
                        Fittings.Stand(pin + (Vector3.up * (height * scale.z)), along, outward, Vector3.up),
                        inside);
                }
            }
        }

        /// <summary>Whether a leaf may lie over a rectangle of a floor: floor under all of it, and nothing standing in it — nor, unless told it may, a window behind it.</summary>
        private static bool Clear(ShipLayout layout, Standing standing, Rect2 lies, double sill, List<Rect2> taken, List<double> takenAt, bool overWindows)
        {
            Vec2 middle = lies.GetCenter();
            if (!Floored(layout, middle, sill) || !Floored(layout, lies.Position, sill) || !Floored(layout, lies.End, sill))
            {
                return false;
            }

            if (standing.Any(lies, sill))
            {
                return false;
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (ramp.Area.Intersects(lies)
                    && Math.Min(ramp.StartHeight, ramp.EndHeight) < sill + 2.0
                    && Math.Max(ramp.StartHeight, ramp.EndHeight) > sill - 0.05)
                {
                    return false;
                }
            }

            for (int index = 0; index < taken.Count; index++)
            {
                if (Math.Abs(takenAt[index] - sill) < 2.0 && taken[index].Intersects(lies))
                {
                    return false;
                }
            }

            if (layout.Structure != null && !overWindows)
            {
                Rect2 wide = lies.Grow(0.35);
                foreach (ShipOpening opening in layout.Structure.Openings)
                {
                    if ((opening.Kind == ShipOpening.OpeningKind.Window || opening.Kind == ShipOpening.OpeningKind.Porthole)
                        && opening.Centre.Y > sill
                        && opening.Centre.Y < sill + 2.2
                        && wide.HasPoint(new Vec2(opening.Centre.X, opening.Centre.Z)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Her blockers filed under every square of her plan their plans reach into, edges and all:
        /// whether any stands where a leaf would lie (Clear) is asked of those filed where it lies
        /// alone, where it went through all of a Titanic's eleven thousand for every way each of her
        /// two thousand leaves might lie (#312). A blocker that stands in a leaf's rectangle shares a
        /// square with it, so the answer is the one all of them gave.
        /// </summary>
        private sealed class Standing
        {
            private const double Square = 2.0;
            private readonly Dictionary<(int, int), List<(ShipBlocker Blocker, Rect2 Stands)>> _filed
                = new Dictionary<(int, int), List<(ShipBlocker Blocker, Rect2 Stands)>>();

            public Standing(ShipLayout layout)
            {
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    Rect2 stands = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? blocker.Area
                        : new Rect2(blocker.Centre.X - blocker.Radius, blocker.Centre.Y - blocker.Radius, blocker.Radius * 2.0, blocker.Radius * 2.0);
                    Vec2 end = stands.End;
                    for (int x = Key(stands.Position.X); x <= Key(end.X); x++)
                    {
                        for (int z = Key(stands.Position.Y); z <= Key(end.Y); z++)
                        {
                            if (!_filed.TryGetValue((x, z), out List<(ShipBlocker Blocker, Rect2 Stands)>? held))
                            {
                                held = new List<(ShipBlocker Blocker, Rect2 Stands)>();
                                _filed[(x, z)] = held;
                            }

                            held.Add((blocker, stands));
                        }
                    }
                }
            }

            /// <summary>Whether a blocker standing from under a sill's height to over its foot stands in a rectangle of her plan.</summary>
            public bool Any(Rect2 lies, double sill)
            {
                Vec2 end = lies.End;
                for (int x = Key(lies.Position.X); x <= Key(end.X); x++)
                {
                    for (int z = Key(lies.Position.Y); z <= Key(end.Y); z++)
                    {
                        if (!_filed.TryGetValue((x, z), out List<(ShipBlocker Blocker, Rect2 Stands)>? held))
                        {
                            continue;
                        }

                        foreach ((ShipBlocker blocker, Rect2 stands) in held)
                        {
                            if (blocker.Top <= sill + 0.1 || blocker.Bottom >= sill + 2.0)
                            {
                                continue;
                            }

                            if (stands.Intersects(lies))
                            {
                                return true;
                            }
                        }
                    }
                }

                return false;
            }

            private static int Key(double along)
            {
                return (int)Math.Floor(along / Square);
            }
        }

        private static Kind KindOf(ShipLayout layout, CellMap? cells, Doorway doorway)
        {
            double middle = (doorway.From + doorway.To) * 0.5;
            double across = (doorway.Low + doorway.High) * 0.5;
            if (layout.Structure == null || cells == null)
            {
                return Kind.Steel;
            }

            foreach (ShipOpening opening in layout.Structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.WatertightDoor
                    && opening.Centre.DistanceTo(doorway.Point(middle, across, opening.Centre.Y)) < 0.3
                    && opening.Centre.Y > doorway.Sill
                    && opening.Centre.Y < doorway.Head)
                {
                    return Kind.Watertight;
                }
            }

            foreach (double side in new[] { doorway.Low - 0.3, doorway.High + 0.3 })
            {
                int cell = cells.CellAt(doorway.Point(middle, side, doorway.Sill + 1.0));
                if (cell == CellMap.None || layout.Structure.Cells[cell].Kind != FloodCell.CellKind.Accommodation)
                {
                    return Kind.Steel;
                }
            }

            return Kind.Wood;
        }

        /// <summary>Whether a deck stands at a height under a point.</summary>
        private static bool Floored(ShipLayout layout, Vec2 point, double height)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - height) < 0.05 && platform.Contains(point.X, point.Y))
                {
                    return true;
                }
            }

            return false;
        }

        private static double Thick(ShipBlocker wall, bool alongX)
        {
            return alongX ? wall.Area.Size.Y : wall.Area.Size.X;
        }

        private static double Start(ShipBlocker wall, bool alongX)
        {
            return alongX ? wall.Area.Position.X : wall.Area.Position.Y;
        }

        private static double End(ShipBlocker wall, bool alongX)
        {
            return alongX ? wall.Area.End.X : wall.Area.End.Y;
        }

        /// <summary>
        /// Walls sorted by the line they would stand on, along either axis: where across it
        /// their near side is, in steps of Near. Two walls of one line (SameLine) are within
        /// Near of each other there, so a step of it or the next — and only those — holds
        /// every wall of a wall's line, in the order the walls came.
        /// </summary>
        private sealed class Lines
        {
            private readonly List<ShipBlocker> _walls;
            private readonly Dictionary<long, List<int>>[] _byStep = { new Dictionary<long, List<int>>(), new Dictionary<long, List<int>>() };
            private readonly List<int> _found = new List<int>();
            private readonly List<ShipBlocker> _fellows = new List<ShipBlocker>();

            public Lines(List<ShipBlocker> walls)
            {
                _walls = walls;
                for (int index = 0; index < walls.Count; index++)
                {
                    for (int axis = 0; axis < 2; axis++)
                    {
                        long step = Step(walls[index], axis == 0);
                        if (!_byStep[axis].TryGetValue(step, out List<int>? those))
                        {
                            those = new List<int>();
                            _byStep[axis][step] = those;
                        }

                        those.Add(index);
                    }
                }
            }

            /// <summary>The walls that may share a wall's line, along X or Z, in their order: reused, so read before asking again.</summary>
            public List<ShipBlocker> Of(ShipBlocker wall, bool alongX)
            {
                int axis = alongX ? 0 : 1;
                long step = Step(wall, alongX);
                _found.Clear();
                for (long near = step - 1; near <= step + 1; near++)
                {
                    if (_byStep[axis].TryGetValue(near, out List<int>? those))
                    {
                        _found.AddRange(those);
                    }
                }

                _found.Sort();
                _fellows.Clear();
                foreach (int index in _found)
                {
                    if (SameLine(wall, _walls[index], alongX))
                    {
                        _fellows.Add(_walls[index]);
                    }
                }

                return _fellows;
            }

            private static long Step(ShipBlocker wall, bool alongX)
            {
                return (long)Math.Floor((alongX ? wall.Area.Position.Y : wall.Area.Position.X) / Near);
            }
        }

        private static bool SameLine(ShipBlocker a, ShipBlocker b, bool alongX)
        {
            return alongX
                ? Math.Abs(a.Area.Position.Y - b.Area.Position.Y) < Near && Math.Abs(a.Area.End.Y - b.Area.End.Y) < Near
                : Math.Abs(a.Area.Position.X - b.Area.Position.X) < Near && Math.Abs(a.Area.End.X - b.Area.End.X) < Near;
        }
    }
}

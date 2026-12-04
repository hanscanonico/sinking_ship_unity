using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What each low box on her open decks is, by the Godot game's rule (DeckFurniture.
    /// piece_of): a box her data names a hatch, or one over a hatch opening of her structure
    /// in the deck it stands on, is the hatch's coaming under its tarpaulin; then, by its
    /// shape, a box no wider either way than PostSide is a post — a towing hook's —, one no
    /// taller than LockerTop and no deeper than LockerDepth a bench, or past BenchLongest a
    /// seat locker, and any other a skylight. A box is on an open deck when its middle is
    /// in none of her cells (ShipDrawing.Indoors), no deck rests on it (a casing, which her
    /// body draws), it is no wall (a side WallMax thin or thinner), no taller than
    /// ShipDrawing.GearHeight, no room's furniture (RoomFurniture), no boat (BoatFittings),
    /// and no piece of her gear (GearFittings).
    /// </summary>
    public static class DeckFurniture
    {
        public enum Piece
        {
            Hatch,
            Skylight,
            Locker,
            Bench,
            Post,
        }

        /// <summary>The name of a box that is a hatch's coaming though no opening of her structure lies under it.</summary>
        public const string HatchName = "hatch";

        public const double WallMax = 0.3;
        public const double PostSide = 0.7;
        public const double LockerTop = 0.5;
        public const double LockerDepth = 0.7;
        public const double BenchLongest = 2.0;
        public const double Sliver = 0.01;

        /// <summary>How near the deck a box stands on a hatch opening lies, to be its hatch.</summary>
        public const double HatchAt = 0.1;

        /// <summary>How far behind a bench's or a locker's long side a box has to stand to be its back.</summary>
        public const double BackReach = 0.05;

        /// <summary>A box on an open deck, what it is, and which way its front faces (a unit vector of her plan).</summary>
        public sealed class Found
        {
            public ShipBlocker Blocker = null!;
            public Piece Piece;
            public Vec2 Facing;
        }

        /// <summary>Every box on her open decks and what it is.</summary>
        public static List<Found> Of(ShipLayout layout)
        {
            List<Found> found = new List<Found>();
            Func<Vector3, bool>? indoors = null;
            bool asked = false;
            HashSet<ShipBlocker>? furnished = null;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box)
                {
                    continue;
                }

                if (blocker.Name == HatchName)
                {
                    found.Add(new Found { Blocker = blocker, Piece = Piece.Hatch, Facing = new Vec2(1.0, 0.0) });
                    continue;
                }

                Rect2 area = blocker.Area;
                double height = blocker.Top - blocker.Bottom;
                if (blocker.Name.Length != 0 || Math.Min(area.Size.X, area.Size.Y) <= WallMax || height > ShipDrawing.GearHeight || height <= 0.0)
                {
                    continue;
                }

                if (!asked)
                {
                    indoors = ShipDrawing.Indoors(layout);
                    furnished = FurnitureFittings.Furnished(layout);
                    asked = true;
                }

                Vec2 middle = area.GetCenter();
                if (indoors != null && indoors(Axes.Point(middle.X, (blocker.Bottom + blocker.Top) * 0.5, middle.Y)))
                {
                    continue;
                }

                if (furnished!.Contains(blocker) || DeckOn(layout, blocker) || BoatFittings.IsBoat(layout, blocker))
                {
                    continue;
                }

                Piece piece = PieceOf(layout, blocker);
                Vec2 facing = piece == Piece.Bench || piece == Piece.Locker ? -BackOf(layout, blocker) : new Vec2(1.0, 0.0);
                found.Add(new Found { Blocker = blocker, Piece = piece, Facing = facing });
            }

            return found;
        }

        /// <summary>What a box on an open deck is: a hatch over one of her hatch openings, else by its shape.</summary>
        public static Piece PieceOf(ShipLayout layout, ShipBlocker blocker)
        {
            if (blocker.Name == HatchName || layout.Structure == null || OverAHatch(layout.Structure, blocker))
            {
                return Piece.Hatch;
            }

            Vec2 size = blocker.Area.Size;
            if (Math.Max(size.X, size.Y) <= PostSide)
            {
                return Piece.Post;
            }

            if (blocker.Top - blocker.Bottom <= LockerTop + Sliver && Math.Min(size.X, size.Y) <= LockerDepth)
            {
                return Math.Max(size.X, size.Y) <= BenchLongest ? Piece.Bench : Piece.Locker;
            }

            return Piece.Skylight;
        }

        /// <summary>
        /// Whether a deck rests on a box's top, over more of it than a sliver: its top level with
        /// the box's (the Godot game's ShipSpace.deck_on), or its underside — her deck's
        /// thickness under its height —, as the Titanic's raised roofs over her lounge and her
        /// smoking room stand on their casings. Those the Godot game's rule missed, and their
        /// casings, 26 m and 20 m long, were dressed as skylights of varnished wood and glass
        /// along her boat deck.
        /// </summary>
        public static bool DeckOn(ShipLayout layout, ShipBlocker blocker)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                bool rests = Math.Abs(platform.Height - blocker.Top) < 1e-4 || Math.Abs(platform.Height - layout.DeckThickness - blocker.Top) < 1e-4;
                if (rests && platform.Area.Grow(-Sliver).Intersects(blocker.Area))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether one of her hatch openings lies under a box, in the deck it stands on.</summary>
        public static bool OverAHatch(ShipStructure structure, ShipBlocker blocker)
        {
            Rect2 area = blocker.Area.Grow(Sliver);
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Hatch && Math.Abs(opening.Centre.Y - blocker.Bottom) <= HatchAt
                    && area.HasPoint(new Vec2(opening.Centre.X, opening.Centre.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The way a bench's or a locker's back lies, a unit vector of her plan: toward a box
        /// standing as tall as it just behind one of its long sides; else, standing clear,
        /// toward her centre line where it lies along her, or aft where it lies across her.
        /// </summary>
        public static Vec2 BackOf(ShipLayout layout, ShipBlocker blocker)
        {
            Rect2 area = blocker.Area;
            bool alongX = area.Size.X >= area.Size.Y;
            Vec2 across = alongX ? new Vec2(0.0, 1.0) : new Vec2(1.0, 0.0);
            Vec2 middle = area.GetCenter();
            double depth = alongX ? area.Size.Y : area.Size.X;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Vec2 behind = middle + (across * (side * ((depth * 0.5) + BackReach)));
                foreach (ShipBlocker other in layout.Blockers)
                {
                    if (other == blocker || other.Shape != ShipBlocker.BlockerShape.Box)
                    {
                        continue;
                    }

                    if (other.Bottom <= blocker.Bottom + Sliver && other.Top >= blocker.Top && other.Area.HasPoint(behind))
                    {
                        return across * side;
                    }
                }
            }

            if (!alongX)
            {
                return new Vec2(-1.0, 0.0);
            }

            return new Vec2(0.0, middle.Y > 0.0 ? -1.0 : 1.0);
        }
    }
}

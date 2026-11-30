using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The open deck at one of her ends, whole (the Godot game's EndDeck): of the platforms
    /// open to the sky, the one reaching furthest toward her bow or her stern, with every
    /// piece of the same deck joined to it edge to edge — her generators cut a deck into
    /// pieces round its openings, so the piece at the very end is often a strip. What lies at
    /// her ends lies on it: her ground tackle at her bow and her mooring gear at both
    /// (MooringFittings). Read off her data alone (D6).
    /// </summary>
    public sealed class EndDeck
    {
        public const double Sliver = 0.01;

        /// <summary>How far under the deck a stair stands and is no matter to what lies on it: one going down to the deck beneath.</summary>
        public const double StairUnder = 0.5;

        public double Height;
        public readonly List<ShipPlatform> Pieces = new List<ShipPlatform>();

        /// <summary>The box of her plan its pieces stand in together.</summary>
        public Rect2 Spread;

        /// <summary>
        /// The open deck at the end of her toward points to (1 her bow, -1 her stern), by
        /// the cells indoors says are hers (ShipDrawing.Indoors; none on a ship with no
        /// structure); null when no platform of hers is open to the sky. A platform with a
        /// deck over its middle is no open deck.
        /// </summary>
        public static EndDeck? Of(ShipLayout layout, Func<Vector3, bool>? indoors, double toward)
        {
            ShipPlatform? end = null;
            double reach = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Vec2 middle = platform.Area.GetCenter();
                if (indoors != null && indoors(Axes.Point(middle.X, platform.Height + 0.5, middle.Y)))
                {
                    continue;
                }

                double along = toward > 0.0 ? platform.Area.End.X : -platform.Area.Position.X;
                bool further = along > reach + Sliver;
                if (further || (Math.Abs(along - reach) <= Sliver && end != null && platform.Height > end.Height))
                {
                    if (Roofed(layout, platform))
                    {
                        continue;
                    }

                    end = platform;
                    reach = along;
                }
            }

            if (end == null)
            {
                return null;
            }

            EndDeck deck = new EndDeck { Height = end.Height };
            deck.Pieces.Add(end);
            for (int index = 0; index < deck.Pieces.Count; index++)
            {
                Rect2 touching = deck.Pieces[index].Area.Grow(Sliver);
                foreach (ShipPlatform other in layout.Platforms)
                {
                    if (!deck.Pieces.Contains(other) && Math.Abs(other.Height - end.Height) < 1e-6 && touching.Intersects(other.Area, true))
                    {
                        deck.Pieces.Add(other);
                    }
                }
            }

            deck.Spread = end.Area;
            foreach (ShipPlatform piece in deck.Pieces)
            {
                deck.Spread = deck.Spread.Merge(piece.Area);
            }

            return deck;
        }

        /// <summary>Whether a deck of hers stands over the middle of a platform.</summary>
        public static bool Roofed(ShipLayout layout, ShipPlatform platform)
        {
            Vec2 middle = platform.Area.GetCenter();
            foreach (ShipPlatform other in layout.Platforms)
            {
                if (other.Height > platform.Height + Sliver && other.Area.HasPoint(middle))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How far to port and to starboard (least z, greatest z) its pieces reach at x; null where none stands there.</summary>
        public (double Port, double Starboard)? Across(double x)
        {
            (double Port, double Starboard)? reach = null;
            foreach (ShipPlatform piece in Pieces)
            {
                if (x < piece.Area.Position.X || x > piece.Area.End.X)
                {
                    continue;
                }

                reach = reach == null
                    ? (piece.Area.Position.Y, piece.Area.End.Y)
                    : (Math.Min(reach.Value.Port, piece.Area.Position.Y), Math.Max(reach.Value.Starboard, piece.Area.End.Y));
            }

            return reach;
        }

        /// <summary>Whether a point of her plan stands over one of its pieces.</summary>
        public bool Holds(Vec2 point)
        {
            foreach (ShipPlatform piece in Pieces)
            {
                if (piece.Contains(point.X, point.Y))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether an area of her plan lies wholly on its pieces with nothing of hers standing
        /// on it up to top over the deck: no blocker, and no stair at the deck there or over it.
        /// </summary>
        public bool Bare(ShipLayout layout, Rect2 area, double top)
        {
            Vec2[] corners = { area.Position, area.End, area.GetCenter(), new Vec2(area.Position.X, area.End.Y), new Vec2(area.End.X, area.Position.Y) };
            foreach (Vec2 corner in corners)
            {
                if (!Holds(corner))
                {
                    return false;
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Top <= Height + Sliver || blocker.Bottom >= Height + top)
                {
                    continue;
                }

                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    if (area.Grow(-Sliver).Intersects(blocker.Area))
                    {
                        return false;
                    }
                }
                else if (blocker.Centre.Clamp(area.Position, area.End).DistanceTo(blocker.Centre) < blocker.Radius)
                {
                    return false;
                }
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (!area.Intersects(ramp.Area))
                {
                    continue;
                }

                Vec2 low = new Vec2(Math.Max(area.Position.X, ramp.Area.Position.X), Math.Max(area.Position.Y, ramp.Area.Position.Y));
                Vec2 high = new Vec2(Math.Min(area.End.X, ramp.Area.End.X), Math.Min(area.End.Y, ramp.Area.End.Y));
                double highest = Math.Max(ramp.HeightAt(low.X, low.Y), ramp.HeightAt(high.X, high.Y));
                if (highest > Height - StairUnder)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

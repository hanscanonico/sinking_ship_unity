using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her boats, stowed on chocks under their davits where her data has a boat: a box of
    /// her blockers at one of her structure's boat stations (its Lifeboat fittings), on the
    /// fitting's side, out to the edge of the deck it stands on with the sky over it — the
    /// Godot game's DeckFurniture rule, but for the sky: a room's box against her side under
    /// a deck is no boat. The boat (tools/models/boats.py) fills its box over its stems: a
    /// lifeboat's box is the model's, a smaller boat's — a cutter's — is drawn smaller to
    /// it, its beam all the box leaves past BoatOff from the edge. A davit stands at the
    /// deck's edge DavitIn in from each end, its arm over the boat to its head and its fall
    /// down to the boat's hook. The box is what a body is held off; the boat only dresses it
    /// (D6). A station with no box has no boat drawn.
    /// </summary>
    public static class BoatFittings
    {
        public const string Boat = "stowed_boat";
        public const string Davit = "boat_davit";

        /// <summary>The box the boat model is made to: long, high and across, with the BoatOff it leaves at the edge.</summary>
        public static readonly Vector3 Stowed = new Vector3(9.0f, 1.5f, 3.15f);
        public const float BoatBeam = 2.7f;
        public const float BoatOff = 0.45f;

        /// <summary>How far in from each end of the box a davit stands.</summary>
        public const float DavitIn = 0.7f;

        /// <summary>How near a deck's edge or height has to be to the box's to be its.</summary>
        public const double Sliver = 1e-6;

        public static void Dress(Fittings fittings)
        {
            ShipLayout layout = fittings.Layout;
            if (!fittings.Kit.Has(Boat) || !fittings.Kit.Has(Davit))
            {
                return;
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (!IsBoat(layout, blocker))
                {
                    continue;
                }

                Rect2 area = blocker.Area;
                double side = Math.Sign(area.GetCenter().Y);
                double edge = side > 0.0 ? area.End.Y : area.Position.Y;
                double middle = area.GetCenter().X;
                Vector3 scale = Scale(area, (float)(blocker.Top - blocker.Bottom));

                // Along her, up, and the way in from her side: a part's -Y is its way in.
                Vector3 along = Axes.Point(new Vec3(1.0, 0.0, 0.0));
                Vector3 up = Vector3.up;
                Vector3 inward = Axes.Point(new Vec3(0.0, 0.0, -side));
                Vec3 keel = new Vec3(middle, blocker.Bottom, edge - (side * (BoatOff + (BoatBeam * scale.y * 0.5))));
                fittings.Add(Boat, Fittings.Stand(Axes.Point(keel), along, inward, up, scale), false);
                foreach (double end in new[] { -1.0, 1.0 })
                {
                    Vec3 foot = new Vec3(middle + (end * ((area.Size.X * 0.5) - DavitIn)), blocker.Bottom, edge);
                    fittings.Add(Davit, Fittings.Stand(Axes.Point(foot), along, inward, up), false);
                }
            }
        }

        /// <summary>
        /// How the boat over an area, so high, is drawn against the model: along it, across
        /// it and up it (a part's own X, Y and Z) each as its box is to Stowed, its beam all
        /// the box leaves past BoatOff; a lifeboat's box exactly the model.
        /// </summary>
        public static Vector3 Scale(Rect2 area, float height)
        {
            Vector3 box = new Vector3((float)area.Size.X, height, (float)area.Size.Y);
            if ((box - Stowed).sqrMagnitude < 1e-6f)
            {
                return Vector3.one;
            }

            return new Vector3(box.x / Stowed.x, (box.z - BoatOff) / BoatBeam, box.y / Stowed.y);
        }

        /// <summary>
        /// Whether a blocker is a boat stowed at a station: a box at one of her Lifeboat
        /// fittings on its side, whose outer side is the edge of a deck it stands on.
        /// </summary>
        public static bool IsBoat(ShipLayout layout, ShipBlocker blocker)
        {
            if (layout.Structure == null || blocker.Shape != ShipBlocker.BlockerShape.Box)
            {
                return false;
            }

            Rect2 area = blocker.Area;

            // A wall's box at a station would squash her into a flat, mirrored boat.
            if (area.Size.Y < BoatOff + (BoatBeam * 0.5))
            {
                return false;
            }

            int side = Math.Sign(area.GetCenter().Y);
            bool station = false;
            foreach (ShipFitting fitting in layout.Structure.Fittings)
            {
                if (fitting.Kind == ShipFitting.FittingKind.Lifeboat && fitting.Side == side)
                {
                    station = station || (area.Position.X <= fitting.X && fitting.X <= area.End.X);
                }
            }

            if (!station)
            {
                return false;
            }

            double edge = side > 0 ? area.End.Y : area.Position.Y;
            Vec2 middle = area.GetCenter();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - blocker.Bottom) > Sliver || !platform.Contains(middle.X, middle.Y))
                {
                    continue;
                }

                double deckEdge = side > 0 ? platform.Area.End.Y : platform.Area.Position.Y;
                if (Math.Abs(deckEdge - edge) <= Sliver)
                {
                    return Open(layout, area, blocker.Bottom);
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the sky is over a point of a deck: no deck of hers over it. A boat is stowed
        /// on an open deck, never in a room whose box lies against her side where a station is
        /// — on a deck under her shell, where its davits stood out of her plating in rows.
        /// </summary>
        private static bool Open(ShipLayout layout, Rect2 area, double deck)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > deck + Sliver && platform.Area.Intersects(area))
                {
                    return false;
                }
            }

            return true;
        }
    }
}

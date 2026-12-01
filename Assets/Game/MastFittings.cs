using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What her masts carry, set down on each mast her data has: a cylinder of her blockers
    /// narrower than a funnel (ShipDrawing.FunnelRadius), taller than any ventilator
    /// (VentTallest) and no named piece of her gear — the Godot game's DeckWorks.mast. A
    /// crosstree CrosstreeDown of the mast's height under its head, the steaming light on
    /// its fore face MastheadUnder under the crosstree (but on a ship under sail, SailRig), and a belaying cleat either side
    /// Cleat over its foot. Each part is made for a mast of the models' radius
    /// (tools/models/masts.py) and set down for any other scaled across to its own. The
    /// mast itself is her data's cylinder, drawn with her body (ShipDrawing).
    /// </summary>
    public static class MastFittings
    {
        public const string Crosstree = "mast_crosstree";
        public const string Light = "masthead_light";
        public const string CleatPart = "mast_cleat";

        /// <summary>The radius the parts are made for.</summary>
        public const double MadeFor = 0.2;

        /// <summary>A cylinder no taller than this is a ventilator, not a mast.</summary>
        public const double VentTallest = 5.0;

        /// <summary>The crosstree's foot under the mast's head, as a share of its height.</summary>
        public const double CrosstreeDown = 0.22;

        /// <summary>How far under the crosstree's foot the steaming light's lens is, and its shelf under that.</summary>
        public const double MastheadUnder = 0.4;
        public const double LensUp = 0.13;

        /// <summary>How high over the mast's foot its cleats are.</summary>
        public const double Cleat = 1.3;

        public static void Dress(Fittings fittings)
        {
            if (!fittings.Kit.Has(Crosstree) || !fittings.Kit.Has(Light) || !fittings.Kit.Has(CleatPart))
            {
                return;
            }

            // A ship under sail shows no steaming light (SailRig).
            bool steaming = !SailRig.UnderSail(fittings.Layout);
            foreach (ShipBlocker blocker in fittings.Layout.Blockers)
            {
                if (!IsMast(fittings.Layout, blocker))
                {
                    continue;
                }

                double radius = blocker.Radius;
                float across = (float)(radius / MadeFor);
                Vec2 centre = blocker.Centre;
                double yard = blocker.Top - ((blocker.Top - blocker.Bottom) * CrosstreeDown);
                Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
                Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
                Vector3 up = Vector3.up;

                // The crosstree's arms athwart her (a part's X), its trestle trees fore and aft.
                Vector3 tree = Axes.Point(new Vec3(centre.X, yard, centre.Y));
                fittings.Add(Crosstree, Fittings.Stand(tree, starboard, bow, up, new Vector3(across, across, 1f)), false);

                // The steaming light out of the mast's fore face, under the crosstree.
                if (steaming)
                {
                    Vector3 shelf = Axes.Point(new Vec3(centre.X + radius, yard - MastheadUnder - LensUp, centre.Y));
                    fittings.Add(Light, Fittings.Stand(shelf, starboard, bow, up), false);
                }

                // A cleat on each side of it, standing out athwart.
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    Vector3 face = Axes.Point(new Vec3(centre.X, blocker.Bottom + Cleat, centre.Y + (side * radius)));
                    Vector3 outward = Axes.Point(new Vec3(0.0, 0.0, side));
                    fittings.Add(CleatPart, Fittings.Stand(face, bow * (float)side, outward, up), false);
                }
            }
        }

        /// <summary>Whether a blocker is a mast: a tall cylinder that is no funnel (IsFunnel) and no piece of her gear.</summary>
        public static bool IsMast(ShipLayout layout, ShipBlocker blocker)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                && !IsFunnel(layout, blocker)
                && blocker.Top - blocker.Bottom > VentTallest
                && blocker.Name.Length == 0;
        }

        /// <summary>
        /// Whether a cylinder of hers is a funnel, as the Godot game's ShipArt.is_funnel: one a
        /// Funnel fitting of her structure stands on, where her structure has any — the liner's
        /// mainmast is as stout as a small ship's funnel —, else one ShipDrawing.FunnelRadius
        /// round or more.
        /// </summary>
        public static bool IsFunnel(ShipLayout layout, ShipBlocker blocker)
        {
            bool fitted = false;
            if (layout.Structure != null)
            {
                foreach (ShipFitting fitting in layout.Structure.Fittings)
                {
                    if (fitting.Kind != ShipFitting.FittingKind.Funnel)
                    {
                        continue;
                    }

                    fitted = true;
                    if (Math.Abs(fitting.Base.X - blocker.Centre.X) <= blocker.Radius && Math.Abs(fitting.Base.Z - blocker.Centre.Y) <= blocker.Radius)
                    {
                        return true;
                    }
                }
            }

            return !fitted && blocker.Radius >= ShipDrawing.FunnelRadius;
        }
    }
}

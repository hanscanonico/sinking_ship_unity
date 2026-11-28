using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her ventilators, one on each her data has: a cylinder of her blockers narrower than a
    /// funnel (ShipDrawing.FunnelRadius), no taller than MastFrom and no named piece of her
    /// gear — the Godot game's DeckFurniture.is_vent. A trunk narrower than CowlFrom is a
    /// mushroom vent, a wider one a cowl vent with its mouth to her bow; each is the model
    /// made for one trunk (tools/models/vents.py), set down scaled across to the trunk's
    /// radius and up to the blocker's height, so it fills the cylinder a body is held off
    /// and no more (D6).
    /// </summary>
    public static class VentFittings
    {
        public const string Cowl = "cowl_vent";
        public const string Mushroom = "mushroom_vent";

        /// <summary>A cylinder this tall or taller is a mast, not a ventilator.</summary>
        public const double MastFrom = 5.0;

        /// <summary>A trunk this round or more takes a cowl.</summary>
        public const double CowlFrom = 0.28;

        /// <summary>The trunks and heights the models are made for.</summary>
        public const float CowlRadius = 0.3f;
        public const float CowlTall = 2.5f;
        public const float MushroomRadius = 0.25f;
        public const float MushroomTall = 0.8f;

        public static bool Has(ModelKit? kit)
        {
            return kit != null && kit.Has(Cowl) && kit.Has(Mushroom);
        }

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            foreach (ShipBlocker blocker in fittings.Layout.Blockers)
            {
                if (!IsVent(blocker))
                {
                    continue;
                }

                bool cowl = blocker.Radius >= CowlFrom;
                float across = (float)blocker.Radius / (cowl ? CowlRadius : MushroomRadius);
                float up = (float)(blocker.Top - blocker.Bottom) / (cowl ? CowlTall : MushroomTall);
                Vector3 foot = Axes.Point(new Vec3(blocker.Centre.X, blocker.Bottom, blocker.Centre.Y));
                fittings.Add(cowl ? Cowl : Mushroom, Fittings.Stand(foot, starboard, bow, Vector3.up, new Vector3(across, across, up)), false);
            }
        }

        /// <summary>Whether a blocker is a ventilator: a short, narrow cylinder that is no piece of her gear.</summary>
        public static bool IsVent(ShipBlocker blocker)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                && blocker.Radius < ShipDrawing.FunnelRadius
                && blocker.Top - blocker.Bottom <= MastFrom
                && blocker.Name.Length == 0;
        }
    }
}

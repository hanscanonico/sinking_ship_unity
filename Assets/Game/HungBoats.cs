using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Lifeboats hung from their davits' heads beside the open long edges of every deck that
    /// stands high enough over the deck beneath, where the air beyond the edge is open — not a
    /// railed edge, nor the seam where a deck cut round an opening meets another piece of
    /// itself (the Godot game's ShipFittings._lifeboats and Lifeboat): the steamer's boat deck
    /// carries hers so. A run of them on a side hangs from the line through its davits' heads
    /// (BoatSwing): plumb in the world as she lists, so on her low side they swing out clear
    /// of her and on her high side in, lying against her past her boats' list limit; a lurch
    /// sets them swinging. The boat is the stowed boat's model (BoatFittings.Boat) drawn at a
    /// lifeboat's length, without its chocks or its varnished wood; its davits are the boat
    /// davit's model turned out over the side, its bar standing on her and its blocks and
    /// fall swinging with the boat. A boat stowed on chocks where her data has a box stays
    /// BoatFittings'. Drawn only: no rule reads where a boat hangs (D6).
    /// </summary>
    public static class HungBoats
    {
        /// <summary>A deck edge hangs boats only when it stands at least this high over the deck beneath.</summary>
        public const double Headroom = 2.4;

        /// <summary>A hung boat's length over its stems, and how far apart they hang; a deck takes boats only if it is half a metre longer than one.</summary>
        public const double Length = 4.0;
        public const double Spacing = 5.0;

        /// <summary>A boat's model drawn at a lifeboat's length.</summary>
        public const float BoatScale = (float)(Length / 9.0);

        /// <summary>
        /// How far out of the deck's edge a davit's foot stands, and how far out from it its head
        /// reaches, over the boat's middle, and how high over the deck it stands: the Godot
        /// game's davit's reach, the boat davit's model (its head 1.8 m out and 3.4 m up) drawn
        /// to it, and up as tall as keeps a boat's cover over a jump off the deck.
        /// </summary>
        public const double DavitOut = 0.065;
        public const double HeadOut = 0.785;
        public const float DavitUp = 0.6f;
        public const double HeadUp = 3.4 * DavitUp;

        /// <summary>The boat davit model's scale along its own across, up and reach (mesh x, y, z).</summary>
        public static readonly Vector3 DavitScale = new Vector3(0.5f, DavitUp, (float)(HeadOut / 1.8));

        /// <summary>How far out past a boat's side the air must be open: a little room for it to swing in.</summary>
        public const double Clearance = 0.14;

        /// <summary>How far in from each stem a davit stands.</summary>
        public const double DavitIn = 0.35;

        /// <summary>Where the boat model's gunwale stands over its pivot amidships, and the boat's half beam, at the model's size.</summary>
        public const double Gunwale = 1.24;
        public const double HalfBeam = 1.35;

        /// <summary>How high over the deck a hung boat's gunwale hangs, at its falls' hooks.</summary>
        public const double Hooked = (1.5 * DavitUp) - 0.02;

        /// <summary>How near two heights are to be one.</summary>
        public const double Sliver = 1e-4;

        /// <summary>A run of boats on one side of a deck.</summary>
        public sealed class Run
        {
            /// <summary>1 for her starboard side, -1 for her port side.</summary>
            public int Side;

            /// <summary>The deck's height and the edge it hangs from, across her.</summary>
            public double Deck;
            public double Edge;

            /// <summary>Where each boat's middle stands along her.</summary>
            public readonly List<double> Boats = new List<double>();

            /// <summary>The line it swings about, through its davits' heads: a point of it, in her ship space.</summary>
            public Vec3 Pivot;

            /// <summary>How far in toward her middle line it swings before it lies against her, in radians: her boats' list limit on that side (ShipFitting), none without one.</summary>
            public double Limit;

            /// <summary>Across her, where the boats' middles hang.</summary>
            public double Middle => Edge + (Side * (DavitOut + HeadOut));
        }

        /// <summary>The runs of boats a layout hangs.</summary>
        public static List<Run> Runs(ShipLayout layout)
        {
            List<Run> runs = new List<Run>();
            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                ShipPlatform platform = layout.Platforms[index];
                Rect2 area = platform.Area;
                if (area.Size.X < Length + 0.5)
                {
                    continue;
                }

                foreach (int side in new[] { -1, 1 })
                {
                    double edge = side < 0 ? area.Position.Y : area.End.Y;
                    if (Railed(layout, index, edge))
                    {
                        continue;
                    }

                    double middle = edge + (side * (DavitOut + HeadOut));
                    double outer = middle + (side * ((HalfBeam * BoatScale) + Clearance));
                    double x = area.GetCenter().X;

                    // The deck beneath the boat's place, the nearest under it, Headroom or more down.
                    double below = DeckUnder(layout, new Vec2(x, outer), platform.Height - Sliver);
                    if (double.IsNaN(below) || platform.Height - below < Headroom || double.IsNaN(DeckUnder(layout, new Vec2(x, middle), below)))
                    {
                        continue;
                    }

                    double keel = platform.Height + Hooked - (Gunwale * BoatScale);
                    Rect2 reach = new Rect2(area.Position.X, Math.Min(edge, outer), area.Size.X, Math.Abs(outer - edge));
                    if (!Open(layout, cells, reach, platform.Height, keel))
                    {
                        continue;
                    }

                    Run run = new Run
                    {
                        Side = side,
                        Deck = platform.Height,
                        Edge = edge,
                        Pivot = new Vec3(x, platform.Height + HeadUp, middle),
                        Limit = Limit(layout, side),
                    };
                    int count = (int)Math.Floor(area.Size.X / Spacing);
                    for (int boat = 0; boat < count; boat++)
                    {
                        run.Boats.Add(area.Position.X + (area.Size.X * (boat + 0.5) / count));
                    }

                    if (run.Boats.Count > 0)
                    {
                        runs.Add(run);
                    }
                }
            }

            return runs;
        }

        /// <summary>
        /// Hangs a layout's runs of boats under her node, each swinging about its davits' heads
        /// (BoatSwing), the davits' bars standing on her: none without the boat and the davit
        /// in the kit.
        /// </summary>
        public static void Hang(ModelKit kit, ShipLayout layout, Transform ship)
        {
            if (!kit.Has(BoatFittings.Boat) || !kit.Has(BoatFittings.Davit))
            {
                return;
            }

            foreach (Run run in Runs(layout))
            {
                string named = "Lifeboats " + (run.Side > 0 ? "starboard " : "port ") + run.Deck.ToString("0.##");
                Transform swung = new GameObject(named).transform;
                swung.SetParent(ship, false);
                Vector3 pivot = Axes.Point(run.Pivot);
                swung.localPosition = pivot;
                Transform hung = new GameObject("hung").transform;
                hung.SetParent(swung, false);
                hung.localPosition = -pivot;
                swung.gameObject.AddComponent<BoatSwing>().Set(run.Side, run.Limit);

                // Each part's own -Z (Blender's -Y, the way a davit reaches) out over her side.
                Vector3 outward = Axes.Point(new Vec3(0.0, 0.0, run.Side));
                Quaternion turn = Quaternion.LookRotation(-outward, Vector3.up);
                double hangs = run.Deck + Hooked - (Gunwale * BoatScale);
                foreach (double at in run.Boats)
                {
                    Vector3 boat = Axes.Point(new Vec3(at, hangs, run.Middle));
                    Placed(kit, BoatFittings.Boat, hung, "boat", boat, turn, Vector3.one * BoatScale, Finish.White);
                    Placed(kit, BoatFittings.Boat, hung, "cover", boat, turn, Vector3.one * BoatScale, Finish.Canvas);
                    foreach (double end in new[] { -1.0, 1.0 })
                    {
                        double x = at + (end * ((Length * 0.5) - DavitIn));
                        Vector3 foot = Axes.Point(new Vec3(x, run.Deck, run.Edge + (run.Side * DavitOut)));
                        Placed(kit, BoatFittings.Davit, ship, "davit", foot, turn, DavitScale, Finish.White);
                        Placed(kit, BoatFittings.Davit, hung, "blocks", foot, turn, DavitScale, Finish.Iron);
                        Placed(kit, BoatFittings.Davit, hung, "fall", foot, turn, DavitScale, Finish.Canvas);
                    }
                }
            }
        }

        /// <summary>
        /// The way a boat hanging free on a side points, as the angle (radians) about her length
        /// from her down toward her starboard side, given the world's down in her axes (the
        /// sim's): no further in toward her middle line than a limit, where it lies against her.
        /// </summary>
        public static double Plumb(Vec3 down, int side, double limit)
        {
            double plumb = Math.Atan2(down.Z, -down.Y);
            return -plumb * side > limit ? -limit * side : plumb;
        }

        /// <summary>A part's meshes of one finish set down at a place under a node, turned and scaled, out in the open air: a thing of its own.</summary>
        private static void Placed(ModelKit kit, string part, Transform parent, string named, Vector3 at, Quaternion turn, Vector3 scale, Finish finish)
        {
            GameObject made = Fittings.Loose(kit, part, parent, named, finish);
            made.transform.SetLocalPositionAndRotation(at, turn);
            made.transform.localScale = scale;
            foreach (MeshRenderer drawn in made.GetComponentsInChildren<MeshRenderer>(true))
            {
                drawn.renderingLayerMask = MatchView.OpenAir;
            }
        }

        /// <summary>The list past which a side's boats could not be lowered, in radians: her Lifeboat fittings' on that side; none, never in.</summary>
        private static double Limit(ShipLayout layout, int side)
        {
            double limit = 0.0;
            if (layout.Structure != null)
            {
                foreach (ShipFitting fitting in layout.Structure.Fittings)
                {
                    if (fitting.Kind == ShipFitting.FittingKind.Lifeboat && fitting.Side == side)
                    {
                        limit = fitting.ListLimitDeg * Math.PI / 180.0;
                    }
                }
            }

            return limit;
        }

        /// <summary>The height of the highest deck no higher than a height (and a sliver) over a point of her plane; NaN for none.</summary>
        public static double DeckUnder(ShipLayout layout, Vec2 point, double height)
        {
            double found = double.NaN;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height <= height + Sliver && platform.Contains(point.X, point.Y) && !(platform.Height <= found))
                {
                    found = platform.Height;
                }
            }

            return found;
        }

        /// <summary>
        /// Whether nothing of her stands in an area from a deck's height up — no other piece of
        /// that deck, as at a seam, and no deck over it — and no cell of hers holds a boat whose
        /// keel hangs at a height there: open air for a boat to hang in.
        /// </summary>
        private static bool Open(ShipLayout layout, CellMap? cells, Rect2 area, double deck, double keel)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height >= deck - Sliver && platform.Area.Intersects(area))
                {
                    return false;
                }
            }

            Vec2 middle = area.GetCenter();
            return cells == null || cells.CellAt(new Vec3(middle.X, keel + 0.4, middle.Y)) == CellMap.None;
        }

        /// <summary>Whether a deck carries a railing along its edge across her at so far.</summary>
        private static bool Railed(ShipLayout layout, int index, double edge)
        {
            foreach (ShipRailing railing in layout.Railings)
            {
                if (railing.Platform == index && Math.Abs(railing.From.Y - edge) < Sliver && Math.Abs(railing.To.Y - edge) < Sliver)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

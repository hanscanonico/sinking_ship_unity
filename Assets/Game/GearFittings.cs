using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her deck gear, on every blocker her data names for a piece of it or a part of one —
    /// the Godot game's DeckFurniture.GEAR and DeckGear.PARTS: a capstan's bed and its barrel,
    /// an electric winch, an electric crane's pedestal, machinery house, jib and crutch post,
    /// the docking bridge's wheel, the steam windlass's and the steam winch's bedplates,
    /// cylinders and gearing, a cable holder's bedplate and wildcat. Each part is the model
    /// made for its blocker (tools/models/gear.py) set down on the blocker's foot and scaled
    /// along each of its axes to the blocker's box — a round part across to its radius and up
    /// to its height, a box's along its longer side, across and up —, so its sides stand where
    /// the blocker's do and its top is the blocker's (D6). A crane's house faces its jib and
    /// its jib lies with its heel at the house, as her data lays them; a crutch post is drawn
    /// out to its height under its crutch, which is not. Where the Godot game drew each piece
    /// as one model at each of the sizes her plates give, every part here dresses its own
    /// blocker, so a piece of any size her data lays is drawn to it. A stanchion is her body's
    /// post (ShipDrawing). The blockers are what a body is held off; the models only dress them.
    /// </summary>
    public static class GearFittings
    {
        public const string CapstanBed = "capstan_bed";
        public const string CapstanBarrel = "capstan_barrel";
        public const string Bedplate = "gear_bedplate";
        public const string SteamCylinder = "steam_cylinder";
        public const string WindlassCase = "windlass_case";
        public const string WinchFrame = "winch_frame";
        public const string Wildcat = "wildcat";
        public const string ElectricWinch = "electric_winch";
        public const string CranePedestal = "crane_pedestal";
        public const string CraneHouse = "crane_house";
        public const string CraneJib = "crane_jib";
        public const string CrutchPost = "crutch_post";
        public const string CrutchHead = "crutch_head";
        public const string DockingWheel = "docking_wheel";

        /// <summary>The name her data gives a crane's jib, which its house faces.</summary>
        public const string JibName = "electric crane jib";

        private static readonly string[] Parts =
        {
            CapstanBed, CapstanBarrel, Bedplate, SteamCylinder, WindlassCase, WinchFrame, Wildcat, ElectricWinch,
            CranePedestal, CraneHouse, CraneJib, CrutchPost, CrutchHead, DockingWheel,
        };

        /// <summary>
        /// By the name her data gives a blocker, the part it is drawn as and the size the part
        /// is made to: a box's long (its X), deep (its Y) and high; a round part's radius,
        /// radius and height (tools/models/gear.py).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (string Part, Vector3 Made)> Named = new Dictionary<string, (string, Vector3)>
        {
            ["capstan"] = (CapstanBed, new Vector3(0.8125f, 0.8125f, 0.125f)),
            ["capstan barrel"] = (CapstanBarrel, new Vector3(0.5f, 0.5f, 0.8125f)),
            ["electric winch"] = (ElectricWinch, new Vector3(1.875f, 0.875f, 1.0f)),
            ["electric crane"] = (CranePedestal, new Vector3(0.4375f, 0.4375f, 1.0f)),
            ["electric crane house"] = (CraneHouse, new Vector3(1.5f, 1.5f, 1.5f)),
            [JibName] = (CraneJib, new Vector3(7.0f, 0.5f, 0.375f)),
            ["electric crane crutch"] = (CrutchPost, new Vector3(0.1875f, 0.1875f, 1.0f)),
            ["wheel stand"] = (DockingWheel, new Vector3(0.75f, 0.625f, 1.25f)),
            ["steam windlass"] = (Bedplate, new Vector3(2.0f, 2.0f, 0.25f)),
            ["steam windlass cylinder"] = (SteamCylinder, new Vector3(0.5f, 0.5f, 0.9375f)),
            ["steam windlass gear case"] = (WindlassCase, new Vector3(3.125f, 2.8125f, 0.9375f)),
            ["steam winch"] = (Bedplate, new Vector3(2.0f, 2.0f, 0.25f)),
            ["steam winch cylinder"] = (SteamCylinder, new Vector3(0.5f, 0.5f, 0.9375f)),
            ["steam winch frame"] = (WinchFrame, new Vector3(2.4375f, 2.25f, 1.0f)),
            ["cable holder"] = (Bedplate, new Vector3(2.0f, 2.0f, 0.25f)),
            ["cable holder wildcat"] = (Wildcat, new Vector3(0.875f, 0.875f, 0.5f)),
        };

        /// <summary>The crutch on a crutch post's top: its radius and its height, never scaled up.</summary>
        public static readonly Vector3 Crutch = new Vector3(0.1875f, 0.1875f, 0.25f);

        /// <summary>One part set down: which, where, for which blocker.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipBlocker Blocker = null!;
        }

        public static bool Has(ModelKit? kit)
        {
            if (kit == null)
            {
                return false;
            }

            foreach (string part in Parts)
            {
                if (!kit.Has(part))
                {
                    return false;
                }
            }

            return true;
        }

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout))
            {
                ShipBlocker blocker = placed.Blocker;
                Vec2 middle = blocker.Shape == ShipBlocker.BlockerShape.Box ? blocker.Area.GetCenter() : blocker.Centre;
                Vector3 probe = Axes.Point(middle.X, (blocker.Bottom + blocker.Top) * 0.5, middle.Y);
                fittings.Add(placed.Part, placed.Place, fittings.Inside(probe));
            }
        }

        /// <summary>Whether a blocker is drawn as a part of her gear: one Named names.</summary>
        public static bool IsGear(ShipBlocker blocker)
        {
            return Named.ContainsKey(blocker.Name);
        }

        /// <summary>The blockers drawn as her gear, added to those given: what ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (IsGear(blocker))
                {
                    into.Add(blocker);
                }
            }
        }

        /// <summary>Every part her gear is drawn in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (!Named.TryGetValue(blocker.Name, out (string Part, Vector3 Made) kind))
                {
                    continue;
                }

                float height = (float)(blocker.Top - blocker.Bottom);
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    float across = (float)blocker.Radius / kind.Made.x;
                    Vector3 foot = Axes.Point(new Vec3(blocker.Centre.X, blocker.Bottom, blocker.Centre.Y));
                    if (kind.Part == CrutchPost)
                    {
                        // The post up to under its crutch, the crutch on it at its own size.
                        float head = Math.Min(Crutch.z, height * 0.5f);
                        float cross = Math.Min(across, 1f);
                        placed.Add(new Placed { Part = CrutchPost, Blocker = blocker, Place = Fittings.Stand(foot, starboard, bow, Vector3.up, new Vector3(across, across, (height - head) / kind.Made.z)) });
                        Vector3 saddle = foot + (Vector3.up * (height - head));
                        placed.Add(new Placed { Part = CrutchHead, Blocker = blocker, Place = Fittings.Stand(saddle, bow, -starboard, Vector3.up, new Vector3(cross, cross, head / Crutch.z)) });
                        continue;
                    }

                    placed.Add(new Placed { Part = kind.Part, Blocker = blocker, Place = Fittings.Stand(foot, starboard, bow, Vector3.up, new Vector3(across, across, height / kind.Made.z)) });
                    continue;
                }

                Rect2 area = blocker.Area;
                Vec2 middle = area.GetCenter();
                bool alongHer = area.Size.X >= area.Size.Y;
                float length = (float)(alongHer ? area.Size.X : area.Size.Y);
                float depth = (float)(alongHer ? area.Size.Y : area.Size.X);
                (Vector3 along, Vector3 outward) = alongHer ? (bow, -starboard) : (starboard, bow);
                if (kind.Part == CraneHouse || kind.Part == CraneJib)
                {
                    // A crane's jib lies from its house to its head: the house faces it, its heel at the house.
                    double toward = Toward(layout, blocker, kind.Part == CraneHouse);
                    (along, outward) = kind.Part == CraneHouse
                        ? (starboard * (float)toward, bow * (float)toward)
                        : (bow * (float)toward, -starboard * (float)toward);
                    if (kind.Part == CraneHouse)
                    {
                        (length, depth) = ((float)area.Size.Y, (float)area.Size.X);
                    }
                }

                Vector3 scale = new Vector3(length / kind.Made.x, depth / kind.Made.y, height / kind.Made.z);
                Vector3 at = Axes.Point(new Vec3(middle.X, blocker.Bottom, middle.Y));
                placed.Add(new Placed { Part = kind.Part, Blocker = blocker, Place = Fittings.Stand(at, along, outward, Vector3.up, scale) });
            }

            return placed;
        }

        /// <summary>
        /// The way along her (+1 to her bow, -1 aft) a crane's jib lies from its house: for a
        /// house, toward the nearest jib; for a jib, away from the nearest house. Forward where
        /// her data lays none.
        /// </summary>
        public static double Toward(ShipLayout layout, ShipBlocker blocker, bool house)
        {
            string other = house ? JibName : "electric crane house";
            Vec2 middle = blocker.Area.GetCenter();
            double best = double.MaxValue;
            double way = 1.0;
            foreach (ShipBlocker candidate in layout.Blockers)
            {
                if (candidate.Name != other || candidate.Shape != ShipBlocker.BlockerShape.Box)
                {
                    continue;
                }

                Vec2 there = candidate.Area.GetCenter();
                double far = (there - middle).Length();
                if (far < best && Math.Abs(there.X - middle.X) > 1e-6)
                {
                    best = far;
                    way = Math.Sign(there.X - middle.X) * (house ? 1.0 : -1.0);
                }
            }

            return way;
        }
    }
}

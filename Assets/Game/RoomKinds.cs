using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What each room of a layout is (RoomKind), by the Godot game's rule (RoomDressing.kind_of):
    /// by its name when that says, else by the machinery standing in it, else by its shape and
    /// where it stands. The one answer: whatever dresses a room by its kind asks here.
    /// </summary>
    public static class RoomKinds
    {
        /// <summary>A room narrower than this is a passage or a cuddy.</summary>
        public const double Corridor = 1.8;

        /// <summary>A room below her main deck this big or bigger is a hold.</summary>
        public const double HoldArea = 40.0;

        /// <summary>A room over her main deck this big or bigger is a saloon.</summary>
        public const double SaloonArea = 15.0;

        /// <summary>A box on a room's floor taller than this is machinery, not furniture.</summary>
        public const double FurnitureHeight = 1.2;

        /// <summary>How near its floor a box stands to stand on it.</summary>
        public const double OnFloor = 0.05;

        /// <summary>
        /// RoomDressing.NAMED in its order: the first word a room's name holds, any case, says what
        /// it is — "officer" and "engineer" read as nothing, so officers' quarters are no office
        /// and an engineers' mess no engine room. Her own kinds come first, the engine and boiler
        /// rooms, her baths and her court last.
        /// </summary>
        private static readonly (string Word, RoomKind Kind)[] Words =
        {
            ("dining", RoomKind.Dining), ("staircase", RoomKind.Staircase), ("deck corridor", RoomKind.FirstCorridor),
            ("berths", RoomKind.Berths), ("quarters", RoomKind.Berths), ("cabins", RoomKind.Berths),
            ("stateroom", RoomKind.Cabin), ("printer's room", RoomKind.Service), ("'s room", RoomKind.Cabin),
            ("s' room", RoomKind.Cabin), ("'s cabin", RoomKind.Cabin), ("s' cabin", RoomKind.Cabin), ("third-class room", RoomKind.Cabin), ("hospital", RoomKind.Berths),
            ("'s mess", RoomKind.Saloon), ("s' mess", RoomKind.Saloon), ("sitting room", RoomKind.Saloon),
            ("lavatory", RoomKind.Service), ("pantry", RoomKind.Service), ("servery", RoomKind.Service),
            ("cloak room", RoomKind.Service), ("darkroom", RoomKind.Service), ("marconi room", RoomKind.Service),
            ("silent room", RoomKind.Service), ("chart room", RoomKind.Service), ("navigating room", RoomKind.Service),
            ("vestibule", RoomKind.Passage), ("tank room", RoomKind.Tank), ("machinery room", RoomKind.Tank),
            ("galley", RoomKind.Service), ("gymnasium", RoomKind.Service), ("office", RoomKind.Service),
            ("shop", RoomKind.Service), ("surgery", RoomKind.Service), ("lamp room", RoomKind.Service),
            ("linen room", RoomKind.Service), ("drying room", RoomKind.Service), ("potato", RoomKind.Service),
            ("ash place", RoomKind.Service), ("instrument room", RoomKind.Service), ("wardrobe room", RoomKind.Service),
            ("bake", RoomKind.Service), ("bread room", RoomKind.Service), ("vegetable", RoomKind.Service),
            ("larder", RoomKind.Service), ("knives", RoomKind.Service), ("cold store", RoomKind.Service),
            ("wash place", RoomKind.Service), ("w.c.", RoomKind.Service), ("t.r.s.", RoomKind.Service),
            ("room marked l", RoomKind.Service), ("café", RoomKind.Public), ("restaurant", RoomKind.Public),
            ("lounge", RoomKind.Public), ("smoking", RoomKind.Public), ("reading", RoomKind.Public),
            ("reception", RoomKind.Public), ("entrance", RoomKind.Public), ("general room", RoomKind.Public),
            ("open space", RoomKind.Public), ("library", RoomKind.Public), ("double bottom", RoomKind.Tank),
            ("side passage", RoomKind.Tank), ("peak tank", RoomKind.Tank), ("passage", RoomKind.Passage),
            ("ladder", RoomKind.Passage), ("stair", RoomKind.Passage), ("landing", RoomKind.Passage),
            ("shaft tunnel", RoomKind.Shaft), ("steering gear", RoomKind.Steering), ("chain locker", RoomKind.Locker),
            ("car deck", RoomKind.Vehicle), ("store", RoomKind.Hold), ("bunker", RoomKind.Hold), ("coal", RoomKind.Hold),
            ("coke", RoomKind.Hold), ("engine", RoomKind.Engine), ("stokehold", RoomKind.Engine), ("dynamo", RoomKind.Engine),
            ("hold", RoomKind.Hold), ("baggage", RoomKind.Hold), ("mail room", RoomKind.Hold), ("wheelhouse", RoomKind.Helm),
            ("corridor", RoomKind.Passage), ("road", RoomKind.Passage), ("bar", RoomKind.Saloon), ("saloon", RoomKind.Saloon),
            ("boiler", RoomKind.Boiler), ("bath", RoomKind.Bath), ("court", RoomKind.Squash),
        };

        /// <summary>
        /// Every room of a layout's kind, in her rooms' order. A narrow room is a passage when
        /// doorways, given, counts two or more for it, else a cuddy; with none given, a passage.
        /// </summary>
        public static RoomKind[] Of(ShipLayout layout, Func<ShipRoom, int>? doorways = null)
        {
            List<ShipBlocker> machinery = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && !RoomFurniture.IsWall(blocker)
                    && blocker.Top - blocker.Bottom > FurnitureHeight)
                {
                    machinery.Add(blocker);
                }
            }

            double topFloor = double.NegativeInfinity;
            bool wheelhouse = false;
            foreach (ShipRoom room in layout.Rooms)
            {
                topFloor = Math.Max(topFloor, room.FloorHeight);
                wheelhouse = wheelhouse || room.Name.ToLowerInvariant().Contains("wheelhouse");
            }

            RoomKind[] kinds = new RoomKind[layout.Rooms.Count];
            for (int index = 0; index < kinds.Length; index++)
            {
                kinds[index] = KindOf(layout.Rooms[index], machinery, topFloor, wheelhouse, doorways);
            }

            return kinds;
        }

        /// <summary>The kind a room's name alone says, or null where it says none.</summary>
        public static RoomKind? Named(string name)
        {
            string named = name.ToLowerInvariant().Replace("officer", string.Empty).Replace("engineer", string.Empty);
            foreach ((string word, RoomKind kind) in Words)
            {
                if (named.Contains(word))
                {
                    return kind;
                }
            }

            return null;
        }

        private static RoomKind KindOf(
            ShipRoom room, List<ShipBlocker> machinery, double topFloor, bool wheelhouse, Func<ShipRoom, int>? doorways)
        {
            RoomKind? named = Named(room.Name);
            if (named != null)
            {
                return named.Value;
            }

            foreach (ShipBlocker blocker in machinery)
            {
                if (Math.Abs(blocker.Bottom - room.FloorHeight) < OnFloor && room.Area.HasPoint(blocker.Area.GetCenter()))
                {
                    return RoomKind.Engine;
                }
            }

            Vec2 size = room.Area.Size;
            if (Math.Min(size.X, size.Y) < Corridor)
            {
                return doorways == null || doorways(room) >= 2 ? RoomKind.Passage : RoomKind.Cuddy;
            }

            double area = size.X * size.Y;
            if (room.FloorHeight >= topFloor && area < SaloonArea && !wheelhouse)
            {
                return RoomKind.Helm;
            }

            if (room.FloorHeight < 0.0)
            {
                return area >= HoldArea ? RoomKind.Hold : RoomKind.Steerage;
            }

            return area >= SaloonArea ? RoomKind.Saloon : RoomKind.Cabin;
        }
    }
}

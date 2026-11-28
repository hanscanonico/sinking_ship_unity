using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Data
{
    /// <summary>
    /// Reads the parts of a ship's layout from their exported JSON: one function a class,
    /// each taking the object and where it is, reading every field the class has in the
    /// Godot game and refusing any other (DataReader); the layout itself, whole, with her
    /// rooms, her props and her structure.
    /// </summary>
    public static class ShipLoaders
    {
        public static ShipPlatform ReadShipPlatform(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipPlatform", where);
            ShipPlatform platform = new ShipPlatform();
            platform.Name = reader.ReadString("name");
            platform.Area = reader.ReadRect2("area");
            platform.Height = reader.ReadDouble("height");
            platform.Slab = reader.ReadBool("slab");
            platform.Fitted = reader.ReadBool("fitted");
            reader.End();
            return platform;
        }

        public static ShipRamp ReadShipRamp(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipRamp", where);
            ShipRamp ramp = new ShipRamp();
            ramp.Area = reader.ReadRect2("area");
            ramp.Axis = (ShipRamp.RampAxis)reader.ReadEnum("axis", 2);
            ramp.StartHeight = reader.ReadDouble("start_height");
            ramp.EndHeight = reader.ReadDouble("end_height");
            ramp.Fitted = reader.ReadBool("fitted");
            reader.End();
            return ramp;
        }

        public static ShipBlocker ReadShipBlocker(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipBlocker", where);
            ShipBlocker blocker = new ShipBlocker();
            blocker.Shape = (ShipBlocker.BlockerShape)reader.ReadEnum("shape", 2);
            blocker.Area = reader.ReadRect2("area");
            blocker.Centre = reader.ReadVec2("centre");
            blocker.Radius = reader.ReadDouble("radius");
            blocker.Bottom = reader.ReadDouble("bottom");
            blocker.Top = reader.ReadDouble("top");
            blocker.Fitted = reader.ReadBool("fitted");
            blocker.Name = reader.ReadString("name");
            reader.End();
            return blocker;
        }

        public static ShipRailing ReadShipRailing(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipRailing", where);
            ShipRailing railing = new ShipRailing();
            railing.Platform = reader.ReadInt("platform");
            railing.From = reader.ReadVec2("from");
            railing.To = reader.ReadVec2("to");
            reader.End();
            return railing;
        }

        public static ShipLadder ReadShipLadder(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipLadder", where);
            ShipLadder ladder = new ShipLadder();
            ladder.Platform = reader.ReadInt("platform");
            ladder.From = reader.ReadVec2("from");
            ladder.To = reader.ReadVec2("to");
            reader.End();
            return ladder;
        }

        public static ShipBonusSpot ReadShipBonusSpot(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipBonusSpot", where);
            ShipBonusSpot spot = new ShipBonusSpot();
            spot.Point = reader.ReadVec3("point");
            spot.Room = reader.ReadInt("room");
            reader.End();
            return spot;
        }

        /// <summary>
        /// A ship's layout, whole: every part of her, her rooms, her props — each handed the
        /// kinds there are (ShipProp.Kinds), when given — and her structure, null on a ship
        /// the physics does not float.
        /// </summary>
        public static ShipLayout ReadShipLayout(JsonValue value, string where, PropKinds? kinds = null)
        {
            DataReader reader = new DataReader(value, "ShipLayout", where);
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = reader.ReadDouble("freeboard");
            layout.DeckThickness = reader.ReadDouble("deck_thickness");
            layout.Platforms = reader.ReadObjects("platforms", ReadShipPlatform);
            layout.Ramps = reader.ReadObjects("ramps", ReadShipRamp);
            layout.Blockers = reader.ReadObjects("blockers", ReadShipBlocker);
            layout.Railings = reader.ReadObjects("railings", ReadShipRailing);
            layout.Ladders = reader.ReadObjects("ladders", ReadShipLadder);
            layout.Spawns = new System.Collections.Generic.List<Vec3>(reader.ReadVec3Array("spawns"));
            layout.MinSeats = reader.ReadInt("min_seats");
            layout.MaxSeats = reader.ReadInt("max_seats");
            layout.Props = reader.ReadObjects("props", ReadShipProp);
            foreach (ShipProp prop in layout.Props)
            {
                prop.Kinds = kinds;
            }

            layout.Rooms = reader.ReadObjects("rooms", ReadShipRoom);
            layout.BonusSpots = reader.ReadObjects("bonus_spots", ReadShipBonusSpot);
            layout.Dressed = reader.ReadBool("dressed");
            layout.WhiteAbove = reader.ReadDouble("white_above");
            JsonValue? structure = reader.ReadObject("structure");
            if (structure != null)
            {
                layout.Structure = SinkingLoaders.ReadShipStructure(structure, reader.At("structure"));
            }

            reader.End();
            return layout;
        }

        public static ShipRoom ReadShipRoom(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipRoom", where);
            ShipRoom room = new ShipRoom();
            room.Name = reader.ReadString("name");
            room.Area = reader.ReadRect2("area");
            room.FloorHeight = reader.ReadDouble("floor_height");
            room.CrawlSpace = reader.ReadBool("crawl_space");
            reader.End();
            return room;
        }

        public static ShipProp ReadShipProp(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ShipProp", where);
            ShipProp made = new ShipProp();
            made.Kind = reader.ReadString("kind");
            made.Railing = reader.ReadInt("railing");
            made.Pos = reader.ReadVec3("pos");
            made.FacingDeg = reader.ReadDouble("facing_deg");
            made.Radius = reader.ReadDouble("radius");
            made.Height = reader.ReadDouble("height");
            made.Mass = reader.ReadDouble("mass");
            made.GripAngleDeg = reader.ReadDouble("grip_angle_deg");
            made.Friction = reader.ReadDouble("friction");
            reader.End();
            return made;
        }

        public static PropKind ReadPropKind(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "PropKind", where);
            PropKind made = new PropKind();
            made.Holdable = reader.ReadBool("holdable");
            made.Solid = reader.ReadBool("solid");
            made.Lid = reader.ReadBool("lid");
            made.Radius = reader.ReadDouble("radius");
            made.Height = reader.ReadDouble("height");
            made.Draft = reader.ReadDouble("draft");
            made.FloatsAboard = reader.ReadBool("floats_aboard");
            made.GivesWay = reader.ReadBool("gives_way");
            made.Harmless = reader.ReadBool("harmless");
            made.CarryWalk = reader.ReadDouble("carry_walk");
            made.CarryBrace = reader.ReadBool("carry_brace");
            made.CarryCharge = reader.ReadBool("carry_charge");
            made.LooseOnCharge = reader.ReadBool("loose_on_charge");
            made.Afloat = reader.ReadBool("afloat");
            made.SeaColdRate = reader.ReadDouble("sea_cold_rate");
            reader.End();
            return made;
        }
    }
}

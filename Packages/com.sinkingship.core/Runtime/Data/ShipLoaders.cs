namespace SinkingShip.Core.Data
{
    /// <summary>
    /// Reads the parts of a ship's layout from their exported JSON: one function a class,
    /// each taking the object and where it is, reading every field the class has in the
    /// Godot game and refusing any other (DataReader). The layout itself, her rooms and
    /// her props come with the slices that port them, each adding its function here and
    /// reading these with ReadObjects.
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
    }
}

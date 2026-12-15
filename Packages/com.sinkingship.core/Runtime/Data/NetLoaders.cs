using SinkingShip.Core.Net;

namespace SinkingShip.Core.Data
{
    /// <summary>The loaders of the net layer's rules (Data/net).</summary>
    public static class NetLoaders
    {
        public static NetRules ReadNetRules(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "NetRules", where);
            NetRules made = new NetRules();
            made.SnapshotInterval = reader.ReadInt("snapshot_interval");
            made.InterpDelay = reader.ReadDouble("interp_delay");
            made.InputRedundancy = reader.ReadInt("input_redundancy");
            made.LeadBuffer = reader.ReadDouble("lead_buffer");
            made.LeadSlack = reader.ReadDouble("lead_slack");
            made.PredictionCap = reader.ReadDouble("prediction_cap");
            made.TrustLimit = reader.ReadDouble("trust_limit");
            made.CorrectionTime = reader.ReadDouble("correction_time");
            reader.End();
            return made;
        }

        public static ServerRules ReadServerRules(JsonValue value, string where)
        {
            DataReader reader = new DataReader(value, "ServerRules", where);
            ServerRules made = new ServerRules();
            made.Port = reader.ReadInt("port");
            made.BindAddress = reader.ReadString("bind_address");
            made.DefaultServerUrl = reader.ReadString("default_server_url");
            made.HeadlessFps = reader.ReadInt("headless_fps");
            made.MaxConnections = reader.ReadInt("max_connections");
            made.MaxRooms = reader.ReadInt("max_rooms");
            made.PlayersPerRoom = reader.ReadInt("players_per_room");
            made.NameLength = reader.ReadInt("name_length");
            made.RoomAttempts = reader.ReadInt("room_attempts");
            made.AttemptRefill = reader.ReadDouble("attempt_refill");
            made.StartsPerSecond = reader.ReadInt("starts_per_second");
            made.StartCooldown = reader.ReadDouble("start_cooldown");
            made.PacketBytes = reader.ReadInt("packet_bytes");
            made.PacketsPerSecond = reader.ReadInt("packets_per_second");
            made.OutboundBacklog = reader.ReadInt("outbound_backlog");
            made.HandshakeTimeout = reader.ReadDouble("handshake_timeout");
            made.HelloTimeout = reader.ReadDouble("hello_timeout");
            made.LobbyTimeout = reader.ReadDouble("lobby_timeout");
            made.IdleRoomTimeout = reader.ReadDouble("idle_room_timeout");
            made.SilenceTimeout = reader.ReadDouble("silence_timeout");
            made.LoadTimeout = reader.ReadDouble("load_timeout");
            made.QuickWait = reader.ReadDouble("quick_wait");
            made.FinishedLinger = reader.ReadDouble("finished_linger");
            made.RefusalLinger = reader.ReadDouble("refusal_linger");
            made.PingInterval = reader.ReadDouble("ping_interval");
            made.LogInterval = reader.ReadDouble("log_interval");
            if (reader.Has("max_bakes"))
            {
                made.MaxBakes = reader.ReadInt("max_bakes");
            }

            // The reference's timeline sent a page at a time: none is, each player baking her sinking.
            reader.Gone("timeline_lead");
            reader.Gone("timeline_bytes_per_beat");
            made.Fast = reader.ReadBool("fast");
            made.Bonuses = reader.ReadBool("bonuses");

            // The Rust port's, past the reference's (its protocol 14 and ADR 0129).
            if (reader.Has("quick_ships"))
            {
                made.QuickShips = reader.ReadStrings("quick_ships");
            }

            if (reader.Has("time_of_day"))
            {
                made.TimeOfDay = reader.ReadString("time_of_day");
            }

            if (reader.Has("heavy_ships"))
            {
                made.HeavyShips = reader.ReadStrings("heavy_ships");
            }

            if (reader.Has("max_heavy_rooms"))
            {
                made.MaxHeavyRooms = reader.ReadInt("max_heavy_rooms");
            }

            reader.End();
            return made;
        }
    }
}

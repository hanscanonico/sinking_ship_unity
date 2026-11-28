namespace SinkingShip.Core
{
    /// <summary>
    /// The two meters a swimmer runs on (#861), each its own: the cold is the water's on its
    /// body, the breath the air its head has not got. MatchSim counts both each tick (Water).
    /// </summary>
    public static class SwimMeters
    {
        /// <summary>
        /// Whether a player, so tall, has its head under the water it swims in under a pose
        /// with her as surfaces has her: a swimmer's, not climbing, its head
        /// (BrawlRules.HeadHeight) below where that water stands over it (BodyWater.Height) —
        /// held down by a deck with no air under it, or dunked by a dive or a pour. Afloat its
        /// head rides above the water, in a pocket as on the open sea; and a body on its feet
        /// stands no deeper than it wades.
        /// </summary>
        public static bool HeadUnder(PlayerState player, double height, Surfaces surfaces, BrawlRules rules, ShipPose pose)
        {
            if (player.Body != PlayerState.PlayerBody.Swimming || player.IsClimbing())
            {
                return false;
            }

            double head = player.Pos.Y + rules.HeadHeight(height);
            return head < BodyWater.Height(surfaces, rules, pose, player.Pos);
        }

        /// <summary>
        /// One tick of the breath of a player, so tall, under rules: running out with its head
        /// under the water (HeadUnder), coming back at breath_regen with it in the air — afloat,
        /// on its feet or climbing.
        /// </summary>
        public static void Breathe(PlayerState player, double height, Surfaces surfaces, BrawlRules rules, ShipPose pose)
        {
            double dt = Ticks.SecondsPerTick;
            if (HeadUnder(player, height, surfaces, rules, pose))
            {
                player.Breath = SimMath.Max(player.Breath - dt, 0.0);
            }
            else
            {
                player.Breath = SimMath.Min(player.Breath + (rules.BreathRegen * dt), rules.BreathMeter);
            }
        }

        /// <summary>
        /// One tick of the cold on a player, so tall, swimming and not climbing, its seat's
        /// rules mine: its meter drains at pocket_cold_rate of the open water's with its head in
        /// trapped air (Q22), at the sea_cold_rate of a prop it holds that keeps it afloat
        /// (#273), the lower of the two where both do.
        /// </summary>
        public static void Chill(PlayerState player, double height, SeatRules mine, BrawlRules rules, ShipPose pose)
        {
            Vec3 head = player.Pos + (Vec3.Up * rules.HeadHeight(height));
            double rate = pose.InPocket(head) ? rules.PocketColdRate : 1.0;
            rate = SimMath.Min(rate, mine.SeaColdRate);
            player.Cold = SimMath.Max(player.Cold - (Ticks.SecondsPerTick * rate), 0.0);
        }

        /// <summary>A spare life's (Double life): both of a player's meters full again.</summary>
        public static void Refill(PlayerState player, BrawlRules rules)
        {
            player.Cold = rules.ColdMeter;
            player.Breath = rules.BreathMeter;
        }

        /// <summary>
        /// How a player, a meter of its empty in the water, goes out: by the cold when that
        /// meter is, drowned when only its breath is.
        /// </summary>
        public static PlayerState.Cause Cause(PlayerState player)
        {
            return player.Cold > 0.0 ? PlayerState.Cause.Drowned : PlayerState.Cause.Cold;
        }
    }
}

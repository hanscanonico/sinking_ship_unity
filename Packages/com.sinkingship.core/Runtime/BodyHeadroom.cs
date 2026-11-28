namespace SinkingShip.Core
{
    /// <summary>
    /// The room a swimmer has under what is over its head (Surfaces.Ceiling, D6), asked the
    /// one way by all of Movement that floats one: where it rests, and what stops it rising.
    /// </summary>
    public static class BodyHeadroom
    {
        /// <summary>
        /// How far apart a swimmer looks for a ceiling along the way it swims, out to where its
        /// circle reaches next (Swimming): half the thinnest lintel, so none slips between.
        /// </summary>
        public const double DuckLook = 0.1;

        /// <summary>
        /// The highest a swimmer of the rules with its feet at from — where they are in x/z, at
        /// the height they came from — may be, as the surfaces have her: its height under the
        /// lowest deck over its head (Surfaces.Ceiling) — and, swimming a heading, under the
        /// lowest along the way to where its circle reaches next, so it ducks under a lintel or
        /// a deck's edge it swims into: through a flooded doorway into the next cell, to surface
        /// there. Not under one it floats over — stand_depth under its water at sea — nor one
        /// too low for a body over bottom. Under a deck the sea is filling, it stays under that
        /// deck as the water closes over its head; a head pressed into the deck — by as little
        /// as its feet's height rounds up, ClearanceSlack under it — would be pushed out
        /// sideways by it, through a wall or the hull. Its bottom is under it: come from deeper
        /// water over the edge of a flooded deck, more than a step under that deck's top, it is
        /// on that deck (Movement.ComeToRest lifts it there) and looks for what is over its head
        /// from there — that deck is its floor, never a ceiling to be put under.
        /// </summary>
        public static double Swimming(
            Surfaces surfaces, BrawlRules rules, Vec3 from, Vec2 heading, double sea, double bottom, double height)
        {
            double body = height + Surfaces.ClearanceSlack;
            Vec3 feet = new Vec3(from.X, SimMath.Max(from.Y, bottom), from.Z);
            double room = surfaces.Ceiling(feet, rules.StepHeight) - body;
            if (heading == Vec2.Zero)
            {
                return room;
            }

            double reach = rules.BodyRadius + (rules.SwimSpeed * Ticks.SecondsPerTick);
            int looks = SimMath.CeilToInt(reach / DuckLook);
            for (int look = 1; look < looks + 1; look++)
            {
                Vec3 ahead = feet + (new Vec3(heading.X, 0.0, heading.Y) * (reach * look / looks));
                double over = surfaces.Ceiling(ahead, rules.StepHeight);
                if (over > sea - rules.StandDepth && over - body >= bottom)
                {
                    room = SimMath.Min(room, over - body);
                }
            }

            return room;
        }
    }
}

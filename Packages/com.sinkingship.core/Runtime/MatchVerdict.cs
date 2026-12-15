using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// How the sea settles a match and how its seats are placed (§5b.1, D4): who the sea
    /// puts out on a tick, and each seat's place as it goes out, the match ending once nobody
    /// is left, or one is and her sinking is over: every match is played for survival.
    /// MatchSim asks it each tick, after the water, in seat order.
    /// </summary>
    public static class MatchVerdict
    {
        /// <summary>
        /// The seats of live — the seats on one piece of her (Pieces, SH33): every seat,
        /// while she does not break — who go out with that piece on a tick: on the tick it
        /// is gone (goneTick), whoever is still inside it, in seat order, as poseNow has its
        /// cells — the frame the tick stands in on it (SH32).
        /// </summary>
        public static List<PlayerState> GoneWith(List<PlayerState> live, ShipPose poseNow, int tick, int goneTick)
        {
            List<PlayerState> going = new List<PlayerState>();
            foreach (PlayerState player in live)
            {
                if (tick == goneTick && poseNow.CellAt(player.Pos) != CellMap.None)
                {
                    going.Add(player);
                }
            }

            return going;
        }

        /// <summary>
        /// The seats of left — every seat still in that no piece took with it (GoneWith) —
        /// the sea puts out once nothing but the cold can change: every one of them swims and
        /// sunk says every surface of her still standing is wade_depth under the sea
        /// (Surfaces.Sunk, asked only then). They all go out by the cold, but for the one with
        /// the most cold left — its spare meter counted (ColdLeft, spares) — when it has the
        /// most alone. In a tie for the most they all go out, and their places say who won, if
        /// any (Place): a draw, the sea's, only between seats alike in all it counts. Nothing
        /// else ends a match: on a wreck that keeps dry footing — on her side on the bottom,
        /// or upside down on her air — it goes on until one seat is left, however long (Q21).
        /// </summary>
        public static List<PlayerState> ByTheCold(List<PlayerState> left, Func<bool> sunk, double[] spares)
        {
            List<PlayerState> going = new List<PlayerState>();
            if (left.Count < 2)
            {
                return going;
            }

            foreach (PlayerState player in left)
            {
                if (player.Body != PlayerState.PlayerBody.Swimming)
                {
                    return going;
                }
            }

            if (!sunk())
            {
                return going;
            }

            double most = 0.0;
            int warmest = 0;
            foreach (PlayerState player in left)
            {
                double cold = ColdLeft(player, spares);
                if (cold > most)
                {
                    most = cold;
                    warmest = 0;
                }

                if (cold == most)
                {
                    warmest += 1;
                }
            }

            foreach (PlayerState player in left)
            {
                if (warmest > 1 || ColdLeft(player, spares) != most)
                {
                    going.Add(player);
                }
            }

            return going;
        }

        /// <summary>
        /// The cold a player has left, in seconds: its meter's, and each unspent spare meter
        /// its bonuses give it (Double life, #307) a full meter more — spares each seat's, by
        /// seat, none when empty.
        /// </summary>
        public static double ColdLeft(PlayerState player, double[] spares)
        {
            return player.Cold + (spares.Length != 0 ? spares[player.Seat] : 0.0);
        }

        /// <summary>
        /// Whether one places above other, both out on one tick: more cold left (ColdLeft,
        /// spares); as much, the drier — fewer ticks swum all match, the game being to be the
        /// last one dry (#856); as dry, more shoves landed. Alike in all three, neither does,
        /// and they share a place.
        /// </summary>
        public static bool Outlasts(PlayerState one, PlayerState other, double[] spares)
        {
            double cold = ColdLeft(one, spares) - ColdLeft(other, spares);
            if (cold != 0.0)
            {
                return cold > 0.0;
            }

            if (one.WetTicks != other.WetTicks)
            {
                return one.WetTicks < other.WetTicks;
            }

            return one.Shoves > other.Shoves;
        }

        /// <summary>
        /// Places exits, the seats out of state's match on a tick, into events: seats out on
        /// the same tick share a place, unless one outlasts the other (Outlasts) — more cold
        /// left, then drier, then more shoves landed — and with every seat out, one alone at
        /// the top place has won (MatchState.Winner): the spare meters of spares, those of the
        /// seats the last swim put out (ByTheCold) as they stood before they went, counted and
        /// no other's. None left ends the match, or one once tick reaches overTick — the tick
        /// her sinking is over (EndTick) — so a lone seat plays on until then, and a wreck that
        /// keeps dry footing (Q21) cannot: every match is played for survival. lastStanding
        /// plays the battle royale's end instead, the reference's (MatchConfig.LastStanding):
        /// one or none left as seats go out ends it.
        /// </summary>
        public static void Place(
            MatchState state,
            List<PlayerState> exits,
            int tick,
            List<SimEvent> events,
            bool lastStanding = false,
            int overTick = -1,
            double[]? spares = null)
        {
            double[] spare = spares ?? Array.Empty<double>();
            int remaining = state.Remaining();
            foreach (PlayerState player in exits)
            {
                int ahead = 0;
                foreach (PlayerState other in exits)
                {
                    if (Outlasts(other, player, spare))
                    {
                        ahead += 1;
                    }
                }

                player.Place = remaining + 1 + ahead;
                events.Add(
                    SimEvent.SeatOut(
                        tick, player.Seat, player.Place, player.OutCause, player.LastHitBy, player.LastHitCrate));
            }

            if (!Ends(remaining, exits.Count != 0, tick, lastStanding, overTick))
            {
                return;
            }

            state.Phase = MatchState.MatchPhase.Ended;
            int winner = state.Winner();
            if (winner != -1)
            {
                state.Seats[winner].Place = 1;
            }

            events.Add(SimEvent.MatchEnded(tick, winner));
        }

        /// <summary>
        /// Whether a match ends on a tick with so many seats in, went saying whether any went
        /// out on it (Place).
        /// </summary>
        private static bool Ends(int remaining, bool went, int tick, bool lastStanding, int overTick)
        {
            if (lastStanding)
            {
                return went && remaining <= 1;
            }

            return remaining == 0 || (remaining == 1 && tick >= overTick);
        }
    }
}

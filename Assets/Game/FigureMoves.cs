using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Which move a figure shows, read off one seat's snapshot entry (D5): a pose for a state
    /// the sim already decided, and nothing fed back. The Godot game's BrawlerAnimation.
    /// </summary>
    public static class FigureMoves
    {
        /// <summary>Speeds across the deck, m/s, under which the feet stand, and a swimmer treads water.</summary>
        public const double WalkFrom = 0.4;
        public const double SwimFrom = 0.5;

        /// <summary>Seconds a landing is shown for, by a body that came down standing.</summary>
        public const float LandSeconds = 0.3f;

        /// <summary>
        /// The move for a seat's snapshot entry, moving at a speed across the deck — in a crawl
        /// space a crawl whatever it does there. On its feet it is Idle whatever its speed:
        /// SeatFigure makes a walk or a run of that by how fast it goes. Hanging by a railing or a
        /// deck edge, or pulling itself up it, it climbs; scrambling up a face too steep to stand
        /// on, it crawls, on hands and feet (the Rust game's ADR 0106).
        /// </summary>
        public static FigureMove Of(Dictionary<string, object> entry, double speed, bool crawling)
        {
            if ((int)entry["hang"] != 0)
            {
                return FigureMove.Climb;
            }

            PlayerState.PlayerBody body = (PlayerState.PlayerBody)(int)entry["state"];
            if (body == PlayerState.PlayerBody.Airborne)
            {
                // A jump springs up off the ground and falls like any fall once it tops out.
                return (bool)entry["jumped"] && ((Vec3)entry["vel"]).Y > 0.0 ? FigureMove.Jump : FigureMove.Fall;
            }

            if (body == PlayerState.PlayerBody.Swimming)
            {
                if ((int)entry["climb"] > 0)
                {
                    return FigureMove.Climb;
                }

                return speed >= SwimFrom ? FigureMove.Swim : FigureMove.Tread;
            }

            if (crawling)
            {
                return FigureMove.Crawl;
            }

            if ((int)entry["stagger"] > 0)
            {
                return FigureMove.Stagger;
            }

            switch ((PlayerState.PlayerAction)(int)entry["action"])
            {
                case PlayerState.PlayerAction.Windup:
                case PlayerState.PlayerAction.Charge:
                    return FigureMove.Windup;
                case PlayerState.PlayerAction.Active:
                    return FigureMove.Shove;
            }

            if ((bool)entry["bracing"])
            {
                return FigureMove.Brace;
            }

            return (bool)entry["scrambling"] ? FigureMove.Crawl : FigureMove.Idle;
        }

        /// <summary>
        /// Seconds the move before fades out as this one comes in: a shove snaps into its pose
        /// so the telegraph lands on its tick, a stagger is at once.
        /// </summary>
        public static float Blend(FigureMove move)
        {
            switch (move)
            {
                case FigureMove.Windup:
                case FigureMove.Shove:
                case FigureMove.Jump:
                    return 0.06f;
                case FigureMove.Stagger:
                    return 0.05f;
                case FigureMove.Brace:
                case FigureMove.Land:
                    return 0.1f;
                case FigureMove.Fall:
                case FigureMove.Climb:
                    return 0.15f;
                default:
                    return 0.2f;
            }
        }

        /// <summary>Whether a move's clip plays once and holds its end, and is not gone round.</summary>
        public static bool Once(FigureMove move)
        {
            return move == FigureMove.Jump || move == FigureMove.Land || move == FigureMove.Stagger
                || move == FigureMove.Windup || move == FigureMove.Shove;
        }
    }
}

using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The piece of her a sinking's effect is on once her hull has parted (SH33; the Godot
    /// game's FxPieces and PieceViews, #466 and #478): a point is on the piece standing whose
    /// stretch it lies along — of the pieces she is in, aft to fore, the last that begins at or
    /// aft of it, so a point between two torn ends goes with the fore one and none is ever on
    /// no piece —, a seat's cue on the piece its seat is on; and each is read and drawn as that
    /// piece stands (ShipPose.OfPiece), never as the whole ship's pose, which follows only her
    /// first piece. While she is whole, or for a hull that never breaks, the one piece is the
    /// whole ship and its pose the pose itself. Presentation only: it reads the poses the
    /// schedule hands out and makes none.
    /// </summary>
    public static class FxPieces
    {
        /// <summary>Of the pieces of her standing, aft to fore, the one an x along her lies on.</summary>
        public static int Along(int[] standing, SinkSchedule schedule, double x)
        {
            for (int at = standing.Length - 1; at > 0; at--)
            {
                if (x >= schedule.SpanOf(standing[at]).X)
                {
                    return standing[at];
                }
            }

            return standing[0];
        }

        /// <summary>The pose of the piece a ship point lies on, as a pose of the schedule's has her: the pose itself while she is whole.</summary>
        public static ShipPose At(SinkSchedule schedule, ShipPose pose, Vec3 point)
        {
            return SinkingFx.Whole(pose) ? pose : pose.OfPiece(Along(pose.Standing, schedule, point.X));
        }

        /// <summary>
        /// The stretch along her (x, from and to) whose points are on the piece standing at a
        /// place among those standing, as Along hands them out: from where it begins — from
        /// her far aft for the first — to where the next begins, or her far fore for the last.
        /// </summary>
        public static Vec2 Stretch(int[] standing, SinkSchedule schedule, int place)
        {
            double from = place == 0 ? double.NegativeInfinity : schedule.SpanOf(standing[place]).X;
            double to = place == standing.Length - 1 ? double.PositiveInfinity : schedule.SpanOf(standing[place + 1]).X;
            return new Vec2(from, to);
        }

        /// <summary>An area of her plane (x along her) cut to a stretch along her: false where none of it lies in the stretch.</summary>
        public static bool Cut(Rect2 area, Vec2 stretch, out Rect2 cut)
        {
            double from = System.Math.Max(area.Position.X, stretch.X);
            double to = System.Math.Min(area.Position.X + area.Size.X, stretch.Y);
            cut = new Rect2(from, area.Position.Y, System.Math.Max(to - from, 0.0), area.Size.Y);
            return to > from;
        }

        /// <summary>
        /// The piece a cue plays on under a pose: the one it names (FxCue.On); else its seat's,
        /// as the snapshot's seats have it; else the one its point lies on. The whole ship while
        /// she is whole.
        /// </summary>
        public static int Of(FxCue cue, ShipPose pose, SinkSchedule schedule, List<Dictionary<string, object>>? seats)
        {
            if (SinkingFx.Whole(pose))
            {
                return pose.Standing[0];
            }

            if (cue.On >= 0)
            {
                return cue.On;
            }

            Dictionary<string, object>? entry = cue.Seat >= 0 && seats != null ? MatchState.EntryOf(seats, cue.Seat) : null;
            if (entry != null && entry.TryGetValue("piece", out object? piece))
            {
                return (int)piece;
            }

            return Along(pose.Standing, schedule, cue.Position.X);
        }
    }
}

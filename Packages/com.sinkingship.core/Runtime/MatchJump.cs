using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A match begun at a moment of its sinking rather than at its first tick — a tool's,
    /// never a rule (§5b.4), and valid because the sinking never depends on play (D7, Q19).
    /// It is the match MatchSim.Create starts, moved on to that tick and live, standing on
    /// whichever of her faces are floors then (Faces, from her decks), every seat stood on dry
    /// footing: on its own spawn where that is dry, else on the dry floors, highest in the
    /// world first, each taking its turn, a body's width apart along it. Nothing else of the
    /// time before is made up: railings whole, crates as loaded. A snapshot (D5), which a host
    /// and its client start from as from any other.
    /// </summary>
    public static class MatchJump
    {
        /// <summary>Seats sharing one floor stand this far apart along her, in metres.</summary>
        public const double Apart = 0.9;

        /// <summary>
        /// The snapshot of a config's match jumped to a tick: once she has broken (SH33), each
        /// seat on the piece of her its spawn stands over — the aft one, where it stands in a
        /// gap between two — on that piece's own floors.
        /// </summary>
        public static Dictionary<string, object> Snapshot(MatchConfig config, int tick)
        {
            MatchSim sim = MatchSim.Create(config);
            MatchState state = sim.State;
            state.Tick = tick;
            if (tick >= config.CountdownTicks)
            {
                state.Phase = MatchState.MatchPhase.Live;
            }

            ShipPose pose = sim.Schedule.PoseAt(tick);
            double step = config.Rules.StepHeight;
            Dictionary<int, int> placed = new Dictionary<int, int>();
            Dictionary<int, List<int>> dryOf = new Dictionary<int, List<int>>();
            foreach (PlayerState player in state.Seats)
            {
                int piece = sim.Pieces.PieceAt(pose.Standing, player.Pos.X);
                if (piece == -1)
                {
                    piece = AftOf(sim.Schedule, pose.Standing, player.Pos.X);
                }

                player.Piece = piece;
                Faces faces = sim.Pieces.Faces(piece);
                ShipPose own = pose.OfPiece(piece);
                int up = faces.UpAt(own, (int)Faces.Up.Deck);
                ShipPose framed = faces.Framed(own, up);
                Surfaces surfaces = faces.Surfaces(up, framed);
                if (!dryOf.ContainsKey(piece))
                {
                    state.Up[piece] = up;
                    if (up == (int)Faces.Up.Deck)
                    {
                        sim.Pieces.Honour(piece, pose, state.BrokenRailings(), state.Props);
                    }
                    else
                    {
                        surfaces.Honour(framed);
                    }

                    dryOf[piece] = DryPlatforms(faces.Layout(up).Platforms, surfaces, framed, step);
                    placed[piece] = 0;
                }

                List<ShipPlatform> floors = faces.Layout(up).Platforms;
                List<int> dry = dryOf[piece];
                Basis into = Faces.ToFrame(up);
                Vec3 feet = into * player.Pos;
                if (!(Dry(surfaces, framed, feet, step) || dry.Count == 0))
                {
                    int at = placed[piece];
                    ShipPlatform platform = floors[dry[at % dry.Count]];
                    Vec2 centre = platform.Area.GetCenter();
                    double along = (at / dry.Count) * Apart;
                    double x = SimMath.Clamp(centre.X + along, platform.Area.Position.X, platform.Area.End.X);
                    feet = new Vec3(x, platform.Height, centre.Y);
                    player.LastLook = InputFrame.QuantizeYaw(new Vec2(-feet.X, -feet.Z).Angle());
                    player.Facing = InputFrame.YawAngle(player.LastLook);
                    placed[piece] = at + 1;
                }

                player.Surface = surfaces.Under(feet, step);
                player.Pos = Faces.ToShip(up) * feet;
            }

            return sim.Snapshot();
        }

        /// <summary>
        /// Of standing, the piece whose span holds x along her, torn ends and all.
        /// </summary>
        private static int AftOf(SinkSchedule schedule, int[] standing, double x)
        {
            foreach (int piece in standing)
            {
                if (x <= schedule.SpanOf(piece).Y)
                {
                    return piece;
                }
            }

            return standing[standing.Length - 1];
        }

        /// <summary>Whether a body's feet stand on a surface the sea has not reached.</summary>
        private static bool Dry(Surfaces surfaces, ShipPose pose, Vec3 feet, double step)
        {
            int under = surfaces.Under(feet, step);
            return under != Surfaces.None && !surfaces.Wet(feet, pose);
        }

        /// <summary>
        /// The floors whose middles stand dry under a pose and hold a body there, the highest in
        /// the world first, the lower number first between two as high.
        /// </summary>
        private static List<int> DryPlatforms(List<ShipPlatform> floors, Surfaces surfaces, ShipPose pose, double step)
        {
            List<KeyValuePair<double, int>> found = new List<KeyValuePair<double, int>>();
            for (int index = 0; index < floors.Count; index++)
            {
                ShipPlatform platform = floors[index];
                Vec2 centre = platform.Area.GetCenter();
                Vec3 feet = new Vec3(centre.X, platform.Height, centre.Y);
                if (Dry(surfaces, pose, feet, step) && surfaces.Under(feet, step) == index)
                {
                    found.Add(new KeyValuePair<double, int>(pose.WorldHeight(feet), index));
                }
            }

            found.Sort((a, b) => a.Key > b.Key ? -1 : (a.Key < b.Key ? 1 : a.Value.CompareTo(b.Value)));
            List<int> made = new List<int>();
            foreach (KeyValuePair<double, int> entry in found)
            {
                made.Add(entry.Value);
            }

            return made;
        }
    }
}

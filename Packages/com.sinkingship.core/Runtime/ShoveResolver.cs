using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Who a shove hits (D13). It reads bodies as data — never the live seats — so a
    /// caller may hand it positions from any moment (SH13 rewinds them for lag
    /// compensation) without the rule changing. Whether a blocker stands between two
    /// bodies it asks the ship's Surfaces.
    /// </summary>
    public static class ShoveResolver
    {
        /// <summary>A body a shove could land on, as of the moment being resolved.</summary>
        public sealed class Candidate
        {
            public int Seat;
            public Vec3 Pos;
            public double Radius;
            public double Height;

            public Candidate(int bodySeat, Vec3 bodyPos, double bodyRadius, double bodyHeight)
            {
                Seat = bodySeat;
                Pos = bodyPos;
                Radius = bodyRadius;
                Height = bodyHeight;
            }
        }

        /// <summary>A shove in its active window: who throws it, from where, and which way.</summary>
        public sealed class Attempt
        {
            public int Seat;
            public Vec3 Origin;
            public double Radius;

            /// <summary>Unit vector in the ship plane (x, z).</summary>
            public Vec2 Direction;

            /// <summary>
            /// How much higher than a body's height over the shover's feet it reaches: a swimmer's
            /// Undertow (the Rust game's ADR 0109), else 0.
            /// </summary>
            public double ReachUp;

            public Attempt(int shoverSeat, Vec3 shoverPos, double shoverRadius, Vec2 shoveDirection, double reachUp = 0.0)
            {
                Seat = shoverSeat;
                Origin = shoverPos;
                Radius = shoverRadius;
                Direction = shoveDirection;
                ReachUp = reachUp;
            }
        }

        public sealed class Hit
        {
            public int Shover;
            public int Target;

            /// <summary>The shove's direction, which is where the target is sent.</summary>
            public Vec2 Direction;

            public Hit(int shoverSeat, int targetSeat, Vec2 shoveDirection)
            {
                Shover = shoverSeat;
                Target = targetSeat;
                Direction = shoveDirection;
            }
        }

        /// <summary>
        /// Every hit of every attempt, all against the same candidates: simultaneous shoves all
        /// land. Ordered by attempt, then by candidate. The surfaces are the ship's, and step
        /// the rules' step_height.
        /// </summary>
        public static List<Hit> Resolve(
            List<Attempt> attempts,
            List<Candidate> candidates,
            double reach,
            double coneDeg,
            Surfaces surfaces,
            double step)
        {
            List<Hit> hits = new List<Hit>();
            foreach (Attempt attempt in attempts)
            {
                foreach (Candidate candidate in candidates)
                {
                    if (candidate.Seat == attempt.Seat)
                    {
                        continue;
                    }

                    if (Lands(
                        attempt.Origin,
                        attempt.Radius,
                        attempt.Direction,
                        candidate,
                        reach,
                        coneDeg,
                        surfaces,
                        step,
                        attempt.ReachUp))
                    {
                        hits.Add(new Hit(attempt.Seat, candidate.Seat, attempt.Direction));
                    }
                }
            }

            return hits;
        }

        /// <summary>
        /// True when a target is within reach beyond both bodies' edges, inside the half-angle
        /// coneDeg of a direction, level enough with the shover to touch — reachUp higher for a
        /// swimmer's Undertow — and no blocker stands between them.
        /// </summary>
        public static bool Lands(
            Vec3 origin,
            double radius,
            Vec2 direction,
            Candidate target,
            double reach,
            double coneDeg,
            Surfaces surfaces,
            double step,
            double reachUp = 0.0)
        {
            double over = target.Pos.Y - origin.Y;
            if (over <= -target.Height || over >= target.Height + reachUp)
            {
                return false;
            }

            Vec2 offset = new Vec2(target.Pos.X - origin.X, target.Pos.Z - origin.Z);
            double gap = offset.Length() - radius - target.Radius;
            if (gap > reach)
            {
                return false;
            }

            if (surfaces.Blocked(origin, target.Pos, target.Height, step))
            {
                return false;
            }

            if (offset.IsZeroApprox())
            {
                return true;
            }

            return SimMath.Abs(direction.AngleTo(offset)) <= SimMath.DegToRad(coneDeg);
        }

        /// <summary>
        /// The facing a shove starting now should take: toward the nearest candidate a shove
        /// could reach inside the half-angle coneDeg of a facing, or the facing unchanged when
        /// there is none. Ties go to the lower seat. A shove reaching up higher (Undertow) is
        /// aimed at what it reaches.
        /// </summary>
        public static double Autoaim(
            Candidate shover,
            double facing,
            List<Candidate> candidates,
            double reach,
            double coneDeg,
            Surfaces surfaces,
            double step,
            double reachUp = 0.0)
        {
            Vec2 direction = Vec2.FromAngle(facing);
            double bestGap = double.PositiveInfinity;
            double bestFacing = facing;
            foreach (Candidate candidate in candidates)
            {
                if (candidate.Seat == shover.Seat)
                {
                    continue;
                }

                if (!Lands(shover.Pos, shover.Radius, direction, candidate, reach, coneDeg, surfaces, step, reachUp))
                {
                    continue;
                }

                Vec2 offset = new Vec2(candidate.Pos.X - shover.Pos.X, candidate.Pos.Z - shover.Pos.Z);
                if (offset.IsZeroApprox())
                {
                    continue;
                }

                double gap = offset.Length();
                if (gap < bestGap)
                {
                    bestGap = gap;
                    bestFacing = offset.Angle();
                }
            }

            return bestFacing;
        }

        /// <summary>
        /// Whether a shove a seat threw now, in a snapshot, would land on anyone: bent and
        /// resolved as the sim does both, against the bodies the snapshot holds. The one answer
        /// the first-person crosshair asks (D13).
        /// </summary>
        public static bool WouldHit(Dictionary<string, object> snapshot, int seat, BrawlRules rules, Surfaces surfaces)
        {
            List<Candidate> candidates = new List<Candidate>();
            Candidate? shover = null;
            double facing = 0.0;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["seats"])
            {
                if ((bool)entry["out"])
                {
                    continue;
                }

                Vec3 pos = (Vec3)entry["pos"];
                Candidate candidate = new Candidate((int)entry["seat"], pos, rules.BodyRadius, rules.HeightAt(surfaces, pos));
                candidates.Add(candidate);
                if ((int)entry["seat"] == seat)
                {
                    shover = candidate;
                    facing = (double)entry["facing"];
                }
            }

            if (shover == null)
            {
                return false;
            }

            double bent = Autoaim(
                shover, facing, candidates, rules.ShoveReach, rules.AutoaimConeDeg, surfaces, rules.StepHeight);
            List<Attempt> attempts = new List<Attempt> { new Attempt(seat, shover.Pos, shover.Radius, Vec2.FromAngle(bent)) };
            List<Hit> hits = Resolve(
                attempts, candidates, rules.ShoveReach, rules.ShoveConeDeg, surfaces, rules.StepHeight);
            return hits.Count != 0;
        }
    }
}

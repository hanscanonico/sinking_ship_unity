using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// One funnel's fall as a match plays it (§5b.1, SH31): the physics lets it go
    /// (SinkTimeline's FunnelFalling) and the schedule places it on the match's ticks — its
    /// creak from when it is warned, its fall from when its stays let it go, until it lands
    /// a fall's time later along Along, the world's down as it stood in her deck's
    /// plane. It lands across a strip: from its foot along that way as long as it stands
    /// tall, as wide as it is. What the strip lands on — a roof too light to take it, the
    /// railings it crosses — is Surfaces' to say (LandsOn, Crosses, D13); a body in it on its
    /// landing tick is knocked down, a rule (Hazards, D12). Match data like the timeline it
    /// is read from, never in a snapshot (D5). Ship-local metres (D6).
    /// </summary>
    public sealed class FunnelFall
    {
        /// <summary>
        /// How far apart, in metres, the strip is sampled along it as Surfaces is asked what
        /// lies under it: under the narrowest railing's reach.
        /// </summary>
        public const double Sample = 0.1;

        public ShipFitting Fitting;

        /// <summary>The way it falls, in her deck's plane, x then z: a unit.</summary>
        public Vec2 Along;

        /// <summary>The ticks its creak begins, its fall begins and it lands.</summary>
        public int WarnedAt;
        public int FallsAt;
        public int LandsAt;

        public FunnelFall(ShipFitting funnel, Vec2 toward, int warnedTick, int fallsTick, int landsTick)
        {
            Fitting = funnel;
            Along = toward;
            WarnedAt = warnedTick;
            FallsAt = fallsTick;
            LandsAt = landsTick;
        }

        /// <summary>
        /// How far it has fallen at a tick — fractional, as a view reads between ticks —
        /// 0 standing, 1 landed.
        /// </summary>
        public double Fallen(double tick)
        {
            if (tick <= FallsAt)
            {
                return 0.0;
            }

            if (LandsAt <= FallsAt)
            {
                return 1.0;
            }

            return SimMath.Clamp((tick - FallsAt) / (LandsAt - FallsAt), 0.0, 1.0);
        }

        /// <summary>
        /// Whether a body of a radius, its feet at a point, stands in the strip it lands
        /// across: its circle over the strip, its feet within the funnel's reach under its
        /// foot — from the deck it stands on down to as far below as it stands tall.
        /// </summary>
        public bool Covers(Vec3 feet, double radius)
        {
            Vec3 @base = Fitting.Base;
            if (feet.Y > @base.Y + Fitting.Radius || feet.Y < @base.Y - Fitting.Height)
            {
                return false;
            }

            Vec2 off = new Vec2(feet.X - @base.X, feet.Z - @base.Z);
            double reach = off.Dot(Along);
            double aside = SimMath.Abs((off.X * Along.Y) - (off.Y * Along.X));
            return reach >= -radius && reach <= Fitting.Height + radius && aside <= Fitting.Radius + radius;
        }

        /// <summary>
        /// The platforms of a layout it crushes as it lands, each once: those of the
        /// fitting's crushes that are, as the surfaces answer, the highest surface under
        /// its strip somewhere along it, from as high as its top stands.
        /// </summary>
        public List<string> LandsOn(ShipLayout layout, Surfaces surfaces)
        {
            List<string> crushed = new List<string>();
            if (Fitting.Crushes.Count == 0)
            {
                return crushed;
            }

            Vec3 @base = Fitting.Base;
            double top = @base.Y + Fitting.Height;
            int count = SimMath.CeilToInt(Fitting.Height / Sample);
            for (int at = 1; at <= count; at++)
            {
                Vec2 point = new Vec2(@base.X, @base.Z) + (Along * (Fitting.Height * at / count));
                int under = surfaces.Landing(new Vec3(point.X, top, point.Y));
                if (under == Surfaces.None || under >= layout.Platforms.Count)
                {
                    continue;
                }

                string platformName = layout.Platforms[under].Name;
                if (Fitting.Crushes.Contains(platformName) && !crushed.Contains(platformName))
                {
                    crushed.Add(platformName);
                }
            }

            return crushed;
        }

        /// <summary>
        /// The railings it breaks as it lands, in ascending order: each whose span, standing
        /// so high on its deck within the funnel's reach under its foot, the strip crosses
        /// coming from its foot, as the surfaces meet a falling body's circle.
        /// </summary>
        public List<int> Crosses(Surfaces surfaces, double railingHeight)
        {
            List<int> broken = new List<int>();
            Vec3 @base = Fitting.Base;
            Vec3 low = new Vec3(@base.X, @base.Y - Fitting.Height, @base.Z);
            Vec2 cameFrom = new Vec2(@base.X, @base.Z);
            int count = SimMath.CeilToInt(Fitting.Height / Sample);
            for (int at = 1; at <= count; at++)
            {
                Vec2 point = cameFrom + (Along * (Fitting.Height * at / count));
                List<Surfaces.Contact> contacts = surfaces.AirborneRailContacts(
                    new Vec3(point.X, low.Y, point.Y),
                    cameFrom,
                    Fitting.Radius,
                    Fitting.Height + Fitting.Radius,
                    railingHeight);
                foreach (Surfaces.Contact contact in contacts)
                {
                    if (contact.Railing != -1 && !broken.Contains(contact.Railing))
                    {
                        broken.Add(contact.Railing);
                    }
                }
            }

            broken.Sort();
            return broken;
        }
    }
}

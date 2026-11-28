using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What holds a body back in the deck plane (Surfaces.ObstacleContacts, D6), asked the
    /// one way by all that move one: Movement, as a body walks, slides or is knocked on; and
    /// Hazards, as a crate runs into one or leans on it — her walls hold a body a crate pushes
    /// as they hold one that walks, so a crate never puts a body into a wall, to come out of
    /// its far side.
    /// </summary>
    public static class BodyHold
    {
        /// <summary>
        /// What holds back a player of the rules with its feet at a point, as the surfaces have
        /// her: on its feet it ducks under whatever it has a floor to crawl under, and off them
        /// it is held by what its height where it is meets; in the air it steps onto nothing
        /// (Movement.AirStep), and a swimmer steps swimStep.
        /// </summary>
        public static List<Surfaces.Contact> Contacts(
            Surfaces surfaces, BrawlRules rules, PlayerState player, Vec3 feet, double swimStep)
        {
            double step = rules.StepHeight;
            double height = rules.BodyHeight;
            double crawl = rules.CrawlHeight;
            if (player.Body != PlayerState.PlayerBody.Grounded)
            {
                height = rules.HeightAt(surfaces, player.Pos);
                crawl = double.PositiveInfinity;
            }

            if (player.Body == PlayerState.PlayerBody.Airborne)
            {
                step = Movement.AirStep;
            }
            else if (player.Body == PlayerState.PlayerBody.Swimming)
            {
                step = swimStep;
            }

            return surfaces.ObstacleContacts(feet, rules.BodyRadius, height, step, Surfaces.None, crawl, -1.0, true);
        }

        /// <summary>
        /// A player, on its feet or in the air, just pushed by a crate — the two touching at
        /// reach between their middles — is put back out of whatever of the surfaces holds it
        /// there but a crate (those part from it in their own turn): a wall, a blocker, a deck
        /// edge, a shut door. What the wall gives back the crate takes: it is moved out of the
        /// body, and keeps no more speed toward the body than the body keeps going on from it
        /// once the wall has taken what goes into it — against a body a wall holds, the crate
        /// stops as against the wall, and as against a wall it is given no speed: a body the
        /// wall leaves going at the crate meets it in its own move, as any body does (Movement).
        /// A body no wall holds is left as it is.
        /// </summary>
        public static void Walled(Surfaces surfaces, BrawlRules rules, PlayerState player, PropState crate, double reach)
        {
            Vec3 moving = player.IsFrozen() ? player.HeldVel : player.Vel;
            Vec2 kept = new Vec2(moving.X, moving.Z);
            bool held = false;
            foreach (Surfaces.Contact contact in Contacts(surfaces, rules, player, player.Pos, 0.0))
            {
                if (contact.Prop != -1)
                {
                    continue;
                }

                held = true;
                player.Pos += new Vec3(contact.Normal.X, 0.0, contact.Normal.Y) * contact.Depth;
                double into = -kept.Dot(contact.Normal);
                if (into > 0.0)
                {
                    kept += contact.Normal * into;
                }
            }

            if (!held)
            {
                return;
            }

            Vec2 offset = new Vec2(player.Pos.X - crate.Pos.X, player.Pos.Z - crate.Pos.Z);
            double distance = offset.Length();
            if (distance >= reach || distance == 0.0)
            {
                return;
            }

            Vec2 normal = offset / distance;
            crate.Pos -= new Vec3(normal.X, 0.0, normal.Y) * (reach - distance);
            Vec2 planar = new Vec2(crate.Vel.X, crate.Vel.Z);
            double faster = planar.Dot(normal) - SimMath.Max(kept.Dot(normal), 0.0);
            if (faster > 0.0)
            {
                planar -= normal * faster;
                crate.Vel = new Vec3(planar.X, crate.Vel.Y, planar.Y);
            }
        }
    }
}

using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The air pockets a bot in the water knows of (§5b.3, Q22, D10): the cells it has seen
    /// holding trapped air over water — from its eye, nothing between — each with the spot
    /// where a swimmer floats in it, its head in the air; kept until it sees one gone.
    /// Seen, never foreseen: only the pose its view hands it. Nothing here rolls the bot's
    /// stream.
    /// </summary>
    public sealed class BotPockets
    {
        private readonly Surfaces _surfaces;
        private readonly BrawlRules _rules;
        private readonly double _eye;

        /// <summary>
        /// The pockets it knows, in the order it first saw them: their cells, and where in
        /// each a swimmer's feet float.
        /// </summary>
        private readonly List<int> _cells = new List<int>();
        private readonly List<Vec3> _spots = new List<Vec3>();

        public BotPockets(Surfaces surfaces, BrawlRules rules, double eyeHeight)
        {
            _surfaces = surfaces;
            _rules = rules;
            _eye = eyeHeight;
        }

        /// <summary>
        /// Looks round from a swimmer's feet under a pose: each pocket in
        /// sight it now knows, where it floats in it as near it as the cell allows; each it
        /// knew that it sees gone, it forgets.
        /// </summary>
        public void Look(Vec3 feet, ShipPose pose)
        {
            Vec3 eye = feet + (Vec3.Up * _eye);
            for (int cell = 0; cell < pose.Pockets.Length; cell++)
            {
                int known = _cells.IndexOf(cell);
                Vec3 spot = Spot(cell, feet, pose);
                if (spot == Vec3.Inf)
                {
                    if (known != -1 && _surfaces.LineOfSight(eye, Head(_spots[known]), pose))
                    {
                        _cells.RemoveAt(known);
                        _spots.RemoveAt(known);
                    }

                    continue;
                }

                if (!_surfaces.LineOfSight(eye, Head(spot), pose))
                {
                    continue;
                }

                if (known == -1)
                {
                    _cells.Add(cell);
                    _spots.Add(spot);
                }
                else
                {
                    _spots[known] = spot;
                }
            }
        }

        /// <summary>
        /// The nearest spot of a pocket it knows that a swim of a reach from a point
        /// reaches — none it floats in already — or INF.
        /// </summary>
        public Vec3 Nearest(Vec3 feet, double reach, ShipPose pose)
        {
            int here = pose.CellAt(Head(feet));
            Vec3 best = Vec3.Inf;
            double bestDistance = reach;
            for (int index = 0; index < _cells.Count; index++)
            {
                double distance = feet.DistanceTo(_spots[index]);
                if (_cells[index] != here && distance <= bestDistance)
                {
                    best = _spots[index];
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Where in a cell a swimmer coming from a point floats with its head in its
        /// trapped air under a pose: at the water's surface, over the point of its box
        /// nearest, a body's radius in from its sides; INF where it holds no pocket over water.
        /// </summary>
        private Vec3 Spot(int cell, Vec3 feet, ShipPose pose)
        {
            if (pose.Pockets[cell] <= 0.0)
            {
                return Vec3.Inf;
            }

            Aabb box = pose.Cells!.BoxOf(cell);
            double radius = _rules.BodyRadius;
            if (box.Size.X <= radius * 2.0 || box.Size.Z <= radius * 2.0)
            {
                return Vec3.Inf;
            }

            Vec3 at = new Vec3(
                SimMath.Clamp(feet.X, box.Position.X + radius, box.End.X - radius),
                box.Position.Y,
                SimMath.Clamp(feet.Z, box.Position.Z + radius, box.End.Z - radius));
            double floorHeight = pose.WorldHeight(at);
            if (pose.Levels[cell] <= floorHeight + CellMap.Dry)
            {
                return Vec3.Inf;
            }

            // Afloat as a crawler would be first: under a crawl space's roof, that is where it
            // floats; anywhere else it stands taller and floats deeper.
            double water = pose.WaterHeight(at);
            at = at.WithY(water - _rules.SwimDepthOf(_rules.CrawlHeight));
            at = at.WithY(water - _rules.SwimDepthOf(_rules.HeightAt(_surfaces, at)));
            return pose.InPocket(Head(at)) ? at : Vec3.Inf;
        }

        /// <summary>
        /// The head of a swimmer whose feet are at a point, as tall as it is there — a
        /// crawler's lower (BrawlRules.HeadHeight).
        /// </summary>
        private Vec3 Head(Vec3 feet)
        {
            return feet + (Vec3.Up * _rules.HeadHeight(_rules.HeightAt(_surfaces, feet)));
        }
    }
}

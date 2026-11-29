using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// Whether anything but a seat's own frames can have moved it over a span of ticks (R7):
    /// no other body and no crate comes within touching distance of where the seat is
    /// predicted to be. Touching is a shove's reach between the two edges; how far the other
    /// can have come is the fastest the rules move anything across the deck
    /// (BrawlRules.FastestSpeed: walking, vaulting, a charged knockback, a crate's) or its own
    /// speed when more, with the most the deck pulls anything downhill over the span on top:
    /// gravity across the ship plane, as the schedule tilts it (D7) — the steepest of her
    /// pieces' once she breaks — and the fastest her water can carry anything near the seat
    /// over the span on top of that (Carried): the server's water moves a body (Currents,
    /// Falls) that a prediction from its last snapshot cannot. Distances are across the ship
    /// plane, whatever the heights: a body on a deck overhead counts as near, and one on
    /// another piece of her is seen from the seat's (Pieces.SeenFrom).
    /// </summary>
    public sealed class ContactWatch
    {
        private readonly MatchConfig _config;
        private readonly BrawlRules _rules;
        private readonly SinkSchedule _schedule;
        private readonly List<double> _crateRadii = new List<double>();
        private readonly double _fastest;

        /// <summary>The deck's pull downhill by tick, for the ticks asked about in the last second.</summary>
        private readonly Dictionary<int, double> _pulls = new Dictionary<int, double>();

        /// <summary>Per piece of her, made the first time asked: its currents and its falls, null for none.</summary>
        private readonly List<Currents?> _currents = new List<Currents?>();
        private readonly List<Falls?> _falls = new List<Falls?>();

        /// <summary>A watch over a config's match, tilted as a schedule says.</summary>
        public ContactWatch(MatchConfig config, SinkSchedule schedule)
        {
            _config = config;
            _rules = config.Rules;
            _schedule = schedule;
            foreach (ShipProp prop in config.Ship.Props)
            {
                _crateRadii.Add(prop.Radius);
            }

            _fastest = _rules.FastestSpeed();
        }

        /// <summary>
        /// Whether, from a snapshot's tick on, nothing in it but the seat can come within
        /// touching distance of the path — where the seat is, one point a tick from that tick
        /// — nor, for lookahead ticks more, of the path's end.
        /// </summary>
        public bool Clear(Dictionary<string, object> snapshot, int seat, List<Vec3> path, int lookahead)
        {
            int tick = (int)snapshot["tick"];
            int ticks = path.Count - 1 + lookahead;
            double gained = Pull(tick, ticks) * ticks * Ticks.SecondsPerTick;
            double body = _rules.BodyRadius + _rules.ShoveReach;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            int piece = (int)seats[seat]["piece"];
            double widest = _rules.BodyRadius;
            foreach (double radius in _crateRadii)
            {
                widest = SimMath.Max(widest, radius);
            }

            double within = body + widest + ((_fastest + gained) * ticks * Ticks.SecondsPerTick);
            gained += Carried(tick, ticks, piece, path, within);
            ShipPose pose = _schedule.PoseAt(tick);
            Dictionary<string, object> seen = Pieces.SeenFrom(snapshot, piece, pose);
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] != seat && !(bool)entry["out"])
                {
                    if (!Apart(entry, body + _rules.BodyRadius, path, lookahead, gained))
                    {
                        return false;
                    }
                }
            }

            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["props"])
            {
                if ((int)entry["state"] != (int)PropState.PropBody.Lost)
                {
                    int prop = (int)entry["prop"];
                    double radius = prop >= 0 && prop < _crateRadii.Count ? _crateRadii[prop] : widest;
                    if (!Apart(entry, body + radius, path, lookahead, gained))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// The most the deck of any piece of her pulls anything downhill, across its ship plane,
        /// over the ticks from the first on.
        /// </summary>
        private double Pull(int first, int ticks)
        {
            List<int> stale = new List<int>();
            foreach (int tick in _pulls.Keys)
            {
                if (tick < first - Ticks.Rate)
                {
                    stale.Add(tick);
                }
            }

            foreach (int tick in stale)
            {
                _pulls.Remove(tick);
            }

            double most = 0.0;
            for (int tick = first; tick < first + ticks + 1; tick++)
            {
                if (!_pulls.TryGetValue(tick, out double pull))
                {
                    ShipPose pose = _schedule.PoseAt(tick);
                    pull = 0.0;
                    for (int piece = 0; piece < _schedule.PieceCount(); piece++)
                    {
                        Vec3 down = pose.OfPiece(piece).ShipGravity(_rules.Gravity);
                        pull = SimMath.Max(pull, new Vec2(down.X, down.Z).Length());
                    }

                    _pulls[tick] = pull;
                }

                most = SimMath.Max(most, pull);
            }

            return most;
        }

        /// <summary>
        /// The fastest the water of her can carry a body anywhere it may come from to touch the
        /// path — on a piece, seen from it — over the ticks from the first on, a body reaching
        /// within of it unhelped: per tick and piece the fastest current near it
        /// (Currents.FastestIn), a pour's throw at CurrentWadeShare of its landing speed and
        /// BlastSpeed for every blast under way there, all of them added, as a swimmer feels
        /// them (Movement). A body the water carries comes from farther, so the area grows by
        /// what it carries until that finds no faster water.
        /// </summary>
        private double Carried(int first, int ticks, int piece, List<Vec3> path, double within)
        {
            double span = ticks * Ticks.SecondsPerTick;
            int lasts = SimMath.Max(Ticks.FromSeconds(_rules.BlastTime), 1);
            List<ShipPose> poses = new List<ShipPose>();
            List<Rect2> areas = new List<Rect2>();
            List<int> on = new List<int>();
            List<int> ticked = new List<int>();
            for (int tick = first; tick < first + ticks + 1; tick++)
            {
                ShipPose pose = _schedule.PoseAt(tick);
                Transform3D seatTo = pose.OfPiece(piece).Transform;
                int pieces = pose.Pieces.Count > 0 ? _schedule.PieceCount() : 1;
                for (int other = 0; other < pieces; other++)
                {
                    if (_currents.Count <= other)
                    {
                        Make(other);
                    }

                    if (_currents[other] == null)
                    {
                        continue;
                    }

                    ShipPose mine = pose.OfPiece(other);
                    Transform3D into = mine.Transform.AffineInverse() * seatTo;
                    Rect2 area = new Rect2();
                    for (int index = 0; index < path.Count; index++)
                    {
                        Vec3 point = into * path[index];
                        Rect2 at = new Rect2(point.X, point.Z, 0.0, 0.0);
                        area = index == 0 ? at : area.Merge(at);
                    }

                    poses.Add(mine);
                    areas.Add(area);
                    on.Add(other);
                    ticked.Add(tick);
                }
            }

            double carried = 0.0;
            bool grew = true;
            while (grew)
            {
                double most = 0.0;
                for (int index = 0; index < poses.Count; index++)
                {
                    Rect2 area = areas[index].Grow(within + (carried * span));
                    int other = on[index];
                    Vec2 water = _currents[other]!.FastestIn(poses[index], area);
                    double speed = water.X + (water.Y * _rules.CurrentWadeShare);
                    Falls? falls = _falls[other];
                    if (falls != null)
                    {
                        for (int blast = 0; blast < falls.Blasts(); blast++)
                        {
                            int since = ticked[index] - falls.BlastAt(blast).X;
                            if (since < 0 || since >= lasts)
                            {
                                continue;
                            }

                            ShipOpening? way = falls.WayOutOf(blast);
                            if (way == null)
                            {
                                continue;
                            }

                            Vec3 low = way.Centre - (way.Size * 0.5);
                            Rect2 mouth = new Rect2(low.X, low.Z, way.Size.X, way.Size.Z).Grow(_rules.BlastReach);
                            if (mouth.Intersects(area, true))
                            {
                                speed += _rules.BlastSpeed;
                            }
                        }
                    }

                    most = SimMath.Max(most, speed);
                }

                grew = most > carried;
                carried = SimMath.Max(carried, most);
            }

            return carried;
        }

        /// <summary>Makes a piece's currents and falls, and those of every piece before it.</summary>
        private void Make(int piece)
        {
            for (int other = _currents.Count; other < piece + 1; other++)
            {
                Currents? currents = Currents.OfPiece(_config, _schedule, other);
                _currents.Add(currents);
                _falls.Add(Falls.OfPiece(_config, _schedule, other, currents));
            }
        }

        /// <summary>
        /// Whether an entry — a seat's or a crate's — stays more than touch from every point of
        /// the path, however fast it may go, with gained more speed downhill at most.
        /// </summary>
        private bool Apart(Dictionary<string, object> entry, double touch, List<Vec3> path, int lookahead, double gained)
        {
            Vec3 pos = (Vec3)entry["pos"];
            Vec3 vel = (Vec3)entry["vel"];
            double speed = SimMath.Max(_fastest, new Vec2(vel.X, vel.Z).Length()) + gained;
            for (int index = 0; index < path.Count; index++)
            {
                double travel = speed * (index + lookahead) * Ticks.SecondsPerTick;
                double apart = new Vec2(pos.X - path[index].X, pos.Z - path[index].Z).Length();
                if (apart <= touch + travel)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

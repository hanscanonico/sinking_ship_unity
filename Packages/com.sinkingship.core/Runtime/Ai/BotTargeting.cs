using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Whom a bot goes at, of the seats it perceives (D10), and which way the drop nearest
    /// its target lies. A think looks round each seat within two shoves' carry once, for
    /// the water and open drops along each probe direction: target choice weighs how far
    /// over a shove would put it, and the line-up reads its target's drop from that same
    /// look. Nothing here rolls the bot's stream.
    /// </summary>
    public sealed class BotTargeting
    {
        /// <summary>
        /// How far a shove carries an unbraced body on a level deck, from the rules: how near a
        /// drop a target must stand to be worth lining up.
        /// </summary>
        public double Carry;

        /// <summary>
        /// The way from the target to the water or unrailed drop within a shove's carry of it,
        /// and how far the nearest is, as the last think found them; zero and INF for none.
        /// </summary>
        public Vec2 DropWay = Vec2.Zero;
        public double DropDistance = double.PositiveInfinity;

        private readonly int _seat;
        private readonly int _windupTicks;
        private readonly BotProfile _profile;
        private readonly BrawlRules _rules;
        private readonly BotFooting _footing;
        private readonly WalkGraph _walkGraph;
        private readonly MatchRules.MatchGoal _playsFor;

        /// <summary>
        /// The zones a survival bot fights over, as the last think found them: its refuge and
        /// its highest ground. Empty under the battle royale, where it fights anywhere.
        /// </summary>
        private readonly List<int> _fights = new List<int>();

        /// <summary>
        /// Whether a survival bot fights nobody yet: until it sees refuge_from of the ship
        /// under water, nothing is worth a fight while she still holds them all.
        /// </summary>
        private bool _holds = false;

        /// <summary>
        /// Sparring, the seat it has held its shove at, the snapshot tick it began to and the last
        /// it did: -1 for none (Spares). And by seat, the snapshot tick until which it lets
        /// that seat be (#776).
        /// </summary>
        private int[] _sparing = { -1, 0, 0 };
        private readonly Dictionary<int, int> _letBe = new Dictionary<int, int>();

        /// <summary>
        /// This think's looks round seats, by seat: where it stood, and how far the water or an
        /// open drop is along each probe direction.
        /// </summary>
        private readonly Dictionary<int, Vec3> _lookedFrom = new Dictionary<int, Vec3>();
        private readonly Dictionary<int, double[]> _looked = new Dictionary<int, double[]>();

        /// <summary>playsFor is what the match is played for (MatchRules.MatchGoal).</summary>
        public BotTargeting(
            int seat,
            BotProfile profile,
            BrawlRules rules,
            BotFooting footing,
            WalkGraph walkGraph,
            MatchRules.MatchGoal playsFor = MatchRules.MatchGoal.LastStanding)
        {
            _seat = seat;
            _windupTicks = Ticks.FromSeconds(rules.ShoveWindup);
            _playsFor = playsFor;
            _profile = profile;
            _rules = rules;
            _footing = footing;
            _walkGraph = walkGraph;
            double knock = rules.Knockback;
            double slowed = rules.StaggerFriction * rules.Stagger;
            if (slowed >= knock)
            {
                Carry = knock * knock / (2.0 * rules.StaggerFriction);
            }
            else
            {
                Carry = ((knock + knock - slowed) * 0.5 * rules.Stagger)
                    + (SimMath.Pow(knock - slowed, 2.0) / (2.0 * rules.GroundFriction));
            }
        }

        /// <summary>
        /// The seat to go at, kept the one it goes at now: of those it perceives on
        /// their feet, in a zone it can reach — but a room whose floor stands within
        /// climb_margin_m of the sea — scored by how near — against the nearest — and
        /// by king_of_hill_bias how high they stand, against the lowest and the highest; that
        /// bias tapered by crowd_taper while crowd_seats or more stand in perch, the highest
        /// zone it can reach. By exposure_weight, one within two shoves' carry scores by how far
        /// over a shove would put it; by crowd_aversion, one nearer another seat than the bot
        /// scores less. kept stays unless another beats it by the hysteresis; ties go
        /// to the lower seat. -1 for none. Under survival, once it sees the share under
        /// of her deck area reach refuge_from, it fights over refuge and
        /// perch: while anyone stands in them, only those are weighed — before that,
        /// nobody is fought (OffPerch). A seat it lets be (Spares) is none of them.
        /// </summary>
        public int Choose(
            Dictionary<string, object> seen,
            Dictionary<string, object> me,
            WalkSearch found,
            ShipPose pose,
            int perch,
            int kept,
            int refuge = WalkGraph.None,
            double under = 0.0)
        {
            _fights.Clear();
            _holds = _playsFor == MatchRules.MatchGoal.Survival && under < _profile.RefugeFrom;
            if (_playsFor == MatchRules.MatchGoal.Survival && !_holds)
            {
                _fights.Add(refuge);
                _fights.Add(perch);
            }

            _lookedFrom.Clear();
            _looked.Clear();
            Vec3 myPos = (Vec3)me["pos"];
            int tick = (int)seen["tick"];
            List<Dictionary<string, object>> candidates = new List<Dictionary<string, object>>();
            double nearest = double.PositiveInfinity;
            double lowest = double.PositiveInfinity;
            double highest = double.NegativeInfinity;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                int seat = (int)entry["seat"];
                if (seat == _seat || (bool)entry["out"] || (int)entry["state"] == (int)PlayerState.PlayerBody.Swimming)
                {
                    continue;
                }

                if (_letBe.TryGetValue(seat, out int until) && until > tick)
                {
                    continue;
                }

                int zone = ZoneOf(entry);
                if (zone != WalkGraph.None && !found.Reaches(zone))
                {
                    continue;
                }

                // Not down into a room the sea is about to take: the bot would climb out of it.
                if (_walkGraph.RoomOf(zone) != WalkGraph.None
                    && _walkGraph.FloorHeight(zone, (Vec3)entry["pos"], pose) < _profile.ClimbMarginM)
                {
                    continue;
                }

                candidates.Add(entry);
            }

            if (_fights.Count != 0)
            {
                List<Dictionary<string, object>> standing = new List<Dictionary<string, object>>();
                foreach (Dictionary<string, object> entry in candidates)
                {
                    if (!OffPerch(entry))
                    {
                        standing.Add(entry);
                    }
                }

                if (standing.Count != 0)
                {
                    candidates = standing;
                }
            }

            foreach (Dictionary<string, object> entry in candidates)
            {
                Vec3 pos = (Vec3)entry["pos"];
                double height = pose.WorldHeight(pos);
                nearest = SimMath.Min(nearest, myPos.DistanceTo(pos));
                lowest = SimMath.Min(lowest, height);
                highest = SimMath.Max(highest, height);
            }

            double bias = _profile.KingOfHillBias;
            int onPerch = 0;
            foreach (Dictionary<string, object> entry in candidates)
            {
                onPerch += perch != WalkGraph.None && ZoneOf(entry) == perch ? 1 : 0;
            }

            if (onPerch >= _profile.CrowdSeats)
            {
                bias *= 1.0 - _profile.CrowdTaper;
            }

            double[] span = { nearest, lowest, highest, bias };
            double[] scores = Scores(seen, myPos, candidates, span, pose, kept);
            int best = -1;
            double bestScore = double.NegativeInfinity;
            double keptScore = double.NegativeInfinity;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (scores[index] > bestScore)
                {
                    best = (int)candidates[index]["seat"];
                    bestScore = scores[index];
                }

                if ((int)candidates[index]["seat"] == kept)
                {
                    keptScore = scores[index];
                }
            }

            if (best != -1 && keptScore + _profile.Hysteresis >= bestScore)
            {
                return kept;
            }

            return best;
        }

        /// <summary>
        /// Sparring with a spar margin, whether a shove from a point would
        /// land on a seat in a snapshot — one lands says it lands on — with the water, an
        /// open drop or a railing it could go over within that margin the way the shove sends it,
        /// straight away from the bot: from where it was seen, or from where its seen velocity
        /// carries it by the time the shove lands. Held for victim's sake — not a
        /// bystander's — for spar_patience_s running, no break of more than two thinks, it lets that
        /// seat be for spar_release_s (#776): Choose() passes it over.
        /// </summary>
        public bool Spares(
            Dictionary<string, object> seen,
            Vec3 myPos,
            Dictionary<string, object> victim,
            Func<Dictionary<string, object>, bool> lands,
            double spar,
            ShipPose pose)
        {
            double lag = (_profile.ReactionTicks + _windupTicks) * Ticks.SecondsPerTick;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] == _seat || !lands(entry))
                {
                    continue;
                }

                Vec3 seenAt = (Vec3)entry["pos"];
                Vec3 vel = (Vec3)entry["vel"];
                Vec3[] places = { seenAt, seenAt + (new Vec3(vel.X, 0.0, vel.Z) * lag) };
                foreach (Vec3 at in places)
                {
                    Vec2 way = new Vec2(at.X - myPos.X, at.Z - myPos.Z).Normalized();
                    if (_footing.EdgeToward(at, (int)entry["surface"], way, spar, pose, true) < double.PositiveInfinity)
                    {
                        if ((int)entry["seat"] == (int)victim["seat"])
                        {
                            HeldFire((int)victim["seat"], (int)seen["tick"]);
                        }

                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Sparring no more, it lets no seat be: whoever it let be is fought again.</summary>
        public void LetNoneBe()
        {
            _letBe.Clear();
            _sparing[0] = -1;
        }

        private void HeldFire(int atSeat, int tick)
        {
            if (_sparing[0] != atSeat || tick - _sparing[2] > _profile.ThinkPeriod * 2)
            {
                _sparing = new[] { atSeat, tick, tick };
                return;
            }

            _sparing[2] = tick;
            if (tick - _sparing[1] >= Ticks.FromSeconds(_profile.SparPatienceS))
            {
                _letBe[atSeat] = tick + Ticks.FromSeconds(_profile.SparReleaseS);
                _sparing[0] = -1;
            }
        }

        /// <summary>
        /// Each of the candidates' scores as Choose() has them — span holds the
        /// nearest distance, the lowest and highest height and the king-of-hill bias — but
        /// -INF for one that could not beat the best fully exposed: every score but for
        /// exposure comes first, and the most exposure could add to it, so such a seat is
        /// never looked round. kept's is always whole.
        /// </summary>
        private double[] Scores(
            Dictionary<string, object> seen,
            Vec3 myPos,
            List<Dictionary<string, object>> candidates,
            double[] span,
            ShipPose pose,
            int kept)
        {
            double nearest = span[0];
            double lowest = span[1];
            double highest = span[2];
            double bias = span[3];
            List<double> bases = new List<double>();
            double[] scores = new double[candidates.Count];
            List<bool> fought = new List<bool>();
            List<int> looks = new List<int>();
            foreach (Dictionary<string, object> entry in candidates)
            {
                Vec3 pos = (Vec3)entry["pos"];
                double distance = myPos.DistanceTo(pos);
                double near = nearest / SimMath.Max(distance, _rules.BodyRadius);
                double high = 1.0;
                if (highest - lowest > _rules.StepHeight)
                {
                    high = (pose.WorldHeight(pos) - lowest) / (highest - lowest);
                }

                double baseScore = ((1.0 - bias) * near) + (bias * high);
                double bound = baseScore;
                if (_profile.ExposureWeight > 0.0 && distance < Carry * 2.0)
                {
                    bound += _profile.ExposureWeight;
                    looks.Add(bases.Count);
                }

                bool crowded = _profile.CrowdAversion > 0.0 && Fought(seen, entry, distance);
                fought.Add(crowded);
                if (crowded)
                {
                    bound -= _profile.CrowdAversion;
                }

                scores[bases.Count] = bound;
                bases.Add(baseScore);
            }

            double bestScore = double.NegativeInfinity;
            for (int index = 0; index < scores.Length; index++)
            {
                if (!looks.Contains(index))
                {
                    bestScore = SimMath.Max(bestScore, scores[index]);
                }
            }

            // Highest bound first; equal bounds in their own order — whichever of two goes
            // first, both are looked round or neither is.
            double[] bounds = (double[])scores.Clone();
            looks.Sort((a, b) => bounds[a] != bounds[b] ? bounds[b].CompareTo(bounds[a]) : a.CompareTo(b));
            foreach (int index in looks)
            {
                Dictionary<string, object> entry = candidates[index];
                if (bounds[index] < bestScore && (int)entry["seat"] != kept)
                {
                    scores[index] = double.NegativeInfinity;
                    continue;
                }

                double score = bases[index] + (_profile.ExposureWeight * Exposure(entry, pose));
                if (fought[index])
                {
                    score -= _profile.CrowdAversion;
                }

                scores[index] = score;
                bestScore = SimMath.Max(bestScore, score);
            }

            return scores;
        }

        /// <summary>
        /// The way from a mark to the water or unrailed drop within a shove's carry of
        /// it — every probe that meets one, the nearer the more — and how far the nearest is,
        /// into DropWay and DropDistance; zero and INF for none.
        /// </summary>
        public void FindDrop(Dictionary<string, object>? mark, ShipPose pose)
        {
            DropWay = Vec2.Zero;
            DropDistance = double.PositiveInfinity;
            if (mark == null)
            {
                return;
            }

            double[] edges = LookRound(mark, pose);
            Vec2 way = Vec2.Zero;
            for (int index = 0; index < BotFooting.Probes; index++)
            {
                if (edges[index] < double.PositiveInfinity)
                {
                    way += BotFooting.Probe(index) * (1.0 - (edges[index] / Carry));
                    DropDistance = SimMath.Min(DropDistance, edges[index]);
                }
            }

            DropWay = way.Normalized();
        }

        /// <summary>
        /// How far over a shove would put the seat an entry describes: 1 with the water or
        /// an open drop right behind it, down to 0 at the carry or past a railing; braced, the
        /// profile's braced_exposure of that.
        /// </summary>
        private double Exposure(Dictionary<string, object> entry, ShipPose pose)
        {
            double behind = double.PositiveInfinity;
            foreach (double distance in LookRound(entry, pose))
            {
                behind = SimMath.Min(behind, distance);
            }

            if (double.IsPositiveInfinity(behind))
            {
                return 0.0;
            }

            return (1.0 - (behind / Carry)) * ((bool)entry["bracing"] ? _profile.BracedExposure : 1.0);
        }

        /// <summary>
        /// How far the water or an open drop is along each probe direction from the seat
        /// an entry describes, within the carry and not past a railing — looked once a
        /// think for each place.
        /// </summary>
        private double[] LookRound(Dictionary<string, object> entry, ShipPose pose)
        {
            int seat = (int)entry["seat"];
            Vec3 pos = (Vec3)entry["pos"];
            if (_looked.TryGetValue(seat, out double[]? known) && _lookedFrom[seat] == pos)
            {
                return known;
            }

            double[] edges = new double[BotFooting.Probes];
            for (int index = 0; index < BotFooting.Probes; index++)
            {
                edges[index] = _footing.EdgeToward(
                    pos, (int)entry["surface"], BotFooting.Probe(index), Carry, pose, false);
            }

            _lookedFrom[seat] = pos;
            _looked[seat] = edges;
            return edges;
        }

        /// <summary>
        /// Whether another seat stands nearer the seat an entry describes than the bot,
        /// a distance off it, does: someone better placed is at it already.
        /// </summary>
        private bool Fought(Dictionary<string, object> seen, Dictionary<string, object> entry, double distance)
        {
            Vec3 pos = (Vec3)entry["pos"];
            foreach (Dictionary<string, object> other in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)other["seat"] != _seat
                    && (int)other["seat"] != (int)entry["seat"]
                    && !(bool)other["out"]
                    && (int)other["state"] != (int)PlayerState.PlayerBody.Swimming
                    && ((Vec3)other["pos"]).DistanceTo(pos) < distance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a survival bot would be going at an entry — a seat of the snapshot, or
        /// none — off the zones it fights over, or before it fights at all (Choose); never
        /// under the battle royale.
        /// </summary>
        public bool OffPerch(Dictionary<string, object>? entry)
        {
            if (_holds)
            {
                return true;
            }

            return _fights.Count != 0 && (entry == null || !_fights.Contains(ZoneOf(entry)));
        }

        private int ZoneOf(Dictionary<string, object> entry)
        {
            return _walkGraph.ZoneAt((Vec3)entry["pos"], (int)entry["surface"]);
        }

        /// <summary>
        /// The nearest seat seen in the sea within guard_range_m of a point, or -1:
        /// one there may climb out at the bot's feet.
        /// </summary>
        public int SwimmerNear(Dictionary<string, object> seen, Vec3 myPos)
        {
            int nearest = -1;
            double best = _profile.GuardRangeM;
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] == _seat
                    || (int)entry["state"] != (int)PlayerState.PlayerBody.Swimming
                    || entry.ContainsKey(BotView.Remembered))
                {
                    continue;
                }

                double distance = myPos.DistanceTo((Vec3)entry["pos"]);
                if (distance < best)
                {
                    best = distance;
                    nearest = (int)entry["seat"];
                }
            }

            return nearest;
        }

        /// <summary>
        /// The nearest seat whose shove would land on the bot as things stand and that
        /// could be winding one up: seen in a windup or a charge, or idle and able to
        /// start one. The view is reaction_ticks old, so this is a read, never a reaction
        /// to a quick windup — that has landed before the bot could see it. None when
        /// there is none.
        /// </summary>
        public Dictionary<string, object>? Threat(Dictionary<string, object> seen, Dictionary<string, object> me)
        {
            Dictionary<string, object>? nearest = null;
            double best = double.PositiveInfinity;
            Vec3 myPos = (Vec3)me["pos"];
            ShoveResolver.Candidate mine = new ShoveResolver.Candidate(
                _seat, myPos, _rules.BodyRadius, _rules.HeightAt(_walkGraph.Surfaces(), myPos));
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)seen["seats"])
            {
                if ((int)entry["seat"] == _seat
                    || (int)entry["state"] != (int)PlayerState.PlayerBody.Grounded
                    || entry.ContainsKey(BotView.Remembered))
                {
                    continue;
                }

                int action = (int)entry["action"];
                if (action == (int)PlayerState.PlayerAction.Active || action == (int)PlayerState.PlayerAction.Recovery)
                {
                    continue;
                }

                if ((int)entry["stagger"] > 0)
                {
                    continue;
                }

                Vec3 pos = (Vec3)entry["pos"];
                if (!ShoveResolver.Lands(
                    pos,
                    _rules.BodyRadius,
                    Vec2.FromAngle((double)entry["facing"]),
                    mine,
                    _rules.ShoveReach,
                    _rules.ShoveConeDeg,
                    _walkGraph.Surfaces(),
                    _rules.StepHeight))
                {
                    continue;
                }

                double distance = myPos.DistanceSquaredTo(pos);
                if (distance < best)
                {
                    best = distance;
                    nearest = entry;
                }
            }

            return nearest;
        }
    }
}

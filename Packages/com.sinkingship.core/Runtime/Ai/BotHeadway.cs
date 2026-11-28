using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Whether a bot walking gets anywhere (D10), as its thinks see it. It makes headway each
    /// time it stands a body's radius from every one of the last Been places it made headway
    /// at; standing, it is where it would walk from. Jiggling against a wall is no headway —
    /// nor is walking to and fro between two places a body's radius apart, as a bot does that
    /// turns off the wall at the end of a pocket of the floor and back into it: on the
    /// Titanic's boat deck one did so for six minutes between her officers' house and the
    /// winch beside it, each of the two places headway from the other. Stalled so for long
    /// enough, its brain goes round (BotBrain): by the floor (BotFloorWay.RoundAbout) and,
    /// still stalled after that, through the rooms beside its deck, turn about — the floor
    /// first, as rooms that lead round a wall lead back to it as well.
    /// </summary>
    public sealed class BotHeadway
    {
        /// <summary>The places of its last headway it must be clear of to make more.</summary>
        public const int Been = 2;

        private readonly double _radius;
        private readonly List<Vec3> _beenAt = new List<Vec3>();
        private int _since = 0;

        /// <summary>How many times it has gone round since it last made headway.</summary>
        private int _rounds = 0;

        public BotHeadway(BrawlRules rules)
        {
            _radius = rules.BodyRadius;
        }

        /// <summary>
        /// One think: the bot stands at a point as its view of a tick shows it,
        /// walking when it has meant to walk since its view could show it.
        /// </summary>
        public void Saw(Vec3 at, bool walking, int tick)
        {
            if (!walking)
            {
                _beenAt.Clear();
            }
            else if (!ComesOn(at))
            {
                return;
            }

            if (_beenAt.Count == Been)
            {
                _beenAt.RemoveAt(0);
            }

            _beenAt.Add(at);
            _since = tick;
            _rounds = 0;
        }

        /// <summary>How many ticks, at a tick, it has walked without headway.</summary>
        public int StalledFor(int tick)
        {
            return tick - _since;
        }

        /// <summary>
        /// It goes round from a tick, with time for that to get it somewhere: whether
        /// through the rooms beside its deck this time, having gone by the floor the last.
        /// </summary>
        public bool GoesRound(int tick)
        {
            _since = tick;
            _rounds += 1;
            return _rounds % 2 == 0;
        }

        private bool ComesOn(Vec3 at)
        {
            foreach (Vec3 place in _beenAt)
            {
                if (new Vec2(at.X - place.X, at.Z - place.Z).Length() < _radius)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

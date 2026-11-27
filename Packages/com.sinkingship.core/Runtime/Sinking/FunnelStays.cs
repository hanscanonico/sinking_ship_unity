using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Her funnels' stays (§5b.1, "Things that give way"; step 10 of the physics): a funnel
    /// stands while she lists and trims within what its stays hold and the sea is under its
    /// foot, and falls once she passes either limit or the sea reaches its foot as she goes
    /// down, for good, toward her low side: along the world's down, as it stands in her
    /// deck's plane then (Toward). It creaks once she stands creak_share of the way to a
    /// limit (Strained), est. Her list and trim are read off her rotation as sines, a limit
    /// in degrees through the series sine (R21).
    /// Only +, −, ×, ÷ and square roots on 64-bit floats run here (D4).
    /// </summary>
    public sealed class FunnelStays
    {
        private readonly List<ShipFitting> _funnels = new List<ShipFitting>();

        /// <summary>Per funnel: the sines of its list and trim limits, and of creak_share of each.</summary>
        private readonly List<double> _list = new List<double>();
        private readonly List<double> _trim = new List<double>();
        private readonly List<double> _creakList = new List<double>();
        private readonly List<double> _creakTrim = new List<double>();

        /// <summary>The funnels of a structure, creaking as the sea's constants say.</summary>
        public FunnelStays(ShipStructure structure, SeaPhysics sea)
        {
            foreach (ShipFitting fitting in structure.Fittings)
            {
                if (fitting.Kind != ShipFitting.FittingKind.Funnel || !sea.Failures)
                {
                    continue;
                }

                _funnels.Add(fitting);
                _list.Add(Attitude.SineOfDegrees(fitting.ListLimitDeg));
                _trim.Add(Attitude.SineOfDegrees(fitting.TrimLimitDeg));
                _creakList.Add(Attitude.SineOfDegrees(fitting.ListLimitDeg * sea.CreakShare));
                _creakTrim.Add(Attitude.SineOfDegrees(fitting.TrimLimitDeg * sea.CreakShare));
            }
        }

        /// <summary>Her funnels, in her fittings' order.</summary>
        public List<ShipFitting> Fittings()
        {
            return _funnels;
        }

        /// <summary>Every funnel of a state standing, at the hit.</summary>
        public void Start(FloodState state)
        {
            state.Fallen = new byte[_funnels.Count];
        }

        /// <summary>Lets go, in the next state, every funnel it has brought to a limit.</summary>
        public void Follow(FloodState next)
        {
            for (int funnel = 0; funnel < _funnels.Count; funnel++)
            {
                if (next.Fallen[funnel] == 0 && Gap(next, funnel) <= SinkFailures.Reached)
                {
                    next.Fallen[funnel] = 1;
                }
            }
        }

        /// <summary>
        /// Per funnel, how far a state stands from letting it go — the nearest of its list,
        /// its trim, as sines, and the sea under its foot, in metres — under 0 past it.
        /// </summary>
        public double[] Gaps(FloodState state)
        {
            double[] found = new double[_funnels.Count];
            for (int funnel = 0; funnel < _funnels.Count; funnel++)
            {
                found[funnel] = Gap(state, funnel);
            }

            return found;
        }

        /// <summary>
        /// Whether a funnel, standing, creaks at a state: she lists or trims creak_share of
        /// the way to its limit.
        /// </summary>
        public bool Strained(FloodState state, int funnel)
        {
            double[] rotation = state.Rotation;
            bool listed = SimMath.Abs(rotation[7]) >= _creakList[funnel];
            return listed || SimMath.Abs(rotation[3]) >= _creakTrim[funnel] || rotation[4] <= 0.0;
        }

        /// <summary>
        /// The way a funnel falls at a state: the world's down as it stands in her deck's
        /// plane, x then z, a unit — toward her bow when she is down by the head; toward her bow
        /// too where she stands so level it has none.
        /// </summary>
        public static Vec2 Toward(FloodState state)
        {
            double x = -state.Rotation[3];
            double z = -state.Rotation[5];
            double length = SimMath.Sqrt((x * x) + (z * z));
            if (length <= 0.0)
            {
                return new Vec2(1.0, 0.0);
            }

            return new Vec2(x / length, z / length);
        }

        private double Gap(FloodState state, int funnel)
        {
            double[] rotation = state.Rotation;
            Vec3 foundation = _funnels[funnel].Base;
            double foot = (rotation[3] * foundation.X) + (rotation[4] * foundation.Y) + (rotation[5] * foundation.Z);

            // Her list and trim as sines: past her beam ends or on end, past them all.
            double tilted = SimMath.Min(
                _list[funnel] - SimMath.Abs(rotation[7]), _trim[funnel] - SimMath.Abs(rotation[3]));
            return SimMath.Min(SimMath.Min(tilted, rotation[4]), foot - state.Sea);
        }
    }
}

using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// SinkStepper with every step it takes handed to its watch (FloodWatch, #619): the step
    /// as it begins its sweep — turned to where it starts, its air begun, its wells' water
    /// given — the water as each stage leaves it, and the state it comes to. It reads, never
    /// writes: a bake of it is the bake of a SinkStepper, step for step. The pieces she breaks
    /// into are watched by the same watch (HullBreak.Split).
    /// </summary>
    public sealed class WatchedStepper : SinkStepper
    {
        public FloodWatch Watch;

        /// <summary>The held cells of the step under way, as its sweep found them.</summary>
        private readonly List<int> _heldCells = new List<int>();

        public WatchedStepper(ShipStructure structure, HitDamage damage, SeaPhysics sea)
            : base(structure, damage, sea)
        {
            Watch = new FloodWatch();
        }

        public override FloodState Advance(FloodState state)
        {
            Watch.Advancing = true;
            FloodState next = base.Advance(state);
            Watch.Advancing = false;
            return next;
        }

        public override FloodState Step(FloodState state, double seconds)
        {
            Watch.Released = new List<int>();
            FloodState next = base.Step(state, seconds);
            Watch.Stepped(this, state, next, seconds, _heldCells, _shares);
            return next;
        }

        /// <summary>The group let go, told to the watch (FloodWatch.Released).</summary>
        protected override void Release(int[] group, FloodState state, double[] heads, double sea, double seconds)
        {
            Watch.Released.AddRange(group);
            base.Release(group, state, heads, sea, seconds);
        }

        /// <summary>
        /// The sweep watched: begun where the step starts — its water before its wells took the
        /// sea's and after — and the water it leaves, before her pumps lift theirs out.
        /// </summary>
        protected override double[] Sweep(FloodState state, FloodState next, double[] heads, double sea, double seconds)
        {
            _heldCells.Clear();
            for (int cell = 0; cell < _held.Length; cell++)
            {
                if (_held[cell] == 1)
                {
                    _heldCells.Add(cell);
                }
            }

            Watch.Begun(this, _air, _shipped, _inFloor, _boxes, state);
            Watch.Mark(state.Water);
            Watch.Mark(next.Water);
            double[] left = base.Sweep(state, next, heads, sea, seconds);
            Watch.Mark(next.Water);
            return left;
        }
    }
}

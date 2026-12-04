using System.Threading.Tasks;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her fittings dressed ahead of her drawing, on workers, so many families at once
    /// (ShipFittings.OnAWorker, AheadAtOnce): begun
    /// by MatchLoop as soon as her match's config is made — before her sinking is baked and her
    /// shapes warmed on the loading frame, or before the scene loads again on a sinking baked on
    /// a worker —, and taken by MatchView for the whole of her as her drawing begins. Begun
    /// there, a Titanic's took fourteen seconds on a worker while every other worker worked out
    /// her pieces' bodies, and her making waited on it: the longest of her load (#312). Only the
    /// layout the match is played on is taken, that very object; one begun for any other is let
    /// go untaken. Main thread only.
    /// </summary>
    public static class FittingsAhead
    {
        private static ShipLayout? _layout;
        private static Task<(Fittings Dressed, LoadClock.Parts Took)>? _dressing;

        /// <summary>
        /// Begins dressing a layout with the kit's parts, their corners read off its meshes here
        /// first (ModelKit.Load), and gives the dressing under way: the one begun for that very
        /// layout already where there is one, else a new one, any begun for another let go.
        /// </summary>
        public static Task<(Fittings Dressed, LoadClock.Parts Took)> Begin(ModelKit kit, ShipLayout layout, BrawlRules rules)
        {
            if (_dressing != null && ReferenceEquals(layout, _layout))
            {
                return _dressing;
            }

            kit.Load();
            _layout = layout;
            _dressing = ShipFittings.OnAWorker(kit, layout, rules, ShipFittings.AheadAtOnce);
            return _dressing;
        }

        /// <summary>The dressing begun for a layout, that very object, and let go; null where none was begun for it.</summary>
        public static Task<(Fittings Dressed, LoadClock.Parts Took)>? Take(ShipLayout layout)
        {
            if (!ReferenceEquals(layout, _layout))
            {
                return null;
            }

            Task<(Fittings Dressed, LoadClock.Parts Took)>? dressing = _dressing;
            Drop();
            return dressing;
        }

        /// <summary>Whether a dressing begun ahead is still under way: for the bench's say of the menu's frames (MatchLoop.PlayFromMenu).</summary>
        public static bool Working => _dressing != null && !_dressing.IsCompleted;

        /// <summary>Lets go of the dressing begun ahead, untaken: her drawing took what it wanted of it (MatchView).</summary>
        public static void Drop()
        {
            _layout = null;
            _dressing = null;
        }
    }
}

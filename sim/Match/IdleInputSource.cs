using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Match
{
    /// <summary>
    /// A seat nobody plays: it stands still, pressing nothing, looking where it looked — a
    /// frame every tick with no move and no button, its look the seat's own as the last
    /// snapshot has it. What fills a seat until the bots are ported.
    /// </summary>
    public sealed class IdleInputSource : InputSource
    {
        private readonly int _seat;
        private int _look = 0;

        public IdleInputSource(int seat)
        {
            _seat = seat;
        }

        /// <summary>One idle source per seat of a match.</summary>
        public static List<InputSource> Fill(MatchConfig config)
        {
            List<InputSource> sources = new List<InputSource>();
            for (int seat = 0; seat < config.Seats; seat++)
            {
                sources.Add(new IdleInputSource(seat));
            }

            return sources;
        }

        public override InputFrame? NextFrame(int tick)
        {
            return new InputFrame(_seat, tick, new Vec2i(0, 0), 0, _look);
        }

        public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
        {
            Dictionary<string, object>? entry = MatchState.EntryOf(
                (List<Dictionary<string, object>>)snapshot["seats"], _seat);
            if (entry != null)
            {
                _look = ((List<int>)entry["last_input"])[2];
            }
        }
    }
}

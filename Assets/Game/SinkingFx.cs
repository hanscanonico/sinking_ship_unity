using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the sinking shows, step by step: each tick the loop steps (MatchLoop.Stepped) turned
    /// into cues by its planners and played on the ship as MatchView draws her. So far the
    /// iceberg's strike seen from outside her (GashPlanner, GashFx). The Godot game's
    /// SinkingFx; nothing here reaches the sim.
    /// </summary>
    public sealed class SinkingFx
    {
        private readonly GashPlanner _gash;
        private readonly GashFx _fx;
        private readonly List<FxCue> _cues = new List<FxCue>();

        public SinkingFx(SinkSchedule schedule, ShipLayout layout, Transform parent, Material spray, long seed)
        {
            _gash = new GashPlanner(schedule, layout.Structure);
            _fx = GashFx.Make(parent, spray, unchecked((int)seed));
        }

        /// <summary>The cues of the last step, as they were played: for its tests.</summary>
        public IReadOnlyList<FxCue> Cues => _cues;

        public GashFx Fx => _fx;

        /// <summary>Plans a step's cues from its events and plays them on her as drawn at a transform.</summary>
        public void Step(Dictionary<string, object> current, IReadOnlyList<SimEvent> events, Transform? ship)
        {
            _cues.Clear();
            int tick = (int)current["tick"];
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.Holed)
                {
                    _gash.Strike(tick, _cues);
                }
            }

            _gash.Bursts(tick, _cues);
            if (ship == null)
            {
                return;
            }

            foreach (FxCue cue in _cues)
            {
                _fx.Play(cue, ship);
            }
        }

        /// <summary>Lets so many seconds of the drawn match go by.</summary>
        public void Advance(float seconds)
        {
            _fx.Advance(seconds);
        }

        /// <summary>Forgets what is going: a replay sought.</summary>
        public void Clear()
        {
            _gash.Reset();
            _fx.Clear();
        }
    }
}

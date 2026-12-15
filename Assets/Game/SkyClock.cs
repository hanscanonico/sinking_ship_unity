using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The time of day the match is seen in (TimeOfDay): the afternoon leaves the scene's sun
    /// where SceneAuthoring set it and the dusk's volume out; the dusk brings its volume in —
    /// the eye's exposure let open toward the dark, a haze over the sea — reaching as far as her
    /// length asks (Dusk.HazeFor), and sets the sun low off her port bow, lowering it as the
    /// gloom comes (Dusk.GloomAt) from the loop's tick and the schedule's end and nothing else.
    /// The time is the command line's (--time=), the settings' else (GameSettings.timeOfDay),
    /// picked again in the menu or the settings as the match runs; a replay is seen at the time
    /// the settings have now. An online match is seen at the time its room's host chose
    /// (MatchLoop.OnlineTime), whatever the settings say, until it ends.
    /// </summary>
    public sealed class SkyClock : MonoBehaviour
    {
        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private Light sun = null!;

        [SerializeField]
        [Tooltip("The dusk's look over the open air's: its weight is 1 at dusk, 0 in the afternoon.")]
        private Volume dusk = null!;

        /// <summary>Whether the player has picked a time since the run began: the command line's then gives way.</summary>
        private static bool _picked;

        private Quaternion _afternoon;
        private TimeOfDay? _shown;
        private double _gloom = -1.0;
        private MatchSim? _hazed;

        /// <summary>The time this run plays in now.</summary>
        public TimeOfDay Now =>
            loop.OnlineTime
            ?? Dusk.Chosen(_picked ? "" : loop.Arguments.Time, loop.Arguments.Capture.Length != 0, GameSettings.Current.timeOfDay);

        /// <summary>The player picked a time in a menu: it holds over the command line's from now on.</summary>
        public static void Picked(TimeOfDay time)
        {
            _picked = true;
            GameSettings.Current.timeOfDay = Dusk.Code(time);
        }

        private void Awake()
        {
            _afternoon = sun.transform.rotation;
        }

        private void Update()
        {
            TimeOfDay time = Now;
            if (time == TimeOfDay.Afternoon)
            {
                if (_shown != TimeOfDay.Afternoon)
                {
                    sun.transform.rotation = _afternoon;
                    dusk.weight = 0f;
                    _gloom = -1.0;
                    _shown = time;
                }

                return;
            }

            dusk.weight = 1f;
            MatchSim? sim = loop.Sim;
            if (sim != null && sim != _hazed)
            {
                _hazed = sim;
                Haze(sim.Config.Ship);
            }

            double gloom = sim == null ? 0.0 : Dusk.GloomAt(loop.Tick(), sim.Schedule.EndTick());
            if (_shown != time || gloom != _gloom)
            {
                _shown = time;
                _gloom = gloom;
                sun.transform.rotation = Quaternion.Euler(Dusk.SunDeg(gloom), Dusk.BearingDeg, 0f);
            }
        }

        /// <summary>The dusk's haze set for her length, from the floors her data has.</summary>
        private void Haze(ShipLayout ship)
        {
            double aft = double.MaxValue;
            double fore = double.MinValue;
            foreach (ShipPlatform platform in ship.Platforms)
            {
                aft = System.Math.Min(aft, platform.Area.Position.X);
                fore = System.Math.Max(fore, platform.Area.End.X);
            }

            if (fore > aft && dusk.profile.TryGet(out Fog fog))
            {
                fog.meanFreePath.value = (float)Dusk.HazeFor(fore - aft);
            }
        }
    }
}

using System;
using System.Threading.Tasks;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her drawing worked out ahead for the next match (DrawingWork.Ahead), on threads below the
    /// frames' priority while the menu shows: begun by MatchLoop as soon as the next match's
    /// sinking is baked on its worker and her match made ahead (NextMatch), and taken by her
    /// view for the match a Play makes of it (MatchView.BeginWorkers). Begun only at the Play,
    /// a Titanic's body took near five seconds on every worker, and her making stood waiting on
    /// it through most of her load from the menu (#312). Only a match on that very layout and
    /// that very sinking takes it (MatchConfig.SameSinking): a typed seed, another ship or
    /// another sinking never gets another match's drawing. Let go when the next match changes,
    /// and by a match loaded that does not take it; what is under way of it then runs on to its
    /// end unread. Main thread only.
    /// </summary>
    public static class DrawingAhead
    {
        private static MatchConfig? _config;
        private static Task<DrawingWork>? _work;

        /// <summary>When the drawing held was begun, by the engine's clock, and whether the log has said it worked out (Tell).</summary>
        private static double _begunAt;
        private static bool _told;

        /// <summary>
        /// Begins her drawing ahead for the match a baked config makes, on a thread below the
        /// frames' priority, the kit's corners read and what it has said here first: nothing
        /// where it is under way for that very config already, or where the config bakes no
        /// sinking a match could share (MatchConfig.SameSinking); any begun for another let go.
        /// </summary>
        public static void Begin(ModelKit? kit, MatchConfig config)
        {
            if (_work != null && ReferenceEquals(config, _config))
            {
                return;
            }

            Drop();
            if (!config.SameSinking(config))
            {
                return;
            }

            kit?.Load();
            DrawingWork.Says says = DrawingWork.Says.Of(kit);
            _config = config;
            _work = DrawingWork.Below(() => DrawingWork.Ahead(kit, says, config));
            _begunAt = Time.realtimeSinceStartupAsDouble;
            _told = false;
            Debug.Log("menu: her drawing begun ahead for the next match · " + LoadClock.Memory());
        }

        /// <summary>Says once in the log that the drawing held is worked out, how long it took and the memory the process holds then: what the menu holds of the next match.</summary>
        public static void Tell()
        {
            if (_told || _work == null || !_work.IsCompleted || (_work.Status == TaskStatus.RanToCompletion && _work.Result.Working))
            {
                return;
            }

            _told = true;
            string took = (Time.realtimeSinceStartupAsDouble - _begunAt).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log("menu: her drawing worked out ahead in " + took + " s"
                + (_work.Status == TaskStatus.RanToCompletion ? ", " + _work.Result.Said() : ", failed") + " · " + LoadClock.Memory());
        }

        /// <summary>
        /// The drawing begun ahead for the match a config makes — on her very layout, of her very
        /// sinking — and let go: waited for where its pieces are still being cut; null where none
        /// was begun for it, or where it failed, which the log says.
        /// </summary>
        public static DrawingWork? Take(MatchConfig config)
        {
            if (_work == null || _config == null || !ReferenceEquals(config.Ship, _config.Ship) || !config.SameSinking(_config))
            {
                return null;
            }

            Task<DrawingWork> work = _work;
            Drop();
            try
            {
                return work.GetAwaiter().GetResult();
            }
            catch (Exception failed)
            {
                Debug.LogError("her drawing ahead: " + failed);
                return null;
            }
        }

        /// <summary>Lets go of the drawing begun ahead, untaken.</summary>
        public static void Drop()
        {
            _config = null;
            _work = null;
        }

        /// <summary>Whether a drawing begun ahead is held, for its tests.</summary>
        public static bool Held => _work != null;

        /// <summary>Whether a drawing begun ahead is still being worked out: for the bench's say of the menu's frames (MatchLoop.PlayFromMenu).</summary>
        public static bool Working => _work != null && (!_work.IsCompleted || (_work.Status == TaskStatus.RanToCompletion && _work.Result.Working));
    }
}

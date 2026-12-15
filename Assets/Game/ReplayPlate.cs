using System.Globalization;
using SinkingShip.Core;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The replay's controls (R4), on a plate along the bottom of the view: play or pause, the
    /// speed — a button stepping it faster and from the fastest back to 1× (StepPace; the Rust
    /// game's ADR 0101), as the keys step its ladder either way —, a seek bar with the match clock over it, whose eyes the view is in, and — at the
    /// end of a match that ended — who won it, with the keys for each. It asks the loop for
    /// everything (MatchLoop.TogglePause, Seek) and keeps nothing of the replay. The Godot
    /// game's ReplayHud.
    /// </summary>
    public sealed class ReplayPlate
    {
        private readonly MatchLoop _loop;
        private readonly VisualElement _plate;
        private readonly Button _play;
        private readonly Button _speed;
        private readonly SliderInt _bar;
        private readonly Label _clock;
        private readonly Label _seat;
        private readonly Label _result;
        private readonly Label _hints;
        private int _set = -1;

        public ReplayPlate(VisualElement root, MatchLoop loop)
        {
            _loop = loop;
            _plate = root.Q<VisualElement>("replay");
            _play = root.Q<Button>("replayPlay");
            _speed = root.Q<Button>("replaySpeed");
            _speed.clicked += () => StepPace(loop.Clock);
            _speed.focusable = false;
            _bar = root.Q<SliderInt>("replayBar");
            _clock = root.Q<Label>("replayClock");
            _seat = root.Q<Label>("replaySeat");
            _result = root.Q<Label>("replayResult");
            _hints = root.Q<Label>("replayHints");
            _hints.text = LocalInputSource.ReplayHints();
            _play.clicked += loop.TogglePause;
            _play.focusable = false;
            _bar.focusable = false;
            _bar.RegisterValueChangedCallback(change =>
            {
                // A drag seeks as it goes; what Show sets is no seek.
                if (_loop.Replay != null && change.newValue != _loop.Replay.Tick())
                {
                    _loop.Seek(change.newValue);
                }
            });
        }

        /// <summary>The keys' line said again, in the language now in use; the rest is said again each frame.</summary>
        public void Reword()
        {
            _hints.text = LocalInputSource.ReplayHints();
        }

        /// <summary>Shows the plate while a replay is watched, and where it stands, seen through a seat's eyes; hides it otherwise.</summary>
        public void Show(int eyes)
        {
            ReplayTimeline? replay = _loop.Replay;
            ReplayClock? clock = _loop.Clock;
            _plate.EnableInClassList("hidden", replay == null || clock == null);
            if (replay == null || clock == null)
            {
                return;
            }

            if (_set != replay.LastTick())
            {
                _set = replay.LastTick();
                _bar.lowValue = replay.FirstTick();

                // A span of nothing has no ratio to draw: a bar of one tick at the least.
                _bar.highValue = System.Math.Max(replay.LastTick(), replay.FirstTick() + 1);
            }

            _bar.SetValueWithoutNotify(replay.Tick());
            _play.text = clock.Paused || replay.AtEnd() ? Language.T("Play", "replay") : Language.T("Pause");
            _speed.text = SpeedText(clock.Speed());
            _clock.text = ClockText(replay.Tick(), replay.LastTick());
            ReplayFile watched = replay.File;
            _seat.text = SeatText(eyes, watched.Choices != null && watched.Choices.Watch);
            ReplayFile file = replay.File;
            string result = replay.AtEnd() && file.Ended
                ? ReplaysMenu.Winner(file.Winner, file.Ended, file.Choices != null && file.Choices.Watch)
                : string.Empty;
            _result.text = result;
            _result.EnableInClassList("hidden", result.Length == 0);
        }

        /// <summary>
        /// A replay's pace stepped as its plate's button does: up the ladder to the fastest, and
        /// from there back to 1× (or the nearest under it the ladder has), where a replay begins.
        /// </summary>
        public static void StepPace(ReplayClock? clock)
        {
            if (clock == null)
            {
                return;
            }

            double was = clock.Speed();
            clock.SpeedUp();
            if (clock.Speed() != was)
            {
                return;
            }

            while (clock.Speed() > 1.0)
            {
                double before = clock.Speed();
                clock.SpeedDown();
                if (clock.Speed() == before)
                {
                    return;
                }
            }
        }

        /// <summary>The speed as the plate reads it: "0.25×", "1×", "8×".</summary>
        public static string SpeedText(double speed)
        {
            return Language.Marked(speed.ToString("0.##", CultureInfo.InvariantCulture)) + "×";
        }

        /// <summary>Where the replay stands of its length, as the match clock reads both.</summary>
        public static string ClockText(int tick, int lastTick)
        {
            return MatchTranscript.Clock(tick) + " / " + MatchTranscript.Clock(lastTick);
        }

        /// <summary>Whose eyes the view is in, as a line of its own: "Through Bot 3's eyes"; "" for none. In a match nobody played, every seat is a bot's.</summary>
        public static string SeatText(int seat, bool watched)
        {
            if (seat < 0)
            {
                return string.Empty;
            }

            if (watched)
            {
                return Language.Capital(Language.F("through %s's eyes", ResultsText.SeatName(seat, true)));
            }

            return Language.Capital(HudText.WhoseView(seat));
        }
    }
}

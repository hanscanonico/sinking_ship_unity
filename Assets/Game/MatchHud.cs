using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The HUD over the match (the Godot game's Hud): seats left and the match clock along
    /// the top, the countdown with what the match is played for and the keys while play
    /// begins, and along the bottom, once the local seat is out, how it went and whose eyes
    /// the view is in. It reads the latest snapshot and nothing live (D5), says what
    /// HudText has it say, and is hidden over a capture's station — a shot is of her, not
    /// of the HUD — and once the match has ended.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private VisualElement? _root;
        private Label? _seatsLeft;
        private Label? _clock;
        private Label? _countdown;
        private Label? _goal;
        private Label? _controls;
        private Label? _spectating;
        private int _shownTick = -1;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _seatsLeft = _root.Q<Label>("seatsLeft");
            _clock = _root.Q<Label>("clock");
            _countdown = _root.Q<Label>("countdown");
            _goal = _root.Q<Label>("goal");
            _controls = _root.Q<Label>("controls");
            _spectating = _root.Q<Label>("spectating");
            _controls.text = HudText.Controls;
            _shownTick = -1;
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            MatchRunner? runner = loop.Runner;
            Dictionary<string, object> snapshot = loop.Current;
            bool shown = runner != null && snapshot.Count != 0 && view.Station == null
                && (MatchState.MatchPhase)(int)snapshot["phase"] != MatchState.MatchPhase.Ended;
            Show(_root, shown);
            if (!shown || runner == null)
            {
                return;
            }

            int tick = (int)snapshot["tick"];
            if (tick == _shownTick)
            {
                return;
            }

            _shownTick = tick;
            MatchConfig config = runner.Sim.Config;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            int local = loop.LocalSeat;
            _seatsLeft!.text = HudText.SeatsLeft(seats);
            _clock!.text = MatchTranscript.Clock(tick);

            string countdown = HudText.Countdown(tick, config.CountdownTicks);
            _countdown!.text = countdown;
            Show(_countdown, countdown.Length != 0);
            _goal!.text = HudText.Goal(config.Goal, local >= 0);
            Show(_goal, countdown.Length != 0);
            Show(_controls!, local >= 0 && HudText.Hinting(tick, config.CountdownTicks));

            string line = string.Empty;
            if (local >= 0 && local < seats.Count && (bool)seats[local]["out"])
            {
                Dictionary<string, object> mine = seats[local];
                line = HudText.Spectating(
                    (PlayerState.Cause)(int)mine["out_cause"], (int)mine["place"], seats.Count, view.EyeSeatShown);
            }

            _spectating!.text = line;
            Show(_spectating, line.Length != 0 && view.EyeSeatShown >= 0);
        }

        private static void Show(VisualElement element, bool shown)
        {
            element.EnableInClassList("hidden", !shown);
        }
    }
}

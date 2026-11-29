using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The saved replays (R6), newest first, on a plate where the menu's own stands: each its
    /// ship, seats, length and who won (ReplayListing) over when it was played and its seed,
    /// with Watch and Delete — one that can no longer be played greyed, with the reason — and
    /// Back. Watch hands the replay to the loop (MatchLoop.WatchReplay); nothing plays here.
    /// The Godot game's ReplaysMenu.
    /// </summary>
    public sealed class ReplaysMenu
    {
        private readonly VisualElement _plate;
        private readonly VisualElement _rows;
        private readonly Label _empty;
        private readonly MatchLoop _loop;
        private readonly MatchRules _rules;
        private readonly ReplayStore _store;
        private Action? _closed;

        public ReplaysMenu(VisualElement menu, MatchLoop loop, MatchRules rules, ReplayStore store)
        {
            _plate = menu.Q<VisualElement>("replays");
            _rows = menu.Q<VisualElement>("replayRows");
            _empty = menu.Q<Label>("replaysEmpty");
            _loop = loop;
            _rules = rules;
            _store = store;
            menu.Q<Button>("replaysBack").clicked += Close;
        }

        public bool Up => !_plate.ClassListContains("hidden");

        /// <summary>The list said again in the language now in use, while it is up.</summary>
        public void Reword()
        {
            if (Up)
            {
                Refresh();
            }
        }

        /// <summary>
        /// Who won, as the list and the replay's plate say it (ReplayListing.WinnerText) in the
        /// language in use: "You won", "Bot 3 won", "The sea won", or "Left unfinished".
        /// </summary>
        public static string Winner(int winner, bool ended, bool watched)
        {
            if (!ended)
            {
                return Language.T("Left unfinished");
            }

            if (winner < 0)
            {
                return Language.T("The sea won");
            }

            int bot = ReplayListing.BotNumber(winner, watched);
            return bot == 0 ? Language.T("You won") : Language.F("Bot %d won", bot);
        }

        /// <summary>Lists what the store holds and shows the plate; closed calls back once it is left.</summary>
        public void Open(Action closed)
        {
            _closed = closed;
            Refresh();
            _plate.RemoveFromClassList("hidden");
        }

        public void Close()
        {
            _plate.AddToClassList("hidden");
            Action? closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        private void Refresh()
        {
            _rows.Clear();
            List<string> paths = _store.List();
            _empty.EnableInClassList("hidden", paths.Count != 0);
            _empty.text = Language.F("No replays yet: every match played here is kept, the newest %d.", ReplayRules.LoadDefault(_rules.DataRoot).KeepNewest);
            foreach (string path in paths)
            {
                _rows.Add(Row(path));
            }
        }

        private VisualElement Row(string path)
        {
            ReplayFile? file = _store.Load(path);
            string reason = ReplayListing.Reason(file, _rules);
            VisualElement row = new VisualElement();
            row.AddToClassList("replay-row");
            VisualElement words = new VisualElement();
            words.AddToClassList("replay-words");
            row.Add(words);
            if (file == null)
            {
                words.Add(Line(System.IO.Path.GetFileNameWithoutExtension(path), "replay-head"));
                words.Add(Line(Language.T(reason), "replay-reason"));
            }
            else
            {
                string ship = Language.Titled(file.Ship);
                string seats = Language.F(ReplayListing.SeatsText(file.Seats), file.Seats);
                string winner = Winner(file.Winner, file.Ended, file.Choices != null && file.Choices.Watch);
                words.Add(Line(ship + "  ·  " + seats + "  ·  " + MatchTranscript.Clock(file.Ticks) + "  ·  " + winner, "replay-head"));
                string seed = Language.F("Seed %d", file.MatchSeed);
                words.Add(Line(When(file.RecordedAt) + "  ·  " + seed + (reason.Length != 0 ? "  ·  " + Language.T(reason) : string.Empty), "replay-sub"));
            }

            Button watch = new Button(() =>
            {
                if (file != null && reason.Length == 0)
                {
                    _loop.WatchReplay(file);
                }
            }) { text = Language.T("Watch") };
            watch.AddToClassList("button");
            watch.SetEnabled(file != null && reason.Length == 0);
            row.Add(watch);
            Button delete = new Button(() =>
            {
                _store.Delete(path);
                Refresh();
            }) { text = Language.T("Delete") };
            delete.AddToClassList("button");
            delete.AddToClassList("button-quiet");
            row.Add(delete);
            return row;
        }

        /// <summary>When a replay was recorded, in the player's own time and the months of the language in use: "29 Nov 2026, 22:41".</summary>
        public static string When(long unixSeconds)
        {
            DateTime local = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;
            return local.ToString("d MMM yyyy, HH:mm", Language.Culture());
        }

        private static Label Line(string text, string kind)
        {
            Label line = new Label(text);
            line.AddToClassList(kind);
            return line;
        }
    }
}

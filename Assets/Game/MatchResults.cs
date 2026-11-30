using SinkingShip.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The results once the match has ended (the Godot game's EndOverlay): the local seat's
    /// verdict, a row a seat from MatchStats, her fate in a line (ResultsText.Fate)
    /// and the seed, on a plate over the world dimmed under a scrim, with a rematch — the
    /// same choices on a fresh seed (MatchLoop.Rematch) —, the menu, and a way out. The buttons take no
    /// press for PressGuard seconds after the results show, so a jump mashed as the match
    /// ends does not rematch unseen. None of it over a capture.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchResults : MonoBehaviour
    {
        /// <summary>How long the buttons ignore presses once the results show, in seconds.</summary>
        public const float PressGuard = 0.7f;

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private VisualElement? _results;
        private Button? _again;
        private Button? _quit;
        private Button? _menu;
        private Button? _watchReplay;

        /// <summary>
        /// The plate the eyes' seat gets the moment it goes out, the match going on (the Godot
        /// game's OutPlate): the title the results will give it, over Watch, Rematch and Menu,
        /// on a small plate with no scrim — the world plays on behind it. Shown once a match,
        /// never for a watcher's match or a replay; the match ending under it, it gives way to
        /// the results. While it stands the pointer is its, and Escape watches on rather than
        /// pausing (MatchLoop).
        /// </summary>
        private VisualElement? _out;
        private Button? _outWatch;
        private Button? _outRematch;
        private Button? _outMenu;
        private bool _outOffered;
        private float _outAt;

        /// <summary>Whether the out plate stands: the pointer is its, and Escape is its Watch.</summary>
        public static bool OutUp { get; private set; }

        /// <summary>Whether the out plate has the keys this frame: it stands, or a press this frame closed it, which must not pause the match too.</summary>
        public static bool OutHasKeys => OutUp || _outClosedFrame == Time.frameCount;

        private static int _outClosedFrame = -1;
        private bool _shown;
        private float _shownAt;
        private UiWords? _words;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _results = root.Q<VisualElement>("results");
            _again = root.Q<Button>("again");
            _quit = root.Q<Button>("quit");
            _menu = root.Q<Button>("menu");
            _watchReplay = root.Q<Button>("watchReplay");
            _out = root.Q<VisualElement>("out");
            _outWatch = root.Q<Button>("outWatch");
            _outRematch = root.Q<Button>("outRematch");
            _outMenu = root.Q<Button>("outMenu");
            _outWatch.clicked += CloseOut;
            _outRematch.clicked += () => LeaveOut(true);
            _outMenu.clicked += () => LeaveOut(false);
            OutUp = false;
            _watchReplay.clicked += WatchReplay;
            _again.clicked += Again;
            _menu.clicked += Menu;
            _quit.clicked += Quit;
            _words = new UiWords(root);
            Language.Changed += Reword;
            _shown = false;
        }

        /// <summary>The plate said again in the language now in use, the match's words among it while it is up.</summary>
        private void Reword()
        {
            _words?.Reword();
            if (_shown && loop.Sim != null && loop.Stats != null)
            {
                Fill(loop.Sim, loop.Stats);
            }
        }

        private void OnDisable()
        {
            Language.Changed -= Reword;
            OutUp = false;
            if (_again != null && _quit != null)
            {
                _again.clicked -= Again;
                _quit.clicked -= Quit;
            }
        }

        private void Update()
        {
            if (_results == null)
            {
                return;
            }

            MatchSim? sim = loop.Sim;
            MatchStats? stats = loop.Stats;
            Offer(sim, stats);
            if (!_shown)
            {
                if (sim == null || stats == null || !stats.Ended || !loop.Over || loop.Replay != null
                    || loop.Arguments.Capture.Length != 0 || view.Station != null)
                {
                    return;
                }

                Show(sim, stats);
            }

            bool ready = Time.unscaledTime - _shownAt >= PressGuard;
            _again!.SetEnabled(ready && !loop.Baking);
            Working(_results!.Q<Label>("hint"), loop.Baking);
            _quit!.SetEnabled(ready);
            _menu!.SetEnabled(ready);
            bool replayed = loop.LastReplay != null && loop.Rules != null && loop.LastReplay.Playable(loop.Rules);
            _watchReplay!.SetEnabled(ready && replayed);
            if (!ready)
            {
                return;
            }

            if (LocalInputSource.AgainPressed())
            {
                Again();
            }
            else if (LocalInputSource.QuitPressed())
            {
                Quit();
            }
        }

        /// <summary>A plate's hint while the next match's sinking is being made: it says so, in place of the keys it names; its own words again after (UiWords keeps them).</summary>
        private static void Working(Label hint, bool baking)
        {
            string working = Language.T(MainMenu.Working);
            if (baking && hint.text != working)
            {
                hint.userData ??= hint.text;
                hint.text = working;
            }
            else if (!baking && hint.userData is string kept)
            {
                hint.text = kept;
                hint.userData = null;
            }
        }

        /// <summary>Whether a match's stats say a seat has its result while the match goes on: out, its place fixed, and the match not ended. Never for no seat (-1).</summary>
        public static bool OutDue(MatchStats? stats, int seat)
        {
            return stats != null && !stats.Ended && seat >= 0 && seat < stats.Seats.Count && stats.Seats[seat].Place > 0;
        }

        /// <summary>The out plate put up the once a match its seat goes out, taken away as the match ends; its presses heard while it stands.</summary>
        private void Offer(MatchSim? sim, MatchStats? stats)
        {
            if (_out == null)
            {
                return;
            }

            bool due = sim != null && OutDue(stats, loop.LocalSeat) && loop.Replay == null && !loop.InMenu
                && loop.Arguments.Capture.Length == 0 && view.Station == null;
            if (!due)
            {
                if (OutUp)
                {
                    CloseOut();
                }

                return;
            }

            if (!_outOffered)
            {
                _outOffered = true;
                bool survival = sim!.Config.Goal == MatchRules.MatchGoal.Survival;
                _out.Q<Label>("outTitle").text = ResultsText.Title(stats!, loop.LocalSeat, survival);
                Online();
                _out.RemoveFromClassList("hidden");
                OutUp = true;
                _outAt = Time.unscaledTime;
                UnityEngine.Cursor.lockState = CursorLockMode.None;
            }

            if (!OutUp)
            {
                return;
            }

            // A press inside the guard is taken and does nothing: the jump or the shove mashed
            // going over the side must not close it unseen.
            bool ready = Time.unscaledTime - _outAt >= PressGuard;
            _outWatch!.SetEnabled(ready);
            _outRematch!.SetEnabled(ready && !loop.Baking);
            Working(_out.Q<Label>("outHint"), loop.Baking);
            _outMenu!.SetEnabled(ready);
            if (ready && LocalInputSource.PausePressed())
            {
                CloseOut();
            }
            else if (ready && LocalInputSource.AgainPressed())
            {
                LeaveOut(true);
            }
        }

        /// <summary>The out plate closed, to watch on.</summary>
        private void CloseOut()
        {
            _out?.AddToClassList("hidden");
            if (OutUp)
            {
                _outClosedFrame = Time.frameCount;
            }

            OutUp = false;
        }

        /// <summary>The out plate closed for good: a rematch, or the menu.</summary>
        private void LeaveOut(bool rematch)
        {
            CloseOut();
            if (rematch)
            {
                loop.Rematch();
            }
            else
            {
                loop.ToMenu();
            }
        }

        /// <summary>Online, the next match is the room's: Rematch goes back to it (MatchLoop.Rematch), Menu leaves it, and there is no replay to watch.</summary>
        private void Online()
        {
            if (loop.Online == null)
            {
                return;
            }

            _again!.text = Language.T("Back to room");
            _menu!.text = Language.T("Leave room");
            _outRematch!.text = Language.T("Back to room");
            _outMenu!.text = Language.T("Leave room");
            _watchReplay!.AddToClassList("hidden");
        }

        /// <summary>Fills the plate from the match's stats and shows it.</summary>
        private void Show(MatchSim sim, MatchStats stats)
        {
            Count(stats);
            Fill(sim, stats);
            Online();
            _results!.RemoveFromClassList("hidden");
            _shown = true;
            _shownAt = Time.unscaledTime;
            _again!.Focus();
        }

        /// <summary>The plate's words from the match's stats, in the language in use.</summary>
        private void Fill(MatchSim sim, MatchStats stats)
        {
            VisualElement root = _results!;
            MatchConfig config = sim.Config;
            int local = loop.LocalSeat;
            bool watched = local < 0;
            bool survival = config.Goal == MatchRules.MatchGoal.Survival;
            root.Q<Label>("title").text = ResultsText.Title(stats, local, survival);

            VisualElement table = root.Q<VisualElement>("table");
            table.Clear();
            table.Add(Row(ResultsText.Headed(survival), "heading"));
            foreach (MatchStats.SeatStats line in stats.Standings())
            {
                table.Add(Row(ResultsText.Row(line, watched), line.Seat == local ? "local" : null));
            }

            string fate = ResultsText.Fate(Fleet.NameOf(config.Ship), sim.Schedule, stats.EndedTick);
            Label fateLabel = root.Q<Label>("fate");
            fateLabel.text = fate;
            fateLabel.EnableInClassList("hidden", fate.Length == 0);
            root.Q<Label>("seed").text = Language.F("Seed %d", config.MatchSeed);
            ShowSession(root, local, watched);
        }

        /// <summary>Counts the match into its session, once, as its results first show; by seat, which a rematch keeps and a language does not change.</summary>
        private void Count(MatchStats stats)
        {
            string[] seats = new string[stats.Seats.Count];
            for (int seat = 0; seat < seats.Length; seat++)
            {
                seats[seat] = seat.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            loop.Session?.Count(stats, seats);
        }

        /// <summary>
        /// From the session's second match on, its standings beside the table — which match it
        /// is, then every seat's rank and points, the eyes' own picked out (the Godot game's
        /// EndOverlay.show_session).
        /// </summary>
        private void ShowSession(VisualElement root, int local, bool watched)
        {
            SessionTally? session = loop.Session;
            bool standing = session != null && session.Matches >= 2;
            root.Q<VisualElement>("session").EnableInClassList("hidden", !standing);
            if (!standing)
            {
                return;
            }

            root.Q<Label>("sessionTitle").text = SessionTally.Title(session!.Matches);
            VisualElement table = root.Q<VisualElement>("sessionTable");
            table.Clear();
            table.Add(Row(SessionTally.Headed(), "heading"));
            string mine = local.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (SessionTally.Line line in session.Standings())
            {
                int seat = int.Parse(line.Name, System.Globalization.CultureInfo.InvariantCulture);
                table.Add(Row(new[] { line.Rank.ToString(System.Globalization.CultureInfo.InvariantCulture), ResultsText.SeatName(seat, watched), line.Points.ToString(System.Globalization.CultureInfo.InvariantCulture) }, line.Name == mine ? "local" : null));
            }
        }

        /// <summary>A row of the table: its cells, the second a seat's name, all in a class where one is given.</summary>
        private static VisualElement Row(string[] cells, string? kind)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("row");
            for (int at = 0; at < cells.Length; at++)
            {
                Label cell = new Label(cells[at]);
                cell.AddToClassList("cell");
                if (at == 1)
                {
                    cell.AddToClassList("cell-name");
                }

                if (kind != null)
                {
                    cell.AddToClassList(kind);
                }

                row.Add(cell);
            }

            return row;
        }

        /// <summary>Watches the match just played again, from its replay (R6).</summary>
        private void WatchReplay()
        {
            if (_shown && Time.unscaledTime - _shownAt >= PressGuard && loop.LastReplay != null)
            {
                loop.WatchReplay(loop.LastReplay);
            }
        }

        private void Again()
        {
            if (_shown && Time.unscaledTime - _shownAt >= PressGuard)
            {
                loop.Rematch();
            }
        }

        private void Menu()
        {
            if (_shown && Time.unscaledTime - _shownAt >= PressGuard)
            {
                loop.ToMenu();
            }
        }

        private void Quit()
        {
            if (!_shown || Time.unscaledTime - _shownAt < PressGuard)
            {
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}

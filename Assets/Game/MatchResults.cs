using SinkingShip.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The results once the match has ended — or been won, and its winner asked for them (the
    /// Rust game's ADR 0107) — (the Godot game's EndOverlay): the local seat's
    /// verdict, a row a seat from MatchStats, what struck her (ResultsText.Wounds) and her fate in a line (ResultsText.Fate)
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
        /// game's OutPlate): the title the results will give it, over Keep watching, Skip to
        /// result (the Rust game's ADR 0108; never online), Rematch and Menu, on a small plate
        /// with no scrim — the world plays on behind it. Shown once a match, never for a
        /// watcher's match or a replay; the match won under it, it gives way to the results.
        /// While it stands the pointer is its, and Escape watches on rather than pausing
        /// (MatchLoop). Skipping, it stays up and says how far the match has got.
        /// </summary>
        private VisualElement? _out;
        private Button? _outWatch;
        private Button? _outSkip;
        private Button? _outRematch;
        private Button? _outMenu;
        private Label? _outLine;
        private bool _outOffered;
        private float _outAt;

        /// <summary>
        /// The plate the seat played gets as it wins, the last one in (the Rust game's ADR 0107):
        /// "You won", that nothing from here changes it, Continue and Results, as the out plate
        /// is drawn. Continue (Escape) plays on, the seat given back, the line "You won · Esc —
        /// results" over the match (_wonLine) and Escape bringing the plate back; Results (R)
        /// steps the match no further (MatchLoop.Finish), and the results come, the win's.
        /// </summary>
        private VisualElement? _won;
        private Button? _wonContinue;
        private Button? _wonResults;
        private Label? _wonLine;
        private bool _winOffered;
        private float _winAt;

        /// <summary>Whether the win's plate stands: the pointer is its, and Escape is its Continue.</summary>
        public static bool WinUp { get; private set; }

        /// <summary>Whether the win's plate has the keys this frame: it stands, or a press this frame closed it, which must not pause the match too.</summary>
        public static bool WinHasKeys => WinUp || _winClosedFrame == Time.frameCount;

        private static int _winClosedFrame = -1;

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
            _outSkip = root.Q<Button>("outSkip");
            _outRematch = root.Q<Button>("outRematch");
            _outMenu = root.Q<Button>("outMenu");
            _outLine = root.Q<Label>("outLine");
            _outWatch.clicked += CloseOut;
            _outSkip.clicked += SkipOut;
            _outRematch.clicked += () => LeaveOut(true);
            _outMenu.clicked += () => LeaveOut(false);
            OutUp = false;
            _won = root.Q<VisualElement>("won");
            _wonContinue = root.Q<Button>("wonContinue");
            _wonResults = root.Q<Button>("wonResults");
            _wonLine = root.Q<Label>("wonLine");
            _wonContinue.clicked += Continue;
            _wonResults.clicked += WonResults;
            WinUp = false;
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
            WinUp = false;
            if (_again != null && _quit != null)
            {
                _again.clicked -= Again;
                _quit.clicked -= Quit;
            }
        }

        /// <summary>Whether the results show over a capture all the same: its results shot's (CaptureRun.ResultsShot).</summary>
        public bool OverCapture { get; set; }

        private void Update()
        {
            if (_results == null)
            {
                return;
            }

            MatchSim? sim = loop.Sim;
            MatchStats? stats = loop.Stats;
            Offer(sim, stats);
            OfferWin(sim, stats);
            if (!_shown)
            {
                if (sim == null || stats == null || !stats.Ended || !loop.Over || loop.Replay != null
                    || ((loop.Arguments.Capture.Length != 0 || view.Station != null) && !OverCapture))
                {
                    return;
                }

                Show(sim, stats);
            }

            bool ready = Time.unscaledTime - _shownAt >= PressGuard;
            _again!.SetEnabled(ready && !loop.Baking);
            Working(_results!.Q<Label>("hint"), loop.Baking, ResultsText.Hint(InputPrompts.Pad, InputPrompts.Family));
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

        /// <summary>A plate's hint: while the next match's sinking is being made it says so, in place of the keys it names; else the keys of the device last used.</summary>
        private static void Working(Label hint, bool baking, string keys)
        {
            string wanted = baking ? Language.T(MainMenu.Working) : keys;
            if (hint.text != wanted)
            {
                hint.text = wanted;
            }
        }

        /// <summary>Whether a match's stats say a seat has its result while the match goes on: out, its place fixed, and the match not ended. Never for no seat (-1).</summary>
        public static bool OutDue(MatchStats? stats, int seat)
        {
            return stats != null && !stats.Ended && seat >= 0 && seat < stats.Seats.Count && stats.Seats[seat].Place > 0;
        }

        /// <summary>Whether a match's stats say a seat has won it — the last one in, its result fixed — so the win's plate is its, the match playing on behind it (the Rust game's ADR 0107). Never for no seat (-1).</summary>
        public static bool WinDue(MatchStats? stats, int seat)
        {
            return stats != null && stats.Ended && seat >= 0 && stats.Winner == seat;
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
                _out.Q<Label>("outTitle").text = ResultsText.Title(stats!, loop.LocalSeat);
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
            _outSkip!.SetEnabled(ready && !loop.Skipping);
            string line = loop.Skipping ? ResultsText.Skipping(loop.Tick()) : Language.T("The match goes on");
            if (_outLine!.text != line)
            {
                _outLine.text = line;
            }

            _outRematch!.SetEnabled(ready && !loop.Baking);
            Working(_out.Q<Label>("outHint"), loop.Baking, ResultsText.OutHint(InputPrompts.Pad, InputPrompts.Family));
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

        /// <summary>The out plate's Skip to result: the match stepped to its result unseen, the plate up to say how far it has got.</summary>
        private void SkipOut()
        {
            if (OutUp && Time.unscaledTime - _outAt >= PressGuard)
            {
                loop.Skip(true);
            }
        }

        /// <summary>The out plate closed, to watch on: a skip called off, the match back at its pace.</summary>
        private void CloseOut()
        {
            if (loop.Skipping)
            {
                loop.Skip(false);
            }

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

        /// <summary>
        /// The win's plate put up the once a match its seat played wins while the match plays on
        /// (MatchLoop.PlaysOn), the line over the match while it is closed, and Escape bringing it
        /// back; both taken away once the match is over here, the results coming.
        /// </summary>
        private void OfferWin(MatchSim? sim, MatchStats? stats)
        {
            if (_won == null)
            {
                return;
            }

            bool due = sim != null && stats != null && loop.PlaysOn && !loop.InMenu
                && loop.Arguments.Capture.Length == 0 && view.Station == null;
            if (!due)
            {
                if (WinUp)
                {
                    CloseWin();
                }

                _wonLine!.AddToClassList("hidden");
                return;
            }

            if (!_winOffered)
            {
                _winOffered = true;
                OpenWin();
            }

            _wonLine!.EnableInClassList("hidden", WinUp);
            if (!WinUp)
            {
                string said = ResultsText.WonLine(InputPrompts.Pad, InputPrompts.Family);
                if (_wonLine.text != said)
                {
                    _wonLine.text = said;
                }

                if (!SettingsMenu.Up && !loop.Paused && LocalInputSource.PausePressed())
                {
                    OpenWin();
                }

                return;
            }

            // A press inside the guard is taken and does nothing, as on the out plate.
            bool ready = Time.unscaledTime - _winAt >= PressGuard;
            _wonContinue!.SetEnabled(ready);
            _wonResults!.SetEnabled(ready);
            Working(_won.Q<Label>("wonHint"), false, ResultsText.WinHint(InputPrompts.Pad, InputPrompts.Family));
            if (ready && LocalInputSource.PausePressed())
            {
                Continue();
            }
            else if (ready && LocalInputSource.AgainPressed())
            {
                WonResults();
            }
        }

        /// <summary>The win's plate up, its guard begun anew: the pointer its, the seat held.</summary>
        private void OpenWin()
        {
            _won!.RemoveFromClassList("hidden");
            _wonLine!.AddToClassList("hidden");
            WinUp = true;
            _winAt = Time.unscaledTime;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            _wonContinue!.Focus();
        }

        /// <summary>The win's plate closed.</summary>
        private void CloseWin()
        {
            _won?.AddToClassList("hidden");
            if (WinUp)
            {
                _winClosedFrame = Time.frameCount;
            }

            WinUp = false;
        }

        /// <summary>The win's plate's Continue: closed, the seat given back to play on.</summary>
        private void Continue()
        {
            if (!WinUp || Time.unscaledTime - _winAt < PressGuard)
            {
                return;
            }

            CloseWin();
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        }

        /// <summary>The win's plate's Results: the match stepped no further, its results the win's.</summary>
        private void WonResults()
        {
            if (!WinUp || Time.unscaledTime - _winAt < PressGuard)
            {
                return;
            }

            CloseWin();
            loop.Finish();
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
            _outSkip!.AddToClassList("hidden");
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
            root.Q<Label>("title").text = ResultsText.Title(stats, local);

            VisualElement table = root.Q<VisualElement>("table");
            table.Clear();
            table.Add(Row(ResultsText.Headed(), "heading"));
            foreach (MatchStats.SeatStats line in stats.Standings())
            {
                table.Add(Row(ResultsText.Row(line, watched), line.Seat == local ? "local" : null));
            }

            string wounds = ResultsText.Wounds(sim.Schedule);
            Label woundsLabel = root.Q<Label>("wounds");
            woundsLabel.text = wounds;
            woundsLabel.EnableInClassList("hidden", wounds.Length == 0);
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

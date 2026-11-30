using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SinkingShip.Game
{
    /// <summary>
    /// The only thing in the scene that steps the match (D2): it makes the match its choices
    /// name as `make match` does (sim/Match/RunMatch) — the scene's fields, each overridden by
    /// the command line's (MatchArguments) —, seats the player at seat 0 and a bot of the
    /// match's tier at every other, and runs the one loop (MatchRunner) at 30 Hz on an
    /// accumulator however fast frames come, keeping the last two snapshots for the view to
    /// draw between (D5). The Godot game's SimDriver. It decides nothing of the match.
    /// Started with no match named on the command line it opens on the menu instead
    /// (MainMenu): the match data's ship jumped to MenuSeconds into her sinking (MatchJump),
    /// held there, every seat a bot's, for the menu to stand over; Play loads the scene
    /// again on the menu's choices. An offline match stands still while paused (PauseMenu).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MatchLoop : MonoBehaviour
    {
        public const string DefaultSeed = "1701";

        /// <summary>The moment of her sinking the menu shows her at, in match seconds (the Godot game's MenuBackdrop).</summary>
        public const double MenuSeconds = 100.0;

        /// <summary>The arguments that name a match: given any of them, the game opens on that match and not on the menu.</summary>
        public static readonly string[] Naming =
        {
            "--seed", "--ship", "--seats", "--fast", "--goal", "--bonuses", "--scenario", "--watch", "--capture",
        };

        /// <summary>A long hitch is dropped rather than caught up, so a stall never fast-forwards.</summary>
        public const int MaxStepsPerFrame = 5;

        [SerializeField]
        [Tooltip("The ship's name in Data/ships; blank for the match data's.")]
        private string ship = "";

        [SerializeField]
        [Tooltip("The match seed, a whole number; blank for 1701.")]
        private string seed = "";

        [SerializeField]
        [Tooltip("How many seats; 0 for the match data's.")]
        private int seats;

        [SerializeField]
        [Tooltip("Her sinking on the fast clock.")]
        private bool fast;

        [SerializeField]
        [Tooltip("last_standing or survival; blank for the match data's.")]
        private string goal = "";

        [SerializeField]
        [Tooltip("Nobody plays: a bot takes the player's seat too.")]
        private bool watch;

        [SerializeField]
        [Tooltip("Open on the menu, unless the command line names a match.")]
        private bool menuFirst = true;

        /// <summary>
        /// The one loop; null when the match could not be made (the reasons are logged). In a
        /// replay, the timeline's: another after a seek back (Sought), on the same sim.
        /// </summary>
        public MatchRunner? Runner => Replay != null ? Replay.Runner() : _runner;

        private MatchRunner? _runner;

        /// <summary>The played match's bots deciding a beat ahead; null before one is made.</summary>
        private BotsAhead? _ahead;

        /// <summary>The replay watched, its pace and whose eyes it is seen through; null while a match is played.</summary>
        public ReplayTimeline? Replay { get; private set; }

        public ReplayClock? Clock { get; private set; }

        public ReplayEyes? Eyes { get; private set; }

        /// <summary>The replay of this load's match once recorded, or the one watched; null before.</summary>
        public ReplayFile? LastReplay { get; private set; }

        /// <summary>The replay was sought: both snapshots are its snapshot there, and the stats count afresh.</summary>
        public event Action? Sought;

        /// <summary>The replay the next load watches; null for a match.</summary>
        private static ReplayFile? _pendingReplay;

        /// <summary>Whether a load has been made this run: the command line's replay is the first's only.</summary>
        private static bool _played;

        public MatchArguments Arguments { get; private set; } = new MatchArguments();

        /// <summary>The snapshot before the newest, the newest, and how far the display is from one to the other, 0…1.</summary>
        public Dictionary<string, object> Previous { get; private set; } = new Dictionary<string, object>();

        public Dictionary<string, object> Current { get; private set; } = new Dictionary<string, object>();

        public float Alpha { get; private set; }

        /// <summary>The seat the player plays, or -1 in a match only watched.</summary>
        public int LocalSeat { get; private set; } = -1;

        public LocalInputSource? Local { get; private set; }

        /// <summary>What the match's events have counted so far: places, time dry, shoves, knock-outs (the results').</summary>
        public MatchStats? Stats { get; private set; }

        /// <summary>The choices the next load plays, the menu's or a rematch's; null for the scene's and the command line's.</summary>
        private static MatchChoices? _pending;

        /// <summary>The choices last played from the menu, which it offers again on the way back; null before any.</summary>
        private static MatchChoices? _lastPlayed;

        /// <summary>Whether the next load opens on the menu, whatever the command line named.</summary>
        private static bool _toMenu;

        /// <summary>The session's tally (SessionTally), kept across the matches of a session; and whether the match loading is a rematch of the last.</summary>
        private static SessionTally? _session;

        /// <summary>
        /// A match's sinking made ahead on a worker thread (the Godot game's SinkingBaker, R20):
        /// Play and Play again bake the match they ask for while this scene goes on drawing — a
        /// Titanic's bake is seconds —, and load the scene again only once it is made, on it. The
        /// bake is the same bake, a pure function of its config, made on rules loaded for it
        /// alone, so the worker shares nothing with the scene's own match; only where it runs
        /// is this class's, and the clock nothing reads.
        /// </summary>
        private sealed class Baked
        {
            public readonly MatchChoices Choices;
            public readonly MatchRules Rules;
            public readonly MatchConfig Config;
            public readonly MatchSim Sim;

            public Baked(MatchChoices choices, MatchRules rules, MatchConfig config, MatchSim sim)
            {
                Choices = choices;
                Rules = rules;
                Config = config;
                Sim = sim;
            }
        }

        private static Baked? _baked;
        private System.Threading.Tasks.Task<Baked?>? _baking;

        /// <summary>Whether the next match's sinking is being made: its screens say so, and press nothing again.</summary>
        public bool Baking => _baking != null;
        private static bool _rematching;

        /// <summary>The session this match is counted in; null in the menu, in a replay, or where the data has no points table.</summary>
        public SessionTally? Session { get; private set; }

        /// <summary>Whether the scene stands under the menu: no match played, her sinking held.</summary>
        public bool InMenu { get; private set; }

        /// <summary>The match data the menu offers its choices from; null when there is none.</summary>
        public MatchRules? Rules { get; private set; }

        /// <summary>The choices this load was made from, as the menu starts from them and a rematch plays them again.</summary>
        public MatchChoices Choices { get; private set; } = new MatchChoices();

        /// <summary>Each step taken: the snapshot before it, the one after it, and the events it raised (MatchAudio).</summary>
        public event Action<Dictionary<string, object>, Dictionary<string, object>, List<SimEvent>>? Stepped;

        /// <summary>While set the match stands still and the seat is held: the pause's.</summary>
        public bool Paused { get; set; }

        /// <summary>While set the match stands still between Advance calls: the capture sweep's.</summary>
        public bool Hold { get; set; }

        /// <summary>How long the last frame's ticks took to step, in milliseconds; 0 for a frame that stepped none.</summary>
        public float SteppedMs { get; private set; }

        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private double _accumulator;
        private bool _leaving;
        private int _localUp;

        /// <summary>The Data folder: the checkout's in the editor, the copy beside a built player (StreamingAssets).</summary>
        public static string DataRoot()
        {
            return Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"))
                : Path.Combine(Application.streamingAssetsPath, "Data");
        }

        /// <summary>Steps the match so many ticks at once, and shows the last of them.</summary>
        public void Advance(int ticks)
        {
            for (int tick = 0; tick < ticks && Runner != null && !Runner.IsOver(); tick++)
            {
                Step();
            }

            Previous = Current;
            Alpha = 0f;
        }

        private void Awake()
        {
            Arguments = MatchArguments.Parse(Environment.GetCommandLineArgs());
            PlayDriver.Begin(Arguments.Play);
            GameSettings.Current.Apply(false);
            Language.Start(Language.Chosen(Arguments.Language, GameSettings.Current.language, GameSettings.SystemCode()), DataRoot());
            ReplayFile? replay = _toMenu ? null : _pendingReplay;
            if (replay == null && !_toMenu && _pending == null && !_played && Arguments.Replay.Length != 0)
            {
                // The command line's replay, on the first load only: the menu and a rematch go on from there.
                replay = new ReplayStore().Load(Arguments.Replay);
                if (replay == null)
                {
                    Debug.LogError("replay: no replay at " + Arguments.Replay);
                }
            }

            _played = true;
            _pendingReplay = null;
            InMenu = _toMenu || (replay == null && _pending == null && menuFirst && !NamesAMatch(Arguments));
            _toMenu = false;
            MatchChoices chosen = Chosen();
            Baked? baked = _baked != null && ReferenceEquals(_baked.Choices, chosen) && !_toMenu ? _baked : null;
            _baked = null;
            Choices = InMenu ? _lastPlayed ?? chosen.WithSeed(string.Empty) : chosen;
            if (InMenu)
            {
                // The menu stands over the data's match, every seat a bot: nothing here is played.
                chosen = new MatchChoices().WithSeed(DefaultSeed);
                chosen.Watch = true;
            }

            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            List<string> problems = new List<string>();
            MatchConfig? config = null;
            if (!File.Exists(Path.Combine(dataRoot, MatchRules.DefaultPath)))
            {
                problems.Add("no match data in " + dataRoot);
            }
            else
            {
                MatchRules rules = baked != null ? baked.Rules : MatchRules.Load(dataRoot);
                Rules = rules;
                if (replay != null)
                {
                    string reason = ReplayListing.Reason(replay, rules);
                    config = reason.Length == 0 ? replay.Config(rules) : null;
                    if (config == null)
                    {
                        problems.Add("the replay cannot be played: " + reason);
                    }
                }
                else
                {
                    problems.AddRange(chosen.Problems(rules));
                }

                if (baked != null && replay == null && !InMenu)
                {
                    config = baked.Config;
                }
                else if (problems.Count == 0 && replay == null)
                {
                    config = chosen.Config(rules);
                    problems.AddRange(config!.Problems());
                }
            }

            if (config == null || problems.Count != 0)
            {
                Debug.LogError("match: " + string.Join("; ", problems));
                enabled = false;
                return;
            }

            // A rematch carries the session on; a Play, the menu or a replay starts it afresh.
            bool rematch = _rematching;
            _rematching = false;
            if (_session == null && File.Exists(Path.Combine(config.DataRoot, SessionPoints.File)))
            {
                _session = new SessionTally(SessionPoints.Load(config.DataRoot));
            }

            Session = null;
            if (replay != null || InMenu)
            {
                _session?.Reset();
            }
            else if (_session != null)
            {
                _session.Begin(config.Seats, rematch);
                Session = _session;
            }

            if (replay != null)
            {
                Watch(replay, config);
                return;
            }

            MatchSim sim = InMenu
                ? MatchSim.FromSnapshot(MatchJump.Snapshot(config, Ticks.FromSeconds(MenuSeconds)), config)
                : baked != null && baked.Config == config ? baked.Sim : Warmed(MatchSim.Create(config));
            bool played = config.Humans > 0;
            List<InputSource> sources = new List<InputSource>();
            if (played)
            {
                LocalSeat = 0;
                Local = new LocalInputSource(LocalSeat, sim.State.Seats[LocalSeat].Facing);
                sources.Add(Local);
            }

            BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)!;
            sources.AddRange(BotInputSource.Fill(config, profile, sources.Count));
            // The bots decide each next beat on a worker thread while the frames before it are drawn (BotsAhead).
            _ahead?.Finish();
            sources = BotsAhead.Of(sources, out BotsAhead ahead);
            _ahead = ahead;
            _runner = new MatchRunner(sim, sources);
            Stats = InMenu ? null : new MatchStats(config.Seats, config.CountdownTicks);
            Current = Runner.Snapshot;
            Previous = Current;
            _localUp = LocalUp();
            if (InMenu)
            {
                Hold = true;
                Cursor.lockState = CursorLockMode.None;
                Debug.Log("menu: " + Fleet.NameOf(config.Ship) + " at " + MenuSeconds + " s of her sinking");
                return;
            }

            Debug.Log(
                "match: " + Fleet.NameOf(config.Ship) + " · seed " + config.MatchSeed + " · " + config.Seats
                + " seats · hit on her " + (sim.Schedule.Hit() is { } hit ? (hit.Side > 0 ? "starboard" : "port") : "no")
                + " side");
        }

        private void Update()
        {
            if (_baking != null && _baking.IsCompleted)
            {
                if (_baking.IsFaulted)
                {
                    // Loaded again unbaked, the match is made as it always was, and fails there as it would.
                    Debug.LogError("bake: " + _baking.Exception);
                }
                else
                {
                    _baked = _baking.Result;
                }

                _baking = null;
                Reload();
            }

            if (Runner == null)
            {
                return;
            }

            if (Replay != null)
            {
                Watching();
                return;
            }

            Look();
            if (Hold || Paused || Runner.IsOver())
            {
                Previous = Current;
                Alpha = 0f;
                return;
            }

            _accumulator += Time.deltaTime;
            int steps = 0;
            _watch.Restart();
            while (_accumulator >= Ticks.SecondsPerTick && steps < MaxStepsPerFrame && !Runner.IsOver())
            {
                _accumulator -= Ticks.SecondsPerTick;
                steps++;
                Step();
            }

            SteppedMs = steps == 0 ? 0f : (float)_watch.Elapsed.TotalMilliseconds;
            if (steps == MaxStepsPerFrame)
            {
                _accumulator = Math.Min(_accumulator, Ticks.SecondsPerTick);
            }

            Alpha = Mathf.Clamp01((float)(_accumulator / Ticks.SecondsPerTick));
        }

        /// <summary>The scene's choices, each the command line's where it made one.</summary>
        private MatchChoices Chosen()
        {
            if (_pending != null)
            {
                MatchChoices picked = _pending;
                _pending = null;
                return picked.SeedText.Trim().Length != 0 ? picked : picked.WithSeed(FreshSeed());
            }

            MatchChoices given = Arguments.Choices;
            HashSet<string> named = Arguments.Given;
            MatchChoices chosen = new MatchChoices
            {
                Ship = named.Contains("--ship") ? given.Ship : ship,
                SeedText = named.Contains("--seed") ? given.SeedText : seed,
                Seats = named.Contains("--seats") ? given.Seats : seats,
                Fast = named.Contains("--fast") ? given.Fast : fast,
                Goal = named.Contains("--goal") ? given.Goal : goal,
                Watch = named.Contains("--watch") ? given.Watch : watch,
                Bonuses = given.Bonuses,
                Scenario = given.Scenario,
            };
            return chosen.SeedText.Trim().Length != 0 ? chosen : chosen.WithSeed(DefaultSeed);
        }

        /// <summary>
        /// Plays the match again with the same choices on a fresh seed, as the Godot game's
        /// rematch does: the scene is loaded anew, and the seed chosen here, where a clock may be read.
        /// </summary>
        public void Rematch()
        {
            if (Baking)
            {
                return;
            }

            _rematching = true;
            BakeThenReload(Choices.WithSeed(FreshSeed()));
        }

        /// <summary>Plays the menu's choices: the scene is loaded anew on them, a blank seed drawn fresh.</summary>
        public void Play(MatchChoices choices)
        {
            if (Baking)
            {
                return;
            }

            _lastPlayed = choices;
            BakeThenReload(choices.SeedText.Trim().Length != 0 ? choices : choices.WithSeed(FreshSeed()));
        }

        /// <summary>The scene loaded again on choices whose seed is drawn, once their match's sinking is made on a worker thread; at once where there are no rules to make it with.</summary>
        private void BakeThenReload(MatchChoices choices)
        {
            _pending = choices;
            if (_leaving || Rules == null)
            {
                Reload();
                return;
            }

            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            _baking = System.Threading.Tasks.Task.Run(() => Bake(choices, dataRoot));
        }

        /// <summary>A match made here, on the loading frame, its shapes built ahead before anything reads it (ShapeWarmer); one the menu shows is not played into her parting, and is left cold.</summary>
        private MatchSim Warmed(MatchSim sim)
        {
            if (!InMenu)
            {
                ShapeWarmer.Warm(sim);
            }

            return sim;
        }

        /// <summary>The match the worker makes for choices, as the loop takes it: for its tests.</summary>
        public static MatchSim? MadeAhead(MatchChoices choices, string dataRoot)
        {
            return Bake(choices, dataRoot)?.Sim;
        }

        /// <summary>A match made from choices on rules loaded for it alone; null where they have a problem, which the load says as it always did.</summary>
        private static Baked? Bake(MatchChoices choices, string dataRoot)
        {
            // Choices of its own: a copy made with WithSeed shares its ships and sinkings with the
            // choices it was made from, which the scene's own match may hold.
            MatchChoices own = new MatchChoices();
            foreach (KeyValuePair<string, object> field in choices.Fields())
            {
                own.Set(field.Key, field.Value);
            }

            own.Fixtures = choices.Fixtures;
            own.SeedText = choices.SeedText;
            MatchRules rules = MatchRules.Load(dataRoot);
            if (own.Problems(rules).Count != 0)
            {
                return null;
            }

            MatchConfig? config = own.Config(rules);
            if (config == null || config.Problems().Count != 0)
            {
                return null;
            }

            // Her shapes built ahead on this worker, before anything else reads the match (ShapeWarmer): no tick of hers builds them as she parts or rolls.
            MatchSim made = MatchSim.Create(config);
            ShapeWarmer.Warm(made);
            return new Baked(choices, rules, config, made);
        }

        /// <summary>Leaves the match for the menu.</summary>
        public void ToMenu()
        {
            _toMenu = true;
            Reload();
        }

        /// <summary>Whether the command line names a match to open on, rather than the menu.</summary>
        public static bool NamesAMatch(MatchArguments arguments)
        {
            foreach (string named in Naming)
            {
                if (arguments.Given.Contains(named))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A seed drawn here, where a clock may be read: never in the sim.</summary>
        private static string FreshSeed()
        {
            return UnityEngine.Random.Range(1, int.MaxValue).ToString();
        }

        /// <summary>Watches a replay: the scene is loaded anew on its match, run from its log.</summary>
        public void WatchReplay(ReplayFile file)
        {
            _pendingReplay = file;
            Reload();
        }

        /// <summary>
        /// Starts watching a replay (R4): its sim run from its log (ReplayTimeline) and drawn as
        /// a live match is, nobody playing, at the replay data's pace, through the recorded
        /// player's eyes — or the best-placed seat's once that one is out.
        /// </summary>
        private void Watch(ReplayFile replay, MatchConfig config)
        {
            ReplayRules rules = ReplayRules.LoadDefault(config.DataRoot);
            Replay = new ReplayTimeline(replay, rules, config);
            Clock = new ReplayClock(rules.Speeds);
            LastReplay = replay;
            Choices = replay.Choices!;
            Stats = new MatchStats(config.Seats, config.CountdownTicks);
            Eyes = new ReplayEyes(0, Stats);
            Current = Replay.Snapshot();
            Previous = Current;
            Cursor.lockState = CursorLockMode.None;
            Debug.Log("replay: " + replay.Ship + " · seed " + replay.MatchSeed + " · " + MatchTranscript.Clock(replay.Ticks));
        }

        /// <summary>The replay on by a frame at the clock's pace, its keys read first; standing still while paused or at its end.</summary>
        private void Watching()
        {
            switch (LocalInputSource.ReplayPressed())
            {
                case LocalInputSource.ReplayKey.Pause:
                    TogglePause();
                    break;
                case LocalInputSource.ReplayKey.StepBack:
                    StepOnce(-1);
                    break;
                case LocalInputSource.ReplayKey.StepOn:
                    StepOnce(1);
                    break;
                case LocalInputSource.ReplayKey.Slower:
                    ChangeSpeed(-1);
                    break;
                case LocalInputSource.ReplayKey.Faster:
                    ChangeSpeed(1);
                    break;
                case LocalInputSource.ReplayKey.ToStart:
                    Seek(Replay!.FirstTick());
                    break;
                case LocalInputSource.ReplayKey.ToEnd:
                    Seek(Replay!.LastTick());
                    break;
                case LocalInputSource.ReplayKey.Leave:
                    ToMenu();
                    return;
            }

            int step = LocalInputSource.CyclePressed();
            if (step != 0)
            {
                Eyes!.Cycle(Current, step);
            }

            // Held (a play driver thinking), its clock stands as a live match's does.
            int steps = Clock!.Advance(Hold ? 0f : Time.deltaTime, Replay!.AtEnd());
            if (Clock.Paused || Replay.AtEnd())
            {
                Previous = Current;
                Alpha = 0f;
                return;
            }

            for (int tick = 0; tick < steps && !Replay.AtEnd(); tick++)
            {
                StepReplay();
            }

            Alpha = (float)Clock.Alpha();
        }

        /// <summary>Pauses the replay, or plays it on.</summary>
        public void TogglePause()
        {
            if (Clock != null)
            {
                Clock.Paused = !Clock.Paused;
            }
        }

        /// <summary>The replay one tick on (1) or back (-1), paused first.</summary>
        public void StepOnce(int direction)
        {
            if (Replay == null || Clock == null)
            {
                return;
            }

            Clock.Paused = true;
            if (direction < 0)
            {
                Seek(Replay.Tick() - 1);
                return;
            }

            if (!Replay.AtEnd())
            {
                StepReplay();
                Previous = Current;
                Alpha = 0f;
                Clock.Reset();
            }
        }

        /// <summary>Up (1) or down (-1) the replay's speed ladder.</summary>
        public void ChangeSpeed(int direction)
        {
            if (direction > 0)
            {
                Clock?.SpeedUp();
            }
            else
            {
                Clock?.SpeedDown();
            }
        }

        /// <summary>The replay to a tick, clamped to it: both snapshots its snapshot there, the stats counted afresh, and Sought told.</summary>
        public void Seek(int tick)
        {
            if (Replay == null || Clock == null)
            {
                return;
            }

            Replay.Seek(tick);
            Clock.Reset();
            Current = Replay.Snapshot();
            Previous = Current;
            Alpha = 0f;
            MatchConfig config = Replay.Sim().Config;
            Stats = new MatchStats(config.Seats, config.CountdownTicks);
            Eyes!.Stats = Stats;
            Sought?.Invoke();
        }

        private void StepReplay()
        {
            Previous = Current;
            List<SimEvent> events = Replay!.Step();
            Stats!.Add(events);
            Current = Replay.Snapshot();
            Stepped?.Invoke(Previous, Current, events);
        }

        /// <summary>
        /// Records the match played here as its replay and saves it, once: as it ends, or as it
        /// is left early, its log ending where play ended (R3). Not a replay's, the menu's
        /// backdrop, a capture's, or a match left before a tick was stepped; one the replay could
        /// not rebuild is recorded and not saved.
        /// </summary>
        private void RecordReplay()
        {
            if (LastReplay != null || _runner == null || Replay != null || InMenu || Rules == null
                || Arguments.Capture.Length != 0 || _runner.InputLog.LastTick() < _runner.InputLog.FirstTick)
            {
                return;
            }

            LastReplay = ReplayStore.Record(Choices, _runner, Rules);
            if (LastReplay.Playable(Rules))
            {
                string saved = new ReplayStore().Save(LastReplay, ReplayRules.LoadDefault(Rules.DataRoot).KeepNewest);
                Debug.Log("replay: saved " + saved);
            }
        }

        private void OnApplicationQuit()
        {
            _ahead?.Finish();
            RecordReplay();
        }

        private void OnDestroy()
        {
            // No bot is left thinking on a worker once the match is let go.
            _ahead?.Finish();
        }

        private void Reload()
        {
            // A second press before the scene is loaded again would load it twice, the second time on nothing.
            if (_leaving)
            {
                return;
            }

            RecordReplay();
            _leaving = true;
            Paused = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        private void Step()
        {
            Previous = Current;
            List<SimEvent> events = Runner!.Step();
            Stats!.Add(events);
            Current = Runner.Snapshot;
            Stepped?.Invoke(Previous, Current, events);
            if (Runner.IsOver())
            {
                RecordReplay();
            }

            int up = LocalUp();
            if (Local != null && up != _localUp)
            {
                Local.TurnFace(_localUp, up);
            }

            _localUp = up;
        }

        /// <summary>The frame the player's seat stands in (Faces.Up); her decks' with no player.</summary>
        private int LocalUp()
        {
            if (LocalSeat < 0)
            {
                return (int)Faces.Up.Deck;
            }

            List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)Current["seats"];
            return MatchState.UpOf(Current, entries[LocalSeat]);
        }

        /// <summary>
        /// The pointer is the look's while it is locked: a click takes it, Escape or Start
        /// pauses the match and gives it back (PauseMenu), and the seat stands still without
        /// it; once the match is over it is free.
        /// </summary>
        private void Look()
        {
            if (InMenu || Arguments.Capture.Length != 0)
            {
                return;
            }

            // Once the match is over the pointer is the results': free, and no click takes it.
            if (Runner != null && Runner.IsOver())
            {
                Paused = false;
                Cursor.lockState = CursorLockMode.None;
                return;
            }

            if (SettingsMenu.Up)
            {
                // The settings screen has the keys while it is up; the match stays paused under it.
            }
            else if (MatchResults.OutHasKeys)
            {
                // The out plate has the pointer and Escape while it stands; the match plays on.
                Cursor.lockState = CursorLockMode.None;
            }
            else if (LocalInputSource.PausePressed())
            {
                Paused = !Paused;
                Cursor.lockState = Paused ? CursorLockMode.None : CursorLockMode.Locked;
            }
            else if (!Paused && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            if (Local == null)
            {
                return;
            }

            Local.Held = Paused || Cursor.lockState != CursorLockMode.Locked;
            if (!Local.Held)
            {
                Local.Look(Time.unscaledDeltaTime);
            }
        }
    }
}

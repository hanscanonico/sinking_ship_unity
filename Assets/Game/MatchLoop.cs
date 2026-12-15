using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Net;
using SinkingShip.Socket;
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
    ///
    /// Online (OnlineSession), the scene is loaded anew on each match the server begins: its
    /// RemoteMatch is stepped at the same 30 Hz in place of the runner, its view the snapshots,
    /// and nothing pauses it; the session is polled every frame, whatever the scene shows, and
    /// once it ends the scene goes back to the menu, which says why. Every presenter asks the
    /// loop, never the runner, for the match's sim, tick and end (Sim, Tick, Over).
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
            "--seed", "--ship", "--seats", "--fast", "--bonuses", "--scenario", "--watch", "--capture",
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

        /// <summary>The match played on a server; null offline.</summary>
        public RemoteMatch? Online { get; private set; }

        /// <summary>
        /// The time of day the online match's room chose it drawn in, over the player's own and
        /// --time= (SkyClock); null offline, where the player's holds, and again once it ends.
        /// </summary>
        public TimeOfDay? OnlineTime { get; private set; }

        /// <summary>The match's sim, whoever steps it: the runner's, a replay's, or the online client's.</summary>
        public MatchSim? Sim => Online != null ? Online.Client.Sim : Runner?.Sim;

        /// <summary>The tick the match shows: the runner's, or the online view's.</summary>
        public int Tick()
        {
            if (Online != null)
            {
                return Current.Count == 0 ? 0 : (int)Current["tick"];
            }

            return Runner?.Tick() ?? 0;
        }

        /// <summary>
        /// Whether the match has ended here: the runner's verdict, or the server's as the view has
        /// reached it; or its result is in and nothing more is stepped (Finished).
        /// </summary>
        public bool Over => _finished || (Online != null ? Online.Client.IsOver() : Runner != null && Runner.IsOver());

        /// <summary>
        /// Nothing more is stepped though the sim would go on (the Rust game's ADR 0107): the
        /// match is won and the seat played is not its winner — out, or watched —, or its winner
        /// asked for its results (Finish). The winner otherwise plays on, the result as it is.
        /// </summary>
        private bool _finished;

        /// <summary>
        /// The match is stepped to its result as fast as it goes, unseen and unheard (Skip to
        /// result, the Rust game's ADR 0108): the out plate's, called off by Keep watching and
        /// over once the result is in. Never online, where the server sets the pace.
        /// </summary>
        public bool Skipping { get; private set; }

        /// <summary>How long a frame of a skip steps for, in milliseconds, so the window stays live and the plate says how far it has got.</summary>
        public const double SkipSliceMs = 60.0;

        /// <summary>The played match's bots deciding a beat ahead; null before one is made.</summary>
        private BotsAhead? _ahead;

        /// <summary>
        /// The rest of her shapes, past those her load warmed (Warm): warmed on a worker once her
        /// drawing is made (BeginRest) and taken into her stock between her steps (TakeRest);
        /// null with none, and once taken in. Its worker once begun, and what stops it as the
        /// scene goes.
        /// </summary>
        private ShapeWarmer.Rest? _rest;
        private System.Threading.Tasks.Task<int>? _resting;
        private volatile bool _restStopped;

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
        private static bool _windowApplied;

        /// <summary>Whether the menu has played what the command line named after its seconds (--menu, PlayFromMenu).</summary>
        private static bool _playedFromMenu;

        /// <summary>The session's tally (SessionTally), kept across the matches of a session; and whether the match loading is a rematch of the last.</summary>
        private static SessionTally? _session;

        /// <summary>
        /// A match's sinking made ahead on a worker thread (the Godot game's SinkingBaker, R20):
        /// Play and Play again bake the match they ask for while this scene goes on drawing — a
        /// Titanic's bake is seconds —, and load the scene again only once it is made, on it; a
        /// blank seed's is the next match's (NextMatch), drawn and baked while the menu or the
        /// results showed, so it is often made already. The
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

            /// <summary>The rest of her shapes, past those warmed where she was made (NextMatch.Sinking.Made); null for none.</summary>
            public readonly ShapeWarmer.Rest? Rest;

            public Baked(MatchChoices choices, MatchRules rules, MatchConfig config, MatchSim sim, ShapeWarmer.Rest? rest)
            {
                Choices = choices;
                Rules = rules;
                Config = config;
                Sim = sim;
                Rest = rest;
            }
        }

        private static Baked? _baked;
        private System.Threading.Tasks.Task<Baked?>? _baking;

        /// <summary>The next blank-seed match, drawn and baked ahead; kept across loads.</summary>
        private static readonly NextMatch Next = new NextMatch();

        /// <summary>The next match's sinking whose fittings were begun dressed ahead, while the menu or the results show (DressNextAhead); null once none is ahead.</summary>
        private static NextMatch.Sinking? _dressedNext;

        /// <summary>The next match's sinking whose drawing was begun worked out ahead while the menu shows (DrawNextAhead); null for none.</summary>
        private static NextMatch.Sinking? _drawnNext;

        /// <summary>The sinking the match asked for waits on, for its progress, and when it began.</summary>
        private NextMatch.Sinking? _holding;
        private float _holdingSince;

        /// <summary>How far on the sinking the next match waits for looks, 0…1; 1 when none is waited for.</summary>
        public double BakeProgress => _baking == null || _holding == null ? 1.0 : _holding.Progress();

        /// <summary>How long the next match has waited for its sinking, in seconds; below zero when it waits for none.</summary>
        public float BakeWaited => _baking == null ? -1f : Time.unscaledTime - _holdingSince;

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

        /// <summary>
        /// Each step shown and heard: the snapshot before it, the one after it, and the events it
        /// raised (MatchView, MatchAudio). A skip tells them none of its steps but its last, and
        /// that one with no events (Skipping).
        /// </summary>
        public event Action<Dictionary<string, object>, Dictionary<string, object>, List<SimEvent>>? Stepped;

        /// <summary>Each step, skipped or not, as Stepped is told: what counts every tick (the HUD's feed, the play driver).</summary>
        public event Action<Dictionary<string, object>, Dictionary<string, object>, List<SimEvent>>? Counted;

        /// <summary>While set the match stands still and the seat is held: the pause's.</summary>
        public bool Paused { get; set; }

        /// <summary>While set the match stands still between Advance calls: the capture sweep's.</summary>
        public bool Hold { get; set; }

        /// <summary>
        /// While set the match stands still, its countdown not yet begun: her drawing is still
        /// being made (MatchView, a frame's share at a time), and nothing of her stands to be
        /// seen. Set by the view alone; Hold and Paused are others'. Online a match cannot wait,
        /// and the view only catches up.
        /// </summary>
        public bool Loading { get; set; }

        /// <summary>
        /// The seconds each frame plays of the match, in place of the frame's own time; 0, the
        /// frame's own. The capture's timed frames play on a clock of their own (CaptureRun.PlayedFrameSeconds), so
        /// the moment they end on is the same however fast the frames came (#221).
        /// </summary>
        public double FrameSeconds { get; set; }

        /// <summary>How long the last frame's ticks took to step, in milliseconds; 0 for a frame that stepped none.</summary>
        public float SteppedMs { get; private set; }

        /// <summary>
        /// Online, the local seat's corrections drawn away (CorrectionSmoother, D12): the view adds
        /// its offset to the seat's body and eyes and advances it each frame. Null offline.
        /// </summary>
        public CorrectionSmoother? Smoother { get; private set; }

        private OnlineAutoplay? _autoplay;
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private double _accumulator;
        private bool _leaving;
        private int _localUp;

        /// <summary>Whether the look had the pointer the last frame the window had the focus (OnApplicationFocus).</summary>
        private bool _pointerAtFocus;

        /// <summary>Whether the seat waits for the click that brought the window back to be let go (HeldForClickBack).</summary>
        private bool _clickBack;

        /// <summary>The Data folder: the checkout's in the editor, the copy beside a built player (StreamingAssets).</summary>
        public static string DataRoot()
        {
            return Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"))
                : Path.Combine(Application.streamingAssetsPath, "Data");
        }

        /// <summary>Steps the match so many ticks at once, and shows the last of them; skipping, a frame of the skip instead (SkipSome).</summary>
        public void Advance(int ticks)
        {
            if (Skipping)
            {
                SkipSome();
                return;
            }

            for (int tick = 0; tick < ticks && Runner != null && !Over; tick++)
            {
                Step();
            }

            Previous = Current;
            Alpha = 0f;
        }

        private void Awake()
        {
            LoadClock.Mark("the scene loaded");
            Arguments = MatchArguments.Parse(Environment.GetCommandLineArgs());
            PlayDriver.Begin(Arguments.Play);
            // The match plays on, and the menu's next match bakes and an online room is kept,
            // while the window has lost its focus (OnApplicationFocus).
            Application.runInBackground = true;
            // The saved window once a run, unless a command line set one: the player otherwise
            // starts in whatever mode its last run left (a capture's small window).
            bool window = !_windowApplied && !Application.isEditor && !Application.isBatchMode
                && !GameSettings.WindowFromCommandLine(Environment.GetCommandLineArgs());
            _windowApplied = true;
            GameSettings.Current.Apply(window);
            Language.Start(Language.Chosen(Arguments.Language, GameSettings.Current.language, GameSettings.SystemCode()), DataRoot());
            if (Arguments.Autoplay && Arguments.Connect.Length != 0)
            {
                StartAutoplay();
                return;
            }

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
            HudText.LocalSeat = 0;
            HudText.Names = null;
            StartLaunchSession();
            OnlineSession? online = OnlineSession.Current;
            OnlineSession.Begun? begun = _toMenu ? null : online?.TakeBegun();
            if (begun != null)
            {
                PlayOnline(online!, begun);
                return;
            }

            if (online != null)
            {
                // A session's room, or its end, is shown on the menu.
                online.Playing = false;
                _toMenu = true;
            }
            bool fromMenu = Arguments.Menu >= 0.0 && !_playedFromMenu && replay == null && _pending == null;
            InMenu = _toMenu || fromMenu || (replay == null && _pending == null && menuFirst && !NamesAMatch(Arguments));
            _toMenu = false;
            if (!InMenu)
            {
                // A match loaded takes her drawing worked out ahead or lets it go (MatchView): the
                // menu begins the next one's anew (DrawNextAhead).
                _drawnNext = null;
            }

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

            bool bakedAhead = !InMenu && baked != null && baked.Config == config;

            // Her fittings dressed on a worker meanwhile, for her drawing to take as it begins:
            // her sinking is baked, its hits side by side on workers (SideBySideBakes), and her
            // shapes warmed here (FittingsAhead).
            DressAhead(config);
            if (!bakedAhead)
            {
                SideBySideBakes.Bake(config);
            }

            MatchSim sim = InMenu
                ? MatchSim.FromSnapshot(MatchJump.Snapshot(config, Ticks.FromSeconds(MenuSeconds)), config)
                : bakedAhead ? baked!.Sim : MatchSim.Create(config);
            LoadClock.Mark(InMenu ? "the menu's match made" : bakedAhead ? "the match taken as baked ahead" : "her sinking baked");

            if (!InMenu && !bakedAhead)
            {
                Warm(sim);
            }
            else if (bakedAhead)
            {
                // Her first minutes' shapes were warmed where she was made ahead: the rest is warmed
                // after her load, as a match's made here.
                _rest = baked!.Rest;
            }

            // Her drawing's workers begun on her at once, while the rest of her match is made here
            // and the scene's other parts start (MatchView.BeginWorkers).
            if (FindAnyObjectByType<MatchView>() is MatchView drawing)
            {
                drawing.BeginWorkers(sim);
            }

            bool played = config.Humans > 0;
            List<InputSource> sources = new List<InputSource>();
            if (played)
            {
                LocalSeat = 0;
                if (!Arguments.Autopilot || InMenu)
                {
                    Local = new LocalInputSource(LocalSeat, sim.State.Seats[LocalSeat].Facing);
                    sources.Add(Local);
                }
            }

            BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)!;
            sources.AddRange(BotInputSource.Fill(config, profile, sources.Count));
            // The bots decide each next beat on a worker thread while the frames before it are drawn (BotsAhead).
            _ahead?.Finish();
            sources = BotsAhead.Of(sources, out BotsAhead ahead);
            _ahead = ahead;
            _runner = new MatchRunner(sim, sources);
            Stats = InMenu ? null : new MatchStats(config.Seats, config.CountdownTicks);
            Current = _runner.Snapshot;
            Previous = Current;
            _localUp = LocalUp();
            LoadClock.Mark("her bots and her runner made");
            if (InMenu)
            {
                Hold = true;
                Cursor.lockState = CursorLockMode.None;
                Debug.Log("menu: " + Fleet.NameOf(config.Ship) + " at " + MenuSeconds + " s of her sinking");
                if (fromMenu)
                {
                    StartCoroutine(PlayFromMenu(Arguments.Menu));
                }

                return;
            }

            Debug.Log(
                "match: " + Fleet.NameOf(config.Ship) + " · seed " + config.MatchSeed + " · " + config.Seats
                + " seats · hit on her " + (sim.Schedule.Hit() is { } hit ? (hit.Side > 0 ? "starboard" : "port") : "no")
                + " side");
            if (Arguments.Bench > 0.0 && FindAnyObjectByType<MatchView>() is MatchView view)
            {
                BenchRun.Begin(this, view, Arguments.Bench);
            }
        }

        private void Update()
        {
            if (_autoplay != null)
            {
                _autoplay.Frame(Time.unscaledDeltaTime);
                if (_autoplay.Done && !_leaving)
                {
                    _leaving = true;
                    Application.Quit(_autoplay.Status);
                }

                return;
            }

            OnlineSession? online = OnlineSession.Current;
            if (online != null && !_leaving && (online.MatchWaiting || (online.Ended && !InMenu)))
            {
                // A match begun is played on a scene of its own; a session over goes back to the menu, which says why.
                _toMenu = online.Ended;
                Reload();
                return;
            }

            if (Online != null)
            {
                Look();
                PlayOnlineFrame();
                online?.Poll();
                return;
            }

            online?.Poll();
            DressNextAhead();
            DrawNextAhead();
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
                    if (_baked != null)
                    {
                        // Her fittings dressed while the scene loads again on her (FittingsAhead).
                        DressAhead(_baked.Config);
                    }
                }

                LoadClock.Mark("her sinking baked on a worker");
                _baking = null;
                _holding = null;
                Reload();
            }
            else if (_baking == null && !_leaving && Replay == null && !InMenu && Runner != null && Over)
            {
                // The results show: the rematch's sinking is baked meanwhile.
                AimNext(Choices.WithSeed(string.Empty));
            }

            if (Runner == null)
            {
                return;
            }

            BeginRest();
            if (Replay != null)
            {
                Watching();
                return;
            }

            Look();
            if (Hold || Paused || Loading || Over)
            {
                Previous = Current;
                Alpha = 0f;
                return;
            }

            if (Skipping)
            {
                SkipSome();
                return;
            }

            _accumulator += FrameSeconds > 0.0 ? FrameSeconds : Time.deltaTime;
            int steps = 0;
            _watch.Restart();
            while (_accumulator >= Ticks.SecondsPerTick && steps < MaxStepsPerFrame && !Over)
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
            if (Online != null)
            {
                // Online, the next match is the room's: back to it, to wait for its host.
                BackToRoom();
                return;
            }

            if (Baking)
            {
                return;
            }

            _rematching = true;
            BakeThenReload(Choices.WithSeed(string.Empty));
        }

        /// <summary>
        /// The match the command line names played from the menu, its seconds on (--menu): the
        /// menu offers its choices, so the next match's sinking is baked ahead on them meanwhile
        /// (MainMenu, NextMatch), and a Play takes it as it would for someone choosing them. The
        /// menu's frames meanwhile are said as it plays (MenuFrames).
        /// </summary>
        private IEnumerator PlayFromMenu(double seconds)
        {
            float waited = 0f;
            MenuFrames frames = new MenuFrames();
            MatchView? view = FindAnyObjectByType<MatchView>();
            while (waited < seconds)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                frames.Add(MenuWork(view));
            }

            frames.Tell();
            _playedFromMenu = true;
            Play(Choices);
        }

        /// <summary>What the menu was doing as it drew a frame: being made itself, else what was worked out ahead for the next match — her sinking baked, else her drawing, else nothing.</summary>
        private static string MenuWork(MatchView? view)
        {
            if (view == null || !view.Ready)
            {
                return MenuFrames.Made;
            }

            if (Next.Ahead is NextMatch.Sinking ahead && !ahead.Done.IsCompleted)
            {
                return "her sinking was baked";
            }

            if (Next.Ahead is NextMatch.Sinking making && making.MakingAhead)
            {
                return "her match was made ahead";
            }

            return DrawingAhead.Working || FittingsAhead.Working ? "her drawing was worked out ahead" : "nothing was worked out ahead";
        }

        /// <summary>
        /// The menu's frames as a bench from it waits to play (PlayFromMenu): each frame's time,
        /// and its main thread's work (the wait for the screen left out), its render thread's and
        /// the graphics card's (FrameTimingManager), by what was worked out ahead for the next
        /// match meanwhile — what the menu shows while she is made ready —, and the garbage
        /// collections among them, said in `bench:` lines as it plays: all those once the menu
        /// stood made, then by what was worked out, then those it was made in.
        /// </summary>
        private sealed class MenuFrames
        {
            /// <summary>What the menu's frames are under while the menu itself is still made (MatchView.Ready): its own load, which no frame of it once made is counted with.</summary>
            public const string Made = "the menu itself was made";

            private const string All = "all";

            private readonly List<string> _kinds = new List<string> { All };
            private readonly Dictionary<string, List<float>[]> _by = new Dictionary<string, List<float>[]>
            {
                [All] = Times(),
            };

            /// <summary>Per kind, the garbage collections in its frames and how many of its frames over BenchRun.HitchMs had one.</summary>
            private readonly Dictionary<string, int[]> _collected = new Dictionary<string, int[]>
            {
                [All] = new int[2],
            };

            private readonly FrameTiming[] _timing = new FrameTiming[1];
            private int _collections = GC.CollectionCount(0);

            private static List<float>[] Times()
            {
                return new[] { new List<float>(), new List<float>(), new List<float>(), new List<float>() };
            }

            /// <summary>The frame just drawn, under what the menu was doing as it was.</summary>
            public void Add(string kind)
            {
                float frame = Time.unscaledDeltaTime * 1000f;
                int now = GC.CollectionCount(0);
                int collected = now - _collections;
                _collections = now;
                FrameTimingManager.CaptureFrameTimings();
                bool timed = FrameTimingManager.GetLatestTimings(1, _timing) > 0;
                if (!_by.ContainsKey(kind))
                {
                    _kinds.Add(kind);
                    _by[kind] = Times();
                    _collected[kind] = new int[2];
                }

                foreach (string under in kind == Made ? new[] { kind } : new[] { All, kind })
                {
                    List<float>[] times = _by[under];
                    times[0].Add(frame);
                    _collected[under][0] += collected;
                    _collected[under][1] += frame > BenchRun.HitchMs && collected > 0 ? 1 : 0;
                    if (timed)
                    {
                        times[1].Add((float)(_timing[0].cpuMainThreadFrameTime - _timing[0].cpuMainThreadPresentWaitTime));
                        times[2].Add((float)_timing[0].cpuRenderThreadFrameTime);
                        times[3].Add((float)_timing[0].gpuFrameTime);
                    }
                }
            }

            /// <summary>Says the frames: all once the menu stood made, then by what was worked out ahead, in the order each first came.</summary>
            public void Tell()
            {
                System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
                List<string> told = new List<string>(_kinds);
                if (told.Remove(Made))
                {
                    told.Add(Made);
                }

                foreach (string kind in told)
                {
                    List<float>[] times = _by[kind];
                    float seconds = 0f;
                    int hitches = 0;
                    foreach (float frame in times[0])
                    {
                        seconds += frame / 1000f;
                        hitches += frame > BenchRun.HitchMs ? 1 : 0;
                    }

                    int[] collected = _collected[kind];
                    Debug.Log("bench: the menu's frames " + (kind == All ? "once it stood made" : "while " + kind) + ", " + times[0].Count + " over "
                        + seconds.ToString("F1", plain) + " s: frame " + BenchRun.Spread(times[0]) + " · over " + BenchRun.HitchMs.ToString("F1", plain)
                        + " ms: " + hitches + ", " + collected[1] + " with a garbage collection · garbage collections " + collected[0]
                        + " · main thread " + BenchRun.Spread(times[1]) + " · render thread " + BenchRun.Spread(times[2]) + " · card " + BenchRun.Spread(times[3]));
                }
            }
        }

        /// <summary>Plays the menu's choices: the scene is loaded anew on them, a blank seed drawn fresh.</summary>
        public void Play(MatchChoices choices)
        {
            if (Baking)
            {
                return;
            }

            _lastPlayed = choices;
            BakeThenReload(choices);
        }

        /// <summary>
        /// The next blank-seed match drawn on choices, and its sinking baked on a worker thread
        /// while the screen shows (NextMatch): the menu's as they stand, the results' rematch.
        /// Once her sinking is baked, the match a Play on them makes is made ahead too
        /// (NextMatch.Sinking.MakeAhead): on the command line's choices where the menu plays
        /// those (PlayFromMenu). Nothing is drawn online, in a replay, or while a match is asked for.
        /// </summary>
        public void AimNext(MatchChoices choices)
        {
            if (Rules != null && Online == null && _baking == null && !_leaving)
            {
                Next.Aim(choices, Rules, BakeRoot(), FreshSeed);
                Next.Ahead?.MakeAhead(InMenu && Arguments.Menu >= 0.0 && !_playedFromMenu ? Choices : choices);
            }
        }

        /// <summary>
        /// The scene loaded again on choices, once their match's sinking is made on a worker
        /// thread: a blank seed's the next match's, drawn and maybe baked already; at once where
        /// there are no rules to make it with.
        /// </summary>
        private void BakeThenReload(MatchChoices choices)
        {
            if (_leaving || Rules == null)
            {
                _pending = choices;
                Reload();
                return;
            }

            LoadClock.Begin("the " + choices.Ship + " match");
            string dataRoot = BakeRoot();
            NextMatch.Sinking? taken = Next.Take(choices, Rules, dataRoot, FreshSeed);
            NextMatch.Sinking sinking = taken ?? new NextMatch.Sinking(choices, dataRoot).Start();
            MatchChoices seeded = taken != null ? choices.WithSeed(taken.Choices.SeedText) : choices;
            _pending = seeded;
            _holding = sinking;
            _holdingSince = Time.unscaledTime;
            _baking = sinking.Done.ContinueWith(
                done => done.Result ? From(seeded, sinking) : Bake(seeded, dataRoot),
                System.Threading.Tasks.TaskScheduler.Default);
        }

        /// <summary>
        /// The next match's fittings dressed on a worker as soon as its config is made, while the
        /// menu or the results show and her sinking is baked on another (NextMatch): a Play takes
        /// them dressed, where begun as it was asked for, a Titanic's dressing, nine seconds, was
        /// the longest of her load from the menu (#312).
        /// </summary>
        private static void DressNextAhead()
        {
            NextMatch.Sinking? ahead = Next.Ahead;
            if (ahead == null)
            {
                _dressedNext = null;
                return;
            }

            if (ReferenceEquals(ahead, _dressedNext) || !ahead.Configured.IsCompleted)
            {
                return;
            }

            _dressedNext = ahead;
            if (ahead.Configured.Result is MatchConfig next)
            {
                DressAhead(next);
            }
        }

        /// <summary>
        /// The next match's drawing worked out ahead as soon as its sinking is baked, on threads
        /// below the frames' priority, while the menu shows (DrawingAhead): a Play takes it, her
        /// bodies worked out (#312). Never while the results show: the match over still holds
        /// her own drawing, a Titanic near twelve gigabytes, and the next's would put near four
        /// more on it. Begun once her match
        /// is made ahead too (NextMatch.Sinking.MakeAhead), never beside her making, nor while a
        /// Play waits on its match being made: her drawing is begun as it is made, as it always
        /// was, and worked out beside her making, a Titanic's drawing slowed it so that a Play
        /// waited on it three and four times as long. Kept for the sinking a Play takes; let go
        /// once the next match changes, or there is none and no Play has one baked.
        /// </summary>
        private void DrawNextAhead()
        {
            DrawingAhead.Tell();
            NextMatch.Sinking? next = _baking != null ? _holding : Next.Ahead;
            bool changed = next != null ? !ReferenceEquals(next, _drawnNext) : _baked == null;
            if (_drawnNext != null && changed)
            {
                DrawingAhead.Drop();
                _drawnNext = null;
            }

            if (_baking != null || next == null || ReferenceEquals(next, _drawnNext) || !InMenu || _leaving || !next.MadeAhead || next.Config == null)
            {
                return;
            }

            _drawnNext = next;
            if (FindAnyObjectByType<MatchView>() is MatchView drawn)
            {
                DrawingAhead.Begin(drawn.Kit, next.Config);
            }
        }

        /// <summary>Her fittings dressed ahead on a worker for the match a config makes, where her drawing has models to dress her with (FittingsAhead).</summary>
        private static void DressAhead(MatchConfig config)
        {
            if (FindAnyObjectByType<MatchView>() is MatchView drawn && drawn.Kit != null)
            {
                FittingsAhead.Begin(drawn.Kit, config.Ship, config.Rules);
            }
        }

        /// <summary>The Data folder bakes load their rules from: the command line's, else the game's.</summary>
        private string BakeRoot()
        {
            return Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
        }

        /// <summary>
        /// A match made here, on the loading frame, the shapes her making and her first minutes
        /// ask for built ahead before anything reads them (ShapeWarmer.Ahead): her bots' and her
        /// runner's, and any she breaks or turns onto by then — all at once, a match jumped
        /// ahead. The rest is warmed on a worker once her drawing is made (BeginRest), and
        /// taken in before it is asked for (TakeRest), as is a match's made ahead on the
        /// worker a Play waits on (NextMatch.Sinking.Made). A replay's (replayed) has no bots'
        /// shapes to warm. One the menu shows is not played into her parting, and is left cold.
        /// Her drawing's workers read none of them meanwhile (MatchView.BeginWorkers).
        /// </summary>
        private void Warm(MatchSim sim, bool replayed = false)
        {
            _rest = ShapeWarmer.Ahead(sim, replayed);
            LoadClock.Mark("her shapes warmed for her first minutes");
        }

        /// <summary>
        /// The rest of her shapes begun on a worker once her drawing is made (Loading over), at
        /// a priority under the frames': it builds into a stock of its own and reads nothing her
        /// match changes as she is played (ShapeWarmer.Rest).
        /// </summary>
        private void BeginRest()
        {
            if (_rest == null || _resting != null || Loading)
            {
                return;
            }

            ShapeWarmer.Rest rest = _rest;
            System.Threading.Tasks.TaskCompletionSource<int> done = new System.Threading.Tasks.TaskCompletionSource<int>();
            System.Threading.Thread worker = new System.Threading.Thread(() =>
            {
                try
                {
                    done.SetResult(rest.Warm(() => _restStopped));
                }
                catch (Exception failed)
                {
                    done.SetException(failed);
                }
            })
            {
                IsBackground = true,
                Name = "her shapes",
                Priority = System.Threading.ThreadPriority.BelowNormal,
            };
            worker.Start();
            _resting = done.Task;
            LoadClock.Mark("the rest of her shapes begun on a worker");
        }

        /// <summary>
        /// The rest of her shapes taken into her stock before she steps a tick
        /// (ShapeWarmer.Rest.TakeIn): as soon as its worker is done, and before the tick it may
        /// first be asked for (By) at the latest — waited for there, or warmed here if its
        /// worker has not begun (a match played ahead before her drawing was made). Her bots'
        /// beat under way is waited for first: they are the only other readers of her stock
        /// (BotsAhead). A worker that failed leaves her shapes to be built as they are asked
        /// for, as in a match never warmed (D4).
        /// </summary>
        private void TakeRest(int tick)
        {
            if (_rest == null || (tick < _rest.By && (_resting == null || !_resting.IsCompleted)))
            {
                return;
            }

            ShapeWarmer.Rest rest = _rest;
            System.Threading.Tasks.Task<int>? resting = _resting;
            _rest = null;
            _resting = null;
            string how = resting == null ? "warmed here" : resting.IsCompleted ? "warmed" : "waited for";
            try
            {
                if (resting == null)
                {
                    rest.Warm();
                }
                else
                {
                    resting.GetAwaiter().GetResult();
                }
            }
            catch (Exception failed)
            {
                Debug.LogError("shapes: the rest of her shapes was not warmed: " + failed);
                return;
            }

            _ahead?.Finish();
            int kept = rest.TakeIn();
            LoadClock.Mark("the rest of her shapes " + how + ", " + kept + " taken in before tick " + tick);
        }

        /// <summary>The match the worker makes for choices, as the loop takes it: for its tests.</summary>
        public static MatchSim? MadeAhead(MatchChoices choices, string dataRoot)
        {
            return Bake(choices, dataRoot)?.Sim;
        }

        /// <summary>A match made from choices on rules loaded for it alone; null where they have a problem, which the load says as it always did.</summary>
        private static Baked? Bake(MatchChoices choices, string dataRoot)
        {
            NextMatch.Sinking sinking = new NextMatch.Sinking(choices, dataRoot);
            return sinking.Bake() ? From(choices, sinking) : null;
        }

        /// <summary>The match choices play on a sinking made for choices that sink as they do, on its rules.</summary>
        private static Baked From(MatchChoices choices, NextMatch.Sinking sinking)
        {
            (MatchConfig config, MatchSim made, ShapeWarmer.Rest? rest) = sinking.Made(choices);
            return new Baked(choices, sinking.Rules!, config, made, rest);
        }

        /// <summary>Leaves the match for the menu; online, leaves the room too, for the Online screen.</summary>
        public void ToMenu()
        {
            OnlineSession.Current?.Leave();
            _toMenu = true;
            Reload();
        }

        /// <summary>From an online match's results back to its room, to wait for its host's next start.</summary>
        public void BackToRoom()
        {
            OnlineSession? online = OnlineSession.Current;
            if (online != null)
            {
                online.Playing = false;
                online.JustEnded = true;
            }

            _toMenu = true;
            Reload();
        }

        /// <summary>Whether the command line's online link has been taken up: on the first load only.</summary>
        private static bool _launched;

        /// <summary>The link the command line asks for (--connect), handed to the menu on the first load only: it plays it.</summary>
        private void StartLaunchSession()
        {
            if (_launched || Arguments.Connect.Length == 0)
            {
                return;
            }

            _launched = true;
            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            if (File.Exists(Path.Combine(dataRoot, ServerRules.RulesPath)))
            {
                OnlineMenu.Launch = OnlineLink.FromArgs(Arguments, ServerRules.LoadDefault(dataRoot));
            }
        }

        /// <summary>
        /// --connect with --autoplay: a bot plays on the server with no scene (OnlineAutoplay),
        /// headless, at the server's own frame rate; the game quits as it is done, with its status.
        /// Nothing of the match or the menu is built, and every presenter finds no match to show.
        /// </summary>
        private void StartAutoplay()
        {
            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            ServerRules serverRules = ServerRules.LoadDefault(dataRoot);
            Application.targetFrameRate = serverRules.HeadlessFps;
            InMenu = false;
            _autoplay = new OnlineAutoplay(
                OnlineAutoplay.LinkOf(Arguments, serverRules), Arguments.StartAt, MatchRules.Load(dataRoot), NetRules.LoadDefault(dataRoot),
                dataRoot, line => Debug.Log(line), line => Debug.LogError(line), null, Arguments.Choices,
                Dusk.Parse(Arguments.Time) is TimeOfDay time ? Dusk.Code(time) : "");
        }

        /// <summary>
        /// Plays a match the server began: its RemoteMatch stepped here, this player's seat
        /// theirs (or none, to watch), every seat named as the room lists its players.
        /// </summary>
        private void PlayOnline(OnlineSession online, OnlineSession.Begun begun)
        {
            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            Rules = MatchRules.Load(dataRoot);
            MatchConfig config = begun.Config;
            Online = begun.Match;
            OnlineTime = begun.Time;
            Smoother = new CorrectionSmoother(NetRules.LoadDefault(dataRoot).CorrectionTime);
            Local = begun.Local;
            LocalSeat = begun.Seat;
            HudText.LocalSeat = begun.Seat;
            HudText.Names = begun.Names;
            online.Playing = true;
            online.JustEnded = false;
            InMenu = false;
            Session = null;
            _session?.Reset();

            // Online, her sinking was baked on the session's thread before the match began
            // (RoomClient, ThreadWork): her shapes are warmed whole, here.
            ShapeWarmer.Warm(Online.Client.Sim);
            Stats = new MatchStats(config.Seats, config.CountdownTicks);
            Current = Online.Client.View();
            Previous = Current;
            _localUp = LocalUp();
            Debug.Log("online: " + Fleet.NameOf(config.Ship) + " · seed " + config.MatchSeed + " · " + config.Seats + " seats · seat " + begun.Seat);
        }

        /// <summary>
        /// The online match on by the frame's beats, at 30 Hz on the accumulator as offline.
        /// Nothing pauses or holds it — not the pause, not a play driver thinking (Hold) —, as
        /// the server's match goes on whatever this game does.
        /// </summary>
        private void PlayOnlineFrame()
        {
            _accumulator += Time.deltaTime;
            int steps = 0;
            _watch.Restart();
            while (_accumulator >= Ticks.SecondsPerTick && steps < MaxStepsPerFrame && !_finished)
            {
                _accumulator -= Ticks.SecondsPerTick;
                steps++;
                Previous = Current;
                List<SimEvent> events = Online!.Step();
                Smoother?.Absorb(Online.Client.Correction);
                Stats!.Add(events);
                Decide();
                Current = Online.Client.View();
                Counted?.Invoke(Previous, Current, events);
                Stepped?.Invoke(Previous, Current, events);
                int up = LocalUp();
                if (Local != null && up != _localUp)
                {
                    Local.TurnFace(_localUp, up);
                }

                _localUp = up;
            }

            SteppedMs = steps == 0 ? 0f : (float)_watch.Elapsed.TotalMilliseconds;
            if (steps == MaxStepsPerFrame)
            {
                _accumulator = Math.Min(_accumulator, Ticks.SecondsPerTick);
            }

            Alpha = Mathf.Clamp01((float)(_accumulator / Ticks.SecondsPerTick));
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

        /// <summary>
        /// A seed drawn here, where a clock may be read: never in the sim. A bench from the menu
        /// that names a seed (--menu, --seed) draws that one until it has played, so the match
        /// drawn ahead that it plays is the one it names, and two builds' benches play the same.
        /// </summary>
        private string FreshSeed()
        {
            string named = Arguments.Choices.SeedText.Trim();
            if (Arguments.Menu >= 0.0 && !_playedFromMenu && Arguments.Given.Contains("--seed") && named.Length != 0)
            {
                return named;
            }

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
            Warm(Replay.Sim(), true);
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
            int steps = Clock!.Advance(Hold || Loading ? 0f : Time.deltaTime, Replay!.AtEnd());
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

            TakeRest(tick);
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
            TakeRest(Replay!.Tick());
            Previous = Current;
            List<SimEvent> events = Replay!.Step();
            Stats!.Add(events);
            Current = Replay.Snapshot();
            Stepped?.Invoke(Previous, Current, events);
        }

        /// <summary>
        /// Records the match played here as its replay and saves it, once: as it ends, or as it
        /// is left early, its log ending where play ended (R3). Not a replay's, the menu's
        /// backdrop, a capture's, a bench's (each bench would push one of the matches played out
        /// of the newest kept), or a match left before a tick was stepped; one the replay could
        /// not rebuild is recorded and not saved.
        /// </summary>
        private void RecordReplay()
        {
            if (LastReplay != null || _runner == null || Replay != null || InMenu || Rules == null
                || Arguments.Capture.Length != 0 || Arguments.Bench > 0.0
                || _runner.InputLog.LastTick() < _runner.InputLog.FirstTick)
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
            OnlineSession.Forget();
            _ahead?.Finish();
            RecordReplay();
        }

        private void OnDestroy()
        {
            // No bot is left thinking on a worker once the match is let go, and the rest of her
            // shapes stops warming, for nothing.
            _restStopped = true;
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

        /// <summary>
        /// While a bench times the match (BenchRun), each step's parts in milliseconds by name:
        /// the sim's step, its stats, its snapshot, and each of what is told of it (Stepped),
        /// by its type and method. What a slow step was spent on: a frame's "sim steps" were
        /// mostly the sinking's effects (#312). Null otherwise, and nothing is timed.
        /// </summary>
        public static Dictionary<string, List<float>>? StepParts;

        private static readonly System.Diagnostics.Stopwatch PartWatch = new System.Diagnostics.Stopwatch();

        private static void Part(string name)
        {
            if (StepParts == null)
            {
                return;
            }

            if (!StepParts.TryGetValue(name, out List<float>? times))
            {
                times = new List<float>();
                StepParts[name] = times;
            }

            times.Add((float)PartWatch.Elapsed.TotalMilliseconds);
            PartWatch.Restart();
        }

        private void Step()
        {
            TakeRest(Runner!.Tick());
            Previous = Current;
            PartWatch.Restart();
            List<SimEvent> events = Runner!.Step();
            Part("the sim");
            Stats!.Add(events);
            Decide();
            Part("its stats");
            Current = Runner.Snapshot;
            Part("its snapshot");
            Counted?.Invoke(Previous, Current, events);
            Part("what counts it");
            if (Skipping && !Over)
            {
                // Skipped: neither seen nor heard (Skipping).
            }
            else if (Skipping)
            {
                // The tick a skip stops on tells the drawing and the sound once, nothing heard.
                Stepped?.Invoke(Previous, Current, new List<SimEvent>());
            }
            else if (StepParts != null && Stepped != null)
            {
                foreach (Delegate told in Stepped.GetInvocationList())
                {
                    ((Action<Dictionary<string, object>, Dictionary<string, object>, List<SimEvent>>)told)(Previous, Current, events);
                    Part(told.Method.DeclaringType?.Name + "." + told.Method.Name);
                }
            }
            else
            {
                Stepped?.Invoke(Previous, Current, events);
            }

            if (Over)
            {
                Skipping = false;
                RecordReplay();
            }

            int up = LocalUp();
            if (Local != null && up != _localUp)
            {
                Local.TurnFace(_localUp, up);
            }

            _localUp = up;
        }

        /// <summary>
        /// Once a step's events are counted: a match won stops here unless the seat played won it
        /// (the Rust game's ADR 0107) — the winner plays on, its plate up (MatchResults), until it
        /// asks for its results (Finish) or the sim is over. A replay plays its log to its end, and
        /// a capture or a bench plays on as ever, their stations timed on the whole match.
        /// </summary>
        private void Decide()
        {
            if (_finished || Replay != null || Stats == null || !Stats.Ended
                || Arguments.Capture.Length != 0 || Arguments.Bench > 0.0)
            {
                return;
            }

            if (StopsAtItsResult(Stats, LocalSeat))
            {
                _finished = true;
            }
        }

        /// <summary>
        /// Whether a match whose events have counted to stats stops there, played from a seat
        /// (-1 for none): it has its result, and that seat is not its winner (the Rust game's
        /// ADR 0107). The winner plays on (MatchResults.WinDue).
        /// </summary>
        public static bool StopsAtItsResult(MatchStats? stats, int seat)
        {
            return stats != null && stats.Ended && !MatchResults.WinDue(stats, seat);
        }

        /// <summary>Whether the seat played has won the match and plays on past its result (the epilogue).</summary>
        public bool PlaysOn => !Over && Replay == null && MatchResults.WinDue(Stats, LocalSeat);

        /// <summary>
        /// The winner's results asked for as it plays on (the win's plate's Results): nothing more
        /// is stepped, and the match is recorded where play ended.
        /// </summary>
        public void Finish()
        {
            if (!PlaysOn)
            {
                return;
            }

            _finished = true;
            RecordReplay();
        }

        /// <summary>
        /// Steps the match to its result unseen, or back at its pace (the out plate's Skip to
        /// result and Keep watching): only a match played here, not over, the seat played out.
        /// </summary>
        public void Skip(bool skipping)
        {
            Skipping = skipping && Online == null && Replay == null && _runner != null && !Over;
            _accumulator = 0.0;
        }

        /// <summary>A frame of a skip: ticks stepped flat out for SkipSliceMs, the last shown.</summary>
        private void SkipSome()
        {
            int steps = 0;
            _watch.Restart();
            while (!Over && _watch.Elapsed.TotalMilliseconds < SkipSliceMs)
            {
                steps++;
                Step();
            }

            SteppedMs = steps == 0 ? 0f : (float)_watch.Elapsed.TotalMilliseconds;
            Previous = Current;
            Alpha = 0f;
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
        /// The window's focus lost or come back (the Rust game's ADR 0074). The match plays on
        /// (Application.runInBackground, set as the scene wakes): an Alt-Tab neither stops it
        /// nor asks for the pause menu coming back, and nothing pauses for the focus, so no
        /// match begins paused by it. While the focus is away the seat lets go of its keys and
        /// its buttons, its look kept (Away, Look); come back, the pointer is taken again if the
        /// look had it as the focus went, and the seat stays held until the click that brought
        /// the window back is let go, so it is not heard as a shove.
        /// </summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused || !_pointerAtFocus || InMenu || Over || Paused || SettingsMenu.Up || MatchResults.OutHasKeys)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            _clickBack = true;
        }

        /// <summary>
        /// Whether the window is away — the focus gone — for the seat at the keys; never for a
        /// play driver's, whose keys are its own and whose window runs unfocused.
        /// </summary>
        private static bool Away => !Application.isFocused && PlayDriver.Active == null;

        /// <summary>
        /// Whether a mouse button is still down from the click that brought the window back:
        /// the seat is held until it is let go.
        /// </summary>
        private bool HeldForClickBack()
        {
            Mouse mouse = Mouse.current;
            _clickBack = _clickBack && mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
            return _clickBack;
        }

        /// <summary>
        /// The pointer is the look's while it is locked: a click takes it, Escape or Start
        /// pauses the match and gives it back (PauseMenu), and the seat stands still without
        /// it, or while the window is away (OnApplicationFocus); once the match is over it is free.
        /// </summary>
        private void Look()
        {
            if (InMenu || Arguments.Capture.Length != 0)
            {
                return;
            }

            // What the pointer was, kept while the window has the focus: taken again as it comes back.
            if (Application.isFocused)
            {
                _pointerAtFocus = Cursor.lockState == CursorLockMode.Locked;
            }

            // Once the match is over the pointer is the results': free, and no click takes it.
            if (Over)
            {
                Paused = false;
                Cursor.lockState = CursorLockMode.None;
                return;
            }

            if (SettingsMenu.Up)
            {
                // The settings screen has the keys while it is up; the match stays paused under it.
            }
            else if (MatchResults.OutHasKeys || MatchResults.WinHasKeys)
            {
                // The out plate and the win's have the pointer and Escape while they stand; the
                // match plays on.
                Cursor.lockState = CursorLockMode.None;
            }
            else if (PlaysOn && LocalInputSource.PausePressed())
            {
                // Played on past the win, Escape brings its plate back (MatchResults), not the pause.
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

            Local.Held = Paused || Cursor.lockState != CursorLockMode.Locked || Away || HeldForClickBack();
            if (!Local.Held)
            {
                Local.Look(Time.unscaledDeltaTime);
            }
        }
    }
}

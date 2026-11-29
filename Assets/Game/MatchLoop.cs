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
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MatchLoop : MonoBehaviour
    {
        public const string DefaultSeed = "1701";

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

        /// <summary>The one loop; null when the match could not be made (the reasons are logged).</summary>
        public MatchRunner? Runner { get; private set; }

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

        /// <summary>The seed the next match is played on, a rematch's: the choices but the seed, as the Godot game's.</summary>
        private static string? _rematchSeed;

        /// <summary>While set the match stands still between Advance calls: the capture sweep's.</summary>
        public bool Hold { get; set; }

        /// <summary>How long the last frame's ticks took to step, in milliseconds; 0 for a frame that stepped none.</summary>
        public float SteppedMs { get; private set; }

        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private double _accumulator;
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
            MatchChoices chosen = Chosen();
            string dataRoot = Arguments.Data.Length != 0 ? Arguments.Data : DataRoot();
            List<string> problems = new List<string>();
            MatchConfig? config = null;
            if (!File.Exists(Path.Combine(dataRoot, MatchRules.DefaultPath)))
            {
                problems.Add("no match data in " + dataRoot);
            }
            else
            {
                MatchRules rules = MatchRules.Load(dataRoot);
                problems.AddRange(chosen.Problems(rules));
                if (problems.Count == 0)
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

            MatchSim sim = MatchSim.Create(config);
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
            Runner = new MatchRunner(sim, sources);
            Stats = new MatchStats(config.Seats, config.CountdownTicks);
            Current = Runner.Snapshot;
            Previous = Current;
            _localUp = LocalUp();
            Debug.Log(
                "match: " + Fleet.NameOf(config.Ship) + " · seed " + config.MatchSeed + " · " + config.Seats
                + " seats · hit on her " + (sim.Schedule.Hit() is { } hit ? (hit.Side > 0 ? "starboard" : "port") : "no")
                + " side");
        }

        private void Update()
        {
            if (Runner == null)
            {
                return;
            }

            Look();
            if (Hold || Runner.IsOver())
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
            if (_rematchSeed != null)
            {
                chosen = chosen.WithSeed(_rematchSeed);
                _rematchSeed = null;
            }

            return chosen.SeedText.Trim().Length != 0 ? chosen : chosen.WithSeed(DefaultSeed);
        }

        /// <summary>
        /// Plays the match again with the same choices on a fresh seed, as the Godot game's
        /// rematch does: the scene is loaded anew, and the seed chosen here, where a clock may be read.
        /// </summary>
        public void Rematch()
        {
            _rematchSeed = UnityEngine.Random.Range(1, int.MaxValue).ToString();
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        private void Step()
        {
            Previous = Current;
            Stats!.Add(Runner!.Step());
            Current = Runner.Snapshot;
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
        /// The pointer is the look's while it is locked: a click takes it, Escape gives it
        /// back, and the seat stands still without it; once the match is over it is free.
        /// </summary>
        private void Look()
        {
            if (Local == null || Arguments.Capture.Length != 0)
            {
                return;
            }

            // Once the match is over the pointer is the results': free, and no click takes it.
            if (Runner != null && Runner.IsOver())
            {
                Cursor.lockState = CursorLockMode.None;
                return;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
            }

            Local.Held = Cursor.lockState != CursorLockMode.Locked;
            if (!Local.Held)
            {
                Local.Look(Time.unscaledDeltaTime);
            }
        }
    }
}

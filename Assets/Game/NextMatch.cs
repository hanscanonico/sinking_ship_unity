using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The next blank-seed match the menu or the results play (the Godot game's NextMatch and
    /// SinkingBaker, R20): its seed drawn ahead on the choices that shape her sinking — ship,
    /// scenario, hit and pace —, and its sinking baked on a worker thread while the menu or the
    /// results show. A Play with a blank seed takes it, and the sinking made of it so far, the
    /// rest of its choices — seats, tier, goal, bonuses, watching — its own; the match after
    /// draws a seed of its own, so a blank seed is never played twice. Choices aimed at that
    /// shape another sinking drop the one under way, which stops at its next step.
    /// <para>
    /// The bake is the sim's own (MatchConfig.BakeSome), a pure function of its config (D7),
    /// made on choices and rules of its own loaded for it alone, so the worker shares nothing
    /// with the scene's match; the match a Play takes is made from those, sharing that very
    /// sinking (MatchConfig.ShareSinking), only once it is made. Only where and when it runs is
    /// this class's: threads are the presentation's, never the sim's.
    /// </para>
    /// </summary>
    public sealed class NextMatch
    {
        /// <summary>About as many steps as a match's bakes take, for the progress shown (the Godot game's SinkingBaker: SH27's census).</summary>
        public const double TypicalSteps = 1400.0;

        /// <summary>A sinking baked on a worker: the choices, rules and config it is made on, how far on it is, and whether it is to stop.</summary>
        public sealed class Sinking
        {
            public readonly MatchChoices Choices;
            public readonly string DataRoot;

            /// <summary>Made on the worker, read once Done has finished: the choices of its own, its rules and its config; null where the choices have a problem.</summary>
            public MatchChoices? Own { get; private set; }

            public MatchRules? Rules { get; private set; }

            public MatchConfig? Config { get; private set; }

            /// <summary>The bake under way: true once the sinking is made, false where it was stopped or the choices make no match.</summary>
            public Task<bool> Done { get; private set; } = Task.FromResult(false);

            private long _steps;
            private volatile bool _stopping;
            private readonly TaskCompletionSource<MatchConfig?> _configured = new TaskCompletionSource<MatchConfig?>(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>The match made ahead on the choices a Play is looked for on (MakeAhead), and its making; null for none. Under the gate: the menu asks on the main thread, a Play on a worker.</summary>
            private Making? _making;
            private readonly object _gate = new object();

            /// <summary>A match made ahead: the choices it was made on and its making, on a thread below the frames' priority.</summary>
            private sealed class Making
            {
                public readonly MatchChoices Played;
                public readonly Task<(MatchConfig Config, MatchSim Sim, ShapeWarmer.Rest? ToWarm)> Match;

                public Making(MatchChoices played, Task<(MatchConfig Config, MatchSim Sim, ShapeWarmer.Rest? ToWarm)> match)
                {
                    Played = played;
                    Match = match;
                }
            }

            public Sinking(MatchChoices choices, string dataRoot)
            {
                Choices = choices;
                DataRoot = dataRoot;
            }

            /// <summary>The steps its bakes have taken so far.</summary>
            public long Steps => Interlocked.Read(ref _steps);

            /// <summary>
            /// Its config, as soon as it is made on the worker and before her sinking is baked on
            /// it: her ship's layout the match a Play takes of it is played on (Made), that very
            /// object, for her fittings to be dressed ahead on meanwhile (FittingsAhead). Null
            /// where the choices make no match.
            /// </summary>
            public Task<MatchConfig?> Configured => _configured.Task;

            /// <summary>How far on it looks, 0…1: its steps against a match's usual, never back; 1 once made.</summary>
            public double Progress()
            {
                return Done.IsCompleted ? 1.0 : 1.0 - Math.Exp(-Steps / TypicalSteps);
            }

            /// <summary>Its bake set going on a worker thread.</summary>
            public Sinking Start()
            {
                Done = Task.Run(Bake);
                return this;
            }

            /// <summary>Stops the bake at its next step: what choices that sink otherwise do.</summary>
            public void Stop()
            {
                _stopping = true;
            }

            /// <summary>The bake, run here: a step at a time, till made or stopped.</summary>
            public bool Bake()
            {
                // Choices of its own: a copy made with WithSeed shares its ships and sinkings with the
                // choices it was made from, which the scene's own match may hold.
                MatchChoices own = new MatchChoices();
                foreach (KeyValuePair<string, object> field in Choices.Fields())
                {
                    own.Set(field.Key, field.Value);
                }

                own.Fixtures = Choices.Fixtures;
                MatchRules rules = MatchRules.Load(DataRoot);
                if (own.Problems(rules).Count != 0)
                {
                    _configured.TrySetResult(null);
                    return false;
                }

                MatchConfig? config = own.Config(rules);
                if (config == null || config.Problems().Count != 0)
                {
                    _configured.TrySetResult(null);
                    return false;
                }

                Own = own;
                Rules = rules;
                Config = config;
                _configured.TrySetResult(config);
                while (!_stopping)
                {
                    bool made = config.BakeSome(1);
                    Interlocked.Exchange(ref _steps, config.BakeSteps());
                    if (made)
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>
            /// The match played on choices that sink as these do, on this seed: their seats, tier,
            /// goal, bonuses and watching, this very sinking, the shapes her making and her first
            /// minutes ask for built ahead before anything reads her (ShapeWarmer.Ahead), and the
            /// rest of them, her break's, for the loop to warm once her load is done, as it warms
            /// a match it makes itself (ShapeWarmer.Rest; null for none). The one made ahead on
            /// choices that make the same match where there is one (MakeAhead), waited for where
            /// it is still being made; else made here. To be asked once Done is true, and once.
            /// </summary>
            public (MatchConfig Config, MatchSim Sim, ShapeWarmer.Rest? ToWarm) Made(MatchChoices played)
            {
                Making? making;
                lock (_gate)
                {
                    making = _making;
                    _making = null;
                }

                return making != null && SameMatch(making.Played, played) ? making.Match.GetAwaiter().GetResult() : Make(played);
            }

            /// <summary>
            /// Begins making ahead the match a Play on choices makes (Made), on a thread below the
            /// frames' priority, once her sinking is baked: a Titanic's making and the warming of
            /// her first minutes were near two seconds of a Play's load (#312). Nothing where one is
            /// made, or being made, on choices that make the same match; nothing yet where one
            /// being made on others is not done — begun anew once it is, as the menu asks every
            /// frame. The match made ahead and not taken is let go with her sinking. Gives the
            /// making on those choices, null where there is none.
            /// </summary>
            public Task<(MatchConfig Config, MatchSim Sim, ShapeWarmer.Rest? ToWarm)>? MakeAhead(MatchChoices played)
            {
                if (Done.Status != TaskStatus.RanToCompletion || !Done.Result)
                {
                    return null;
                }

                lock (_gate)
                {
                    if (_making != null && SameMatch(_making.Played, played))
                    {
                        return _making.Match;
                    }

                    if (_making != null && !_making.Match.IsCompleted)
                    {
                        return null;
                    }

                    MatchChoices kept = played.WithSeed(played.SeedText);
                    _making = new Making(kept, DrawingWork.Below(() => Make(kept)));
                    return _making.Match;
                }
            }

            /// <summary>
            /// Whether a match is made ahead (MakeAhead), its making done: her drawing is worked out
            /// ahead only then (MatchLoop.DrawNextAhead), never beside her making, which it slowed.
            /// </summary>
            public bool MadeAhead
            {
                get
                {
                    lock (_gate)
                    {
                        return _making != null && _making.Match.IsCompleted;
                    }
                }
            }

            /// <summary>Whether a match is being made ahead (MakeAhead): for the bench's say of the menu's frames.</summary>
            public bool MakingAhead
            {
                get
                {
                    lock (_gate)
                    {
                        return _making != null && !_making.Match.IsCompleted;
                    }
                }
            }

            /// <summary>Whether two choices make the same match of her sinking (Made): every choice alike but the seed, which is hers.</summary>
            public static bool SameMatch(MatchChoices one, MatchChoices other)
            {
                List<KeyValuePair<string, object>> mine = one.Fields();
                List<KeyValuePair<string, object>> theirs = other.Fields();
                for (int at = 0; at < mine.Count; at++)
                {
                    if (mine[at].Key != "seed_text" && !Equals(mine[at].Value, theirs[at].Value))
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>The match Made gives, made here.</summary>
            private (MatchConfig Config, MatchSim Sim, ShapeWarmer.Rest? ToWarm) Make(MatchChoices played)
            {
                MatchChoices choices = Own!.WithSeed(Own.SeedText);
                foreach (KeyValuePair<string, object> field in played.Fields())
                {
                    if (field.Key != "seed_text")
                    {
                        choices.Set(field.Key, field.Value);
                    }
                }

                MatchConfig config = choices.Config(Rules!, Config!.Scenario)!;
                config.ShareSinking(Config);
                MatchSim made = MatchSim.Create(config);
                return (config, made, ShapeWarmer.Ahead(made));
            }
        }

        /// <summary>The sinking drawn ahead, under way or made; null before any is aimed at or once taken.</summary>
        private Sinking? _ahead;

        /// <summary>The choices last aimed at, their seed blank: the sinking ahead's, or none where they make no match.</summary>
        private MatchChoices? _aimed;

        /// <summary>The sinking drawn ahead, for its tests; null for none.</summary>
        public Sinking? Ahead => _ahead;

        /// <summary>
        /// Draws the next match on choices: one drawn ahead on choices that shape another
        /// sinking is dropped, and a seed drawn anew (seed); none drawn while they make no match.
        /// Choices that sink as those aimed at before change nothing, so they may be aimed at
        /// every frame.
        /// </summary>
        public void Aim(MatchChoices choices, MatchRules rules, string dataRoot, Func<string> seed)
        {
            MatchChoices blank = choices.WithSeed(string.Empty);
            if (_aimed != null && blank.SinksAlike(_aimed, rules))
            {
                return;
            }

            Drop();
            _aimed = blank;
            if (blank.Problems(rules).Count == 0)
            {
                _ahead = new Sinking(blank.WithSeed(seed()), dataRoot).Start();
            }
        }

        /// <summary>
        /// The sinking a Play on choices takes: the one drawn ahead when their seed is blank and
        /// they sink as it does — aimed at them first —, else none. Taken, the next match draws
        /// a seed of its own.
        /// </summary>
        public Sinking? Take(MatchChoices choices, MatchRules rules, string dataRoot, Func<string> seed)
        {
            if (choices.SeedText.Trim().Length != 0)
            {
                return null;
            }

            Aim(choices, rules, dataRoot, seed);
            Sinking? taken = _ahead;
            _ahead = null;
            _aimed = null;
            return taken;
        }

        /// <summary>Drops the sinking ahead, its bake stopped.</summary>
        public void Drop()
        {
            _ahead?.Stop();
            _ahead = null;
            _aimed = null;
        }
    }
}

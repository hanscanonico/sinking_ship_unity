using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Every match's hit sinks her (§5b.1, your answer to Q18): the hit a match plays is
    /// chosen before it starts, all from the sinking stream in a fixed order. Draw a hit —
    /// the gash, then the doors that jam and the openings left open, and after the first
    /// hit's, once, the sea's wave height where the scenario has waves; throw it out at once
    /// when the quick check finds her afloat with dry deck to spare and stable; bake the one
    /// that passes — no further than the scenario's bound (sinks_within) — and draw again
    /// while the bake leaves her afloat; at most quick_redraws
    /// thrown out and bakes baked. Then a fixed fallback, drawing nothing: the last hit made
    /// heavier rung by rung — twice as wide and one cell longer each, fore and aft in turn —
    /// until the quick check says she founders, baked once; and last her sure hit, with
    /// every door and porthole shut. This chooses where she is struck and never what
    /// happens after: every draw comes before the accepted bake (D4), so the sinking stays
    /// a pure function of (ship, scenario, seed). An explicit hit bypasses it: baked as
    /// given (Given()), in a still sea, it may leave her afloat.
    /// </summary>
    public static class MustSink
    {
        /// <summary>
        /// Where a timeline's origin (SinkTimeline.Origin) keeps each count of its Choice, and
        /// the hit's moment, start and width and the sea's wave height, each as a 64-bit
        /// float's bits — a still sea's origin ends at the width, so it reads as it did before
        /// there were waves.
        /// </summary>
        public enum Origin
        {
            Draws,
            Thrown,
            Bakes,
            Rung,
            Sure,
            Moment,
            Start,
            Width,
            WaveHeight,
        }

        /// <summary>What was chosen, and how it was come by.</summary>
        public sealed class Choice
        {
            public IcebergHit? Hit;

            /// <summary>
            /// Every wound of a match whose wounds are drawn from causes, its hit first (the Rust
            /// game's ADR 0146); empty for a lone hit — one drawn from bands without causes, an
            /// explicit one, the sure hit.
            /// </summary>
            public List<IcebergHit> Wounds = new List<IcebergHit>();
            public HitDamage? Damage;
            public SinkTimeline? Timeline;

            /// <summary>
            /// Hits drawn, those the quick check threw out, and bakes made, the accepted one's
            /// among them.
            /// </summary>
            public int Draws = 0;
            public int Thrown = 0;
            public int Bakes = 0;

            /// <summary>The fallback's rung that was baked, 0 for none; and whether the sure hit was.</summary>
            public int Rung = 0;
            public bool Sure = false;

            /// <summary>Whether it came baked from the host (Replay): drawn again here, never baked.</summary>
            public bool Received = false;
        }

        /// <summary>
        /// The hit a structure's match under a scenario plays, drawn from
        /// the sinking stream, with the sea's physics: Choosing run straight through.
        /// </summary>
        public static Choice Choose(ShipStructure structure, SinkScenario scenario, SimRng sinkStream, SeaPhysics sea)
        {
            Choosing choosing = new Choosing(structure, scenario, sinkStream, sea);
            choosing.Work(SinkBake.EveryStep);
            return choosing.Choice()!;
        }

        /// <summary>
        /// Whether a match plays a bake that ends some way: she is gone within the cap, or —
        /// a coast scenario's wreck — rests on the bottom with part of her dry, where the match
        /// goes on until one seat is left (Q21). Afloat — upright, or upside down on air still
        /// leaking at the cap — it draws again.
        /// </summary>
        public static bool Played(SinkTimeline.TimelineEnd end)
        {
            return end == SinkTimeline.TimelineEnd.Gone || end == SinkTimeline.TimelineEnd.Aground;
        }

        /// <summary>
        /// A scenario's explicit hit on a structure, baked as given under
        /// the sea: past the rule, so it may leave her afloat.
        /// </summary>
        public static Choice Given(ShipStructure structure, SinkScenario scenario, SeaPhysics sea)
        {
            Choosing choosing = new Choosing(structure, scenario, null, sea);
            choosing.Work(SinkBake.EveryStep);
            return choosing.Choice()!;
        }

        /// <summary>
        /// The Choice a timeline — baked by the host, with its origin — was baked from,
        /// drawn again here from the sinking stream as the host drew it, but never baked or
        /// quick-checked: the hits it drew, then the fallback's rungs or the sure hit as the
        /// origin says, the doors and openings with them — an explicit hit as given, its bake
        /// counted as the origin counts it. Null when the hit drawn is not the one the origin
        /// names: a client that cannot draw the host's hit does not play its timeline (D4, D11).
        /// </summary>
        public static Choice? Replay(
            ShipStructure structure, SinkScenario scenario, SimRng sinkStream, SinkTimeline timeline)
        {
            Choice choice = new Choice();
            choice.Timeline = timeline;
            choice.Received = true;
            HitBands bands = scenario.Hit != null ? scenario.Hit : new HitBands();
            long[] origin = timeline.Origin;
            if (scenario.ExplicitHit != null)
            {
                choice.Hit = scenario.ExplicitHit;
                choice.Damage = HitMapper.MapExplicit(choice.Hit, structure, bands);
                if (origin.Length > (int)Origin.Bakes)
                {
                    choice.Bakes = (int)origin[(int)Origin.Bakes];
                }

                return choice;
            }

            if (origin.Length < (int)Origin.WaveHeight || origin[(int)Origin.Draws] < 1)
            {
                return null;
            }

            double waveHeight = 0.0;
            for (long draw = 0; draw < origin[(int)Origin.Draws]; draw++)
            {
                Drawn(bands, structure, sinkStream, out choice.Hit, out choice.Wounds, out choice.Damage);
                if (draw == 0)
                {
                    waveHeight = scenario.DrawWaveHeight(sinkStream);
                }
            }

            choice.Draws = (int)origin[(int)Origin.Draws];
            choice.Thrown = (int)origin[(int)Origin.Thrown];
            choice.Bakes = (int)origin[(int)Origin.Bakes];
            choice.Rung = (int)origin[(int)Origin.Rung];
            choice.Sure = origin[(int)Origin.Sure] == 1;
            IcebergHit drawn = choice.Hit!;
            if (choice.Sure)
            {
                choice.Hit = structure.SureHit!.Copy();
                choice.Hit.Moment = drawn.Moment;
                choice.Damage = HitMapper.MapExplicit(choice.Hit, structure, bands);
                choice.Wounds = new List<IcebergHit>();
            }
            else if (choice.Rung > 0)
            {
                IcebergHit weighted = drawn;
                for (int rung = 1; rung < choice.Rung + 1; rung++)
                {
                    weighted = Heavier(weighted, structure, rung);
                }

                weighted.Jammed = new List<string>(choice.Damage!.Jammed);
                weighted.LeftOpen = new List<string>(choice.Damage.LeftOpen);
                choice.Hit = weighted;
                choice.Wounds = WithFirst(choice.Wounds, weighted);
                choice.Damage = Mapped(weighted, choice.Wounds, structure, bands);
            }

            choice.Damage!.WaveHeight = waveHeight;
            long[] bits = HitBits(choice);
            if (origin.Length - (int)Origin.Moment != bits.Length)
            {
                return null;
            }

            for (int index = 0; index < bits.Length; index++)
            {
                if (origin[(int)Origin.Moment + index] != bits[index])
                {
                    return null;
                }
            }

            return choice;
        }

        /// <summary>
        /// A choice's counts, its hit's moment, start and width and its sea's wave
        /// height, as a timeline's origin keeps them.
        /// </summary>
        public static long[] OriginOf(Choice choice)
        {
            List<long> origin = new List<long>
            {
                choice.Draws, choice.Thrown, choice.Bakes, choice.Rung, choice.Sure ? 1 : 0,
            };
            origin.AddRange(HitBits(choice));
            return origin.ToArray();
        }

        /// <summary>
        /// A choice's hit's moment, start and width, then its sea's wave height but for a
        /// still sea's, then each wound's after the first start and width (the Rust game's ADR
        /// 0146), as 64-bit floats' bits.
        /// </summary>
        private static long[] HitBits(Choice choice)
        {
            IcebergHit hit = choice.Hit!;
            List<long> numbers = new List<long>
            {
                BitConverter.DoubleToInt64Bits(hit.Moment),
                BitConverter.DoubleToInt64Bits(hit.StartX),
                BitConverter.DoubleToInt64Bits(hit.Width),
            };
            if (choice.Damage!.WaveHeight != 0.0)
            {
                numbers.Add(BitConverter.DoubleToInt64Bits(choice.Damage.WaveHeight));
            }

            for (int wound = 1; wound < choice.Wounds.Count; wound++)
            {
                numbers.Add(BitConverter.DoubleToInt64Bits(choice.Wounds[wound].StartX));
                numbers.Add(BitConverter.DoubleToInt64Bits(choice.Wounds[wound].Width));
            }

            return numbers.ToArray();
        }

        /// <summary>
        /// A match's hit drawn from some bands, every wound with it — the hit first — and their
        /// damage, off the sinking stream: from bands with causes their wounds (the Rust game's
        /// ADR 0146), mapped together; from bands without, one hit as before, with no wounds.
        /// </summary>
        public static void Drawn(
            HitBands bands, ShipStructure structure, SimRng sinkStream,
            out IcebergHit hit, out List<IcebergHit> wounds, out HitDamage damage)
        {
            if (bands.Causes.Count == 0)
            {
                hit = IcebergHit.Draw(bands, sinkStream);
                wounds = new List<IcebergHit>();
                damage = HitMapper.Map(hit, structure, bands, sinkStream);
                return;
            }

            wounds = IcebergHit.DrawWounds(bands, sinkStream);
            damage = HitMapper.MapWounds(wounds, structure, bands, sinkStream);
            hit = wounds[0];
        }

        /// <summary>A match's wounds with another first: a rung of the fallback's heavier hit in its drawn hit's place.</summary>
        private static List<IcebergHit> WithFirst(List<IcebergHit> wounds, IcebergHit first)
        {
            List<IcebergHit> weighted = new List<IcebergHit>(wounds);
            if (weighted.Count != 0)
            {
                weighted[0] = first;
            }

            return weighted;
        }

        /// <summary>The damage of a hit and its wounds, drawing nothing: the wounds' together, or the lone hit's.</summary>
        private static HitDamage Mapped(IcebergHit hit, List<IcebergHit> wounds, ShipStructure structure, HitBands bands)
        {
            if (wounds.Count == 0)
            {
                return HitMapper.MapExplicit(hit, structure, bands);
            }

            return HitMapper.MapWounds(wounds, structure, bands, null);
        }

        /// <summary>
        /// The must-sink rule's bakes, one after another or side by side (R20). The rule bakes
        /// hits in a fixed order: draw a hit; throw it out when the quick check finds her afloat;
        /// bake the one that passes, and draw again while the bake leaves her afloat, within
        /// quick_redraws and bakes; then the fallback's rungs, the first the quick check
        /// founders on baked; then the sure hit, with every door and porthole shut. An explicit
        /// hit is baked once, as given. It takes the first of its bakes that is played.
        /// <para>
        /// How a bake ends never changes what the rule draws, only whether it draws again: so
        /// each of its bakes is made before the one before it has ended (Next), as the rule makes
        /// it were every bake before it to leave her afloat, run to its end wherever its caller
        /// runs it — on a worker, beside the others — and weighed in the rule's order once it is
        /// handed back (Baked). Work() runs them one after another, as many of their steps as it
        /// is given, so a scene can spread the rule across frames, and Choose() runs it straight
        /// through. Every way, the same draws, the same bakes and the same choice, to the bit: a
        /// bake is a pure function of its hit, and its bakes share only what none of them
        /// changes. The rule itself is asked of one thread at a time.
        /// </para>
        /// </summary>
        public sealed class Choosing
        {
            /// <summary>Where the rule's next bake comes from: a given hit, draws, the fallback's rungs, the sure hit; or none is left.</summary>
            private enum Source
            {
                Given,
                Drawing,
                Rungs,
                Sure,
                Out,
            }

            private readonly ShipStructure _structure;
            private readonly SinkScenario _scenario;
            private readonly SimRng? _stream;
            private readonly SeaPhysics _sea;
            private readonly HitBands _bands;
            private readonly LevelHull _hull;
            private readonly ShipMotion? _motion;
            private Source _source = Source.Drawing;

            /// <summary>
            /// The rule as it stands were every bake made so far to leave her afloat: the hits
            /// drawn, those the quick check threw out and those baked; the last drawn and its
            /// damage, which the fallback makes heavier and the sure hit takes its moment from;
            /// the fallback's rung and the hit it has made of it; whether a rung was baked.
            /// </summary>
            private int _draws = 0;
            private int _thrown = 0;
            private int _baked = 0;
            private IcebergHit? _lastHit;
            private List<IcebergHit> _lastWounds = new List<IcebergHit>();
            private HitDamage? _lastDamage;
            private int _rung = 0;
            private IcebergHit? _weighted;
            private bool _rungBaked = false;

            /// <summary>
            /// The sea's wave height, drawn after the first hit's draws: every hit's damage is
            /// struck in it.
            /// </summary>
            private double _waveHeight = 0.0;

            /// <summary>
            /// Its bakes made so far, in its order, and how many of them it has weighed; whether
            /// one handed back is one it takes, so that none after it is made; the one Work()
            /// runs; what it chose, once it has.
            /// </summary>
            private readonly List<Bake> _bakes = new List<Bake>();
            private int _weighed = 0;
            private bool _taking = false;
            private Bake? _working;
            private Choice? _chosen;

            /// <summary>The steps its bakes have taken so far: Work's, and those of the bakes handed back.</summary>
            private long _steps = 0;

            /// <summary>
            /// The rule for a structure under a scenario, drawing from
            /// the sinking stream — none for an explicit hit — with the sea's physics.
            /// </summary>
            public Choosing(ShipStructure structure, SinkScenario scenario, SimRng? sinkStream, SeaPhysics sea)
            {
                _structure = structure;
                _scenario = scenario;
                _stream = sinkStream;
                _sea = sea;
                _bands = scenario.Hit != null ? scenario.Hit : new HitBands();
                _hull = new LevelHull(structure.Sections);
                if (scenario.ExplicitHit != null)
                {
                    _source = Source.Given;
                    return;
                }

                double own = structure.TotalMass() / sea.SeaDensity;
                _motion = new ShipMotion(structure, sea, _hull.HeightOf(own));
            }

            /// <summary>
            /// Goes on for up to so many of its bakes' steps, one bake after another — first any
            /// made before and not handed back, from where it was left; whether it is done.
            /// </summary>
            public bool Work(long steps)
            {
                long left = steps;
                while (_chosen == null && left > 0)
                {
                    _working ??= Unfinished() ?? Next();
                    if (_working == null)
                    {
                        break;
                    }

                    int before = _working.Steps();
                    _working.Run(left);
                    left -= _working.Steps() - before;
                    _steps += _working.Steps() - before;
                    if (!_working.IsDone())
                    {
                        break;
                    }

                    Bake done = _working;
                    _working = null;
                    Weigh(done);
                }

                return _chosen != null;
            }

            public bool IsDone()
            {
                return _chosen != null;
            }

            /// <summary>The steps its bakes have taken so far.</summary>
            public long Steps()
            {
                return _steps;
            }

            /// <summary>What it chose, once done; null before.</summary>
            public Choice? Choice()
            {
                return _chosen;
            }

            /// <summary>
            /// The rule's next bake, to be run to its end and handed back (Baked): the next hit it
            /// bakes were every bake before it to leave her afloat. Null once it has chosen, once
            /// a bake handed back is one it takes — it never takes one after that —, or once its
            /// last bake is made.
            /// </summary>
            public Bake? Next()
            {
                while (_chosen == null && !_taking)
                {
                    switch (_source)
                    {
                        case Source.Given:
                            _source = Source.Out;
                            return GivenBake();
                        case Source.Drawing:
                            Bake? drawn = Draw();
                            if (drawn != null)
                            {
                                return drawn;
                            }

                            break;
                        case Source.Rungs:
                            Bake? rung = NextRung();
                            if (rung != null)
                            {
                                return rung;
                            }

                            break;
                        case Source.Sure:
                            _source = Source.Out;
                            return SureBake();
                        default:
                            return null;
                    }
                }

                return null;
            }

            /// <summary>
            /// A bake Next() made, run to its end, handed back in any order: weighed once every
            /// bake before it has been — the first played, or the last, chosen. One not over is
            /// left for Work() to run on from where it stands.
            /// </summary>
            public void Baked(Bake bake)
            {
                if (_chosen != null || bake.Back || !bake.IsDone())
                {
                    return;
                }

                _steps += bake.Steps();
                Weigh(bake);
            }

            /// <summary>The first bake made and not handed back, for Work() to run on: null for none.</summary>
            private Bake? Unfinished()
            {
                for (int at = _weighed; at < _bakes.Count; at++)
                {
                    if (!_bakes[at].Back)
                    {
                        return _bakes[at];
                    }
                }

                return null;
            }

            /// <summary>
            /// Takes a bake back — one that leaves her afloat lets its states go at once, the rule
            /// needing nothing more of it — and weighs every bake in the rule's order while the
            /// next is back: the first played, or the last whatever it leaves, is chosen.
            /// </summary>
            private void Weigh(Bake bake)
            {
                bake.Back = true;
                // A drawn hit gone sooner than the scenario's least is drawn again, as one too slow is (the Rust game's ADR 0146).
                bool tooFast = bake.End() == SinkTimeline.TimelineEnd.Gone && bake.GoneAt() < _scenario.SinksAfter;
                bake.Taken = bake.Last || (Played(bake.End()) && !tooFast);
                if (bake.Taken)
                {
                    _taking = true;
                }
                else
                {
                    bake.Drop();
                }

                while (_chosen == null && _weighed < _bakes.Count && _bakes[_weighed].Back)
                {
                    Bake next = _bakes[_weighed];
                    if (next.Taken)
                    {
                        Finish(next);
                        return;
                    }

                    _weighed += 1;
                }
            }

            /// <summary>The scenario's explicit hit, made as given and baked to its cap: taken whatever it leaves.</summary>
            private Bake GivenBake()
            {
                Choice given = new Choice();
                given.Hit = _scenario.ExplicitHit;
                given.Damage = HitMapper.MapExplicit(given.Hit!, _structure, _bands);
                given.Bakes = 1;
                return Made(given, _scenario.BakeCap, true);
            }

            /// <summary>
            /// Draws a hit: thrown out at once where the quick check finds her afloat — on to the
            /// fallback once quick_redraws are — else baked, the fallback next once bakes are.
            /// </summary>
            private Bake? Draw()
            {
                Drawn(_bands, _structure, _stream!, out IcebergHit hit, out List<IcebergHit> wounds, out HitDamage damage);
                if (_draws == 0)
                {
                    _waveHeight = _scenario.DrawWaveHeight(_stream!);
                }

                damage.WaveHeight = _waveHeight;
                _draws += 1;
                _lastHit = hit;
                _lastWounds = wounds;
                _lastDamage = damage;
                double spare = _scenario.SpareDeck;
                double failing = _scenario.QuickFailing;
                if (Founders(_structure, damage, _hull, _sea, spare, failing, _motion))
                {
                    _baked += 1;
                    Choice drawn = new Choice();
                    drawn.Hit = hit;
                    drawn.Wounds = wounds;
                    drawn.Damage = damage;
                    drawn.Draws = _draws;
                    drawn.Thrown = _thrown;
                    drawn.Bakes = _baked;
                    if (_baked >= _scenario.Bakes)
                    {
                        ToRungs();
                    }

                    return Made(drawn, Bound(), false);
                }

                _thrown += 1;
                if (_thrown >= _scenario.QuickRedraws)
                {
                    ToRungs();
                }

                return null;
            }

            private void ToRungs()
            {
                _weighted = _lastHit;
                _rung = 0;
                _source = Source.Rungs;
            }

            /// <summary>
            /// The next rung heavier, baked once the quick check says she founders on it — the
            /// sure hit after it; past the last rung, the sure hit.
            /// </summary>
            private Bake? NextRung()
            {
                while (_rung < _scenario.Rungs)
                {
                    _rung += 1;
                    _weighted = Heavier(_weighted!, _structure, _rung);
                    _weighted.Jammed = new List<string>(_lastDamage!.Jammed);
                    _weighted.LeftOpen = new List<string>(_lastDamage.LeftOpen);
                    List<IcebergHit> wounds = WithFirst(_lastWounds, _weighted);
                    HitDamage damage = Mapped(_weighted, wounds, _structure, _bands);
                    damage.WaveHeight = _waveHeight;
                    double spare = _scenario.SpareDeck;
                    double failing = _scenario.QuickFailing;
                    if (Founders(_structure, damage, _hull, _sea, spare, failing, _motion))
                    {
                        _rungBaked = true;
                        _source = Source.Sure;
                        Choice tried = new Choice();
                        tried.Hit = _weighted;
                        tried.Wounds = wounds;
                        tried.Damage = damage;
                        tried.Draws = _draws;
                        tried.Thrown = _thrown;
                        tried.Bakes = _baked + 1;
                        tried.Rung = _rung;
                        return Made(tried, Bound(), false);
                    }
                }

                _source = Source.Sure;
                return null;
            }

            /// <summary>Her sure hit, with every door and porthole shut, struck at the last hit's moment: taken whatever it leaves.</summary>
            private Bake SureBake()
            {
                Choice sure = new Choice();
                sure.Hit = _structure.SureHit!.Copy();
                sure.Hit.Moment = _lastHit!.Moment;
                sure.Damage = HitMapper.MapExplicit(sure.Hit, _structure, _bands);
                sure.Damage.WaveHeight = _waveHeight;
                sure.Draws = _draws;
                sure.Thrown = _thrown;
                sure.Bakes = 1 + _baked + (_rungBaked ? 1 : 0);
                sure.Sure = true;
                return Made(sure, _scenario.BakeCap, true);
            }

            /// <summary>A bake of a choice's damage to a cap, in the scenario's sea depth, made the rule's next.</summary>
            private Bake Made(Choice choice, double cap, bool last)
            {
                choice.Damage!.SeaDepth = _scenario.SeaDepth;
                Bake bake = new Bake(_structure, _sea, cap, choice, last);
                _bakes.Add(bake);
                return bake;
            }

            /// <summary>
            /// How far a drawn hit, or a rung of the fallback, is baked: the scenario's bound
            /// (sinks_within), never past its cap.
            /// </summary>
            private double Bound()
            {
                double within = _scenario.SinksWithin;
                return within > 0.0 ? SimMath.Min(within, _scenario.BakeCap) : _scenario.BakeCap;
            }

            /// <summary>
            /// Ends the rule on a bake: its choice, its timeline — compacted only now, for the one
            /// bake kept — stamped with how it was come by. Every other bake is let go.
            /// </summary>
            private void Finish(Bake bake)
            {
                Choice chosen = bake.Choice;
                chosen.Timeline = bake.Timeline();
                chosen.Timeline.Origin = OriginOf(chosen);
                _chosen = chosen;
                _working = null;
                _bakes.Clear();
                _source = Source.Out;
            }
        }

        /// <summary>
        /// One of the must-sink rule's bakes (Choosing.Next): a hit's sinking, made at its first
        /// step and run to its end wherever its caller runs it — a slice of steps at a time, on
        /// one thread at a time —, and what the rule chooses if it takes it.
        /// </summary>
        public sealed class Bake
        {
            private readonly ShipStructure _structure;
            private readonly SeaPhysics _sea;
            private readonly double _cap;
            private SinkBake? _bake;

            /// <summary>What the rule chooses if it takes this bake: its hit, its damage, how it came by them.</summary>
            internal readonly Choice Choice;

            /// <summary>Whether the rule takes it whatever it leaves: the sure hit, or a given one.</summary>
            internal readonly bool Last;

            /// <summary>
            /// Whether it is back with the rule, run to its end — handed back (Choosing.Baked) or
            /// ended under Work() —, and whether the rule takes it if every bake before it leaves
            /// her afloat: played, or the last.
            /// </summary>
            internal bool Back;
            internal bool Taken;

            internal Bake(ShipStructure structure, SeaPhysics sea, double cap, Choice choice, bool last)
            {
                _structure = structure;
                _sea = sea;
                _cap = cap;
                Choice = choice;
                Last = last;
            }

            /// <summary>Runs it on by up to so many steps, made at the first; whether it is over.</summary>
            public bool Run(long steps)
            {
                _bake ??= SinkBake.Of(_structure, Choice.Damage!, _sea, _cap);
                _bake.Run(steps);
                return _bake.IsDone();
            }

            public bool IsDone()
            {
                return _bake != null && _bake.IsDone();
            }

            /// <summary>The steps it has taken so far.</summary>
            public int Steps()
            {
                return _bake != null ? _bake.Steps() : 0;
            }

            /// <summary>How it ended: to be asked once it has.</summary>
            internal SinkTimeline.TimelineEnd End()
            {
                return _bake!.End();
            }

            /// <summary>The physics second she was gone at: to be asked once it has ended, gone.</summary>
            internal double GoneAt()
            {
                return _bake!.GoneAt();
            }

            /// <summary>Its timeline, compacted: to be asked once it has ended.</summary>
            internal SinkTimeline Timeline()
            {
                return _bake!.Timeline();
            }

            /// <summary>Lets its states go: the rule needs nothing more of a bake that left her afloat.</summary>
            internal void Drop()
            {
                _bake = null;
            }
        }

        /// <summary>
        /// The quick check (§5b.1), without the bake: whether, with every cell the gash opens
        /// flooded to the sea and then each cell that would overflow from those in turn — over
        /// the bottom of any opening left open, from a flooded cell or the sea — she founders:
        /// no level of the sea holds her, or she floats with less than some spare of dry
        /// main deck, or unstable (GM, less what her loose water costs, not above 0). With the
        /// attitude stage on she floats trimmed and listed by where that water sits — the trim
        /// and list her lift's stiffness (ShipMotion) gives the turn the water
        /// puts on her, to first order — and each opening and her deck's corners are judged at
        /// that attitude. With the failures stage on (SH31) a shut door, hatch, porthole or
        /// window that can fail, and every panel of her watertight walls, passes water once it
        /// stands under a share of the least head it leaks or gives way at
        /// (SinkFailures), as the physics would let it through. A leak — a limber hole, a hold's
        /// side wall — floods its cell over hours where the rest floods in minutes: the water
        /// spreads first by every other way, then by the leaks too, and she is judged at every
        /// state it passes through — listed toward her gash while the far side waits on its leak,
        /// as much as at the end. Only a hit she floats on, stable, with deck to spare at every
        /// one of them is ever thrown out: the bake would leave her afloat too.
        /// </summary>
        public static bool Founders(
            ShipStructure structure,
            HitDamage damage,
            LevelHull hull,
            SeaPhysics sea,
            double spare,
            double failing,
            ShipMotion? motion = null)
        {
            if (sea.Attitude && motion == null)
            {
                motion = new ShipMotion(structure, sea, hull.HeightOf(Own(structure, sea)));
            }

            int count = structure.Cells.Count;
            byte[] flooded = new byte[count];
            foreach (ShipOpening opening in damage.Openings)
            {
                flooded[structure.CellNamed(opening.Joins[0])] = 1;
            }

            List<Way> ways = Ways(structure, damage, sea.Failures ? failing : 0.0);
            double own = Own(structure, sea);
            double[] tilt = { 0.0, 0.0, 0.0 };
            for (int pass = 0; pass < 2; pass++)
            {
                bool leaks = pass == 1;
                bool changed = true;
                while (changed)
                {
                    double level = Level(structure, sea, hull, flooded, own);
                    if (double.IsInfinity(level))
                    {
                        return true;
                    }

                    if (motion != null)
                    {
                        tilt = Tilt(structure, sea, motion, flooded, level);
                    }

                    if (Short(structure, sea, flooded, level, tilt, motion, spare))
                    {
                        return true;
                    }

                    changed = false;
                    foreach (Way way in ways)
                    {
                        if ((way.Leak && !leaks) || Clearance(way.Corners, tilt, motion, level) >= -way.Under)
                        {
                            continue;
                        }

                        int first = way.First;
                        int second = way.Second;
                        bool firstWet = first == SinkStepper.Outside || flooded[first] == 1;
                        bool secondWet = second == SinkStepper.Outside || flooded[second] == 1;
                        if (firstWet != secondWet)
                        {
                            flooded[firstWet ? second : first] = 1;
                            changed = true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Whether she founders floating with every flooded cell flooded to the sea at
        /// a level, turned by a tilt (Tilt): less than some spare of her main
        /// deck dry, or unstable.
        /// </summary>
        private static bool Short(
            ShipStructure structure,
            SeaPhysics sea,
            byte[] flooded,
            double level,
            double[] tilt,
            ShipMotion? motion,
            double spare)
        {
            foreach (FloodCell cell in structure.Cells)
            {
                if (cell.High.Y != SinkTimeline.MainDeck)
                {
                    continue;
                }

                for (int corner = 0; corner < 4; corner++)
                {
                    double x = (corner & 1) == 0 ? cell.Low.X : cell.High.X;
                    double z = (corner & 2) == 0 ? cell.Low.Z : cell.High.Z;
                    double[] deck = { x, cell.High.Y, z, x, cell.High.Y, z };
                    if (Clearance(deck, tilt, motion, level) < spare)
                    {
                        return true;
                    }
                }
            }

            if (level > -spare)
            {
                return true;
            }

            return Stability(structure, sea, flooded, level) <= 0.0;
        }

        /// <summary>Her own weight as a volume of sea.</summary>
        private static double Own(ShipStructure structure, SeaPhysics sea)
        {
            return structure.TotalMass() / sea.SeaDensity;
        }

        /// <summary>
        /// How far the lowest of some corners — the least and greatest corners of a
        /// rectangle, x, y, z each — stands over the sea at a level, turned by
        /// a tilt (Tilt) about her centre of mass; level without a motion.
        /// </summary>
        private static double Clearance(double[] corners, double[] tilt, ShipMotion? motion, double level)
        {
            if (motion == null)
            {
                return corners[1] - level;
            }

            double[] centre = motion.Centre();
            double lowest = double.PositiveInfinity;
            for (int corner = 0; corner < 4; corner++)
            {
                double x = corners[(corner & 1) == 0 ? 0 : 3] - centre[0];
                double z = corners[(corner & 2) == 0 ? 2 : 5] - centre[2];
                lowest = SimMath.Min(lowest, corners[1] + (tilt[1] * x) - (tilt[2] * z));
            }

            return lowest + tilt[0] - level;
        }

        /// <summary>
        /// The rise, pitch — bow up — and roll — starboard down — in radians, by which she
        /// floats with every flooded cell flooded to the sea standing a level up
        /// her: her lift less those cells' water and less their surfaces, its push on her and
        /// its stiffness (ShipMotion) solved once — to first order, since she floats level
        /// when nothing is flooded.
        /// </summary>
        private static double[] Tilt(
            ShipStructure structure, SeaPhysics sea, ShipMotion motion, byte[] flooded, double level)
        {
            double[] upright = Attitude.Level();
            double[] lift = motion.LiftUnder(upright, level);
            double[] centre = motion.Centre();
            double volume = lift[(int)ShipMotion.Lift.Volume];
            double[] moment =
            {
                volume * lift[(int)ShipMotion.Lift.X],
                volume * lift[(int)ShipMotion.Lift.Y],
                volume * lift[(int)ShipMotion.Lift.Z],
            };
            for (int index = 0; index < flooded.Length; index++)
            {
                if (flooded[index] == 0)
                {
                    continue;
                }

                FloodCell cell = structure.Cells[index];
                double water = Water(cell, sea, level);
                if (water <= 0.0)
                {
                    continue;
                }

                double top = SimMath.Min(level, cell.High.Y);
                volume -= water;
                moment[0] -= water * (cell.Low.X + cell.High.X) * 0.5;
                moment[1] -= water * (cell.Low.Y + top) * 0.5;
                moment[2] -= water * (cell.Low.Z + cell.High.Z) * 0.5;
                if (level >= cell.High.Y)
                {
                    continue;
                }

                // Its surface is no longer her waterplane: the sea's, not hers.
                double share = cell.PermeabilityIn(sea) * cell.Shape;
                double x0 = cell.Low.X - centre[0];
                double x1 = cell.High.X - centre[0];
                double z0 = cell.Low.Z - centre[2];
                double z1 = cell.High.Z - centre[2];
                double plan = (x1 - x0) * (z1 - z0) * share;
                lift[(int)ShipMotion.Lift.Area] -= plan;
                lift[(int)ShipMotion.Lift.Ahead] -= plan * (x0 + x1) * 0.5;
                lift[(int)ShipMotion.Lift.Abeam] -= plan * (z0 + z1) * 0.5;
                lift[(int)ShipMotion.Lift.AheadAhead] -= plan * ((x0 * x0) + (x0 * x1) + (x1 * x1)) / 3.0;
                lift[(int)ShipMotion.Lift.AheadAbeam] -= plan * (x0 + x1) * (z0 + z1) * 0.25;
                lift[(int)ShipMotion.Lift.AbeamAbeam] -= plan * ((z0 * z0) + (z0 * z1) + (z1 * z1)) / 3.0;
            }

            lift[(int)ShipMotion.Lift.Volume] = volume;
            for (int axis = 0; axis < 3; axis++)
            {
                lift[(int)ShipMotion.Lift.X + axis] = moment[axis] / volume;
            }

            return motion.RestTurn(upright, lift);
        }

        /// <summary>
        /// Every opening of a structure water can pass after some damage: its two
        /// sides — a cell, or SinkStepper.Outside — its least and greatest corners, the depth
        /// of water over its foot it passes under — none for one open — and whether it is a leak.
        /// A door the ship shuts is shut, but one that jammed; while failing is over 0, a
        /// shut one and her walls' panels pass under that share of the least head each leaks or
        /// gives way at.
        /// </summary>
        private static List<Way> Ways(ShipStructure structure, HitDamage damage, double failing)
        {
            List<Way> ways = new List<Way>();
            List<ShipOpening> openings = new List<ShipOpening>(structure.Openings);
            openings.AddRange(damage.Openings);
            if (failing > 0.0)
            {
                openings.AddRange(SinkFailures.Panels(structure));
            }

            foreach (ShipOpening opening in openings)
            {
                bool shut = opening.Starts == ShipOpening.OpeningStart.Shut && !damage.LeftOpen.Contains(opening.Name);
                shut = shut || (opening.ShutsAtHit && !damage.Jammed.Contains(opening.Name));
                double under = 0.0;
                if (shut)
                {
                    double kept = SinkFailures.KeptShare(structure, damage, opening);
                    under = opening.CollapseHead > 0.0 ? opening.CollapseHead * kept : double.PositiveInfinity;
                    bool hinged = opening.OpensToward.Length != 0;
                    if (opening.LeakHead > 0.0 && (opening.LeakArea > 0.0 || hinged))
                    {
                        under = SimMath.Min(under, opening.LeakHead);
                    }

                    if (failing <= 0.0 || double.IsInfinity(under))
                    {
                        continue;
                    }

                    under *= failing;
                }

                int[] sides = new int[opening.Joins.Count];
                for (int place = 0; place < sides.Length; place++)
                {
                    int cell = structure.CellNamed(opening.Joins[place]);
                    sides[place] = cell != -1 ? cell : SinkStepper.Outside;
                }

                Vec3 half = opening.Size * 0.5;
                double[] corners =
                {
                    opening.Centre.X - half.X,
                    opening.Centre.Y - half.Y,
                    opening.Centre.Z - half.Z,
                    opening.Centre.X + half.X,
                    opening.Centre.Y + half.Y,
                    opening.Centre.Z + half.Z,
                };
                ways.Add(new Way(sides[0], sides[1], corners, under, opening.Kind == ShipOpening.OpeningKind.Leak));
            }

            return ways;
        }

        /// <summary>
        /// The level sea at which she floats with every flooded cell flooded to it, or
        /// infinity where none holds her: her lift less the water in those cells is her own weight
        /// as sea.
        /// </summary>
        private static double Level(ShipStructure structure, SeaPhysics sea, LevelHull hull, byte[] flooded, double own)
        {
            double low = hull.Bottom();
            double high = hull.Top();
            if (Spare(structure, sea, hull, flooded, own, high) < 0.0)
            {
                return double.PositiveInfinity;
            }

            for (int step = 0; step < Hydrostatics.SolveSteps; step++)
            {
                double middle = (low + high) * 0.5;
                if (Spare(structure, sea, hull, flooded, own, middle) < 0.0)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return high;
        }

        /// <summary>
        /// Her lift past her weight with the sea at a height and every flooded
        /// cell flooded to it, as m³ of sea.
        /// </summary>
        private static double Spare(
            ShipStructure structure, SeaPhysics sea, LevelHull hull, byte[] flooded, double own, double height)
        {
            double spare = hull.Volume(height) - own;
            for (int cell = 0; cell < flooded.Length; cell++)
            {
                if (flooded[cell] == 1)
                {
                    spare -= Water(structure.Cells[cell], sea, height);
                }
            }

            return spare;
        }

        /// <summary>The water a cell holds flooded to a height, in m³.</summary>
        private static double Water(FloodCell cell, SeaPhysics sea, double height)
        {
            double depth = SimMath.Clamp(height - cell.Low.Y, 0.0, cell.High.Y - cell.Low.Y);
            double plan = (cell.High.X - cell.Low.X) * (cell.High.Z - cell.Low.Z);
            return plan * cell.PermeabilityIn(sea) * cell.Shape * depth;
        }

        /// <summary>
        /// Her GM afloat at the sea's height with every flooded cell flooded to
        /// it — its water as weight at its middle — less what its loose water costs her: each
        /// partly filled cell's surface turning with her (its breadth cubed by its length over
        /// twelve) over her displacement.
        /// </summary>
        private static double Stability(ShipStructure structure, SeaPhysics sea, byte[] flooded, double height)
        {
            double displaced = structure.TotalMass() / sea.SeaDensity;
            double[] centre = structure.MassCentre();
            for (int axis = 0; axis < 3; axis++)
            {
                centre[axis] *= displaced;
            }

            double loose = 0.0;
            for (int index = 0; index < flooded.Length; index++)
            {
                if (flooded[index] == 0)
                {
                    continue;
                }

                FloodCell cell = structure.Cells[index];
                double water = Water(cell, sea, height);
                if (water <= 0.0)
                {
                    continue;
                }

                double top = SimMath.Min(height, cell.High.Y);
                centre[0] += water * (cell.Low.X + cell.High.X) * 0.5;
                centre[1] += water * (cell.Low.Y + top) * 0.5;
                centre[2] += water * (cell.Low.Z + cell.High.Z) * 0.5;
                displaced += water;
                if (height < cell.High.Y)
                {
                    double breadth = cell.High.Z - cell.Low.Z;
                    double length = cell.High.X - cell.Low.X;
                    loose += cell.PermeabilityIn(sea) * cell.Shape * length * breadth * breadth * breadth / 12.0;
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                centre[axis] /= displaced;
            }

            Hydrostatics.Sea level = Hydrostatics.Level(height);
            double upright = Hydrostatics.MetacentricHeight(structure.Sections, displaced, centre, level);
            return upright - (loose / displaced);
        }

        /// <summary>
        /// A hit one rung heavier (§5b.1): twice its equivalent width, and run on over
        /// the next cell along her past one end — forward on an odd rung, aft on an even
        /// one, and the other way once that end is at her hit zone's — so that the rungs spread
        /// the gash out from where it struck.
        /// </summary>
        public static IcebergHit Heavier(IcebergHit hit, ShipStructure structure, int rung)
        {
            IcebergHit made = hit.Copy();
            made.Width = hit.Width * 2.0;
            Vec2 zone = structure.HitZoneX;
            double fore = SimMath.Min(hit.EndX(), zone.Y);
            double aft = SimMath.Max(hit.StartX, zone.X);
            List<double> ends = new List<double>();
            foreach (FloodCell cell in structure.Cells)
            {
                ends.Add(cell.Low.X);
                ends.Add(cell.High.X);
            }

            ends.Sort();
            double ahead = SimMath.Min(Past(ends, fore, 2), zone.Y);
            double astern = SimMath.Max(Before(ends, aft, 2), zone.X);
            bool forward = rung % 2 == 1;
            if ((forward && ahead <= fore) || (!forward && astern >= aft))
            {
                forward = !forward;
            }

            if (forward)
            {
                made.StartX = aft;
                made.Length = ahead - aft;
            }
            else
            {
                made.StartX = astern;
                made.Length = fore - astern;
            }

            // Its depth along the line, kept at each end where it ran.
            made.DepthStart = hit.DepthAt(made.StartX);
            made.DepthEnd = hit.DepthAt(made.StartX + made.Length);
            return made;
        }

        /// <summary>The nth of some ends past an x, or infinity.</summary>
        private static double Past(List<double> ends, double x, int nth)
        {
            int found = 0;
            double last = x;
            foreach (double end in ends)
            {
                if (end > last + HitMapper.Sliver)
                {
                    found += 1;
                    last = end;
                    if (found == nth)
                    {
                        return end;
                    }
                }
            }

            return double.PositiveInfinity;
        }

        /// <summary>The nth of some ends before an x, or minus infinity.</summary>
        private static double Before(List<double> ends, double x, int nth)
        {
            int found = 0;
            double last = x;
            for (int index = ends.Count - 1; index > -1; index--)
            {
                if (ends[index] < last - HitMapper.Sliver)
                {
                    found += 1;
                    last = ends[index];
                    if (found == nth)
                    {
                        return ends[index];
                    }
                }
            }

            return double.NegativeInfinity;
        }

        /// <summary>
        /// One way water can pass (Ways): its two sides, its least and greatest corners, the
        /// depth of water over its foot it passes under, and whether it is a leak.
        /// </summary>
        private readonly struct Way
        {
            public readonly int First;
            public readonly int Second;
            public readonly double[] Corners;
            public readonly double Under;
            public readonly bool Leak;

            public Way(int first, int second, double[] corners, double under, bool leak)
            {
                First = first;
                Second = second;
                Corners = corners;
                Under = under;
                Leak = leak;
            }
        }
    }
}

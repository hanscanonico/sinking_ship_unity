using System.Collections.Generic;
using System.Globalization;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// A match told as text: first its iceberg hit — when, which side, along where and
    /// the area it opens — and how the must-sink rule came to it; then one line per exit,
    /// per sinking event — the physics' flooding, filling and spilling cells and her going —
    /// per railing broken, per prop afloat and per prop lost, per prop grabbed, let go of or
    /// knocked loose (#273), per seat a falling funnel knocks down, and per bonus come aboard,
    /// taken, spent (#307) or lost to the sea (#311), by its kind's title once the transcript
    /// knows the match's (Bonuses); one for the end; and where her sinking stood then, in
    /// physics time, how its bake ends and the worst her bending came to:
    ///   hit 00:21.4 · starboard · x 5.2…9.0 m · 0.034 m²
    ///   must 8 thrown · 2 bakes · rung 3
    ///   00:20.0 Double life aboard · spot 9
    ///   00:41.3 seat 2 takes Double life · spot 9
    ///   00:52.3 seat 4 out · cold · place 6
    ///   00:58.1 seat 2's Double life spent
    ///   01:00.0 Double life aboard · spot 3
    ///   01:02.1 hold_bilge flooding
    ///   01:20.4 Double life lost · spot 3
    ///   01:31.0 seat 1 out · cold · place 5 · credit crate 2
    ///   02:21.0 seat 3 out · with her · place 2
    ///   winner seat 2 at 02:21.0 · digest 9f3c…
    ///   sinking at the end of the match: physics 0:02:18 (on the paced clock, Q20) ·
    ///     seen 25% · sea 1.21 m up her · trim +2.1° · list -0.4° · hold_bilge full · hold 0.3 m
    ///   not played: gone at 0:09:12 · trim +31.0° · list +3.2° · founders by the head · fast
    ///   bending peak 0.05 of strength, x +1.5 m, sagging
    /// After its verdict — "all out" when nobody is left: every match is played for survival,
    /// where that is no draw — it says how many seats were still in at the plunge:
    ///   3 of 8 seats in at the plunge 04:12.0
    /// What `make match` prints. Seats are sim seat ids.
    /// </summary>
    public sealed class MatchTranscript
    {
        /// <summary>How an exit's cause is worded, by its number (PlayerState.Cause).</summary>
        public static readonly IReadOnlyList<string> Causes = new[] { "none", "cold", "with her", "drowned" };

        public const int DigestLength = 16;

        /// <summary>
        /// How the results word her end (Founders), by the label that tells it, the first
        /// found first.
        /// </summary>
        public static readonly IReadOnlyList<KeyValuePair<OutcomeClassifier.Outcome, string>> FoundersBy = new[]
        {
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.BrokeInThree, "breaks in three"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.BrokeInTwo, "breaks in two"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.ByTheHead, "down by the head"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.ByTheStern, "down by the stern"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.OntoHerSide, "over on her side"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(
                OutcomeClassifier.Outcome.AfloatUpsideDown, "afloat upside down"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.Aground, "aground"),
            new KeyValuePair<OutcomeClassifier.Outcome, string>(OutcomeClassifier.Outcome.Afloat, "stays afloat"),
        };

        private readonly List<string> _lines = new List<string>();
        private SimEvent? _ended;

        /// <summary>The titles of the match's bonus kinds, by index (Bonuses): none until it is told them.</summary>
        private readonly List<string> _titles = new List<string>();

        /// <summary>Match time as mm:ss.t, from the tick count — tenths rounded down.</summary>
        public static string Clock(int tick)
        {
            int tenths = tick * 10 / Ticks.Rate;
            return Two(tenths / 600) + ":" + Two(tenths / 10 % 60) + "." + Whole(tenths % 10);
        }

        /// <summary>
        /// The hit a schedule strikes, as the first line — and the sea's waves, where it
        /// has them; none for a match without one.
        /// </summary>
        public void Hit(SinkSchedule schedule)
        {
            if (schedule.Hit() == null)
            {
                return;
            }

            HitDamage damage = schedule.Damage()!;
            MustSink.Choice choice = schedule.Choice()!;
            string came = choice.Sure ? "sure hit" : (choice.Rung > 0 ? "rung " + Whole(choice.Rung) : "drawn");
            _lines.Insert(0, "must " + Whole(choice.Thrown) + " thrown · " + Whole(choice.Bakes) + " bakes · " + came);
            _lines.Insert(
                0,
                "hit " + Clock(schedule.HitTick()) + " · " + schedule.Hit()!.SideName() + " · x "
                + SimText.Fixed(damage.FromX, 1) + "…" + SimText.Fixed(damage.ToX, 1) + " m · "
                + SimText.Fixed(damage.Area(), 3) + " m²" + SeaState(damage));
        }

        /// <summary>
        /// The bonus kinds a config plays with (#307), so its bonuses' lines name each by its
        /// kind's title; without, by "bonus kind" and its index.
        /// </summary>
        public void Bonuses(MatchConfig config)
        {
            _titles.Clear();
            if (config.BonusRules == null)
            {
                return;
            }

            foreach (BonusKind kind in config.BonusRules.Kinds)
            {
                _titles.Add(kind.Title);
            }
        }

        /// <summary>A bonus of a kind, by its index, in words: its kind's title (Bonuses).</summary>
        private string Titled(int kind)
        {
            return kind >= 0 && kind < _titles.Count ? _titles[kind] : "bonus kind " + Whole(kind);
        }

        /// <summary>" · sea 1.1 m" for a hit struck in waves 1.1 m high; nothing for a still sea.</summary>
        public static string SeaState(HitDamage damage)
        {
            return damage.WaveHeight > 0.0 ? " · sea " + SimText.Fixed(damage.WaveHeight, 1) + " m" : "";
        }

        public void Add(List<SimEvent> events)
        {
            foreach (SimEvent simEvent in events)
            {
                string at = Clock(simEvent.Tick);
                switch (simEvent.Kind)
                {
                    case SimEvent.EventKind.SeatOut:
                        _lines.Add(
                            at + " seat " + Whole(simEvent.Seat) + " out · " + Causes[(int)simEvent.Cause] + " · place "
                            + Whole(simEvent.Place) + CrateCredit(simEvent));
                        break;
                    case SimEvent.EventKind.MatchEnded:
                        _ended = simEvent;
                        break;
                    case SimEvent.EventKind.ShipLurching:
                        _lines.Add(at + " lurch coming · heel " + SimText.Fixed(simEvent.HeelDeg, 0, true) + "°");
                        break;
                    case SimEvent.EventKind.ShipLurched:
                        _lines.Add(at + " lurched · heel " + SimText.Fixed(simEvent.HeelDeg, 0, true) + "°");
                        break;
                    case SimEvent.EventKind.PlatformCollapsing:
                        _lines.Add(at + " " + simEvent.Platform + " collapsing");
                        break;
                    case SimEvent.EventKind.PlatformCollapsed:
                        _lines.Add(at + " " + simEvent.Platform + " collapsed");
                        break;
                    case SimEvent.EventKind.RailingBroke:
                        _lines.Add(at + " railing " + Whole(simEvent.Railing) + " broke");
                        break;
                    case SimEvent.EventKind.PropAfloat:
                        _lines.Add(at + " prop " + Whole(simEvent.Prop) + " afloat");
                        break;
                    case SimEvent.EventKind.PropLost:
                        _lines.Add(at + " prop " + Whole(simEvent.Prop) + " lost");
                        break;
                    case SimEvent.EventKind.PropGrabbed:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " grabs prop " + Whole(simEvent.Prop));
                        break;
                    case SimEvent.EventKind.PropLetGo:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " lets go of prop " + Whole(simEvent.Prop));
                        break;
                    case SimEvent.EventKind.KnockedLoose:
                        _lines.Add(
                            at + " seat " + Whole(simEvent.Seat) + "'s prop " + Whole(simEvent.Prop)
                            + " knocked loose by seat " + Whole(simEvent.Credit));
                        break;
                    case SimEvent.EventKind.BonusCame:
                        _lines.Add(at + " " + Titled(simEvent.Bonus) + " aboard · " + Lies(simEvent));
                        break;
                    case SimEvent.EventKind.BonusTaken:
                        _lines.Add(
                            at + " seat " + Whole(simEvent.Seat) + " takes " + Titled(simEvent.Bonus) + " · "
                            + Lies(simEvent));
                        break;
                    case SimEvent.EventKind.BonusKnockedLoose:
                        _lines.Add(
                            at + " seat " + Whole(simEvent.Seat) + "'s " + Titled(simEvent.Bonus)
                            + " knocked loose by seat " + Whole(simEvent.Credit));
                        break;
                    case SimEvent.EventKind.BonusDropped:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " drops " + Titled(simEvent.Bonus));
                        break;
                    case SimEvent.EventKind.DoubleLifeSpent:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + "'s " + Titled(simEvent.Bonus) + " spent");
                        break;
                    case SimEvent.EventKind.BonusLost:
                        _lines.Add(at + " " + Titled(simEvent.Bonus) + " lost · " + Lies(simEvent));
                        break;
                    case SimEvent.EventKind.Tackled:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " tackled by seat " + Whole(simEvent.Target));
                        break;
                    case SimEvent.EventKind.Kicked:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " kicks seat " + Whole(simEvent.Target));
                        break;
                    case SimEvent.EventKind.PulledIn:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " pulled in by seat " + Whole(simEvent.Target));
                        break;
                    case SimEvent.EventKind.PlungeBegan:
                        _lines.Add(at + " the plunge" + OfPiece(simEvent));
                        break;
                    case SimEvent.EventKind.CellFlooding:
                        _lines.Add(at + " " + simEvent.Cell + " flooding");
                        break;
                    case SimEvent.EventKind.CellFull:
                        _lines.Add(at + " " + simEvent.Cell + " full");
                        break;
                    case SimEvent.EventKind.WaterSpilling:
                        _lines.Add(at + " water through " + simEvent.Cell);
                        break;
                    case SimEvent.EventKind.ShipGone:
                        _lines.Add(at + " " + GoneName(simEvent) + " is gone");
                        break;
                    case SimEvent.EventKind.BoatsUseless:
                        _lines.Add(at + " " + simEvent.Cell + " boats useless");
                        break;
                    case SimEvent.EventKind.AirTrapped:
                        _lines.Add(at + " air trapped in " + simEvent.Cell);
                        break;
                    case SimEvent.EventKind.AirVented:
                        _lines.Add(at + " air let out of " + simEvent.Cell);
                        break;
                    case SimEvent.EventKind.OpeningLeaking:
                        _lines.Add(at + " " + simEvent.Cell + " leaking");
                        break;
                    case SimEvent.EventKind.OpeningGaveWay:
                        _lines.Add(at + " " + simEvent.Cell + " gave way");
                        break;
                    case SimEvent.EventKind.FunnelStraining:
                        _lines.Add(at + " " + simEvent.Cell + " creaking");
                        break;
                    case SimEvent.EventKind.FunnelFalling:
                        _lines.Add(at + " " + simEvent.Cell + " falling");
                        break;
                    case SimEvent.EventKind.PowerLost:
                        _lines.Add(at + " " + simEvent.Cell + " stopped");
                        break;
                    case SimEvent.EventKind.PowerBack:
                        _lines.Add(at + " " + simEvent.Cell + " running again");
                        break;
                    case SimEvent.EventKind.LightsOut:
                        _lines.Add(at + " lights out");
                        break;
                    case SimEvent.EventKind.LampsDrowned:
                        _lines.Add(at + " " + simEvent.Cell + " lamps drowned");
                        break;
                    case SimEvent.EventKind.HullStressed:
                        _lines.Add(at + " hull creaking");
                        break;
                    case SimEvent.EventKind.KnockedDown:
                        _lines.Add(at + " seat " + Whole(simEvent.Seat) + " knocked down by the " + simEvent.Cell);
                        break;
                    case SimEvent.EventKind.Grounded:
                        _lines.Add(at + " she touches the bottom" + OfPiece(simEvent));
                        break;
                    case SimEvent.EventKind.HullHinging:
                        _lines.Add(at + " her hull hinging at " + simEvent.Cell);
                        break;
                    case SimEvent.EventKind.HullParted:
                        _lines.Add(at + " her hull parts at " + simEvent.Cell);
                        break;
                }
            }
        }

        /// <summary>Where the bonus of an event lies: "spot N", or "loose" for one loose or afloat (Rust ADR 0105).</summary>
        private static string Lies(SimEvent simEvent)
        {
            return simEvent.Spot >= 0 ? "spot " + Whole(simEvent.Spot) : "loose";
        }

        /// <summary>
        /// Whose a physics event of the whole ship is once she has broken (SH33): " of piece n",
        /// or nothing for the whole ship; and who is gone, "she" or "piece n".
        /// </summary>
        private static string OfPiece(SimEvent simEvent)
        {
            return simEvent.Cell.Length == 0 ? "" : " of " + simEvent.Cell;
        }

        private static string GoneName(SimEvent simEvent)
        {
            return simEvent.Cell.Length == 0 ? "she" : simEvent.Cell;
        }

        /// <summary>
        /// " · credit crate n" for an exit a crate is credited with — " shoved by seat s"
        /// when a seat's shove sent it — and nothing for any other.
        /// </summary>
        private static string CrateCredit(SimEvent simEvent)
        {
            if (simEvent.Prop == -1)
            {
                return "";
            }

            string line = " · credit crate " + Whole(simEvent.Prop);
            if (simEvent.Credit != -1)
            {
                line += " shoved by seat " + Whole(simEvent.Credit);
            }

            return line;
        }

        /// <summary>
        /// The closing line: the verdict and, past a win, how far play went on (Rust ADR 0107);
        /// or where the match was stopped; and the digest.
        /// </summary>
        public void Finish(MatchRunner runner)
        {
            string hex = runner.Digest.Hex();
            string digest = hex.Length > DigestLength ? hex.Substring(0, DigestLength) : hex;
            if (_ended == null)
            {
                _lines.Add("unfinished at " + Clock(runner.Tick()) + " · digest " + digest);
            }
            else if (_ended.Seat == -1)
            {
                // Everyone out is no draw: the last out places first.
                _lines.Add("all out at " + Clock(_ended.Tick) + " · digest " + digest);
            }
            else
            {
                // Play goes on after a win (Rust ADR 0107): how far, where it did.
                int last = runner.Tick() - 1;
                string on = last > _ended.Tick ? " · played on to " + Clock(last) : "";
                _lines.Add("winner seat " + Whole(_ended.Seat) + " at " + Clock(_ended.Tick) + on + " · digest " + digest);
            }

            _lines.Add(AtThePlunge(runner.Sim));

            Sinking(runner.Sim);
        }

        /// <summary>
        /// How many of a sim's seats were still in at her plunge (PlungeTick): those out
        /// on or after it, or never; or that she never plunged in what the match played.
        /// </summary>
        public static string AtThePlunge(MatchSim sim)
        {
            int plunge = sim.Schedule.PlungeTick();
            if (plunge < 0 || plunge >= sim.State.Tick)
            {
                return "no plunge while the match played";
            }

            int still = 0;
            foreach (PlayerState player in sim.State.Seats)
            {
                if (!player.IsOut() || player.OutTick >= plunge)
                {
                    still += 1;
                }
            }

            return Whole(still) + " of " + Whole(sim.State.Seats.Count) + " seats in at the plunge " + Clock(plunge);
        }

        /// <summary>Physics time as h:mm:ss, from whole seconds.</summary>
        public static string PhysicsClock(double seconds)
        {
            int whole = (int)seconds;
            return Whole(whole / 3600) + ":" + Two(whole / 60 % 60) + ":" + Two(whole % 60);
        }

        /// <summary>
        /// Where a sim's sinking stood when the match ended or stopped — how long the
        /// physics had run, and through her paced clock what share of the whole sinking
        /// the match saw (R33), how far the sea had risen up her and the water over each wet
        /// cell's lowest corner, level with the world, as the piece holding it has them — and
        /// how its bake ends, past what the match played, with the labels read off it
        /// (OutcomeClassifier).
        /// </summary>
        private void Sinking(MatchSim sim)
        {
            SinkTimeline? timeline = sim.Schedule.Timeline();
            if (timeline == null)
            {
                return;
            }

            int tick = _ended != null ? _ended.Tick : sim.State.Tick;
            double since = sim.Schedule.PhysicsAt(SimMath.Max(tick, sim.Schedule.HitTick()));
            ShipPose pose = sim.Schedule.PoseAt(tick);
            double whole = timeline.IsGone() ? timeline.GoneAt : timeline.Length();
            string clocked = sim.Config.Scenario.Clock == 1.0
                ? "on the paced clock, Q20"
                : "on the paced clock × " + SimText.Num(sim.Config.Scenario.Clock) + ", Q20";
            string line = "sinking at the end of the match: physics " + PhysicsClock(since) + " (" + clocked + ") · seen "
                + SimText.Fixed(SimMath.Min(since / whole, 1.0) * 100.0, 0) + "% · sea " + SimText.Fixed(pose.Sink, 2)
                + " m up her · trim " + SimText.Fixed(pose.TrimDeg, 1, true) + "° · list "
                + SimText.Fixed(pose.HeelDeg, 1, true) + "°";
            ShipStructure structure = sim.Config.Ship.Structure!;
            foreach (FloodCell named in structure.Cells)
            {
                int leaf = LeafOf(sim.Schedule, named.Name);
                ShipPose own = pose.OfPiece(leaf);
                int index = sim.Schedule.StructureOf(leaf).CellNamed(named.Name);
                FloodCell cell = sim.Schedule.StructureOf(leaf).Cells[index];
                double lowest = double.PositiveInfinity;
                double highest = double.NegativeInfinity;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vec3 point = new Vec3(
                        (corner & 1) != 0 ? cell.High.X : cell.Low.X,
                        (corner & 2) != 0 ? cell.High.Y : cell.Low.Y,
                        (corner & 4) != 0 ? cell.High.Z : cell.Low.Z);
                    lowest = SimMath.Min(lowest, own.WorldHeight(point));
                    highest = SimMath.Max(highest, own.WorldHeight(point));
                }

                double level = own.Levels[index];
                if (level >= highest)
                {
                    line += " · " + cell.Name + " full";
                }
                else if (level - lowest >= SinkTimeline.FirstWater)
                {
                    line += " · " + cell.Name + " " + SimText.Fixed(level - lowest, 2) + " m";
                }
            }

            _lines.Add(line);
            string ends;
            switch (timeline.End)
            {
                case SinkTimeline.TimelineEnd.Gone:
                    ends = "gone at " + PhysicsClock(timeline.GoneAt);
                    break;
                case SinkTimeline.TimelineEnd.Afloat:
                    ends = "afloat from " + PhysicsClock(timeline.Length());
                    break;
                case SinkTimeline.TimelineEnd.Capped:
                    ends = "afloat at the cap, " + PhysicsClock(timeline.Length());
                    break;
                default:
                    ends = "aground from " + PhysicsClock(timeline.Length());
                    break;
            }

            // How she stood as she went — or as the bake ended — read off her pose then.
            int last = timeline.IsGone() ? sim.Schedule.GoneTick() : sim.Schedule.EndTick();
            ShipPose going = sim.Schedule.PoseAt(last);
            string played = since < whole ? "not played" : "played to the end";
            string labels = OutcomeClassifier.Told(OutcomeClassifier.Labels(timeline));
            _lines.Add(
                played + ": " + ends + " · trim " + SimText.Fixed(going.TrimDeg, 1, true) + "° · list "
                + SimText.Fixed(going.HeelDeg, 1, true) + "° · " + labels);
            _lines.Add(Bending(timeline));
        }

        /// <summary>
        /// The share of a schedule's whole sinking — from the hit to her going, or to its
        /// bake's end when she does not go — the match had played by a tick, 0…1, in
        /// match time: what a player sat through of it. Not the transcript's "seen", the
        /// physics' share, which her paced clock (Q20) runs far ahead, drawing her end out.
        /// Read off the baked schedule alone (D7); 0 for a match without a sinking.
        /// </summary>
        public static double SharePlayed(SinkSchedule schedule, int tick)
        {
            SinkTimeline? timeline = schedule.Timeline();
            if (timeline == null)
            {
                return 0.0;
            }

            int hit = schedule.HitTick();
            int whole = timeline.IsGone() ? schedule.GoneTick() : schedule.EndTick();
            return SimMath.Clamp((double)(tick - hit) / (double)SimMath.Max(whole - hit, 1), 0.0, 1.0);
        }

        /// <summary>
        /// How the results tell her fate in a line: the ship's name, how her sinking ends
        /// (Founders) and the share of it played by a tick, the match's end
        /// (SharePlayed) — "Steamer · down by the head · 27% of her sinking played". Empty for
        /// a match without a sinking. All of it is baked in the schedule (D7): nothing on a
        /// clock.
        /// </summary>
        public static string FateLine(string shipName, SinkSchedule schedule, int tick)
        {
            SinkTimeline? timeline = schedule.Timeline();
            if (timeline == null)
            {
                return "";
            }

            return FateTold(shipName, OutcomeClassifier.Labels(timeline), SharePlayed(schedule, tick));
        }

        /// <summary>
        /// The fate line of a ship whose sinking earns some labels, with a share of it played
        /// (FateLine).
        /// </summary>
        public static string FateTold(string shipName, List<OutcomeClassifier.Outcome> labelsOf, double share)
        {
            return shipName + " · " + Founders(labelsOf) + " · "
                + SimText.Fixed(SimMath.Clamp(share, 0.0, 1.0) * 100.0, 0) + "% of her sinking played";
        }

        /// <summary>A lone hit's words, one with none of its own as the sure hit is: a gash along her side (the Rust game's ADR 0146).</summary>
        public const string SureHitTold = "she struck something along her side";

        /// <summary>
        /// What a schedule's hit did to her, for the results (the Rust game's ADR 0146): each
        /// wound's words once, in their order — a lone hit with no words of its own told as
        /// SureHitTold — and the watertight compartments it holed. False while the schedule has
        /// no hit.
        /// </summary>
        public static bool WoundsTold(SinkSchedule schedule, out List<string> told, out int compartments)
        {
            told = new List<string>();
            compartments = 0;
            MustSink.Choice? choice = schedule.Choice();
            HitDamage? damage = schedule.Damage();
            if (choice == null || choice.Hit == null || damage == null)
            {
                return false;
            }

            List<IcebergHit> wounds = choice.Wounds.Count == 0 ? new List<IcebergHit> { choice.Hit } : choice.Wounds;
            foreach (IcebergHit wound in wounds)
            {
                if (wound.Told.Length != 0 && !told.Contains(wound.Told))
                {
                    told.Add(wound.Told);
                }
            }

            if (told.Count == 0)
            {
                told.Add(SureHitTold);
            }

            compartments = damage.Compartments(schedule.StructureOf(0).Walls);
            return true;
        }

        /// <summary>
        /// How a sinking that earns some labels ends, in a few words: her hull parting
        /// first, the most of what befalls her, then the way she goes, or that she does not.
        /// </summary>
        public static string Founders(List<OutcomeClassifier.Outcome> labelsOf)
        {
            foreach (KeyValuePair<OutcomeClassifier.Outcome, string> worded in FoundersBy)
            {
                if (labelsOf.Contains(worded.Key))
                {
                    return worded.Value;
                }
            }

            return "her end untold";
        }

        /// <summary>
        /// The first piece of a schedule's sinking she ends in, aft to fore, that holds
        /// a cell of hers — the whole ship, while she does not break: the piece whose pose
        /// has the cell's water and where it stands.
        /// </summary>
        private static int LeafOf(SinkSchedule schedule, string cell)
        {
            if (schedule.PieceCount() == 1)
            {
                return 0;
            }

            foreach (int leaf in schedule.Timeline()!.PiecesAt(double.PositiveInfinity))
            {
                if (schedule.StructureOf(leaf).CellNamed(cell) != -1)
                {
                    return leaf;
                }
            }

            return 0;
        }

        /// <summary>
        /// How far a timeline's bending came toward her strength at its worst, where along
        /// her, and which way it bent her (HullGirder).
        /// </summary>
        public static string Bending(SinkTimeline timeline)
        {
            return "bending peak " + SimText.Fixed(SimMath.Abs(timeline.Bending), 2) + " of strength, x "
                + SimText.Fixed(timeline.BendingX, 1, true) + " m, " + (timeline.Bending >= 0.0 ? "hogging" : "sagging");
        }

        public string Text()
        {
            return string.Join("\n", _lines) + "\n";
        }

        private static string Whole(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Two(int value)
        {
            return value.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

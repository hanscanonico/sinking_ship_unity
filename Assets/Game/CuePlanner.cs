using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Turns one step of the match into the sounds it makes (the Godot game's CuePlanner,
    /// D12): the snapshot before it, the snapshot after it, the events it raised, and her pose
    /// at both ticks as SinkSchedule answers them (D7); and a snapshot into the hums its
    /// bonuses aboard keep up (Hums). Nothing else — no live seat, no sim (D5). Its own
    /// memory — how far through a stride each seat is, how far each crate has slid since it
    /// last scraped, how far the hull has strained since it last complained and which of her
    /// water it has heard — is presentation state; nothing it does reaches the sim. Her water
    /// is heard while she is whole: once she has parted, her cells' floods and pours are not.
    /// </summary>
    public sealed class CuePlanner
    {
        /// <summary>The quietest footfall, at a stroll; a full run is 1.</summary>
        public const double StepSoft = 0.45;

        /// <summary>Metres a swimmer covers between strokes: about two a second at swim speed.</summary>
        public const double SwimStroke = 1.1;

        /// <summary>A collapse's telegraph is the same wood giving way as the collapse, quieter.</summary>
        public const double CollapsingGain = 0.6;

        /// <summary>Feet this close above the water they are in splash as they step, in metres.</summary>
        public const double WetAbove = 0.3;

        /// <summary>A step as deep as wade depth lands this much louder, and this much further apart, than one in a film of water.</summary>
        public const double WadeLoud = 1.4;
        public const double WadeStride = 1.3;

        /// <summary>A landing that costs no stagger still thuds this loud; one that costs LandingLoudTicks or more lands at full.</summary>
        public const double LandingSoft = 0.35;
        public const int LandingLoudTicks = 12;

        /// <summary>Climbing out of the water: the wet landing's splash of the water running off.</summary>
        public const double ClimbOutSplash = 0.3;

        /// <summary>A jump's effort is the shove's grunt, this much quieter.</summary>
        public const double JumpEffort = 0.5;

        /// <summary>The hull's strain: its change of trim and heel in degrees, plus SinkStrain per metre she settles; a creak every CreakStrain, a groan every GroanStrain.</summary>
        public const double SinkStrain = 4.0;
        public const double CreakStrain = 1.0;
        public const double GroanStrain = 5.0;

        /// <summary>Strain a live ship builds every tick even while she holds still, so the hull is never silent for long.</summary>
        public const double SettleStrain = 0.004;

        /// <summary>How far round the listener a creak sounds from, and how far under her lowest deck she groans from.</summary>
        public const double CreakSpread = 6.0;
        public const double KeelBelow = 0.8;

        /// <summary>Metres a crate slides between two scrapes, and the speed it scrapes loudest at.</summary>
        public const double ScrapeStride = 0.4;
        public const double ScrapeLoud = 3.0;

        /// <summary>The quietest scrape and thud; a full one is 1.</summary>
        public const double CargoSoft = 0.4;

        /// <summary>Speed a crate loses in a tick heard as a thud, and the loss heard loudest.</summary>
        public const double ThudDrop = 2.0;
        public const double ThudLoud = 4.0;

        /// <summary>A crate the water lifts off the deck splashes this soft; one a tick at most.</summary>
        public const double AfloatGain = 0.45;

        /// <summary>Water this far over the lowest corner of a cell's floor is heard breaking in; the least difference across an opening heard pouring.</summary>
        public const double Shows = 0.02;
        public const double Pours = 0.03;

        /// <summary>Seconds a cell heard flooding must stand dry, and an opening heard pouring stand still, before it is heard again.</summary>
        public const double CellRearm = 10.0;
        public const double PourRearm = 5.0;

        /// <summary>The most of the water's cues heard in one tick, the nearest the listener's ears.</summary>
        public const int WaterCues = 6;

        /// <summary>A slot's off-since while its water is on.</summary>
        private const int On = -1;

        private readonly Surfaces _surfaces;
        private readonly SinkSchedule _schedule;
        private readonly ShipLayout _layout;
        private readonly BrawlRules _rules;
        private readonly int _chargeFull;
        private readonly int _localSeat;
        private readonly double _walkSpeed;
        private readonly double _runSpeed;
        private readonly Vec2 _hullLow;
        private readonly Vec2 _hullHigh;
        private readonly double _keel = double.MaxValue;
        private readonly double[] _stride;
        private readonly double[] _scrape;
        private readonly List<FloodCell> _cells = new List<FloodCell>();
        private readonly List<ShipOpening> _openings = new List<ShipOpening>();
        private readonly List<int> _sides = new List<int>();
        private readonly List<bool> _shut = new List<bool>();
        private readonly bool[] _heard;
        private readonly int[] _offSince;
        private readonly int _cellRearm = Ticks.FromSeconds(CellRearm);
        private readonly int _pourRearm = Ticks.FromSeconds(PourRearm);
        private readonly Reading[] _readings = { new Reading(), new Reading() };
        private int _nextReading;
        private double _creakStrain;
        private double _groanStrain;

        public CuePlanner(MatchConfig config, Surfaces surfaces, SinkSchedule schedule, int localSeat)
        {
            _surfaces = surfaces;
            _schedule = schedule;
            _layout = config.Ship;
            _rules = config.Rules;
            _chargeFull = Ticks.FromSeconds(_rules.ChargeFull);
            _localSeat = localSeat;
            _walkSpeed = SeatFigure.WalkStride / SeatFigure.WalkSeconds;
            _runSpeed = SeatFigure.RunStride / SeatFigure.RunSeconds;
            double lowX = double.MaxValue;
            double lowZ = double.MaxValue;
            double highX = double.MinValue;
            double highZ = double.MinValue;
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                lowX = Math.Min(lowX, platform.Area.Position.X);
                lowZ = Math.Min(lowZ, platform.Area.Position.Y);
                highX = Math.Max(highX, platform.Area.End.X);
                highZ = Math.Max(highZ, platform.Area.End.Y);
                _keel = Math.Min(_keel, platform.Height - KeelBelow);
            }

            _hullLow = new Vec2(lowX, lowZ);
            _hullHigh = new Vec2(highX, highZ);
            _stride = new double[config.Seats];
            for (int seat = 0; seat < _stride.Length; seat++)
            {
                _stride[seat] = 0.5;
            }

            _scrape = new double[_layout.Props.Count];
            if (_layout.Structure != null)
            {
                Watch(_layout.Structure);
            }

            _heard = new bool[_cells.Count + _openings.Count];
            _offSince = new int[_heard.Length];
            for (int slot = 0; slot < _offSince.Length; slot++)
            {
                _offSince[slot] = On;
            }
        }

        /// <summary>The seat whose ears the view is in: its own sounds are in the head; -1 for none.</summary>
        public int ListenerSeat { get; set; } = -1;

        /// <summary>The cues of a step from one snapshot to the next, with the events that step raised.</summary>
        public List<AudioCue> Plan(Dictionary<string, object> previous, Dictionary<string, object> current, IReadOnlyList<SimEvent> events)
        {
            List<AudioCue> cues = new List<AudioCue>();
            int tick = (int)current["tick"];
            ShipPose poseThen = _schedule.PoseAt((int)previous["tick"]);
            ShipPose poseNow = _schedule.PoseAt(tick);
            List<Dictionary<string, object>> then = Seats(previous);
            List<Dictionary<string, object>> now = Seats(current);
            for (int seat = 0; seat < now.Count; seat++)
            {
                Footstep(now[seat], poseNow, tick, cues);
                if (seat < then.Count)
                {
                    Shove(then[seat], now[seat], tick, cues);
                    TakeOff(then[seat], now[seat], tick, cues);
                }
            }

            Cargo((List<Dictionary<string, object>>)previous["props"], (List<Dictionary<string, object>>)current["props"], tick, cues);
            foreach (SimEvent simEvent in events)
            {
                FromEvent(simEvent, now, poseNow, cues);
            }

            if ((MatchState.MatchPhase)(int)current["phase"] == MatchState.MatchPhase.Live)
            {
                HullStrain(poseThen, poseNow, now, tick, cues);
            }

            Water(poseThen, poseNow, now, tick, cues);
            return cues;
        }

        /// <summary>The hum of every bonus aboard a snapshot, from its bonus spot.</summary>
        public List<AudioCue> Hums(Dictionary<string, object> snapshot)
        {
            List<AudioCue> found = new List<AudioCue>();
            foreach (Dictionary<string, object> entry in (List<Dictionary<string, object>>)snapshot["bonuses"])
            {
                found.Add(new AudioCue(AudioCue.CueKind.Hum, (int)snapshot["tick"])
                {
                    Positional = true,
                    Position = _layout.BonusSpots[(int)entry["spot"]].Point,
                });
            }

            return found;
        }

        /// <summary>
        /// A footfall each stride while the feet are drawn walking or running — a stride as
        /// long as SeatFigure draws one at that speed —, a stroke each SwimStroke while a
        /// swimmer swims along; a body in a hit-stop holds its stride. Wading, steps come
        /// louder and further apart the deeper the water over the feet.
        /// </summary>
        private void Footstep(Dictionary<string, object> entry, ShipPose pose, int tick, List<AudioCue> cues)
        {
            int seat = (int)entry["seat"];
            if ((int)entry["hitstop"] > 0 || seat >= _stride.Length)
            {
                return;
            }

            ShipPose own = pose.OfPiece((int)entry["piece"]);
            Vec3 vel = (Vec3)entry["vel"];
            double speed = Math.Sqrt((vel.X * vel.X) + (vel.Z * vel.Z));
            FigureMove move = FigureMoves.Of(entry, speed, false);
            bool walking = move == FigureMove.Idle && speed >= FigureMoves.WalkFrom
                && (PlayerState.PlayerBody)(int)entry["state"] == PlayerState.PlayerBody.Grounded;
            if ((bool)entry["out"] || (!walking && move != FigureMove.Swim))
            {
                _stride[seat] = 0.5;
                return;
            }

            double stride = SwimStroke;
            double wading = 0.0;
            if (walking)
            {
                double share = Math.Max(0.0, Math.Min(1.0, (speed - _walkSpeed) / (_runSpeed - _walkSpeed)));
                wading = Wading((Vec3)entry["pos"], own);
                stride = SimMath.Lerp(SeatFigure.WalkStride, SeatFigure.RunStride, share) * 0.5 * SimMath.Lerp(1.0, WadeStride, wading);
            }

            _stride[seat] += speed * Ticks.SecondsPerTick / stride;
            if (_stride[seat] < 1.0)
            {
                return;
            }

            _stride[seat] -= Math.Floor(_stride[seat]);
            if (!walking)
            {
                cues.Add(AtSeat(AudioCue.CueKind.Stroke, tick, entry));
                return;
            }

            AudioCue cue = AtSeat(AudioCue.CueKind.Footstep, tick, entry);
            cue.Gain = SimMath.Lerp(StepSoft, 1.0, Math.Min(1.0, speed / _rules.WalkSpeed)) * SimMath.Lerp(1.0, WadeLoud, wading);
            cue.On = GroundOf((int)entry["surface"], (Vec3)entry["pos"], own);
            cues.Add(cue);
        }

        /// <summary>A grunt as a shove starts winding up and a whoosh as it is thrown, heavy at a full charge.</summary>
        private void Shove(Dictionary<string, object> then, Dictionary<string, object> now, int tick, List<AudioCue> cues)
        {
            int action = (int)now["action"];
            if ((bool)now["out"] || (int)then["action"] == action)
            {
                return;
            }

            if (action == (int)PlayerState.PlayerAction.Windup)
            {
                cues.Add(AtSeat(AudioCue.CueKind.Grunt, tick, now));
            }
            else if (action == (int)PlayerState.PlayerAction.Active)
            {
                AudioCue whoosh = AtSeat(AudioCue.CueKind.Whoosh, tick, now);
                whoosh.Heavy = FullCharge(now);
                cues.Add(whoosh);
            }
        }

        /// <summary>An effort as a body jumps; its landing is the Landed event's thud.</summary>
        private void TakeOff(Dictionary<string, object> then, Dictionary<string, object> now, int tick, List<AudioCue> cues)
        {
            if ((bool)now["out"] || !(bool)now["jumped"] || (bool)then["jumped"])
            {
                return;
            }

            AudioCue effort = AtSeat(AudioCue.CueKind.Grunt, tick, now);
            effort.Gain = JumpEffort;
            cues.Add(effort);
        }

        /// <summary>
        /// The cargo, crate by crate: a scrape each ScrapeStride a crate slides along the
        /// deck, a thud as it comes down or loses ThudDrop of its speed in a tick, a splash as
        /// it goes into the sea, and a soft one as the water lifts it off the deck — one a tick.
        /// </summary>
        private void Cargo(List<Dictionary<string, object>> then, List<Dictionary<string, object>> now, int tick, List<AudioCue> cues)
        {
            bool lifted = false;
            for (int index = 0; index < now.Count && index < then.Count && index < _scrape.Length; index++)
            {
                Dictionary<string, object> before = then[index];
                Dictionary<string, object> entry = now[index];
                Vec3 vel = (Vec3)entry["vel"];
                if (vel == Vec3.Zero && (Vec3)before["vel"] == Vec3.Zero && (Vec3)entry["pos"] == (Vec3)before["pos"]
                    && (int)entry["state"] == (int)before["state"])
                {
                    continue;
                }

                PropState.PropBody state = (PropState.PropBody)(int)entry["state"];
                PropState.PropBody was = (PropState.PropBody)(int)before["state"];
                if (state == PropState.PropBody.Lost)
                {
                    if (was != PropState.PropBody.Lost && was != PropState.PropBody.Floating)
                    {
                        cues.Add(AtCrate(AudioCue.CueKind.Splash, tick, entry));
                    }
                }
                else if (state == PropState.PropBody.Floating)
                {
                    if (was != PropState.PropBody.Floating && !lifted)
                    {
                        AudioCue splash = AtCrate(AudioCue.CueKind.Splash, tick, entry);
                        splash.Gain = AfloatGain;
                        cues.Add(splash);
                        lifted = true;
                    }
                }
                else
                {
                    Sliding(before, entry, index, tick, cues);
                }
            }
        }

        private void Sliding(Dictionary<string, object> before, Dictionary<string, object> entry, int index, int tick, List<AudioCue> cues)
        {
            PropState.PropBody state = (PropState.PropBody)(int)entry["state"];
            Vec3 vel = (Vec3)entry["vel"];
            Vec3 was = (Vec3)before["vel"];
            double speed = Math.Sqrt((vel.X * vel.X) + (vel.Z * vel.Z));
            double lost = Math.Sqrt((was.X * was.X) + (was.Z * was.Z)) - speed;
            bool landed = (PropState.PropBody)(int)before["state"] == PropState.PropBody.Airborne && state == PropState.PropBody.Grounded;
            if (landed || lost >= ThudDrop)
            {
                AudioCue thud = AtCrate(AudioCue.CueKind.Thud, tick, entry);
                thud.Gain = SimMath.Lerp(CargoSoft, 1.0, Math.Max(0.0, Math.Min(1.0, Math.Max(lost, -was.Y) / ThudLoud)));
                cues.Add(thud);
            }

            if (state != PropState.PropBody.Grounded)
            {
                return;
            }

            _scrape[index] += speed * Ticks.SecondsPerTick / ScrapeStride;
            if (_scrape[index] < 1.0)
            {
                return;
            }

            _scrape[index] -= Math.Floor(_scrape[index]);
            AudioCue scrape = AtCrate(AudioCue.CueKind.Scrape, tick, entry);
            scrape.Gain = SimMath.Lerp(CargoSoft, 1.0, Math.Min(1.0, speed / ScrapeLoud));
            cues.Add(scrape);
        }

        /// <summary>What an event sounds like.</summary>
        private void FromEvent(SimEvent simEvent, List<Dictionary<string, object>> now, ShipPose pose, List<AudioCue> cues)
        {
            int tick = simEvent.Tick;
            int seat = simEvent.Seat;
            Dictionary<string, object>? at = seat >= 0 && seat < now.Count ? now[seat] : null;
            switch (simEvent.Kind)
            {
                case SimEvent.EventKind.ShoveLanded when at != null && simEvent.Target >= 0 && simEvent.Target < now.Count:
                    AudioCue impact = AtSeat(AudioCue.CueKind.Impact, tick, now[simEvent.Target]);
                    impact.Heavy = FullCharge(at);
                    cues.Add(impact);
                    break;
                case SimEvent.EventKind.Vaulted when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.Vault, tick, at));
                    break;
                case SimEvent.EventKind.Fell when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.Fall, tick, at));
                    break;
                case SimEvent.EventKind.Landed when at != null:
                    AudioCue landing = AtSeat(AudioCue.CueKind.Landing, tick, at);
                    landing.Gain = SimMath.Lerp(LandingSoft, 1.0, Math.Min(1.0, (double)simEvent.StaggerTicks / LandingLoudTicks));
                    landing.On = GroundOf(simEvent.Surface, landing.Position, pose.OfPiece((int)at["piece"]));
                    cues.Add(landing);
                    break;
                case SimEvent.EventKind.EnteredWater when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.Splash, tick, at));
                    break;
                case SimEvent.EventKind.ClimbedOut when at != null:
                    AudioCue climbed = AtSeat(AudioCue.CueKind.Landing, tick, at);
                    climbed.Gain = LandingSoft;
                    climbed.On = AudioCue.Ground.Wet;
                    cues.Add(climbed);
                    AudioCue dripping = AtSeat(AudioCue.CueKind.Splash, tick, at);
                    dripping.Gain = ClimbOutSplash;
                    cues.Add(dripping);
                    break;
                case SimEvent.EventKind.PropHit when at != null:
                    AudioCue struck = AtSeat(AudioCue.CueKind.Thud, tick, at);
                    struck.Heavy = true;
                    cues.Add(struck);
                    break;
                case SimEvent.EventKind.Bowled when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.Impact, tick, at));
                    break;
                case SimEvent.EventKind.PropGrabbed when at != null:
                case SimEvent.EventKind.PropLetGo when at != null:
                case SimEvent.EventKind.KnockedLoose when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.Grab, tick, at));
                    break;
                case SimEvent.EventKind.BonusTaken when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.BonusTaken, tick, at));
                    break;
                case SimEvent.EventKind.DoubleLifeSpent when at != null:
                    cues.Add(AtSeat(AudioCue.CueKind.DoubleLifeSpent, tick, at));
                    break;
                case SimEvent.EventKind.RailingBroke when simEvent.Railing >= 0:
                    cues.Add(Placed(AudioCue.CueKind.Crack, tick, _layout.RailingMiddle(simEvent.Railing, _rules.RailingHeight * 0.5)));
                    break;
                case SimEvent.EventKind.KnockedBackIn when at != null:
                    AudioCue thrown = AtSeat(AudioCue.CueKind.Splash, tick, at);
                    thrown.Heavy = true;
                    cues.Add(thrown);
                    break;
                case SimEvent.EventKind.MatchEnded:
                    bool won = seat == _localSeat && seat >= 0;
                    cues.Add(new AudioCue(won ? AudioCue.CueKind.WinSting : AudioCue.CueKind.LossSting, tick));
                    break;
                case SimEvent.EventKind.ShipLurching:
                    cues.Add(Placed(AudioCue.CueKind.Horn, tick, HullMiddle()));
                    break;
                case SimEvent.EventKind.Holed:
                    Holed(tick, cues);
                    break;
                case SimEvent.EventKind.FunnelStraining:
                case SimEvent.EventKind.FunnelFalling:
                    Funnel(simEvent, pose, cues);
                    break;
                case SimEvent.EventKind.OpeningGaveWay:
                    AudioCue bursting = Placed(AudioCue.CueKind.Crack, tick, FailingAt(simEvent.Cell));
                    bursting.Heavy = true;
                    cues.Add(bursting);
                    break;
                case SimEvent.EventKind.KnockedDown when at != null:
                    AudioCue down = AtSeat(AudioCue.CueKind.Impact, tick, at);
                    down.Heavy = true;
                    cues.Add(down);
                    break;
                case SimEvent.EventKind.PlatformCollapsing:
                case SimEvent.EventKind.PlatformCollapsed:
                    AudioCue giving = Placed(AudioCue.CueKind.Collapse, tick, PlatformMiddle(simEvent.Platform));
                    if (simEvent.Kind == SimEvent.EventKind.PlatformCollapsing)
                    {
                        giving.Gain = CollapsingGain;
                    }

                    cues.Add(giving);
                    break;
            }
        }

        /// <summary>A funnel creaking as its stays strain and groaning as it goes, from its top.</summary>
        private static void Funnel(SimEvent simEvent, ShipPose pose, List<AudioCue> cues)
        {
            foreach (FunnelFall fall in pose.Falls)
            {
                if (fall.Fitting.Name != simEvent.Cell)
                {
                    continue;
                }

                bool straining = simEvent.Kind == SimEvent.EventKind.FunnelStraining;
                AudioCue cue = Placed(straining ? AudioCue.CueKind.Creak : AudioCue.CueKind.Groan, simEvent.Tick, fall.Fitting.Base + new Vec3(0.0, fall.Fitting.Height, 0.0));
                cue.Heavy = !straining;
                cues.Add(cue);
            }
        }

        /// <summary>Where the opening of a name stands — one shut until it fails, or one of her structure's —, or her middle.</summary>
        private Vec3 FailingAt(string named)
        {
            List<ShipOpening> openings = new List<ShipOpening>(_schedule.Failing());
            if (_layout.Structure != null)
            {
                openings.AddRange(_layout.Structure.Openings);
            }

            foreach (ShipOpening opening in openings)
            {
                if (opening.Name == named)
                {
                    return opening.Centre;
                }
            }

            return HullMiddle();
        }

        /// <summary>The iceberg striking: a boom from the middle of the gash, and the hull groaning from the keel under it.</summary>
        private void Holed(int tick, List<AudioCue> cues)
        {
            HitDamage? damage = _schedule.Damage();
            if (damage == null || damage.Trace.Length == 0)
            {
                return;
            }

            Vec3 gash = damage.Trace[damage.Trace.Length / 2];
            cues.Add(Placed(AudioCue.CueKind.Holed, tick, gash));
            cues.Add(Placed(AudioCue.CueKind.Groan, tick, new Vec3(gash.X, _keel, gash.Z * 0.5)));
        }

        /// <summary>She complains as she lists and settles: creaks round the listener as strain builds, a groan from her low end.</summary>
        private void HullStrain(ShipPose then, ShipPose now, List<Dictionary<string, object>> seats, int tick, List<AudioCue> cues)
        {
            double strain = Math.Abs(now.TrimDeg - then.TrimDeg) + Math.Abs(now.HeelDeg - then.HeelDeg)
                + (Math.Abs(now.Sink - then.Sink) * SinkStrain) + SettleStrain;
            _creakStrain += strain;
            _groanStrain += strain;
            if (_creakStrain >= CreakStrain)
            {
                _creakStrain %= CreakStrain;
                cues.Add(Placed(AudioCue.CueKind.Creak, tick, RoundTheListener(seats, tick)));
            }

            if (_groanStrain >= GroanStrain)
            {
                _groanStrain %= GroanStrain;
                Vec2 middle = (_hullLow + _hullHigh) * 0.5;
                double x = middle.X + (Math.Sign(now.TrimDeg) * (_hullHigh.X - _hullLow.X) * 0.5);
                double z = middle.Y + (Math.Sign(now.HeelDeg) * (_hullHigh.Y - _hullLow.Y) * 0.25);
                cues.Add(Placed(AudioCue.CueKind.Groan, tick, new Vec3(x, _keel, z)));
            }
        }

        /// <summary>
        /// The sea breaking in and running on, each heard once as it comes and again only once
        /// it has stopped a while: a flood from the middle of a cell's floor as its water rises
        /// Shows over the floor's lowest corner, a pour from an opening as it starts carrying
        /// water — WaterCues of them at most, the nearest the listener.
        /// </summary>
        private void Water(ShipPose then, ShipPose now, List<Dictionary<string, object>> seats, int tick, List<AudioCue> cues)
        {
            if (!KeepsCells(then) || !KeepsCells(now))
            {
                return;
            }

            Reading was = ReadingOf(then);
            Reading reading = ReadingOf(now);
            List<AudioCue> heard = new List<AudioCue>();
            for (int cell = 0; cell < _cells.Count; cell++)
            {
                if (ComesOn(cell, was.Over[cell], reading.Over[cell], tick, _cellRearm))
                {
                    FloodCell box = _cells[cell];
                    heard.Add(Placed(AudioCue.CueKind.Flood, tick, new Vec3((box.Low.X + box.High.X) * 0.5, box.Low.Y, (box.Low.Z + box.High.Z) * 0.5)));
                }
            }

            for (int index = 0; index < _openings.Count; index++)
            {
                if (ComesOn(_cells.Count + index, was.Pouring[index], reading.Pouring[index], tick, _pourRearm))
                {
                    heard.Add(Placed(AudioCue.CueKind.Pour, tick, _openings[index].Centre));
                }
            }

            if (heard.Count > WaterCues)
            {
                Vec3 ears = Ears(seats);
                heard.Sort((a, b) => a.Position.DistanceSquaredTo(ears).CompareTo(b.Position.DistanceSquaredTo(ears)));
                heard.RemoveRange(WaterCues, heard.Count - WaterCues);
            }

            cues.AddRange(heard);
        }

        /// <summary>
        /// Whether a slot's water is heard coming on: it is heard as it comes on, and once
        /// heard not again until it has stood off so many ticks. On already when first asked
        /// about, it is taken as heard.
        /// </summary>
        private bool ComesOn(int slot, bool was, bool nowOn, int tick, int rearm)
        {
            if (nowOn)
            {
                _offSince[slot] = On;
            }
            else if (_offSince[slot] == On)
            {
                _offSince[slot] = tick;
            }
            else if (_heard[slot] && tick - _offSince[slot] >= rearm)
            {
                _heard[slot] = false;
            }

            if (!nowOn || _heard[slot])
            {
                return false;
            }

            _heard[slot] = true;
            return !was;
        }

        /// <summary>What a pose's water says of every cell — over its floor — and every opening — carrying water; the last two kept.</summary>
        private Reading ReadingOf(ShipPose pose)
        {
            foreach (Reading kept in _readings)
            {
                if (ReferenceEquals(kept.Pose, pose))
                {
                    return kept;
                }
            }

            Reading reading = _readings[_nextReading];
            _nextReading = 1 - _nextReading;
            reading.Pose = pose;
            if (reading.Over.Length != _cells.Count)
            {
                reading.Over = new bool[_cells.Count];
                reading.Pouring = new bool[_openings.Count];
            }

            double[] levels = pose.Levels;
            for (int cell = 0; cell < _cells.Count; cell++)
            {
                FloodCell box = _cells[cell];
                double floor = Lowest(pose, box.Low, new Vec3(box.High.X, box.Low.Y, box.High.Z));
                reading.Over[cell] = levels[cell] > floor + Shows;
            }

            for (int index = 0; index < _openings.Count; index++)
            {
                reading.Pouring[index] = false;
                int first = _sides[index * 2];
                int second = _sides[(index * 2) + 1];
                double firstLevel = first == -1 ? 0.0 : levels[first];
                double secondLevel = second == -1 ? 0.0 : levels[second];
                int high = firstLevel >= secondLevel ? first : second;
                if (high != -1 && !reading.Over[high])
                {
                    continue;
                }

                ShipOpening opening = _openings[index];
                pose.Opened.TryGetValue(opening.Name, out int failed);
                pose.DoorsShut.TryGetValue(opening.Name, out double shut);
                if (failed == 0 && (_shut[index] || shut >= 1.0))
                {
                    continue;
                }

                Vec3 half = opening.Size * 0.5;
                double bottom = Lowest(pose, opening.Centre - half, opening.Centre + half);
                reading.Pouring[index] = Math.Max(firstLevel, secondLevel) > bottom + Shows && Math.Abs(firstLevel - secondLevel) >= Pours;
            }

            return reading;
        }

        /// <summary>The lowest of a box's corners in the world, as a pose stands her.</summary>
        private static double Lowest(ShipPose pose, Vec3 low, Vec3 high)
        {
            double lowest = double.MaxValue;
            for (int corner = 0; corner < 8; corner++)
            {
                Vec3 at = new Vec3((corner & 1) == 0 ? low.X : high.X, (corner & 2) == 0 ? low.Y : high.Y, (corner & 4) == 0 ? low.Z : high.Z);
                lowest = Math.Min(lowest, pose.WorldHeight(at));
            }

            return lowest;
        }

        /// <summary>The cells and the openings of her structure whose water is heard: the gash, a floor's gaps and a small leak only seep.</summary>
        private void Watch(ShipStructure structure)
        {
            _cells.AddRange(structure.Cells);
            List<ShipOpening> failing = _schedule.Failing();
            List<ShipOpening> openings = new List<ShipOpening>(_schedule.Passages());
            int firstFailing = openings.Count;
            openings.AddRange(failing);
            for (int index = 0; index < openings.Count; index++)
            {
                ShipOpening opening = openings[index];
                if (opening.Kind == ShipOpening.OpeningKind.Gash || opening.Kind == ShipOpening.OpeningKind.FloorGaps
                    || opening.Kind == ShipOpening.OpeningKind.Leak || opening.Joins.Count != 2)
                {
                    continue;
                }

                _openings.Add(opening);
                _sides.Add(structure.CellNamed(opening.Joins[0]));
                _sides.Add(structure.CellNamed(opening.Joins[1]));
                _shut.Add(index >= firstFailing);
            }
        }

        /// <summary>Whether a pose keeps a level for each of her cells, and she is whole: her parted pieces' water is not heard.</summary>
        private bool KeepsCells(ShipPose pose)
        {
            return _cells.Count != 0 && pose.Levels.Length == _cells.Count && pose.Pieces.Count == 0;
        }

        private static AudioCue AtCrate(AudioCue.CueKind kind, int tick, Dictionary<string, object> entry)
        {
            return new AudioCue(kind, tick) { Position = (Vec3)entry["pos"], Positional = true };
        }

        private AudioCue AtSeat(AudioCue.CueKind kind, int tick, Dictionary<string, object> entry)
        {
            AudioCue cue = new AudioCue(kind, tick, (int)entry["seat"])
            {
                Position = (Vec3)entry["pos"],
                Piece = (int)entry["piece"],
            };
            cue.Positional = cue.Seat != ListenerSeat;
            return cue;
        }

        private static AudioCue Placed(AudioCue.CueKind kind, int tick, Vec3 at)
        {
            return new AudioCue(kind, tick) { Position = at, Positional = true };
        }

        private AudioCue.Ground GroundOf(int surface, Vec3 feet, ShipPose pose)
        {
            if (pose.WorldHeight(feet) - pose.WaterLevel(feet) < WetAbove)
            {
                return AudioCue.Ground.Wet;
            }

            // Planks are the platforms, numbered first; every surface after them — a stair or a crate's lid — rings as metal.
            return surface != Surfaces.None && surface >= _surfaces.PlatformCount() ? AudioCue.Ground.Metal : AudioCue.Ground.Wood;
        }

        /// <summary>How deep the water stands over the feet, as a share of wade depth.</summary>
        private double Wading(Vec3 feet, ShipPose pose)
        {
            double depth = pose.WaterLevel(feet) - pose.WorldHeight(feet);
            return Math.Max(0.0, Math.Min(1.0, depth / _rules.WadeDepth));
        }

        /// <summary>Somewhere within CreakSpread of the listener's feet, walked round by the tick so creaks never come twice from one spot.</summary>
        private Vec3 RoundTheListener(List<Dictionary<string, object>> seats, int tick)
        {
            Vec3 centre = Ears(seats);
            double turn = tick * 2.39996;
            double reach = CreakSpread * ((tick * 0.618034) % 1.0);
            return centre + new Vec3(Math.Cos(turn) * reach, 0.0, Math.Sin(turn) * reach);
        }

        /// <summary>The listener's feet, or her middle when no seat is listening.</summary>
        private Vec3 Ears(List<Dictionary<string, object>> seats)
        {
            if (ListenerSeat >= 0 && ListenerSeat < seats.Count && !(bool)seats[ListenerSeat]["out"])
            {
                return (Vec3)seats[ListenerSeat]["pos"];
            }

            return HullMiddle();
        }

        private Vec3 HullMiddle()
        {
            return new Vec3((_hullLow.X + _hullHigh.X) * 0.5, 0.0, (_hullLow.Y + _hullHigh.Y) * 0.5);
        }

        /// <summary>The middle of the first platform of a name, at its height: where a deck giving way is heard from.</summary>
        private Vec3 PlatformMiddle(string named)
        {
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (platform.Name == named)
                {
                    Vec2 middle = platform.Area.GetCenter();
                    return new Vec3(middle.X, platform.Height, middle.Y);
                }
            }

            return HullMiddle();
        }

        private bool FullCharge(Dictionary<string, object> entry) => (int)entry["charge"] >= _chargeFull;

        private static List<Dictionary<string, object>> Seats(Dictionary<string, object> snapshot)
        {
            return (List<Dictionary<string, object>>)snapshot["seats"];
        }

        /// <summary>What a pose's water says of each cell — over its floor — and each opening — carrying water.</summary>
        private sealed class Reading
        {
            public ShipPose? Pose;
            public bool[] Over = Array.Empty<bool>();
            public bool[] Pouring = Array.Empty<bool>();
        }
    }
}

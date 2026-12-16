using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Godot tests' SimFixtures for a match (tests/unit/sim_fixtures.gd): a sim made of a
    /// fixture, a seat put somewhere in it, and the step that hands each seat its frame. What
    /// SimFixtures makes without a match is TestData's.
    /// </summary>
    public static class Sims
    {
        /// <summary>SimFixtures.KEEP_LOOK: a frame's look that Step() swaps for where the seat looks.</summary>
        public const int KeepLook = -1;

        /// <summary>SimFixtures.sim: a match on the flat deck, or on a layout, calm unless a sinking is given.</summary>
        public static MatchSim Sim(int seats, SinkScenario? sinking = null, ShipLayout? layout = null)
        {
            return MatchSim.Create(TestData.Config(seats, sinking, 1, layout));
        }

        /// <summary>
        /// A match on a sinking as it is given, not held (TestData.ConfigOver): over at its last
        /// keyframe — a scene after her plunge, where a lone seat left has outlasted her at once.
        /// </summary>
        public static MatchSim SimOver(int seats, SinkScenario sinking, ShipLayout? layout = null)
        {
            return MatchSim.Create(TestData.ConfigOver(seats, sinking, 1, layout));
        }

        /// <summary>SimFixtures.calm_until: a ship that never moves, her sinking over at a second.</summary>
        public static SinkScenario CalmUntil(double seconds)
        {
            return TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { seconds, 0.0, 0.0, 0.0 } });
        }

        /// <summary>
        /// SimFixtures.flooding: a sinking that floods BelowDecks' holds (#311): settling on an
        /// even keel from the start, the sea level with their floors so many seconds in — still
        /// dry — and over them from the next tick on, a metre deep a second later and so until
        /// 600 s.
        /// </summary>
        public static SinkScenario Flooding(double floods)
        {
            double floors = TestData.Layout("flat_deck").Freeboard + TestData.HoldFloor;
            return TestData.ScenarioOf(
                new[]
                {
                    new[] { 0.0, 0.0, 0.0, 0.0 },
                    new[] { floods, floors, 0.0, 0.0 },
                    new[] { floods + 1.0, floors + 1.0, 0.0, 0.0 },
                    new[] { 600.0, floors + 1.0, 0.0, 0.0 },
                });
        }

        /// <summary>
        /// SimFixtures.tilted: a ship held at a trim and a heel, lifted well clear of the sea so
        /// that only the tilt matters — for TestData.HeldSeconds outside the reference (TestData.Held).
        /// </summary>
        public static SinkScenario Tilted(double trimDeg, double heelDeg)
        {
            SinkScenario tilted = TestData.ScenarioOf(new[] { new[] { 0.0, -10.0, trimDeg, heelDeg } });
            return TestData.OnReference ? tilted : TestData.Held(tilted);
        }

        /// <summary>
        /// SimFixtures.rail_gap: the middle of the gap in the flat deck's railing along its edge
        /// at a z, in the ship's x/z plane: the hole between that edge's spans.
        /// </summary>
        public static Vec2 RailGap(double edgeZ)
        {
            List<double> ends = new List<double>();
            foreach (ShipRailing railing in TestData.Layout("flat_deck").Railings)
            {
                if (SimMath.IsEqualApprox(railing.From.Y, edgeZ))
                {
                    ends.Add(railing.From.X);
                    ends.Add(railing.To.X);
                }
            }

            ends.Sort();
            return new Vec2((ends[1] + ends[2]) * 0.5, edgeZ);
        }

        /// <summary>SimFixtures.by_hold_spot: where a body stands to take the bonus at a hold's spot, facing the bow.</summary>
        public static Vec3 ByHoldSpot(int index = 0)
        {
            return TestData.HoldSpot(index) - new Vec3(0.9, 0.0, 0.0);
        }

        /// <summary>
        /// SimFixtures.table: a dining table standing at a point, of its kind's size and the
        /// mass, grip and friction her saloons' carry.
        /// </summary>
        public static ShipProp Table(Vec3 at)
        {
            return Furniture("dining_table", at, 45.0, 22.0, 7.0);
        }

        /// <summary>SimFixtures.chair: a dining chair, facing so many degrees.</summary>
        public static ShipProp Chair(Vec3 at, double facingDeg = 0.0)
        {
            ShipProp made = Furniture("dining_chair", at, 6.0, 20.0, 6.5);
            made.FacingDeg = facingDeg;
            return made;
        }

        private static ShipProp Furniture(string kindName, Vec3 at, double mass, double gripDeg, double friction)
        {
            PropKinds kinds = new PropKinds(TestData.Root);
            PropKind kind = kinds.Named(kindName)!;
            ShipProp made = new ShipProp();
            made.Kinds = kinds;
            made.Kind = kindName;
            made.Pos = at;
            made.Radius = kind.Radius;
            made.Height = kind.Height;
            made.Mass = mass;
            made.GripAngleDeg = gripDeg;
            made.Friction = friction;
            return made;
        }

        /// <summary>
        /// SimFixtures.bonus_sim: a match of so many seats on a layout — BelowDecks' one hold
        /// when none is given — played with rules, sunk as a sinking has her: calm until 600 s
        /// when none is given.
        /// </summary>
        public static MatchSim BonusSim(
            BonusRules? rules, int seats = 1, ShipLayout? layout = null, SinkScenario? sinking = null)
        {
            MatchConfig made = TestData.Config(
                seats, sinking ?? CalmUntil(600.0), 1, layout ?? TestData.BelowDecks());
            made.BonusRules = rules;
            return MatchSim.Create(made);
        }

        /// <summary>
        /// SimFixtures.kind_sim: a match on a layout, played with a kind alone and none of the
        /// plan's coming, seat 0 with a bonus of that kind when taken says so.
        /// </summary>
        public static MatchSim KindSim(
            BonusKind kind, bool taken, int seats, ShipLayout layout, SinkScenario? sinking = null)
        {
            MatchSim made = BonusSim(
                TestData.BonusRulesOf(600.0, 45.0, 0.0, new List<BonusKind> { kind }), seats, layout, sinking);
            if (taken)
            {
                made.State.Seats[0].Bonuses = new List<int> { 0 };
            }

            return made;
        }

        /// <summary>
        /// SimFixtures.bring_aboard: a bonus of a kind lying at a bonus spot, as the plan would
        /// bring it aboard, with an id of the match's: of none of the plan's.
        /// </summary>
        public static void BringAboard(MatchSim matchSim, int spot, int kind = 0)
        {
            BonusState bonus = new BonusState(-1, kind, spot);
            bonus.Id = matchSim.State.NextBonusId();
            bonus.Pos = matchSim.Config.Ship.BonusSpots[spot].Point;
            matchSim.State.Bonuses.Add(bonus);
        }

        /// <summary>
        /// SimFixtures.breaking: the weak hull's match (steamer_weak) on her pinned
        /// breaks_in_two seed, which parts her in two at x -8, of so many seats played with
        /// bonus rules — made anew each time here, its sinking baked with it.
        /// </summary>
        public static MatchConfig Breaking(int seats, BonusRules? bonusRules)
        {
            MatchConfig made = MatchConfig.FromRules(
                TestData.MatchRules(), TestData.PinnedSeed("breaks_in_two"), seats, "steamer_weak", TestData.Fleet());
            made.CountdownTicks = 0;
            made.BonusRules = bonusRules;
            return made;
        }

        /// <summary>
        /// SimFixtures.fore_spot: the first of a layout's bonus spots on the last piece a
        /// schedule's sinking ends in, so many metres or more from where that piece breaks away.
        /// </summary>
        public static int ForeSpot(ShipLayout layout, SinkSchedule schedule, double clear)
        {
            int[] leaves = schedule.Timeline()!.PiecesAt(double.PositiveInfinity);
            double cut = schedule.SpanOf(leaves[leaves.Length - 1]).X;
            for (int spot = 0; spot < layout.BonusSpots.Count; spot++)
            {
                if (layout.BonusSpots[spot].Point.X >= cut + clear)
                {
                    return spot;
                }
            }

            return -1;
        }

        /// <summary>
        /// SimFixtures.place: puts a seat standing at a point (ship-local), looking so many
        /// degrees from the bow toward starboard, at rest. The point is held as the Godot
        /// Vector3 a test hands SimFixtures holds it, in 32-bit floats; Swim and Fly, which
        /// place through this, hold theirs the same.
        /// </summary>
        public static void Place(MatchSim matchSim, int seat, Vec3 pos, double facingDeg = 0.0)
        {
            PlayerState player = matchSim.State.Seats[seat];
            player.Pos = pos.Held();
            player.Vel = Vec3.Zero;
            player.LastLook = InputFrame.QuantizeYaw(SimMath.DegToRad(facingDeg));
            player.Facing = InputFrame.YawAngle(player.LastLook);
            player.Body = PlayerState.PlayerBody.Grounded;
            player.Surface = matchSim.Surfaces.Under(player.Pos, matchSim.Config.Rules.StepHeight);
        }

        /// <summary>SimFixtures.hand: puts a prop in a seat's hands, as a Grab press would (#273).</summary>
        public static void Hand(MatchSim matchSim, int seat, int prop)
        {
            PropState held = matchSim.State.Props[prop];
            held.Body = PropState.PropBody.Held;
            held.Holder = seat;
            held.Pos = matchSim.State.Seats[seat].Pos;
            held.Vel = Vec3.Zero;
            held.Surface = Surfaces.None;
        }

        /// <summary>
        /// SimFixtures.sent: the ship-plane velocity a player moves at — or, frozen in a
        /// hit-stop, the one it moves at once the stop ends.
        /// </summary>
        public static Vec2 Sent(PlayerState player)
        {
            Vec3 moving = player.IsFrozen() ? player.HeldVel : player.Vel;
            return new Vec2(moving.X, moving.Z);
        }

        /// <summary>
        /// SimFixtures.swim: puts a seat afloat in the sea at a point's x/z, at rest — its feet
        /// swim_depth under the sea there — looking so many degrees from the bow toward
        /// starboard.
        /// </summary>
        public static void Swim(MatchSim matchSim, int seat, Vec3 pos, double facingDeg = 0.0)
        {
            Place(matchSim, seat, pos, facingDeg);
            PlayerState player = matchSim.State.Seats[seat];
            double sea = matchSim.Pose().WaterHeight(pos);
            player.Pos = player.Pos.WithY(sea - matchSim.Config.Rules.SwimDepth).Held();
            player.Body = PlayerState.PlayerBody.Swimming;
            player.Surface = Surfaces.None;
        }

        /// <summary>SimFixtures.fly: puts a seat in the air at a point, flying at a speed, falling from there.</summary>
        public static void Fly(MatchSim matchSim, int seat, Vec3 pos, Vec3 vel)
        {
            Place(matchSim, seat, pos);
            PlayerState player = matchSim.State.Seats[seat];
            player.Vel = vel.Held();
            player.Body = PlayerState.PlayerBody.Airborne;
            player.Surface = Surfaces.None;
            player.FallFrom = pos.Y;
        }

        /// <summary>SimFixtures.low_deck: the flat deck standing so far out of the sea.</summary>
        public static ShipLayout LowDeck(double freeboard)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Freeboard = freeboard;
            return layout;
        }

        /// <summary>
        /// SimFixtures.to_the_cold: ticks enough for a seat on deck to go over the side and out
        /// by the cold: a shove or a fall, a whole cold meter in the sea, and some to spare.
        /// </summary>
        public static int ToTheCold()
        {
            return Ticks.FromSeconds(TestData.Rules().ColdMeter + 6.0);
        }

        /// <summary>
        /// SimFixtures.frame: a frame looking so many degrees from the bow toward starboard;
        /// without one, Step() keeps the seat looking where it does — where Place() turned it,
        /// say.
        /// </summary>
        public static InputFrame Frame(int seat, Vec2 move = default, int buttons = 0, double lookDeg = double.NaN)
        {
            int look = double.IsNaN(lookDeg) ? KeepLook : InputFrame.QuantizeYaw(SimMath.DegToRad(lookDeg));
            return new InputFrame(seat, 0, InputFrame.Quantize(move), buttons, look);
        }

        /// <summary>A seat's frame for Step(), by its seat.</summary>
        public static Dictionary<int, InputFrame> Frames(params InputFrame[] frames)
        {
            Dictionary<int, InputFrame> bySeat = new Dictionary<int, InputFrame>();
            foreach (InputFrame frame in frames)
            {
                bySeat[frame.Seat] = frame;
            }

            return bySeat;
        }

        /// <summary>
        /// SimFixtures.step: steps so many ticks; frames maps a seat to the frame it sends
        /// every one of them, and the others repeat their last.
        /// </summary>
        public static List<SimEvent> Step(MatchSim matchSim, Dictionary<int, InputFrame>? frames = null, int ticks = 1)
        {
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < ticks; tick++)
            {
                InputFrame?[] row = new InputFrame?[matchSim.Config.Seats];
                if (frames != null)
                {
                    foreach (KeyValuePair<int, InputFrame> pair in frames)
                    {
                        InputFrame sent = pair.Value;
                        if (sent.LookYaw == KeepLook)
                        {
                            int look = matchSim.State.Seats[pair.Key].LastLook;
                            sent = new InputFrame(pair.Key, 0, sent.Move, sent.Buttons, look);
                        }

                        row[pair.Key] = sent;
                    }
                }

                events.AddRange(matchSim.Step(row));
            }

            return events;
        }

        /// <summary>Steps so many ticks with one seat's frame, the others repeating their last.</summary>
        public static List<SimEvent> Step(MatchSim matchSim, InputFrame frame, int ticks = 1)
        {
            return Step(matchSim, Frames(frame), ticks);
        }

        /// <summary>Steps so many ticks, every seat repeating its last frame.</summary>
        public static List<SimEvent> Step(MatchSim matchSim, int ticks)
        {
            return Step(matchSim, (Dictionary<int, InputFrame>?)null, ticks);
        }

        /// <summary>The events of a kind among some.</summary>
        public static List<SimEvent> Of(List<SimEvent> events, SimEvent.EventKind kind)
        {
            List<SimEvent> found = new List<SimEvent>();
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == kind)
                {
                    found.Add(simEvent);
                }
            }

            return found;
        }

        /// <summary>One source per seat that sends no frame: every seat repeats its last, standing still.</summary>
        public static List<InputSource> Still(int seats)
        {
            List<InputSource> sources = new List<InputSource>();
            for (int seat = 0; seat < seats; seat++)
            {
                sources.Add(new InputSource());
            }

            return sources;
        }
    }
}

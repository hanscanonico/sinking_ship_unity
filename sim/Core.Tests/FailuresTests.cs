using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_failures.gd. §5b.4 layer 1: things that
    /// give way (SinkFailures, §5b.1) — a collapse is one-way; her generator, stopped by a
    /// list, runs again only once she is back within its margin; her pumps lift water only
    /// while it runs; her mains stop once no boiler room stays dry; and a door in a wall the
    /// hit weakened keeps the share of its heads the hit left it; a shut door leaks at one
    /// head of water across it and gives way at another, landed on by the bake; a hinged door
    /// opens with the flow at its leak head and holds against it; a funnel falls past a limit
    /// of its stays along the world's down; and the generator's cell flooding puts her lights
    /// out, her emergency power first. Box barges broad and deep
    /// enough that their tanks' water barely moves the sea up them, with the attitude and air
    /// stages off where the heads are the point (§5b.3).
    /// </summary>
    public class FailuresTests
    {
        /// <summary>
        /// The door between the two tanks: from the tanks' floor, 2 m tall and 1 m wide; it
        /// weeps 0.005 m² at 1 m across it and gives way at 3 m.
        /// </summary>
        private const double LeakHead = 1.0;
        private const double CollapseHead = 3.0;

        /// <summary>The tanks' floor.</summary>
        private const double Floor = -20.0;

        /// <summary>
        /// Heads across a door within this of its marks once the bake lands on them — the
        /// timeline's millimetre, and its rounding — in metres.
        /// </summary>
        private const double Landed = 3e-3;

        /// <summary>
        /// The trim the trimming barge's funnel is stayed to, in degrees: a few compartments
        /// flooded forward pass it.
        /// </summary>
        private const double TrimLimit = 2.0;

        [Test]
        public void DoorLeaksThenCollapsesAtItsHeads()
        {
            // The wet tank fills toward 5 m: the door weeps once 1 m stands across it and gives
            // way at 3 m — the bake landing a step on each.
            SinkStepper stepper = Tanks(5.0);
            SinkBake bake = new SinkBake(stepper, Flows(), 7200.0);
            bake.Run(SinkBake.EveryStep);
            double leaks = When(bake, SinkTimeline.EventKind.Leaking, "door");
            double gives = When(bake, SinkTimeline.EventKind.GaveWay, "door");
            Assert.That(leaks, Is.GreaterThan(0.0), "it leaks");
            Assert.That(gives, Is.GreaterThan(leaks), "then gives way");
            Assert.That(AcrossAt(bake, leaks), Is.EqualTo(LeakHead).Within(Landed), "at its leak head");
            Assert.That(AcrossAt(bake, gives), Is.EqualTo(CollapseHead).Within(Landed), "at its collapse head");
            List<double> heads = bake.Heads();
            List<double> times = bake.Times();
            double weeping = 0.0;
            for (int state = 0; state < times.Count; state++)
            {
                if (times[state] <= leaks)
                {
                    Assert.That(heads[(state * 2) + 1], Is.LessThanOrEqualTo(Floor + 1e-9), "the dry tank dry till it leaks");
                }
                else if (times[state] <= gives)
                {
                    weeping = heads[(state * 2) + 1] - Floor;
                }
            }

            Assert.That(weeping, Is.GreaterThan(0.0), "a leak passes water");
            Assert.That(weeping, Is.LessThan(0.5), "but little");
        }

        [Test]
        public void ADoorThatNeverGivesWayStillLeaksAtItsHead()
        {
            // No collapse head: 5 m stand across it in the end, yet it only weeps from 1 m.
            SinkBake bake = new SinkBake(Tanks(5.0, "", 0.0), Flows(), 7200.0);
            bake.Run(SinkBake.EveryStep);
            double leaks = When(bake, SinkTimeline.EventKind.Leaking, "door");
            Assert.That(leaks, Is.GreaterThan(0.0), "it leaks");
            Assert.That(AcrossAt(bake, leaks), Is.EqualTo(LeakHead).Within(Landed), "at its leak head");
            Assert.That(When(bake, SinkTimeline.EventKind.GaveWay, "door"), Is.EqualTo(-1.0), "and never gives way");
        }

        [Test]
        public void HingedDoorOpensWithTheFlowAndHoldsAgainstIt()
        {
            // Two metres stand across the same door, between its two heads: swinging open into
            // the dry tank, the flow opens it at its leak head; swinging into the wet one, the
            // flow presses it shut — it weeps, and holds.
            SinkBake withFlow = new SinkBake(Tanks(2.0, "dry"), Flows(), 7200.0);
            withFlow.Run(SinkBake.EveryStep);
            double opened = When(withFlow, SinkTimeline.EventKind.GaveWay, "door");
            Assert.That(opened, Is.GreaterThan(0.0), "pushed the way it opens, it opens");
            Assert.That(AcrossAt(withFlow, opened), Is.EqualTo(LeakHead).Within(Landed), "at its leak head");
            SinkBake against = new SinkBake(Tanks(2.0, "wet"), Flows(), 7200.0);
            against.Run(SinkBake.EveryStep);
            Assert.That(When(against, SinkTimeline.EventKind.Leaking, "door"), Is.GreaterThan(0.0), "pushed shut, it weeps");
            Assert.That(When(against, SinkTimeline.EventKind.GaveWay, "door"), Is.EqualTo(-1.0), "and holds");
        }

        [Test]
        public void ACollapseIsOneWay()
        {
            // Once given way the door stays open: the tanks come level through it, nothing stands
            // across it any more, and it is still open — and it gives way once.
            SinkStepper stepper = Tanks(5.0);
            FloodState state = stepper.Start();
            int door = stepper.OpeningNames().IndexOf("door");
            bool given = false;
            bool level = false;
            while (state.Seconds < 7200.0 && !level)
            {
                state = stepper.Advance(state);
                if (given)
                {
                    Assert.That(
                        state.Opened[door], Is.EqualTo(SinkFailures.GaveWay), "still open at " + state.Seconds + " s");
                }

                given = state.Opened[door] == SinkFailures.GaveWay;
                level = given && Math.Abs(state.Heads[0] - state.Heads[1]) < 1e-3;
            }

            Assert.That(level, Is.True, "the tanks came level through it");
            SinkBake bake = new SinkBake(Tanks(5.0), Flows(), 7200.0);
            bake.Run(SinkBake.EveryStep);
            int times = 0;
            foreach (SinkTimeline.Event happened in bake.Timeline().Events)
            {
                times += happened.Kind == SinkTimeline.EventKind.GaveWay ? 1 : 0;
            }

            Assert.That(times, Is.EqualTo(1), "it gives way once");
        }

        [Test]
        public void FunnelFallsAlongWorldDown()
        {
            // Holed forward she goes down by the head: once her trim passes its stays' 2° the
            // funnel falls — toward her bow, the way the world's down runs along her deck then:
            // no other way in her deck's plane drops faster.
            ShipStructure structure = TrimmingBarge(-4.0, TrimLimit);
            SeaPhysics sea = Sea();
            SinkBake bake = new SinkBake(new SinkStepper(structure, new HitDamage(), sea), sea, 3600.0);
            bake.Run(SinkBake.EveryStep);
            SinkTimeline.Event? falling = null;
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind == SinkTimeline.EventKind.FunnelFalling)
                {
                    falling = happened;
                }
            }

            Assert.That(falling, Is.Not.Null, "the funnel falls");
            int state = bake.Times().IndexOf(falling!.Seconds);
            double[] rotation = bake.Rotations().GetRange(state * 9, 9).ToArray();
            double trim = BoxBarge.TrimDeg(rotation);
            Assert.That(trim, Is.EqualTo(TrimLimit).Within(0.05), "as her trim passes its stays' limit");
            Assert.That(falling.Along.X, Is.GreaterThan(0.99), "toward her bow");
            Assert.That(falling.Along.Length(), Is.EqualTo(1.0).Within(1e-5), "a way, in her deck's plane");

            // How fast a way in her deck's plane drops along the world's up: the fall's the most.
            Func<Vec2, double> drop = way => (rotation[3] * way.X) + (rotation[5] * way.Y);
            foreach (double turn in new[] { -0.2, 0.2 })
            {
                Vec2 other = new Vec2(
                    (falling.Along.X * Math.Cos(turn)) - (falling.Along.Y * Math.Sin(turn)),
                    (falling.Along.X * Math.Sin(turn)) + (falling.Along.Y * Math.Cos(turn)));
                Assert.That(drop(falling.Along), Is.LessThan(drop(other)), "no way drops faster");
            }

            Assert.That(falling.Warned, Is.LessThan(falling.Seconds - sea.FallWarning + 1e-6), "creaking first");
        }

        [Test]
        public void FunnelOnTheWheelhouseCollapsesItsRoof()
        {
            // The same fall placed on her decks: the roof forward of the funnel, under its strip,
            // is telegraphed from its creak and collapses on the tick it lands; a funnel standing
            // aft of nothing in its way crushes nothing.
            ShipLayout layout = new ShipLayout();
            List<ShipPlatform> platforms = new List<ShipPlatform>
            {
                Platform("deck", new Rect2(-20.0, -5.0, 40.0, 10.0), 5.0),
                Platform("roof", new Rect2(-2.0, -2.0, 4.0, 4.0), 7.5),
            };
            layout.Platforms = platforms;
            Dictionary<double, List<string>> outcomes = new Dictionary<double, List<string>>();
            foreach (double funnelX in new[] { -4.0, 4.0 })
            {
                ShipStructure structure = TrimmingBarge(funnelX, TrimLimit);
                layout.Structure = structure;
                SinkSchedule schedule = Schedule(structure, layout);
                FunnelFall fall = schedule.PoseAt(1 << 30).Falls[0];
                ShipPose landed = schedule.PoseAt(fall.LandsAt);
                ShipPose before = schedule.PoseAt(fall.LandsAt - 1);
                outcomes[funnelX] = new List<string>(landed.Collapsed);
                if (funnelX < 0.0)
                {
                    Assert.That(before.Collapsing.Contains("roof"), Is.True, "the roof telegraphed as it falls");
                    Assert.That(before.Collapsed.Contains("roof"), Is.False, "still standing a tick before");
                }
            }

            Assert.That(outcomes[-4.0], Is.EqualTo(new List<string> { "roof" }), "the roof in its way collapses as it lands");
            Assert.That(outcomes[4.0], Is.Empty, "nothing in its way, nothing collapses");
        }

        private static ShipPlatform Platform(string platformName, Rect2 area, double height)
        {
            ShipPlatform platform = new ShipPlatform();
            platform.Name = platformName;
            platform.Area = area;
            platform.Height = height;
            return platform;
        }

        /// <summary>
        /// The schedule of a structure's sinking from no hit at all — holed as her data has
        /// her — on a layout's decks.
        /// </summary>
        private static SinkSchedule Schedule(ShipStructure structure, ShipLayout layout)
        {
            SeaPhysics sea = Sea();
            MustSink.Choice choice = new MustSink.Choice();
            choice.Hit = new IcebergHit();
            choice.Damage = new HitDamage();
            choice.Timeline = SinkTimeline.Bake(new SinkStepper(structure, choice.Damage, sea), sea, 3600.0);
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            SimRng stream = new SimRng();
            stream.Seed = 1;
            SinkSchedule schedule = new SinkSchedule(scenario, 3.0, stream, structure, sea, choice, TestData.Root);
            schedule.PlaceFalls(layout, 1.0, TestData.Grid());
            return schedule;
        }

        [Test]
        public void GeneratorCellFloodingPutsTheLightsOut()
        {
            // The room floods from its floor: as 0.5 m stands over the generator's foot it stops
            // and the room goes dark — or, with a minute of emergency power, dim for that minute
            // and dark after it.
            SeaPhysics sea = Sea();
            foreach (double minutes in new[] { 0.0, 1.0 })
            {
                string what = minutes + " min";
                SinkStepper stepper = new SinkStepper(PoweredBarge(minutes), new HitDamage(), sea);
                SinkBake bake = new SinkBake(stepper, sea, 3600.0);
                bake.Run(SinkBake.EveryStep);
                double stopped = When(bake, SinkTimeline.EventKind.PowerLost, "generator");
                double dark = When(bake, SinkTimeline.EventKind.LightsOut, "");
                Assert.That(stopped, Is.GreaterThan(0.0), what + ": the generator stops");
                int state = bake.Times().IndexOf(stopped);
                double depth = bake.Heads()[state] - (-3.0);
                Assert.That(depth, Is.EqualTo(0.5).Within(Landed), what + ": as 0.5 m stands over its foot");
                Assert.That(dark - stopped, Is.EqualTo(minutes * 60.0).Within(1e-3), what + ": dark after");
                List<byte> lits = bake.Lits();
                Assert.That((int)lits[state - 1], Is.EqualTo((int)ShipPower.Power.Main), what + ": lit till then");
                ShipPower.Power after = minutes > 0.0 ? ShipPower.Power.Emergency : ShipPower.Power.Dark;
                Assert.That((int)lits[state], Is.EqualTo((int)after), what + ": then on what is left");
                Assert.That((int)lits[lits.Count - 1], Is.EqualTo((int)ShipPower.Power.Dark), what + ": and dark");
            }
        }

        [Test]
        public void PowerHasHysteresis()
        {
            // Past 25° of list her generator stops; at 23°, within its limit but not its 3°
            // margin, it stays stopped; at 21° it runs again.
            ShipStructure structure = PoweredBarge(30.0);
            SeaPhysics sea = Sea();
            ShipPower power = new ShipPower(structure, sea);
            FloodState state = new FloodState();

            // Her room dry, its water far under its floor at any list.
            state.Heads = new[] { -100.0 };
            power.Start(state);
            List<int> powers = new List<int>();
            foreach (double listDeg in new[] { 20.0, 26.0, 23.0, 21.0 })
            {
                FloodState next = state.Copy();
                next.Rotation = Attitude.Rolled(Attitude.Level(), listDeg * Math.PI / 180.0);
                power.Follow(state, next, 1.0);
                powers.Add(next.Power);
                state = next;
            }

            int main = (int)ShipPower.Power.Main;
            int emergency = (int)ShipPower.Power.Emergency;
            Assert.That(powers, Is.EqualTo(new[] { main, emergency, emergency, main }), "off past it, on 3° back");
        }

        [Test]
        public void PumpsRunOnlyOnMainPower()
        {
            // Her pump lifts its rate while her generator runs; stopped by a list, it lifts
            // nothing — not on her emergency power, nor once that is spent.
            foreach (double minutes in new[] { 30.0, 0.0 })
            {
                ShipStructure structure = Pumped(PoweredBarge(minutes), 0.05);
                ShipPower power = new ShipPower(structure, Sea());
                FloodState state = new FloodState();
                state.Heads = new[] { -100.0 };
                power.Start(state);
                double room = structure.CellNamed("engine_room");
                string what = minutes + " min";
                Assert.That(power.Pumping(state), Is.EqualTo(new[] { room, 0.05 }), what + ": it pumps");
                FloodState listed = state.Copy();
                listed.Rotation = Attitude.Rolled(Attitude.Level(), 30.0 * Math.PI / 180.0);
                power.Follow(state, listed, 1.0);
                Assert.That(listed.Power, Is.Not.EqualTo((int)ShipPower.Power.Main), what + ": her generator stopped");
                Assert.That(power.Pumping(listed), Is.Empty, what + ": and her pump with it");
            }
        }

        [Test]
        public void APumpBeatsAHoleWhileItsGeneratorRuns()
        {
            // A hole a pump lifts faster than it lets water in — 0.05 m² under 3 m of sea, about
            // 0.23 m³ a second, against 0.5 — never floods the generator: its lights stay on;
            // without the pump the room floods and drowns it.
            SeaPhysics sea = Sea();
            SinkBake pumped = new SinkBake(
                new SinkStepper(Pumped(PoweredBarge(0.0), 0.5), new HitDamage(), sea), sea, 3600.0);
            pumped.Run(SinkBake.EveryStep);
            Assert.That(When(pumped, SinkTimeline.EventKind.PowerLost, "generator"), Is.EqualTo(-1.0), "never drowned");
            double deepest = double.NegativeInfinity;
            foreach (double head in pumped.Heads())
            {
                deepest = Math.Max(deepest, head);
            }

            Assert.That(deepest, Is.LessThan(-3.0 + 0.5), "the water kept under its drowning depth");
            SinkBake unpumped = new SinkBake(new SinkStepper(PoweredBarge(0.0), new HitDamage(), sea), sea, 3600.0);
            unpumped.Run(SinkBake.EveryStep);
            Assert.That(
                When(unpumped, SinkTimeline.EventKind.PowerLost, "generator"), Is.GreaterThan(0.0), "unpumped, it drowns");
        }

        [Test]
        public void ADoorInAFaceOutOfTheGashsReachKeepsItsHeads()
        {
            ShipStructure structure = FacedBulkhead(out ShipOpening door);
            HitDamage damage = GashEndingAt(structure, 54.6);
            Assert.That(damage.Weakened, Is.EqualTo(new[] { "bulkhead_e" }), "the bulkhead beside its end");
            Assert.That(SinkFailures.KeptShare(structure, damage, door), Is.EqualTo(1.0), "3.1 m from it: all of them");
        }

        [Test]
        public void ADoorInAFaceTheGashEndsBesideIsWeakened()
        {
            ShipStructure structure = FacedBulkhead(out ShipOpening door);
            HitDamage damage = GashEndingAt(structure, 52.0);
            Assert.That(damage.Weakened, Is.EqualTo(new[] { "bulkhead_e_face" }), "the face beside its end");
            Assert.That(SinkFailures.KeptShare(structure, damage, door), Is.EqualTo(0.5), "half its heads");
        }

        [Test]
        public void HerMainsStopOnceNoBoilerRoomStaysDry()
        {
            // Her generator's steam from her stokehold: with it dry, or her water under the
            // generator's 0.5 m over its floor, her mains run; with 0.6 m over it they stop and her
            // emergency power takes over. A generator naming no boiler room runs as before.
            List<int> powers = new List<int>();
            bool[] steamed = { true, true, false };
            double[] over = { 0.4, 0.6, 0.6 };
            for (int which = 0; which < 3; which++)
            {
                ShipStructure structure = PoweredBarge(30.0, true, steamed[which]);
                ShipPower power = new ShipPower(structure, Sea());
                FloodState state = new FloodState();
                int stokehold = structure.CellNamed("stokehold");
                state.Heads = new[] { -100.0, -100.0 };
                state.Heads[stokehold] = -3.0 + over[which];
                Assert.That(structure.Cells.Count, Is.EqualTo(2), "her engine room and her stokehold");
                power.Start(state);
                FloodState next = state.Copy();
                power.Follow(state, next, 1.0);
                powers.Add(next.Power);
            }

            int main = (int)ShipPower.Power.Main;
            int emergency = (int)ShipPower.Power.Emergency;
            Assert.That(powers, Is.EqualTo(new[] { main, emergency, main }), "dry, drowned, none named");
        }

        private static SeaPhysics Sea()
        {
            return SeaPhysics.LoadDefault(TestData.Root);
        }

        /// <summary>The sea's constants with only water moving: she stays level, her cells' air free.</summary>
        private static SeaPhysics Flows()
        {
            SeaPhysics flows = SeaPhysics.LoadDefault(TestData.Root);
            flows.Attitude = false;
            flows.Air = false;
            return flows;
        }

        /// <summary>
        /// Two tanks side by side in a broad barge, the first holed to the sea at its floor and
        /// filling toward seaOverFloor over it, the second dry behind a shut door that
        /// swings open into opensToward — none for a door that slides — and gives way
        /// at collapseHead, never at 0.
        /// </summary>
        private static SinkStepper Tanks(
            double seaOverFloor, string opensToward = "", double collapseHead = CollapseHead)
        {
            BoxBarge barge = new BoxBarge(1000.0, 1000.0, 40.0, seaOverFloor, 10.0);
            barge.SectionLength = 250.0;
            barge.Cell("wet", new Vec3(0.0, Floor, 0.0), new Vec3(10.0, 0.0, 10.0));
            barge.Cell("dry", new Vec3(10.0, Floor, 0.0), new Vec3(20.0, 0.0, 10.0));
            barge.Hole("wet", new Vec3(5.0, Floor, 5.0), 0.1, true);
            ShipOpening door = new ShipOpening();
            door.Name = "door";
            door.Kind = ShipOpening.OpeningKind.Door;
            door.Joins = new List<string> { "wet", "dry" };
            door.Centre = new Vec3(10.0, Floor + 1.0, 5.0);
            door.Size = new Vec3(0.0, 2.0, 1.0);
            door.Starts = ShipOpening.OpeningStart.Shut;
            door.LeakHead = LeakHead;
            door.CollapseHead = collapseHead;
            door.LeakArea = 0.005;
            door.OpensToward = opensToward;
            barge.Openings.Add(door);
            ShipStructure structure = barge.Structure();

            // Her keel 20 m under the tanks' floor: the sea stands seaOverFloor over it.
            foreach (HullSection section in structure.Sections)
            {
                Vec2[] outline = (Vec2[])section.Outline.Clone();
                for (int at = 0; at < outline.Length; at++)
                {
                    outline[at] = outline[at] + new Vec2(0.0, Floor - barge.Keel());
                }

                section.Outline = outline;
            }

            structure.KeelY = Floor;
            structure.WaterlineY = Floor + seaOverFloor;
            Vec3 centre = structure.Mass[0].Centre;
            structure.Mass[0].Centre = new Vec3(centre.X, Floor + 5.0, centre.Z);
            return new SinkStepper(structure, new HitDamage(), Flows());
        }

        /// <summary>
        /// A barge whose generator room is holed: its generator drowned once 0.5 m stands over
        /// its foot, its emergency power lighting the room for minutes; with a dry
        /// stokehold aft of it when stokehold, its boilers raising the generator's steam
        /// when steamed.
        /// </summary>
        private static ShipStructure PoweredBarge(double minutes, bool stokehold = false, bool steamed = false)
        {
            BoxBarge barge = new BoxBarge(40.0, 10.0, 8.0, 3.0, 3.0);
            barge.SectionLength = 2.0;
            FloodCell room = barge.Cell("engine_room", new Vec3(-5.0, -3.0, -5.0), new Vec3(5.0, 1.0, 5.0));
            if (stokehold)
            {
                barge.Cell("stokehold", new Vec3(5.0, -3.0, -5.0), new Vec3(15.0, 1.0, 5.0));
            }

            room.Rooms = new List<string> { "engine room" };
            barge.Hole("engine_room", new Vec3(0.0, -3.0, 0.0), 0.05, true);
            barge.Vent("engine_room", new Vec3(0.0, 1.0, 0.0), 0.5);
            ShipFitting generator = new ShipFitting();
            generator.Kind = ShipFitting.FittingKind.Generator;
            generator.Name = "generator";
            generator.Cell = "engine_room";
            generator.Base = new Vec3(0.0, -3.0, 2.0);
            generator.DrownsAt = 0.5;
            generator.ListLimitDeg = 25.0;
            generator.TrimLimitDeg = 12.0;
            generator.RecoversDeg = 3.0;
            generator.EmergencyMinutes = minutes;
            generator.EmergencyCells = new List<string> { "engine_room" };
            if (steamed)
            {
                generator.BoilerCells = new List<string> { "stokehold" };
            }

            barge.Fittings.Add(generator);
            return barge.Structure();
        }

        /// <summary>A structure with a pump in its generator's room lifting rate m³ a second.</summary>
        private static ShipStructure Pumped(ShipStructure structure, double rate)
        {
            ShipFitting pump = new ShipFitting();
            pump.Kind = ShipFitting.FittingKind.Pump;
            pump.Name = "pump";
            pump.Cell = "engine_room";
            pump.Rate = rate;
            structure.Fittings.Add(pump);
            return structure;
        }

        /// <summary>
        /// A bulkhead and the stretch of it in a bunker's face, 2.5 m aft of its line, a door in
        /// that stretch.
        /// </summary>
        private static ShipStructure FacedBulkhead(out ShipOpening door)
        {
            ShipStructure structure = new ShipStructure();
            ShipWall bulkhead = new ShipWall();
            bulkhead.Name = "bulkhead_e";
            bulkhead.At = 54.0;
            bulkhead.Cells = new List<string> { "room", "tunnel" };
            ShipWall face = new ShipWall();
            face.Name = "bulkhead_e_face";
            face.At = 51.5;
            face.Cells = new List<string> { "tunnel", "next_room" };
            foreach (ShipWall wall in new[] { bulkhead, face })
            {
                wall.Axis = ShipWall.WallAxis.Across;
                wall.Span = new Vec2(-10.0, 10.0);
                wall.Bottom = -19.0;
                wall.Top = -3.0;
            }

            structure.Walls = new List<ShipWall> { bulkhead, face };
            door = new ShipOpening();
            door.Joins = new List<string> { "next_room", "tunnel" };
            door.Centre = new Vec3(51.5, -17.0, 2.875);
            door.Size = new Vec3(0.0, 2.1, 1.1);
            return structure;
        }

        /// <summary>
        /// The damage of a gash whose aft end is at endX on her starboard shell, its walls
        /// within a metre of either end weakened to half (HitMapper.Weaken, private there as in
        /// the Godot game, whose test calls it all the same).
        /// </summary>
        private static HitDamage GashEndingAt(ShipStructure structure, double endX)
        {
            HitDamage damage = new HitDamage();
            damage.WeakenedTo = 0.5;
            double[] ends = { endX, -17.0, 9.0, endX + 60.0, -17.0, 9.0 };
            MethodInfo? weaken = typeof(HitMapper).GetMethod("Weaken", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(weaken, Is.Not.Null, "HitMapper.Weaken");
            weaken!.Invoke(null, new object[] { structure, 1.0, ends, damage });
            return damage;
        }

        /// <summary>
        /// The first second, in a bake run to its end, an event of a kind names a thing — a
        /// state's own second, as the bake has it; -1 for none.
        /// </summary>
        private static double When(SinkBake bake, SinkTimeline.EventKind kind, string named)
        {
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind == kind && happened.Name == named)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }

        /// <summary>
        /// The head of water across the door in a bake's state at a second: the wet tank's
        /// over the dry one's, each no lower than the door's sill.
        /// </summary>
        private static double AcrossAt(SinkBake bake, double seconds)
        {
            int state = bake.Times().IndexOf(seconds);
            Assert.That(state, Is.Not.EqualTo(-1), "a state stands at " + seconds + " s");
            List<double> heads = bake.Heads();
            return Math.Max(heads[state * 2], Floor) - Math.Max(heads[(state * 2) + 1], Floor);
        }

        /// <summary>
        /// A barge 40 m long holed in a room across her forward of amidships, a funnel on her
        /// deck funnelX along her stayed to trimDeg of trim, and — over her deck, forward of
        /// the funnel — a roof too light for it.
        /// </summary>
        private static ShipStructure TrimmingBarge(double funnelX, double trimDeg)
        {
            BoxBarge barge = new BoxBarge(40.0, 10.0, 8.0, 3.0, 3.5);
            barge.SectionLength = 1.0;
            barge.Cell("bow_room", new Vec3(10.0, -3.0, -5.0), new Vec3(20.0, 5.0, 5.0));
            barge.Hole("bow_room", new Vec3(15.0, -3.0, 0.0), 0.5, true);
            barge.Vent("bow_room", new Vec3(15.0, 5.0, 0.0), 0.5);
            ShipFitting funnel = new ShipFitting();
            funnel.Kind = ShipFitting.FittingKind.Funnel;
            funnel.Name = "funnel";
            funnel.Base = new Vec3(funnelX, 5.0, 0.0);
            funnel.Height = 5.0;
            funnel.Radius = 0.5;
            funnel.ListLimitDeg = 60.0;
            funnel.TrimLimitDeg = trimDeg;
            funnel.FallTime = 1.0;
            funnel.Crushes = new List<string> { "roof" };
            barge.Fittings.Add(funnel);
            return barge.Structure();
        }
    }
}

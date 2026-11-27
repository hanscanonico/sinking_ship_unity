using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_failures.gd. §5b.4 layer 1: things that
    /// give way (SinkFailures, §5b.1) — a collapse is one-way; her generator, stopped by a
    /// list, runs again only once she is back within its margin; her pumps lift water only
    /// while it runs; her mains stop once no boiler room stays dry; and a door in a wall the
    /// hit weakened keeps the share of its heads the hit left it. Box barges broad and deep
    /// enough that their tanks' water barely moves the sea up them, with the attitude and air
    /// stages off where the heads are the point (§5b.3).
    /// Of test_a_collapse_is_one_way only what steps the SinkStepper is here: that it gives
    /// way once is read off a SinkBake's events. Of
    /// test_a_door_in_a_face_out_of_the_gash_s_reach_keeps_its_heads and
    /// test_a_door_in_a_face_the_gash_ends_beside_is_weakened only what asks SinkFailures is
    /// here, the wall the gash weakens named by hand: which wall a gash's end weakens is
    /// HitMapper's to say.
    /// test_door_leaks_then_collapses_at_its_heads,
    /// test_a_door_that_never_gives_way_still_leaks_at_its_head,
    /// test_hinged_door_opens_with_the_flow_and_holds_against_it,
    /// test_funnel_falls_along_world_down, test_generator_cell_flooding_puts_the_lights_out and
    /// test_a_pump_beats_a_hole_while_its_generator_runs read a bake (SinkBake, SinkTimeline,
    /// ported since) and are not ported yet;
    /// test_funnel_on_the_wheelhouse_collapses_its_roof for those and SinkSchedule, MustSink
    /// and ShipLayout.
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

        [Test]
        public void ACollapseIsOneWay()
        {
            // Once given way the door stays open: the tanks come level through it, nothing stands
            // across it any more, and it is still open.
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
        public void ADoorInAFaceOutOfTheGashsReachKeepsItsHeads()
        {
            ShipStructure structure = FacedBulkhead(out ShipOpening door);

            // A gash ending at 54.6: the bulkhead beside its end, as HitMapper finds it.
            HitDamage damage = GashWeakening("bulkhead_e");
            Assert.That(SinkFailures.KeptShare(structure, damage, door), Is.EqualTo(1.0), "3.1 m from it: all of them");
        }

        [Test]
        public void ADoorInAFaceTheGashEndsBesideIsWeakened()
        {
            ShipStructure structure = FacedBulkhead(out ShipOpening door);

            // A gash ending at 52.0: the face beside its end, as HitMapper finds it.
            HitDamage damage = GashWeakening("bulkhead_e_face");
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

        /// <summary>The damage of a gash that weakened one wall to half.</summary>
        private static HitDamage GashWeakening(string wall)
        {
            HitDamage damage = new HitDamage();
            damage.WeakenedTo = 0.5;
            damage.Weakened.Add(wall);
            return damage;
        }
    }
}

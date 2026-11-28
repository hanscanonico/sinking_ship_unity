using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_surfaces.gd. Surfaces as the steamer's
    /// spatial authority: heights, steps, falls, landings and the wet test, all asked of
    /// Surfaces.
    /// Where the Godot suite takes a match only for its pose, its schedule or its surfaces
    /// and never steps it, the schedule is built here as a match builds it
    /// (TestData.MatchSchedule) and the surfaces honour its first pose (TestData.MatchSurfaces).
    /// Left out until MatchSim is ported, each stepping a match:
    /// test_walking_off_the_boat_deck_lands_on_the_main_deck,
    /// test_landing_stagger_scales_with_the_drop,
    /// test_a_fall_past_every_surface_reaches_the_sea,
    /// test_walls_stop_bodies_and_shoves,
    /// test_a_stacked_shove_never_carries_a_body_through_a_wall,
    /// test_a_body_slammed_up_a_stair_is_held_on_it,
    /// test_doorway_passes_one_body_at_a_time,
    /// test_falling_into_a_companionway_lands_on_the_stair and
    /// test_room_is_wet_when_its_cell_water_is_above_its_floor; and the second half of
    /// test_stacked_floors_pick_the_one_underfoot, three bodies stood one over another for
    /// a second of a match (its first half, asked of Surfaces, is here).
    /// </summary>
    public class SurfacesTests
    {
        private static ShipLayout Steamer()
        {
            return TestData.Layout("steamer");
        }

        private static int Platform(string platformName)
        {
            return TestData.PlatformNamed(Steamer(), platformName);
        }

        /// <summary>
        /// The steamer's ramp whose start end joins one surface and end end joins another, as a
        /// surface number.
        /// </summary>
        private static int RampBetween(Surfaces surfaces, int start, int end)
        {
            int ramps = Steamer().Ramps.Count;
            for (int ramp = 0; ramp < ramps; ramp++)
            {
                int surface = surfaces.RampSurface(ramp);
                int[] joined = surfaces.Joins(surface);
                if (joined[0] == start && joined[1] == end)
                {
                    return surface;
                }
            }

            return Surfaces.None;
        }

        [Test]
        public void RampHeightInterpolates()
        {
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            Assert.That(layout.Ramps.Count, Is.GreaterThan(0));
            for (int rampIndex = 0; rampIndex < layout.Ramps.Count; rampIndex++)
            {
                ShipRamp ramp = layout.Ramps[rampIndex];
                int surface = surfaces.RampSurface(rampIndex);
                Vec3 start = ramp.EndPoint(0).Held();
                Vec3 end = ramp.EndPoint(1).Held();
                foreach (double weight in new[] { 0.0, 0.25, 0.5, 0.75, 1.0 })
                {
                    Vec3 point = start.Lerp(end, weight).Held();
                    double expected = SimMath.Lerp(ramp.StartHeight, ramp.EndHeight, weight);
                    Assert.That(
                        surfaces.HeightAt(surface, point),
                        Is.EqualTo(expected).Within(0.0001),
                        "ramp " + rampIndex + " at " + TestData.Text(weight));
                }

                // Halfway up, standing on it, the ramp is what is underfoot.
                Vec3 middle = start.Lerp(end, 0.5).Held();
                middle = middle.WithY(surfaces.HeightAt(surface, middle)).Held();
                Assert.That(surfaces.Under(middle, TestData.Rules().StepHeight), Is.EqualTo(surface));
            }
        }

        [Test]
        public void StepHeightPicksUpperOrLower()
        {
            Surfaces surfaces = TestData.Surfaces(Steamer());
            double step = TestData.Rules().StepHeight;
            int mainDeck = Platform("main deck");
            int boatDeck = Platform("boat deck");

            // A ramp from the main deck up to the boat deck stands on the main deck.
            int ramp = RampBetween(surfaces, boatDeck, mainDeck);
            Assert.That(ramp, Is.Not.EqualTo(Surfaces.None));
            ShipRamp layoutRamp = Steamer().Ramps[ramp - surfaces.PlatformCount()];
            Vec3 foot = layoutRamp.EndPoint(1).Held();
            Vec3 head = layoutRamp.EndPoint(0).Held();
            double rise = head.Y - foot.Y;
            Vec3 low = foot.Lerp(head, step * 0.5 / rise).Held();
            Vec3 high = foot.Lerp(head, step * 2.0 / rise).Held();
            low = low.WithY(0.0);
            high = high.WithY(0.0);
            Assert.That(surfaces.Under(low, step), Is.EqualTo(ramp), "the ramp within a step above: up onto it");
            Assert.That(surfaces.Under(high, step), Is.EqualTo(mainDeck), "the ramp out of a step's reach: stay low");
            high = high.WithY(surfaces.HeightAt(ramp, high)).Held();
            Assert.That(surfaces.Under(high, step), Is.EqualTo(ramp), "standing on the ramp: the ramp");

            // Where the boat deck stands over the main deck, the feet decide which.
            Vec3 over = new Vec3(-5.0, 0.0, -2.5);
            Assert.That(surfaces.Under(over, step), Is.EqualTo(mainDeck));
            over = over.WithY(surfaces.HeightAt(boatDeck, over)).Held();
            Assert.That(surfaces.Under(over, step), Is.EqualTo(boatDeck));
            over = over.WithY(over.Y - (step * 2.0)).Held();
            Assert.That(surfaces.Under(over, step), Is.EqualTo(Surfaces.None), "between the two: falling");
            over = over.WithY(over.Y - (step * 0.5)).Held();
            Assert.That(surfaces.Landing(over), Is.EqualTo(mainDeck), "and it lands on the main deck");
        }

        [Test]
        public void SternDownScenarioFloodsThePoopDeckFirst()
        {
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            int poopDeck = Platform("poop deck");
            int forecastle = Platform("forecastle");
            SinkScenario bowDown = TestData.FixtureScenario("steamer");

            // The shipped scenario with its trim and heel signs flipped: by the stern, the
            // other way over.
            List<double[]> rows = new List<double[]>();
            foreach (SinkKeyframe keyframe in bowDown.Keyframes)
            {
                rows.Add(new[] { keyframe.At, keyframe.Sink, -keyframe.TrimDeg, -keyframe.HeelDeg });
            }

            SinkScenario sternDown = TestData.ScenarioOf(rows.ToArray(), bowDown.StartsAt);

            // Per scenario: the first platform under, and when each end deck goes under. The
            // lower deck floods first either way (rev 3); which end deck follows is the sign.
            List<int> firsts = new List<int>();
            List<Dictionary<int, int>> ends = new List<Dictionary<int, int>>();
            int[] endDecks = { poopDeck, forecastle };
            foreach (SinkScenario scenario in new[] { sternDown, bowDown })
            {
                SinkSchedule schedule = new SinkSchedule(scenario, layout.Freeboard, SeedStreams.Derive(1, "sink"));
                int first = Surfaces.None;
                Dictionary<int, int> under = new Dictionary<int, int> { { poopDeck, -1 }, { forecastle, -1 } };

                // An authored scenario keeps no per-cell water, so a floor under her waterline —
                // the stokehold's (#74) — is under the sea from the start: no deck going under.
                List<byte> already = new List<byte>();
                for (int platform = 0; platform < layout.Platforms.Count; platform++)
                {
                    already.Add(surfaces.Flooded(platform, schedule.PoseAt(0)) ? (byte)1 : (byte)0);
                }

                for (int tick = 0; tick < 240 * Ticks.Rate; tick++)
                {
                    ShipPose pose = schedule.PoseAt(tick);
                    for (int platform = 0; platform < layout.Platforms.Count; platform++)
                    {
                        if (first == Surfaces.None && already[platform] == 0 && surfaces.Flooded(platform, pose))
                        {
                            first = platform;
                        }
                    }

                    foreach (int platform in endDecks)
                    {
                        if (under[platform] == -1 && surfaces.Flooded(platform, pose))
                        {
                            under[platform] = tick;
                        }
                    }
                }

                firsts.Add(first);
                ends.Add(under);
            }

            for (int index = 0; index < 2; index++)
            {
                Assert.That(firsts[index], Is.Not.EqualTo(Surfaces.None));
                if (firsts[index] != Surfaces.None)
                {
                    Assert.That(layout.Platforms[firsts[index]].Height, Is.LessThan(0.0), "the lower deck goes first");
                }
            }

            Assert.That(ends[0][poopDeck], Is.LessThan(ends[0][forecastle]), "stern down: the poop deck before the bow");
            Assert.That(ends[1][forecastle], Is.LessThan(ends[1][poopDeck]), "bow down: the forecastle before the stern");
            double sternFirst = layout.Platforms[firsts[0]].Area.GetCenter().X;
            double bowFirst = layout.Platforms[firsts[1]].Area.GetCenter().X;
            Assert.That(sternFirst, Is.LessThan(bowFirst), "and the lower deck floods from the end that goes down");
        }

        /// <summary>
        /// A deck 20 × 12 m with walls 0.2 m thick standing on it: one along x = 0 with a
        /// doorway 1.1 m wide across z = 0, one along z = 3 from it to x = -6 making a
        /// corner, and one along z = -3 with a slot 0.6 m wide — narrower than a body.
        /// </summary>
        private static ShipLayout WalledLayout()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-10.0, -6.0, 20.0, 12.0);
            layout.Platforms = new List<ShipPlatform> { deck };
            List<ShipBlocker> blockers = new List<ShipBlocker>();
            foreach (Rect2 area in new[]
            {
                new Rect2(-0.1, -6.0, 0.2, 5.45),
                new Rect2(-0.1, 0.55, 0.2, 5.45),
                new Rect2(-6.0, 2.9, 6.1, 0.2),
                new Rect2(-6.0, -3.1, 2.7, 0.2),
                new Rect2(-2.7, -3.1, 2.6, 0.2),
            })
            {
                ShipBlocker wall = new ShipBlocker();
                wall.Area = area;
                wall.Top = 2.5;
                blockers.Add(wall);
            }

            layout.Blockers = blockers;
            layout.Spawns = new List<Vec3> { Vec3.Zero, Vec3.Zero, Vec3.Zero };
            return layout;
        }

        [Test]
        public void StackedFloorsPickTheOneUnderfoot()
        {
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            double step = TestData.Rules().StepHeight;

            // Abaft the funnel, to port: a lower-deck cabin, the main deck over it (a deckhouse
            // cabin's floor) and the boat deck over that, one above another.
            double x = -6.3;
            double z = -2.5;
            double[] heights = { -2.6, 0.0, 2.5 };
            string[] floors = { "lower deck", "main deck", "boat deck" };
            for (int index = 0; index < heights.Length; index++)
            {
                double height = heights[index];
                int surface = surfaces.Under(new Vec3(x, height, z).Held(), step);
                Assert.That(TestData.NameOf(layout, surface), Is.EqualTo(floors[index]), "feet at " + TestData.Text(height));
            }

            Assert.That(surfaces.Under(new Vec3(x, -1.3, z).Held(), step), Is.EqualTo(Surfaces.None), "between: falling");
            Assert.That(TestData.NameOf(layout, surfaces.Landing(new Vec3(x, -1.3, z).Held())), Is.EqualTo("lower deck"));
            Assert.That(TestData.NameOf(layout, surfaces.Landing(new Vec3(x, 1.0, z).Held())), Is.EqualTo("main deck"));
        }

        [Test]
        public void AFloorUnderTheSeaInADryCellIsDry()
        {
            // A dry cell's water stands at its floor: the stokehold's tank top, under the sea
            // outside, is dry before the hit — never wet by its height's last bit (#74).
            ShipLayout layout = Steamer();
            SinkSchedule schedule = TestData.MatchSchedule(
                layout, TestData.Scenario("steamer_open_sea"), 1, TestData.MatchHit(1));
            ShipPose pose = schedule.PoseAt(0);
            Surfaces surfaces = TestData.MatchSurfaces(layout, pose);
            int stokehold = Platform("stokehold");
            Assert.That(surfaces.WorldHeight(stokehold, pose), Is.LessThan(0.0), "her tank top under the sea");
            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                Assert.That(
                    surfaces.Flooded(platform, pose), Is.False, layout.Platforms[platform].Name + " dry before the hit");
            }
        }

        /// <summary>
        /// A room's floor lies in one cell of hers (FloodCell), its area out to its walls'
        /// middles, where the cells past them begin: whether water stands anywhere on it (#311)
        /// is read in its own cell alone. The steamer's cabin corridor trimmed by the head, its
        /// lowest corners forward on the cell past its fore wall: water there leaves the
        /// corridor's floor dry; its own cell's water over that corner wets it.
        /// </summary>
        [Test]
        public void ARoomSFloorIsWetByItsOwnCellSWaterAlone()
        {
            ShipLayout layout = Steamer();
            ShipRoom? corridor = null;
            foreach (ShipRoom room in layout.Rooms)
            {
                if (corridor == null && room.Name == "cabin corridor")
                {
                    corridor = room;
                }
            }

            Rect2 area = corridor!.Area;
            double height = corridor.FloorHeight;
            Vec3 middle = new Vec3(area.GetCenter().X, height, area.GetCenter().Y).Held();
            Vec3 fore = new Vec3(area.End.X, height, area.Position.Y).Held();
            ShipPose start = TestData.MatchPose(layout, new SinkScenario());
            Surfaces surfaces = TestData.MatchSurfaces(layout, start);
            ShipPose trimmed = ByTheHead(start, 2.0);
            int own = trimmed.CellAt(middle);
            int past = trimmed.CellAt(fore);
            Assert.That(past, Is.Not.EqualTo(own), "its fore corners lie in the cell past its fore wall");
            Assert.That(past, Is.Not.EqualTo(CellMap.None));
            Assert.That(surfaces.FloorWet(area, height, trimmed), Is.False, "dry, every cell dry");
            ShipPose nextDoor = WithLevel(trimmed, past, trimmed.WorldHeight(fore) + 1.0);
            Assert.That(surfaces.Wet(fore, nextDoor), Is.True, "water past its wall over its fore corner");
            Assert.That(surfaces.FloorWet(area, height, nextDoor), Is.False, "its floor dry all the same");
            ShipPose ownWater = WithLevel(trimmed, own, trimmed.WorldHeight(fore) + 0.05);
            Assert.That(surfaces.FloorWet(area, height, ownWater), Is.True, "its own cell's water over it");
        }

        /// <summary>
        /// A pose — her cells' — trimmed so many degrees by the head, each cell's water at its
        /// floor's lowest corner: dry, as SinkSchedule has an authored pose's cells. Worked out
        /// here, as it works them out, because it keeps cells only for a sinking with no
        /// keyframes: a trimmed one has the sea in her.
        /// </summary>
        private static ShipPose ByTheHead(ShipPose pose, double trimDeg)
        {
            ShipPose made = TestData.CopyOf(pose);
            made.Transform = new Transform3D(new Basis(Vec3.Back, -SimMath.DegToRad(trimDeg)), pose.Transform.Origin);
            List<double> levels = new List<double>();
            for (int cell = 0; cell < pose.Cells!.Count(); cell++)
            {
                Aabb box = pose.Cells.BoxOf(cell);
                double lowest = double.PositiveInfinity;
                foreach (Vec3 corner in new[]
                {
                    box.Position,
                    box.Position + new Vec3(box.Size.X, 0.0, 0.0),
                    box.Position + new Vec3(0.0, 0.0, box.Size.Z),
                    box.Position + new Vec3(box.Size.X, 0.0, box.Size.Z),
                })
                {
                    lowest = SimMath.Min(lowest, made.WorldHeight(corner.Held()));
                }

                levels.Add(lowest);
            }

            made.Levels = levels.ToArray();
            return made;
        }

        /// <summary>A copy of a pose with a cell's water at a world height.</summary>
        private static ShipPose WithLevel(ShipPose pose, int cell, double level)
        {
            ShipPose made = TestData.CopyOf(pose);
            double[] levels = (double[])pose.Levels.Clone();
            levels[cell] = level;
            made.Levels = levels;
            return made;
        }

        /// <summary>The feet of a swimmer below the steamer's starboard boarding ladder, at its middle.</summary>
        private static Vec3 BelowTheLadder(ShipLadder ladder, ShipPose pose, BrawlRules rules)
        {
            Vec2 middle = ((ladder.From + ladder.To).Held() * 0.5).Held();
            double outboard = ladder.From.Y + rules.BodyRadius + 0.2;
            return new Vec3(
                middle.X, pose.WaterHeight(new Vec3(middle.X, 0.0, outboard).Held()) - rules.SwimDepth, outboard).Held();
        }

        [Test]
        public void ALadderClimbsOutOfReachAndOnlyWhereItHangs()
        {
            // At the start the main deck stands 3.4 m out of the sea, past any edge's reach:
            // up the starboard boarding ladder, and nowhere else along that side.
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            ShipPose pose = TestData.MatchPose(layout, TestData.FixtureScenario("steamer"));
            ShipLadder ladder = layout.Ladders[1];
            Vec3 feet = BelowTheLadder(ladder, pose, rules);
            Surfaces.Climb? climb = surfaces.ClimbOut(feet, new Vec2(0.0, -1.0), pose, rules, rules.ClimbReach);
            Assert.That(climb, Is.Not.Null, "up the ladder");
            Assert.That(TestData.NameOf(layout, climb!.Surface), Is.EqualTo("main deck"));
            Assert.That(climb.Stand.Y, Is.EqualTo(0.0));
            Assert.That(
                surfaces.ClimbOut(feet, new Vec2(0.0, 1.0), pose, rules, rules.ClimbReach), Is.Null, "facing away");
            Vec3 aft = (feet + new Vec3(-4.0, 0.0, 0.0)).Held();
            Assert.That(
                surfaces.ClimbOut(aft, new Vec2(0.0, -1.0), pose, rules, rules.ClimbReach), Is.Null, "away from it");
            Surfaces.Climb? found = surfaces.NearestClimb(aft, pose, rules, 10.0, rules.ClimbReach);
            Assert.That(found, Is.Not.Null, "the ladder is the nearest way out");
            Assert.That(found!.Stand.X, Is.EqualTo(ladder.From.X).Within(0.0001), "its nearer, after end");
        }

        [Test]
        public void TheShipIsSunkOnlyWhenEverySurfaceIs()
        {
            Surfaces surfaces = TestData.Surfaces(Steamer());
            SinkSchedule schedule = new SinkSchedule(TestData.FixtureScenario("steamer"), Steamer().Freeboard, new SimRng());
            double depth = TestData.Rules().WadeDepth;
            Assert.That(surfaces.Sunk(schedule.PoseAt(0), depth), Is.False);
            Assert.That(surfaces.Sunk(schedule.PoseAt(150 * Ticks.Rate), depth), Is.False);
            Assert.That(surfaces.Sunk(schedule.PoseAt(240 * Ticks.Rate), depth), Is.True, "after the plunge");
        }

        [Test]
        public void SunkPassesOverACollapsedPlatform()
        {
            // The flat deck 1 m under the sea, and a roof standing 3 m over its middle: the
            // ship is not sunk while the roof stands, and is once it has collapsed.
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "roof";
            roof.Area = new Rect2(-1.0, -1.0, 2.0, 2.0);
            roof.Height = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>(layout.Platforms);
            platforms.Add(roof);
            layout.Platforms = platforms;
            Surfaces surfaces = TestData.Surfaces(layout);
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard + 1.0, 0.0, 0.0 } });
            ShipPose pose = TestData.CopyOf(TestData.MatchPose(layout, sinking));
            double depth = TestData.Rules().WadeDepth;
            Assert.That(surfaces.Sunk(pose, depth), Is.False, "the roof stands out of the sea");
            pose.Collapsed = new List<string> { "roof" };
            surfaces.Honour(pose);
            Assert.That(surfaces.Sunk(pose, depth), Is.True, "gone, it is nothing standing");
        }

        [Test]
        public void ACollapsedDeckTakesItsLadder()
        {
            // Below the starboard boarding ladder, with the main deck collapsed under the pose:
            // no way up it, and it is nobody's nearest way out.
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            ShipPose pose = TestData.CopyOf(TestData.MatchPose(layout, TestData.FixtureScenario("steamer")));
            ShipLadder ladder = layout.Ladders[1];
            Vec3 feet = BelowTheLadder(ladder, pose, rules);
            Assert.That(
                surfaces.ClimbOut(feet, new Vec2(0.0, -1.0), pose, rules, rules.ClimbReach), Is.Not.Null, "up it, standing");
            pose.Collapsed = new List<string> { "main deck" };
            surfaces.Honour(pose);
            Assert.That(
                surfaces.ClimbOut(feet, new Vec2(0.0, -1.0), pose, rules, rules.ClimbReach), Is.Null, "not up it, gone");
            Assert.That(surfaces.NearestClimb(feet, pose, rules, 10.0, rules.ClimbReach), Is.Null, "nor anywhere near");
        }

        /// <summary>
        /// Honour keeps the broken spans it is handed, not the caller's list: the same list
        /// edited in place between two calls, under the same pose, masks afresh.
        /// </summary>
        [Test]
        public void HonourSeesABrokenListEditedInPlace()
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(TestData.Layout("flat_deck"));
            ShipPose pose = TestData.MatchPose(TestData.Layout("flat_deck"));

            // A little into the flat deck's starboard span aft of the gap, span 2.
            double into = TestData.Layout("flat_deck").Platforms[0].Area.End.Y - rules.BodyRadius + 0.1;
            Vec3 starboard = new Vec3(-8.0, 0.0, into).Held();
            List<int> broken = new List<int>();
            surfaces.Honour(pose, broken);
            Assert.That(
                surfaces.RailContacts(starboard, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight).Count,
                Is.EqualTo(1),
                "it stands");
            broken.Add(2);
            surfaces.Honour(pose, broken);
            Assert.That(
                surfaces.RailContacts(starboard, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight),
                Is.Empty,
                "broken");
            broken.Clear();
            surfaces.Honour(pose, broken);
            Assert.That(
                surfaces.RailContacts(starboard, rules.BodyRadius, 0, rules.StepHeight, rules.RailingHeight).Count,
                Is.EqualTo(1),
                "whole again");
        }

        [Test]
        public void NobodyClimbsOntoARoundBlockerTop()
        {
            // The sea 0.4 m under the steamer's funnel top, everything else long under: a
            // swimmer pressing into the funnel finds no way up it.
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            ShipBlocker funnel = layout.Blockers[0];
            Assert.That(funnel.Shape, Is.EqualTo(ShipBlocker.BlockerShape.Cylinder));
            double sea = funnel.Top - 0.4;
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard + sea, 0.0, 0.0 } });
            ShipPose pose = TestData.MatchPose(layout, sinking);
            Vec2 beside = (funnel.Centre + new Vec2(0.0, funnel.Radius + rules.BodyRadius + 0.05).Held()).Held();
            Vec3 feet = new Vec3(beside.X, sea - rules.SwimDepth, beside.Y).Held();
            Assert.That(
                surfaces.ClimbOut(feet, new Vec2(0.0, -1.0), pose, rules, rules.ClimbReach), Is.Null, "not up a funnel");
            Assert.That(
                surfaces.NearestClimb(feet, pose, rules, 10.0, rules.ClimbReach), Is.Null, "nor is it a way out");
        }

        [Test]
        public void LineOfSightIsBlockedByWallsNotByDoorways()
        {
            double eye = 1.6;
            Surfaces walled = TestData.Surfaces(WalledLayout());
            ShipPose level = TestData.MatchPose(TestData.Layout("flat_deck"));

            // Across the wall along x = 0: through its doorway, square or slanting, and not
            // through the wall beside it — from either end.
            Vec3[] through = { new Vec3(-3.0, eye, 0.0).Held(), new Vec3(3.0, eye, 0.0).Held() };
            Vec3[] slanting = { new Vec3(-3.0, eye, -0.3).Held(), new Vec3(3.0, eye, 0.3).Held() };
            Vec3[] walledOff = { new Vec3(-3.0, eye, -2.0).Held(), new Vec3(3.0, eye, -2.0).Held() };
            foreach (Vec3[] pair in new[] { through, slanting })
            {
                string told = "[" + TestData.Text(pair[0]) + ", " + TestData.Text(pair[1]) + "]";
                Assert.That(walled.LineOfSight(pair[0], pair[1], level), Is.True, told + ": the doorway");
                Assert.That(walled.LineOfSight(pair[1], pair[0], level), Is.True, told + ": back");
            }

            Assert.That(walled.LineOfSight(walledOff[0], walledOff[1], level), Is.False, "the wall");
            Assert.That(walled.LineOfSight(walledOff[1], walledOff[0], level), Is.False, "the wall, back");
            Vec3 lowWall = new Vec3(-1.0, 3.0, -2.0);
            Assert.That(walled.LineOfSight(lowWall, (walledOff[1] + (Vec3.Up * 1.5)).Held(), level), Is.True, "over");

            // A crate between two bodies hides neither, even with their eyes under its lid.
            BrawlRules rules = TestData.Rules();
            List<ShipProp> crates = new List<ShipProp> { TestData.Crate(Vec3.Zero) };
            ShipLayout crated = TestData.Crated(crates);
            Surfaces cargo = TestData.Surfaces(crated);
            cargo.Honour(level, new List<int>(), PropState.FromLayout(crated));
            Vec3 beside = new Vec3(crates[0].Radius, 0.0, 0.0).Held();
            Assert.That(
                cargo.ObstacleContacts(beside, rules.BodyRadius, rules.BodyHeight, rules.StepHeight),
                Is.Not.Empty,
                "the crate stands there");
            double underLid = crates[0].Height * 0.5;
            Assert.That(
                cargo.LineOfSight(new Vec3(-3.0, underLid, 0.0).Held(), new Vec3(3.0, underLid, 0.0).Held(), level),
                Is.True,
                "the crate");

            // On the steamer: the main deck hides the lower deck under it, the opening over the
            // forward companionway does not, nor does a deck once it has collapsed.
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose calm = TestData.MatchPose(layout);
            Vec3 onDeck = new Vec3(8.0, eye, 1.45).Held();
            Assert.That(surfaces.LineOfSight(onDeck, new Vec3(6.0, -2.6 + eye, 1.45).Held(), calm), Is.False, "a deck");
            Assert.That(
                surfaces.LineOfSight(onDeck, new Vec3(12.6, -2.6 + eye, 1.45).Held(), calm), Is.True, "down the stair");
            Vec3 inWheelhouse = new Vec3(-2.5, 2.5 + eye, 0.0).Held();
            Vec3 onBridge = new Vec3(-2.5, 4.7 + eye, 0.0).Held();
            Assert.That(surfaces.LineOfSight(inWheelhouse, onBridge, calm), Is.False, "the bridge over it");
            ShipPose gone = TestData.CopyOf(TestData.MatchPose(layout));
            gone.Collapsed = new List<string> { "bridge" };
            Assert.That(surfaces.LineOfSight(inWheelhouse, onBridge, gone), Is.True, "the bridge collapsed");

            // From the poop deck's rail, a swimmer under the side is behind the hull; one well
            // off it is in plain view.
            Vec3 atTheRail = new Vec3(-17.0, 1.2 + eye, 4.0).Held();
            Vec3 underTheSide = new Vec3(-17.0, -layout.Freeboard + 0.15, 5.0).Held();
            Assert.That(surfaces.LineOfSight(atTheRail, underTheSide, calm), Is.False, "the hull");
            Vec3 offTheSide = new Vec3(-17.0, -layout.Freeboard + 0.15, 12.0).Held();
            Assert.That(surfaces.LineOfSight(atTheRail, offTheSide, calm), Is.True, "the open sea");
        }

        /// <summary>
        /// The tug's towing deck at its port forward corner, 0.5 m under the sea's reach: the
        /// deck x -11.6..-5.0, z -4..4, railed along z = -4; with a stair, the stair up its
        /// side, x -7.8..-5.0, z -3.5..-2.4, and the casing wall at x -5.0 beside its head — the
        /// slot between the stair's side and the railing 0.5 m wide, narrower than a body (#790).
        /// </summary>
        private static ShipLayout RailedCorner(bool stair)
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-11.6, -4.0, 6.6, 8.0);
            layout.Platforms = new List<ShipPlatform> { deck };
            ShipRailing railing = new ShipRailing();
            railing.From = new Vec2(-8.1, -4.0).Held();
            railing.To = new Vec2(-5.0, -4.0);
            layout.Railings = new List<ShipRailing> { railing };
            if (stair)
            {
                ShipRamp ramp = new ShipRamp();
                ramp.Area = new Rect2(-7.8, -3.5, 2.8, 1.1);
                ramp.Axis = ShipRamp.RampAxis.X;
                ramp.EndHeight = 2.4;
                layout.Ramps = new List<ShipRamp> { ramp };
                ShipBlocker wall = new ShipBlocker();
                wall.Area = new Rect2(-5.1, -3.6, 0.2, 3.05);
                wall.Top = 2.4;
                layout.Blockers = new List<ShipBlocker> { wall };
            }

            layout.Spawns = new List<Vec3> { new Vec3(-9.0, 0.0, 0.0) };
            return layout;
        }

        [Test]
        public void AClimbAlongARailingStandsClearOfItAndOfAStairBesideIt()
        {
            // A swimmer along the deck's railed side, just off its end, pressing along it: the climb
            // would stand it on the railing's line, which holds it 0.4 m in. On open deck it stands
            // where that leaves it; with the stair's side there, in a slot narrower than itself,
            // it finds no way up there rather than being stood inside the stair (#790).
            BrawlRules rules = TestData.Rules();
            double sea = -0.5;
            Vec3 feet = new Vec3(-4.25, sea - rules.SwimDepth, -4.0).Held();
            foreach (bool stair in new[] { false, true })
            {
                ShipLayout corner = RailedCorner(stair);
                Surfaces surfaces = TestData.Surfaces(corner);
                SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, corner.Freeboard + sea, 0.0, 0.0 } });
                ShipPose pose = TestData.MatchPose(corner, sinking);
                Surfaces.Climb? climb = surfaces.ClimbOut(feet, new Vec2(-1.0, 0.0), pose, rules, rules.ClimbReach);
                if (stair)
                {
                    Assert.That(climb, Is.Null, "no way up into the slot");
                    continue;
                }

                Assert.That(climb, Is.Not.Null, "up onto the open deck");
                if (climb == null)
                {
                    continue;
                }

                List<Surfaces.Contact> held = surfaces.RailContacts(
                    climb.Stand, rules.BodyRadius, climb.Surface, rules.StepHeight, rules.RailingHeight);
                Assert.That(held.Count, Is.EqualTo(0), "stood clear of the railing");
                Assert.That(climb.Stand.Z, Is.EqualTo(-4.0 + rules.BodyRadius).Within(0.001), "where it holds it");
                List<Surfaces.Contact> walled = surfaces.ObstacleContacts(
                    climb.Stand, rules.BodyRadius, rules.BodyHeight, rules.StepHeight);
                Assert.That(walled.Count, Is.EqualTo(0), "clear of anything else");
            }

            // Wherever along the railing's reach it stands, the open deck takes it, the railing's
            // hold met exactly — never turned away by what rounding leaves of it.
            Surfaces open = TestData.Surfaces(RailedCorner(false));
            ShipLayout layout = RailedCorner(false);
            SinkScenario level = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard + sea, 0.0, 0.0 } });
            ShipPose calm = TestData.MatchPose(layout, level);
            foreach (double side in new[] { -3.97, -3.9, -3.83, -3.7, -3.63 })
            {
                Vec3 along = new Vec3(feet.X, feet.Y, side).Held();
                Surfaces.Climb? climb = open.ClimbOut(along, new Vec2(-1.0, 0.0), calm, rules, rules.ClimbReach);
                Assert.That(climb, Is.Not.Null, "climbs at z " + TestData.Text(side));
                if (climb != null)
                {
                    Assert.That(climb.Stand.Z, Is.EqualTo(-4.0 + rules.BodyRadius).Within(0.001), "z " + TestData.Text(side));
                }
            }
        }
    }
}

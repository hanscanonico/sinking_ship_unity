using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_surfaces.gd, test for test. Surfaces as the
    /// steamer's spatial authority: heights, steps, falls, landings and the wet test, all
    /// asked of Surfaces.
    /// Where the Godot suite takes a match only for its pose, its schedule or its surfaces
    /// and never steps it, the schedule is built here as a match builds it
    /// (TestData.MatchSchedule) and the surfaces honour its first pose (TestData.MatchSurfaces).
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

            // Three bodies standing one over another stay each on its own floor.
            MatchSim sim = Sims.Sim(3, null, layout);
            for (int seat = 0; seat < 3; seat++)
            {
                Sims.Place(sim, seat, new Vec3(x, heights[seat], z));
            }

            List<SimEvent> events = Sims.Step(sim, Ticks.Rate);
            Assert.That(events, Is.Empty, "nothing happened");
            for (int seat = 0; seat < 3; seat++)
            {
                PlayerState body = sim.State.Seats[seat];
                Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
                Assert.That(body.Pos, Is.EqualTo(new Vec3(x, heights[seat], z).Held()), "seat " + seat + " where it stood");
                Assert.That(TestData.NameOf(layout, body.Surface), Is.EqualTo(floors[seat]));
            }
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

        /// <summary>
        /// Asked again further out (BotSwim's second Round), only past where it was asked before:
        /// short of the ladder the way out is still the ladder; past it, not; and with nothing
        /// further to look at, none — nothing nearer is looked at again.
        /// </summary>
        [Test]
        public void AWayOutAskedAgainIsLookedForOnlyPastWhereItWasAskedBefore()
        {
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            ShipPose pose = TestData.MatchPose(layout, TestData.FixtureScenario("steamer"));
            ShipLadder ladder = layout.Ladders[1];
            Vec3 aft = (BelowTheLadder(ladder, pose, rules) + new Vec3(-4.0, 0.0, 0.0)).Held();
            Surfaces.Climb? found = surfaces.NearestClimb(aft, pose, rules, 10.0, rules.ClimbReach);
            Assert.That(found, Is.Not.Null, "the ladder");
            Surfaces.Climb? again = surfaces.NearestClimb(aft, pose, rules, 10.0, rules.ClimbReach, 1.0);
            Assert.That(again, Is.Not.Null, "the ladder, four metres off, past a metre");
            Assert.That(again!.Stand, Is.EqualTo(found!.Stand), "the same way out");
            Surfaces.Climb? past = surfaces.NearestClimb(aft, pose, rules, 10.0, rules.ClimbReach, 6.0);
            Assert.That(past == null || past.Stand != found.Stand, Is.True, "not the ladder, past six metres");
            Assert.That(surfaces.NearestClimb(aft, pose, rules, 10.0, rules.ClimbReach, 10.0), Is.Null, "nothing past the reach");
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

        /// <summary>
        /// How far forward the steamer's deck of a name reaches, over all its pieces: a deck
        /// laid round hatches is in pieces (#148).
        /// </summary>
        private static double ForwardEnd(string platformName)
        {
            double end = double.NegativeInfinity;
            foreach (ShipPlatform platform in Steamer().Platforms)
            {
                if (platform.Name == platformName)
                {
                    end = SimMath.Max(end, platform.Area.End.X);
                }
            }

            return end;
        }

        /// <summary>A steamer match held level and unsunk, seat 1 parked out of the way on the poop.</summary>
        private static MatchSim SteamerSim()
        {
            MatchSim sim = Sims.Sim(2, null, Steamer());
            Sims.Place(sim, 1, new Vec3(-18.0, 1.2, 0.0));
            return sim;
        }

        /// <summary>
        /// Seat 0 starts standing at a point and walks a way until it lands somewhere; returns
        /// the events of the walk.
        /// </summary>
        private static List<SimEvent> WalkOff(MatchSim sim, Vec3 from, Vec2 direction)
        {
            Sims.Place(sim, 0, from);
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                List<SimEvent> stepped = Sims.Step(sim, Sims.Frame(0, direction));
                events.AddRange(stepped);
                if (Sims.Of(stepped, SimEvent.EventKind.Landed).Count != 0 || sim.State.Seats[0].IsOut())
                {
                    break;
                }
            }

            return events;
        }

        [Test]
        public void WalkingOffTheBoatDeckLandsOnTheMainDeck()
        {
            MatchSim sim = SteamerSim();
            int mainDeck = Platform("main deck");
            int boatDeck = Platform("boat deck");

            // Off its open after edge, abaft the funnel.
            double edge = Steamer().Platforms[boatDeck].Area.Position.X;
            List<SimEvent> events = WalkOff(sim, new Vec3(edge + 0.6, 2.5, -2.0), Vec2.Left);
            List<SimEvent> fell = Sims.Of(events, SimEvent.EventKind.Fell);
            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            Assert.That(fell.Count, Is.EqualTo(1), "it fell once");
            Assert.That(landed.Count, Is.EqualTo(1), "and landed once");
            if (fell.Count == 0 || landed.Count == 0)
            {
                return;
            }

            Assert.That(fell[0].Seat, Is.EqualTo(0));
            Assert.That(landed[0].Tick, Is.GreaterThan(fell[0].Tick));
            Assert.That(landed[0].Surface, Is.EqualTo(mainDeck));
            PlayerState walker = sim.State.Seats[0];
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(walker.Surface, Is.EqualTo(mainDeck));
            Assert.That(walker.Pos.Y, Is.EqualTo(0.0), "on the main deck's planks");
            Assert.That(walker.Pos.X, Is.LessThan(edge), "abaft the deckhouse, not inside it");
            Assert.That(walker.StaggerTicks, Is.GreaterThan(0), "staggered by the drop");
            Assert.That(walker.IsOut(), Is.False);
        }

        [Test]
        public void LandingStaggerScalesWithTheDrop()
        {
            double perM = TestData.Rules().FallStaggerPerM;
            ShipLayout layout = Steamer();
            ShipPlatform bridge = layout.Platforms[Platform("bridge")];
            ShipPlatform boatDeck = layout.Platforms[Platform("boat deck")];
            ShipPlatform poopDeck = layout.Platforms[Platform("poop deck")];

            // Off the poop deck's open forward edge onto the main deck, clear of its hatches,
            // off the bridge's after edge onto the boat deck, off the boat deck's after edge
            // onto the main deck.
            Vec3[] starts =
            {
                new Vec3(ForwardEnd("poop deck") - 0.6, poopDeck.Height, 2.5),
                new Vec3(bridge.Area.Position.X + 0.6, bridge.Height, bridge.Area.End.Y - 0.35),
                new Vec3(boatDeck.Area.Position.X + 0.6, boatDeck.Height, 2.0),
            };
            Vec2[] ways = { Vec2.Right, Vec2.Left, Vec2.Left };
            double[] drops = { poopDeck.Height, bridge.Height - boatDeck.Height, boatDeck.Height };
            List<int> staggers = new List<int>();
            for (int index = 0; index < starts.Length; index++)
            {
                MatchSim sim = SteamerSim();
                List<SimEvent> landed = Sims.Of(WalkOff(sim, starts[index], ways[index]), SimEvent.EventKind.Landed);
                Assert.That(landed.Count, Is.EqualTo(1), "a fall of " + drops[index] + " m lands");
                if (landed.Count == 0)
                {
                    return;
                }

                int expected = Ticks.FromSeconds(drops[index] * perM);
                Assert.That(landed[0].StaggerTicks, Is.EqualTo(expected), "a drop of " + drops[index] + " m");
                Assert.That(sim.State.Seats[0].StaggerTicks, Is.EqualTo(expected));
                staggers.Add(expected);
            }

            Assert.That(staggers[0], Is.LessThan(staggers[1]), "a deeper drop staggers longer");
            Assert.That(staggers[1], Is.LessThan(staggers[2]));
            Assert.That(staggers[2], Is.EqualTo(Ticks.FromSeconds(0.2)), "off the boat deck costs 0.2 s (§6)");
        }

        [Test]
        public void AFallPastEverySurfaceReachesTheSea()
        {
            ShipLayout layout = Steamer();
            MatchSim sim = SteamerSim();
            Surfaces surfaces = sim.Surfaces;
            double highest = double.NegativeInfinity;
            double lowest = double.PositiveInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                highest = SimMath.Max(highest, platform.Height);
                lowest = SimMath.Min(lowest, platform.Height);
            }

            // Abeam of the bridge, just outboard of the main deck's railing, above every deck.
            double outboard = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                outboard = SimMath.Max(outboard, platform.Area.End.Y);
            }

            Vec3 start = new Vec3(-2.5, highest + 1.0, outboard + 0.5).Held();
            Assert.That(surfaces.Landing(start), Is.EqualTo(Surfaces.None), "nothing under it at any height");
            Sims.Place(sim, 0, start);
            PlayerState faller = sim.State.Seats[0];
            faller.Body = PlayerState.PlayerBody.Airborne;
            faller.Surface = Surfaces.None;
            faller.FallFrom = start.Y;
            List<SimEvent> events = new List<SimEvent>();
            bool passedEveryDeck = false;
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim));
                passedEveryDeck = passedEveryDeck || faller.Pos.Y < lowest;
                if (faller.IsOut())
                {
                    break;
                }
            }

            Assert.That(passedEveryDeck, Is.True, "it fell past the lowest deck");
            Assert.That(Sims.Of(events, SimEvent.EventKind.EnteredWater).Count, Is.EqualTo(1), "into the sea");
            Assert.That(faller.IsOut(), Is.True, "where the cold took it");
            Assert.That(faller.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(Sims.Of(events, SimEvent.EventKind.Landed), Is.Empty, "it never landed");
        }

        private static MatchSim WalledSim(int seats)
        {
            return Sims.Sim(seats, null, WalledLayout());
        }

        /// <summary>How far a player's circle reaches into the deepest wall of a layout.</summary>
        private static double IntoWalls(ShipLayout layout, PlayerState player)
        {
            double deepest = 0.0;
            Vec2 point = new Vec2(player.Pos.X, player.Pos.Z).Held();
            foreach (ShipBlocker wall in layout.Blockers)
            {
                Vec2 nearest = new Vec2(
                    SimMath.Clamp(point.X, wall.Area.Position.X, wall.Area.End.X),
                    SimMath.Clamp(point.Y, wall.Area.Position.Y, wall.Area.End.Y));
                double gap = SimMath.RoundToSingle(point.DistanceTo(nearest));
                deepest = SimMath.Max(deepest, TestData.Rules().BodyRadius - gap);
            }

            return deepest;
        }

        [Test]
        public void WallsStopBodiesAndShoves()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = WalledLayout();
            double face = -0.1 - rules.BodyRadius;

            // Slammed square into the wall by a quick shove: it stops at the wall's face — a
            // wall is never vaulted.
            MatchSim slam = WalledSim(2);
            Sims.Place(slam, 1, new Vec3(-2.0, 0.0, 1.8));
            Sims.Place(slam, 0, new Vec3(-2.0 - (rules.BodyRadius * 2.0) - 0.3, 0.0, 1.8), 0.0);
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                int buttons = tick == 0 ? InputFrame.Shove : 0;
                events.AddRange(Sims.Step(slam, Sims.Frame(0, Vec2.Zero, buttons)));
            }

            PlayerState target = slam.State.Seats[1];
            Assert.That(Sims.Of(events, SimEvent.EventKind.Vaulted), Is.Empty, "no vault");
            Assert.That(target.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(target.Pos.X, Is.EqualTo(face).Within(0.0001), "stopped at the wall's face");
            Assert.That(target.Pos.Z, Is.EqualTo(1.8).Within(0.0001), "on the line it came in on");

            // A shove through the wall never lands; the same shove through the doorway does.
            double[] lanes = { 1.8, 0.0 };
            bool[] hit = new bool[2];
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                MatchSim sim = WalledSim(2);
                Sims.Place(sim, 0, new Vec3(-0.6, 0.0, lanes[lane]), 0.0);
                Sims.Place(sim, 1, new Vec3(0.6, 0.0, lanes[lane]), 180.0);
                Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Shove));
                Sims.Step(sim, Sims.Frame(0), 9);
                hit[lane] = sim.State.Seats[1].IsStaggered();
            }

            Assert.That(hit[0], Is.False, "the wall takes the shove");
            Assert.That(hit[1], Is.True, "the doorway does not");

            // Walked into a corner with a second body pressing behind: it comes to rest in the
            // corner, against both walls and in neither, and so does its follower.
            MatchSim corner = WalledSim(2);
            Sims.Place(corner, 0, new Vec3(-2.0, 0.0, 1.5));
            Sims.Place(corner, 1, new Vec3(-2.8, 0.0, 0.9));
            Vec2 intoCorner = new Vec2(1.0, 1.0);
            double deepest = 0.0;
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                Sims.Step(corner, Sims.Frames(Sims.Frame(0, intoCorner), Sims.Frame(1, intoCorner)));
                foreach (PlayerState player in corner.State.Seats)
                {
                    deepest = SimMath.Max(deepest, IntoWalls(layout, player));
                }
            }

            PlayerState cornered = corner.State.Seats[0];
            Assert.That(cornered.Pos.X, Is.EqualTo(face).Within(0.001), "against the wall along x");
            Assert.That(
                cornered.Pos.Z, Is.EqualTo(2.9 - rules.BodyRadius).Within(0.001), "against the wall along z");
            Assert.That(deepest, Is.LessThan(0.001), "no body was ever left inside a wall");

            // Shoved at a slot narrower than itself, it never goes through.
            MatchSim slot = WalledSim(2);
            Sims.Place(slot, 1, new Vec3(-3.0, 0.0, -1.6));
            Sims.Place(slot, 0, new Vec3(-3.0, 0.0, -1.6 + (rules.BodyRadius * 2.0) + 0.3), -90.0);
            double nearest = double.PositiveInfinity;
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                int buttons = tick == 0 ? InputFrame.Shove : 0;
                Sims.Step(slot, Sims.Frame(0, (Vec2.Up * 0.6).Held(), buttons));
                nearest = SimMath.Min(nearest, slot.State.Seats[1].Pos.Z);
            }

            Assert.That(nearest, Is.LessThan(-2.5), "the shove sent it into the slot");
            Assert.That(nearest, Is.GreaterThan(-2.9), "it never got past the slot's near side");
        }

        /// <summary>
        /// Two shovers landing on one staggered body send it at up to twice the restagger
        /// knockback, two-thirds of a metre a tick at 30 Hz: more than a wall's half-thickness
        /// and a body's radius together. Whatever its speed and however close it stood, it
        /// stops at the wall's face on its own side.
        /// </summary>
        [Test]
        public void AStackedShoveNeverCarriesABodyThroughAWall()
        {
            BrawlRules rules = TestData.Rules();
            double face = -0.1 - rules.BodyRadius;
            double fastest = rules.Knockback * rules.RestaggerMult * 2.0;
            foreach (double gap in new[] { 0.0, 0.05, 0.1, 0.2, 0.3, 0.45 })
            {
                foreach (double speed in new[] { rules.Knockback, fastest * 0.75, fastest })
                {
                    MatchSim sim = WalledSim(1);
                    Sims.Place(sim, 0, new Vec3(face - gap, 0.0, 1.8));
                    PlayerState body = sim.State.Seats[0];
                    body.Vel = new Vec3(speed, 0.0, 0.0).Held();
                    body.StaggerTicks = Ticks.FromSeconds(rules.Stagger);
                    Sims.Step(sim, Ticks.Rate);
                    string label = SimText.Fixed(gap, 2) + " m off the wall at " + SimText.Fixed(speed, 1) + " m/s";
                    Assert.That(body.Pos.X, Is.EqualTo(face).Within(0.0001), label + ": stopped at the face");
                    Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), label);
                }
            }
        }

        /// <summary>
        /// A body slammed up a steep stair faster than it can climb — more than a step's rise
        /// in one tick — is held on the stair where the rise runs out, never pushed out of the
        /// stair's side or head: at the aft companionway's head, that is through the hull's
        /// after wall under the main deck. Come up to the head, it goes on over the wall's top
        /// onto the deck, flush with it.
        /// </summary>
        [Test]
        public void ABodySlammedUpAStairIsHeldOnIt()
        {
            BrawlRules rules = TestData.Rules();
            double fastest = rules.Knockback * rules.RestaggerMult * 2.0;
            foreach (double speed in new[] { fastest * 0.6, fastest * 0.8, fastest })
            {
                MatchSim sim = SteamerSim();
                Sims.Place(sim, 0, new Vec3(-11.9, -0.77, 0.15));
                PlayerState body = sim.State.Seats[0];
                Assert.That(sim.Surfaces.IsRamp(body.Surface), Is.True, "starts on the aft companionway");
                body.Vel = new Vec3(-speed, 0.0, 0.0).Held();
                body.StaggerTicks = Ticks.FromSeconds(rules.Stagger);
                double lowest = body.Pos.Y;
                double lowestPastWall = double.PositiveInfinity;
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    Sims.Step(sim);
                    lowest = SimMath.Min(lowest, body.Pos.Y);
                    if (body.Pos.X < -12.9)
                    {
                        lowestPastWall = SimMath.Min(lowestPastWall, body.Pos.Y);
                    }
                }

                string label = "at " + SimText.Fixed(speed, 1) + " m/s";
                Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), label + ": still standing");
                Assert.That(lowest, Is.GreaterThanOrEqualTo(-0.77), label + ": never fell off the stair");
                Assert.That(
                    lowestPastWall, Is.GreaterThanOrEqualTo(0.0), label + ": never into the hull's after wall");
                Assert.That(
                    sim.Surfaces.IsRamp(body.Surface) || body.Pos.Y == 0.0,
                    Is.True,
                    label + ": on the stair or the deck at its head");
            }
        }

        [Test]
        public void DoorwayPassesOneBodyAtATime()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = WalledLayout();

            // Two bodies walk abreast at the doorway, one a little ahead: they go through one
            // after the other, and neither is ever pushed into a jamb.
            MatchSim sim = WalledSim(2);
            Sims.Place(sim, 0, new Vec3(-2.6, 0.0, 0.25));
            Sims.Place(sim, 1, new Vec3(-3.2, 0.0, -0.25));
            double deepest = 0.0;
            int bothInIt = 0;
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                Dictionary<int, InputFrame> frames = new Dictionary<int, InputFrame>();
                int inDoorway = 0;
                foreach (PlayerState player in sim.State.Seats)
                {
                    bool through = player.Pos.X > 1.5;
                    frames[player.Seat] = Sims.Frame(player.Seat, through ? Vec2.Zero : Vec2.Right);
                    if (SimMath.Abs(player.Pos.X) < rules.BodyRadius)
                    {
                        inDoorway += 1;
                    }
                }

                if (inDoorway > 1)
                {
                    bothInIt += 1;
                }

                Sims.Step(sim, frames);
                foreach (PlayerState player in sim.State.Seats)
                {
                    deepest = SimMath.Max(deepest, IntoWalls(layout, player));
                }
            }

            Assert.That(bothInIt, Is.EqualTo(0), "one body in the doorway at a time");
            Assert.That(deepest, Is.LessThan(0.001), "neither was pushed into a jamb");
            foreach (PlayerState player in sim.State.Seats)
            {
                Assert.That(player.Pos.X, Is.GreaterThan(1.0), "seat " + player.Seat + " went through");
                Assert.That(SimMath.Abs(player.Pos.Z), Is.LessThanOrEqualTo(6.0));
            }
        }

        [Test]
        public void FallingIntoACompanionwayLandsOnTheStair()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = Steamer();
            Surfaces surfaces = TestData.Surfaces(layout);

            // The aft companionway: a stair rising aft out of the cabin corridor, under an
            // opening in the main deck railed on three sides. A body pinned against the rail
            // across the opening's forward end takes a quick shove aft, goes over the rail,
            // and comes down on the stair below — not on the lower deck, not past it.
            int stair = Surfaces.None;
            for (int ramp = 0; ramp < layout.Ramps.Count; ramp++)
            {
                if (layout.Ramps[ramp].Area.HasPoint(new Vec2(-11.5, 0.0)))
                {
                    stair = surfaces.RampSurface(ramp);
                }
            }

            Assert.That(stair, Is.Not.EqualTo(Surfaces.None));
            double railX = -10.25;
            MatchSim sim = Sims.Sim(3, null, layout);
            Sims.Place(sim, 2, new Vec3(-18.0, 1.2, 0.0));
            Sims.Place(sim, 1, new Vec3(railX + rules.BodyRadius, 0.0, 0.0), 0.0);
            Sims.Place(sim, 0, new Vec3(railX + (rules.BodyRadius * 3.0) + 0.3, 0.0, 0.0), 180.0);
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < 2 * Ticks.Rate; tick++)
            {
                int buttons = tick == 0 ? InputFrame.Shove : 0;
                events.AddRange(Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons)));
                if (Sims.Of(events, SimEvent.EventKind.Landed).Count != 0)
                {
                    break;
                }
            }

            Assert.That(Sims.Of(events, SimEvent.EventKind.Vaulted).Count, Is.EqualTo(1), "over the rail");
            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            Assert.That(landed.Count, Is.EqualTo(1), "and down");
            if (landed.Count == 0)
            {
                return;
            }

            Assert.That(landed[0].Seat, Is.EqualTo(1));
            Assert.That(landed[0].Surface, Is.EqualTo(stair), "on the stair");
            PlayerState faller = sim.State.Seats[1];
            Assert.That(faller.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(faller.Pos.Y, Is.EqualTo(surfaces.HeightAt(stair, faller.Pos)).Within(0.0001));
            Assert.That(faller.Pos.Y, Is.LessThan(0.0), "below the main deck");
            Assert.That(faller.IsOut(), Is.False);
        }

        [Test]
        public void RoomIsWetWhenItsCellWaterIsAboveItsFloor()
        {
            // Compartments (D7, SH26): a body standing in a room starts swimming on the tick
            // its cell's water stands wade_depth over its feet; a room whose cell stays dry
            // stays dry, its floor under the sea outside or not. The forward compartments
            // holed: the hold floods, the after cabins behind their shut door do not.
            ShipLayout layout = Steamer();
            SinkScenario sinking = TestData.Scenario("steamer_open_sea").Copy();
            sinking.ExplicitHit = TestData.ExplicitHit(1, -2.0, 19.0, 1.0, 0.05, 1.5);
            MatchSim sim = Sims.Sim(3, sinking, layout);
            Vec3[] rooms = { new Vec3(8.0, -2.6, -2.0).Held(), new Vec3(-11.0, -2.6, 4.0).Held() };
            for (int seat = 0; seat < rooms.Length; seat++)
            {
                Sims.Place(sim, seat, rooms[seat]);
                Assert.That(layout.RoomAt(rooms[seat], 0.01), Is.Not.EqualTo(-1), "seat " + seat + " stands in a room");
            }

            Sims.Place(sim, 2, new Vec3(-18.0, 1.2, 0.0));
            double wade = sim.Config.Rules.WadeDepth;
            int until = sim.Schedule.EndTick();
            int holdWet = -1;
            int cabinUnderTheSea = -1;
            for (int tick = 0; tick < until; tick += 3)
            {
                ShipPose pose = sim.Schedule.PoseAt(tick);
                if (holdWet == -1 && pose.WaterHeight(rooms[0]) - rooms[0].Y >= wade)
                {
                    holdWet = tick;
                }

                if (cabinUnderTheSea == -1 && pose.WorldHeight(rooms[1]) < -wade)
                {
                    cabinUnderTheSea = tick;
                }
            }

            Assert.That(holdWet, Is.GreaterThan(0), "the hold's water rises over its floor");
            Assert.That(cabinUnderTheSea, Is.GreaterThan(0), "the after cabins' floor goes under the sea outside");

            // She trims as she floods (SH27): bodies slide, and the cabins' floor dips under the
            // sea outside and may rise again — each judged where it stands on its tick.
            Dictionary<int, int> swam = new Dictionary<int, int>();
            bool dryUnderTheSea = false;
            while (sim.State.Tick < SimMath.Max(holdWet, cabinUnderTheSea) + Ticks.Rate && !sim.IsOver())
            {
                foreach (SimEvent simEvent in Sims.Of(Sims.Step(sim), SimEvent.EventKind.EnteredWater))
                {
                    swam[simEvent.Seat] = simEvent.Tick;
                    if (simEvent.Seat == 0)
                    {
                        Vec3 feet = sim.State.Seats[0].Pos;
                        Assert.That(
                            sim.Pose().WaterHeight(feet) - feet.Y,
                            Is.GreaterThanOrEqualTo(wade - 0.05),
                            "seat 0 swam as its cell's water rose over its feet");
                    }
                }

                Vec3 cabin = sim.State.Seats[1].Pos;
                if (sim.Pose().WorldHeight(cabin) < -wade && !sim.Surfaces.Wet(cabin, sim.Pose()))
                {
                    dryUnderTheSea = true;
                }
            }

            Assert.That(swam.ContainsKey(0), Is.True, "seat 0 swam in the flooding hold");
            Assert.That(swam.ContainsKey(1), Is.False, "seat 1 stands dry in its cell");
            Assert.That(dryUnderTheSea, Is.True, "while its floor stood under the sea outside");
        }
    }
}

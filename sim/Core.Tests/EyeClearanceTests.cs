using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Rust game's game/sim/src/eye_clearance.rs, test for test: where a seat's
    /// eye stands over its feet, ducked under what is low over it (its ADR 0079), and whether her
    /// solids clip it (its ADR 0054), on small layouts of its own.
    /// </summary>
    public class EyeClearanceTests
    {
        /// <summary>A step's height, as her rules have it.</summary>
        private const double Step = 0.35;

        private static EyeClearance.Solid Platform(int index) => new EyeClearance.Solid(EyeClearance.SolidKind.Platform, index);

        private static EyeClearance.Solid Ramp(int index) => new EyeClearance.Solid(EyeClearance.SolidKind.Ramp, index);

        private static EyeClearance.Solid Blocker(int index) => new EyeClearance.Solid(EyeClearance.SolidKind.Blocker, index);

        private static ShipLayout Layout()
        {
            return new ShipLayout
            {
                DeckThickness = 0.2,
                Platforms = new List<ShipPlatform>
                {
                    new ShipPlatform { Area = new Rect2(0.0, 0.0, 10.0, 10.0), Height = 0.0 },
                    new ShipPlatform { Name = "over", Area = new Rect2(0.0, 0.0, 5.0, 10.0), Height = 2.0, Slab = true },
                },
                Ramps = new List<ShipRamp>
                {
                    new ShipRamp { Area = new Rect2(5.0, 0.0, 4.0, 1.0), Axis = ShipRamp.RampAxis.X, StartHeight = 0.0, EndHeight = 2.0 },
                },
                Blockers = new List<ShipBlocker>
                {
                    new ShipBlocker
                    {
                        Shape = ShipBlocker.BlockerShape.Cylinder,
                        Centre = new Vec2(8.0, 8.0),
                        Radius = 0.5,
                        Bottom = 0.0,
                        Top = 3.0,
                    },
                },
            };
        }

        private static EyeRoom Room() => new EyeRoom(Layout());

        /// <summary>
        /// A deck at 0 from x 0 to 20, with a deck over it from x 0 to 5 whose top is so far up,
        /// and a stair from x 12 to 16 rising from 1.5 to 3.5.
        /// </summary>
        private static EyeRoom Low(double top)
        {
            return new EyeRoom(new ShipLayout
            {
                DeckThickness = 0.2,
                Platforms = new List<ShipPlatform>
                {
                    new ShipPlatform { Area = new Rect2(0.0, 0.0, 20.0, 10.0), Height = 0.0 },
                    new ShipPlatform { Area = new Rect2(0.0, 0.0, 5.0, 10.0), Height = top, Slab = true },
                },
                Ramps = new List<ShipRamp>
                {
                    new ShipRamp { Area = new Rect2(12.0, 0.0, 4.0, 1.0), Axis = ShipRamp.RampAxis.X, StartHeight = 1.5, EndHeight = 3.5 },
                },
            });
        }

        private static Vec3 Feet(double x) => new Vec3(x, 0.0, 5.0);

        private static EyeClearance.Solid? SolidOf(EyeRoom.Clip? clip) => clip?.Solid;

        [Test]
        public void HeadroomIsToTheSlabUnderside()
        {
            EyeRoom.Overhead? over = Room().Headroom(new Vec3(1.0, 0.0, 1.0), 0.35);
            Assert.That(over, Is.Not.Null, "a deck over");
            Assert.That(over!.Value.Solid, Is.EqualTo(Platform(1)));
            Assert.That(over.Value.Headroom, Is.EqualTo(1.8).Within(1e-9));
            Assert.That(Room().Headroom(new Vec3(7.0, 0.0, 5.0), 0.35), Is.Null);
        }

        [Test]
        public void AnEyeThroughASlabIsClippedAndOneUnderItIsNot()
        {
            EyeRoom room = Room();
            EyeRoom.Clip? through = room.Clipped(new Vec3(1.0, 1.9, 1.0));
            Assert.That(through, Is.Not.Null, "in the slab");
            Assert.That(through!.Value.Solid, Is.EqualTo(Platform(1)));
            Assert.That(through.Value.OverUnderside, Is.GreaterThan(0.0));
            Assert.That(SolidOf(room.Clipped(new Vec3(1.0, 1.76, 1.0))), Is.EqualTo(Platform(1)));
            Assert.That(room.Clipped(new Vec3(1.0, 1.7, 1.0)), Is.Null);

            // Beside the slab's edge, within the near plane of it.
            Assert.That(room.Clipped(new Vec3(5.03, 1.9, 5.0)), Is.Not.Null);
            Assert.That(room.Clipped(new Vec3(5.1, 1.9, 5.0)), Is.Null);
        }

        [Test]
        public void ARoundBlockerClipsWithinItsRadiusAndTheNearPlane()
        {
            EyeRoom room = Room();
            Assert.That(SolidOf(room.Clipped(new Vec3(8.54, 1.6, 8.0))), Is.EqualTo(Blocker(0)));
            Assert.That(room.Clipped(new Vec3(8.6, 1.6, 8.0)), Is.Null);
        }

        [Test]
        public void ABlockerCutDownClipsOnlyToItsTopAsGiven()
        {
            // A fallen funnel's blocker stands only to where it broke off: an eye in what was its
            // round is clear of it over that.
            EyeRoom room = Room();
            Vec3 eye = new Vec3(8.0, 1.6, 8.0);
            Assert.That(SolidOf(room.Clipped(eye)), Is.EqualTo(Blocker(0)));
            Func<int, double, double> brokenAt = (blocker, top) => blocker == 0 ? 0.5 : top;
            Assert.That(room.Clipped(eye, brokenAt), Is.Null);
            Vec3 low = new Vec3(8.0, 0.4, 8.0);
            Assert.That(SolidOf(room.Clipped(low, brokenAt)), Is.EqualTo(Blocker(0)));

            // Never cut under its bottom.
            Assert.That(room.Clipped(eye, (_, _) => -100.0), Is.Null);
        }

        [Test]
        public void AStairClipsAnEyeInItsTreads()
        {
            // Half-way up the stair its treads are at 1.0.
            EyeRoom room = Room();
            Assert.That(SolidOf(room.Clipped(new Vec3(7.0, 0.9, 0.5))), Is.EqualTo(Ramp(0)));
            Assert.That(room.Clipped(new Vec3(7.0, 0.6, 0.5)), Is.Null);
        }

        [Test]
        public void AnEyeWithRoomToStandStands()
        {
            // Nothing over it; a deck whose underside leaves it Needed and more; and one just under.
            Assert.That(Low(1.75).EyeHeightAt(Feet(10.0), Step), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Low(2.0).EyeHeightAt(Feet(1.0), Step), Is.EqualTo(EyeClearance.EyeHeight));
            double needed = EyeClearance.Needed + EyeClearance.DuckClear + 0.2;
            Assert.That(Low(needed + 1e-9).EyeHeightAt(Feet(1.0), Step), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Low(needed - 0.01).EyeHeightAt(Feet(1.0), Step), Is.LessThan(EyeClearance.EyeHeight));
        }

        [Test]
        public void UnderALowDeckTheEyeDucksClearOfItsUnderside()
        {
            // Its underside 1.55 over the feet: the near plane and the margin under that.
            EyeRoom room = Low(1.75);
            double height = room.EyeHeightAt(Feet(1.0), Step);
            Assert.That(height, Is.EqualTo(1.55 - EyeClearance.Near - EyeClearance.DuckClear).Within(1e-9));
            Vec3 eye = EyeClearance.EyeOver(Feet(1.0), Vec3.Up, height);
            Assert.That(room.Clipped(eye), Is.Null);

            // Standing, it would be in the slab.
            Vec3 upright = EyeClearance.EyeOver(Feet(1.0), Vec3.Up, EyeClearance.EyeHeight);
            Assert.That(SolidOf(room.Clipped(upright)), Is.EqualTo(Platform(1)));
        }

        [Test]
        public void InACrawlSpaceTheEyeFollowsTheBodyDown()
        {
            // A metre deep, 0.8 as drawn: the eye may stand under its deck, and a crawler's does
            // at CrawlEye.
            EyeRoom room = Low(1.0);
            double height = room.EyeHeightAt(Feet(1.0), Step);
            Assert.That(height, Is.EqualTo(0.7).Within(1e-9));
            Assert.That(EyeClearance.Settled(height, true), Is.EqualTo(EyeClearance.CrawlEye));
            Assert.That(EyeClearance.Settled(height, false), Is.EqualTo(height));
            foreach (double each in new[] { height, EyeClearance.CrawlEye })
            {
                Assert.That(room.Clipped(EyeClearance.EyeOver(Feet(1.0), Vec3.Up, each)), Is.Null, each.ToString());
            }

            // The lowest the sim lets a body into, 0.8 deep and 0.6 as drawn: still clear.
            EyeRoom lowest = Low(0.8);
            double least = lowest.EyeHeightAt(Feet(1.0), Step);
            Assert.That(least, Is.EqualTo(EyeClearance.CrawlEye).Within(1e-9));
            Assert.That(lowest.Clipped(EyeClearance.EyeOver(Feet(1.0), Vec3.Up, least)), Is.Null);
            Assert.That(EyeClearance.Settled(0.4, true), Is.EqualTo(0.4));
        }

        [Test]
        public void TheEyeNeverDucksUnderACrawlers()
        {
            // Lower than the sim lets a body into: the eye stops at CrawlEye, and is clipped.
            EyeRoom room = Low(0.7);
            double height = room.EyeHeightAt(Feet(1.0), Step);
            Assert.That(height, Is.EqualTo(EyeClearance.CrawlEye));
            Assert.That(room.Clipped(EyeClearance.EyeOver(Feet(1.0), Vec3.Up, height)), Is.Not.Null);
            foreach (double top in new[] { 0.4, 0.6, 0.9, 1.2, 1.6, 1.9, 2.5 })
            {
                foreach (double x in new[] { 0.0, 2.0, 4.9, 5.1, 5.3, 6.0 })
                {
                    double each = Low(top).EyeHeightAt(Feet(x), Step);
                    Assert.That(each, Is.InRange(EyeClearance.CrawlEye, EyeClearance.EyeHeight), top + " " + x);
                }
            }
        }

        [Test]
        public void TheEyeDucksEvenlyAsItsFeetComeUnderADecksEdge()
        {
            foreach (double top in new[] { 1.75, 1.0 })
            {
                EyeRoom room = Low(top);
                double under = room.EyeHeightAt(Feet(4.0), Step);

                // Standing until DuckReach off the edge, ducked all the way from DuckFull off it.
                Assert.That(room.EyeHeightAt(Feet(5.0 + EyeClearance.DuckReach + 0.001), Step), Is.EqualTo(EyeClearance.EyeHeight));
                Assert.That(room.EyeHeightAt(Feet(5.0 + EyeClearance.DuckReach - 0.01), Step), Is.LessThan(EyeClearance.EyeHeight));
                Assert.That(room.EyeHeightAt(Feet(5.0 + EyeClearance.DuckFull), Step), Is.EqualTo(under).Within(1e-9));

                // No jump on the way in, a centimetre a step, and never back up.
                double steepest = 1.5 * (EyeClearance.EyeHeight - under) / (EyeClearance.DuckReach - EyeClearance.DuckFull);
                double last = EyeClearance.EyeHeight;
                for (int i = 0; i <= 200; i++)
                {
                    double x = 6.0 - (i * 0.01);
                    double height = room.EyeHeightAt(Feet(x), Step);
                    Assert.That(height, Is.LessThanOrEqualTo(last + 1e-12), top + " at " + x + ": up again");
                    Assert.That(last - height, Is.LessThanOrEqualTo((steepest * 0.01) + 1e-9), top + " at " + x);

                    // Wherever its edge is within the near plane, the eye is clear of it.
                    Assert.That(room.Clipped(EyeClearance.EyeOver(Feet(x), Vec3.Up, height)), Is.Null, top + " at " + x);
                    last = height;
                }
            }
        }

        [Test]
        public void WhatTheFeetStandOnOrStepOntoIsNotDuckedFor()
        {
            // On the upper deck; and beside a deck a step up, its slab at the shins.
            Assert.That(Low(1.0).EyeHeightAt(new Vec3(1.0, 1.0, 5.0), Step), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Low(0.3).EyeHeightAt(Feet(5.1), Step), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Low(0.3).EyeHeightAt(Feet(4.0), Step), Is.EqualTo(EyeClearance.EyeHeight));

            // A blocker from the deck up, beside the feet: a wall, nothing to duck under.
            Assert.That(Room().EyeHeightAt(new Vec3(8.6, 0.0, 8.0), Step), Is.EqualTo(EyeClearance.EyeHeight));
        }

        [Test]
        public void UnderAStairTheEyeDucksUnderItsStringers()
        {
            // Its treads at 1.5 + (x - 12) / 2, drawn StairDepth deep; the lower within Near.
            EyeRoom room = Low(3.0);
            Vec3 at = new Vec3(12.5, 0.0, 0.5);
            double underside = 1.5 + ((0.5 - EyeClearance.Near) / 2.0) - EyeClearance.StairDepth;
            double height = room.EyeHeightAt(at, Step);
            Assert.That(height, Is.EqualTo(underside - EyeClearance.Near - EyeClearance.DuckClear).Within(1e-9));
            Assert.That(room.Clipped(EyeClearance.EyeOver(at, Vec3.Up, height)), Is.Null);
            Assert.That(SolidOf(room.Clipped(EyeClearance.EyeOver(at, Vec3.Up, EyeClearance.EyeHeight))), Is.EqualTo(Ramp(0)));

            // Further up its run there is room; and on its treads it is underfoot.
            Assert.That(room.EyeHeightAt(new Vec3(14.0, 0.0, 0.5), Step), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(room.EyeHeightAt(new Vec3(14.0, 2.5, 0.5), Step), Is.EqualTo(EyeClearance.EyeHeight));
        }

        [Test]
        public void ABlockerCutDownIsDuckedUnderOnlyToItsBottom()
        {
            // A beam overhead from 1.5 up: ducked under, as it stands or cut down to its bottom.
            ShipLayout beamed = Layout();
            beamed.Blockers[0].Bottom = 1.5;
            EyeRoom room = new EyeRoom(beamed);
            Vec3 at = new Vec3(8.0, 0.0, 8.0);
            double height = room.EyeHeightAt(at, Step);
            Assert.That(height, Is.EqualTo(1.5 - EyeClearance.Near - EyeClearance.DuckClear).Within(1e-9));
            Func<int, double, double> gone = (_, _) => -100.0;
            Assert.That(room.EyeHeightAt(at, Step, gone), Is.EqualTo(height));
            Assert.That(room.Clipped(EyeClearance.EyeOver(at, Vec3.Up, height), gone), Is.Null);
        }

        [Test]
        public void AnEyeLeantByHerListDucksOnlyAsFarAsItStillHasTo()
        {
            // Upright it rises 1.6; listing, the world's up carries it less up its own upright.
            Assert.That(EyeClearance.Rise(1.0, EyeClearance.EyeHeight), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(EyeClearance.Rise(1.0, 1.45), Is.EqualTo(1.45));
            Assert.That(EyeClearance.Rise(0.8, 1.45), Is.EqualTo(1.28).Within(1e-12));
            Assert.That(EyeClearance.Rise(0.95, 1.45), Is.EqualTo(1.45));
            Vec3 eye = EyeClearance.EyeOver(Feet(1.0), new Vec3(0.6, 0.8, 0.0), 1.45);
            Assert.That((eye - new Vec3(1.0, 1.28, 5.0)).Length(), Is.LessThan(1e-12));

            // As far along the world's up as carries it that far up its upright.
            foreach ((double upY, double height) in new[] { (1.0, 1.6), (1.0, 1.45), (0.8, 1.45), (0.95, 1.45), (0.5, 0.5) })
            {
                double along = EyeClearance.Reach(upY, height);
                Assert.That((along * upY) - EyeClearance.Rise(upY, height), Is.EqualTo(0.0).Within(1e-12));
                Assert.That(along, Is.LessThanOrEqualTo(EyeClearance.EyeHeight));
            }

            Assert.That(EyeClearance.Reach(-0.2, 1.45), Is.EqualTo(EyeClearance.EyeHeight));
        }

        [Test]
        public void TheEyeLooksAheadAlongItsGoingForWhatItWillDuckUnder()
        {
            EyeRoom room = Low(1.75);
            double under = room.EyeHeightAt(Feet(1.0), Step);
            double Ahead(double x, double going) => room.EyeHeightAhead(Feet(x), new Vec3(going, 0.0, 0.0), Step, EyeClearance.AsLaid);

            // A metre off the edge, walking in at 5 m/s: it will be under within LookAhead.
            Assert.That(Ahead(6.0, -5.0), Is.EqualTo(under));

            // Standing there, walking away, or too far off yet: nothing to duck for.
            Assert.That(Ahead(6.0, 0.0), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Ahead(6.0, 5.0), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Ahead(7.0, -5.0), Is.EqualTo(EyeClearance.EyeHeight));

            // However fast, no farther than Looked; and never higher than where it is.
            Assert.That(Ahead(5.0 + EyeClearance.Looked + 0.5, -100.0), Is.EqualTo(EyeClearance.EyeHeight));
            Assert.That(Ahead(5.0 + EyeClearance.Looked, -100.0), Is.EqualTo(under));
            Assert.That(Ahead(1.0, 5.0), Is.EqualTo(under));
            Assert.That(Ahead(1.0, double.NaN), Is.EqualTo(under));

            // A deck at the chest, or a crawl space: what holds a body back, or has it crawl, is
            // not ducked for from afar, only once the feet are under its edge.
            foreach (double top in new[] { 1.0, 1.2, 1.5 })
            {
                EyeRoom low = Low(top);
                Vec3 going = new Vec3(-5.0, 0.0, 0.0);
                Assert.That(low.EyeHeightAhead(Feet(6.0), going, Step, EyeClearance.AsLaid), Is.EqualTo(EyeClearance.EyeHeight), top.ToString());
                double atItsEdge = low.EyeHeightAhead(Feet(5.1), going, Step, EyeClearance.AsLaid);
                Assert.That(atItsEdge, Is.LessThan(EyeClearance.Stoop), top.ToString());
                Assert.That(atItsEdge, Is.EqualTo(low.EyeHeightAt(Feet(5.1), Step)), top.ToString());
            }
        }

        [Test]
        public void EachPiecesSolidsAreKeptUntilItsLayoutIsAnother()
        {
            EyeRooms rooms = new EyeRooms();
            ShipLayout a = Layout();
            ShipLayout b = Layout();
            EyeRoom first = rooms.Of(0, 0, a);
            Assert.That(first.Layout, Is.SameAs(a));
            Assert.That(rooms.Of(0, 0, a), Is.SameAs(first));
            Assert.That(rooms.Of(0, 0, b).Layout, Is.SameAs(b));
            Assert.That(rooms.Of(1, 0, a).Layout, Is.SameAs(a));
            Assert.That(rooms.Of(0, 0, b).Layout, Is.SameAs(b));
        }

        [Test]
        public void SolidsAreNamedByTheirKindAndIndex()
        {
            ShipLayout layout = Layout();
            Assert.That(Platform(1).Name(layout), Is.EqualTo("platform 1 \"over\""));
            Assert.That(Platform(0).Name(layout), Is.EqualTo("platform 0"));
            Assert.That(Ramp(0).Name(layout), Is.EqualTo("ramp 0"));
            Assert.That(Blocker(0).Name(layout), Is.EqualTo("blocker 0"));
        }
    }
}

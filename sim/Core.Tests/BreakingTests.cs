using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_breaking.gd, test for test. Breaking (§5b.1, §5b.3; SH33):
    /// a weak spot whose bending reaches its strength hinges and the hull parts there into
    /// pieces (HullBreak), each its own stepper over its own cut of her structure
    /// (PieceStructure), and a body belongs to the piece under it (Pieces). The barge is a
    /// box 40 m long whose bow compartment floods through a hole and holds her by the head:
    /// her hull hogs, most a third of her length from the bow — her weak spots stand along
    /// her where the test needs them.
    /// The weak hull's match is its schedule here, built as a match builds it
    /// (TestData.BreakingSchedule) on the must-sink rule's choice, worked out once.
    /// test_a_piece_numbers_its_gone_railings_again_only_when_the_broken_change reads a
    /// jumped match's Pieces and props in the Godot suite (MatchJump, MatchSim); here her
    /// Pieces are built as a match builds them and honoured with her props where she
    /// carries them, which the railings it asks of do not depend on.
    /// </summary>
    public class BreakingTests
    {
        private const double Length = 40.0;
        private const string WeakHull = "steamer_weak";

        /// <summary>A share of her strength this close to a threshold is on it (HullBreak.Reached).</summary>
        private const double Reached = 1e-3;

        /// <summary>A weak spot of the barge's: its name, where it stands along her, the share of her strength it keeps.</summary>
        private readonly struct Spot
        {
            public readonly string Name;
            public readonly double X;
            public readonly double Share;

            public Spot(string name, double x, double share)
            {
                Name = name;
                X = x;
                Share = share;
            }
        }

        /// <summary>
        /// The barge: three cells end to end — aft, middle, the bow's that floods through a 1 m²
        /// hole — and weak spots of hers, against a strength in N·m hogging and sagging.
        /// </summary>
        private static ShipStructure Barge(Spot[] spots, double strength)
        {
            BoxBarge barge = new BoxBarge(Length, 10.0, 8.0, 4.0, 3.0);
            barge.SectionLength = 2.0;
            barge.Cell("aft", new Vec3(-20.0, -4.0, -5.0), new Vec3(-4.0, 4.0, 5.0));
            barge.Cell("middle", new Vec3(-4.0, -4.0, -5.0), new Vec3(12.0, 4.0, 5.0));
            barge.Cell("bow", new Vec3(12.0, -4.0, -5.0), new Vec3(20.0, 4.0, 5.0));
            barge.Hole("bow", new Vec3(16.0, -3.0, 5.0), 1.0);
            ShipStructure structure = barge.Structure();
            structure.Strength = new GirderStrength();
            structure.Strength.Hog = strength;
            structure.Strength.Sag = strength;
            List<WeakSpot> weak = new List<WeakSpot>();
            foreach (Spot spot in spots)
            {
                WeakSpot made = new WeakSpot();
                made.Name = spot.Name;
                made.X = spot.X;
                made.Share = spot.Share;
                weak.Add(made);
            }

            structure.Strength.Weak = weak;
            return structure;
        }

        /// <summary>The barge's bake, to a cap in seconds, its hull breaking as the sea says.</summary>
        private static SinkBake Baked(ShipStructure structure, SeaPhysics sea, double cap = 600.0)
        {
            SinkBake bake = SinkBake.Of(structure, new HitDamage(), sea, cap);
            bake.Run(1L << 62);
            return bake;
        }

        /// <summary>The sea's physics, its breaking stage on or off.</summary>
        private static SeaPhysics Sea(bool breaking)
        {
            SeaPhysics sea = TestData.Sea();
            sea.Breaking = breaking;
            return sea;
        }

        /// <summary>
        /// Per kept state of the barge's bake with breaking off, her bending moment at each x
        /// — as a share of her strength, none of it kept back — and the state's second:
        /// [seconds, share at xs[0], share at xs[1], …].
        /// </summary>
        private static List<double[]> Moments(ShipStructure structure, double[] xs)
        {
            SeaPhysics sea = Sea(false);
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), sea);
            SinkBake bake = new SinkBake(stepper, sea, 600.0);
            HullGirder girder = stepper.Failures()!.Girder()!;
            List<double[]> found = new List<double[]>();
            while (!bake.Run(1))
            {
                double[] row = new double[1 + xs.Length];
                row[0] = bake.Seconds();
                for (int index = 0; index < xs.Length; index++)
                {
                    row[1 + index] = girder.ShareAt(xs[index], 1.0);
                }

                found.Add(row);
            }

            return found;
        }

        /// <summary>
        /// The most her bending comes to at an x over the bake with breaking off, as a share of
        /// her strength.
        /// </summary>
        private static double Peak(ShipStructure structure, double x)
        {
            double most = 0.0;
            foreach (double[] row in Moments(structure, new[] { x }))
            {
                most = SimMath.Max(most, SimMath.Abs(row[1]));
            }

            return most;
        }

        private static List<SinkTimeline.Event> EventsOf(SinkTimeline timeline, SinkTimeline.EventKind kind)
        {
            List<SinkTimeline.Event> found = new List<SinkTimeline.Event>();
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == kind)
                {
                    found.Add(happened);
                }
            }

            return found;
        }

        [Test]
        public void RatioUnderOneNeverBreaks()
        {
            // Her weak spot where she bends most, her strength set so the most her bending comes
            // to there is 0.9 of it: no hinge, no break, one piece to the end.
            Spot[] spots = { new Spot("joint", 6.0, 1.0) };
            ShipStructure probe = Barge(spots, 1e9);
            double strength = 1e9 * Peak(probe, 6.0) / 0.9;
            ShipStructure weak = Barge(spots, strength);
            Assert.That(Peak(weak, 6.0), Is.EqualTo(0.9).Within(1e-6), "she bends to 0.9 of its strength there");
            SinkTimeline timeline = Baked(weak, Sea(true)).Timeline();
            Assert.That(SimMath.Abs(timeline.Bending), Is.LessThan(1.0), "and under her strength everywhere");
            Assert.That(EventsOf(timeline, SinkTimeline.EventKind.Hinging).Count, Is.EqualTo(0), "no hinge starts");
            Assert.That(EventsOf(timeline, SinkTimeline.EventKind.Parted).Count, Is.EqualTo(0), "she never parts");
            Assert.That(timeline.Leaves.Length, Is.EqualTo(1), "she is one piece to the end");
            Assert.That(OutcomeClassifier.Labels(timeline), Does.Not.Contain(OutcomeClassifier.Outcome.BrokeInTwo));
        }

        [Test]
        public void TheFirstStationPastOneIsWhereSheBreaks()
        {
            // Two weak spots: amidships, keeping less of her strength, and a third of her length
            // from her bow, where she bends most. Read with breaking off, the one whose bending
            // reaches its strength first is where the hinge starts, then, and where she parts.
            Spot[] spots = { new Spot("amidships", 0.0, 0.55), new Spot("forward", 6.0, 1.0) };
            ShipStructure probe = Barge(spots, 1e9);
            double peak = Peak(probe, 6.0);
            double strength = 1e9 * peak / 1.6;
            List<double[]> rows = Moments(probe, new[] { 0.0, 6.0 });
            string first = "";
            double firstAt = double.PositiveInfinity;
            foreach (double[] row in rows)
            {
                for (int spot = 0; spot < 2; spot++)
                {
                    double share = SimMath.Abs(row[1 + spot]) * 1e9 / strength / spots[spot].Share;
                    if (share >= 1.0 - Reached && row[0] < firstAt)
                    {
                        firstAt = row[0];
                        first = spots[spot].Name;
                    }
                }
            }

            Assert.That(first, Is.Not.EqualTo(""), "one of them is overloaded");
            SinkTimeline timeline = Baked(Barge(spots, strength), Sea(true)).Timeline();
            List<SinkTimeline.Event> hinges = EventsOf(timeline, SinkTimeline.EventKind.Hinging);
            List<SinkTimeline.Event> parts = EventsOf(timeline, SinkTimeline.EventKind.Parted);
            Assert.That(hinges.Count, Is.GreaterThan(0), "a hinge starts");
            Assert.That(hinges[0].Name, Is.EqualTo(first), "at the spot overloaded first");
            Assert.That(hinges[0].Seconds, Is.EqualTo(firstAt).Within(TestData.Sea().StepMax), "when it is");
            Assert.That(parts[0].Name, Is.EqualTo(first), "and she parts there");
            double x = first == "amidships" ? spots[0].X : spots[1].X;
            Assert.That(timeline.SpanOf(1).Y, Is.EqualTo(x).Within(1e-6), "her aft piece runs to it");
            Assert.That(timeline.SpanOf(2).X, Is.EqualTo(x).Within(1e-6), "her fore piece from it");
            Assert.That(
                parts[0].Seconds - hinges[0].Seconds,
                Is.EqualTo(TestData.Sea().HingeSeconds).Within(2.0),
                "the hinge runs its time");
        }

        [Test]
        public void EachPieceKeepsItsCellsAndMass()
        {
            // Cut at a weak spot, each piece has the part of every cell and of her mass on its side
            // of the cut — together hers — its own stepper over them, and its own pose.
            ShipStructure structure = TestData.FixtureStructure(WeakHull);
            Vec2 ends = PieceStructure.SpanOf(structure).Held();
            double cut = 2.0;
            ShipStructure aft = PieceStructure.Cut(structure, ends.X, cut);
            ShipStructure fore = PieceStructure.Cut(structure, cut, ends.Y);
            Assert.That(
                aft.TotalMass() + fore.TotalMass(), Is.EqualTo(structure.TotalMass()).Within(1e-6), "her mass, all of it");
            foreach (FloodCell cell in structure.Cells)
            {
                double parts = 0.0;
                foreach (ShipStructure piece in new[] { aft, fore })
                {
                    int named = piece.CellNamed(cell.Name);
                    if (named != -1)
                    {
                        parts += piece.Cells[named].Volume();
                    }
                }

                Assert.That(parts, Is.EqualTo(cell.Volume()).Within(1e-9), "every part of " + cell.Name);
            }

            foreach (ShipStructure piece in new[] { aft, fore })
            {
                Vec2 span = PieceStructure.SpanOf(piece).Held();
                foreach (FloodCell cell in piece.Cells)
                {
                    Assert.That(cell.Low.X >= span.X - 1e-9 && cell.High.X <= span.Y + 1e-9, Is.True);
                }

                double[] centre = piece.MassCentre();
                Assert.That(centre[0] > span.X && centre[0] < span.Y, Is.True, "its mass on its own stretch");
                Assert.That(piece.Problems(), Is.Empty, "a structure the physics reads");
            }

            int torn = 0;
            foreach (ShipOpening opening in aft.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Torn)
                {
                    torn += 1;
                    Assert.That(opening.Centre.X, Is.EqualTo(cut).Within(1e-9), "on the cut");
                }
            }

            Assert.That(torn, Is.GreaterThan(0), "the cut face is open to the sea");

            // The barge broken: each piece's cells are its cut's, and its pose its own.
            Spot[] spots = { new Spot("joint", 6.0, 1.0) };
            ShipStructure barge = Barge(spots, 1e9 * Peak(Barge(spots, 1e9), 6.0) / 1.5);
            SinkTimeline timeline = Baked(barge, Sea(true)).Timeline();
            Assert.That(timeline.Leaves.Length, Is.EqualTo(2), "she broke in two");
            for (int leaf = 0; leaf < timeline.Leaves.Length; leaf++)
            {
                Vec2 span = timeline.SpanOf(timeline.Leaves[leaf]);
                ShipStructure piece = PieceStructure.Cut(barge, span.X, span.Y);
                Assert.That(timeline.LeafCells[leaf], Is.EqualTo(piece.Cells.Count), "the leaf's cells its cut's");
            }

            int last = timeline.Count() - 1;
            Assert.That(timeline.RotationOf(last, 0), Is.Not.EqualTo(timeline.RotationOf(last, 1)), "a pose each");
        }

        [Test]
        public void ACutCellSplitsItsWaterByVolume()
        {
            // One cell from -10 to 10 holding water, a weak spot at -2: cut there level, its aft
            // part keeps 40% of the water, its fore part 60% — all of it — and trimmed by the head
            // the aft part keeps what lies aft of the cut at the level.
            BoxBarge barge = new BoxBarge(Length, 10.0, 8.0, 4.0, 3.0);
            barge.SectionLength = 2.0;
            barge.Cell("hold", new Vec3(-10.0, -4.0, -5.0), new Vec3(10.0, 2.0, 5.0));
            ShipStructure structure = barge.Structure();
            structure.Strength = new GirderStrength();
            structure.Strength.Hog = 1e9;
            structure.Strength.Sag = 1e9;
            WeakSpot spot = new WeakSpot();
            spot.Name = "joint";
            spot.X = -2.0;
            structure.Strength.Weak = new List<WeakSpot> { spot };
            SeaPhysics sea = TestData.Sea();
            foreach (double pitchedDeg in new[] { 0.0, -4.0 })
            {
                SinkStepper stepper = new SinkStepper(structure, new HitDamage(), sea);
                FloodState state = stepper.Start();
                state.Rotation = Attitude.Pitched(state.Rotation, SimMath.DegToRad(pitchedDeg));
                stepper.Pressures(state);
                double water = 300.0;
                double trapped = 50.0;
                state.Water[0] = water;
                state.Heads[0] = stepper.Head(0, water);
                state.Air[0] = trapped;
                BakePiece piece = new BakePiece(stepper, sea, state, 0);
                piece.Hinge = 0;
                HullBreak breaking = HullBreak.Of(structure, new HitDamage(), sea)!;
                List<BakePiece> parts = breaking.Split(piece, PieceStructure.SpanOf(structure), 1);
                double aft = parts[0].State.Water[0];
                double fore = parts[1].State.Water[0];
                Assert.That(
                    aft + fore, Is.EqualTo(water).Within(1e-9), "none made or lost, at " + TestData.Text(pitchedDeg) + "°");
                if (pitchedDeg == 0.0)
                {
                    Assert.That(aft / water, Is.EqualTo(0.4).Within(1e-9), "level, by the halves' volumes");
                }
                else
                {
                    Assert.That(aft / water, Is.LessThan(0.4), "by the head, less aft of the cut");
                }

                Assert.That(parts[0].State.Heads[0], Is.EqualTo(state.Heads[0]).Within(1e-6), "at its own level");

                // Its trapped air the same way: by the room each half has over its water.
                double aftAir = parts[0].State.Air[0];
                double foreAir = parts[1].State.Air[0];
                Assert.That(aftAir + foreAir, Is.EqualTo(trapped).Within(1e-9), "no air made or lost");
                if (pitchedDeg == 0.0)
                {
                    Assert.That(aftAir / trapped, Is.EqualTo(0.4).Within(1e-9), "level, by the halves' room");
                }
                else
                {
                    Assert.That(aftAir / trapped, Is.GreaterThan(0.4), "by the head, more room aft of the cut");
                }
            }
        }

        /// <summary>
        /// The barge of some spots (Barge), the wall between her aft and middle cells, at x -4,
        /// watertight and never giving way of itself, and her first weak spot wrecking it.
        /// </summary>
        private static ShipStructure WalledBarge(Spot[] spots, double strength)
        {
            ShipStructure structure = Barge(spots, strength);
            ShipWall wall = new ShipWall();
            wall.Name = "wall_a";
            wall.Axis = ShipWall.WallAxis.Across;
            wall.At = -4.0;
            wall.Span = new Vec2(-5.0, 5.0);
            wall.Bottom = -4.0;
            wall.Top = 4.0;
            wall.Cells = new List<string> { "aft", "middle" };
            structure.Walls = new List<ShipWall> { wall };
            structure.Strength!.Weak[0].Wrecks = new List<string> { "wall_a" };
            return structure;
        }

        [Test]
        public void AWallTheSpotWrecksGivesWayAsShePartsThere()
        {
            // Her weak spot a third of her length from her bow wrecks the wall aft of it: it stands
            // while she is whole, and gives way in her aft piece the second she parts there.
            Spot[] spots = { new Spot("joint", 6.0, 1.0) };
            double strength = 1e9 * Peak(WalledBarge(spots, 1e9), 6.0) / 1.5;
            SinkTimeline timeline = Baked(WalledBarge(spots, strength), Sea(true)).Timeline();
            List<SinkTimeline.Event> parts = EventsOf(timeline, SinkTimeline.EventKind.Parted);
            Assert.That(parts.Count, Is.EqualTo(1), "she parts");
            List<SinkTimeline.Event> gave = EventsOf(timeline, SinkTimeline.EventKind.GaveWay);
            Assert.That(gave.Count, Is.EqualTo(1), "the wall gives way once");
            if (parts.Count != 1 || gave.Count != 1)
            {
                return;
            }

            Assert.That(gave[0].Name, Is.EqualTo("panel_wall_a_aft_middle"), "its panel");
            Assert.That(gave[0].Seconds, Is.EqualTo(parts[0].Seconds), "as she parts, never before");
            Assert.That(timeline.SpanOf(gave[0].Piece).Y, Is.EqualTo(6.0).Within(1e-6), "in her aft piece");
        }

        [Test]
        public void APartingElsewhereLeavesTheWallStanding()
        {
            // Parted at the weak spot that names it, the wall's panel has given way in the piece
            // that has it; parted at another, it stands shut, and nothing gives way.
            ShipStructure structure = WalledBarge(new[] { new Spot("joint", 6.0, 1.0), new Spot("other", -12.0, 1.0) }, 1e9);
            SeaPhysics sea = TestData.Sea();
            HullBreak breaking = HullBreak.Of(structure, new HitDamage(), sea)!;
            for (int spot = 0; spot < 2; spot++)
            {
                SinkStepper stepper = new SinkStepper(structure, new HitDamage(), sea);
                BakePiece piece = new BakePiece(stepper, sea, stepper.Start(), 0);
                piece.Hinge = spot;
                List<BakePiece> parts = breaking.Split(piece, PieceStructure.SpanOf(structure), 1);
                BakePiece holder = spot == 0 ? parts[0] : parts[1];
                int panel = holder.Stepper.OpeningNames().IndexOf("panel_wall_a_aft_middle");
                Assert.That(panel, Is.Not.EqualTo(-1), "the piece has the wall, parted at " + spot);
                double wrecked = spot == 0 ? SinkFailures.GaveWay : 0.0;
                Assert.That(holder.State.Opened[panel], Is.EqualTo(wrecked), "given way only where she parts at it");
                int gave = 0;
                foreach (BakePiece part in parts)
                {
                    foreach (SinkTimeline.Event happened in part.Events())
                    {
                        gave += happened.Kind == SinkTimeline.EventKind.GaveWay ? 1 : 0;
                    }
                }

                Assert.That(gave, Is.EqualTo(spot == 0 ? 1 : 0), "and the event with it, parted at " + spot);
            }
        }

        [Test]
        public void ThreePiecesAtMost()
        {
            // Four weak spots keeping almost nothing, and hinges quick enough to part before the
            // barge's pieces go under: she breaks — but into three pieces at most, none shorter
            // than shortest_piece of her length.
            Spot[] spots =
            {
                new Spot("a", -12.0, 1e-4), new Spot("b", -4.0, 1e-4), new Spot("c", 3.0, 1e-4), new Spot("d", 10.0, 1e-4),
            };
            SeaPhysics sea = Sea(true);
            sea.HingeSeconds = 2.0;
            SinkTimeline timeline = Baked(Barge(spots, 1e9), sea, 1200.0).Timeline();
            Assert.That(timeline.Leaves.Length, Is.EqualTo(sea.MostPieces), "three pieces, no more");
            Assert.That(EventsOf(timeline, SinkTimeline.EventKind.Parted).Count, Is.EqualTo(sea.MostPieces - 1));
            foreach (int piece in timeline.Leaves)
            {
                Vec2 span = timeline.SpanOf(piece);
                double stretch = SimMath.Min(span.Y, Length * 0.5) - SimMath.Max(span.X, -Length * 0.5);
                Assert.That(stretch, Is.GreaterThanOrEqualTo(sea.ShortestPiece * Length), "none shorter than its share");
            }

            Assert.That(OutcomeClassifier.Labels(timeline), Does.Contain(OutcomeClassifier.Outcome.BrokeInThree));
        }

        [Test]
        public void AHingeThatWouldMakeOnePieceTooManyHolds()
        {
            // Three weak spots, the barge hinged at the middle one long enough ago and overloaded
            // past what it keeps: while one more piece is allowed it parts there; with her already
            // in most_pieces — two pieces hinging at once, the first parted — it holds, and no
            // threshold of its hinge is left for the bake to land on; nor does it part where a piece
            // would come out shorter than shortest_piece.
            Spot[] spots = { new Spot("a", -10.0, 1.0), new Spot("b", 0.0, 1.0), new Spot("c", 10.0, 1.0) };
            ShipStructure structure = Barge(spots, 1.0);
            SeaPhysics sea = Sea(true);
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), sea);
            FloodState state = stepper.Start();
            int bow = structure.CellNamed("bow");
            state.Water[bow] = 300.0;
            state.Heads[bow] = stepper.Head(bow, 300.0);
            BakePiece piece = new BakePiece(stepper, sea, state, 0);
            piece.Hinge = 1;
            piece.HingedAt = state.Seconds - sea.HingeSeconds - 1.0;
            HullBreak breaking = HullBreak.Of(structure, new HitDamage(), sea)!;
            Vec2 span = PieceStructure.SpanOf(structure).Held();
            int hinge = breaking.Count() - 2;
            Assert.That(breaking.Gaps(piece, span, state, 2)[hinge + 1], Is.LessThan(0.0), "overloaded past its hold");
            Assert.That(breaking.Follow(piece, span, 2), Is.EqualTo(1), "one more piece allowed: it parts");
            double[] full = breaking.Gaps(piece, span, state, sea.MostPieces);
            Assert.That(breaking.Follow(piece, span, sea.MostPieces), Is.EqualTo(-1), "one too many: it holds");
            Assert.That(full[hinge], Is.EqualTo(double.PositiveInfinity), "no time left to land on");
            Assert.That(full[hinge + 1], Is.EqualTo(double.PositiveInfinity), "nor a hold");
            Vec2 shortSpan = new Vec2(-sea.ShortestPiece * Length * 0.5, span.Y).Held();
            breaking.Gaps(piece, shortSpan, state, 2);
            Assert.That(breaking.Follow(piece, shortSpan, 2), Is.EqualTo(-1), "too short a piece aft of it: it holds");
        }

        [Test]
        public void HerPiecesRunAftToForeHoweverSheBroke()
        {
            // Parted midships first, then her aft piece at its own weak spot: her leaves in the
            // order the bake made them are the bow, then the two aft; aft to fore, the stern first —
            // the piece the whole ship's pose follows, and the one her labels are read off.
            SinkTimeline? timeline = SinkTimeline.Opened(
                Header(new[] { -1, 0, 0, 1, 1 }, new[] { -21.0, 2.0, 2.0, 30.0, -21.0, -8.0, -8.0, 2.0 }));
            Assert.That(timeline, Is.Not.Null, "a header the bytes read");
            Assert.That(timeline!.Leaves, Is.EqualTo(new[] { 2, 3, 4 }), "the bake's order: the bow first");
            Assert.That(timeline.PiecesAt(double.PositiveInfinity), Is.EqualTo(new[] { 3, 4, 2 }), "aft to fore");
            Assert.That(timeline.Leaves[timeline.LeafOf(0)], Is.EqualTo(3), "the whole ship's numbers her stern's");
            double[] level = Attitude.Level();
            timeline.Rotations = new List<double>(Attitude.Pitched(level, SimMath.DegToRad(-20.0)));
            timeline.Rotations.AddRange(level);
            timeline.Rotations.AddRange(level);
            double[] leans = OutcomeClassifier.LeansAt(timeline, 0);
            Assert.That(leans[0], Is.EqualTo(0.0).Within(1e-9), "her stern's trim, not her bow's");
        }

        [Test]
        public void AHeaderRefusesPiecesNotInPairs()
        {
            // Past the whole ship her pieces come two to a break, each pair after the piece it
            // broke, none broken twice: a header saying otherwise is no timeline.
            double[] two = { -20.0, 0.0, 0.0, 20.0 };
            double[] four = { -20.0, 0.0, 0.0, 20.0, -20.0, -10.0, -10.0, 0.0 };
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0, 0 }, two)), Is.Not.Null);
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0, 0, 1, 1 }, four)), Is.Not.Null);
            double[] half = { -20.0, 0.0 };
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0 }, half)), Is.Null, "one alone");
            double[] three = { -20.0, 0.0, -20.0, -10.0, -10.0, 0.0 };
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0, 0, 1 }, three)), Is.Null, "an odd one out");
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0, 1 }, two)), Is.Null, "no sibling");
            Assert.That(SinkTimeline.Opened(Header(new[] { -1, 0, 0, 0, 0 }, four)), Is.Null, "broken twice");
        }

        /// <summary>
        /// The header (SinkTimeline.Sections) of a timeline whose pieces broke from some
        /// parents, running as the spans say past the whole ship, a cell per leaf.
        /// </summary>
        private static byte[] Header(int[] parents, double[] spans)
        {
            SinkTimeline timeline = new SinkTimeline();
            timeline.Parents = parents;
            timeline.Spans = spans;
            List<double> born = new List<double>();
            List<int> leafCells = new List<int>();
            for (int piece = 0; piece < parents.Length; piece++)
            {
                born.Add(10.0 * piece);
                if (Array.IndexOf(parents, piece) < 0)
                {
                    leafCells.Add(1);
                }
            }

            timeline.Born = born.ToArray();
            timeline.LeafCells = leafCells.ToArray();
            timeline.Cells = timeline.LeafCells.Length;
            return timeline.Sections()[0];
        }

        [Test]
        public void ABrokenTimelineRoundTripsItsBytes()
        {
            // FORMAT 5 (D11): a pose per piece — her pieces, where each runs and what it broke from,
            // each leaf's sea, attitude and cells, each event's piece — read back from the bytes as
            // the bake made them.
            Spot[] spots = { new Spot("joint", 6.0, 1.0) };
            ShipStructure barge = Barge(spots, 1e9 * Peak(Barge(spots, 1e9), 6.0) / 1.5);
            SinkTimeline made = Baked(barge, Sea(true)).Timeline();
            SinkTimeline? read = SinkTimeline.FromBytes(made.ToBytes());
            Assert.That(read, Is.Not.Null, "the bytes read back");
            Assert.That(read!.Spans, Is.EqualTo(made.Spans), "where each piece runs");
            Assert.That(read.Parents, Is.EqualTo(made.Parents), "what each broke from");
            Assert.That(read.Born, Is.EqualTo(made.Born), "and when");
            Assert.That(read.Leaves, Is.EqualTo(made.Leaves));
            Assert.That(read.LeafCells, Is.EqualTo(made.LeafCells));
            Assert.That(read.Seas, Is.EqualTo(made.Seas), "each leaf's sea");
            Assert.That(read.Rotations, Is.EqualTo(made.Rotations), "each leaf's attitude");
            Assert.That(read.Heads, Is.EqualTo(made.Heads));
            Assert.That(read.Events.Count, Is.EqualTo(made.Events.Count));
            for (int at = 0; at < made.Events.Count; at++)
            {
                Assert.That(read.Events[at].Piece, Is.EqualTo(made.Events[at].Piece), "each event's piece");
            }

            Assert.That(read.Digest(), Is.EqualTo(made.Digest()), "byte for byte");
        }

        [Test]
        public void APieceLeftAfloatIsNoSinkingAMatchPlays()
        {
            // §5b.1's must-sink rule with breaking: her aft end sealed, her bow holed, she parts
            // amidships — the bow goes, the aft piece floats on its sealed cell: she has not gone,
            // so a match draws such a hit again (MustSink.played).
            BoxBarge barge = new BoxBarge(Length, 10.0, 8.0, 4.0, 3.0);
            barge.SectionLength = 2.0;
            barge.Cell("aft", new Vec3(-20.0, -4.0, -5.0), new Vec3(-6.0, 4.0, 5.0));
            barge.Cell("middle", new Vec3(-6.0, -4.0, -5.0), new Vec3(12.0, 4.0, 5.0));
            barge.Cell("bow", new Vec3(12.0, -4.0, -5.0), new Vec3(20.0, 4.0, 5.0));
            barge.Hole("bow", new Vec3(16.0, -3.0, 5.0), 1.0);
            ShipStructure structure = barge.Structure();
            structure.Strength = new GirderStrength();
            structure.Strength.Hog = 1e6;
            structure.Strength.Sag = 1e6;
            WeakSpot spot = new WeakSpot();
            spot.Name = "joint";
            spot.X = 0.0;
            spot.Share = 1e-3;
            structure.Strength.Weak = new List<WeakSpot> { spot };
            SinkBake bake = Baked(structure, Sea(true), 7200.0);
            SinkTimeline timeline = bake.Timeline();
            Assert.That(timeline.Leaves.Length, Is.EqualTo(2), "she parts");
            List<SinkTimeline.Event> gone = EventsOf(timeline, SinkTimeline.EventKind.Gone);
            Assert.That(gone.Count, Is.EqualTo(1), "one piece goes");
            Assert.That(gone[0].Piece, Is.EqualTo(timeline.Leaves[1]), "her bow");
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "her aft piece floats on");
            Assert.That(timeline.GoneAt, Is.EqualTo(-1.0), "she is not gone while a piece of her floats");
            Assert.That(MustSink.Played(timeline.End), Is.False, "a match draws the hit again");
        }

        [Test]
        public void ATickSPoseIsBuiltOnceAndShared()
        {
            // A tick's pose is asked for again and again — by the sim, the display, the planners —
            // and handed out as built the first time: the same pose, its values a fresh schedule's
            // for that tick, before the hit, whole and sinking, and once she has broken. Asked for
            // in a scene's order — the tick before and the tick now, frame after frame — and once
            // many ticks later, the answer is the same.
            ShipLayout layout = TestData.Fleet().Layout(WeakHull)!;
            SinkSchedule schedule = WeakSchedule(layout);
            SinkSchedule fresh = WeakSchedule(layout);
            SinkTimeline.Event parted = EventsOf(schedule.Timeline()!, SinkTimeline.EventKind.Parted)[0];
            int broken = schedule.PhysicsTick(parted.Seconds) + Ticks.Rate;
            Assert.That(schedule.PoseAt(broken).Standing.Length, Is.EqualTo(2), "she has broken by then");
            foreach (int tick in new[] { 0, schedule.HitTick() + Ticks.Rate, broken - 1, broken, broken + 1 })
            {
                ShipPose pose = schedule.PoseAt(tick);
                schedule.PoseAt(tick - 1);
                Assert.That(schedule.PoseAt(tick), Is.SameAs(pose), "tick " + tick + ": the same pose again");
                AssertPosesEqual(pose, fresh.PoseAt(tick), "tick " + tick);
            }

            AssertPosesEqual(schedule.PoseAt(0), fresh.PoseAt(0), "the first tick, asked again late");
        }

        [Test]
        public void APieceNumbersItsGoneRailingsAgainOnlyWhenTheBrokenChange()
        {
            // Once she has broken, every tick honours each piece with the railings of hers the
            // match has broken (Pieces.honour), numbered among the piece's own (Pieces.gone). The
            // numbering is kept and made again only when those railings change: the same ones in a
            // fresh list are the list kept, one more a new list with it, none an empty one. Each
            // time the piece's Surfaces stand as the list says.
            ShipLayout layout = TestData.Fleet().Layout(WeakHull)!;
            SinkSchedule schedule = WeakSchedule(layout);
            SinkTimeline.Event parted = EventsOf(schedule.Timeline()!, SinkTimeline.EventKind.Parted)[0];
            int tick = schedule.PhysicsTick(parted.Seconds) + Ticks.Rate;
            ShipPose pose = schedule.PoseAt(tick);
            Assert.That(pose.Standing.Length, Is.EqualTo(2), "she is in two pieces");
            BrawlRules rules = TestData.Rules();
            SeaPhysics sea = TestData.Sea();
            ShapeStock stock = new ShapeStock();
            Surfaces deck = ShapeStock.DeckOf(stock, layout, TestData.Grid());
            Faces faces = new Faces(layout, deck, rules.BraceHoldsTo, sea.CapsizedMovement, stock);
            Pieces pieces = new Pieces(layout, schedule, faces, rules.BraceHoldsTo, sea.CapsizedMovement, sea, stock);
            List<PropState> props = PropState.FromLayout(layout);
            foreach (int piece in pose.Standing)
            {
                Surfaces surfaces = pieces.Faces(piece).Surfaces((int)Faces.Up.Deck);
                List<ShipRailing> railings = pieces.Layout(piece).Railings;
                pieces.Honour(piece, pose, new List<int>(), props);
                List<int> standing = new List<int>();
                for (int railing = 0; railing < railings.Count; railing++)
                {
                    if (Railed(surfaces, railings[railing]))
                    {
                        standing.Add(railing);
                    }
                }

                Assert.That(standing.Count, Is.GreaterThan(1), "piece " + piece + " has railings standing");
                int first = standing[0];
                int second = standing[standing.Count - 1];
                List<int> hers = new List<int> { pieces.Rail(piece, first) };
                List<int> gone = pieces.Gone(piece, hers);
                Assert.That(gone, Is.EqualTo(new List<int> { first }), "piece " + piece + ": the one of its own");
                List<int> again = new List<int> { pieces.Rail(piece, first) };
                Assert.That(pieces.Gone(piece, again), Is.SameAs(gone), "piece " + piece + ": the same, kept");
                pieces.Honour(piece, pose, again, props);
                Assert.That(pieces.Gone(piece, hers), Is.SameAs(gone), "piece " + piece + ": honoured, still kept");
                Assert.That(Railed(surfaces, railings[first]), Is.False, "piece " + piece + ": it is gone");
                Assert.That(Railed(surfaces, railings[second]), Is.True, "piece " + piece + ": the other stands");
                hers.Add(pieces.Rail(piece, second));
                List<int> more = pieces.Gone(piece, hers);
                Assert.That(more, Is.EqualTo(new List<int> { first, second }), "piece " + piece + ": one more");
                Assert.That(ReferenceEquals(more, gone), Is.False, "piece " + piece + ": numbered again");
                pieces.Honour(piece, pose, hers, props);
                Assert.That(Railed(surfaces, railings[second]), Is.False, "piece " + piece + ": both gone");
                Assert.That(pieces.Gone(piece, new List<int>()), Is.Empty, "piece " + piece + ": none");
                pieces.Honour(piece, pose, new List<int>(), props);
                Assert.That(Railed(surfaces, railings[first]), Is.True, "piece " + piece + ": standing again");
            }
        }

        /// <summary>Whether a ship's Surfaces hold a body crossing a railing at its middle.</summary>
        private static bool Railed(Surfaces surfaces, ShipRailing railing)
        {
            Vec2 middle = ((railing.From + railing.To).Held() / 2.0).Held();
            Vec2 across = ((railing.To - railing.From).Held().Orthogonal().Normalized().Held() * 0.5).Held();
            Vec3 from = new Vec3(middle.X - across.X, 0.0, middle.Y - across.Y).Held();
            Vec3 to = new Vec3(middle.X + across.X, 0.0, middle.Y + across.Y).Held();
            return surfaces.Railed(from, to, railing.Platform, TestData.Rules());
        }

        /// <summary>That a pose holds another's values, and each piece's its piece's.</summary>
        private static void AssertPosesEqual(ShipPose pose, ShipPose expected, string label)
        {
            Assert.That(pose.Transform, Is.EqualTo(expected.Transform), label + ": where she stands");
            Assert.That(pose.Sink, Is.EqualTo(expected.Sink), label + ": how far she has sunk");
            Assert.That(pose.TrimDeg, Is.EqualTo(expected.TrimDeg), label + ": her trim");
            Assert.That(pose.HeelDeg, Is.EqualTo(expected.HeelDeg), label + ": her heel");
            Assert.That(pose.Levels, Is.EqualTo(expected.Levels), label + ": her cells' water");
            Assert.That(pose.Pockets, Is.EqualTo(expected.Pockets), label + ": their air");
            Assert.That(pose.Lit, Is.EqualTo(expected.Lit), label + ": their light");
            Assert.That(pose.DoorsShut, Is.EqualTo(expected.DoorsShut), label + ": her doors");
            Assert.That(pose.Opened, Is.EqualTo(expected.Opened), label + ": what has failed");
            Assert.That(pose.Falls.Count, Is.EqualTo(expected.Falls.Count), label + ": her funnels' falls");
            Assert.That(pose.Felled.Count, Is.EqualTo(expected.Felled.Count), label + ": those landed");
            Assert.That(pose.Collapsed, Is.EqualTo(expected.Collapsed), label + ": what has collapsed");
            Assert.That(pose.Collapsing, Is.EqualTo(expected.Collapsing), label + ": what is collapsing");
            Assert.That(pose.BrokenRailings, Is.EqualTo(expected.BrokenRailings), label + ": her railings");
            Assert.That(pose.Lurch, Is.EqualTo(expected.Lurch), label + ": her lurch");
            Assert.That(pose.LurchWarning, Is.EqualTo(expected.LurchWarning), label + ": its warning");
            Assert.That(pose.Standing, Is.EqualTo(expected.Standing), label + ": the pieces she is in");
            Assert.That(pose.Pieces.Count, Is.EqualTo(expected.Pieces.Count), label + ": her pieces");
            for (int piece = 0; piece < Math.Min(pose.Pieces.Count, expected.Pieces.Count); piece++)
            {
                ShipPose own = pose.OfPiece(piece);
                ShipPose theirs = expected.OfPiece(piece);
                Assert.That(own.Transform, Is.EqualTo(theirs.Transform), label + ": piece " + piece + " stands");
                Assert.That(own.Levels, Is.EqualTo(theirs.Levels), label + ": piece " + piece + "'s water");
                Assert.That(own.Pockets, Is.EqualTo(theirs.Pockets), label + ": piece " + piece + "'s air");
                Assert.That(own.Lit, Is.EqualTo(theirs.Lit), label + ": piece " + piece + "'s light");
            }
        }

        [Test]
        public void TheWeakHullBreaksInTwoOnHerPinnedSeed()
        {
            // §5b.4 layer 3: her match hit on breaks_in_two — after the must-sink rule — parts her
            // once, and every piece goes; with its holes × 0.9 and × 1.1 the same, so the seed sits
            // far from the threshold.
            BreaksIn("breaks_in_two", 2, OutcomeClassifier.Outcome.BrokeInTwo);
        }

        [Test]
        public void WithHerSecondWeakSpotSheBreaksInThree()
        {
            // The same on breaks_in_three: her second weak spot parts too — three pieces, all gone.
            BreaksIn("breaks_in_three", 3, OutcomeClassifier.Outcome.BrokeInThree);
        }

        /// <summary>
        /// The weak hull's match hit on a pinned seed, baked with its holes × 0.9, × 1, × 1.1:
        /// in so many pieces every time, labelled so, every piece gone.
        /// </summary>
        private static void BreaksIn(string seedName, int pieces, OutcomeClassifier.Outcome label)
        {
            ShipLayout weak = TestData.FixtureLayout(WeakHull);
            SinkScenario scenario = TestData.ReferenceScenario("steamer_open_sea");
            SeaPhysics sea = TestData.Sea();
            MustSink.Choice choice = TestData.WeakChoice(seedName);
            foreach (double scale in new[] { 0.9, 1.0, 1.1 })
            {
                SinkTimeline timeline = choice.Timeline!;
                if (scale != 1.0)
                {
                    HitDamage scaled = new HitDamage();
                    scaled.Jammed = choice.Damage!.Jammed;
                    scaled.LeftOpen = choice.Damage.LeftOpen;
                    scaled.Weakened = choice.Damage.Weakened;
                    scaled.WeakenedTo = choice.Damage.WeakenedTo;
                    scaled.SeaDepth = choice.Damage.SeaDepth;
                    scaled.WaveHeight = choice.Damage.WaveHeight;
                    foreach (ShipOpening opening in choice.Damage.Openings)
                    {
                        ShipOpening hole = opening.Copy();
                        hole.Area = opening.Area * scale;
                        scaled.Openings.Add(hole);
                    }

                    timeline = SinkBake.Of(weak.Structure!, scaled, sea, scenario.BakeCap).Timeline();
                }

                string times = ", × " + TestData.Text(scale);
                Assert.That(timeline.Leaves.Length, Is.EqualTo(pieces), pieces + " pieces" + times);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "every piece gone" + times);
                Assert.That(OutcomeClassifier.Labels(timeline), Does.Contain(label), "labelled so" + times);
            }
        }

        /// <summary>
        /// The weak hull's match on her pinned breaks_in_two seed, as a MatchConfig of her
        /// (MatchConfig.from_rules on steamer_weak) has its schedule.
        /// </summary>
        private static SinkSchedule WeakSchedule(ShipLayout layout)
        {
            return TestData.BreakingSchedule(layout);
        }

        [Test]
        [Category("Bots")]
        public void BotsFindNoWayAcrossTheGap()
        {
            // D10: once she has broken, the way a bot finds on a piece of her is that piece's walk
            // graph alone (BotFloors.Footing): every doorway and stair it leads through stands on
            // the piece's own stretch, none across the gap to another.
            MatchConfig config = Sims.Breaking(2, null);
            SinkSchedule schedule = config.Schedule();
            SinkTimeline.Event parted = EventsOf(schedule.Timeline()!, SinkTimeline.EventKind.Parted)[0];
            ShipPose pose = schedule.PoseAt(schedule.PhysicsTick(parted.Seconds) + Ticks.Rate);
            BotFloors floors = BotInputSource.FloorsOf(config);
            Assert.That(pose.Standing.Length, Is.EqualTo(2), "she is in two pieces");
            foreach (int piece in pose.Standing)
            {
                Vec2 span = schedule.SpanOf(piece);
                WalkGraph graph = floors.Graph(BotFloors.Footing(piece, (int)Faces.Up.Deck));
                Assert.That(graph.ZoneCount(), Is.GreaterThan(0), "piece " + piece + " has floors to walk");
                foreach (WalkGraph.Portal portal in graph.Portals())
                {
                    foreach (Vec3 at in new[] { portal.Entry, portal.Exit })
                    {
                        Assert.That(
                            at.X >= span.X - 1e-3 && at.X <= span.Y + 1e-3,
                            Is.True,
                            "piece " + piece + "'s way at x " + at.X + " stays on it");
                    }
                }
            }
        }

        /// <summary>
        /// The weak hull's match on her pinned breaks_in_two seed, as config.Schedule() bakes
        /// it — made anew each time here, its sinking baked with it.
        /// </summary>
        private static MatchConfig WeakMatch()
        {
            MatchConfig weak = MatchConfig.FromRules(
                TestData.MatchRules(), TestData.PinnedSeed("breaks_in_two"), 2, "steamer_weak", TestData.Fleet());
            weak.CountdownTicks = 0;
            return weak;
        }

        [Test]
        [Category("Long")]
        public void BodyBelongsToThePieceUnderIt()
        {
            // The weak hull's match, jumped to just before she parts: once she has, every body
            // is on the piece under it, its points in that piece's space; one in the air past
            // its piece's torn end, over the other's stretch, is carried there through the
            // world.
            MatchConfig config = WeakMatch();
            SinkTimeline timeline = config.Schedule().Timeline()!;
            SinkTimeline.Event parted = EventsOf(timeline, SinkTimeline.EventKind.Parted)[0];
            int tick = config.Schedule().PhysicsTick(parted.Seconds);
            MatchSim sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, tick - Ticks.Rate), config);
            List<InputFrame?> idle = new List<InputFrame?>();
            for (int seat = 0; seat < config.Seats; seat++)
            {
                idle.Add(new InputFrame(seat, 0, Vec2i.Zero));
            }

            // Through the first tick she stands in two pieces.
            while (sim.Pose().Standing.Length < 2)
            {
                sim.Step(idle);
            }

            sim.Step(idle);
            ShipPose pose = sim.Pose();
            Assert.That(pose.Standing.Length, Is.EqualTo(2), "she is in two pieces");
            foreach (PlayerState seated in sim.State.Seats)
            {
                Assert.That(pose.Standing, Does.Contain(seated.Piece), "seat " + seated.Seat + " on a piece she is in");
                if (seated.Body == PlayerState.PlayerBody.Grounded)
                {
                    int over = sim.Pieces.PieceAt(pose.Standing, seated.Pos.X);
                    Assert.That(seated.Piece, Is.EqualTo(over), "seat " + seated.Seat + " on the piece under it");
                }
            }

            // Seat 0 in the air just past the aft piece's torn end, over the fore piece's stretch.
            int aft = pose.Standing[0];
            int fore = pose.Standing[1];
            PlayerState player = sim.State.Seats[0];
            player.Piece = aft;
            player.Body = PlayerState.PlayerBody.Airborne;
            player.Surface = Surfaces.None;
            player.Pos = new Vec3(timeline.SpanOf(aft).Y + 1.5, 3.0, 0.0).Held();
            player.Vel = Vec3.Zero;
            player.FallFrom = player.Pos.Y;
            Vec3 world = (pose.OfPiece(aft).Transform * player.Pos).Held();
            sim.Step(idle);
            Assert.That(player.Piece, Is.EqualTo(fore), "carried onto the fore piece");
            Vec3 now = (sim.Pose().OfPiece(fore).Transform * player.Pos).Held();
            Assert.That(now.DistanceTo(world), Is.LessThan(0.2), "where it was in the world, a tick's fall on");
        }

        [Test]
        [Category("Long")]
        public void ContinuationIsExactAcrossABreak()
        {
            // D5: the weak hull's match from a second before she parts to two after, two seats
            // walking fore and aft and shoving — resumed from a snapshot before, at and after
            // the break, every resumed match continues to the same snapshot.
            MatchConfig config = WeakMatch();
            SinkTimeline.Event parted = EventsOf(config.Schedule().Timeline()!, SinkTimeline.EventKind.Parted)[0];
            int tick = config.Schedule().PhysicsTick(parted.Seconds);
            MatchSim sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, tick - Ticks.Rate), config);
            List<InputFrame?> Scene(int at)
            {
                int shove = at % 40 == 20 ? InputFrame.Shove : 0;
                return new List<InputFrame?>
                {
                    Sims.Frame(0, new Vec2(1.0, 0.0), 0, 0.0), Sims.Frame(1, new Vec2(-1.0, 0.0), shove, 180.0),
                };
            }

            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int at = 0; at < 3 * Ticks.Rate; at++)
            {
                sim.Step(Scene(at));
                played.Add(sim.Snapshot());
            }

            Assert.That(sim.Pose().Standing.Length, Is.EqualTo(2), "she has parted by its end");
            foreach (int start in new[] { 0, Ticks.Rate - 1, Ticks.Rate, Ticks.Rate + 1, 2 * Ticks.Rate })
            {
                MatchSim resumed = MatchSim.FromSnapshot(played[start], config);
                int diverged = -1;
                for (int at = start; at < played.Count - 1; at++)
                {
                    resumed.Step(Scene(at));
                    if (diverged == -1 && !Snapshots.Same(resumed.Snapshot(), played[at + 1]))
                    {
                        diverged = at;
                    }
                }

                Assert.That(
                    diverged, Is.EqualTo(-1), "resumed " + start + " ticks in, every tick the same, events and all");
            }
        }
    }
}

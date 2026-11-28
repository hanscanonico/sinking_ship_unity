using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_faces.gd. Every face of the ship's boxes is
    /// a surface (§5b.3, SH32): which are floors the attitude decides — the axis nearest the
    /// world's up, kept through the band — and a body is upright to the world on whichever it
    /// stands on. One room on test data: a floor, the deck over it, a wall at each end, a wall
    /// to port and a wall to starboard with a doorway in it.
    /// Where the Godot suite takes a match only for its pose, the pose is a schedule's built
    /// as a match builds it (TestData.MatchPose).
    /// Left out until MatchSim is ported, each stepping a match:
    /// test_nobody_walks_between_35_and_55_degrees, test_body_slides_into_the_corner,
    /// test_brace_holds_up_to_the_band_top,
    /// test_a_match_continues_exactly_as_she_turns_onto_another_face,
    /// test_a_door_that_gave_way_is_open_on_any_face and
    /// test_no_jump_off_a_face_the_world_turned_under_it; and the second half of
    /// test_wall_is_a_floor_past_55_degrees_of_roll, test_door_in_a_floor_is_a_hole and
    /// test_upside_down_deck_underside_is_a_floor, a body stood in a match held over (their
    /// first halves, asked of Faces and its Surfaces, are here).
    /// </summary>
    public class FacesTests
    {
        /// <summary>The room's floor and the deck over it, ship-local.</summary>
        private const double Floor = 0.0;
        private const double Deck = 2.5;

        /// <summary>
        /// Where its walls' inner faces stand, and the doorway's half width in the starboard
        /// wall, by the bow's x.
        /// </summary>
        private const double PortFace = -2.9;
        private const double StarboardFace = 2.9;
        private const double Door = 0.55;

        /// <summary>The room: platforms at Floor and Deck, 0.2 m walls between them.</summary>
        private static ShipLayout Room()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.DeckThickness = 0.2;
            layout.MinSeats = 1;
            layout.MaxSeats = 4;
            foreach (double height in new[] { Floor, Deck })
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Area = new Rect2(-5.0, -3.0, 10.0, 6.0);
                platform.Height = height;
                layout.Platforms.Add(platform);
            }

            foreach (Rect2 wall in new[]
            {
                new Rect2(-5.0, PortFace - 0.2, 10.0, 0.2),
                new Rect2(-5.0, StarboardFace, 5.0 - Door, 0.2),
                new Rect2(Door, StarboardFace, 5.0 - Door, 0.2),
                new Rect2(-5.1, -3.0, 0.2, 6.0),
                new Rect2(4.9, -3.0, 0.2, 6.0),
            })
            {
                ShipBlocker blocker = new ShipBlocker();
                blocker.Shape = ShipBlocker.BlockerShape.Box;
                blocker.Area = wall;
                blocker.Bottom = Floor;
                blocker.Top = Deck;
                layout.Blockers.Add(blocker);
            }

            layout.Spawns.Add(Vec3.Zero);
            return layout;
        }

        /// <summary>SimFixtures.tilted: a ship held at a trim and a heel, lifted well clear of the sea so that only the tilt matters.</summary>
        private static SinkScenario Tilted(double trimDeg, double heelDeg)
        {
            return TestData.ScenarioOf(new[] { new[] { 0.0, -10.0, trimDeg, heelDeg } });
        }

        private static Faces FacesOf(ShipLayout layout)
        {
            return new Faces(layout, TestData.Surfaces(layout), TestData.Rules().BraceHoldsTo, true);
        }

        [Test]
        public void WallIsAFloorPast55DegreesOfRoll()
        {
            BrawlRules rules = TestData.Rules();
            Faces faces = FacesOf(Room());
            ShipPose over = TestData.MatchPose(Room(), Tilted(0.0, 54.0));
            Assert.That(Faces.UpAfter(over, (int)Faces.Up.Deck, rules.BraceHoldsTo), Is.EqualTo((int)Faces.Up.Deck));
            ShipPose past = TestData.MatchPose(Room(), Tilted(0.0, 56.0));
            Assert.That(Faces.UpAfter(past, (int)Faces.Up.Deck, rules.BraceHoldsTo), Is.EqualTo((int)Faces.Up.Port));

            // Port up: the starboard wall's inner face is a floor, at its height along port's up.
            Surfaces walls = faces.Surfaces((int)Faces.Up.Port);
            Vec3 above = (Faces.ToFrame((int)Faces.Up.Port) * new Vec3(-2.0, 1.2, 0.0).Held()).Held();
            int under = walls.Landing(above);
            Assert.That(under, Is.Not.EqualTo(Surfaces.None), "something to land on");
            Assert.That(walls.HeightAt(under, above), Is.EqualTo(-StarboardFace).Within(1e-6), "the wall's face");
        }

        [Test]
        public void DoorInAFloorIsAHole()
        {
            Faces faces = FacesOf(Room());
            Surfaces walls = faces.Surfaces((int)Faces.Up.Port);
            Basis turn = Faces.ToFrame((int)Faces.Up.Port);

            // Feet on the starboard wall's face, beside the doorway and over it.
            Vec3 beside = (turn * new Vec3(-2.0, 1.2, StarboardFace).Held()).Held();
            Vec3 over = (turn * new Vec3(0.0, 1.2, StarboardFace).Held()).Held();
            double step = TestData.Rules().StepHeight;
            Assert.That(walls.Under(beside, step), Is.Not.EqualTo(Surfaces.None), "the wall holds a body beside it");
            Assert.That(walls.Under(over, step), Is.EqualTo(Surfaces.None), "the doorway holds none");
        }

        [Test]
        public void UpsideDownDeckUndersideIsAFloor()
        {
            Faces faces = FacesOf(Room());
            Surfaces undersides = faces.Surfaces((int)Faces.Up.Keel);
            Vec3 middle = (Faces.ToFrame((int)Faces.Up.Keel) * new Vec3(0.0, 1.2, 0.0).Held()).Held();
            int under = undersides.Landing(middle);
            Assert.That(
                undersides.HeightAt(under, middle), Is.EqualTo(-(Deck - 0.2)).Within(1e-6), "the deck over it, below");
        }

        [Test]
        public void SearchesFollowTheAxisNearestUp()
        {
            double keep = TestData.Rules().BraceHoldsTo;
            ShipLayout layout = Room();
            Faces faces = FacesOf(layout);

            // [trim, heel, the face up, the face a body comes down on from the room's middle].
            double[][] rows =
            {
                new[] { 0.0, 0.0, (double)Faces.Up.Deck, Floor },
                new[] { 0.0, 30.0, (double)Faces.Up.Deck, Floor },
                new[] { 0.0, 60.0, (double)Faces.Up.Port, -StarboardFace },
                new[] { 0.0, -60.0, (double)Faces.Up.Starboard, PortFace },
                new[] { 0.0, 90.0, (double)Faces.Up.Port, -StarboardFace },
                new[] { 0.0, 120.0, (double)Faces.Up.Port, -StarboardFace },
                new[] { 0.0, 150.0, (double)Faces.Up.Keel, -(Deck - 0.2) },
                new[] { 0.0, 180.0, (double)Faces.Up.Keel, -(Deck - 0.2) },
                new[] { 70.0, 0.0, (double)Faces.Up.Stern, -4.9 },
                new[] { -70.0, 0.0, (double)Faces.Up.Bow, -4.9 },
            };
            foreach (double[] row in rows)
            {
                string told = "trim " + TestData.Text(row[0]) + " heel " + TestData.Text(row[1]);
                ShipPose pose = TestData.MatchPose(layout, Tilted(row[0], row[1]));
                int up = Faces.UpAfter(pose, (int)Faces.Up.Deck, keep);
                Assert.That(up, Is.EqualTo((int)row[2]), told);
                Vec3 worldUp = (pose.Transform.Basis.Inverse() * Vec3.Up).Normalized();
                for (int other = 0; other < Faces.UpCount; other++)
                {
                    Assert.That(
                        worldUp.Dot(Faces.Axis(up)), Is.GreaterThanOrEqualTo(worldUp.Dot(Faces.Axis(other))), told);
                }

                Surfaces here = faces.Surfaces(up);
                Vec3 middle = (Faces.ToFrame(up) * new Vec3(-2.0, 1.2, 0.0).Held()).Held();
                int under = here.Landing(middle);
                Assert.That(under, Is.Not.EqualTo(Surfaces.None), told);
                Assert.That(here.HeightAt(under, middle), Is.EqualTo(row[3]).Within(1e-6), told);
                Assert.That(faces.Framed(pose, up).SlopeDeg(), Is.LessThanOrEqualTo(keep), told);
            }
        }
    }
}

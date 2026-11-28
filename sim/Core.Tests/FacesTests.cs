using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_faces.gd, test for test. Every face of the
    /// ship's boxes is a surface (§5b.3, SH32): which are floors the attitude decides — the
    /// axis nearest the world's up, kept through the band — and a body is upright to the world
    /// on whichever it stands on. One room on test data: a floor, the deck over it, a wall at
    /// each end, a wall to port and a wall to starboard with a doorway in it.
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

            // A body on her deck as she lies past it stands on that wall, upright to the world.
            MatchSim sim = Held(60.0, new Vec3(-2.0, Floor, 0.0));
            Sims.Step(sim, 3 * Ticks.Rate);
            PlayerState body = sim.State.Seats[0];
            Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Port), "the match stands on her port-facing faces");
            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet");
            Assert.That(body.Pos.Z, Is.EqualTo(StarboardFace).Within(1e-4), "its feet on the starboard wall");
            Assert.That(body.Pos.Y, Is.GreaterThan(Floor + rules.BodyRadius - 1e-4), "off the deck beside it");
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

            // A body walking across it falls through, out of the room.
            MatchSim sim = Held(90.0, new Vec3(-2.0, 1.2, 0.0));
            Sims.Step(sim, 2 * Ticks.Rate);
            PlayerState body = sim.State.Seats[0];
            Assert.That(body.Pos.Z, Is.EqualTo(StarboardFace).Within(1e-4), "on the wall first");
            Sims.Step(sim, Sims.Frame(0, new Vec2(1.0, 0.0), 0, 0.0), Ticks.Rate);
            Assert.That(body.Pos.Z, Is.GreaterThan(StarboardFace + 0.5), "through the doorway, under the wall");
        }

        [Test]
        public void UpsideDownDeckUndersideIsAFloor()
        {
            BrawlRules rules = TestData.Rules();
            Faces faces = FacesOf(Room());
            Surfaces undersides = faces.Surfaces((int)Faces.Up.Keel);
            Vec3 middle = (Faces.ToFrame((int)Faces.Up.Keel) * new Vec3(0.0, 1.2, 0.0).Held()).Held();
            int under = undersides.Landing(middle);
            Assert.That(
                undersides.HeightAt(under, middle), Is.EqualTo(-(Deck - 0.2)).Within(1e-6), "the deck over it, below");
            MatchSim sim = Held(180.0, new Vec3(-2.0, Floor, 0.0));
            Sims.Step(sim, 3 * Ticks.Rate);
            PlayerState body = sim.State.Seats[0];
            Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Keel), "she is upside down");
            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "standing");
            Assert.That(body.Pos.Y, Is.EqualTo(Deck - 0.2).Within(1e-4), "on the deck's underside");
            double head = sim.Pose().WorldHeight((body.Pos + (Vec3.Down * rules.BodyHeight)).Held());
            Assert.That(head, Is.GreaterThan(sim.Pose().WorldHeight(body.Pos)), "its head up in the world");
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

        /// <summary>The watertight door the ship shuts across that doorway, in DooredRoom.</summary>
        private const string Wtd = "wtd_room";

        /// <summary>
        /// The room held at a list, its watertight door Wtd shut from the first tick — or
        /// given way — as a sinking's pose has it (SinkSchedule).
        /// </summary>
        private sealed class DoorPose : SinkSchedule
        {
            private readonly string _door;
            private readonly bool _gaveWay;

            public DoorPose(double heelDeg, double freeboard, string doorName, bool given)
                : base(Tilted(0.0, heelDeg), freeboard, new SimRng(1701))
            {
                _door = doorName;
                _gaveWay = given;
            }

            protected override ShipPose Posed(int tick)
            {
                ShipPose pose = base.Posed(tick);
                pose.DoorsShut[_door] = 1.0;
                if (_gaveWay)
                {
                    pose.Opened[_door] = 2;
                }

                return pose;
            }
        }

        /// <summary>
        /// The room with a watertight door the ship shuts at the hit, Wtd, in its starboard
        /// doorway.
        /// </summary>
        private static ShipLayout DooredRoom()
        {
            ShipLayout layout = Room();
            ShipOpening door = new ShipOpening();
            door.Name = Wtd;
            door.Kind = ShipOpening.OpeningKind.WatertightDoor;
            door.Centre = new Vec3(0.0, (Floor + Deck) * 0.5, StarboardFace + 0.1);
            door.Size = new Vec3(Door * 2.0, Deck - Floor, 0.0);
            door.ShutsAtHit = true;
            layout.Structure = new ShipStructure();
            layout.Structure.Openings.Add(door);
            return layout;
        }

        /// <summary>
        /// A match of one seat on the room — or a layout — held at a list — starboard down —
        /// and a trim, its body placed on the floor at a point.
        /// </summary>
        private static MatchSim Held(double heelDeg, Vec3 at, double trimDeg = 0.0, ShipLayout? layout = null)
        {
            ShipLayout room = layout ?? Room();
            MatchSim sim = Sims.Sim(1, Tilted(trimDeg, heelDeg), room);
            Sims.Place(sim, 0, at);
            return sim;
        }

        [Test]
        public void NobodyWalksBetween35And55Degrees()
        {
            BrawlRules rules = TestData.Rules();
            Vec2 uphill = new Vec2(0.0, -1.0);

            // Below the stand limit a body walks up the slope; in the band it cannot.
            MatchSim walking = Held(rules.StandLimitDeg - 5.0, new Vec3(-2.0, Floor, 1.0));
            Sims.Step(walking, Sims.Frame(0, uphill), Ticks.Rate);
            Assert.That(walking.State.Seats[0].Pos.Z, Is.LessThan(1.0 - 1.0), "up the slope at 30°");
            foreach (double heel in new[] { rules.StandLimitDeg + 1.0, 45.0, rules.BraceHoldsTo - 1.0 })
            {
                MatchSim sim = Held(heel, new Vec3(-2.0, Floor, 1.0));
                Sims.Step(sim, Sims.Frame(0, uphill), Ticks.Rate);
                Assert.That(
                    sim.State.Seats[0].Pos.Z,
                    Is.GreaterThan(1.0),
                    "at " + TestData.Text(heel) + "° it slides however it walks");
            }

            // Along the slope it moves: along the corner it slides into.
            MatchSim along = Held(45.0, new Vec3(-4.5, Floor, 1.0));
            Sims.Step(along, Ticks.Rate);
            Sims.Step(along, Sims.Frame(0, new Vec2(1.0, 0.0), 0, 0.0), Ticks.Rate / 2);
            PlayerState body = along.State.Seats[0];
            Assert.That(body.Pos.X, Is.GreaterThan(-3.5), "toward the bow");
            Assert.That(body.Pos.Z, Is.EqualTo(StarboardFace - rules.BodyRadius).Within(1e-3), "along the corner");
        }

        [Test]
        public void BodySlidesIntoTheCorner()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Held(45.0, new Vec3(-2.0, Floor, -1.0));
            Sims.Step(sim, 3 * Ticks.Rate);
            PlayerState body = sim.State.Seats[0];
            Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Deck), "still on her deck in the band");
            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet");
            Assert.That(body.Pos.Z, Is.EqualTo(StarboardFace - rules.BodyRadius).Within(1e-3), "in the corner");
            Assert.That(body.Vel.Length(), Is.EqualTo(0.0).Within(1e-3), "at rest there");
        }

        [Test]
        public void BraceHoldsUpToTheBandTop()
        {
            BrawlRules rules = TestData.Rules();
            InputFrame brace = Sims.Frame(0, Vec2.Zero, InputFrame.Brace);
            Vec3 start = new Vec3(-2.0, Floor, -1.0);
            MatchSim held = Held(rules.BraceHoldsTo - 1.0, start);
            Sims.Step(held, brace, Ticks.Rate);
            Assert.That(held.State.Seats[0].Bracing, Is.True, "braced");
            Assert.That(held.State.Seats[0].Pos.DistanceTo(start), Is.EqualTo(0.0).Within(1e-3), "it holds there");

            // Its rules holding a brace only to 45°, the same list throws it off.
            MatchSim softer = Held(rules.BraceHoldsTo - 1.0, start);
            BrawlRules less = rules.Copy();
            less.BraceHoldsTo = 45.0;
            softer.Config.Rules = less;
            softer = MatchSim.FromSnapshot(softer.Snapshot(), softer.Config);
            Sims.Step(softer, brace, Ticks.Rate);
            Assert.That(softer.State.Seats[0].Pos.Z, Is.GreaterThan(start.Z + 0.5), "past its hold it goes");

            // Past the band's top the brace holds nothing: the wall is the floor.
            MatchSim past = Held(rules.BraceHoldsTo + 1.0, start);
            Sims.Step(past, brace, 2 * Ticks.Rate);
            Assert.That(past.State.Up[0], Is.EqualTo((int)Faces.Up.Port), "the wall is the floor");
            Assert.That(past.State.Seats[0].Pos.Z, Is.EqualTo(StarboardFace).Within(1e-4), "it fell onto it");
        }

        [Test]
        public void AMatchContinuesExactlyAsSheTurnsOntoAnotherFace()
        {
            // She rolls from upright onto her side and on over (D5): the frame the match
            // stands in is in its snapshot, so a sim rebuilt from any snapshot on the way goes
            // on exactly as the match did — through the turn from her decks to her wall, and
            // from her wall to the undersides of her decks.
            SinkScenario rolling = TestData.ScenarioOf(new[]
            {
                new[] { 0.0, -10.0, 0.0, 0.0 }, new[] { 2.0, -10.0, 0.0, 90.0 }, new[] { 4.0, -10.0, 0.0, 180.0 },
            });
            ShipLayout layout = Room();
            layout.Spawns.Add(new Vec3(2.0, Floor, 1.0));
            MatchSim sim = MatchSim.Create(TestData.Config(2, rolling, 1, layout));
            Sims.Place(sim, 0, new Vec3(-2.0, Floor, -1.0));
            Sims.Place(sim, 1, new Vec3(2.0, Floor, 1.0));
            List<InputFrame?> Frames(int tick) => new List<InputFrame?>
            {
                Sims.Frame(0, new Vec2(1.0, 0.0), 0, 0.0),
                Sims.Frame(1, Vec2.Zero, tick < 45 ? InputFrame.Brace : 0, 0.0),
            };
            List<Dictionary<string, object>> played = new List<Dictionary<string, object>> { sim.Snapshot() };
            for (int tick = 0; tick < 5 * Ticks.Rate; tick++)
            {
                sim.Step(Frames(tick));
                played.Add(sim.Snapshot());
            }

            List<int> ups = new List<int>();
            foreach (Dictionary<string, object> snapshot in played)
            {
                int up = System.Convert.ToInt32(((System.Collections.IList)snapshot["up"])[0]);
                if (!ups.Contains(up))
                {
                    ups.Add(up);
                }
            }

            Assert.That(
                ups,
                Is.EqualTo(new List<int> { (int)Faces.Up.Deck, (int)Faces.Up.Port, (int)Faces.Up.Keel }),
                "deck, wall, under");
            for (int start = 0; start < played.Count - 1; start += 3)
            {
                MatchSim resumed = MatchSim.FromSnapshot(played[start], sim.Config);
                int ahead = SimMath.Min(Ticks.Rate / 2, played.Count - 1 - start);
                for (int offset = 1; offset <= ahead; offset++)
                {
                    resumed.Step(Frames(start + offset - 1));
                    if (!Snapshots.Same(resumed.Snapshot(), played[start + offset]))
                    {
                        Assert.Fail("from tick " + start + " it left the match at " + (start + offset));
                        return;
                    }
                }
            }
        }

        [Test]
        public void ADoorThatGaveWayIsOpenOnAnyFace()
        {
            // Upside down, the room's watertight door stands across its doorway as the pose has
            // it, as on her decks (DoorLeaves): a body walking through is stopped by it shut
            // and passes once it has given way.
            BrawlRules rules = TestData.Rules();
            Dictionary<bool, double> reached = new Dictionary<bool, double>();
            foreach (bool gaveWay in new[] { false, true })
            {
                ShipLayout layout = DooredRoom();
                MatchSim sim = Held(180.0, new Vec3(0.0, Floor, 0.0), 0.0, layout);
                sim.Schedule = new DoorPose(180.0, layout.Freeboard, Wtd, gaveWay);
                Sims.Step(sim, 3 * Ticks.Rate);
                Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Keel), "she is upside down");
                InputFrame towardStarboard = Sims.Frame(0, new Vec2(0.0, -1.0), 0, 0.0);
                Sims.Step(sim, towardStarboard, 2 * Ticks.Rate);
                reached[gaveWay] = sim.State.Seats[0].Pos.Z;
            }

            double leaf = StarboardFace + 0.1 - (Faces.LeafThickness * 0.5);
            Assert.That(reached[false], Is.EqualTo(leaf - rules.BodyRadius).Within(1e-3), "held back by the leaf");
            Assert.That(reached[true], Is.GreaterThan(StarboardFace + 0.2), "through the doorway it gave way in");
        }

        [Test]
        public void NoJumpOffAFaceTheWorldTurnedUnderIt()
        {
            // Kept on her decks however far over she goes (capsized_movement off), a body on
            // her floor rolled 120° has the world's up under it: no take-off, no stamina spent.
            // The Godot test turns the shared sea's switch off while its match is made; here a
            // config reads its own sea, so the match's own is turned off.
            MatchConfig config = TestData.Config(1, Tilted(0.0, 120.0), 1, Room());
            config.Sea().CapsizedMovement = false;
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-2.0, Floor, 0.0));
            PlayerState body = sim.State.Seats[0];
            double stamina = body.Stamina;
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
            Assert.That(sim.State.Up[0], Is.EqualTo((int)Faces.Up.Deck), "still on her decks");
            Assert.That(body.Jumped, Is.False, "it does not take off");
            Assert.That(body.Stamina, Is.EqualTo(stamina), "nothing spent");
            Assert.That(
                double.IsFinite(body.Vel.X) && double.IsFinite(body.Vel.Y) && double.IsFinite(body.Vel.Z),
                Is.True,
                "nothing thrown");
        }
    }
}

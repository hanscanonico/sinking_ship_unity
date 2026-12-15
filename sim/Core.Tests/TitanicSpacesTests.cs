using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_spaces.gd, test for test. The
    /// Titanic's old voids and empty spaces made places (#148): a gash along each cell of
    /// her gash band that was nobody's — forward, boiler room 6 and its bunker, Nos. 3, 2 and
    /// 1 holds deck by deck, the forepeak and its tank; amidships, the bunkers of boiler rooms
    /// 2 to 5; aft, boiler room 1 and its bunker, the engine, turbine and electric rooms, the
    /// after holds deck by deck and the after peak; and the double bottoms under them all —
    /// opens a room in it, over its floor, for someone there to see the sea come in; and No. 2
    /// hold's starboard part beside the firemen's passage, as Plate IV draws it, wide enough for
    /// a body up to the passage's forward end.
    /// </summary>
    public class TitanicSpacesTests
    {
        private Fleet _fleet = null!;
        private ShipLayout _layout = null!;
        private SinkScenario _sinking = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _fleet = TestData.Fleet();
            _layout = _fleet.Layout("titanic")!;
            _sinking = _fleet.Scenario("titanic")!;
        }

        /// <summary>
        /// A hit given by hand on a side of hers from one x to another along her, a depth
        /// under her waterline, 50 mm wide, biting so far inboard.
        /// </summary>
        private static IcebergHit Hit(int side, double from, double to, double depth, double bite)
        {
            IcebergHit hit = new IcebergHit();
            hit.Side = side;
            hit.StartX = from;
            hit.Length = to - from;
            hit.DepthStart = depth;
            hit.DepthEnd = depth;
            hit.Width = 0.05;
            hit.Bite = bite;
            return hit;
        }

        private HitDamage Mapped(IcebergHit hit)
        {
            return HitMapper.Map(hit, _layout.Structure!, _sinking.Hit!, SeedStreams.Derive(1, "sink"));
        }

        /// <summary>A damage's stretch of gash into a cell, or null.</summary>
        private static ShipOpening? Into(HitDamage damage, string cell)
        {
            foreach (ShipOpening opening in damage.Openings)
            {
                if (opening.Joins[0] == cell)
                {
                    return opening;
                }
            }

            return null;
        }

        private static KeyValuePair<string, IcebergHit> Gash(string cell, IcebergHit hit)
        {
            return new KeyValuePair<string, IcebergHit>(cell, hit);
        }

        private void AssertEachOpensAPlace(KeyValuePair<string, IcebergHit>[] gashes)
        {
            foreach (KeyValuePair<string, IcebergHit> gash in gashes)
            {
                string cell = gash.Key;
                ShipOpening? into = Into(Mapped(gash.Value), cell);
                Assert.That(into, Is.Not.Null, "the gash opens the " + cell);
                if (into != null)
                {
                    Assert.That(_layout.OpensPlace(into), Is.True, "into a place people can be in the " + cell);
                }
            }
        }

        [Test]
        public void AGashAlongEachOldVoidOfHerGashBandOpensAPlacePeopleCanBe()
        {
            // Her waterline 10 m over C deck: 9 m under it is her double bottom, 6–7 m her tank top's
            // holds, 4 m their orlop decks, half a metre G deck.
            KeyValuePair<string, IcebergHit>[] gashes =
            {
                Gash("db_boiler_room_6", Hit(1, 58.0, 63.0, 9.0, 0.5)),
                Gash("db_hold_3", Hit(1, 75.0, 80.0, 9.0, 0.5)),
                Gash("db_hold_2", Hit(-1, 90.0, 95.0, 9.0, 0.5)),
                Gash("db_hold_1", Hit(1, 103.0, 108.0, 9.0, 0.5)),
                Gash("boiler_room_6", Hit(1, 56.0, 66.0, 6.0, 0.5)),
                Gash("hold_3_port", Hit(-1, 74.0, 80.0, 7.0, 0.5)),
                Gash("hold_3_starboard", Hit(1, 74.0, 80.0, 7.0, 0.5)),
                Gash("hold_3", Hit(1, 74.0, 80.0, 2.5, 0.5)),
                Gash("hold_2_port", Hit(-1, 90.0, 95.0, 7.0, 0.5)),
                Gash("hold_2", Hit(1, 90.0, 95.0, 2.5, 0.5)),
                Gash("hold_1", Hit(1, 104.0, 108.0, 6.0, 0.5)),
                Gash("hold_1_tween", Hit(-1, 104.0, 108.0, 0.5, 0.5)),
                Gash("db_boiler_room_1", Hit(1, -26.0, -18.0, 9.0, 0.5)),
                Gash("boiler_room_1", Hit(-1, -27.0, -21.0, 6.0, 0.5)),
                Gash("db_engine_room", Hit(-1, -45.0, -32.0, 9.0, 0.5)),
                Gash("engine_room", Hit(1, -45.0, -32.0, 5.0, 0.5)),
                Gash("db_turbine_room", Hit(1, -62.0, -52.0, 9.0, 0.5)),
                Gash("turbine_room", Hit(-1, -62.0, -52.0, 5.0, 0.5)),
                Gash("db_electric_room", Hit(-1, -82.0, -70.0, 9.0, 0.5)),
                Gash("electric_room", Hit(1, -82.0, -70.0, 4.0, 0.5)),
                Gash("electric_room_tween", Hit(-1, -82.0, -70.0, 0.5, 0.5)),
                Gash("db_after_hold_fwd", Hit(1, -98.0, -88.0, 9.0, 0.5)),
                Gash("after_hold_fwd", Hit(-1, -98.0, -88.0, 6.0, 0.5)),
                Gash("after_hold_fwd_orlop", Hit(1, -98.0, -88.0, 2.5, 0.5)),
                Gash("after_hold_fwd_tween", Hit(-1, -98.0, -88.0, 0.5, 0.5)),
                Gash("db_after_hold_aft", Hit(-1, -109.0, -103.0, 9.0, 0.5)),
                Gash("after_hold_aft", Hit(1, -109.0, -103.0, 6.0, 0.5)),
                Gash("after_hold_aft_orlop", Hit(-1, -109.0, -103.0, 2.5, 0.5)),
                Gash("after_hold_aft_tween", Hit(1, -109.0, -103.0, 0.5, 0.5)),
                Gash("after_peak_tween", Hit(1, -120.0, -119.2, 0.5, 0.5)),
                Gash("db_boiler_room_2", Hit(1, -14.0, -4.0, 9.0, 0.5)),
                Gash("db_boiler_room_3", Hit(-1, 4.0, 14.0, 9.0, 0.5)),
                Gash("db_boiler_room_4", Hit(1, 22.0, 32.0, 9.0, 0.5)),
                Gash("db_boiler_room_5", Hit(-1, 40.0, 50.0, 9.0, 0.5)),
            };
            AssertEachOpensAPlace(gashes);
        }

        [Test]
        public void TheSmallTitanicSPeaksAndBunkersArePlacesPeopleCanBe()
        {
            // The plates draw hers as tanks, stores and coal nobody enters: her estimated ones stay on
            // the Small Titanic, the reference's: the game's fleet no longer carries her.
            Fleet reference = TestData.FromReference(TestData.Fleet);
            _layout = reference.Layout("small_titanic")!;
            _sinking = reference.Scenario("small_titanic")!;
            KeyValuePair<string, IcebergHit>[] gashes =
            {
                Gash("forepeak_tank", Hit(1, 116.0, 119.0, 7.0, 0.5)),
                Gash("forepeak", Hit(-1, 116.0, 120.0, 2.0, 0.5)),
                Gash("after_peak_tank", Hit(-1, -120.0, -119.2, 5.0, 0.5)),
                Gash("bunker_6", Hit(-1, 68.2, 70.4, 6.0, 0.5)),
                Gash("bunker_1", Hit(1, -20.0, -17.0, 6.0, 0.5)),
                Gash("bunker_2", Hit(-1, -2.0, 1.0, 6.0, 0.5)),
                Gash("bunker_3", Hit(1, 16.5, 18.5, 6.0, 0.5)),
                Gash("bunker_4", Hit(-1, 33.8, 36.0, 6.0, 0.5)),
                Gash("bunker_5", Hit(1, 51.7, 53.6, 6.0, 0.5)),
            };
            try
            {
                AssertEachOpensAPlace(gashes);
            }
            finally
            {
                _layout = _fleet.Layout("titanic")!;
                _sinking = _fleet.Scenario("titanic")!;
            }
        }

        [Test]
        public void ADeepGashUnderNo1HoldSNarrowingFloorOpensItsDoubleBottom()
        {
            // Forward of its manholes, as far as bulkhead A.
            ShipOpening? into = Into(Mapped(Hit(1, 111.0, 115.5, 9.0, 0.5)), "db_hold_1");
            Assert.That(into, Is.Not.Null, "the gash opens No. 1 hold's double bottom");
            if (into != null)
            {
                Assert.That(_layout.OpensPlace(into), Is.True, "where a body crawls");
            }
        }

        [Test]
        public void ABiteAtTheFiremenSPassageSForwardEndHolesIt()
        {
            // Where the passage is widest and her bilge closes on it: a bite the night's depth. No
            // body's place: the straight flights the game lays for the spirals fill the passage aft
            // of it, so no body walks there (tanktop.py, #531).
            HitDamage deep = Mapped(Hit(1, 100.5, 101.5, 7.0, 1.5));
            ShipOpening? passage = Into(deep, "firemens_passage_fwd");
            Assert.That(passage, Is.Not.Null, "a bite past the hold's forward part holes the passage");
            if (passage != null)
            {
                Assert.That(_layout.OpensPlace(passage), Is.False, "where no body walks");
            }
        }

        [Test]
        public void No2HoldSStarboardPartIsAPlace()
        {
            // Beside the passage on the plate: 1.74 m across its forward piece, over a body's width.
            HitDamage shallow = Mapped(Hit(1, 92.0, 98.0, 7.0, 0.5));
            ShipOpening? part = Into(shallow, "hold_2_starboard");
            Assert.That(part, Is.Not.Null, "it opens the hold's starboard part");
            if (part != null)
            {
                Assert.That(_layout.OpensPlace(part), Is.True, "wide enough for a body: someone's");
            }
        }

        [Test]
        public void NoWallFromUnderARoomSFloorStandsUpThroughIt()
        {
            // The working passage over the turbine room runs aft past D deck's end: its walls rise
            // to C deck there only, never up through the second-class dining saloon's floor.
            List<string> through = new List<string>();
            foreach (ShipRoom room in _layout.Rooms)
            {
                Rect2 inside = room.Area.Grow(-0.3);
                foreach (ShipBlocker blocker in _layout.Blockers)
                {
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box
                        && blocker.Bottom < room.FloorHeight - 0.05
                        && blocker.Top > room.FloorHeight + 0.5
                        && blocker.Area.Intersects(inside))
                    {
                        through.Add(TestData.Text(blocker.Area) + " through the " + room.Name);
                    }
                }
            }

            Assert.That(through, Is.Empty);
        }
    }
}

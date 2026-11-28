using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_trawler_spaces.gd, test for test. The
    /// trawler's old voids made places (#148): a gash along each of her cells that was
    /// nobody's — her fish hold's wings, her bilges, her fore stores and the engine room's
    /// cell abaft its room — opens a room in it, over its floor, for someone there to see
    /// the sea come in. Her engine room's wings stay voids: at the heights gashes run her
    /// shell leaves no body room beside the engine room's lining.
    /// </summary>
    public class TrawlerSpacesTests
    {
        private ShipLayout _layout = null!;
        private SinkScenario _sinking = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            Fleet fleet = TestData.Fleet();
            _layout = fleet.Layout("trawler")!;
            _sinking = fleet.Scenario("trawler")!;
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

        [Test]
        public void AGashAlongEachOldVoidOpensAPlacePeopleCanBe()
        {
            List<KeyValuePair<string, IcebergHit>> gashes = new List<KeyValuePair<string, IcebergHit>>
            {
                new KeyValuePair<string, IcebergHit>("hold_wing_p", Hit(-1, 0.0, 4.0, 0.4, 0.3)),
                new KeyValuePair<string, IcebergHit>("hold_wing_s", Hit(1, 0.0, 4.0, 0.4, 0.3)),
                new KeyValuePair<string, IcebergHit>("hold_bilge", Hit(1, 0.0, 4.0, 1.3, 1.5)),
                new KeyValuePair<string, IcebergHit>("engine_bilge", Hit(-1, -9.0, -5.0, 1.3, 1.5)),
                new KeyValuePair<string, IcebergHit>("fore_stores", Hit(1, 8.0, 10.0, 0.5, 0.5)),

                // Abaft the engine room's after wall, into her steering gear.
                new KeyValuePair<string, IcebergHit>("engine_room", Hit(1, -13.5, -11.5, 0.5, 1.0)),
            };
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
        public void AShallowBiteIntoAnEngineRoomWingOpensNoPlace()
        {
            HitDamage shallow = Mapped(Hit(1, -8.0, -5.0, 0.6, 0.3));
            ShipOpening? wing = Into(shallow, "engine_wing_s");
            Assert.That(wing, Is.Not.Null, "it opens the wing");
            Assert.That(shallow.Openings.Count, Is.EqualTo(1), "and only the wing");
            Assert.That(_layout.OpensPlace(wing!), Is.False, "too narrow for a body: nobody's");
            HitDamage deep = Mapped(Hit(1, -8.0, -5.0, 0.6, 1.5));
            ShipOpening? room = Into(deep, "engine_room");
            Assert.That(room, Is.Not.Null, "a deeper bite holes the engine room behind it");
            if (room != null)
            {
                Assert.That(_layout.OpensPlace(room), Is.True, "where people can be");
            }
        }
    }
}

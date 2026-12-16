using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bonus_spots.gd: every test of it. Bonus
    /// spots (#307): where a bonus can come aboard — a point on a floor in a room below her
    /// main deck, naming its room, put there by her layout; the bonus plan brings bonuses to
    /// them (test_bonus_plan.gd).
    /// </summary>
    public class BonusSpotsTests
    {
        [Test]
        public void ALayoutWithNoBonusSpotsLoadsAsBefore()
        {
            ShipLayout deck = TestData.Layout("flat_deck");
            Assert.That(deck.BonusSpots.Count, Is.EqualTo(0), "the flat deck's file names none");
            Assert.That(deck.Problems(1), Is.Empty);
        }

        /// <summary>
        /// Every ship of the fleet has her bonus spots, written by her generator (#312): one in
        /// each room below her main deck, as the layout lint holds, so many of them ship by
        /// ship — so a bonus comes aboard whichever ship is picked. The freighter's middle hold
        /// is a room of hers with its own spot (the Rust game's ADR 0117).
        /// </summary>
        [Test]
        public void EveryShipOfTheFleetHasHerBonusSpots()
        {
            string[] ships = { "barque", "ferry", "freighter", "steamer", "titanic", "trawler", "tug" };
            int[] spots = { 5, 2, 2, 25, 1603, 8, 2 };
            Fleet fleet = TestData.Fleet();
            for (int index = 0; index < ships.Length; index++)
            {
                Assert.That(fleet.Layout(ships[index])!.BonusSpots.Count, Is.EqualTo(spots[index]), ships[index]);
            }
        }

        /// <summary>
        /// A spot names its room by its index among hers, as a railing names its platform: one
        /// that is not hers, or none at all, is a problem, and so is a spot that is missing.
        /// </summary>
        [Test]
        public void ABonusSpotNamesOneOfHerRooms()
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipRoom hold = new ShipRoom();
            hold.Name = "hold";
            hold.Area = new Rect2(-4.0, -3.0, 8.0, 6.0);
            hold.FloorHeight = -2.0;
            layout.Rooms = new List<ShipRoom> { hold };
            List<ShipBonusSpot> spots = new List<ShipBonusSpot>();
            foreach (int room in new[] { 0, 1, -1 })
            {
                ShipBonusSpot spot = new ShipBonusSpot();
                spot.Point = new Vec3(0.0, -2.0, 0.0);
                spot.Room = room;
                spots.Add(spot);
            }

            spots.Add(null!);
            layout.BonusSpots = spots;
            Assert.That(
                layout.Problems(1),
                Is.EqualTo(
                    new List<string>
                    {
                        "ship: a bonus spot names room 1",
                        "ship: a bonus spot names room -1",
                        "ship: a bonus spot is missing",
                    }));
        }
    }
}

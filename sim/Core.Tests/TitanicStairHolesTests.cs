using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_stair_holes.gd, test for test. Every
    /// hole a flight of the Titanic's leaves in the deck over its foot has an opening under
    /// it (#483): wherever her deck is cut over a flight and her cells part at that deck, an
    /// opening joins the cell under the hole to the cell over it, there. A flight rising across
    /// her, one the open decks' skip list once caught by a name's start, and one whose foot
    /// stands over two cells each once left a hole no water, air or walk passed through.
    /// </summary>
    public class TitanicStairHolesTests
    {
        /// <summary>How finely a flight's footprint is sampled, in metres, and how far in from its edges.</summary>
        private const double Step = 0.25;
        private const double Inset = 0.05;

        /// <summary>How near a deck's height a platform stands to be that deck.</summary>
        private const double Deck = 0.01;

        /// <summary>The least a flight climbs, a deck: her forecastle's step up onto her head is no flight.</summary>
        private const double FlightRise = 1.5;

        /// <summary>
        /// Under her F deck her spaces' flights (#148): her hatchways and holds' open tops stand for
        /// their wells, the generator laying no opening of theirs.
        /// </summary>
        private const double UnderFDeck = -8.6;

        /// <summary>Her stokeholds' flights up to F deck, each boiler room's fiddley standing for its shafts.</summary>
        private const string Fiddley = "fiddley_";

        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Layout("titanic");
        }

        private static bool Overlaps(Rect2 area, double x0, double x1, double z0, double z1)
        {
            return x0 < area.End.X && x1 > area.Position.X && z0 < area.End.Y && z1 > area.Position.Y;
        }

        private static string CellAt(List<FloodCell> cells, Vec3 point)
        {
            foreach (FloodCell cell in cells)
            {
                bool inside = true;
                for (int axis = 0; axis < 3; axis++)
                {
                    inside = inside && cell.Low[axis] < point[axis] && point[axis] < cell.High[axis];
                }

                if (inside)
                {
                    return cell.Name;
                }
            }

            return "";
        }

        private static bool Covered(List<ShipOpening> openings, string below, string above, Vec2 at)
        {
            foreach (ShipOpening opening in openings)
            {
                if (!(opening.Joins.Contains(below) && opening.Joins.Contains(above)))
                {
                    continue;
                }

                if (opening.Name == Fiddley + below)
                {
                    return true;
                }

                Vec2 half = ((new Vec2(opening.Size.X, opening.Size.Z) * 0.5).Held()
                    + new Vec2(Deck, Deck).Held()).Held();
                Vec2 centre = new Vec2(opening.Centre.X, opening.Centre.Z);
                if (SimMath.Abs(at.X - centre.X) <= half.X && SimMath.Abs(at.Y - centre.Y) <= half.Y)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The (below, above) pairs over a ramp's footprint where her deck at its top is cut and
        /// no opening joins the two cells there.
        /// </summary>
        private List<string> Uncovered(ShipRamp ramp)
        {
            double top = SimMath.Max(ramp.StartHeight, ramp.EndHeight);
            List<string> missing = new List<string>();
            if (top - ramp.Base() < FlightRise || top < UnderFDeck)
            {
                return missing;
            }

            Rect2 area = ramp.Area;
            List<ShipPlatform> decks = new List<ShipPlatform>();
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (SimMath.Abs(platform.Height - top) < Deck && platform.Area.Intersects(area, true))
                {
                    decks.Add(platform);
                }
            }

            List<FloodCell> cells = new List<FloodCell>();
            foreach (FloodCell cell in _layout.Structure!.Cells)
            {
                if (cell.Low.Y < top + Deck && cell.High.Y > top - Deck)
                {
                    if (Overlaps(area, cell.Low.X, cell.High.X, cell.Low.Z, cell.High.Z))
                    {
                        cells.Add(cell);
                    }
                }
            }

            string sky = ShipOpening.Sky;
            double x = area.Position.X + Inset;
            while (x <= area.End.X - Inset)
            {
                double z = area.Position.Y + Inset;
                while (z <= area.End.Y - Inset)
                {
                    bool cut = true;
                    foreach (ShipPlatform deck in decks)
                    {
                        cut = cut && !deck.Contains(x, z);
                    }

                    string below = CellAt(cells, new Vec3(x, top - Deck, z).Held());
                    string above = CellAt(cells, new Vec3(x, top + Deck, z).Held());
                    above = above == "" ? sky : above;
                    if (cut && below != "" && below != above)
                    {
                        List<ShipOpening> openings = _layout.Structure.Openings;
                        string pair = below + " into " + above;
                        if (!Covered(openings, below, above, new Vec2(x, z).Held()) && !missing.Contains(pair))
                        {
                            missing.Add(pair);
                        }
                    }

                    z += Step;
                }

                x += Step;
            }

            return missing;
        }

        [Test]
        public void EveryFlightSHoleInADeckOpensBetweenTheCellsItParts()
        {
            int flights = 0;
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                List<string> missing = Uncovered(ramp);
                string where = string.Format(
                    CultureInfo.InvariantCulture,
                    "the flight at x {0:F2}..{1:F2} z {2:F2}..{3:F2} up to {4:F3}",
                    ramp.Area.Position.X,
                    ramp.Area.End.X,
                    ramp.Area.Position.Y,
                    ramp.Area.End.Y,
                    SimMath.Max(ramp.StartHeight, ramp.EndHeight));
                Assert.That(missing, Is.Empty, where + ": its hole opens no way");
                flights += 1;
            }

            Assert.That(flights, Is.GreaterThan(0), "her flights sampled");
        }

        [Test]
        public void TheOpenDecksSkipListCatchesOnlyTheFlightsItNames()
        {
            // Her after grand staircase's flights up to A and B decks, their names starting as the
            // open decks' flights' once did.
            foreach (string openingName in new[] { "stair_a_after_grand_staircase_3", "stair_b_after_grand_staircase_5" })
            {
                bool found = false;
                foreach (ShipOpening opening in _layout.Structure!.Openings)
                {
                    found = found || opening.Name == openingName;
                }

                Assert.That(found, Is.True, openingName + " laid");
            }
        }
    }
}

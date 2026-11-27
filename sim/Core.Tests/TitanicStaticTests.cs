using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_static.gd, test for test. The
    /// Titanic's flooding, standing still (SH34): her compartments opened to the sea,
    /// each flooded cell's water up to the sea's plane at whatever attitude she settles
    /// at, and she floated on them until her lift and her weight agree. The assertions are
    /// the 1912 inquiry's evidence and the research's numbers (§SH34), each at the draught
    /// its source took — the night's, as her data floats her, or the design's load
    /// waterline Wilding's flooding plans were drawn at ("The intended load waterline of the
    /// ship"); her watertight compartment is every cell between two of her bulkheads under
    /// their tops, her double bottom left intact.
    /// Her sisters are read as their structures alone (TestData.FixtureStructure), and that
    /// the fleet never lists them is asked of the Data folder, as Fleet.names() would: Fleet
    /// is not ported.
    /// </summary>
    public class TitanicStaticTests
    {
        /// <summary>Her compartments from her bow, as her bulkheads A–P part her (BOT).</summary>
        private static readonly string[] Compartments =
        {
            "forepeak", "hold_1", "hold_2", "hold_3", "boiler_room_6", "boiler_room_5", "boiler_room_4", "boiler_room_3",
            "boiler_room_2", "boiler_room_1", "engine_room", "turbine_room", "electric_room", "after_hold_fwd",
            "after_hold_aft", "after_peak",
        };

        private const double LongTon = 1016.0469;

        /// <summary>Her displacement at her load waterline, 34 ft 7 in: the inquiry's 52 310 tons.</summary>
        private const double Load = 52310.0 * LongTon;

        /// <summary>How near two settlings must come for her to have come to rest, in metres and slopes.</summary>
        private const double Settled = 1e-4;
        private const int Steps = 80;

        /// <summary>
        /// The research's: two adjacent compartments leave half a metre to her bulkhead deck;
        /// 0.19° of trim for each 1 000 long tons she takes in forward, ± 30 %, about a point
        /// 176–180 m from her bow — read with the night's six damaged compartments open. Her lines
        /// were once tuned to that band; the owner moved it to 176–182 m on 2026-11-01 (#395), because
        /// her side now follows the plates and Fig. 22, which widen her waterplane aft.
        /// </summary>
        private const double Spare = 0.5;
        private const double TrimPerThousand = 0.19;
        private const double TrimShare = 0.3;
        private const double PivotLeast = 176.0;
        private const double PivotMost = 182.0;

        /// <summary>
        /// Her bow, where her stem meets her waterline: her forward perpendicular, read off The
        /// Shipbuilder's Plate III as her generator does (tools/gen_titanic.py, X_FP).
        /// </summary>
        private const double Bow = 129.5;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;

        /// <summary>Her bulkheads from her bow: x and top, each.</summary>
        private readonly List<ShipWall> _walls = new List<ShipWall>();

        /// <summary>The sea she displaces herself, in m³: the night's, or her load's.</summary>
        private double _own;

        /// <summary>How she floats with some compartments open to the sea.</summary>
        private sealed class Floated
        {
            public Hydrostatics.Sea? Sea;

            /// <summary>The sea she took in, in m³.</summary>
            public double Water;

            /// <summary>Whether she came to rest at all.</summary>
            public bool Rests;

            /// <summary>
            /// The least height of a bulkhead's top over the sea: every one of hers, and those
            /// at the ends of what is flooded.
            /// </summary>
            public double Spare = double.PositiveInfinity;
            public double SpareEnds = double.PositiveInfinity;
        }

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("titanic");
            _sea = TestData.Sea();
            foreach (ShipWall wall in _structure.Walls)
            {
                // She has fifteen bulkheads: a stepped one's stretch off its line (B's, M's, *_step)
                // is a second piece of it, no sixteenth.
                bool piece = wall.Name.EndsWith("_step", StringComparison.Ordinal)
                    || wall.Name.EndsWith("_face", StringComparison.Ordinal);
                if (wall.Axis == ShipWall.WallAxis.Across && !piece)
                {
                    _walls.Add(wall);
                }
            }

            // From her bow: no two of her bulkheads stand at one x, so the order is total.
            _walls.Sort((a, b) => b.At.CompareTo(a.At));
            Assert.That(_walls.Count, Is.EqualTo(Compartments.Length - 1), "fifteen bulkheads part her into sixteen");
        }

        [SetUp]
        public void BeforeEach()
        {
            _own = _structure.TotalMass() / _sea.SeaDensity;
        }

        [Test]
        public void AnyTwoAdjacentCompartmentsFloatWithHalfAMetreToSpare()
        {
            // BOT: "so placed that the ship would remain afloat in the event of any two adjoining
            // compartments being flooded"; Wilding, on his plan at her load waterline: "The
            // lowest case ... was 2 feet 7 inches".
            AtLoad();
            for (int first = 0; first < Compartments.Length - 1; first++)
            {
                int[] pair = { first, first + 1 };
                Floated made = Float(pair);
                TestContext.Out.WriteLine(
                    Named(pair) + ": spare " + made.Spare.ToString("F2", CultureInfo.InvariantCulture) + " m, trim "
                    + TrimDeg(made).ToString("F2", CultureInfo.InvariantCulture) + "°");
                Assert.That(made.Rests, Is.True, Named(pair) + ": she comes to rest");
                Assert.That(
                    made.Spare, Is.GreaterThanOrEqualTo(Spare), Named(pair) + ": half a metre to her bulkhead deck");
            }
        }

        [Test]
        public void TheFirstFourFloatAndTheFirstFiveFounder()
        {
            // BOT: "the ship, even with these four compartments flooded would have remained
            // afloat. But she could not remain afloat with the four forward compartments and the
            // forward boiler room (No. 6) also flooded."
            int[] four = { 0, 1, 2, 3 };
            int[] five = { 0, 1, 2, 3, 4 };
            Floated floated = Float(four);
            TestContext.Out.WriteLine(
                "the first four: spare at bulkhead D " + floated.SpareEnds.ToString("F2", CultureInfo.InvariantCulture)
                + " m, trim " + TrimDeg(floated).ToString("F2", CultureInfo.InvariantCulture) + "°");
            Assert.That(Floats(four), Is.True, "the first four float");
            Floated foundered = Float(five);
            TestContext.Out.WriteLine(
                "the first five: spare at bulkhead E " + foundered.SpareEnds.ToString("F2", CultureInfo.InvariantCulture)
                + " m");
            Assert.That(Floats(five), Is.False, "the first five founder");
        }

        [Test]
        public void AnyThreeOfTheFirstFourFloat()
        {
            // Wilding, 20364: "the ship would have floated at the time of the accident if any
            // three of these forward compartments had been flooded".
            for (int leftOut = 0; leftOut < 4; leftOut++)
            {
                List<int> three = new List<int>();
                for (int index = 0; index < 4; index++)
                {
                    if (index != leftOut)
                    {
                        three.Add(index);
                    }
                }

                Assert.That(Floats(three.ToArray()), Is.True, Named(three.ToArray()) + " float");
            }
        }

        [Test]
        public void TheThreeCompartmentExceptionsFounder()
        {
            // She was built for two (BOT); at her design's load waterline some three adjacent
            // compartments sink her. The inquiry names none but the forward four, which float
            // at the night's waterline (above); the exception asserted is the one its evidence
            // brackets — No. 3 hold with boiler rooms 6 and 5, the two whose flooding "sealed
            // the doom of the ship" (BOT) — and the rest are printed: the model's, not a source's.
            AtLoad();
            List<string> foundering = new List<string>();
            for (int first = 0; first < Compartments.Length - 2; first++)
            {
                int[] three = { first, first + 1, first + 2 };
                if (!Floats(three))
                {
                    foundering.Add(Named(three));
                }
            }

            TestContext.Out.WriteLine(
                "at load, three adjacent compartments that founder: " + string.Join(", ", foundering));
            Assert.That(
                foundering, Does.Contain("hold_3 + boiler_room_6 + boiler_room_5"), "No. 3 hold and boiler rooms 6 and 5");
        }

        [Test]
        public void TrimPerThousandTonsForwardAboutHerPivot()
        {
            // The research's: 0.19° a 1 000 long tons taken in forward, pivoting 176–180 m from
            // her bow — read with the six compartments the night opened flooded to the sea (BOT:
            // "the forepeak, No. 1 hold, No. 2 hold, No. 3 hold, No. 6 boiler room, No. 5 boiler
            // room"). Her lines were once tuned to that band; the owner moved it to 176–182 m on
            // 2026-11-01 (#395), because her side now follows the plates and Fig. 22, which widen
            // her waterplane aft.
            Floated intact = Float(new int[0]);
            Floated floated = Float(new[] { 0, 1, 2, 3, 4, 5 });
            double tons = floated.Water * _sea.SeaDensity / LongTon;
            double trim = TrimDeg(floated);
            double perThousand = trim / tons * 1000.0;

            // Where her draught is the same as intact: the two seas' depths meet.
            double keel = _structure.KeelY;
            double a = floated.Sea!.Depth(0.0, keel, 0.0) - intact.Sea!.Depth(0.0, keel, 0.0);
            double b = floated.Sea.Depth(1.0, keel, 0.0) - intact.Sea.Depth(1.0, keel, 0.0);
            double pivotX = -a / (b - a);
            TestContext.Out.WriteLine(
                "the night's six: " + tons.ToString("F0", CultureInfo.InvariantCulture) + " long tons in, trim "
                + trim.ToString("F2", CultureInfo.InvariantCulture) + "° — "
                + perThousand.ToString("F3", CultureInfo.InvariantCulture) + "° a 1 000 tons; pivot x "
                + pivotX.ToString("F1", CultureInfo.InvariantCulture) + " m, "
                + (Bow - pivotX).ToString("F1", CultureInfo.InvariantCulture) + " m from her bow");
            Assert.That(
                perThousand, Is.EqualTo(TrimPerThousand).Within(TrimPerThousand * TrimShare), "0.19° a 1 000 tons");
            Assert.That(Bow - pivotX, Is.InRange(PivotLeast, PivotMost), "pivoting 176–182 m from her bow");
        }

        [Test]
        public void TheNightsDamageIsTheInquirys()
        {
            // BOT: damage "at about 10 feet above the level of the keel", from the forepeak to
            // No. 5 boiler room "at 2 feet from the watertight bulkhead between Nos. 5 and 6";
            // Wilding, 20422: the holes' aggregate area "somewhere about 12 square feet". Its
            // total area — every hole the bake opens, the firemen's passage's with her shell's — is
            // the calibration value (R32): as a discharge area (× 0.6) in the research's 0.5–1.1
            // m², at its foot so that she lasts the night as long as her data lets her
            // (TitanicNightTests); about 9 square feet, the foot of the 9–15 that test holds
            // her to.
            IcebergHit hit = TestData.Hit("titanic_night");
            ShipWall bulkheadE = _walls[4];
            Assert.That(hit.Side, Is.EqualTo(1), "her starboard side");
            Assert.That(hit.StartX, Is.EqualTo(bulkheadE.At - (2.0 * 0.3048)).Within(0.01), "2 ft abaft bulkhead E");
            Assert.That(hit.EndX(), Is.GreaterThan(_walls[0].At), "into her forepeak");
            double overKeel = _structure.WaterlineY - hit.DepthStart - _structure.KeelY;
            Assert.That(overKeel, Is.EqualTo(10.0 * 0.3048).Within(0.1), "about 10 ft over her keel");
            SinkScenario scenario = TestData.Scenario("titanic_open_sea");
            double area = HitMapper.MapExplicit(hit, _structure, scenario.Hit!).Area();
            TestContext.Out.WriteLine(
                "the night's holes: " + area.ToString("F3", CultureInfo.InvariantCulture) + " m², "
                + (area / (0.3048 * 0.3048)).ToString("F1", CultureInfo.InvariantCulture) + " ft²");
            Assert.That(area, Is.EqualTo(9.0 * 0.3048 * 0.3048).Within(0.01), "about 9 square feet");
            Assert.That(area * _sea.Discharge, Is.InRange(0.5, 1.1), "a discharge area in the research's band");
        }

        [Test]
        public void TheInquirysCounterfactualBulkheadToCDeckFloatsHer()
        {
            // BOT, "Watertight subdivision": "with the bulkhead abaft No. 5 boiler room carried
            // to C deck the ship would have remained afloat if the compartments certainly known
            // to have been damaged had been flooded" (Scarrott, 518) — the night's six, at the
            // night's draught. Bulkhead F raised to C deck, the six are one space under it:
            // every cell between her bow and F under C deck, her double bottom kept. Without it
            // (above) the first five already founder.
            ShipWall bulkheadF = _walls[5];
            List<FloodCell> cells = new List<FloodCell>();
            foreach (FloodCell cell in _structure.Cells)
            {
                double middle = (cell.Low.X + cell.High.X) * 0.5;
                if (middle <= bulkheadF.At || cell.Low.Y >= 0.0)
                {
                    continue;
                }

                if (cell.Name.StartsWith("db_", StringComparison.Ordinal))
                {
                    continue;
                }

                cells.Add(cell);
            }

            Floated made = Float(new[] { 0, 1, 2, 3, 4, 5 }, cells);
            double spare = made.Sea != null ? -made.Sea.Depth(bulkheadF.At, 0.0, 0.0) : double.NegativeInfinity;
            TestContext.Out.WriteLine(
                "the night's six under C deck: C deck at F " + spare.ToString("F2", CultureInfo.InvariantCulture)
                + " m over the sea");
            Assert.That(made.Rests, Is.True, "she comes to rest");
            Assert.That(spare, Is.GreaterThan(0.0), "the sea stays under C deck at bulkhead F");
        }

        [Test]
        public void HerSistersCarryTheirBulkheads()
        {
            // The Shipbuilder, 1914: Britannic's "sixteen transverse bulkheads, five of which
            // extend to a height of over 40 feet above the deepest load-line", and "a complete
            // inner skin" along her boiler and engine rooms; the Olympic altered "by the
            // introduction of an inner skin". Test-only hulls, played by name as her variants,
            // never in the fleet.
            foreach (string sister in new[] { "titanic_olympic_1913", "titanic_britannic" })
            {
                ShipStructure structure = TestData.FixtureStructure(sister);
                Assert.That(structure.Problems(), Is.Empty, sister + "'s structure loads");
                int bulkheads = 0;
                int raised = 0;
                int skin = 0;
                foreach (ShipWall wall in structure.Walls)
                {
                    if (wall.Axis == ShipWall.WallAxis.Along)
                    {
                        skin += 1;
                        continue;
                    }

                    // (A stepped bulkhead's second piece, *_step, and a tunnel's after face, *_face, are no
                    // bulkheads of their own.)
                    if (wall.Name.EndsWith("_step", StringComparison.Ordinal)
                        || wall.Name.EndsWith("_face", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bulkheads += 1;
                    if (wall.Top > 0.0)
                    {
                        raised += 1;
                    }
                }

                Assert.That(bulkheads, Is.EqualTo(sister == "titanic_britannic" ? 16 : 15), sister + "'s bulkheads");
                Assert.That(raised, Is.EqualTo(5), sister + ": five carried over C deck");
                Assert.That(skin, Is.GreaterThan(0), sister + ": an inner skin");
                Assert.That(
                    File.Exists(Path.Combine(TestData.Root, "ships", sister + ".json")),
                    Is.False,
                    "the fleet never lists " + sister);
            }
        }

        /// <summary>
        /// Loads her to her load waterline: what she carries more than the night, over her
        /// centre of mass, so she stays level.
        /// </summary>
        private void AtLoad()
        {
            _own = Load / _sea.SeaDensity;
        }

        /// <summary>
        /// From her bow, a compartment runs from bulkhead index to bulkhead index -
        /// 1: its x from aft to fore.
        /// </summary>
        private double[] Span(int index)
        {
            double aft = index == _walls.Count ? double.NegativeInfinity : _walls[index].At;
            double fore = index == 0 ? double.PositiveInfinity : _walls[index - 1].At;
            return new[] { aft, fore };
        }

        /// <summary>
        /// The cells of some compartments, by index from her bow: every cell between
        /// its bulkheads under the lower of their tops, her double bottom kept.
        /// </summary>
        private List<FloodCell> CellsOf(int[] flooded)
        {
            List<FloodCell> found = new List<FloodCell>();
            foreach (int index in flooded)
            {
                double[] span = Span(index);
                double top = double.PositiveInfinity;
                foreach (int wall in new[] { index - 1, index })
                {
                    if (wall >= 0 && wall < _walls.Count)
                    {
                        top = Math.Min(top, _walls[wall].Top);
                    }
                }

                foreach (FloodCell cell in _structure.Cells)
                {
                    double middle = (cell.Low.X + cell.High.X) * 0.5;
                    if (middle <= span[0] || middle >= span[1] || cell.Low.Y >= top)
                    {
                        continue;
                    }

                    if (cell.Name.StartsWith("db_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    found.Add(cell);
                }
            }

            return found;
        }

        /// <summary>
        /// Her rest with some compartments open to the sea: their cells filled to its
        /// plane, her lift found again, until the two agree.
        /// </summary>
        private Floated Float(int[] flooded, List<FloodCell>? given = null)
        {
            Floated made = new Floated();
            List<FloodCell> cells = given != null && given.Count != 0 ? given : CellsOf(flooded);
            double own = _own;
            double[] centre = _structure.MassCentre();
            double whole = Hydrostatics.CutHull(_structure.Sections, Hydrostatics.Level(double.PositiveInfinity)).Volume;
            Hydrostatics.Sea sea = Hydrostatics.Rest(_structure.Sections, own, centre);
            for (int step = 0; step < Steps; step++)
            {
                double water = 0.0;
                double[] moment = { own * centre[0], own * centre[1], own * centre[2] };
                foreach (FloodCell cell in cells)
                {
                    Hydrostatics.Cut cut = Hydrostatics.CutBox(
                        cell.Low.X, cell.High.X, cell.Low.Y, cell.High.Y, cell.Low.Z, cell.High.Z, sea);
                    double held = cut.Volume * cell.Shape * cell.PermeabilityIn(_sea);
                    water += held;
                    moment[0] += held * cut.X;
                    moment[1] += held * cut.Y;
                    moment[2] += held * cut.Z;
                }

                double total = own + water;
                if (total >= whole)
                {
                    return made;
                }

                double[] weight = { moment[0] / total, moment[1] / total, moment[2] / total };
                Hydrostatics.Sea next = Hydrostatics.Rest(_structure.Sections, total, weight);
                bool settled = Math.Abs(next.Height - sea.Height) < Settled && Math.Abs(next.Trim() - sea.Trim()) < Settled;
                sea = next;
                made.Water = water;
                if (settled)
                {
                    made.Rests = true;
                    break;
                }
            }

            made.Sea = sea;
            for (int index = 0; index < _walls.Count; index++)
            {
                ShipWall wall = _walls[index];
                double over = -sea.Depth(wall.At, wall.Top, 0.0);
                made.Spare = Math.Min(made.Spare, over);
                bool aftFlooded = Array.IndexOf(flooded, index + 1) != -1;
                bool foreFlooded = Array.IndexOf(flooded, index) != -1;
                if (aftFlooded != foreFlooded)
                {
                    made.SpareEnds = Math.Min(made.SpareEnds, over);
                }
            }

            return made;
        }

        /// <summary>
        /// Whether she floats with some compartments open: at rest, and the sea under the top of
        /// every bulkhead closing what is flooded, so none spills into the next.
        /// </summary>
        private bool Floats(int[] flooded)
        {
            Floated made = Float(flooded);
            return made.Rests && made.SpareEnds > 0.0;
        }

        private static string Named(int[] flooded)
        {
            List<string> names = new List<string>();
            foreach (int index in flooded)
            {
                names.Add(Compartments[index]);
            }

            return string.Join(" + ", names);
        }

        private static double TrimDeg(Floated made)
        {
            return made.Sea != null ? Math.Atan(made.Sea.Trim()) * 180.0 / Math.PI : double.NaN;
        }
    }
}

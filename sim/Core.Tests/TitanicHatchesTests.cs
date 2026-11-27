using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_hatches.gd, test for test. The
    /// Titanic's forward cargo hatches shut where her plates draw them shut (#399): the covers on D
    /// deck of Nos. 1 and 2 and the bunker hatch (tools/titanic_plates/d.py), each a shut cover between
    /// the cells it parts, an air pipe through it: loose hatch boards (#503), which the water under them
    /// floats off at about their thickness (est. 3 in) toward the space over them, while pressed from
    /// above they weep at that head and hold to 1 m (est.); and No. 1's trunk enclosed through C deck
    /// under her forecastle (c.py), no way from D deck's space into it. No. 1 trunked from G deck up to
    /// its cover (g.py, f.py, e.py draw its sides on each deck): a cell of its own, open down into its
    /// hold through G deck (orlop.py: "open down to the holds under them"), shut off from the 'tween
    /// round it but for its casing's seams, which weep (#513). None of the open hatchways her generator
    /// laid there is left. And the 'tweens her trunks part keep their ports: the Britannic's open where
    /// the 'tween's are. The Britannic is read as her structure alone (TestData.FixtureStructure).
    /// </summary>
    public class TitanicHatchesTests
    {
        /// <summary>The most a casing's face weeps through its seams, in m² (tools/titanic_leakage.py).</summary>
        private const double Seams = 0.05;
        private const double GDeck = -11.0;

        /// <summary>A piece her trunks part a 'tween into, by the 'tween's name (gen_titanic.py's part_round).</summary>
        private const string Piece = "_(port|starboard|aft|fore)_tween$";

        /// <summary>Her hatch boards' thickness, in metres (3 in, est.): the head that lifts them off.</summary>
        private const double LiftHead = 0.0762;
        private const double CollapseHead = 1.0;
        private const double LeakArea = 0.05;

        /// <summary>
        /// The test tanks' floor, and the head across a cover in them: over its lift, under its
        /// collapse.
        /// </summary>
        private const double TankFloor = -20.0;
        private const double SmallHead = 0.5;
        private const double AirPipe = 0.008;

        private static readonly KeyValuePair<string, string[]>[] Covers =
        {
            new KeyValuePair<string, string[]>("cover_no_1_hatch_port", new[] { "no_1_hatch_trunk", "hold_1_d" }),
            new KeyValuePair<string, string[]>("cover_no_1_hatch_starboard", new[] { "no_1_hatch_trunk", "hold_1_d" }),
            new KeyValuePair<string, string[]>("cover_no_2_hatch", new[] { "hold_2_tween", "d_deck_forward" }),

            // (No. 3's 'tween runs aft under her flat D deck: the space under her stepped D deck over it.)
            new KeyValuePair<string, string[]>("cover_bunker_hatch", new[] { "hold_3_upper", "d_deck_forward" }),
        };

        /// <summary>Each trunk, the hold under it.</summary>
        private static readonly KeyValuePair<string, string>[] Trunks =
        {
            new KeyValuePair<string, string>("no_1_hatch_trunk", "hold_1"),
        };

        /// <summary>
        /// The open hatchways her generator once laid there (est.): 2 m square up through D deck, and
        /// No. 1's 4 m square up through G deck into its 'tween.
        /// </summary>
        private static readonly string[] Hatchways =
        {
            "stair_hold_1_tween", "stair_hold_2_tween", "stair_hold_1_d", "stair_hold_1",
        };

        private ShipStructure _structure = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("titanic");
        }

        [Test]
        public void EachForwardHatchIsAShutCoverOfLooseBoards()
        {
            foreach (KeyValuePair<string, string[]> named in Covers)
            {
                string coverName = named.Key;
                ShipOpening? cover = Flooding.Opening(_structure, coverName);
                Assert.That(cover, Is.Not.Null, coverName + " laid");
                if (cover == null)
                {
                    continue;
                }

                Assert.That(cover.Joins, Is.EqualTo(named.Value), coverName + "'s cells");
                Assert.That(cover.Kind, Is.EqualTo(ShipOpening.OpeningKind.Hatch), coverName + " a hatch");
                Assert.That(cover.Starts, Is.EqualTo(ShipOpening.OpeningStart.Shut), coverName + " shut");
                Assert.That(cover.LeakHead, Is.EqualTo(LiftHead).Within(1e-6), coverName + " lifts at 3 in");
                Assert.That(cover.OpensToward, Is.EqualTo(cover.Joins[1]), coverName + " floats off upward");
                int under = _structure.CellNamed(cover.Joins[0]);
                int over = _structure.CellNamed(cover.Joins[1]);
                if (under != -1 && over != -1)
                {
                    Assert.That(
                        _structure.Cells[over].Low.Y,
                        Is.EqualTo(_structure.Cells[under].High.Y).Within(0.01),
                        coverName + ": " + cover.Joins[1] + " the space over " + cover.Joins[0]);
                }

                Assert.That(cover.CollapseHead, Is.EqualTo(CollapseHead).Within(1e-6), coverName + " gives way at 1 m");
                Assert.That(cover.LeakArea, Is.EqualTo(LeakArea).Within(1e-6), coverName + " weeps 0.05 m²");
                ShipOpening? pipe = Flooding.Opening(_structure, "pipe_" + coverName);
                Assert.That(pipe, Is.Not.Null, coverName + "'s air pipe");
                if (pipe != null)
                {
                    Assert.That(pipe.Joins, Is.EqualTo(cover.Joins), coverName + "'s air pipe between its cells");
                    Assert.That(pipe.FlowArea(), Is.EqualTo(AirPipe).Within(1e-6), coverName + "'s 100 mm pipe");
                }
            }
        }

        [Test]
        public void NoOpenHatchwayStandsWhereHerPlatesDrawACover()
        {
            foreach (string hatchway in Hatchways)
            {
                Assert.That(
                    Flooding.Opening(_structure, hatchway), Is.Null, hatchway + ", open where her plates draw a cover");
            }

            foreach (ShipOpening opening in _structure.Openings)
            {
                bool intoTrunk = opening.Joins.Contains("hold_1_d") && opening.Joins.Contains("forecastle");
                Assert.That(intoTrunk, Is.False, opening.Name + ", a way into No. 1's enclosed trunk");
            }
        }

        [Test]
        public void EachForwardHatchIsTrunkedFromItsHoldUpToItsCover()
        {
            foreach (KeyValuePair<string, string> trunk in Trunks)
            {
                string trunkName = trunk.Key;
                int index = _structure.CellNamed(trunkName);
                Assert.That(index, Is.Not.EqualTo(-1), trunkName + " laid");
                if (index == -1)
                {
                    continue;
                }

                Assert.That(_structure.Cells[index].Low.Y, Is.EqualTo(GDeck).Within(1e-4), trunkName + " on G deck");
                string hold = trunk.Value;
                int hatchways = 0;
                List<string> covers = new List<string>();
                foreach (ShipOpening opening in _structure.Openings)
                {
                    if (!opening.Joins.Contains(trunkName))
                    {
                        continue;
                    }

                    string cover = opening.Name.StartsWith("pipe_", StringComparison.Ordinal)
                        ? opening.Name.Substring("pipe_".Length)
                        : opening.Name;
                    if (opening.Joins.Contains(hold))
                    {
                        hatchways += 1;
                        Assert.That(
                            opening.Starts, Is.EqualTo(ShipOpening.OpeningStart.Open), trunkName + " open to its hold");
                        Assert.That(opening.Centre.Y, Is.EqualTo(GDeck).Within(1e-4), trunkName + "'s foot in G deck");
                    }
                    else if (Array.Exists(Covers, named => named.Key == cover))
                    {
                        covers.Add(opening.Name);
                    }
                    else if (opening.Kind == ShipOpening.OpeningKind.Leak)
                    {
                        // Its casing's seams weep into the 'tween beside it (#513): a leak, never a way.
                        Assert.That(opening.FlowArea(), Is.LessThan(Seams), trunkName + ": " + opening.Name + " only weeps");
                    }
                    else
                    {
                        Assert.Fail(trunkName + ": " + opening.Name + ", a way out but to its hold or its cover");
                    }
                }

                Assert.That(hatchways, Is.EqualTo(1), trunkName + ": one hatchway down into its hold");
                foreach (KeyValuePair<string, string[]> named in Covers)
                {
                    if (named.Value[0] == trunkName)
                    {
                        Assert.That(covers, Does.Contain(named.Key), trunkName + " shut by " + named.Key);
                    }
                }
            }
        }

        [Test]
        public void ThePiecesOfATweenRoundATrunkOpenTheirPortsWithIt()
        {
            ShipStructure structure = TestData.FixtureStructure("titanic_britannic");
            IcebergHit hit = TestData.Hit("titanic_britannic_mine_ports");
            Dictionary<string, string> ports = new Dictionary<string, string>();
            List<string> portNames = new List<string>();
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Porthole)
                {
                    if (!ports.ContainsKey(opening.Name))
                    {
                        portNames.Add(opening.Name);
                    }

                    ports[opening.Name] = opening.Joins[0];
                }
            }

            Regex piece = new Regex(Piece, RegexOptions.CultureInvariant);
            HashSet<string> opened = new HashSet<string>();
            foreach (string port in hit.LeftOpen)
            {
                Assert.That(ports.ContainsKey(port), Is.True, port + ", one of the Britannic's ports");
                if (ports.ContainsKey(port))
                {
                    opened.Add(piece.Replace(ports[port], "_tween", 1));
                }
            }

            foreach (string port in portNames)
            {
                string tween = piece.Replace(ports[port], "_tween", 1);
                if (opened.Contains(tween))
                {
                    Assert.That(hit.LeftOpen, Does.Contain(port), port + ", open with " + tween + "'s other ports");
                }
            }
        }

        [Test]
        public void ACoverBelowDecksFloatsOffFromBelowAndHoldsFromAbove()
        {
            // Half a metre of head on each of her covers' heads, from each side: the water under
            // its boards floats them off; the same water over them only weeps through.
            ShipOpening? cover = Flooding.Opening(_structure, "cover_no_2_hatch");
            Assert.That(cover, Is.Not.Null, "No. 2's cover laid");
            if (cover == null)
            {
                return;
            }

            SinkBake below = new SinkBake(Stacked(cover, 2.0 + SmallHead, true), Flows(), 7200.0);
            below.Run(SinkBake.EveryStep);
            Assert.That(Event(below, SinkTimeline.EventKind.GaveWay), Is.GreaterThan(0.0), "from below, it floats off");
            SinkBake above = new SinkBake(Stacked(cover, 2.0 + SmallHead, false), Flows(), 7200.0);
            above.Run(SinkBake.EveryStep);
            Assert.That(Event(above, SinkTimeline.EventKind.Leaking), Is.GreaterThan(0.0), "from above, it weeps");
            Assert.That(Event(above, SinkTimeline.EventKind.GaveWay), Is.EqualTo(-1.0), "and holds");
        }

        /// <summary>
        /// Two tanks one over the other in a broad barge, the sea standing seaOverFloor over
        /// the lower's floor, a cover with a cover's heads between them: the lower holed to
        /// the sea at its floor when fromBelow, else the upper at its own; the cover
        /// swinging open into the upper where the given cover opens toward the space over it.
        /// </summary>
        private static SinkStepper Stacked(ShipOpening cover, double seaOverFloor, bool fromBelow)
        {
            BoxBarge barge = new BoxBarge(1000.0, 1000.0, 40.0, seaOverFloor, 10.0);
            barge.SectionLength = 250.0;
            barge.Cell("under", new Vec3(0.0, TankFloor, 0.0), new Vec3(10.0, TankFloor + 2.0, 10.0));
            barge.Cell("over", new Vec3(0.0, TankFloor + 2.0, 0.0), new Vec3(10.0, TankFloor + 4.0, 10.0));
            if (fromBelow)
            {
                barge.Hole("under", new Vec3(5.0, TankFloor, 5.0), 0.1, true);
            }
            else
            {
                barge.Hole("over", new Vec3(5.0, TankFloor + 2.0, 0.0), 0.1);
            }

            ShipOpening made = new ShipOpening();
            made.Name = "cover";
            made.Kind = ShipOpening.OpeningKind.Hatch;
            made.Joins = new List<string> { "under", "over" };
            made.Centre = new Vec3(5.0, TankFloor + 2.0, 5.0);
            made.Size = new Vec3(3.0, 0.0, 3.0);
            made.Starts = ShipOpening.OpeningStart.Shut;
            made.LeakHead = cover.LeakHead;
            made.CollapseHead = cover.CollapseHead;
            made.LeakArea = cover.LeakArea;
            made.OpensToward = cover.OpensToward == cover.Joins[1] ? "over" : "";
            barge.Openings.Add(made);
            ShipStructure structure = barge.Structure();
            foreach (HullSection section in structure.Sections)
            {
                Vec2[] outline = (Vec2[])section.Outline.Clone();
                for (int at = 0; at < outline.Length; at++)
                {
                    outline[at] = BoxBarge.Held(outline[at] + new Vec2(0.0, TankFloor - barge.Keel()));
                }

                section.Outline = outline;
            }

            structure.KeelY = TankFloor;
            structure.WaterlineY = TankFloor + seaOverFloor;
            Vec3 centre = structure.Mass[0].Centre;
            structure.Mass[0].Centre = new Vec3(centre.X, TankFloor + 5.0, centre.Z);
            return new SinkStepper(structure, new HitDamage(), Flows());
        }

        private static SeaPhysics Flows()
        {
            SeaPhysics flows = TestData.Sea();
            flows.Attitude = false;
            flows.Air = false;
            return flows;
        }

        private static double Event(SinkBake bake, SinkTimeline.EventKind kind)
        {
            foreach (SinkTimeline.Event happened in bake.Events())
            {
                if (happened.Kind == kind && happened.Name == "cover")
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }
    }
}

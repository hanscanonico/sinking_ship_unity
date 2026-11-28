using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ship_check.gd, test for test. `make
    /// ship-check`'s float check, on every ship under Data/ships/ with a structure: intact,
    /// she floats level at her stated waterline (§5b.2); and she founders on her sure hit
    /// within the bake's cap of every scenario of hers (§5b.1) — onto the bottom of a
    /// coast's (SH32). The tolerances are est.
    /// test_she_founders_on_her_sure_hit bakes the Titanic to her end and is in the Slow
    /// category.
    /// </summary>
    public class ShipCheckTests
    {
        /// <summary>Displacement against mass, as a share; draught in metres; trim and list in degrees.</summary>
        private const double Displacement = 0.01;
        private const double Draught = 0.02;
        private const double LevelDeg = 0.1;

        /// <summary>
        /// The Titanic on the night's condition (SH34, the research's): her displacement in kg,
        /// ± 2 %; her mean draught, ± 0.15 m; her trim, positive bow down, so 0.2° by the stern,
        /// ± 0.3°; her GM, ± 0.15 m.
        /// </summary>
        private const double NightDisplacement = 49075e3;
        private const double NightDraught = 9.83;
        private const double NightTrimDeg = -0.2;
        private const double NightGm = 0.80;

        [Test]
        public void IntactSteamerFloatsLevelAtHerWaterline()
        {
            SeaPhysics sea = TestData.Sea();
            Assert.That(sea.Problems(), Is.Empty, "the sea's constants load");
            int @checked = 0;
            foreach (string file in Files("ships"))
            {
                ShipLayout layout = TestData.Layout(Path.GetFileNameWithoutExtension(file));
                ShipStructure? structure = layout.Structure;
                if (structure == null)
                {
                    continue;
                }

                @checked += 1;
                Assert.That(structure.Problems(), Is.Empty, file + ": its structure loads");
                double mass = structure.TotalMass();
                double[] centre = structure.MassCentre();
                Hydrostatics.Sea stated = Hydrostatics.Level(structure.WaterlineY);
                double displaced = Hydrostatics.CutHull(structure.Sections, stated).Volume * sea.SeaDensity;
                double volume = mass / sea.SeaDensity;
                Hydrostatics.Sea rest = Hydrostatics.Rest(structure.Sections, volume, centre);

                // Her draught amidships, under her origin.
                double draught = (rest.Height / rest.UpY) - structure.KeelY;
                double trim = SimMath.RadToDeg(Math.Atan(rest.Trim()));
                double list = SimMath.RadToDeg(Math.Atan(rest.List()));
                double gm = Hydrostatics.MetacentricHeight(structure.Sections, volume, centre, rest);
                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1:F1} t displaced at her waterline for {2:F1} t ({3}%); at rest draught {4:F4} m"
                    + " (stated {5:F2}), trim {6}°, list {7}°, GM {8:F3} m",
                    file,
                    displaced / 1000.0,
                    mass / 1000.0,
                    Signed((displaced - mass) / mass * 100.0, 3),
                    draught,
                    structure.WaterlineY - structure.KeelY,
                    Signed(trim, 5),
                    Signed(list, 5),
                    gm));
                Assert.That(displaced / mass, Is.EqualTo(1.0).Within(Displacement), file + ": displaces her mass");
                Assert.That(
                    draught, Is.EqualTo(structure.WaterlineY - structure.KeelY).Within(Draught), file + ": at her draught");
                Assert.That(trim, Is.EqualTo(0.0).Within(LevelDeg), file + ": no trim");
                Assert.That(list, Is.EqualTo(0.0).Within(LevelDeg), file + ": no list");
                Assert.That(gm, Is.GreaterThan(0.0), file + ": a list rights itself");
            }

            Assert.That(@checked, Is.GreaterThan(0), "a ship to float");
        }

        [Test]
        public void TheTitanicFloatsOnTheNightsCondition()
        {
            SeaPhysics sea = TestData.Sea();
            ShipStructure structure = TestData.Layout("titanic").Structure!;
            double mass = structure.TotalMass();
            double[] centre = structure.MassCentre();
            double volume = mass / sea.SeaDensity;
            Hydrostatics.Sea rest = Hydrostatics.Rest(structure.Sections, volume, centre);
            double draught = (rest.Height / rest.UpY) - structure.KeelY;
            double trim = SimMath.RadToDeg(Math.Atan(rest.Trim()));
            double gm = Hydrostatics.MetacentricHeight(structure.Sections, volume, centre, rest);
            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "titanic: {0:F0} t, draught {1:F3} m, trim {2}°, GM {3:F3} m",
                mass / 1000.0,
                draught,
                Signed(trim, 3),
                gm));
            Assert.That(mass, Is.EqualTo(NightDisplacement).Within(NightDisplacement * 0.02), "49 075 t");
            Assert.That(draught, Is.EqualTo(NightDraught).Within(0.15), "9.83 m of draught");
            Assert.That(trim, Is.EqualTo(NightTrimDeg).Within(0.3), "0.2° by the stern");
            Assert.That(gm, Is.EqualTo(NightGm).Within(0.15), "a GM of 0.80 m");
        }

        [Test]
        [Category("Slow")]
        public void SheFoundersOnHerSureHit()
        {
            SeaPhysics sea = TestData.Sea();
            int @checked = 0;
            foreach (string file in Files("ships"))
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                ShipLayout layout = TestData.Layout(stem);
                ShipStructure? structure = layout.Structure;
                if (structure == null)
                {
                    continue;
                }

                foreach (string scenarioFile in Files("sinking"))
                {
                    if (!scenarioFile.StartsWith(stem + "_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    SinkScenario scenario = TestData.Scenario(Path.GetFileNameWithoutExtension(scenarioFile));
                    @checked += 1;
                    HitDamage damage = HitMapper.MapExplicit(structure.SureHit!, structure, scenario.Hit!);
                    damage.SeaDepth = scenario.SeaDepth;
                    SinkStepper stepper = new SinkStepper(structure, damage, sea);
                    SinkTimeline timeline = SinkTimeline.Bake(stepper, sea, scenario.BakeCap);
                    TestContext.Out.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} in {1}: her sure hit opens {2:F3} m², {3} at {4:F0} s of a {5:F0} s cap",
                        file,
                        scenarioFile,
                        damage.Area(),
                        timeline.End.ToString().ToUpperInvariant(),
                        timeline.Length(),
                        scenario.BakeCap));

                    // On a coast she founders onto the bottom: gone, or aground with part of her
                    // dry — what a match plays (MustSink.Played, Q21).
                    Assert.That(
                        MustSink.Played(timeline.End), Is.True, file + " founders on her sure hit in " + scenarioFile);
                }
            }

            Assert.That(@checked, Is.GreaterThan(0), "a ship and a scenario to sink her in");
        }

        /// <summary>A number to so many decimals, its sign always written: GDScript's %+.Nf.</summary>
        private static string Signed(double value, int decimals)
        {
            string text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);
            return text.StartsWith("-", StringComparison.Ordinal) ? text : "+" + text;
        }

        /// <summary>
        /// The data files of a folder under Data, by name, in the order of their names:
        /// DirAccess.get_files_at, which lists a folder's files so.
        /// </summary>
        private static List<string> Files(string folder)
        {
            List<string> found = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(TestData.Root, folder), "*.json"))
            {
                found.Add(Path.GetFileName(file));
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}

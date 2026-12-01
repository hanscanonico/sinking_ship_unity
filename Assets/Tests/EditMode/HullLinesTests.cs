using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Every ship drawn with a ship's lines: where her stern stands square, a counter rising
    /// out of the sea to a taffrail (HullShape.Counter); a ship under sail's stem sweeping
    /// forward up from her forefoot and her waist bulwarked too (HullShape.Sail); and all of
    /// it inside her data's shell but that bulwark, her decks and rails within it.
    /// </summary>
    public class HullLinesTests
    {
        /// <summary>
        /// How far a station put in between two of hers may stand past the breadth read off
        /// her two lines at its height: her loft between rings is drawn along their lengths,
        /// not height by height.
        /// </summary>
        private const double Loft = 0.15;

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        /// <summary>
        /// Her stations run aft to forward, each at or forward of the last, in every ship, drawn
        /// plain or with her lines: what lets her shell find the two about a point by halves.
        /// </summary>
        [TestCase("barque")]
        [TestCase("ferry")]
        [TestCase("freighter")]
        [TestCase("small_titanic")]
        [TestCase("steamer")]
        [TestCase("titanic")]
        [TestCase("trawler")]
        [TestCase("tug")]
        public void HerStationsRunAftToForward(string name)
        {
            ShipLayout layout = Ship(name);
            foreach (HullShape shell in new[] { HullShape.Of(layout), new HullShape(layout.Structure!, plain: true) })
            {
                Assert.That(shell.Stations.Count, Is.GreaterThan(1), name + " has stations");
                for (int index = 1; index < shell.Stations.Count; index++)
                {
                    Assert.That(shell.Stations[index], Is.GreaterThanOrEqualTo(shell.Stations[index - 1]), name + "'s station " + index);
                }
            }
        }

        [Test]
        public void TheBarqueHasACounterAClipperStemAndABulwarkedWaist()
        {
            ShipLayout layout = Ship("barque");
            ShipStructure structure = layout.Structure!;
            HullShape plain = new HullShape(structure, plain: true);
            HullShape lines = HullShape.Of(layout);
            double aft = lines.Stations[0];
            double fore = lines.Stations[lines.Stations.Count - 1];

            // Her counter: her drawn bottom at her taffrail stands over the sea, as her data's does not.
            Assert.That(plain.Keel(aft), Is.LessThan(structure.WaterlineY));
            Assert.That(lines.Keel(aft), Is.GreaterThan(structure.WaterlineY + 1.0), "a transom down into the sea");

            // Her stem: at her stemhead it stands, under it she is cut away aft, by more the lower.
            Assert.That(lines.Keel(fore), Is.GreaterThan(plain.Keel(fore) + 1.0), "a stem upright over the water");
            Assert.That(double.IsNaN(lines.Breadth(fore - 0.5, structure.WaterlineY, 1)), Is.True, "her stem not swept back at the waterline");

            // Her waist: a bulwark over her main deck, no higher than her poop.
            Assert.That(lines.Sheer(2.0), Is.EqualTo(plain.Sheer(2.0) + HullShape.SailBulwark).Within(1e-6));

            Inside(layout, plain, lines);
        }

        [TestCase("steamer")]
        [TestCase("freighter")]
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void HerSternStandsOverTheSeaInsideHerData(string name)
        {
            ShipLayout layout = Ship(name);
            ShipStructure structure = layout.Structure!;
            HullShape plain = new HullShape(structure, plain: true);
            HullShape lines = HullShape.Of(layout);
            double aft = lines.Stations[0];
            Assert.That(lines.Keel(aft), Is.GreaterThan(structure.WaterlineY), "a transom down into the sea");
            Inside(layout, plain, lines);
        }

        /// <summary>Nothing of her drawn shell stands outside her data's, under her data's sheer; her decks and rails stand within it.</summary>
        private static void Inside(ShipLayout layout, HullShape plain, HullShape lines)
        {
            ShipStructure structure = layout.Structure!;
            double aft = lines.Stations[0];
            double fore = lines.Stations[lines.Stations.Count - 1];
            for (double x = aft + 0.05; x < fore; x += 0.25)
            {
                // Under the lower of her data's two sheers about x: over it, at a step, her waist's bulwark stands.
                int next = plain.Stations.FindIndex(station => station >= x);
                double sheer = System.Math.Min(Top(plain, next - 1), Top(plain, next));
                for (double y = structure.KeelY; y < sheer - 0.05; y += 0.2)
                {
                    foreach (int way in new[] { -1, 1 })
                    {
                        double drawn = lines.Breadth(x, y, way);
                        double data = System.Math.Max(plain.Breadth(x, y, way), Envelope(plain, next, y, way));
                        // Where her data's side stops at a step in her sheer, the waist's bulwark stands over it.
                        // In a bay her stem closes, her drawn station fore of x cut away at y, the shell runs in onto the stem.
                        int drawnNext = lines.Stations.FindIndex(station => station >= x);
                        double closed = HullShape.At(lines.Lines[way > 0 ? 0 : 1][drawnNext], y, way);
                        if (!double.IsNaN(drawn) && !double.IsNaN(data) && !double.IsNaN(closed))
                        {
                            Assert.That(drawn, Is.LessThanOrEqualTo(data + Loft), "drawn outside her data at x " + x + ", y " + y);
                        }
                    }
                }
            }

            // Her decks and rails stand within it.
            foreach (ShipPlatform platform in layout.Platforms)
            {
                foreach (double x in new[] { platform.Area.Position.X + 0.01, platform.Area.End.X - 0.01 })
                {
                    foreach (double z in new[] { platform.Area.Position.Y, platform.Area.End.Y })
                    {
                        int way = z > 0.0 ? 1 : -1;
                        double reach = lines.Breadth(x, platform.Height - 0.05, way);
                        double data = plain.Breadth(x, platform.Height - 0.05, way);
                        if (!double.IsNaN(data))
                        {
                            // A deck her data stands past its own shell is brought in by the drawing, as it ever was.
                            Assert.That(reach, Is.GreaterThanOrEqualTo(System.Math.Min(System.Math.Abs(z), data) - 1e-6), platform.Name + " past her drawn shell at x " + x);
                        }
                    }
                }
            }
        }

        // The further out of her data's two sections about x at a height: her ends are faired between them, never past it (HullShape.Fair).
        private static double Envelope(HullShape shape, int next, double y, int way)
        {
            int side = way > 0 ? 0 : 1;
            double aft = HullShape.At(shape.Lines[side][next - 1], y, way);
            double fore = HullShape.At(shape.Lines[side][next], y, way);
            return System.Math.Max(double.IsNaN(aft) ? 0.0 : aft, double.IsNaN(fore) ? 0.0 : fore);
        }

        private static double Top(HullShape shape, int station)
        {
            Vec2[] line = shape.Lines[0][station];
            return line[line.Length - 1].Y;
        }
    }
}

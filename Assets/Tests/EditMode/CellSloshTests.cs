using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her cells' water sloshing as she turns (CellSlosh; the Godot game's test_cell_slosh): a
    /// sudden turn carries it with her and it swings back past level and settles at its own
    /// period; a slow one leaves it level; its sheet tilts about the water's middle, never
    /// further than Most at a box's end, never under a floor it stood over nor up to the
    /// ceiling; a jump in time restarts it from level; and drawn at no moment it is level.
    /// </summary>
    public class CellSloshTests
    {
        private const double Frame = 1.0 / 60.0;
        private const double Turn = 0.06;

        /// <summary>φ, the water's tilt from level, through so many seconds of her angle as time goes, sampled each Frame, from level at rest.</summary>
        private static List<double> Tilts(Func<double, double> angle, double seconds, double omega)
        {
            List<double> tilts = new List<double>();
            double against = -angle(0.0);
            double turning = 0.0;
            double was = angle(0.0);
            for (double time = Frame; time <= seconds; time += Frame)
            {
                double now = angle(time);
                (against, turning) = CellSlosh.Swung(against, turning, was, now, Frame, omega);
                was = now;
                tilts.Add(against + now);
            }

            return tilts;
        }

        [Test]
        public void ItsPeriodIsTheTanksFirstMode()
        {
            double length = 6.0;
            Assert.That(CellSlosh.OmegaOf(length, 100.0), Is.EqualTo(Math.Sqrt(Math.PI * CellSlosh.Gravity / length)).Within(1e-4), "deep: √(πg/L)");
            Assert.That(CellSlosh.OmegaOf(length, 0.2), Is.EqualTo(Math.PI / length * Math.Sqrt(CellSlosh.Gravity * 0.2)).Within(0.02), "shallow");
            Assert.That(CellSlosh.OmegaOf(0.0, 1.0), Is.EqualTo(0.0), "no box, no swing");
        }

        [Test]
        public void ASuddenTurnCarriesItThenItSwingsPastLevelAndSettles()
        {
            double omega = CellSlosh.OmegaOf(6.0, 1.0);
            (double carried, _) = CellSlosh.Swung(0.0, 0.0, 0.0, Turn, Frame, omega);
            Assert.That(carried + Turn, Is.EqualTo(Turn).Within(Turn * 0.05), "carried with her");
            List<double> tilts = Tilts(time => time > Frame ? Turn : 0.0, 30.0, omega);
            List<int> crossings = new List<int>();
            for (int at = 1; at < tilts.Count; at++)
            {
                if (Math.Sign(tilts[at]) != Math.Sign(tilts[at - 1]) && tilts[at - 1] != 0.0)
                {
                    crossings.Add(at);
                }
            }

            Assert.That(crossings.Count, Is.GreaterThan(4), "swings past level, again and again");
            double half = (crossings[3] - crossings[1]) * Frame / 2.0;
            double damped = omega * Math.Sqrt(1.0 - (CellSlosh.Damping * CellSlosh.Damping));
            Assert.That(half, Is.EqualTo(Math.PI / damped).Within(0.05), "half a swing at its own period");
            double first = 0.0;
            for (int at = 0; at < crossings[1]; at++)
            {
                first = Math.Max(first, Math.Abs(tilts[at]));
            }

            double last = 0.0;
            for (int at = tilts.Count - 60; at < tilts.Count; at++)
            {
                last = Math.Max(last, Math.Abs(tilts[at]));
            }

            Assert.That(first, Is.GreaterThan(Turn * 0.5), "a swing the size of her turn");
            Assert.That(last, Is.LessThan(first * 0.05), "settled in a few swings");
        }

        [Test]
        public void ASlowTurnLeavesItLevel()
        {
            double omega = CellSlosh.OmegaOf(6.0, 1.0);
            double most = 0.0;
            foreach (double tilt in Tilts(time => Turn * time / 60.0, 60.0, omega))
            {
                most = Math.Max(most, Math.Abs(tilt));
            }

            Assert.That(most, Is.LessThan(Turn * 0.02), "barely off level");
        }

        /// <summary>The world's up in her, trimmed so many radians bow up, and her bow's rise.</summary>
        private static Vec3 Up(double trim)
        {
            return new Vec3(Math.Sin(trim), Math.Cos(trim), 0.0);
        }

        [Test]
        public void HerSheetTiltsAndStaysInItsBox()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipStructure structure = MatchRules.Load(Path.Combine(root, "Data")).Ship!.Structure!;
            CellMap cells = new CellMap(structure);
            int cell = 0;
            for (int each = 1; each < cells.Count(); each++)
            {
                if (cells.BoxOf(each).Size.X > cells.BoxOf(cell).Size.X)
                {
                    cell = each;
                }
            }

            Aabb box = cells.BoxOf(cell);
            Vec3 floor = new Vec3(box.Position.X + (box.Size.X * 0.5), box.Position.Y, box.Position.Z + (box.Size.Z * 0.5));
            double depth = box.Size.Y * 0.4;
            CellSlosh slosh = new CellSlosh(cells);

            slosh.Begin(Up(0.0), 0.0, 0.0, 10.0);
            Assert.That(slosh.Slope(cell, Up(0.0).Dot(floor) + depth), Is.EqualTo(Vec3.Zero), "level at rest");

            // She trims Turn bow up in a frame: the water goes with her, sloping up toward her bow.
            Vec3 up = Up(Turn);
            double level = up.Dot(floor) + depth;
            slosh.Begin(up, Math.Sin(Turn), 0.0, 10.0 + Frame);
            Vec3 slope = slosh.Slope(cell, level);
            Assert.That(slope.X, Is.GreaterThan(0.0), "carried with her, higher toward her bow");
            Vec3 middle = new Vec3(floor.X, 0.0, floor.Z);
            for (int corner = 0; corner < 4; corner++)
            {
                double x = (corner & 1) == 0 ? box.Position.X : box.End.X;
                double z = (corner & 2) == 0 ? box.Position.Z : box.End.Z;
                double lift = slope.Dot(new Vec3(x - middle.X, 0.0, z - middle.Z));
                Assert.That(Math.Abs(lift), Is.LessThanOrEqualTo(CellSlosh.Most + 1e-9), "no more than Most at an end");
                Assert.That(level + lift, Is.LessThanOrEqualTo(up.Dot(new Vec3(x, box.End.Y, z)) - CellSlosh.Shows + 1e-9), "never up to the ceiling");
                Assert.That(level + lift, Is.GreaterThanOrEqualTo(up.Dot(new Vec3(x, box.Position.Y + CellMap.Dry, z)) + CellSlosh.ClearOfFloor - 1e-9), "never under the floor");
            }

            // A jump in time: level again as she stands.
            slosh.Begin(up, Math.Sin(Turn), 0.0, 20.0);
            Assert.That(slosh.Slope(cell, level), Is.EqualTo(Vec3.Zero), "a jump in time starts it level");

            // Drawn at no moment: level.
            slosh.Begin(Up(0.0), 0.0, 0.0, double.NaN);
            Assert.That(slosh.Slope(cell, Up(0.0).Dot(floor) + depth), Is.EqualTo(Vec3.Zero), "no moment, no slosh");
        }
    }
}

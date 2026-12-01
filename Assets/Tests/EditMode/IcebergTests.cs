using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The iceberg is presentation: IcebergPlanner stands it off her struck side ahead of her
    /// from the match's start, grinds its spur aft along the gash as HOLED strikes, and lets it
    /// fall astern and away, every pose a pure function of (hit, ship, seed, tick). Built from
    /// hand-made hits on the shipped ships, no bake; the bergs are the kit's
    /// (tools/models/icebergs.py). The Godot game's test_iceberg_planner.
    /// </summary>
    public class IcebergTests
    {
        private const int HitTick = 1100;
        private const long Seed = 1701;
        private const double CameraFar = 800.0;
        private static readonly string[] Ships = { "trawler", "steamer", "titanic" };

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            return kit!;
        }

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return new Fleet(Path.Combine(root, "Data")).Layout(name)!;
        }

        /// <summary>A hit on a side of her, over the middle third of her hit zone, 0.8 m under her waterline aft and deeper forward.</summary>
        private static IcebergHit Hit(ShipLayout layout, int side)
        {
            Vec2 zone = layout.Structure!.HitZoneX;
            return new IcebergHit
            {
                Moment = Ticks.ToSeconds(HitTick),
                Side = side,
                StartX = zone.X + ((zone.Y - zone.X) * 0.4),
                Length = (zone.Y - zone.X) * 0.3,
                DepthStart = 0.8,
                DepthEnd = 1.4,
                Width = 0.05,
                Bite = 0.5,
            };
        }

        private static IcebergPlanner Planner(ShipLayout layout, int side, long seed = Seed, double seaDepth = double.PositiveInfinity)
        {
            ModelKit kit = Kit();
            return new IcebergPlanner(Hit(layout, side), HitTick, layout, seed, name => Iceberg.ModelOf(kit, name), null, seaDepth);
        }

        [Test]
        public void EveryBergAndGrowlerIsInTheKit()
        {
            ModelKit kit = Kit();
            foreach (string name in IcebergPlanner.Bergs)
            {
                IcebergPlanner.Model model = Iceberg.ModelOf(kit, name);
                Assert.That(model.Corners.Length, Is.GreaterThan(300), name);
                Assert.That(model.Most.Y, Is.EqualTo(IcebergPlanner.BergHeight).Within(0.05), name + ": 10 m over the sea");
                Assert.That(model.Least.Y, Is.EqualTo(-21.0).Within(0.05), name + ": 21 m under it");
                Assert.That(model.Most.Z, Is.GreaterThan(-model.Least.Z), name + ": its spur along +z, toward her");
            }

            foreach (string name in IcebergPlanner.Growlers)
            {
                Assert.That(Iceberg.ModelOf(kit, name).Corners.Length, Is.GreaterThan(100), name);
            }
        }

        [Test]
        public void ItLoomsAheadOffTheStruckSideAndClosesIn()
        {
            ShipLayout layout = Ship("steamer");
            IcebergHit hit = Hit(layout, 1);
            foreach (int side in new[] { 1, -1 })
            {
                IcebergPlanner planner = Planner(layout, side);
                Vec3 fore = planner.SpurAt(HitTick);
                double last = double.PositiveInfinity;
                for (int tick = 0; tick < HitTick; tick += 50)
                {
                    Vec3 spur = planner.SpurAt(tick);
                    Assert.That(spur.X, Is.GreaterThan(hit.EndX()), "ahead of the gash's fore end");
                    Assert.That(spur.Z * side, Is.GreaterThan(fore.Z * side), "off her struck side");
                    Assert.That(planner.PoseAt(tick).Origin.Z * side, Is.GreaterThan(0.0), "the berg itself on that side");
                    double off = spur.DistanceTo(fore);
                    Assert.That(off, Is.LessThan(last), "closing in");
                    last = off;
                }

                Assert.That(planner.SpurAt(0).DistanceTo(fore), Is.EqualTo(IcebergPlanner.LoomLeast).Within(0.01), "in sight at the start");
                Assert.That(planner.PoseAt(0).Origin.Length(), Is.LessThan(CameraFar), "short of the far plane");
            }
        }

        [Test]
        public void ItsSpurScrapesTheGashForeToAftThroughTheStrike()
        {
            ShipLayout layout = Ship("steamer");
            foreach (int side in new[] { 1, -1 })
            {
                IcebergHit hit = Hit(layout, side);
                IcebergPlanner planner = Planner(layout, side);
                Assert.That(planner.ScrapeEnd - planner.HitTick, Is.EqualTo(Ticks.FromSeconds(IcebergPlanner.GashSeconds)));
                Assert.That(planner.SpurAt(HitTick).X, Is.EqualTo(hit.EndX()).Within(0.01), "from its fore end");
                Assert.That(planner.SpurAt(planner.ScrapeEnd).X, Is.EqualTo(hit.StartX).Within(0.01), "to its aft");
                double last = double.PositiveInfinity;
                for (int tick = HitTick; tick <= planner.ScrapeEnd; tick += 15)
                {
                    Vec3 spur = planner.SpurAt(tick);
                    Assert.That(spur.X, Is.LessThanOrEqualTo(last), "running aft");
                    last = spur.X;
                    Assert.That(spur.Y, Is.EqualTo(-hit.DepthAt(spur.X)).Within(0.01), "at the gash's depth");
                    double shell = layout.Structure!.SectionAt(spur.X)!.ShellAt(spur.Y + layout.Structure.WaterlineY, side);
                    Assert.That(spur.Z, Is.EqualTo(shell).Within(0.25), "on her shell, as sampled every 2 m");
                    Vec3 blade = planner.PoseAt(tick) * planner.Spur(spur.Y);
                    Assert.That(blade.DistanceTo(spur), Is.LessThan(0.01), "the berg's spur is there");
                }
            }
        }

        [Test]
        public void NothingOfItOverTheSeaCutsIntoHer()
        {
            foreach (string name in Ships)
            {
                ShipLayout layout = Ship(name);
                ShipStructure structure = layout.Structure!;
                double aft = double.PositiveInfinity;
                double fore = double.NegativeInfinity;
                foreach (HullSection section in structure.Sections)
                {
                    aft = Math.Min(aft, section.X - (section.Length * 0.5));
                    fore = Math.Max(fore, section.X + (section.Length * 0.5));
                }

                foreach (int side in new[] { 1, -1 })
                {
                    IcebergPlanner planner = Planner(layout, side);
                    for (int tick = 0; tick < planner.ScrapeEnd + 600; tick += 20)
                    {
                        Transform3D pose = planner.PoseAt(tick);
                        foreach (Vec3 corner in planner.Shape)
                        {
                            if (corner.Y < 0.0)
                            {
                                continue;
                            }

                            Vec3 at = pose * corner;
                            if (at.X < aft || at.X > fore)
                            {
                                continue;
                            }

                            Assert.That(at.Z * side, Is.GreaterThan(IcebergPlanner.BeamAt(structure, at.X)), name + ": clear of her side at tick " + tick);
                        }
                    }
                }
            }
        }

        [Test]
        public void ItDriftsAsternAndAwayAndStaysInSight()
        {
            ShipLayout layout = Ship("steamer");
            foreach (int side in new[] { 1, -1 })
            {
                IcebergHit hit = Hit(layout, side);
                IcebergPlanner planner = Planner(layout, side);
                Vec3 last = planner.SpurAt(planner.ScrapeEnd);
                foreach (double seconds in new[] { 1.0, 5.0, 20.0, 60.0, 300.0 })
                {
                    Vec3 spur = planner.SpurAt(planner.ScrapeEnd + Ticks.FromSeconds(seconds));
                    Assert.That(spur.X, Is.LessThan(last.X), "falling astern");
                    Assert.That(spur.X, Is.LessThan(hit.StartX), "astern of the gash");
                    Assert.That(spur.Z * side, Is.GreaterThan(last.Z * side), "and away from her");
                    last = spur;
                }

                Transform3D hours = planner.PoseAt(planner.ScrapeEnd + Ticks.FromSeconds(7200.0));
                Assert.That(hours.Origin.Length(), Is.LessThan(CameraFar * 0.75), "still in sight hours on");
                Assert.That(hours.Origin.Length(), Is.GreaterThan(IcebergPlanner.DriftLeast * 0.5), "well astern");
            }
        }

        [Test]
        public void ItGoesOffAtTheSpeedItScrapedAt()
        {
            foreach (string name in Ships)
            {
                IcebergPlanner planner = Planner(Ship(name), 1);
                int end = planner.ScrapeEnd;
                double scraping = planner.SpurAt(end - 1).DistanceTo(planner.SpurAt(end));
                double going = planner.SpurAt(end).DistanceTo(planner.SpurAt(end + 1));
                Assert.That(going, Is.EqualTo(scraping).Within(scraping * 0.05), name + ": no jolt");
            }
        }

        [Test]
        public void ItsPoseIsAPureFunctionOfTheTick()
        {
            ShipLayout layout = Ship("steamer");
            double[] ticks = { 0, 500, 1099.5, 1100, 1180.25, 1310, 5000, 90000 };
            IcebergPlanner forward = Planner(layout, 1);
            IcebergPlanner backward = Planner(layout, 1);
            List<Transform3D> seen = new List<Transform3D>();
            foreach (double tick in ticks)
            {
                seen.Add(forward.PoseAt(tick));
            }

            for (int index = ticks.Length - 1; index >= 0; index--)
            {
                Assert.That(backward.PoseAt(ticks[index]), Is.EqualTo(seen[index]), "the same whenever it is asked");
            }

            Assert.That(backward.Shape, Is.EqualTo(forward.Shape), "the same berg for the same seed");
            Vec3 between = forward.SpurAt(1180.5);
            Assert.That(between.X, Is.InRange(forward.SpurAt(1181).X, forward.SpurAt(1180).X), "drawn between");
        }

        [Test]
        public void ItTowersOverEachShipsDeckAndIsSizedToHer()
        {
            List<double> heights = new List<double>();
            foreach (string name in Ships)
            {
                ShipLayout layout = Ship(name);
                IcebergPlanner planner = Planner(layout, 1);
                double top = double.NegativeInfinity;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    top = Math.Max(top, platform.Height);
                }

                Assert.That(planner.Height, Is.GreaterThan((top - layout.Structure!.WaterlineY) * 1.3), name + ": towering over her decks");
                Assert.That(planner.Depth, Is.GreaterThan(planner.Height), "mostly under the sea");
                heights.Add(planner.Height);
                double lowest = double.PositiveInfinity;
                foreach (Vec3 corner in planner.Shape)
                {
                    lowest = Math.Min(lowest, corner.Y);
                }

                Assert.That(lowest, Is.EqualTo(-planner.Depth * IcebergPlanner.Foot).Within(0.01), "down to its foot");
            }

            Assert.That(heights[0], Is.LessThan(heights[1]), "a trawler's berg under a steamer's");
            Assert.That(heights[1], Is.LessThan(heights[2]), "a steamer's under the Titanic's");
        }

        [Test]
        public void ItStandsOnShallowGroundWithoutGoingThroughIt()
        {
            IcebergPlanner planner = Planner(Ship("steamer"), 1, Seed, 12.0);
            Assert.That(planner.Depth, Is.LessThanOrEqualTo(12.0 * IcebergPlanner.SeaShare + 1e-9));
        }

        [Test]
        public void AGrowlerFloatsAwashNotOnTopOfTheSea()
        {
            // Riding on the sea's face, a growler stood almost wholly out of it, a white ball (#232).
            ModelKit kit = Kit();
            IcebergPlanner planner = Planner(Ship("steamer"), 1);
            Assert.That(planner.Floating, Is.Not.Empty);
            foreach (IcebergPlanner.Growler growler in planner.Floating)
            {
                IcebergPlanner.Model model = Iceberg.ModelOf(kit, growler.Model);
                double top = growler.At.Y + (model.Most.Y * growler.Size);
                double foot = growler.At.Y + (model.Least.Y * growler.Size);
                Assert.That(top / (top - foot), Is.EqualTo(IcebergPlanner.GrowlerFreeboard).Within(1e-9), growler.Model + ": its share over the sea");
            }
        }

        [Test]
        public void ItsGrowlersFloatClearOfItOnItsSideAwayFromHer()
        {
            IcebergPlanner planner = Planner(Ship("steamer"), 1);
            IReadOnlyList<IcebergPlanner.Growler> growlers = planner.Floating;
            Assert.That(growlers.Count, Is.InRange(IcebergPlanner.GrowlerCountLeast, IcebergPlanner.GrowlerCountMost));
            foreach (IcebergPlanner.Growler growler in growlers)
            {
                Assert.That(growler.At.Z, Is.LessThan(0.0), "away from her, behind its spur");
                Assert.That(new Vec3(growler.At.X, 0.0, growler.At.Z).Length(), Is.GreaterThan(planner.Radius), "clear of its foot");
                planner.GrowlerAt(0, 123.0, out Vec3 at, out Basis turn);
                planner.GrowlerAt(0, 123.0, out Vec3 again, out Basis turnAgain);
                Assert.That(turnAgain, Is.EqualTo(turn), "rocking the same whenever asked");
            }
        }
    }
}

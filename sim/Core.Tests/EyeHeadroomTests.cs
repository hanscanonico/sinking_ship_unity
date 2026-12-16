using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Rust game's game/sim/tests/eye_headroom.rs (its ADR 0054 and 0079): the eye
    /// clear of her solids wherever a seat stands or crawls on every ship's stairs and decks,
    /// ducked as the game ducks it (EyeRoom.EyeHeightAt). A ratchet: Known lists the places of
    /// Data/ships where even the ducked eye is clipped, each with its least room, and may only
    /// shrink — the test fails on a place not listed, one worse than listed, and one listed that
    /// is clear now. A failure prints the list as it is found.
    /// </summary>
    [Category("Long")]
    public class EyeHeadroomTests
    {
        /// <summary>How far apart a stair is sampled along its run and across it, in metres.</summary>
        private const double Along = 0.05;
        private const double Across = 0.1;

        /// <summary>How far in from a stair's sides, and from a deck's overlap's edges, samples stand: a wall flush with the edge is beside the place, not over it.</summary>
        private const double Inset = 0.01;

        /// <summary>How far apart a deck is sampled under what is over it.</summary>
        private const double DeckStep = 0.1;

        /// <summary>How much worse than listed a place may be found: the list's rounding.</summary>
        private const double ListedTo = 0.0005;

        /// <summary>
        /// The places where the eye is in her solids even ducked: ship, place, the least room over
        /// the feet under what clips it, in metres. Only ever shrinks: fix the data or the view,
        /// then take the line out.
        /// </summary>
        private static readonly string[] Known =
        {
        };

        /// <summary>A place where the eye is in her solids even ducked: its worst point.</summary>
        private sealed class Offender
        {
            public double Headroom;
            public string Over = "";
            public string At = "";
        }

        private static string F(double value, int places) => value.ToString("F" + places, CultureInfo.InvariantCulture);

        private static void Note(SortedDictionary<string, Offender> found, string ship, string place, Offender offender)
        {
            string key = ship + " " + place;
            if (!found.TryGetValue(key, out Offender? was) || was.Headroom > offender.Headroom)
            {
                found[key] = offender;
            }
        }

        private static IEnumerable<string> Ships()
        {
            return Directory.GetFiles(Path.Combine(TestData.Root, "ships"), "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(name => name, StringComparer.Ordinal)!;
        }

        /// <summary>Samples from a low to a high, step apart at the most, ends included.</summary>
        private static List<double> Samples(double low, double high, double step)
        {
            if (high <= low)
            {
                return new List<double> { (low + high) * 0.5 };
            }

            int n = (int)SimMath.Max(Math.Ceiling((high - low) / step), 1.0);
            List<double> samples = new List<double>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                samples.Add(low + ((high - low) * i / n));
            }

            return samples;
        }

        /// <summary>
        /// The lowest a solid is drawn over a footprint, and where the sim has its underside (what
        /// holds a body back or over it): a deck at its height, a stair a wedge down to its base, a
        /// blocker its bottom; and its top.
        /// </summary>
        private static (double Drawn, double Sim, double Top) Reaches(ShipLayout layout, EyeClearance.Solid solid)
        {
            switch (solid.Kind)
            {
                case EyeClearance.SolidKind.Platform:
                    ShipPlatform deck = layout.Platforms[solid.Index];
                    return (deck.Height - layout.DeckThickness, deck.Height, deck.Height);
                case EyeClearance.SolidKind.Ramp:
                    ShipRamp ramp = layout.Ramps[solid.Index];
                    return (ramp.Base() - EyeClearance.StairDepth, ramp.Base(), SimMath.Max(ramp.StartHeight, ramp.EndHeight));
                default:
                    ShipBlocker blocker = layout.Blockers[solid.Index];
                    return (blocker.Bottom, blocker.Bottom, blocker.Top);
            }
        }

        private static double TopAt(ShipLayout layout, EyeClearance.Solid solid, double x, double z)
        {
            return solid.Kind == EyeClearance.SolidKind.Ramp ? layout.Ramps[solid.Index].HeightAt(x, z) : Reaches(layout, solid).Top;
        }

        /// <summary>How far a point in the ship's plane is from a solid's footprint (0 within it).</summary>
        private static double DistanceTo(ShipLayout layout, EyeClearance.Solid solid, double x, double z)
        {
            if (solid.Kind == EyeClearance.SolidKind.Blocker)
            {
                ShipBlocker blocker = layout.Blockers[solid.Index];
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    return SimMath.Max(new Vec2(x, z).DistanceTo(blocker.Centre) - blocker.Radius, 0.0);
                }
            }

            Rect2 area = EyeClearance.Footprint(layout, solid);
            Vec2 end = area.End;
            double dx = SimMath.Max(SimMath.Max(area.Position.X - x, x - end.X), 0.0);
            double dz = SimMath.Max(SimMath.Max(area.Position.Y - z, z - end.Y), 0.0);
            return Math.Sqrt((dx * dx) + (dz * dz));
        }

        /// <summary>
        /// Whether a body is on its feet at a point, upright or crawling: the sim leaves it room
        /// over them, and nothing that holds it back — a deck's edge, a stair or a blocker higher
        /// there than it steps onto and lower than its head — stands within its radius.
        /// </summary>
        private static bool ABodyIs(EyeRoom room, Surfaces surfaces, BrawlRules rules, Vec3 feet)
        {
            double headroom = rules.Headroom(surfaces, feet);
            if (headroom < rules.CrawlHeight)
            {
                return false;
            }

            double tall = headroom < rules.BodyHeight ? rules.CrawlHeight : rules.BodyHeight;
            ShipLayout layout = room.Layout;
            foreach (EyeClearance.Solid solid in room.Near(feet.X, feet.Z))
            {
                if (DistanceTo(layout, solid, feet.X, feet.Z) >= rules.BodyRadius)
                {
                    continue;
                }

                double simUnder = Reaches(layout, solid).Sim;
                double top = TopAt(layout, solid, feet.X, feet.Z);
                if (top > feet.Y + rules.StepHeight && simUnder < feet.Y + tall)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Where a body on its feet at a point has its eye in her solids, as high as the game may
        /// put it (EyeRoom.EyeHeightAt): the room under what clips it, and what that is. Null where
        /// the eye is clear or no body is.
        /// </summary>
        private static (double Headroom, string Over)? EyeShort(EyeRoom room, Surfaces surfaces, BrawlRules rules, Vec3 feet)
        {
            double height = room.EyeHeightAt(feet, rules.StepHeight);
            EyeRoom.Clip? clip = room.Clipped(new Vec3(feet.X, feet.Y + height, feet.Z));
            if (clip == null || !ABodyIs(room, surfaces, rules, feet))
            {
                return null;
            }

            string how = height < EyeClearance.EyeHeight ? "the eye ducked to " + F(height, 2) : "beside the eye";
            return (height - clip.Value.OverUnderside, clip.Value.Solid.Name(room.Layout) + " (" + how + ")");
        }

        private static void ScanRamps(string ship, EyeRoom room, BrawlRules rules, SortedDictionary<string, Offender> found)
        {
            ShipLayout layout = room.Layout;
            Surfaces surfaces = TestData.Surfaces(layout);
            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                ShipRamp ramp = layout.Ramps[index];
                Vec2 a = ramp.Area.Position;
                Vec2 b = ramp.Area.End;
                bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
                (double from, double to) run = alongX ? (a.X, b.X) : (a.Y, b.Y);
                (double from, double to) across = alongX ? (a.Y, b.Y) : (a.X, b.X);
                foreach (double along in Samples(run.from, run.to, Along))
                {
                    foreach (double side in Samples(across.from + Inset, across.to - Inset, Across))
                    {
                        double x = alongX ? along : side;
                        double z = alongX ? side : along;
                        Vec3 feet = new Vec3(x, ramp.HeightAt(x, z), z);
                        (double Headroom, string Over)? shortOf = EyeShort(room, surfaces, rules, feet);
                        if (shortOf != null)
                        {
                            Note(found, ship, "ramp " + index, new Offender
                            {
                                Headroom = shortOf.Value.Headroom,
                                Over = shortOf.Value.Over,
                                At = F(along - run.from, 2) + " m along its " + F(run.to - run.from, 2) + " m run (feet ("
                                    + F(x, 2) + ", " + F(feet.Y, 2) + ", " + F(z, 2) + "))",
                            });
                        }
                    }
                }
            }
        }

        private static void ScanDecks(string ship, EyeRoom room, BrawlRules rules, SortedDictionary<string, Offender> found)
        {
            ShipLayout layout = room.Layout;
            Surfaces surfaces = TestData.Surfaces(layout);
            List<EyeClearance.Solid> all = EyeClearance.Solids(layout).ToList();
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                ShipPlatform deck = layout.Platforms[index];
                foreach (EyeClearance.Solid solid in all)
                {
                    if (solid == new EyeClearance.Solid(EyeClearance.SolidKind.Platform, index))
                    {
                        continue;
                    }

                    (double drawnLow, double simUnder, double _) = Reaches(layout, solid);
                    double gap = drawnLow - deck.Height;

                    // Over it, nearer than the eye stands under, and with room for a body to stand
                    // or crawl by the sim's rules.
                    if (simUnder - deck.Height < rules.CrawlHeight
                        || gap >= EyeClearance.Needed + EyeClearance.DuckClear
                        || (gap <= rules.StepHeight && solid.Kind != EyeClearance.SolidKind.Ramp))
                    {
                        continue;
                    }

                    // As far round it as an eye ducks for it.
                    Rect2 footprint = EyeClearance.Footprint(layout, solid);
                    double loX = SimMath.Max(footprint.Position.X - EyeClearance.DuckReach, deck.Area.Position.X);
                    double loZ = SimMath.Max(footprint.Position.Y - EyeClearance.DuckReach, deck.Area.Position.Y);
                    double hiX = SimMath.Min(footprint.End.X + EyeClearance.DuckReach, deck.Area.End.X);
                    double hiZ = SimMath.Min(footprint.End.Y + EyeClearance.DuckReach, deck.Area.End.Y);
                    if (loX >= hiX || loZ >= hiZ)
                    {
                        continue;
                    }

                    foreach (double x in Samples(loX + Inset, hiX - Inset, DeckStep))
                    {
                        foreach (double z in Samples(loZ + Inset, hiZ - Inset, DeckStep))
                        {
                            Vec3 feet = new Vec3(x, deck.Height, z);
                            if (surfaces.Landing(feet, Surfaces.None) != index)
                            {
                                continue;
                            }

                            (double Headroom, string Over)? shortOf = EyeShort(room, surfaces, rules, feet);
                            if (shortOf != null)
                            {
                                Note(found, ship, "platform " + index, new Offender
                                {
                                    Headroom = shortOf.Value.Headroom,
                                    Over = shortOf.Value.Over,
                                    At = "feet (" + F(x, 2) + ", " + F(feet.Y, 2) + ", " + F(z, 2) + ")",
                                });
                            }
                        }
                    }
                }
            }
        }

        private static SortedDictionary<string, Offender> Scan()
        {
            BrawlRules rules = TestData.Rules();
            SortedDictionary<string, Offender> found = new SortedDictionary<string, Offender>(StringComparer.Ordinal);
            foreach (string ship in Ships())
            {
                EyeRoom room = new EyeRoom(TestData.Layout(ship));
                ScanRamps(ship, room, rules, found);
                ScanDecks(ship, room, rules, found);
            }

            return found;
        }

        [Test]
        public void TheEyeHasItsHeadroomEverywhereButWhereListed()
        {
            SortedDictionary<string, Offender> found = Scan();
            Dictionary<string, double> known = new Dictionary<string, double>();
            foreach (string line in Known)
            {
                string[] words = line.Split(' ');
                known[words[0] + " " + words[1] + " " + words[2]] = double.Parse(words[3], CultureInfo.InvariantCulture);
            }

            List<string> wrong = new List<string>();
            foreach (KeyValuePair<string, Offender> place in found)
            {
                Offender o = place.Value;
                string say = place.Key + ": the eye has " + F(o.Headroom, 3) + " m under " + o.Over + " at " + o.At;
                if (!known.TryGetValue(place.Key, out double listed))
                {
                    wrong.Add("new: " + say);
                }
                else if (o.Headroom < listed - ListedTo)
                {
                    wrong.Add("worse than the " + F(listed, 3) + " listed: " + say);
                }
            }

            foreach (KeyValuePair<string, double> place in known)
            {
                if (!found.ContainsKey(place.Key))
                {
                    wrong.Add(place.Key + " (listed at " + F(place.Value, 3) + ") has its headroom now: take it off the list");
                }
            }

            if (wrong.Count != 0)
            {
                StringBuilder list = new StringBuilder();
                foreach (KeyValuePair<string, Offender> place in found)
                {
                    list.Append("            \"").Append(place.Key).Append(' ').Append(F(place.Value.Headroom, 3))
                        .Append("\", // under ").Append(place.Value.Over).Append(", at ").Append(place.Value.At).Append('\n');
                }

                Assert.Fail(wrong.Count + " place(s) differ from Known (the list as found:\n" + list + "):\n" + string.Join("\n", wrong));
            }
        }

        /// <summary>
        /// On the steamer's stokehold floor beside her lower deck's edge the eye, standing, is in
        /// that deck's slab, drawn 1.6 m over the feet; ducked, it is under it.
        /// </summary>
        [Test]
        public void OnTheSteamerStokeholdTheEyeDucksUnderTheLowerDeck()
        {
            BrawlRules rules = TestData.Rules();
            EyeRoom room = new EyeRoom(TestData.Layout("steamer"));
            Vec3 feet = new Vec3(-2.40, -4.40, -2.19);
            EyeRoom.Clip? upright = room.Clipped(new Vec3(feet.X, feet.Y + EyeClearance.EyeHeight, feet.Z));
            Assert.That(upright, Is.Not.Null, "upright, in the lower deck");
            Assert.That(upright!.Value.Solid.Name(room.Layout), Does.StartWith("platform 15"));
            double height = room.EyeHeightAt(feet, rules.StepHeight);
            Assert.That(height, Is.LessThan(EyeClearance.EyeHeight).And.GreaterThan(EyeClearance.EyeHeight - 0.2));
            Assert.That(room.Clipped(new Vec3(feet.X, feet.Y + height, feet.Z)), Is.Null);
        }

        /// <summary>
        /// In the steamer's double bottom, where the sim makes a body crawl under the stokehold's
        /// floor, the eye follows it down: under the floor as it may stand, and a crawler's.
        /// </summary>
        [Test]
        public void InTheSteamerDoubleBottomTheEyeFollowsTheCrawlerDown()
        {
            BrawlRules rules = TestData.Rules();
            EyeRoom room = new EyeRoom(TestData.Layout("steamer"));
            Surfaces surfaces = TestData.Surfaces(room.Layout);
            Vec3 feet = new Vec3(1.37, -5.31, -2.63);
            Assert.That(rules.HeightAt(surfaces, feet), Is.EqualTo(rules.CrawlHeight), "a crawl space");
            Assert.That(ABodyIs(room, surfaces, rules, feet), Is.True);
            double may = room.EyeHeightAt(feet, rules.StepHeight);
            Assert.That(may, Is.InRange(EyeClearance.CrawlEye, 0.7));
            foreach (double height in new[] { may, EyeClearance.Settled(may, true) })
            {
                Assert.That(room.Clipped(new Vec3(feet.X, feet.Y + height, feet.Z)), Is.Null, height.ToString(CultureInfo.InvariantCulture));
            }

            Assert.That(EyeClearance.Settled(may, true), Is.EqualTo(EyeClearance.CrawlEye));
        }

        /// <summary>
        /// What the duck's distances take of her rules and her ships: a body a solid holds back
        /// stands farther from it than an eye ducks for it, a standing body's eye never ducks under
        /// Stoop, and the lowest space a body crawls into leaves a crawler's eye clear.
        /// </summary>
        [Test]
        public void TheDucksDistancesFitHerRules()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.BodyRadius, Is.GreaterThan(EyeClearance.DuckReach));
            double walk = rules.WalkSpeed * Ticks.SecondsPerTick;
            Assert.That(EyeClearance.Near + walk, Is.LessThanOrEqualTo(EyeClearance.DuckFull), "a tick's walk");
            foreach (string ship in Ships())
            {
                double thick = TestData.Layout(ship).DeckThickness;
                double under = SimMath.Max(thick, EyeClearance.StairDepth) + EyeClearance.Near + EyeClearance.DuckClear;
                Assert.That(rules.BodyHeight - under, Is.GreaterThanOrEqualTo(EyeClearance.Stoop), ship);
                Assert.That(rules.CrawlHeight - thick - EyeClearance.Near, Is.GreaterThanOrEqualTo(EyeClearance.CrawlEye), ship);
            }
        }
    }
}

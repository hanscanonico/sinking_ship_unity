using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// ShoveResolver held to what the Godot game's answers (ShoveResolverGoldens, printed by
    /// tools/godot_goldens/shove_resolver.gd, the game's extension off): seeded crowds of six
    /// on two ships, each body's shove bent as the sim bends it (Autoaim) and all six thrown
    /// at once (Resolve). Every body stands on the very 32-bit floats Godot's Vector3 held.
    /// Who is hit by whom is asserted the same, in the same order; the facing a shove took,
    /// which Godot works from 32-bit vectors where the sim keeps 64 bits, within Near.
    /// </summary>
    [Reference]
    public class ShoveResolverGoldenTests
    {
        /// <summary>How near Godot's the facing a shove took is held, in radians.</summary>
        private const double Near = 5e-7;

        private static IEnumerable<TestCaseData> Ships()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (string line in ShoveResolverGoldens.Lines)
            {
                string ship = GoldenText.Words(line)[1];
                if (seen.Add(ship))
                {
                    yield return new TestCaseData(ship).SetName("ShovesLandAsGodots(" + ship + ")");
                }
            }
        }

        private static int Int(string word) => int.Parse(word, CultureInfo.InvariantCulture);

        [TestCaseSource(nameof(Ships))]
        public void ShovesLandAsGodots(string ship)
        {
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(TestData.Layout(ship));
            List<ShoveResolver.Candidate> candidates = new List<ShoveResolver.Candidate>();
            List<int> yaws = new List<int>();
            List<double> bends = new List<double>();
            int crowds = 0;
            int hitCount = 0;
            double farthest = 0.0;
            foreach (string line in ShoveResolverGoldens.Lines)
            {
                string[] words = GoldenText.Words(line);
                if (words[1] != ship)
                {
                    continue;
                }

                if (words[0] == "body")
                {
                    double[] point = GoldenText.Numbers(words, 4, 3);
                    candidates.Add(
                        new ShoveResolver.Candidate(
                            Int(words[3]), new Vec3(point[0], point[1], point[2]), rules.BodyRadius, GoldenText.Number(words[7])));
                    yaws.Add(Int(words[8]));
                    bends.Add(GoldenText.Number(words[9]));
                    continue;
                }

                List<ShoveResolver.Attempt> attempts = new List<ShoveResolver.Attempt>();
                for (int seat = 0; seat < candidates.Count; seat++)
                {
                    ShoveResolver.Candidate shover = candidates[seat];
                    double facing = InputFrame.YawAngle(yaws[seat]);
                    double bent = ShoveResolver.Autoaim(
                        shover, facing, candidates, rules.ShoveReach, rules.AutoaimConeDeg, surfaces, rules.StepHeight);
                    string what = line + ": seat " + seat;
                    if (bends[seat] == facing)
                    {
                        Assert.That(bent, Is.EqualTo(facing), what + " keeps its facing");
                    }
                    else
                    {
                        Assert.That(bent, Is.Not.EqualTo(facing), what + " is bent");
                        double off = SimMath.Abs(bends[seat] - bent);
                        off = SimMath.Min(off, SimMath.Tau - off);
                        farthest = SimMath.Max(farthest, off);
                        Assert.That(off, Is.LessThanOrEqualTo(Near), what + " is bent as Godot's");
                    }

                    attempts.Add(new ShoveResolver.Attempt(seat, shover.Pos, shover.Radius, Vec2.FromAngle(bent)));
                }

                List<ShoveResolver.Hit> hits = ShoveResolver.Resolve(
                    attempts, candidates, rules.ShoveReach, rules.ShoveConeDeg, surfaces, rules.StepHeight);
                List<string> told = new List<string>();
                foreach (ShoveResolver.Hit hit in hits)
                {
                    told.Add(hit.Shover + ">" + hit.Target);
                }

                Assert.That(string.Join(",", told), Is.EqualTo(words.Length > 3 ? words[3] : string.Empty), line);
                hitCount += hits.Count;
                crowds++;
                candidates.Clear();
                yaws.Clear();
                bends.Clear();
            }

            TestContext.Out.WriteLine(
                ship + ": " + crowds + " crowds, " + hitCount + " hits, a bent facing at most "
                + farthest.ToString("G3", CultureInfo.InvariantCulture) + " rad off");
            Assert.That(crowds, Is.EqualTo(250), "every crowd Godot printed");
            Assert.That(hitCount, Is.GreaterThan(300), "the crowds are close enough to hit");
        }
    }
}

using System;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SinkingShip.Core.Sinking;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The sim's own, of no Godot test: the must-sink rule's bakes run side by side
    /// (SideBySideBakes) choose what they choose run one after another (MatchConfig.BakeSome),
    /// to the bit — the same hit, damage and counts, and every state its timeline keeps — at
    /// every width: over a Titanic whose rule bakes five hits (three drawn, a rung and the sure
    /// hit), a steamer whose quick check throws two out, and ships
    /// her first hit sinks. Stopped part way, the rule finishes one bake after another on the
    /// very same choice.
    /// </summary>
    [Category("Slow")]
    public class SideBySideBakesTests
    {
        private static MatchConfig Config(string ship, string seed)
        {
            MatchChoices chosen = new MatchChoices();
            chosen.Ship = ship;
            chosen.SeedText = seed;
            return chosen.Config(TestData.MatchRules())!;
        }

        private static void Bits(StringBuilder text, string name, double value)
        {
            text.Append(name).Append(' ').Append(BitConverter.DoubleToInt64Bits(value)).Append('\n');
        }

        /// <summary>Everything a choice holds, to the bit: its counts, its hit, its damage and its timeline's every byte.</summary>
        private static string Told(MustSink.Choice choice)
        {
            StringBuilder text = new StringBuilder();
            text.Append("draws ").Append(choice.Draws).Append(" thrown ").Append(choice.Thrown).Append(" bakes ")
                .Append(choice.Bakes).Append(" rung ").Append(choice.Rung).Append(" sure ").Append(choice.Sure)
                .Append(" received ").Append(choice.Received).Append('\n');
            IcebergHit hit = choice.Hit!;
            Bits(text, "start", hit.StartX);
            Bits(text, "length", hit.Length);
            Bits(text, "width", hit.Width);
            Bits(text, "depth start", hit.DepthStart);
            Bits(text, "depth end", hit.DepthEnd);
            Bits(text, "moment", hit.Moment);
            Bits(text, "bite", hit.Bite);
            text.Append("side ").Append(hit.Side).Append('\n');
            text.Append("hit jammed ").Append(string.Join(",", hit.Jammed)).Append('\n');
            text.Append("hit left open ").Append(string.Join(",", hit.LeftOpen)).Append('\n');
            foreach (IcebergHit wound in choice.Wounds)
            {
                text.Append("wound ").Append(wound.Cause).Append(' ').Append(wound.Side).Append('\n');
                Bits(text, "wound start", wound.StartX);
                Bits(text, "wound width", wound.Width);
            }

            HitDamage damage = choice.Damage!;
            Bits(text, "from", damage.FromX);
            Bits(text, "to", damage.ToX);
            Bits(text, "waves", damage.WaveHeight);
            Bits(text, "sea depth", damage.SeaDepth);
            foreach (ShipOpening opening in damage.Openings)
            {
                text.Append("opening ").Append(opening.Name).Append(' ').Append(BitConverter.DoubleToInt64Bits(opening.Area)).Append('\n');
            }

            text.Append("jammed ").Append(string.Join(",", damage.Jammed)).Append('\n');
            text.Append("left open ").Append(string.Join(",", damage.LeftOpen)).Append('\n');
            text.Append("weakened ").Append(string.Join(",", damage.Weakened)).Append('\n');
            text.Append("origin ").Append(string.Join(",", choice.Timeline!.Origin)).Append('\n');
            text.Append("timeline ").Append(choice.Timeline.Digest()).Append('\n');
            return text.ToString();
        }

        // Five of her wounds' draws baked before one sinks her (the Rust game's ADR 0146).
        [TestCase("titanic", "7", 5)]
        [TestCase("steamer", "1701", 1)]
        [TestCase("freighter", "7", 1)]
        [TestCase("titanic", "2", 1)]
        public void SideBySideChoosesWhatOneAfterAnotherDoes(string ship, string seed, int bakes)
        {
            MustSink.Choice alone = Config(ship, seed).Sinking()!;
            Assert.That(alone.Bakes, Is.EqualTo(bakes), "the rule bakes as many hits one after another");
            string told = Told(alone);
            byte[] bytes = alone.Timeline!.ToBytes();
            foreach (int width in new[] { 1, 2, SideBySideBakes.Width, 5 })
            {
                MatchConfig config = Config(ship, seed);
                Assert.That(SideBySideBakes.Bake(config, width), Is.True, "chosen, " + width + " at once");
                MustSink.Choice beside = config.Sinking()!;
                Assert.That(Told(beside), Is.EqualTo(told), "the same choice, " + width + " at once");
                Assert.That(beside.Timeline!.ToBytes(), Is.EqualTo(bytes), "every state kept, byte for byte, " + width + " at once");
            }
        }

        [Test]
        public void StoppedPartWayItFinishesOnTheSameChoice()
        {
            MustSink.Choice alone = Config("titanic", "1701").Sinking()!;
            MatchConfig config = Config("titanic", "1701");
            int steps = 0;
            bool made = SideBySideBakes.Bake(config, 3, () => Volatile.Read(ref steps) > 300, taken => Interlocked.Add(ref steps, taken));
            Assert.That(made, Is.False, "stopped before the rule has chosen");
            Assert.That(steps, Is.GreaterThan(300), "its bakes part way on");
            MustSink.Choice finished = config.Sinking()!;
            Assert.That(Told(finished), Is.EqualTo(Told(alone)), "its bakes run on one after another from where they stood");
            Assert.That(finished.Timeline!.ToBytes(), Is.EqualTo(alone.Timeline!.ToBytes()), "byte for byte");
        }

        [Test]
        public void AMatchWithNothingToBakeIsBakedAtOnce()
        {
            MatchConfig calm = TestData.Config(2);
            Assert.That(SideBySideBakes.Bake(calm), Is.True, "a calm sea");
            Assert.That(calm.Choosing(), Is.Null, "no rule to run");
        }
    }
}

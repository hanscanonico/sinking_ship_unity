using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Net;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_loopback.gd. The fake wire (SH11): a
    /// loopback that loses and delays packets as NetConditions say, from its own seeded
    /// stream, and the --net-sim flag that names them.
    /// </summary>
    public class LoopbackTests
    {
        private const string Lag = "latency:120,jitter:20,loss:5";

        /// <summary>How finely a run moves the clock, so an arrival time is measured to the millisecond.</summary>
        private const double ClockStep = 0.001;

        /// <summary>A packet every this many clock steps: one a tick.</summary>
        private const int SendEvery = 33;
        private const int Packets = 2000;

        /// <summary>
        /// Sends Packets packets one way across a pair seeded from a seed under conditions;
        /// returns, per packet by its number, how long it took, or -1 when it never came.
        /// </summary>
        private static double[] Run(long seedValue, NetConditions conditions)
        {
            NetClock clock = new NetClock();
            LoopbackTransport sender = new LoopbackTransport(0, clock, conditions, SeedStreams.Derive(seedValue, 0));
            LoopbackTransport receiver = new LoopbackTransport(1, clock, conditions, SeedStreams.Derive(seedValue, 1));
            LoopbackTransport.Link(sender, receiver);
            double[] took = new double[Packets];
            for (int index = 0; index < Packets; index++)
            {
                took[index] = -1.0;
            }

            List<double> sentAt = new List<double>();
            int step = 0;
            while (sentAt.Count < Packets || step < (Packets + 10) * SendEvery)
            {
                if (step % SendEvery == 0 && sentAt.Count < Packets)
                {
                    sender.Send(1, new[] { (byte)(sentAt.Count & 0xFF), (byte)(sentAt.Count >> 8) });
                    sentAt.Add(clock.Now);
                }

                clock.Advance(ClockStep);
                step += 1;
                foreach (Transport.Packet packet in receiver.Receive())
                {
                    Assert.That(packet.Peer, Is.EqualTo(0), "it says who sent it");
                    int number = packet.Bytes[0] | (packet.Bytes[1] << 8);
                    took[number] = clock.Now - sentAt[number];
                }
            }

            return took;
        }

        [Test]
        public void LatencyJitterAndLossAreSeeded()
        {
            NetConditions lag = NetConditions.Parse(Lag)!;
            double[] first = Run(7, lag);
            Assert.That(Run(7, lag), Is.EqualTo(first), "the same seed loses and delays the same packets");
            Assert.That(Run(8, lag), Is.Not.EqualTo(first), "another seed, others");
            int lost = 0;
            double earliest = double.PositiveInfinity;
            double latest = 0.0;
            foreach (double took in first)
            {
                if (took < 0.0)
                {
                    lost += 1;
                    continue;
                }

                earliest = Math.Min(earliest, took);
                latest = Math.Max(latest, took);
            }

            double rate = (double)lost / Packets;
            Assert.That(rate, Is.InRange(0.03, 0.07), "about 5% lost");
            Assert.That(earliest, Is.InRange(0.1, 0.11), "120 ms less 20 at the quickest");
            Assert.That(latest, Is.InRange(0.13, 0.141 + ClockStep), "120 ms and 20 at the slowest");
        }

        [Test]
        public void NoConditionsDeliverAtOnce()
        {
            foreach (double took in Run(7, new NetConditions()))
            {
                Assert.That(took, Is.EqualTo(ClockStep).Within(1e-9), "every packet, on the next look");
            }
        }

        [Test]
        public void NetSimFlagParses()
        {
            NetConditions lag = NetConditions.Parse(Lag)!;
            Assert.That(lag.Latency, Is.EqualTo(0.12).Within(1e-9));
            Assert.That(lag.Jitter, Is.EqualTo(0.02).Within(1e-9));
            Assert.That(lag.Loss, Is.EqualTo(0.05).Within(1e-9));
            NetConditions none = NetConditions.Parse("")!;
            Assert.That(new[] { none.Latency, none.Jitter, none.Loss }, Is.EqualTo(new[] { 0.0, 0.0, 0.0 }), "nothing lies");
            foreach (string bad in new[] { "latency", "latency:fast", "speed:3", "loss:120", "jitter:-5" })
            {
                Assert.That(NetConditions.Parse(bad), Is.Null, bad + " is refused");
            }
        }

        /// <summary>
        /// Every event the host raises reaches a watching client's view, in order, over the
        /// lying wire: each snapshot repeats the last few snapshots' events.
        /// </summary>
        [Test]
        [Category("Matches")]
        public void EveryEventCrossesALossyWire()
        {
            MatchConfig config = MatchConfig.FromRules(TestData.MatchRules(), 1701);
            List<InputSource?> bots = new List<InputSource?>(TestData.Bots(config));
            NetConditions lag = NetConditions.Parse(Lag)!;
            LoopbackMatch played = new LoopbackMatch(config, NetRules.LoadDefault(TestData.Root), lag, -1, null, bots);
            List<string> raised = new List<string>();
            List<string> reached = new List<string>();
            int until = 30 * Ticks.Rate;
            while (played.Host.Tick() < until + Ticks.Rate)
            {
                played.Clock.Advance(Ticks.SecondsPerTick);
                played.Client.Sample();
                foreach (SimEvent simEvent in played.Host.Step())
                {
                    if (simEvent.Tick < until)
                    {
                        raised.Add(Told(simEvent));
                    }
                }

                foreach (SimEvent simEvent in played.Client.Step())
                {
                    if (simEvent.Tick < until)
                    {
                        reached.Add(Told(simEvent));
                    }
                }
            }

            Assert.That(raised.Count, Is.GreaterThan(10), "the bots made things happen");
            Assert.That(reached, Is.EqualTo(raised));
        }

        private static string Told(SimEvent simEvent)
        {
            int[] told = { simEvent.Tick, (int)simEvent.Kind, simEvent.Seat, simEvent.Target, simEvent.Prop };
            return string.Join(" ", Array.ConvertAll(told, number => number.ToString(CultureInfo.InvariantCulture)));
        }
    }
}

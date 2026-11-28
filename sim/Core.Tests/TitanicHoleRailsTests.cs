using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_hole_rails.gd, test for test. The
    /// holes her flights leave in the Titanic's decks are railed round (#486, #489):
    /// wherever her deck stands along a flight's hole, either side of the flight or across its
    /// closed end, a railing runs along that edge or a wall lines it, so a body walks round
    /// the hole, not into it. Every flight, along her or across her, onto every deck she has,
    /// however many pieces of her deck hold the edge. Its high end, where the flight comes up,
    /// stays open, and so does an edge a flight up from that deck has its foot over. A flight
    /// that comes up past a deck's end, as her open decks' do (the generator's
    /// OPEN_DECK_FLIGHTS), leaves no hole in it: no piece of her deck stands along it.
    ///
    /// A hole's closed end is the flight's low end, or, where her deck stays whole over the
    /// flight's foot (a hole cut only over its head, up_to_f's), that deck's edge across it.
    ///
    /// The points tried along an edge are worked out as Godot's Vector2 works them out, in
    /// 32-bit floats (Lerp, Off).
    /// </summary>
    public class TitanicHoleRailsTests
    {
        /// <summary>The least a flight climbs to leave a hole a body falls into: what a body steps up.</summary>
        private const double FlightRise = 0.35;

        /// <summary>
        /// How far apart along an edge it is tried, how far in from the edge's corners, and how
        /// far either side of it.
        /// </summary>
        private const double Step = 0.25;
        private const double Inset = 0.1;
        private const double Off = 0.05;
        private const double Slack = 0.01;

        /// <summary>A wall at least this tall over a deck, standing within Lines of a hole's edge, lines it.</summary>
        private const double Wall = 1.0;
        private const double Lines = 0.1;

        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
        }

        /// <summary>The platforms of hers at a height.</summary>
        private List<ShipPlatform> Decks(double height)
        {
            List<ShipPlatform> found = new List<ShipPlatform>();
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (SimMath.Abs(platform.Height - height) < Slack)
                {
                    found.Add(platform);
                }
            }

            return found;
        }

        /// <summary>Whether one of some decks holds a ship-plane point.</summary>
        private static bool DeckAt(List<ShipPlatform> decks, Vec2 at)
        {
            foreach (ShipPlatform platform in decks)
            {
                if (platform.Area.HasPoint(at))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a railing on a deck at a height runs through a point, along x when alongX,
        /// else along z.
        /// </summary>
        private bool Railed(double height, Vec2 at, bool alongX)
        {
            foreach (ShipRailing railing in _layout.Railings)
            {
                if (SimMath.Abs(_layout.Platforms[railing.Platform].Height - height) >= Slack)
                {
                    continue;
                }

                Vec2 a = railing.From;
                Vec2 b = railing.To;
                if (alongX && SimMath.Abs(a.Y - at.Y) < Slack && SimMath.Abs(b.Y - at.Y) < Slack)
                {
                    if (SimMath.Min(a.X, b.X) - Slack <= at.X && at.X <= SimMath.Max(a.X, b.X) + Slack)
                    {
                        return true;
                    }
                }

                if (!alongX && SimMath.Abs(a.X - at.X) < Slack && SimMath.Abs(b.X - at.X) < Slack)
                {
                    if (SimMath.Min(a.Y, b.Y) - Slack <= at.Y && at.Y <= SimMath.Max(a.Y, b.Y) + Slack)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Whether a flight up from a deck at a height has its foot over a point.</summary>
        private bool FootOfAFlight(double height, Vec2 at)
        {
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (SimMath.Abs(ramp.Base() - height) < Slack && ramp.Area.Grow(Slack).HasPoint(at))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a wall standing on a deck at a height lines the edge at a point.</summary>
        private bool Walled(double height, Vec2 at)
        {
            foreach (ShipBlocker blocker in _layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box || blocker.Top < height + Wall)
                {
                    continue;
                }

                if (blocker.Bottom <= height + Slack && blocker.Area.Grow(Lines).HasPoint(at))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Where along a ramp (x for a flight along her, z across) its hole's closed end lies:
        /// the edge of the deck in some decks whole over its foot, if it has one, else its low
        /// end.
        /// </summary>
        private static double ClosedEnd(ShipRamp ramp, List<ShipPlatform> decks)
        {
            int along = ramp.Axis == ShipRamp.RampAxis.X ? 0 : 1;
            int across = 1 - along;
            bool rising = ramp.EndHeight > ramp.StartHeight;
            double sign = rising ? 1.0 : -1.0;
            double low = rising ? ramp.Area.Position[along] : ramp.Area.End[along];
            double high = rising ? ramp.Area.End[along] : ramp.Area.Position[along];
            double closed = low;
            foreach (ShipPlatform platform in decks)
            {
                Rect2 area = platform.Area;
                if (area.Position[across] >= ramp.Area.End[across] - Slack
                    || area.End[across] <= ramp.Area.Position[across] + Slack)
                {
                    continue;
                }

                double near = rising ? area.End[along] : area.Position[along];
                if (sign * (near - low) > Slack && sign * (high - near) > Slack)
                {
                    closed = sign * (near - closed) > 0.0 ? near : closed;
                }
            }

            return closed;
        }

        /// <summary>
        /// The first point of each edge of a ramp's hole where her deck stands outside it and
        /// not inside it, and no railing runs nor wall stands: "x, z at height" each.
        /// </summary>
        private List<string> Unrailed(ShipRamp ramp)
        {
            List<string> found = new List<string>();
            double top = SimMath.Max(ramp.StartHeight, ramp.EndHeight);
            if (top - ramp.Base() < FlightRise)
            {
                return found;
            }

            List<ShipPlatform> decks = Decks(top);
            Rect2 box = ramp.Area;
            double closed = ClosedEnd(ramp, decks);
            bool rising = ramp.EndHeight > ramp.StartHeight;
            Vec2[][] edges; // [from, to, outward]
            if (ramp.Axis == ShipRamp.RampAxis.X)
            {
                edges = new[]
                {
                    new[] { box.Position, new Vec2(box.End.X, box.Position.Y), Vec2.Up },
                    new[] { new Vec2(box.Position.X, box.End.Y), box.End, Vec2.Down },
                    new[]
                    {
                        new Vec2(closed, box.Position.Y),
                        new Vec2(closed, box.End.Y),
                        rising ? Vec2.Left : Vec2.Right,
                    },
                };
            }
            else
            {
                edges = new[]
                {
                    new[] { box.Position, new Vec2(box.Position.X, box.End.Y), Vec2.Left },
                    new[] { new Vec2(box.End.X, box.Position.Y), box.End, Vec2.Right },
                    new[]
                    {
                        new Vec2(box.Position.X, closed),
                        new Vec2(box.End.X, closed),
                        rising ? Vec2.Up : Vec2.Down,
                    },
                };
            }

            foreach (Vec2[] edge in edges)
            {
                Vec2 a = edge[0];
                Vec2 b = edge[1];
                Vec2 outward = edge[2];
                double length = SimMath.RoundToSingle(a.DistanceTo(b));
                bool alongX = SimMath.IsEqualApprox(a.Y, b.Y);
                int steps = System.Math.Max(1, SimMath.FloorToInt((length - (2.0 * Inset)) / Step));
                for (int step = 0; step < steps + 1; step++)
                {
                    Vec2 at = Lerp(a, b, (Inset + ((length - (2.0 * Inset)) * step / steps)) / length);
                    Vec2 aside = outward * SimMath.RoundToSingle(Off);
                    if (!DeckAt(decks, (at + aside).Held()) || DeckAt(decks, (at - aside).Held()))
                    {
                        continue;
                    }

                    if (FootOfAFlight(top, at) || Railed(top, at, alongX) || Walled(top, at))
                    {
                        continue;
                    }

                    found.Add(
                        TestData.Hundredths(at.X) + ", " + TestData.Hundredths(at.Y) + " at "
                        + top.ToString("F4", CultureInfo.InvariantCulture));
                    break;
                }
            }

            return found;
        }

        /// <summary>Godot's Vector2.lerp: each step of it rounded to a 32-bit float, as it works there.</summary>
        private static Vec2 Lerp(Vec2 a, Vec2 b, double weight)
        {
            double held = SimMath.RoundToSingle(weight);
            return new Vec2(
                SimMath.RoundToSingle(a.X + SimMath.RoundToSingle(SimMath.RoundToSingle(b.X - a.X) * held)),
                SimMath.RoundToSingle(a.Y + SimMath.RoundToSingle(SimMath.RoundToSingle(b.Y - a.Y) * held)));
        }

        [Test]
        public void EveryHoleAFlightLeavesIsRailedRound()
        {
            List<string> unrailed = new List<string>();
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                unrailed.AddRange(Unrailed(ramp));
            }

            Assert.That(unrailed, Is.Empty, "every flight's hole railed round");
        }
    }
}

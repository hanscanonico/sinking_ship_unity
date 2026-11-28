using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_stowed_boats.gd, test for test. The
    /// flights up onto the Titanic's boat deck come up clear of the boats stowed on it
    /// (#502). A flight's head is where a body climbing it stands up through the deck it
    /// comes up to: from where its top first reaches over that deck, on to a body's breadth
    /// of deck past the flight's high end, across the flight's breadth. No boat stands over
    /// any of it. Her boats are what DeckFurniture draws as boats on chocks: each a box on
    /// her boat deck at one of her boat stations (her LIFEBOAT fittings) on its side, out to
    /// the deck's edge there.
    /// </summary>
    public class TitanicStowedBoatsTests
    {
        /// <summary>Her boat deck's height, where her boats are stowed.</summary>
        private const double BoatDeck = 8.375;
        private const double Slack = 0.01;

        private readonly BrawlRules _rules = TestData.Rules();
        private ShipLayout _layout = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _layout = TestData.Fleet().Layout("titanic")!;
        }

        /// <summary>Whether a blocker stands at one of her boat stations on the side its middle lies.</summary>
        private bool AtAStation(ShipBlocker blocker)
        {
            int side = System.Math.Sign(blocker.Area.GetCenter().Y);
            foreach (ShipFitting fitting in _layout.Structure!.Fittings)
            {
                if (fitting.Kind != ShipFitting.FittingKind.Lifeboat || fitting.Side != side)
                {
                    continue;
                }

                if (blocker.Area.Position.X <= fitting.X && fitting.X <= blocker.Area.End.X)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a blocker reaches out to the edge of the boat deck under its middle.</summary>
        private bool OutToTheEdge(ShipBlocker blocker)
        {
            Vec2 middle = blocker.Area.GetCenter();
            double outer = middle.Y > 0.0 ? blocker.Area.End.Y : blocker.Area.Position.Y;
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (SimMath.Abs(platform.Height - BoatDeck) > Slack || !platform.Area.HasPoint(middle))
                {
                    continue;
                }

                double edge = middle.Y > 0.0 ? platform.Area.End.Y : platform.Area.Position.Y;
                if (SimMath.Abs(edge - outer) < Slack)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Her boats stowed on her boat deck.</summary>
        private List<ShipBlocker> Boats()
        {
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in _layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box || SimMath.Abs(blocker.Bottom - BoatDeck) > Slack)
                {
                    continue;
                }

                if (AtAStation(blocker) && OutToTheEdge(blocker))
                {
                    found.Add(blocker);
                }
            }

            return found;
        }

        /// <summary>
        /// The head of a ramp, a flight up onto a deck at its high end: from where a body
        /// standing on it first reaches over that deck to a body's breadth past its high end,
        /// across its breadth.
        /// </summary>
        private Rect2 Head(ShipRamp ramp)
        {
            double low = ramp.Base();
            double rise = SimMath.Max(ramp.StartHeight, ramp.EndHeight) - low;
            double through = SimMath.Clamp((rise - _rules.BodyHeight) / rise, 0.0, 1.0);
            double past = _rules.BodyRadius * 2.0;
            bool rising = ramp.EndHeight > ramp.StartHeight;
            int along = ramp.Axis == ShipRamp.RampAxis.X ? 0 : 1;
            double start = ramp.Area.Position[along];
            double length = ramp.Area.Size[along];
            double from = rising ? start + (length * through) : start - past;
            double to = rising ? start + length + past : start + (length * (1.0 - through));
            Rect2 head = ramp.Area;
            return new Rect2(head.Position.With(along, from), head.Size.With(along, to - from));
        }

        [Test]
        public void HerBoatsOnChocksAreFound()
        {
            Assert.That(Boats().Count, Is.EqualTo(16), "fourteen lifeboats and two cutters on chocks");
        }

        [Test]
        public void EveryFlightUpOntoHerBoatDeckComesUpClearOfHerBoats()
        {
            List<ShipBlocker> boats = Boats();
            int flights = 0;
            List<string> under = new List<string>();
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                double top = SimMath.Max(ramp.StartHeight, ramp.EndHeight);
                if (SimMath.Abs(top - BoatDeck) > Slack || top - ramp.Base() < Slack)
                {
                    continue;
                }

                flights += 1;
                Rect2 head = Head(ramp);
                foreach (ShipBlocker boat in boats)
                {
                    if (head.Intersects(boat.Area))
                    {
                        under.Add("the boat at " + TestData.Text(boat.Area) + " over the head at " + TestData.Text(head));
                    }
                }
            }

            Assert.That(flights, Is.GreaterThan(0), "flights up onto her boat deck");
            Assert.That(under, Is.Empty, "every flight's head clear of her boats");
        }
    }
}

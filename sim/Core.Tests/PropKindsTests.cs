using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_prop_kinds.gd, test for test. The kinds of
    /// her props (#273, data/props/*.tres): every one loads and plays, and the numbers a kind
    /// must hold to — a size of a radius and a height, a walk for one that is held, a cold
    /// that still ends for one that keeps its holder afloat — are checked.
    /// </summary>
    public class PropKindsTests
    {
        [Test]
        public void EveryKindOfHersPlays()
        {
            PropKinds kinds = new PropKinds(TestData.Root);
            List<string> names = kinds.Names();
            Assert.That(names.Contains("cargo") && names.Contains("lifebuoy"), Is.True, "cargo and the lifebuoy at least");
            foreach (string kindName in names)
            {
                PropKind? kind = kinds.Named(kindName);
                Assert.That(kind, Is.Not.Null, kindName);
                if (kind != null)
                {
                    Assert.That(kind.Problems(), Is.Empty, kindName);
                }
            }
        }

        /// <summary>A ring that kept its holder afloat with no cold at all would let a match never end.</summary>
        [Test]
        public void AKindThatKeepsItsHolderAfloatMustStillLetTheColdIn()
        {
            PropKind ring = Lifebuoy();
            foreach (double rate in new[] { 0.0, -0.1, 1.5 })
            {
                ring.SeaColdRate = rate;
                Assert.That(ring.Problems().Count == 0, Is.False, "sea_cold_rate " + SimText.Num(rate));
            }

            ring.SeaColdRate = 1.0;
            Assert.That(ring.Problems().Count == 0, Is.True, "the open water's own rate is allowed");
        }

        [Test]
        public void AKindIsCheckedForItsSizeAndWalk()
        {
            PropKind ring = Lifebuoy();
            ring.Height = 0.0;
            Assert.That(ring.Problems().Count == 0, Is.False, "a radius with no height");
            ring = Lifebuoy();
            ring.CarryWalk = 0.0;
            Assert.That(ring.Problems().Count == 0, Is.False, "held, it must still walk");
        }

        /// <summary>
        /// A layout's prop of a kind with a size must be that size, and only a prop that can be
        /// held hangs on a railing (ShipProp.Problems).
        /// </summary>
        [Test]
        public void APropMustBeItsKindsSizeAndOnlyAHeldKindHangs()
        {
            ShipProp ring = TestData.Lifebuoy(Vec3.Zero, 0);
            Assert.That(ring.Problems().Count == 0, Is.True);
            ring.Radius = 0.5;
            Assert.That(ring.Problems().Count == 0, Is.False, "not its kind's size");
            ShipProp crate = TestData.Crate(Vec3.Zero);
            crate.Railing = 0;
            Assert.That(crate.Problems().Count == 0, Is.False, "cargo never hangs");
            ShipProp unknown = TestData.Crate(Vec3.Zero);
            unknown.Kind = "anchor";
            Assert.That(unknown.Problems().Count == 0, Is.False, "no such kind");
        }

        /// <summary>The lifebuoy's kind, loaded anew for a test to change: PropKind.named(&amp;"lifebuoy").duplicate().</summary>
        private static PropKind Lifebuoy()
        {
            return new PropKinds(TestData.Root).Named("lifebuoy")!;
        }
    }
}

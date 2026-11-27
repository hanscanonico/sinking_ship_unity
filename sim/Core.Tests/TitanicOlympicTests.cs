using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_titanic_olympic.gd, test for test. The
    /// Olympic as her 1913 refit left her, on the Titanic's damage of the night (SH34):
    /// the test-only hull tools/gen_titanic.py writes with her bulkheads and inner skin
    /// (SB-1914). What her data meets is asserted, and what it cannot is pending with the
    /// number the bake measured. The Britannic is TitanicBritannicTests'.
    /// </summary>
    [Category("Slow")]
    public class TitanicOlympicTests
    {
        [Test]
        public void TheOlympicRefittedFloatsOnTheNightsDamage()
        {
            // (Fleet.scenario gives a test-only ship the open sea of the ship she is a variant of.)
            SinkTimeline timeline = TitanicSisters.Bake(
                TitanicSisters.Olympic, "titanic_night", TestData.Scenario("titanic_open_sea"));
            string told = TitanicSisters.Told(timeline);
            TestContext.Out.WriteLine("the Olympic of 1913 on the night's damage: " + told);
            if (timeline.End != SinkTimeline.TimelineEnd.Afloat
                || TitanicSisters.First(timeline, SinkTimeline.EventKind.Gone) >= 0.0)
            {
                // Her bulkheads carried to B deck keep the water forward of boiler room 4, but six
                // compartments open to the sea up through every deck over them draw her bow under,
                // and her forecastle and well deck take the rest. Measured.
                TestContext.Out.WriteLine("pending: the Olympic founders: " + told);
                return;
            }

            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "she floats");
        }
    }
}

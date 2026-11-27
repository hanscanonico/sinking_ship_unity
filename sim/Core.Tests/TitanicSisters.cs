using System.Globalization;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/titanic_sisters.gd. The Titanic's sisters as
    /// TitanicOlympicTests and TitanicBritannicTests bake them (SH34): the test-only hulls
    /// tools/gen_titanic.py writes, struck by fixture hits. They are read as their structures
    /// alone (TestData.FixtureStructure): Fleet is not ported.
    /// </summary>
    public static class TitanicSisters
    {
        public const string Olympic = "titanic_olympic_1913";
        public const string Britannic = "titanic_britannic";

        /// <summary>A sister struck by a fixture hit in a scenario, baked.</summary>
        public static SinkTimeline Bake(string sister, string hitName, SinkScenario scenario)
        {
            ShipStructure structure = TestData.FixtureStructure(sister);
            HitDamage damage = HitMapper.MapExplicit(TestData.Hit(hitName), structure, scenario.Hit!);
            damage.SeaDepth = scenario.SeaDepth;
            return SinkBake.Of(structure, damage, TestData.Sea(), scenario.BakeCap).Timeline();
        }

        /// <summary>The second of a timeline's first event of a kind, or -1.</summary>
        public static double First(SinkTimeline timeline, SinkTimeline.EventKind kind)
        {
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == kind)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }

        public static string Told(SinkTimeline timeline)
        {
            return "first gone at " + PhysicsClock(First(timeline, SinkTimeline.EventKind.Gone)) + ", ends "
                + timeline.End.ToString().ToUpperInvariant() + " at " + PhysicsClock(timeline.Length()) + ": "
                + OutcomeClassifier.Told(OutcomeClassifier.Labels(timeline));
        }

        /// <summary>MatchTranscript.physics_clock: physics seconds as h:mm:ss, until MatchTranscript is ported.</summary>
        public static string PhysicsClock(double seconds)
        {
            long whole = (long)seconds;
            return (whole / 3600).ToString(CultureInfo.InvariantCulture) + ":"
                + (whole / 60 % 60).ToString(CultureInfo.InvariantCulture).PadLeft(2, '0') + ":"
                + (whole % 60).ToString(CultureInfo.InvariantCulture).PadLeft(2, '0');
        }
    }
}

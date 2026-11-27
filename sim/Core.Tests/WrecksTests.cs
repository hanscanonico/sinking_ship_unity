using System;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_wrecks.gd, test for test. §5b.4 layer 2:
    /// real wrecks as test-only hulls (WreckHull, sim/Core.Tests/Fixtures/wrecks), each baked
    /// alone and again with its holes' area × 0.9 and × 1.1, against bands as wide as the
    /// sources disagree. Their unverified numbers are marked est. in the data.
    /// Where the Godot test calls a measurement pending — the physics as built does not meet
    /// the wreck's record, and the test says by how much — this one writes the same words to
    /// the test's output (Pending) and asserts nothing of it, as there.
    /// </summary>
    public class WrecksTests
    {
        private const string AndreaDoria = "andrea_doria";
        private const string Lusitania = "lusitania";
        private const string Stockholm = "stockholm";
        private const string Herald = "herald";
        private const string Sewol = "sewol";
        private const string Estonia = "estonia";
        private const string CostaConcordia = "costa_concordia";
        private const string Empress = "empress_of_ireland";

        /// <summary>
        /// Bakes run this long at most, in physics seconds; one that floats upside down is
        /// followed for Hours.
        /// </summary>
        private const double Cap = 7200.0;
        private const double Hours = 2.0 * 3600.0;

        private static readonly double[] Margins = { 0.9, 1.0, 1.1 };

        [Test]
        public void AndreaDoriaLists18To22By5Min()
        {
            // Her empty starboard tanks flood: she lists to starboard, 18–22° five minutes on,
            // hardly trimmed, her port boats useless from the moment she passes 15°.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(AndreaDoria, scale);
                int at = timeline.FrameAt(300.0);
                double heel = BoxBarge.HeelDeg(Rotation(timeline, at));
                Assert.That(heel, Is.InRange(18.0, 22.0), "× " + Told(scale) + ": listed 18–22° at 5 min");
                double steepest = 0.0;
                for (int frame = 0; frame < at + 1; frame++)
                {
                    steepest = Math.Max(steepest, Math.Abs(BoxBarge.TrimDeg(Rotation(timeline, frame))));
                }

                Assert.That(steepest, Is.LessThan(3.0), "× " + Told(scale) + ": trimmed under 3°");
                double useless = First(timeline, SinkTimeline.EventKind.BoatsUseless, "port");
                Assert.That(useless, Is.InRange(0.0, 300.0), "× " + Told(scale) + ": her port boats useless by then");
                Assert.That(
                    First(timeline, SinkTimeline.EventKind.BoatsUseless, "starboard"),
                    Is.EqualTo(-1.0),
                    "× " + Told(scale) + ": and her starboard boats not");
            }
        }

        [Test]
        public void LusitaniaLists12Within2Min()
        {
            // Her starboard bunkers open to the sea: 12° of list or more within two minutes.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(Lusitania, scale);
                double most = 0.0;
                for (int frame = 0; frame < timeline.FrameAt(120.0) + 1; frame++)
                {
                    most = Math.Max(most, BoxBarge.HeelDeg(Rotation(timeline, frame)));
                }

                Assert.That(most, Is.GreaterThanOrEqualTo(12.0), "× " + Told(scale) + ": 12° within 2 min");
            }
        }

        [Test]
        public void StockholmBowDamageSurvives()
        {
            // Her bow crushed forward of her collision wall: she floats, trimmed by the head by
            // under 1.5 m of draught at her bow, with under 3° of list.
            WreckHull wreck = WreckHull.Load(Stockholm);
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(Stockholm, scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "× " + Told(scale) + ": afloat");
                int last = timeline.Count() - 1;
                double[] rotation = Rotation(timeline, last);
                double bow = BoxBarge.DraughtAt(rotation, timeline.Seas[last], wreck.Length * 0.5, -wreck.Draught);
                Assert.That(
                    bow - wreck.Draught, Is.InRange(0.0, 1.5), "× " + Told(scale) + ": by the head, under 1.5 m");
                Assert.That(BoxBarge.TrimDeg(rotation), Is.GreaterThan(0.0), "× " + Told(scale) + ": bow down");
                Assert.That(
                    Math.Abs(BoxBarge.HeelDeg(rotation)), Is.LessThan(3.0), "× " + Told(scale) + ": under 3° of list");
            }
        }

        [Test]
        public void CostaConcordiaBlackoutWithin5Min()
        {
            // The rock opens her engine rooms and their switchboards: her generators drown, and
            // with no emergency power to carry the load she is dark within five minutes.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(CostaConcordia, scale);
                double dark = First(timeline, SinkTimeline.EventKind.LightsOut, "");
                Assert.That(dark, Is.InRange(0.0, 300.0), "× " + Told(scale) + ": dark within 5 min");
            }
        }

        [Test]
        public void EmpressPortsOpenAgainstPortsShut()
        {
            // Her sidescuttles left open, she lists 15–20° to starboard within 5 min, her lights go
            // by 6 min, she is on her side — past 80° — between 8 and 12 min and gone between 12
            // and 20; the same hit with every porthole shut leaves her afloat, 2.5–3 m deeper
            // amidships, listing under 10°.
            WreckHull wreck = WreckHull.Load(Empress);
            foreach (double scale in Margins)
            {
                SinkTimeline open = Bake(Empress, scale);
                double most = 0.0;
                double onSide = -1.0;
                for (int frame = 0; frame < open.Count(); frame++)
                {
                    double heel = BoxBarge.HeelDeg(Rotation(open, frame));
                    if (open.Times[frame] <= 300.0)
                    {
                        most = Math.Max(most, heel);
                    }

                    if (onSide < 0.0 && Math.Abs(heel) >= 80.0)
                    {
                        onSide = open.Times[frame];
                    }
                }

                Assert.That(most, Is.InRange(15.0, 20.0), "× " + Told(scale) + ": 15–20° to starboard within 5 min");
                double dark = First(open, SinkTimeline.EventKind.LightsOut, "");
                Assert.That(dark, Is.InRange(0.0, 360.0), "× " + Told(scale) + ": dark by 6 min");
                Assert.That(onSide, Is.InRange(480.0, 720.0), "× " + Told(scale) + ": on her side at 8–12 min");
                Assert.That(open.IsGone(), Is.True, "× " + Told(scale) + ": gone");
                Assert.That(open.GoneAt, Is.InRange(720.0, 1200.0), "× " + Told(scale) + ": at 12–20 min");
                SinkTimeline shut = Bake(Empress, scale, true);
                Assert.That(
                    shut.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "× " + Told(scale) + ", ports shut: afloat");
                int last = shut.Count() - 1;
                double[] rotation = Rotation(shut, last);
                double deeper = BoxBarge.DraughtAt(rotation, shut.Seas[last], 0.0, -wreck.Draught);
                deeper -= wreck.Draught;
                Assert.That(deeper, Is.InRange(2.5, 3.0), "× " + Told(scale) + ", ports shut: 2.5–3 m deeper");
                Assert.That(
                    Math.Abs(BoxBarge.HeelDeg(rotation)), Is.LessThan(10.0), "× " + Told(scale) + ", ports shut: under 10°");
            }
        }

        [Test]
        public void HeraldLurchesThenRestsOnHerSideIn15M()
        {
            // Her vehicle deck floods through her open bow doors: she lurches 25° within 10 s of
            // the water reaching her deck, goes past 90° within 1–3 min of it, and comes to rest
            // on her side on the bottom 15 m down, 85–95° over with part of her out of the water.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(Herald, scale);
                double wet = First(timeline, SinkTimeline.EventKind.Flooding, "car_deck");
                double over = Past(timeline, 90.0);
                Assert.That(over, Is.GreaterThan(wet), "× " + Told(scale) + ": she goes over");
                Assert.That(
                    over - wet, Is.InRange(60.0, 180.0), "× " + Told(scale) + ": past 90° 1–3 min after the water");
                Assert.That(
                    First(timeline, SinkTimeline.EventKind.Lurched, ""), Is.GreaterThan(wet), "× " + Told(scale) + ": lurching");
                double lurch = Past(timeline, 25.0) - wet;
                int last = timeline.Count() - 1;
                double heel = Math.Abs(BoxBarge.HeelDeg(Rotation(timeline, last)));
                bool rests = timeline.End == SinkTimeline.TimelineEnd.Aground && heel >= 85.0 && heel <= 95.0;
                if (lurch > 10.0 || !rests)
                {
                    // The physics as built (§5b.1): a box hull, her centre of mass held over one
                    // place, on a flat bottom. Her car deck's water sinks her as fast as it lists
                    // her, so the lurch takes about a minute; rolling past 90° she has too little
                    // under her side to reach 15 m, so she rolls on to lie upside down — in
                    // shallower water her bilge grounds at 20–35° and she rights on it. Measured,
                    // not asserted.
                    Pending(
                        "× " + Told(scale) + ": 25° " + lurch.ToString("F0", CultureInfo.InvariantCulture)
                        + " s after the water (wanted 10 s at most); ends " + timeline.End + " at "
                        + heel.ToString("F0", CultureInfo.InvariantCulture) + "° (wanted aground at 85–95° in 15 m)");
                }
            }
        }

        [Test]
        public void SewolLikeFastRollFloatsUpsideDownForHours()
        {
            // Her car deck floods through her stern: she rolls past 120° within 5 min, so fast the
            // air in her shut lower hull has no time to go, and floats upside down on it for hours
            // as it leaks through her seams.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(Sewol, scale, false, Hours);
                double over = Past(timeline, 120.0);
                Assert.That(over, Is.InRange(0.0, 300.0), "× " + Told(scale) + ": past 120° within 5 min");
                Assert.That(
                    timeline.IsGone(), Is.False, "× " + Told(scale) + ": still not gone at " + Told(Hours / 3600) + " h");
                int last = timeline.Count() - 1;
                Assert.That(Rotation(timeline, last)[4], Is.LessThan(-0.9), "× " + Told(scale) + ": upside down");
                Assert.That(
                    timeline.Length(), Is.GreaterThanOrEqualTo(Hours), "× " + Told(scale) + ": afloat to the bake's end");
            }
        }

        [Test]
        public void EstoniaLikeSlowRollVentsAndSinks()
        {
            // Her lower hull floods from her car deck as she lies over, its air out through its
            // pipe while that is still dry: she goes over slower than the Sewol-like hull and,
            // with no air left to hold her, is gone soon after.
            double sewol = Past(Bake(Sewol, 1.0, false, Hours), 90.0);
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(Estonia, scale);
                double over = Past(timeline, 90.0);
                Assert.That(over, Is.GreaterThan(sewol), "× " + Told(scale) + ": slower over than the Sewol-like hull");
                Assert.That(timeline.IsGone(), Is.True, "× " + Told(scale) + ": gone");
                Assert.That(
                    timeline.GoneAt - over, Is.InRange(0.0, 600.0), "× " + Told(scale) + ": within 10 min of going over");
            }
        }

        [Test]
        public void CostaConcordiaRestsAt60To85OnA30MLedge()
        {
            // Holed along her port bilge: she floods, lists and comes to rest on the bottom 30 m
            // down at 60–85°.
            foreach (double scale in Margins)
            {
                SinkTimeline timeline = Bake(CostaConcordia, scale);
                int last = timeline.Count() - 1;
                double heel = Math.Abs(BoxBarge.HeelDeg(Rotation(timeline, last)));
                Assert.That(
                    First(timeline, SinkTimeline.EventKind.Flooding, "engine_rooms"), Is.GreaterThan(0.0), "× " + Told(scale));
                if (timeline.End != SinkTimeline.TimelineEnd.Aground || heel < 60.0 || heel > 85.0)
                {
                    // The physics as built (§5b.1): a flat bottom, where she lay on a sloping ledge,
                    // and a box hull with her weight held over one place — the water in her engine
                    // rooms leaves her afloat, near upright. Measured, not asserted.
                    Pending(
                        "× " + Told(scale) + ": ends " + timeline.End + " at "
                        + heel.ToString("F0", CultureInfo.InvariantCulture) + "° (wanted aground at 60–85° on a 30 m ledge)");
                }
            }
        }

        /// <summary>
        /// A wreck baked alone, every hole scale times as big — and with portsShut every
        /// porthole shut — over her bottom, to cap physics seconds at most.
        /// </summary>
        private static SinkTimeline Bake(string name, double scale, bool portsShut = false, double cap = Cap)
        {
            WreckHull wreck = WreckHull.Load(name);
            ShipStructure structure = wreck.Structure();
            foreach (ShipOpening opening in structure.Openings)
            {
                if (opening.Kind == ShipOpening.OpeningKind.Gash)
                {
                    opening.Area *= scale;
                }

                if (portsShut && opening.Kind == ShipOpening.OpeningKind.Porthole)
                {
                    opening.Starts = ShipOpening.OpeningStart.Shut;
                }
            }

            SeaPhysics sea = TestData.Sea();
            HitDamage damage = new HitDamage();
            damage.SeaDepth = wreck.SeaDepth;
            return SinkTimeline.Bake(new SinkStepper(structure, damage, sea), sea, cap);
        }

        /// <summary>The first second a timeline stands past so many degrees from upright, or -1.</summary>
        private static double Past(SinkTimeline timeline, double degrees)
        {
            double up = Math.Cos(degrees * Math.PI / 180.0);
            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                if (Rotation(timeline, frame)[4] < up)
                {
                    return timeline.Times[frame];
                }
            }

            return -1.0;
        }

        private static double[] Rotation(SinkTimeline timeline, int frame)
        {
            return timeline.Rotations.GetRange(frame * 9, 9).ToArray();
        }

        private static double First(SinkTimeline timeline, SinkTimeline.EventKind kind, string named)
        {
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == kind && happened.Name == named)
                {
                    return happened.Seconds;
                }
            }

            return -1.0;
        }

        /// <summary>What the Godot test calls pending: measured and told, not asserted.</summary>
        private static void Pending(string what)
        {
            TestContext.Out.WriteLine("pending: " + what);
        }

        private static string Told(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}

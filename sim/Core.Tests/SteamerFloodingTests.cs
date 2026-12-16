using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_steamer_flooding.gd, test for test. §5b.4
    /// layer 3, the steamer: pinned seeds' match hits — bow_down_slow, stern_down,
    /// heavy_list, two_compartments_and_open_ports, fwd_pocket, from SH31 door_gives_way and
    /// funnel_on_the_bridge, from SH32 on her coast on_her_side — and explicit hits, from #74
    /// stokehold_holed, from SH31 lights_out_early, each baked alone
    /// and again with its holes' area × 0.9 and × 1.1 to the same outcome, so the seeds sit
    /// far from every threshold and a Mac and Linux agree (R21). Outcomes are labels and
    /// bands, never exact times.
    /// </summary>
    public class SteamerFloodingTests
    {
        /// <summary>Water this far over a floor, in metres, is water.</summary>
        private const double Wet = 0.01;

        /// <summary>on_her_side: at rest, part of her stands at least this far over the sea, in metres.</summary>
        private const double DryFooting = 1.0;

        /// <summary>
        /// fwd_pocket: her last minute, in seconds before she is gone, when what holds the pocket
        /// may give way.
        /// </summary>
        private const double LastMinute = 60.0;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;
        private SinkScenario _scenario = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("steamer");
            _sea = TestData.Sea();
            _scenario = TestData.ReferenceScenario("steamer_open_sea");
        }

        [Test]
        public void TwoCompartmentsAndOpenPortsEndsGone()
        {
            long seedValue = TestData.PinnedSeed("two_compartments_and_open_ports");
            MustSink.Choice choice = TestData.MatchHit(seedValue);
            List<double> walls = new List<double>();
            foreach (ShipWall wall in _structure.Walls)
            {
                if (wall.Axis == ShipWall.WallAxis.Across)
                {
                    walls.Add(wall.At);
                }
            }

            HashSet<int> compartments = new HashSet<int>();
            foreach (ShipOpening opening in choice.Damage!.Openings)
            {
                double x = opening.Centre.X;
                int between = 0;
                foreach (double at in walls)
                {
                    between += x > at ? 1 : 0;
                }

                compartments.Add(between);
            }

            Assert.That(compartments.Count, Is.GreaterThanOrEqualTo(2), "the hit opens two compartments or more");
            Assert.That(choice.Damage.LeftOpen, Is.Not.Empty, "with portholes left open");
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(choice.Damage, scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "gone, " + Flooding.Times(scale));
            }
        }

        [Test]
        public void BowDownSlowTrimsHerByTheHeadBeforeTheEnd()
        {
            // A long gash forward: the bow settles and the water spills aft over the low walls,
            // a long middle, then a fast end — by the head, over 10° before she goes, never
            // listing 7°.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Pinned("bow_down_slow", scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), what + ": gone");
                Assert.That(timeline.GoneAt, Is.GreaterThan(600.0), what + ": slowly, over 10 min");
                Vec3 leans = Leans(timeline);
                Assert.That(leans.X, Is.GreaterThan(10.0), what + ": over 10° by the head");
                Assert.That(leans.X, Is.GreaterThan(-leans.Y), what + ": by the head, not the stern");
                Assert.That(leans.Z, Is.LessThan(7.0), what + ": listing under 7°");
            }
        }

        [Test]
        public void SternDownTrimsHerByTheSternBeforeTheEnd()
        {
            // Holed aft: her after compartments fill and she goes down by the stern, over 10°
            // before she goes.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Pinned("stern_down", scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), what + ": gone");
                Vec3 leans = Leans(timeline);
                Assert.That(leans.Y, Is.LessThan(-10.0), what + ": over 10° by the stern");
                Assert.That(-leans.Y, Is.GreaterThan(leans.X), what + ": by the stern, not the head");
            }
        }

        [Test]
        public void HeavyListHolds15DegreesFor5MinutesAfloat()
        {
            // A gash along her side (re-pinned when her walls stopped bursting on a slip's false
            // head, #393): her water all on one side, she lies over 15° or more for 5 minutes and
            // longer while afloat — about 8½ minutes, measured — the boats on her high side useless
            // and those on her low side not, until she goes 30–34 min on.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Pinned("heavy_list", scale);
                double end = timeline.GoneAt >= 0.0 ? timeline.GoneAt : timeline.Length();
                double longest = 0.0;
                double since = -1.0;
                double side = 0.0;
                for (int frame = 0; frame < timeline.FrameAt(end) + 1; frame++)
                {
                    double heel = Heel(timeline, frame);
                    if (Math.Abs(heel) >= 15.0 && (since < 0.0 || Math.Sign(heel) == side))
                    {
                        if (since < 0.0)
                        {
                            since = timeline.Times[frame];
                            side = Math.Sign(heel);
                        }

                        longest = Math.Max(longest, timeline.Times[frame] - since);
                    }
                    else
                    {
                        since = -1.0;
                    }
                }

                Assert.That(longest, Is.GreaterThanOrEqualTo(300.0), what + ": 15° or more for 5 min");
                string high = side > 0.0 ? "port" : "starboard";
                string low = side > 0.0 ? "starboard" : "port";
                double useless = Flooding.First(timeline, SinkTimeline.EventKind.BoatsUseless, high);
                Assert.That(useless, Is.InRange(0.0, end), what + ": her " + high + " boats useless");
                double lowered = Flooding.First(timeline, SinkTimeline.EventKind.BoatsUseless, low);
                Assert.That(
                    lowered < 0.0 || lowered > useless + 300.0,
                    Is.True,
                    what + ": her " + low + " boats not, while she lies over");
            }
        }

        [Test]
        public void LightHitEndsAfloat()
        {
            // Validation only: no match draws it (the must-sink rule throws it out).
            HitDamage damage = Damage(TestData.Hit("light"));
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(damage, scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat, " + what);
                int last = timeline.Count() - 1;
                Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°, " + what);
                Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her deck clear, " + what);
            }
        }

        [Test]
        public void StokeholdHoledFloodsTheEngineRoomFirstFromItsFloorUp()
        {
            // Holed along her middle, 1 m under her waterline, through her own shell into the
            // stokehold (#74): of the cells people walk in, the engine room's floods first, from
            // the gash — its water standing on the stokehold's floor while its galleries, at the
            // lower deck's height, are still dry. Her double bottom under it, a crawl space now
            // (#148), takes its water from it down through the tank top: no measure of it.
            HitDamage damage = Damage(TestData.Hit("stokehold"));
            Assert.That(damage.Openings.Count, Is.EqualTo(1), "the one gash, into the stokehold");
            Assert.That(damage.Openings[0].Joins[0], Is.EqualTo("engine_room"));
            List<string> rooms = new List<string>();
            foreach (FloodCell cell in _structure.Cells)
            {
                if (cell.Rooms.Count != 0 && !cell.Name.StartsWith("engine_bilge", StringComparison.Ordinal))
                {
                    rooms.Add(cell.Name);
                }
            }

            FloodCell engine = _structure.Cells[_structure.CellNamed("engine_room")];
            double galleries = double.PositiveInfinity;
            foreach (ShipRoom room in TestData.Layout("steamer").Rooms)
            {
                if (room.Name == "engine room")
                {
                    galleries = Math.Min(galleries, room.FloorHeight);
                }
            }

            Vec3 gallery = new Vec3((engine.Low.X + engine.High.X) * 0.5, galleries, 0.0);
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(damage, scale);
                string first = "";
                double firstAt = double.PositiveInfinity;
                foreach (string cell in rooms)
                {
                    double at = Flooding.First(timeline, SinkTimeline.EventKind.Flooding, cell);
                    if (at >= 0.0 && at < firstAt)
                    {
                        first = cell;
                        firstAt = at;
                    }
                }

                Assert.That(first, Is.EqualTo("engine_room"), what + ": the engine room floods first");
                bool standing = false;
                for (int frame = 0; frame < timeline.Count(); frame++)
                {
                    bool onFloor = Depth(timeline, frame, "engine_room") > Wet;
                    bool under = Head(timeline, frame, "engine_room") < Flooding.UpHeight(timeline, frame, gallery);
                    if (onFloor && under)
                    {
                        standing = true;
                        break;
                    }
                }

                Assert.That(standing, Is.True, what + ": water on the stokehold's floor, its galleries dry");
            }
        }

        [Test]
        public void OpenPortholeFloodsItsCabinOnceUnder()
        {
            // The forward compartments holed and the door aft of the engine room jammed open:
            // she goes down slowly, the after cabins taking water through the door. With a
            // cabin's porthole left open too, nothing changes until the sea outside reaches the
            // porthole; from then the cabin floods through it as well.
            ShipOpening port = Opening("port_aft_cabins_s3");
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline closed = Bake(
                    Damage(ExplicitHit(1, -2.0, 19.0, 1.0, 0.05, 1.5, new[] { "wtd_engine" }, new string[0])), scale);
                SinkTimeline open = Bake(
                    Damage(ExplicitHit(1, -2.0, 19.0, 1.0, 0.05, 1.5, new[] { "wtd_engine" }, new[] { "port_aft_cabins_s3" })),
                    scale);
                int under = -1;
                int poured = -1;
                for (int frame = 0; frame < Math.Min(closed.Count(), open.Count()); frame++)
                {
                    double before = Head(closed, frame, "aft_cabins");
                    double after = Head(open, frame, "aft_cabins");
                    if (under == -1 && open.Seas[frame] > Flooding.Bottom(open, frame, port))
                    {
                        under = frame;
                    }

                    if (under == -1)
                    {
                        Assert.That(after, Is.EqualTo(before), what + ": alike while the porthole is dry, s " + frame);
                    }
                    else if (poured == -1 && after > before + Wet)
                    {
                        poured = frame;
                    }
                }

                Assert.That(under, Is.GreaterThan(0), what + ": the sea reaches the porthole");
                Assert.That(
                    poured, Is.GreaterThan(under - 1), what + ": and the cabin floods through it once it is under");
            }
        }

        [Test]
        public void ShutWatertightDoorHolds()
        {
            // The hold and the forepeak holed: she settles by the head until the engine room's
            // floor is under the sea outside. Behind its shut door it takes no water until the
            // hold's water, trimmed aft, tops the low wall between them and spills over it; the
            // door jammed open, it floods long before.
            FloodCell engine = _structure.Cells[_structure.CellNamed("engine_room")];
            Vec3 floorMiddle = new Vec3((engine.Low.X + engine.High.X) * 0.5, engine.Low.Y, 0.0);
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline held = Bake(
                    Damage(ExplicitHit(1, 6.0, 19.0, 1.0, 0.05, 1.5, new string[0], new string[0])), scale);
                int plunge = held.FrameAt(Flooding.First(held, SinkTimeline.EventKind.Plunging, ""));
                Assert.That(
                    held.Seas[plunge],
                    Is.GreaterThan(Flooding.UpHeight(held, plunge, floorMiddle)),
                    what + ": its floor under the sea");
                double over = OverTheWall(held);
                double wet = Flooding.First(held, SinkTimeline.EventKind.Flooding, "engine_room");
                Assert.That(wet < 0.0 || wet >= over, Is.True, what + ": dry until water tops the wall");
                SinkTimeline through = Bake(
                    Damage(ExplicitHit(1, 6.0, 19.0, 1.0, 0.05, 1.5, new[] { "wtd_hold" }, new string[0])), scale);
                double flooded = Flooding.First(through, SinkTimeline.EventKind.Flooding, "engine_room");
                double spilled = OverTheWall(through);
                Assert.That(flooded, Is.GreaterThan(0.0), what + ": jammed open, the engine room floods");
                Assert.That(spilled < 0.0 || flooded < spilled, Is.True, what + ": through the door");
            }
        }

        [Test]
        public void WaterSpillsOverTheLowHoldWall()
        {
            double top = 0.0;
            foreach (ShipWall wall in _structure.Walls)
            {
                if (wall.Name == "bulkhead_hold")
                {
                    top = wall.Top;
                }
            }

            Assert.That(top, Is.LessThan(0.0), "the hold's after wall stops short of the deck");
            ShipOpening gap = Opening("over_bulkhead_hold_to_hold");
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(Damage(TestData.Hit("fast")), scale);
                double spilled = Flooding.First(timeline, SinkTimeline.EventKind.Spilling, "over_bulkhead_hold_to_hold");
                Assert.That(spilled, Is.GreaterThan(0.0), what + ": water passes over it");

                // The step lands where one side's water reaches the top (SinkBake), higher than
                // the other's: a weir, not a doorway.
                int frame = timeline.FrameAt(spilled);
                double hold = Head(timeline, frame, "hold");
                double engine = Head(timeline, frame, "engine_room");
                Assert.That(
                    Math.Max(hold, engine),
                    Is.GreaterThan(Flooding.Bottom(timeline, frame, gap) - SinkBake.Reached),
                    what + ": water at its top as it spills");
                Assert.That(hold, Is.Not.EqualTo(engine), what + ": higher on one side");
            }
        }

        [Test]
        public void WaterRunsDownAStairwell()
        {
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(Damage(TestData.Hit("fast")), scale);
                double ran = Flooding.First(timeline, SinkTimeline.EventKind.Spilling, "stair_engine_room_deckhouse_hall");
                double down = Flooding.First(timeline, SinkTimeline.EventKind.Spilling, "stair_aft_cabins_sky");
                Assert.That(down, Is.GreaterThan(0.0), what + ": the sea runs down the after companionway");
                int frame = timeline.FrameAt(down);
                double stair = Flooding.Bottom(timeline, frame, Opening("stair_aft_cabins_sky"));
                Assert.That(timeline.Seas[frame], Is.GreaterThan(stair), what + ": once the sea is over the deck");
                Assert.That(
                    Head(timeline, frame - 1, "aft_cabins"),
                    Is.LessThan(Flooding.Bottom(timeline, frame - 1, Opening("stair_aft_cabins_sky"))),
                    what + ": into the cabins under it");
                Assert.That(ran, Is.GreaterThan(0.0), what + ": and through the inner stair");
            }
        }

        [Test]
        public void FwdPocketTrapsTheAirUnderTheForecastleTillHerLastMinute()
        {
            // Down by the head, her hold full to its top: the air in the space under the
            // forecastle is trapped over it (SH29) long before she goes and holds — losing only
            // what its seams leak, a matter of hours — until her last minute, when its doors and
            // the collision bulkhead give way under the plunge (SH31) and let it out.
            int top = _structure.CellNamed("hold_fwd_top");
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Pinned("fwd_pocket", scale);
                string what = Flooding.Times(scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), what + ": gone");
                Assert.That(OutcomeClassifier.Labels(timeline), Does.Contain(OutcomeClassifier.Outcome.ByTheHead));
                double trapped = Flooding.First(timeline, SinkTimeline.EventKind.Trapped, "hold_fwd_top");
                Assert.That(trapped, Is.GreaterThanOrEqualTo(0.0), what + ": its air trapped");
                Assert.That(
                    timeline.GoneAt - trapped, Is.GreaterThan(600.0), what + ": ten minutes and more before she goes");
                double held = timeline.GoneAt - LastMinute;
                double vented = Flooding.First(timeline, SinkTimeline.EventKind.Vented, "hold_fwd_top");
                Assert.That(vented < 0.0 || vented >= held, Is.True, what + ": held till her last minute");
                for (int frame = timeline.FrameAt(trapped); frame < timeline.FrameAt(held); frame++)
                {
                    double pocket = timeline.Pockets[(frame * timeline.Cells) + top];
                    if (pocket <= 0.0)
                    {
                        Assert.That(
                            pocket, Is.GreaterThan(0.0), what + ": still a pocket at " + timeline.Times[frame] + " s");
                        break;
                    }
                }
            }
        }

        [Test]
        public void DoorGivesWayBurstsAWatertightDoorBeforeSheGoes()
        {
            // The water behind a shut watertight door climbs to its collapse head: it weeps
            // first, then bursts — once — before she is gone (SH31).
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Pinned("door_gives_way", scale);
                string what = Flooding.Times(scale);
                List<SinkTimeline.Event> bursts = BeforeGone(timeline, SinkTimeline.EventKind.GaveWay, "wtd_");
                Assert.That(bursts.Count, Is.EqualTo(1), what + ": one watertight door bursts");
                if (bursts.Count == 0)
                {
                    continue;
                }

                SinkTimeline.Event door = bursts[0];
                double weeps = Flooding.First(timeline, SinkTimeline.EventKind.Leaking, door.Name);
                Assert.That(weeps, Is.InRange(0.0, door.Seconds), what + ": weeping first");
                Assert.That(door.Seconds, Is.LessThan(timeline.GoneAt), what + ": before she goes");
            }
        }

        [Test]
        public void FunnelOnTheBridgeFallsForwardOntoTheWheelhouseRoof()
        {
            // Down by the head past her funnel's stays' 15° of trim, it falls toward her bow —
            // onto the wheelhouse roof, the bridge, which collapses under it — before she goes.
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipFitting funnel = null!;
            foreach (ShipFitting fitting in _structure.Fittings)
            {
                if (fitting.Kind == ShipFitting.FittingKind.Funnel)
                {
                    funnel = fitting;
                }
            }

            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Pinned("funnel_on_the_bridge", scale);
                string what = Flooding.Times(scale);
                List<SinkTimeline.Event> falls = BeforeGone(timeline, SinkTimeline.EventKind.FunnelFalling, "funnel");
                Assert.That(falls.Count, Is.EqualTo(1), what + ": the funnel falls before she goes");
                if (falls.Count == 0)
                {
                    continue;
                }

                SinkTimeline.Event falling = falls[0];
                Assert.That(falling.Along.X, Is.GreaterThan(0.9), what + ": toward her bow");
                int frame = timeline.FrameAt(falling.Seconds);
                Assert.That(
                    Trim(timeline, frame), Is.GreaterThanOrEqualTo(funnel.TrimLimitDeg - 0.1), what + ": past its trim");
                FunnelFall fall = new FunnelFall(funnel, falling.Along, 0, 0, 1);
                Assert.That(
                    fall.LandsOn(layout, surfaces), Is.EqualTo(new List<string> { "bridge" }), what + ": onto the bridge");
            }
        }

        [Test]
        public void LightsOutEarlyPutsHerDarkAndAfloat()
        {
            // Her generator stops in the first half of her bake — her list or trim past its limit —
            // and the engine room goes dark at once, on no emergency power, while the saloon burns
            // dim on it; it runs again once she is back within its margin, and stops again. Once the
            // emergency minutes are spent — counted while the generator does not run — nothing
            // lights her, and she floats on in the dark to the bake's end (SH31). She used to sink:
            // her walls burst on a slip's false head, which no water truly pushed with (#393).
            int engine = _structure.CellNamed("engine_room");
            int saloon = _structure.CellNamed("saloon");
            ShipFitting generator = null!;
            foreach (ShipFitting fitting in _structure.Fittings)
            {
                if (fitting.Kind == ShipFitting.FittingKind.Generator)
                {
                    generator = fitting;
                }
            }

            HitDamage damage = Damage(TestData.Hit("lights_out_early"));
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(damage, scale);
                string what = Flooding.Times(scale);
                double stopped = Flooding.First(timeline, SinkTimeline.EventKind.PowerLost, generator.Name);
                Assert.That(timeline.GoneAt, Is.LessThan(0.0), what + ": afloat");
                Assert.That(stopped, Is.InRange(0.0, timeline.Length() * 0.5), what + ": in her first half");
                int frame = timeline.FrameAt(stopped);
                Assert.That(timeline.Lit(frame, engine), Is.EqualTo((int)ShipPower.Power.Dark), what + ": engine room dark");
                Assert.That(timeline.Lit(frame, saloon), Is.EqualTo((int)ShipPower.Power.Emergency), what + ": saloon dim");
                Assert.That(timeline.Lit(frame - 1, engine), Is.EqualTo((int)ShipPower.Power.Main), what + ": lit till then");
                double dark = Flooding.First(timeline, SinkTimeline.EventKind.LightsOut, "");
                double off = 0.0;
                double since = -1.0;
                int backs = 0;
                foreach (SinkTimeline.Event happened in timeline.Events)
                {
                    if (happened.Seconds > dark)
                    {
                        break;
                    }

                    if (happened.Kind == SinkTimeline.EventKind.PowerLost)
                    {
                        since = happened.Seconds;
                    }
                    else if (happened.Kind == SinkTimeline.EventKind.PowerBack)
                    {
                        off += happened.Seconds - since;
                        backs += 1;
                    }
                }

                off += dark - since;
                Assert.That(backs, Is.GreaterThan(0), what + ": running again within its margin");
                double minutes = generator.EmergencyMinutes * 60.0;
                Assert.That(off, Is.EqualTo(minutes).Within(1e-3), what + ": dark once its minutes are spent");
                Assert.That(dark, Is.LessThan(timeline.Length() - 600.0), what + ": ten minutes and more before the end");
            }
        }

        [Test]
        public void OnHerSideComesToRestAgroundWithPartOfHerDry()
        {
            // On her coast, 6 m of water under her (SH32): holed in her after peak and her
            // starboard after bilge, she lists some 21° and settles by the stern onto the bottom
            // within 11 min, and comes to rest there in about an hour, upright, her highest corner
            // nearly 7 m out of the water, measured — a wreck with dry footing, which the match
            // plays on (Q21). Since her stokehold (#74) no seed of the first 200 leaves her at rest
            // lying over, as seed 14 once did, 65° over.
            SinkScenario coast = TestData.ReferenceScenario("steamer_coast");
            SimRng stream = SeedStreams.Derive(TestData.PinnedSeed("on_her_side"), "sink");
            MustSink.Choice choice = MustSink.Choose(_structure, coast, stream, _sea);
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(choice.Damage!, scale);
                string what = Flooding.Times(scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Aground), what + ": at rest on the bottom");
                int last = timeline.Count() - 1;
                Assert.That(Freeboard(timeline, last), Is.GreaterThan(DryFooting), what + ": part of her dry");
            }
        }

        /// <summary>
        /// A damage baked with every hole of its gash scale times as big, every
        /// state the physics stepped through kept: two bakes alike up to a moment keep their
        /// steps alike up to it.
        /// </summary>
        private SinkTimeline Bake(HitDamage damage, double scale)
        {
            HitDamage scaled = Flooding.Scaled(damage, scale);
            scaled.SeaDepth = damage.SeaDepth;
            return Flooding.Uncompacted(_structure, scaled, _sea, _scenario.BakeCap);
        }

        /// <summary>An explicit hit on the steamer, mapped as a tool's HIT= maps it.</summary>
        private HitDamage Damage(IcebergHit hit)
        {
            return HitMapper.MapExplicit(hit, _structure, _scenario.Hit!);
        }

        /// <summary>SimFixtures.explicit_hit, with the doors jammed and the openings left open.</summary>
        private static IcebergHit ExplicitHit(
            int side, double from, double to, double depth, double width, double bite, string[] jammed, string[] leftOpen)
        {
            IcebergHit hit = TestData.ExplicitHit(side, from, to, depth, width, bite);
            hit.Jammed = new List<string>(jammed);
            hit.LeftOpen = new List<string>(leftOpen);
            return hit;
        }

        private double Head(SinkTimeline timeline, int frame, string cellName)
        {
            return timeline.Heads[(frame * timeline.Cells) + _structure.CellNamed(cellName)];
        }

        /// <summary>How deep a cell's water stands over its lowest corner at a kept step.</summary>
        private double Depth(SinkTimeline timeline, int frame, string cellName)
        {
            FloodCell cell = _structure.Cells[_structure.CellNamed(cellName)];
            double lowest = double.PositiveInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                lowest = Math.Min(
                    lowest, Flooding.UpHeight(timeline, frame, Flooding.Corner(cell.Low, cell.High, corner)));
            }

            return Head(timeline, frame, cellName) - lowest;
        }

        private ShipOpening Opening(string openingName)
        {
            ShipOpening? opening = Flooding.Opening(_structure, openingName);
            Assert.That(opening, Is.Not.Null, openingName);
            return opening!;
        }

        /// <summary>A pinned seed's match hit — after the must-sink rule — baked with its holes scaled.</summary>
        private SinkTimeline Pinned(string seedName, double scale)
        {
            long seedValue = TestData.PinnedSeed(seedName);
            MustSink.Choice choice = TestData.MatchHit(seedValue);
            return Bake(choice.Damage!, scale);
        }

        /// <summary>
        /// A timeline's list and trim at a kept step, in degrees: starboard
        /// down and bow down, as the HUD reads them.
        /// </summary>
        private static double Heel(SinkTimeline timeline, int frame)
        {
            List<double> r = timeline.Rotations;
            return Math.Atan2(r[(frame * 9) + 7], r[(frame * 9) + 8]) * 180.0 / Math.PI;
        }

        private static double Trim(SinkTimeline timeline, int frame)
        {
            List<double> r = timeline.Rotations;
            return Math.Atan2(-r[(frame * 9) + 3], r[frame * 9]) * 180.0 / Math.PI;
        }

        /// <summary>
        /// The most a timeline trims her either way before she is gone — by the head
        /// positive (X), by the stern (Y) — and the most it lists her before her deck goes
        /// under (Z).
        /// </summary>
        private static Vec3 Leans(SinkTimeline timeline)
        {
            int gone = timeline.FrameAt(timeline.GoneAt);
            int plunge = timeline.FrameAt(Flooding.First(timeline, SinkTimeline.EventKind.Plunging, ""));
            double head = 0.0;
            double stern = 0.0;
            double list = 0.0;
            for (int frame = 0; frame < gone + 1; frame++)
            {
                head = Math.Max(head, Trim(timeline, frame));
                stern = Math.Min(stern, Trim(timeline, frame));
                if (frame <= plunge)
                {
                    list = Math.Max(list, Math.Abs(Heel(timeline, frame)));
                }
            }

            return new Vec3(head, stern, list);
        }

        /// <summary>
        /// The second water first tops the hold's after wall into the engine room in a
        /// timeline, from the hold or a side void; infinite for never.
        /// </summary>
        private static double OverTheWall(SinkTimeline timeline)
        {
            double first = double.PositiveInfinity;
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == SinkTimeline.EventKind.Spilling
                    && happened.Name.StartsWith("over_bulkhead_hold", StringComparison.Ordinal))
                {
                    first = Math.Min(first, happened.Seconds);
                }
            }

            return first;
        }

        /// <summary>Every event of a kind before she is gone, its name's prefix as given.</summary>
        private static List<SinkTimeline.Event> BeforeGone(SinkTimeline timeline, SinkTimeline.EventKind kind, string prefix)
        {
            List<SinkTimeline.Event> found = new List<SinkTimeline.Event>();
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Seconds <= timeline.GoneAt && happened.Kind == kind
                    && happened.Name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    found.Add(happened);
                }
            }

            return found;
        }

        /// <summary>How high her highest cell corner stands over the sea at a kept step, in metres.</summary>
        private double Freeboard(SinkTimeline timeline, int frame)
        {
            double highest = double.NegativeInfinity;
            foreach (FloodCell cell in _structure.Cells)
            {
                for (int corner = 0; corner < 8; corner++)
                {
                    highest = Math.Max(
                        highest, Flooding.UpHeight(timeline, frame, Flooding.Corner(cell.Low, cell.High, corner)));
                }
            }

            return highest - timeline.Seas[frame];
        }
    }
}

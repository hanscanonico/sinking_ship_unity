using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The sinking's effects once her hull has parted (FxPieces): which piece of her a point, a
    /// cue, a ring or a bonus is on, and each read as that piece stands — the freighter on a
    /// seed that parts her —; and the planners at work on her pieces, where they stood down.
    /// </summary>
    public class FxPiecesTests
    {
        private static MatchSim Parted()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices { Ship = "freighter" }.WithSeed("11").Config(rules)!);
        }

        /// <summary>The first tick she stands in two pieces or more.</summary>
        private static int PartedTick(SinkSchedule schedule)
        {
            for (int tick = schedule.HitTick(); tick <= schedule.EndTick(); tick += Ticks.Rate)
            {
                if (schedule.PoseAt(tick).Standing.Length > 1)
                {
                    for (int back = tick; back > tick - Ticks.Rate; back--)
                    {
                        if (schedule.PoseAt(back - 1).Standing.Length < 2)
                        {
                            return back;
                        }
                    }

                    return tick;
                }
            }

            return -1;
        }

        [Test]
        public void WhileSheIsWholeEverythingIsOnTheWholeShip()
        {
            MatchSim sim = Parted();
            ShipPose pose = sim.Schedule.PoseAt(sim.Schedule.HitTick() + 1);
            Assume.That(SinkingFx.Whole(pose), Is.True);
            foreach (double x in new[] { -80.0, 0.0, 15.7, 80.0 })
            {
                Assert.That(FxPieces.At(sim.Schedule, pose, new Vec3(x, 0.0, 0.0)), Is.SameAs(pose), "the pose itself at x " + x);
            }

            FxCue cue = new FxCue(FxCue.Kind.Splash, 1, new Vec3(70.0, 0.0, 0.0)) { Seat = 2, On = 1 };
            Assert.That(FxPieces.Of(cue, pose, sim.Schedule, null), Is.EqualTo(0), "whatever a cue says");
        }

        [Test]
        public void OnceSheHasPartedEachPointIsOnThePieceItLiesAlong()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int parted = PartedTick(schedule);
            Assert.That(parted, Is.GreaterThan(0), "her seed parts her");
            ShipPose pose = schedule.PoseAt(parted + Ticks.Rate);
            Assert.That(SinkingFx.Whole(pose), Is.False);
            int[] standing = pose.Standing;
            int aft = standing[0];
            int fore = standing[standing.Length - 1];
            double cut = schedule.SpanOf(fore).X;
            Assert.That(FxPieces.Along(standing, schedule, -85.0), Is.EqualTo(aft), "her stern");
            Assert.That(FxPieces.Along(standing, schedule, 80.0), Is.EqualTo(fore), "her bow");
            Assert.That(FxPieces.Along(standing, schedule, cut - 0.01), Is.EqualTo(aft), "aft of the cut");
            Assert.That(FxPieces.Along(standing, schedule, cut), Is.EqualTo(fore), "at it");
            Assert.That(FxPieces.Along(standing, schedule, -1000.0), Is.EqualTo(aft), "past her ends, her end pieces");
            Assert.That(FxPieces.Along(standing, schedule, 1000.0), Is.EqualTo(fore));

            ShipPose atStern = FxPieces.At(schedule, pose, new Vec3(-60.0, 0.0, 0.0));
            ShipPose atBow = FxPieces.At(schedule, pose, new Vec3(60.0, 0.0, 0.0));
            Assert.That(atStern, Is.SameAs(pose.OfPiece(aft)), "her stern as her stern piece stands");
            Assert.That(atBow, Is.SameAs(pose.OfPiece(fore)), "her bow as her bow piece stands");
            Assert.That(atStern.Transform.Basis, Is.Not.EqualTo(atBow.Transform.Basis), "and the two stand apart");

            // Each stretch ends where the next begins, and together they are all of her.
            Vec2 first = FxPieces.Stretch(standing, schedule, 0);
            Vec2 last = FxPieces.Stretch(standing, schedule, standing.Length - 1);
            Assert.That(double.IsNegativeInfinity(first.X) && double.IsPositiveInfinity(last.Y), Is.True);
            Assert.That(first.Y, Is.EqualTo(FxPieces.Stretch(standing, schedule, 1).X));
        }

        [Test]
        public void ACuePlaysOnThePieceItNamesItsSeatsOrItsPoints()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            ShipPose pose = schedule.PoseAt(PartedTick(schedule) + Ticks.Rate);
            int[] standing = pose.Standing;
            int aft = standing[0];
            int fore = standing[standing.Length - 1];
            List<Dictionary<string, object>> seats = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { ["seat"] = 0, ["piece"] = aft },
                new Dictionary<string, object> { ["seat"] = 1, ["piece"] = fore },
            };
            FxCue bow = new FxCue(FxCue.Kind.Spray, 1, new Vec3(70.0, 0.0, 0.0));
            Assert.That(FxPieces.Of(bow, pose, schedule, seats), Is.EqualTo(fore), "by its point");
            FxCue splash = new FxCue(FxCue.Kind.Splash, 1, new Vec3(70.0, 0.0, 0.0)) { Seat = 0 };
            Assert.That(FxPieces.Of(splash, pose, schedule, seats), Is.EqualTo(aft), "by its seat's piece, wherever its point");
            FxCue named = new FxCue(FxCue.Kind.Wash, 1, new Vec3(-70.0, 0.0, 0.0)) { Seat = 0, On = fore };
            Assert.That(FxPieces.Of(named, pose, schedule, seats), Is.EqualTo(fore), "by the piece it names");
        }

        [Test]
        public void AnAreaIsCutToAStretch()
        {
            Rect2 deck = new Rect2(-66.0, -10.4, 140.0, 20.8);
            Assert.That(FxPieces.Cut(deck, new Vec2(double.NegativeInfinity, 15.7), out Rect2 aft), Is.True);
            Assert.That(aft.Position.X, Is.EqualTo(-66.0));
            Assert.That(aft.Size.X, Is.EqualTo(81.7).Within(1e-4));
            Assert.That(aft.Size.Y, Is.EqualTo(20.8).Within(1e-4));
            Assert.That(FxPieces.Cut(deck, new Vec2(15.7, double.PositiveInfinity), out Rect2 fore), Is.True);
            Assert.That(fore.Position.X + fore.Size.X, Is.EqualTo(74.0).Within(1e-4));
            Assert.That(FxPieces.Cut(deck, new Vec2(80.0, double.PositiveInfinity), out Rect2 _), Is.False, "none of it there");
        }

        /// <summary>The sea crossing her decks once she has parted: on each piece, along a stretch of a deck on it, as it stands — where the planner once stood down.</summary>
        [Test]
        public void TheSeaCrossesEachPiecesDecksAsItStands()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int parted = PartedTick(schedule);
            SeaPlanner planner = new SeaPlanner(sim.Config.Ship, schedule);
            List<FxCue> cues = new List<FxCue>();
            int washed = 0;
            for (int tick = parted + 1; tick <= schedule.EndTick() && tick < parted + (Ticks.Rate * 120); tick++)
            {
                cues.Clear();
                planner.Plan(new Dictionary<string, object> { ["tick"] = tick - 1 }, new Dictionary<string, object> { ["tick"] = tick }, new SimEvent[0], cues);
                ShipPose pose = schedule.PoseAt(tick);
                foreach (FxCue cue in cues)
                {
                    if (cue.What != FxCue.Kind.Wash)
                    {
                        continue;
                    }

                    washed++;
                    Assert.That(System.Array.IndexOf(pose.Standing, cue.On), Is.GreaterThanOrEqualTo(0), "on a piece standing at tick " + tick);
                    ShipPose piece = pose.OfPiece(cue.On);
                    Assert.That(piece.WorldHeight(cue.Position), Is.EqualTo(0.0).Within(0.02), "at the sea as its piece stands");
                    Assert.That(piece.WorldHeight(cue.End), Is.EqualTo(0.0).Within(0.02));
                    Vec2 stretch = FxPieces.Stretch(pose.Standing, schedule, System.Array.IndexOf(pose.Standing, cue.On));
                    Assert.That(cue.Position.X, Is.InRange(stretch.X - 1e-9, stretch.Y + 1e-9), "along its own stretch");
                }
            }

            Assert.That(washed, Is.GreaterThan(0), "the sea washes over her pieces' decks");
        }

        /// <summary>Her open decks soaked once she has parted: each patch as the piece it lies on stands.</summary>
        [Test]
        public void HerPiecesDecksAreSoakedAsTheyStand()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int parted = PartedTick(schedule);
            DeckWetness wetness = new DeckWetness(sim.Config.Ship, schedule);
            // Most of her pieces' decks are under the sea a minute after she parts and soaked
            // again every tick — some twenty million patches in all —, so each is checked by
            // hand and only the first that is not as its piece stands told: an NUnit assertion
            // each took the editor's Mono minutes.
            int soaked = 0;
            string? dry = null;
            for (int tick = parted; tick <= schedule.EndTick() && tick < parted + (Ticks.Rate * 60); tick++)
            {
                wetness.Step(tick);
                ShipPose pose = schedule.PoseAt(tick);
                foreach (DeckWetness.Deck deck in wetness.Decks)
                {
                    for (int i = 0; i < deck.Along; i++)
                    {
                        for (int j = 0; j < deck.Across; j++)
                        {
                            if (deck.WetAt[(i * deck.Across) + j] != tick)
                            {
                                continue;
                            }

                            soaked++;
                            Vec3 patch = DeckWetness.Patch(deck.Platform, deck.Along, deck.Across, i, j);
                            double over = FxPieces.At(schedule, pose, patch).WorldHeight(patch);
                            if (dry == null && !(over <= DeckWetness.Reach))
                            {
                                dry = deck.Platform.Name + " (" + i + ", " + j + ") at tick " + tick + " stands " + over + " m over the sea as its piece stands";
                            }
                        }
                    }
                }
            }

            Assert.That(soaked, Is.GreaterThan(0), "the sea soaks her pieces' decks");
            Assert.That(dry, Is.Null, "each patch soaked as its own piece stands");
        }

        /// <summary>A deck's wet picture over the stretch of it on a piece: the share of the picture that stretch is, along her.</summary>
        [Test]
        public void AWetDecksPictureIsCutToItsPiece()
        {
            Rect2 deck = new Rect2(-66.0, -10.4, 140.0, 20.8);
            WetDecks.Stretch(deck, new Vec2(double.NegativeInfinity, double.PositiveInfinity), out double middle, out double length, out Vector2 scale, out Vector2 bias);
            Assert.That(middle, Is.EqualTo(4.0).Within(1e-9));
            Assert.That(length, Is.EqualTo(140.0).Within(1e-9));
            Assert.That(scale, Is.EqualTo(Vector2.one));
            Assert.That(bias, Is.EqualTo(Vector2.zero));
            WetDecks.Stretch(deck, new Vec2(4.0, double.PositiveInfinity), out middle, out length, out scale, out bias);
            Assert.That(middle, Is.EqualTo(39.0).Within(1e-9), "the fore half's middle");
            Assert.That(length, Is.EqualTo(70.0).Within(1e-9));
            Assert.That(scale.x, Is.EqualTo(1f));
            Assert.That(scale.y, Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(bias.y, Is.EqualTo(0.5f).Within(1e-6), "the picture's fore half");
        }

        /// <summary>A ring or a bonus hangs under the piece its point lies along — never under none, between two torn ends, where it was left on the piece it hung from.</summary>
        [Test]
        public void ALooseThingIsOnThePieceItsPointLiesAlong()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int parted = PartedTick(schedule);
            // Her seed must part her: whole, her span runs without end and the steps below never would.
            Assert.That(parted, Is.GreaterThan(0), "her seed parts her");
            ShipPose pose = schedule.PoseAt(parted + Ticks.Rate);
            int[] standing = pose.Standing;
            double cut = schedule.SpanOf(standing[standing.Length - 1]).X;
            Assert.That(double.IsInfinity(cut), Is.False, "her last piece's span ends");
            for (double x = cut - 3.0; x <= cut + 3.0; x += 0.25)
            {
                int piece = FxPieces.Along(standing, schedule, x);
                Assert.That(System.Array.IndexOf(standing, piece), Is.GreaterThanOrEqualTo(0), "a piece standing at x " + x);
            }
        }

        /// <summary>
        /// Loose gear sliding once she has parted: on each piece standing, down a stretch of a
        /// deck on it still out of the sea as that piece stands — a lurch toward her low side,
        /// the plunge down that piece's own slope —, where the planner once stood down.
        /// </summary>
        [Test]
        public void GearSlidesDownEachPiecesDecksAsItStands()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int tick = PartedTick(schedule) + Ticks.Rate;
            ShipPose pose = schedule.PoseAt(tick);
            Assume.That(SinkingFx.Whole(pose), Is.False);
            CollapsePlanner planner = new CollapsePlanner(sim.Config.Ship, schedule, new SeaPlanner(sim.Config.Ship, schedule));
            foreach (SimEvent.EventKind kind in new[] { SimEvent.EventKind.ShipLurched, SimEvent.EventKind.PlungeBegan })
            {
                List<FxCue> cues = new List<FxCue>();
                planner.Plan(tick - 1, tick, new List<SimEvent> { new SimEvent(kind, tick, -1) { HeelDeg = 15.0 } }, cues);
                List<FxCue> slides = cues.FindAll(cue => cue.What == FxCue.Kind.Slide);
                Assert.That(slides, Is.Not.Empty, kind + ": loose gear slides on her pieces");
                HashSet<int> on = new HashSet<int>();
                foreach (FxCue slide in slides)
                {
                    int place = System.Array.IndexOf(pose.Standing, slide.On);
                    Assert.That(place, Is.GreaterThanOrEqualTo(0), "on a piece standing");
                    on.Add(slide.On);
                    Vec2 stretch = FxPieces.Stretch(pose.Standing, schedule, place);
                    Assert.That(slide.Position.X - slide.End.X, Is.GreaterThanOrEqualTo(stretch.X - 1e-9), "within its piece's stretch");
                    Assert.That(slide.Position.X + slide.End.X, Is.LessThanOrEqualTo(stretch.Y + 1e-9), "within its piece's stretch");
                    ShipPose piece = pose.OfPiece(slide.On);
                    double highest = double.NegativeInfinity;
                    foreach (Vec2 corner in new[] { new Vec2(1.0, 1.0), new Vec2(1.0, -1.0), new Vec2(-1.0, 1.0), new Vec2(-1.0, -1.0) })
                    {
                        highest = System.Math.Max(highest, piece.WorldHeight(slide.Position + new Vec3(slide.End.X * corner.X, 0.0, slide.End.Z * corner.Y)));
                    }

                    Assert.That(highest, Is.GreaterThanOrEqualTo(CollapsePlanner.SlideDry), "out of the sea as its piece stands");
                    if (kind == SimEvent.EventKind.PlungeBegan)
                    {
                        Vec3 downhill = CollapsePlanner.Downhill(piece);
                        Assert.That((slide.Toward - downhill).Length(), Is.LessThan(1e-9), "down its own piece's slope");
                    }
                    else
                    {
                        Assert.That(slide.Toward.Z, Is.EqualTo(1.0), "a starboard lurch puts starboard down");
                    }
                }
            }
        }

        /// <summary>A deck giving way once she has parted still bursts and rains its wreckage, as the planner did only while she was whole.</summary>
        [Test]
        public void ADeckGivesWayOnHerPieces()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            int tick = PartedTick(schedule) + Ticks.Rate;
            Assume.That(SinkingFx.Whole(schedule.PoseAt(tick)), Is.False);
            CollapsePlanner planner = new CollapsePlanner(sim.Config.Ship, schedule, new SeaPlanner(sim.Config.Ship, schedule));
            string deck = sim.Config.Ship.Platforms[sim.Config.Ship.Platforms.Count - 1].Name;
            List<FxCue> cues = new List<FxCue>();
            planner.Plan(tick - 1, tick, new List<SimEvent> { new SimEvent(SimEvent.EventKind.PlatformCollapsed, tick, -1) { Platform = deck } }, cues);
            foreach (FxCue.Kind kind in new[] { FxCue.Kind.Cloud, FxCue.Kind.Splinters, FxCue.Kind.Chunks, FxCue.Kind.Planks })
            {
                Assert.That(cues.FindAll(cue => cue.What == kind), Is.Not.Empty, kind + " from " + deck);
            }
        }

        /// <summary>
        /// The sea coming in through the gash once she has parted: each stretch of it read as
        /// the piece it lies along stands — its room that piece's own cell, by name, at that
        /// piece's level — and played on that piece. On this seed her gash lies deep and full
        /// by the time she parts, so the sea comes in unseen; what is told is on its piece.
        /// </summary>
        [Test]
        public void TheSeaComesInThroughTheGashOnEachPiece()
        {
            MatchSim sim = Parted();
            SinkSchedule schedule = sim.Schedule;
            ShipLayout layout = sim.Config.Ship;
            int parted = PartedTick(schedule);
            ShipPose pose = schedule.PoseAt(parted + Ticks.Rate);
            foreach (ShipOpening opening in schedule.Damage()!.Openings)
            {
                int piece = FxPieces.Along(pose.Standing, schedule, opening.Centre.X);
                ShipStructure cells = schedule.StructureOf(piece);
                Assert.That(pose.OfPiece(piece).Levels.Length, Is.EqualTo(cells.Cells.Count), "its piece's levels are its piece's cells'");
                Assert.That(cells.CellNamed(opening.Joins[0]), Is.GreaterThanOrEqualTo(0), "the room it opens is on its piece");
            }

            GashPlanner planner = new GashPlanner(schedule, layout.Structure, layout);
            List<FxCue> cues = new List<FxCue>();
            planner.Breach(schedule.HitTick(), schedule.HitTick() + 1, schedule.PoseAt(schedule.HitTick() + 1), cues);
            for (int tick = parted + 1; tick <= schedule.EndTick() && tick < parted + (Ticks.Rate * 60); tick++)
            {
                cues.Clear();
                ShipPose now = schedule.PoseAt(tick);
                planner.Breach(tick - 1, tick, now, cues);
                foreach (FxCue cue in cues)
                {
                    if (cue.What == FxCue.Kind.Jet || cue.What == FxCue.Kind.Boil)
                    {
                        ShipOpening opening = schedule.Damage()!.Openings[cue.Source];
                        Assert.That(cue.On, Is.EqualTo(FxPieces.Along(now.Standing, schedule, opening.Centre.X)), "on the piece its stretch lies along");
                    }
                }
            }
        }
    }
}

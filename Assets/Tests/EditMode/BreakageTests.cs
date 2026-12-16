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
    /// What breaks leaves drawn (the Godot game's test_railing_remains and test_deck_wreck): a
    /// broken railing span's remains (RailingRemains), and a collapsing deck in pieces
    /// (DeckWreck).
    /// </summary>
    public class BreakageTests
    {
        private static MatchSim Sim(string ship, string seed)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices { Ship = ship }.WithSeed(seed).Config(rules)!);
        }

        private static List<Vec3> Corners(MeshBuilder mesh)
        {
            List<Vec3> corners = new List<Vec3>();
            foreach (Vector3 point in mesh.ToMesh("drawn").vertices)
            {
                corners.Add(Axes.ToSim(point));
            }

            return corners;
        }

        /// <summary>A span's end hangs on its post while a span beside it stands, and snaps off once that one has gone too.</summary>
        [Test]
        public void ARailingEndIsHeldOnlyWhileTheSpanBesideItStands()
        {
            ShipLayout layout = Sim("steamer", "1701").Config.Ship;
            int found = 0;
            for (int index = 0; index < layout.Railings.Count; index++)
            {
                for (int other = 0; other < layout.Railings.Count; other++)
                {
                    ShipRailing beside = layout.Railings[other];
                    if (other == index || beside.Platform != layout.Railings[index].Platform || !(beside.To == layout.Railings[index].From || beside.From == layout.Railings[index].From))
                    {
                        continue;
                    }

                    found++;
                    Assert.That(RailingRemains.Held(layout, index, new HashSet<int> { index }) & 1, Is.EqualTo(1), "held on the post it shares");
                    HashSet<int> both = new HashSet<int> { index };
                    for (int each = 0; each < layout.Railings.Count; each++)
                    {
                        ShipRailing railing = layout.Railings[each];
                        if (railing.From == layout.Railings[index].From || railing.To == layout.Railings[index].From)
                        {
                            both.Add(each);
                        }
                    }

                    Assert.That(RailingRemains.Held(layout, index, both) & 1, Is.EqualTo(0), "snapped once every span there has gone");
                }
            }

            Assert.That(found, Is.GreaterThan(0), "the steamer has spans sharing posts");
        }

        /// <summary>No span's remains reach further into the gap than a stub and its torn shreds, nor stand inboard of its line: nothing seems to bar the way the rules leave open.</summary>
        [Test]
        public void ARailingsRemainsKeepOutOfTheGap()
        {
            ShipLayout layout = Sim("steamer", "1701").Config.Ship;
            for (int index = 0; index < layout.Railings.Count; index++)
            {
                foreach (int held in new[] { 0, 3 })
                {
                    ShipRailing railing = layout.Railings[index];
                    MeshBuilder mesh = new MeshBuilder(ShipDrawing.Paints);
                    RailingRemains.Draw(mesh, layout, index, held, 1.0);
                    Vec2 span = railing.To - railing.From;
                    double length = span.Length();
                    Vec2 along = span / length;
                    Vec2 outward = RailingRemains.Outward(layout, railing);
                    double reach = RailingRemains.Reach(railing) + RailingRemains.Shred + 0.05;
                    double deck = layout.Platforms[railing.Platform].Height;
                    foreach (Vec3 corner in Corners(mesh))
                    {
                        Vec2 flat = new Vec2(corner.X, corner.Z) - railing.From;
                        double at = flat.Dot(along);
                        Assert.That(at <= reach || at >= length - reach, Is.True, "railing " + index + " reaches " + at + " into its " + length + " m span");
                        Assert.That(flat.Dot(outward), Is.GreaterThan(-0.06), "railing " + index + " stands inboard");
                        Assert.That(corner.Y, Is.LessThan(deck + 1.05), "railing " + index + " stands over a railing's height");
                    }
                }
            }
        }

        /// <summary>A broken span leaves its remains in the railings' mesh where its rails were.</summary>
        [Test]
        public void ABrokenSpanLeavesRemains()
        {
            ShipLayout layout = Sim("steamer", "1701").Config.Ship;
            MeshBuilder whole = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Railings(whole, layout, 1.0, new HashSet<int>());
            MeshBuilder broken = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Railings(broken, layout, 1.0, new HashSet<int> { 0 });
            Assert.That(broken.ToMesh("broken").vertexCount, Is.Not.EqualTo(whole.ToMesh("whole").vertexCount), "the span's rails are gone");
            MeshBuilder only = new MeshBuilder(ShipDrawing.Paints);
            RailingRemains.Draw(only, layout, 0, RailingRemains.Held(layout, 0, new HashSet<int> { 0 }), 1.0);
            Assert.That(only.IsEmpty(), Is.False, "and something of it is left");
        }

        /// <summary>
        /// Her railings in bins along her (RailingBins): every span in the bin of its middle, the
        /// bins in order along her; a span broken has only its bin built again, drawn as what it
        /// leaves; a deck collapsed takes its railing with it.
        /// </summary>
        [Test]
        public void OnlyTheBinOfASpanDrawnOtherwiseIsBuiltAgain()
        {
            MatchSim sim = Sim("steamer", "1701");
            ShipLayout layout = sim.Config.Ship;
            RailingBins bins = new RailingBins(layout);
            Assert.That(bins.Count, Is.GreaterThan(1), "her length in more than one bin");
            double last = double.NegativeInfinity;
            for (int bin = 0; bin < bins.Count; bin++)
            {
                double first = double.PositiveInfinity;
                foreach (int span in bins.Spans(bin))
                {
                    Assert.That(bins.BinOf(span), Is.EqualTo(bin));
                    ShipRailing railing = layout.Railings[span];
                    double middle = (railing.From.X + railing.To.X) * 0.5;
                    first = System.Math.Min(first, middle);
                    Assert.That(System.Math.Floor(middle / RailingBins.Length), Is.EqualTo(System.Math.Floor(first / RailingBins.Length)), "one stretch of her a bin");
                }

                Assert.That(first, Is.GreaterThan(last), "the bins in order along her");
                last = first;
            }

            // Drawn the first time, every bin; again as it was, none.
            HashSet<int> none = new HashSet<int>();
            Assert.That(bins.Due(bins.Wanted(none, none)).Count, Is.EqualTo(bins.Count));
            Assert.That(bins.Due(bins.Wanted(none, none)), Is.Empty);

            // A span broken: only its bin, and the span drawn as what it leaves.
            HashSet<int> gone = new HashSet<int> { 0 };
            Assert.That(bins.Due(bins.Wanted(gone, none)), Is.EqualTo(new[] { bins.BinOf(0) }));
            Assert.That(bins.Drawn(0), Is.EqualTo(RailingRemains.Held(layout, 0, gone)));
            MeshBuilder remains = new MeshBuilder(ShipDrawing.Paints);
            RailingRemains.Draw(remains, layout, 0, bins.Drawn(0), 1.0);
            MeshBuilder bin0 = new MeshBuilder(ShipDrawing.Paints);
            bins.Draw(bin0, bins.BinOf(0), 1.0);
            MeshBuilder rest = new MeshBuilder(ShipDrawing.Paints);
            foreach (int span in bins.Spans(bins.BinOf(0)))
            {
                if (span != 0)
                {
                    ShipDrawing.Railing(rest, layout, span, 1.0);
                }
            }

            Assert.That(
                bin0.ToMesh("bin").vertexCount,
                Is.EqualTo(rest.ToMesh("rest").vertexCount + remains.ToMesh("remains").vertexCount),
                "the bin's other spans standing, and the remains of the one gone");

            // Its deck collapsed: the bins of every span on it, the span drawn not at all.
            int platform = layout.Railings[0].Platform;
            HashSet<int> collapsed = new HashSet<int> { platform };
            SortedSet<int> onIt = new SortedSet<int>();
            for (int span = 0; span < layout.Railings.Count; span++)
            {
                if (layout.Railings[span].Platform == platform)
                {
                    onIt.Add(bins.BinOf(span));
                }
            }

            Assert.That(bins.Due(bins.Wanted(gone, collapsed)), Is.EqualTo(new List<int>(onIt)));
            Assert.That(bins.Drawn(0), Is.EqualTo(RailingBins.Off));
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            pose.Collapsed.Add(layout.Platforms[platform].Name);
            Assert.That(RailingBins.CollapsedIn(layout, pose), Does.Contain(platform));
        }

        private static IEnumerable<(ShipLayout Layout, ShipPlatform Platform)> Collapsing(string ship, string seed)
        {
            MatchSim sim = Sim(ship, seed);
            foreach (ShipPlatform platform in DrawnApart.Of(sim.Config.Ship, sim.Schedule).Collapses.Keys)
            {
                yield return (sim.Config.Ship, platform);
            }
        }

        /// <summary>The shards and the rim between them cover the deck once, and no more: the shards are its inside cut on jagged lines.</summary>
        [Test]
        public void TheShardsTileTheDecksInside()
        {
            int decks = 0;
            foreach ((ShipLayout _, ShipPlatform platform) in Collapsing("steamer", "2"))
            {
                DeckWreck wreck = new DeckWreck(platform);
                if (!wreck.Breaks)
                {
                    continue;
                }

                decks++;
                Assert.That(wreck.Outlines, Has.Count.EqualTo(3), "after, forward port and forward starboard");
                double area = 0.0;
                foreach (List<Vec2> outline in wreck.Outlines)
                {
                    foreach ((int a, int b, int c) in DeckWreck.Triangulate(outline))
                    {
                        area += System.Math.Abs((outline[b] - outline[a]).Cross(outline[c] - outline[a])) * 0.5;
                    }
                }

                Rect2 whole = platform.Area;
                double inner = (whole.Size.X - (2.0 * DeckWreck.Rim)) * (whole.Size.Y - (2.0 * (DeckWreck.Rim + DeckWreck.Gap)));
                Assert.That(area, Is.EqualTo(inner).Within(inner * 0.001), platform.Name + "'s shards cover its inside");
            }

            Assert.That(decks, Is.GreaterThan(0), "the steamer has a deck that breaks up");
        }

        /// <summary>Wherever a shard comes to rest it lies within a plank and a little of the floor beneath, inside the deck's own area: wreckage on the floor, never through it.</summary>
        [Test]
        public void TheShardsLandOnTheFloorBeneath()
        {
            foreach (string seed in new[] { "2", "42" })
            {
                foreach ((ShipLayout layout, ShipPlatform platform) in Collapsing("steamer", seed))
                {
                    DeckWreck wreck = new DeckWreck(platform);
                    double floor = StructureView.FloorBeneath(layout, platform);
                    Transform3D down = StructureView.Wrecked(platform, floor, 1.0);
                    for (int index = 0; index < wreck.Outlines.Count; index++)
                    {
                        Transform3D rest = down * wreck.Rests[index];
                        foreach (Vec2 point in wreck.Outlines[index])
                        {
                            foreach (double height in new[] { platform.Height, platform.Height - DeckWreck.Plank })
                            {
                                Vec3 lies = rest * new Vec3(point.X, height, point.Y);
                                string named = "the steamer's (" + seed + ") " + platform.Name + " shard " + index;
                                Assert.That(lies.Y, Is.GreaterThan(floor - 0.01), named + " sinks through the floor");
                                Assert.That(lies.Y, Is.LessThan(floor + 0.35), named + " stands off the floor");
                                Assert.That(platform.Area.Grow(0.05).HasPoint(new Vec2(lies.X, lies.Z)), Is.True, named + " lies outside its room");
                            }
                        }
                    }
                }
            }
        }

        /// <summary>The shards hold together till halfway down, then come apart to lie where they rest.</summary>
        [Test]
        public void TheShardsComeApartFromHalfwayDown()
        {
            Assert.That(DeckWreck.Apart(0.0), Is.EqualTo(0.0));
            Assert.That(DeckWreck.Apart(DeckWreck.BreakAt), Is.EqualTo(0.0));
            Assert.That(DeckWreck.Apart(0.75), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(DeckWreck.Apart(1.0), Is.EqualTo(1.0));
        }

        /// <summary>The torn ends left on the walls lie under the deck's height, which the rules no longer have, and jut no further than over its room.</summary>
        [Test]
        public void TheTornEndsStayUnderTheDeck()
        {
            foreach ((ShipLayout _, ShipPlatform platform) in Collapsing("steamer", "2"))
            {
                DeckWreck wreck = new DeckWreck(platform);
                if (!wreck.Breaks)
                {
                    continue;
                }

                MeshBuilder torn = new MeshBuilder(ShipDrawing.Paints);
                wreck.DrawTorn(torn);
                Assert.That(torn.IsEmpty(), Is.False, platform.Name + " leaves torn ends");
                foreach (Vec3 corner in Corners(torn))
                {
                    Assert.That(corner.Y, Is.LessThan(platform.Height - DeckWreck.Plank + 0.05), platform.Name + "'s torn end stands where the deck was");
                    Assert.That(platform.Area.Grow(DeckWreck.Rim + 0.05).HasPoint(new Vec2(corner.X, corner.Z)), Is.True, platform.Name + "'s torn end juts out of its room");
                }
            }
        }
    }
}

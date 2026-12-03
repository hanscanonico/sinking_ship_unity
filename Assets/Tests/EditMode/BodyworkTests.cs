using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A large ship's body is shared out between workers in runs (BodyRun), each drawn into
    /// builders of its own and appended in turn (Bodywork): the faces one builder draws, in the
    /// same order, to the bit — most of a Titanic's load was her body on one worker (#312).
    /// </summary>
    public class BodyworkTests
    {
        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        /// <summary>Her body in many small runs on workers against one builder's, with her stairs, boats and ventilators drawn or left to their models.</summary>
        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        public void ItsRunsOnWorkersDrawWhatOneBuilderDraws(bool stairs, bool boats, bool vents)
        {
            ShipLayout layout = Ship("small_titanic");
            List<BodyRun> runs = BodyRun.Of(layout, 100, 300);
            Assert.That(runs.Count, Is.GreaterThan(6), "her body shared out in runs");
            Bodywork shared = Bodywork.Of(layout, null, stairs, boats, vents, null, runs);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder unsea = new MeshBuilder(1);
            ShipDrawing.Body(layout, open, indoor, unsea, null, stairs, boats, vents);
            Assert.That(open.IsEmpty() || indoor.IsEmpty(), Is.False, "a body drawn");
            Assert.That(shared.Open.Digest(), Is.EqualTo(open.Digest()), "out of doors");
            Assert.That(shared.Indoor.Digest(), Is.EqualTo(indoor.Digest()), "indoors");
            Assert.That(shared.Unsea.Digest(), Is.EqualTo(unsea.Digest()), "the sea's excluder");
        }

        /// <summary>Her runs hold every deck and every blocker of hers once, in her layout's order, her beams and her hull once each, in Body's order.</summary>
        [Test]
        public void HerRunsHoldEverythingOnceInOrder()
        {
            ShipLayout layout = Ship("titanic");
            List<BodyRun> runs = BodyRun.Of(layout);
            Assert.That(runs.Count, Is.GreaterThan(4), "the Titanic shared out");
            int decks = 0;
            int blockers = 0;
            int beams = 0;
            int hulls = 0;
            int stage = 0;
            foreach (BodyRun run in runs)
            {
                int from = run.PlatformsFrom;
                int to = System.Math.Min(run.PlatformsTo, layout.Platforms.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(decks), "her decks in order");
                    Assert.That(stage, Is.EqualTo(0), "her decks first");
                    decks = to;
                }

                if (run.Beams)
                {
                    Assert.That(stage, Is.LessThanOrEqualTo(1), "her beams after her decks");
                    stage = 1;
                    beams++;
                }

                from = run.BlockersFrom;
                to = System.Math.Min(run.BlockersTo, layout.Blockers.Count);
                if (to > from)
                {
                    Assert.That(from, Is.EqualTo(blockers), "her blockers in order");
                    Assert.That(stage, Is.LessThanOrEqualTo(2), "her blockers after her beams");
                    stage = 2;
                    blockers = to;
                }

                if (run.Hull)
                {
                    stage = 3;
                    hulls++;
                }
            }

            Assert.That(decks, Is.EqualTo(layout.Platforms.Count), "every deck");
            Assert.That(blockers, Is.EqualTo(layout.Blockers.Count), "every blocker");
            Assert.That(beams, Is.EqualTo(1), "her beams once");
            Assert.That(hulls, Is.EqualTo(1), "her hull once");
        }

        /// <summary>A ship of a few hundred blockers is drawn whole, on one worker.</summary>
        [Test]
        public void ASmallShipIsDrawnWhole()
        {
            List<BodyRun> runs = BodyRun.Of(Ship("steamer"));
            Assert.That(runs.Count, Is.EqualTo(1));
            Assert.That(runs[0], Is.SameAs(BodyRun.Whole));
        }
    }
}

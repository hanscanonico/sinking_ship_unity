using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What she is anchored and moored by (EndDeck, MooringFittings), held to her data: a
    /// pair of bitts either side at each end of every ship of hers with open ends, each on
    /// the deck under a step, outdoors and bare; the Titanic's cable led from each cable
    /// holder forward to its hawse pipe, its fathoms end to end along it; and each part's
    /// model inside the box it is placed by.
    /// </summary>
    public class MooringTests
    {
        private const float Tolerance = 0.02f;

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static int Count(List<MooringFittings.Placed> placed, string part)
        {
            return placed.FindAll(piece => piece.Part == part).Count;
        }

        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("freighter")]
        [TestCase("tug")]
        [TestCase("ferry")]
        [TestCase("barque")]
        [TestCase("titanic")]
        public void BittsStandEitherSideAtEachEndOnBareDeck(string ship)
        {
            ShipLayout layout = Ship(ship);
            List<MooringFittings.Placed> placed = MooringFittings.Placements(layout);
            int bitts = Count(placed, MooringFittings.Bitts);
            Debug.Log(ship + ": " + bitts + " bitts, " + Count(placed, MooringFittings.Coil) + " coils, "
                + Count(placed, MooringFittings.Pipe) + " deck pipes, " + Count(placed, MooringFittings.Chain) + " fathoms of cable");
            Assert.That(bitts, Is.GreaterThanOrEqualTo(2), ship + ": no bitts");
            for (int index = 0; index < placed.Count; index++)
            {
                MooringFittings.Placed piece = placed[index];
                if (piece.Part != MooringFittings.Bitts && piece.Part != MooringFittings.Coil)
                {
                    continue;
                }

                for (int other = 0; other < index; other++)
                {
                    if (placed[other].Part == MooringFittings.Bitts || placed[other].Part == MooringFittings.Coil)
                    {
                        Assert.That(placed[other].Footprint.Intersects(piece.Footprint), Is.False, ship + ": two pieces at " + piece.Footprint.GetCenter());
                    }
                }

                // On the deck it was placed on, nothing of hers standing there.
                Vector3 foot = piece.Place.MultiplyPoint3x4(Vector3.zero);
                Assert.That(foot.y, Is.EqualTo((float)piece.Height).Within(1e-4f));
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    bool over = blocker.Top > piece.Height + EndDeck.Sliver && blocker.Bottom < piece.Height + piece.Tall;
                    if (over && blocker.Shape == ShipBlocker.BlockerShape.Box)
                    {
                        Assert.That(blocker.Area.Grow(-EndDeck.Sliver).Intersects(piece.Footprint), Is.False, ship + ": " + piece.Part + " in a blocker at " + piece.Footprint.GetCenter());
                    }
                }
            }
        }

        [Test]
        public void TheTitanicsCableIsLedFromEachCableHolderToItsHawse()
        {
            ShipLayout layout = Ship("titanic");
            List<MooringFittings.Placed> placed = MooringFittings.Placements(layout);
            List<ShipBlocker> holders = layout.Blockers.FindAll(blocker => blocker.Name == MooringFittings.CableHolder);
            Assert.That(holders.Count, Is.EqualTo(2));
            Assert.That(Count(placed, MooringFittings.Pipe), Is.EqualTo(2), "a hawse pipe to each holder, no spurling pipe");
            foreach (ShipBlocker holder in holders)
            {
                double line = holder.Area.GetCenter().Y;
                double face = holder.Area.End.X;
                MooringFittings.Placed? pipe = placed.Find(piece => piece.Part == MooringFittings.Pipe && System.Math.Abs(piece.Footprint.GetCenter().Y - line) < 1e-6);
                Assert.That(pipe, Is.Not.Null, "no hawse pipe on the line of the holder at " + line);
                double hawse = pipe!.Footprint.GetCenter().X;
                Assert.That(hawse, Is.GreaterThan(face), "the hawse pipe aft of its holder");

                // Its fathoms lie end to end from the pipe aft to the holder's face, along her, on the deck.
                double length = 0.0;
                foreach (MooringFittings.Placed fathom in placed.FindAll(piece => piece.Part == MooringFittings.Chain && System.Math.Abs(piece.Footprint.GetCenter().Y - line) < 0.1))
                {
                    Vector3 from = fathom.Place.MultiplyPoint3x4(Vector3.zero);
                    Vector3 to = fathom.Place.MultiplyPoint3x4(new Vector3((float)MooringFittings.Fathom, 0f, 0f));
                    Vec3 start = Axes.ToSim(from);
                    Vec3 end = Axes.ToSim(to);
                    Assert.That(end.X, Is.LessThan(start.X), "a fathom laid forward, not aft from its hawse");
                    Assert.That(start.Z, Is.EqualTo(line).Within(Tolerance));
                    Assert.That(start.X, Is.GreaterThanOrEqualTo(face - Tolerance).And.LessThanOrEqualTo(hawse + Tolerance));
                    length += start.X - end.X;
                }

                Assert.That(length, Is.EqualTo(hawse - face).Within(Tolerance), "the cable short of its run");
            }
        }

        [Test]
        public void EachPartLiesInsideItsBox()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Assert.That(MooringFittings.Has(kit), Is.True, "the kit has no mooring gear: make scene");
            foreach (MooringFittings.Placed placed in MooringFittings.Placements(Ship("steamer")))
            {
                foreach (ModelKit.Piece mesh in kit!.Part(placed.Part))
                {
                    foreach (Vector3 point in mesh.Points)
                    {
                        Vec3 at = Axes.ToSim(placed.Place.MultiplyPoint3x4(point));
                        string named = placed.Part + " at " + placed.Footprint.GetCenter();
                        Assert.That(at.X, Is.InRange(placed.Footprint.Position.X - Tolerance, placed.Footprint.End.X + Tolerance), named);
                        Assert.That(at.Z, Is.InRange(placed.Footprint.Position.Y - Tolerance, placed.Footprint.End.Y + Tolerance), named);
                        Assert.That(at.Y, Is.InRange(placed.Height - Tolerance, placed.Height + placed.Tall + Tolerance), named);
                    }
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A deckhouse's outside (HouseTrim, #26): its walls that look onto the open air from a
    /// room are trimmed — the steamer's house was a plain white box —, a face that looks into
    /// a room never is, and no butt strap crosses a port light her data sets in its face.
    /// </summary>
    public class HouseTrimTests
    {
        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, name);
            return layout!;
        }

        [TestCase("steamer")]
        [TestCase("trawler")]
        [TestCase("titanic")]
        public void HerHouseIsTrimmedOnTheOutsideOnly(string ship)
        {
            ShipLayout layout = Ship(ship);
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(layout)!;
            int faces = 0;
            int straps = 0;
            foreach (ShipBlocker wall in layout.Blockers)
            {
                foreach (HouseTrim.Face face in HouseTrim.Faces(wall, indoors))
                {
                    faces++;
                    double middle = (face.From + face.To) * 0.5;
                    double height = (wall.Bottom + wall.Top) * 0.5;
                    double out_ = face.Plane + (face.Side * HouseTrim.Probe);
                    Vector3 before = face.AlongX ? Axes.Point(middle, height, out_) : Axes.Point(out_, height, middle);
                    Assert.That(indoors(before), Is.False, ship + ": trim on a face looking into a room");

                    List<double> ports = HouseTrim.PortsIn(face, layout.Structure);
                    foreach (double at in HouseTrim.Straps(face, ports))
                    {
                        straps++;
                        Assert.That(at, Is.InRange(face.From, face.To));
                        foreach (double port in ports)
                        {
                            Assert.That(Math.Abs(port - at), Is.GreaterThan(HouseTrim.StrapClear), ship + ": a strap across a port light");
                        }
                    }
                }
            }

            Assert.That(faces, Is.GreaterThan(3), ship + "'s house was a plain box");
            Assert.That(straps, Is.GreaterThan(0), ship + "'s plating has no straps");
        }

        [Test]
        public void NothingIsTrimmedWithoutRooms()
        {
            ShipLayout layout = Ship("steamer");
            foreach (ShipBlocker wall in layout.Blockers)
            {
                Assert.That(HouseTrim.Faces(wall, null), Is.Empty);
            }
        }
    }
}

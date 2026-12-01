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
    /// Her machinery spaces (Machinery, MachineryFittings), held to her data: each ship's
    /// machinery is what it should be, every part that dresses a box is drawn inside it, on its
    /// foot and up to its top, an engine fills its box, a boiler is fired from its aisles, and
    /// what hangs on a wall stands no deeper off it than a wall fitting.
    /// </summary>
    public class MachineryTests
    {
        private const float Tolerance = 0.02f;

        /// <summary>How far off its wall a fitting may stand (FurnishingCheck.TOLERANCE), and a pipe over a head's height.</summary>
        private const float WallFitting = 0.21f;

        private static ShipLayout Ship(string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout? layout = new Fleet(Path.Combine(root, "Data")).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Assert.That(MachineryFittings.Has(kit), Is.True, "the kit has no machinery: make scene");
            return kit!;
        }

        private static Bounds BoxOf(ShipBlocker blocker)
        {
            Bounds box = new Bounds(Axes.Point(blocker.Area.Position.X, blocker.Bottom, blocker.Area.Position.Y), Vector3.zero);
            box.Encapsulate(Axes.Point(blocker.Area.End.X, blocker.Top, blocker.Area.End.Y));
            return box;
        }

        private static Bounds Drawn(ModelKit kit, MachineryFittings.Placed placed)
        {
            IReadOnlyList<ModelKit.Piece> meshes = kit.Part(placed.Part);
            Assert.That(meshes, Is.Not.Empty, "no part " + placed.Part);
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in meshes)
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = placed.Place.MultiplyPoint3x4(point);
                    if (drawn == null)
                    {
                        drawn = new Bounds(at, Vector3.zero);
                    }
                    else
                    {
                        Bounds grown = drawn.Value;
                        grown.Encapsulate(at);
                        drawn = grown;
                    }
                }
            }

            return drawn!.Value;
        }

        [TestCase("steamer")]
        [TestCase("ferry")]
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("freighter")]
        [TestCase("barque")]
        [TestCase("titanic")]
        public void EveryPartStandsInsideTheBoxItDresses(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            Dictionary<ShipBlocker, Bounds> drawn = new Dictionary<ShipBlocker, Bounds>();
            int parts = 0;
            foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
            {
                if (placed.Blocker == null)
                {
                    continue;
                }

                parts++;
                Bounds part = Drawn(kit, placed);
                Bounds box = BoxOf(placed.Blocker);
                box.Expand(Tolerance * 2f);
                Assert.That(box.Contains(part.min) && box.Contains(part.max), Is.True, ship + ": " + placed.Part + " " + part + " outside its box " + box);
                if (drawn.TryGetValue(placed.Blocker, out Bounds all))
                {
                    all.Encapsulate(part);
                    drawn[placed.Blocker] = all;
                }
                else
                {
                    drawn[placed.Blocker] = part;
                }
            }

            Assert.That(parts, Is.GreaterThan(0), ship + " has no machinery drawn");
            foreach (KeyValuePair<ShipBlocker, Bounds> each in drawn)
            {
                Bounds box = BoxOf(each.Key);
                Assert.That(each.Value.min.y, Is.EqualTo(box.min.y).Within(Tolerance), ship + ": machinery not on its box's foot");
                Assert.That(each.Value.max.y, Is.EqualTo(box.max.y).Within(Tolerance * 3f), ship + ": machinery not up to its box's top");
            }
        }

        [TestCase("steamer")]
        [TestCase("freighter")]
        [TestCase("titanic")]
        public void NoMachineryIsDrawnOutThroughHerShell(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            HullShape shell = new HullShape(layout.Structure!);
            Fittings fittings = new Fittings(kit, layout);
            MachineryFittings.Dress(fittings);
            GameObject holder = new GameObject("machinery");
            try
            {
                fittings.Into(holder.transform);
                int points = 0;
                foreach (MeshFilter drawn in holder.GetComponentsInChildren<MeshFilter>(true))
                {
                    foreach (Vector3 point in drawn.sharedMesh.vertices)
                    {
                        points++;
                        if (double.IsNaN(shell.Keel(point.z)))
                        {
                            continue;
                        }

                        Assert.That(ShipDrawing.Within(shell, point, ShipDrawing.ShellInset - Tolerance), Is.True, ship + ": machinery drawn out through her shell at " + point);
                    }
                }

                Assert.That(points, Is.GreaterThan(0), ship + " has no machinery drawn");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void AnEngineFillsItsBoxInBaysAlongIt()
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship("titanic");
            int engines = 0;
            Dictionary<ShipBlocker, Bounds> drawn = new Dictionary<ShipBlocker, Bounds>();
            Dictionary<ShipBlocker, int> bays = new Dictionary<ShipBlocker, int>();
            foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
            {
                if (placed.Part != MachineryFittings.EngineBay)
                {
                    continue;
                }

                Bounds part = Drawn(kit, placed);
                bays[placed.Blocker!] = (bays.TryGetValue(placed.Blocker!, out int count) ? count : 0) + 1;
                if (drawn.TryGetValue(placed.Blocker!, out Bounds all))
                {
                    all.Encapsulate(part);
                    drawn[placed.Blocker!] = all;
                }
                else
                {
                    drawn[placed.Blocker!] = part;
                }
            }

            foreach (KeyValuePair<ShipBlocker, Bounds> each in drawn)
            {
                Bounds box = BoxOf(each.Key);
                Assert.That(each.Value.size.x, Is.EqualTo(box.size.x).Within(Tolerance * 2f));
                Assert.That(each.Value.size.z, Is.EqualTo(box.size.z).Within(Tolerance * 2f));
                Assert.That(bays[each.Key], Is.EqualTo(Machinery.Bays(each.Key)));
                engines++;
            }

            // Her two reciprocating engines, four cylinders each as she had, among them.
            ShipRoom room = layout.Rooms.Find(each => each.Name == "reciprocating engine room");
            int big = 0;
            foreach (KeyValuePair<ShipBlocker, int> each in bays)
            {
                if (room.Area.HasPoint(each.Key.Area.GetCenter()) && each.Key.Top - each.Key.Bottom > 8.0)
                {
                    Assert.That(each.Value, Is.EqualTo(4));
                    big++;
                }
            }

            Assert.That(big, Is.EqualTo(2));
            Assert.That(engines, Is.GreaterThan(2));
        }

        [Test]
        public void HerBoilersAreScotchBoilersFiredFromTheirAisles()
        {
            ShipLayout layout = Ship("titanic");
            int boilers = 0;
            int fronts = 0;
            foreach (Machinery.Space space in Machinery.Of(layout))
            {
                if (space.Kind != RoomKind.Boiler)
                {
                    continue;
                }

                foreach (Machinery.Found found in space.Machines)
                {
                    Assert.That(found.Piece, Is.EqualTo(Machinery.Piece.Boiler), space.Room.Name);
                    boilers++;
                    fronts += found.Fired.Count;
                    foreach (Vec2 end in found.Fired)
                    {
                        Assert.That(end.Y, Is.EqualTo(0.0), "a boiler is fired from its ends along her");
                    }
                }
            }

            // Her twenty-nine boilers, double-ended but the five single-ended of boiler room 1.
            Assert.That(boilers, Is.EqualTo(29));
            Assert.That(fronts, Is.GreaterThan(29));
        }

        [Test]
        public void TheSteamersStokeholdHasItsBoilersInItsForwardBulkhead()
        {
            ShipLayout layout = Ship("steamer");
            Machinery.Space stokehold = Machinery.Of(layout).Find(space => space.Room.Name == "stokehold");
            Assert.That(stokehold.Machines.Count, Is.EqualTo(1));
            Assert.That(stokehold.Machines[0].Piece, Is.EqualTo(Machinery.Piece.Engine));
            Assert.That(stokehold.Boilers.Count, Is.EqualTo(2));
            foreach (Machinery.SetIn boiler in stokehold.Boilers)
            {
                Assert.That(boiler.Side.Outward.X, Is.EqualTo(1.0));
                Assert.That(boiler.Radius, Is.EqualTo(0.65));
            }
        }

        [TestCase("steamer")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void WhatHangsOnAWallStandsNoDeeperThanAWallFitting(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            foreach (Machinery.Space space in Machinery.Of(layout))
            {
                Rect2 area = space.Room.Area;
                Bounds room = new Bounds(Axes.Point(area.Position.X, space.Room.FloorHeight, area.Position.Y), Vector3.zero);
                room.Encapsulate(Axes.Point(area.End.X, space.Room.FloorHeight + 20.0, area.End.Y));
                room.Expand(new Vector3(-2f * WallFitting, 0f, -2f * WallFitting));
                foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
                {
                    if (placed.Blocker != null || placed.Room != space.Room)
                    {
                        continue;
                    }

                    Bounds part = Drawn(kit, placed);
                    if (part.min.y > Axes.Point(0.0, space.Room.FloorHeight + RoomSides.Headroom, 0.0).y)
                    {
                        continue;
                    }

                    // Within a wall fitting of one of the room's sides: never across the inner room by a body's height.
                    bool inner = part.min.x > room.min.x && part.max.x < room.max.x && part.min.z > room.min.z && part.max.z < room.max.z;
                    Assert.That(inner, Is.False, ship + ": " + placed.Part + " stands out in " + space.Room.Name + " " + part);
                }
            }
        }
    }
}

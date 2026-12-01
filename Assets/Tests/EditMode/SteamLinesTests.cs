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
    /// Her main steam pipes (SteamLines), her machinery's gratings (EngineGratings) and her
    /// turbine, held to her data: the Titanic's mains run from every boiler to her two
    /// reciprocating engines, every pipe stands a head's height over every deck and stair
    /// under it or no deeper on its bulkhead than a wall fitting, under the deck over it; a
    /// gallery's gratings lie flush on it; the turbine room's turbine is drawn as one.
    /// </summary>
    public class SteamLinesTests
    {
        private const float WallFitting = 0.21f;
        private const float Tolerance = 0.02f;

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
            Assert.That(SteamLines.Has(kit), Is.True, "the kit has no steam pipes: make scene");
            return kit!;
        }

        private static Bounds Drawn(ModelKit kit, string part, Matrix4x4 place)
        {
            Bounds? drawn = null;
            foreach (ModelKit.Piece mesh in kit.Part(part))
            {
                foreach (Vector3 point in mesh.Points)
                {
                    Vector3 at = place.MultiplyPoint3x4(point);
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

            Assert.That(drawn, Is.Not.Null, "no part " + part);
            return drawn!.Value;
        }

        [Test]
        public void TheTitanicsMainsRunFromEveryBoilerToHerEngines()
        {
            ShipLayout layout = Ship("titanic");
            List<SteamLines.Route> routes = SteamLines.Routes(layout);
            List<SteamLines.Route> mains = routes.FindAll(route => route.Main);
            Assert.That(mains.Count, Is.EqualTo(2), "a main to each of her reciprocating engines");
            Assert.That(routes.Count - mains.Count, Is.EqualTo(29), "a branch from each of her boilers");
            ShipRoom engines = layout.Rooms.Find(room => room.Name == "reciprocating engine room");
            foreach (SteamLines.Route main in mains)
            {
                Vec3 end = main.Points[main.Points.Count - 1];
                Assert.That(engines.Area.HasPoint(new Vec2(end.X, end.Z)), Is.True, "a main ends in the engine room");
                Assert.That(main.Points[0].X, Is.GreaterThan(50.0), "a main reaches her forward boiler rooms");
                Assert.That(main.Bulkheads.Count, Is.GreaterThanOrEqualTo(5), "a main is flanged at every bulkhead it passes");
            }
        }

        [TestCase("steamer")]
        [TestCase("ferry")]
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("freighter")]
        [TestCase("barque")]
        [TestCase("titanic")]
        public void EveryPipeIsOverAHeadOrOnABulkhead(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            foreach (SteamLines.Placed placed in SteamLines.Placements(layout))
            {
                Bounds part = Drawn(kit, placed.Part, placed.Place);
                Vec3 low = Axes.ToSim(part.min);
                Vec3 high = Axes.ToSim(part.max);
                Rect2 plan = new Rect2(new Vec2(System.Math.Min(low.X, high.X), System.Math.Min(low.Z, high.Z)), Vec2.Zero)
                    .Expand(new Vec2(System.Math.Max(low.X, high.X), System.Math.Max(low.Z, high.Z)));
                double bottom = part.min.y;
                bool overHead = true;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Area.Intersects(plan) && platform.Height < bottom - Tolerance && bottom - platform.Height < RoomSides.Headroom - Tolerance)
                    {
                        overHead = false;
                    }
                }

                if (overHead)
                {
                    continue;
                }

                // Lower, it stands on a side of its room no deeper than a wall fitting.
                Rect2 area = placed.Room.Area.Grow(-WallFitting);
                bool inner = plan.Position.X > area.Position.X && plan.End.X < area.End.X && plan.Position.Y > area.Position.Y && plan.End.Y < area.End.Y;
                Assert.That(inner, Is.False, ship + ": " + placed.Part + " stands out in " + placed.Room.Name + " under a head's height " + part);
            }
        }

        [TestCase("steamer")]
        [TestCase("ferry")]
        [TestCase("tug")]
        [TestCase("titanic")]
        public void EveryPipeHangsUnderTheDeckOverIt(string ship)
        {
            ModelKit kit = Kit();
            ShipLayout layout = Ship(ship);
            foreach (SteamLines.Placed placed in SteamLines.Placements(layout))
            {
                if (placed.Part == SteamLines.Rod)
                {
                    continue;
                }

                Bounds part = Drawn(kit, placed.Part, placed.Place);
                Vector3 middle = part.center;
                Vec3 at = Axes.ToSim(middle);
                double deck = Machinery.Deckhead(layout, new Vec2(at.X, at.Z), part.min.y - 0.49);
                if (!double.IsNaN(deck))
                {
                    Assert.That(part.max.y, Is.LessThanOrEqualTo(deck - Machinery.Beams + Tolerance), ship + ": " + placed.Part + " in the deck over it");
                }
            }
        }

        [Test]
        public void TheSteamersStokeholdIsPipedAndHerFlatGrated()
        {
            ShipLayout layout = Ship("steamer");
            List<EngineGratings.Placed> gratings = EngineGratings.Placements(layout);
            Assert.That(gratings, Is.Not.Empty, "her engine room flat over the stokehold is grated");
            ShipRoom stokehold = layout.Rooms.Find(room => room.Name == "stokehold");
            foreach (EngineGratings.Placed panel in gratings)
            {
                Assert.That(panel.Height, Is.GreaterThan(stokehold.FloorHeight + EngineGratings.Over));
                Assert.That(stokehold.Area.Grow(0.01).Encloses(panel.Area), Is.True, "a panel lies over the stokehold");
                Assert.That(panel.Area.Size.X, Is.InRange(EngineGratings.Least, 1.5));
                Assert.That(panel.Area.Size.Y, Is.InRange(EngineGratings.Least, 1.5));
            }

            Assert.That(EngineGratings.Placements(Ship("titanic")), Is.Empty, "her floors are on her double bottom, no gallery");
        }

        [Test]
        public void HerTurbineIsDrawnAsATurbineAlongHer()
        {
            ShipLayout layout = Ship("titanic");
            Machinery.Space room = Machinery.Of(layout).Find(space => space.Room.Name == "turbine engine room");
            List<Machinery.Found> turbines = room.Machines.FindAll(found => found.Piece == Machinery.Piece.Turbine);
            Assert.That(turbines.Count, Is.EqualTo(1));
            foreach (MachineryFittings.Placed placed in MachineryFittings.Placements(layout))
            {
                if (placed.Part == MachineryFittings.Turbine)
                {
                    Assert.That(placed.Blocker, Is.EqualTo(turbines[0].Blocker));
                    Vector3 shaft = placed.Place.GetColumn(0);
                    Assert.That(Mathf.Abs(Vector3.Dot(shaft.normalized, Axes.Point(1.0, 0.0, 0.0))), Is.EqualTo(1f).Within(1e-4f), "its shaft along her");
                }
            }

            Assert.That(Machinery.Of(Ship("steamer")).Exists(space => space.Machines.Exists(found => found.Piece == Machinery.Piece.Turbine)), Is.False);
        }
    }
}
